using System;
using System.Collections.Generic;
using System.IO;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Eigensoundlab.Schnapp.Editor
{
    /// <summary>An error reported by OBS or by the connection, with a message fit to show the user.</summary>
    internal sealed class ObsException : Exception
    {
        public ObsException(string message) : base(message) { }
    }

    /// <summary>
    /// Minimal obs-websocket 5 client (built into OBS Studio 28+), JSON subprotocol.
    /// Handshake: Hello (op 0) → Identify (op 1, with authentication if OBS asks) → Identified (op 2).
    /// Requests are op 6 and their responses op 7, matched by requestId; events are op 5.
    /// Awaits continue on Unity's main-thread synchronization context, so callers can touch the editor directly.
    /// </summary>
    internal sealed class SchnappObsClient : IDisposable
    {
        const int OutputsSubscription = 1 << 6; // EventSubscription::Outputs: RecordStateChanged and friends

        readonly Dictionary<string, TaskCompletionSource<List<KeyValuePair<string, object>>>> m_Pending =
            new Dictionary<string, TaskCompletionSource<List<KeyValuePair<string, object>>>>();
        readonly SemaphoreSlim m_SendLock = new SemaphoreSlim(1, 1);
        ClientWebSocket m_Socket;
        CancellationTokenSource m_Life;

        public string ObsVersion { get; private set; }
        public string WebSocketVersion { get; private set; }
        public bool IsOpen => m_Socket != null && m_Socket.State == WebSocketState.Open;

        /// <summary>Raised on the main thread for each OBS event: type and data.</summary>
        public event Action<string, List<KeyValuePair<string, object>>> EventReceived;

        /// <summary>Raised once when the connection ends, with a reason.</summary>
        public event Action<string> Closed;

        public async Task ConnectAsync(string host, int port, string password, int timeoutMs)
        {
            NormalizeHost(ref host, ref port);
            m_Life = new CancellationTokenSource();
            m_Socket = new ClientWebSocket();
            m_Socket.Options.AddSubProtocol("obswebsocket.json");
            var timeout = new CancellationTokenSource(timeoutMs);
            try
            {
                await m_Socket.ConnectAsync(new Uri($"ws://{host}:{port}"), timeout.Token);
            }
            catch (Exception e)
            {
                var reason = timeout.IsCancellationRequested ? $"no answer within {timeoutMs / 1000.0:0.#} s" : e.GetBaseException().Message;
                var hint = host == "127.0.0.1" || host == "localhost"
                    ? "Is OBS running, with Tools > WebSocket Server Settings > Enable WebSocket server on, and the same port?"
                    : "Is OBS running with its WebSocket server on? If OBS is on this computer, use host 127.0.0.1; a network address can be blocked by the firewall.";
                throw new ObsException($"OBS isn't reachable at {host}:{port} ({reason}). {hint}");
            }
            finally
            {
                timeout.Dispose();
            }

            var hello = await ReceiveMessageAsync(timeoutMs);
            if (Op(hello) != 0)
                throw new ObsException("Unexpected first message from OBS.");
            var helloData = Data(hello);
            ObsVersion = Str(helloData, "obsStudioVersion");
            WebSocketVersion = Str(helloData, "obsWebSocketVersion");

            var identify = new JObj().Set("rpcVersion", 1).Set("eventSubscriptions", OutputsSubscription);
            if (Find(helloData, "authentication") is List<KeyValuePair<string, object>> auth)
            {
                if (string.IsNullOrEmpty(password))
                    throw new ObsException("OBS asks for a password. Copy it from OBS: Tools > WebSocket Server Settings > Show Connect Info.");
                identify.Set("authentication", Authentication(password, Str(auth, "salt"), Str(auth, "challenge")));
            }
            await SendAsync(new JObj().Set("op", 1).Set("d", identify));

            var identified = await ReceiveMessageAsync(timeoutMs);
            if (Op(identified) != 2)
                throw new ObsException("OBS didn't accept the connection.");

            ReceiveLoop();
        }

        /// <summary>Accepts what people paste: spaces, "ws://host:port/", "host:port", "[::1]:4455".</summary>
        internal static void NormalizeHost(ref string host, ref int port)
        {
            host = (host ?? "").Trim();
            foreach (var scheme in new[] { "ws://", "wss://", "http://", "https://" })
            {
                if (host.StartsWith(scheme, StringComparison.OrdinalIgnoreCase))
                    host = host.Substring(scheme.Length);
            }
            host = host.TrimEnd('/');
            int colon = host.LastIndexOf(':');
            bool bracketedIpv6 = host.StartsWith("[", StringComparison.Ordinal);
            if (colon > 0 && (bracketedIpv6 ? host.IndexOf(']') < colon : host.IndexOf(':') == colon)
                && int.TryParse(host.Substring(colon + 1), out int parsed) && parsed > 0 && parsed < 65536)
            {
                port = parsed;
                host = host.Substring(0, colon);
            }
            if (host.Length == 0)
                host = "127.0.0.1";
            else if (host.IndexOf(':') >= 0 && !host.StartsWith("[", StringComparison.Ordinal))
                host = "[" + host + "]"; // bare IPv6 address
        }

        /// <summary>Sends a request and returns its responseData (empty when OBS sends none).</summary>
        public async Task<List<KeyValuePair<string, object>>> RequestAsync(string requestType, JObj requestData = null, int timeoutMs = 5000)
        {
            if (!IsOpen)
                throw new ObsException("Not connected to OBS.");
            var id = Guid.NewGuid().ToString("N");
            var pending = new TaskCompletionSource<List<KeyValuePair<string, object>>>();
            m_Pending[id] = pending;
            try
            {
                var d = new JObj().Set("requestType", requestType).Set("requestId", id).Set("requestData", requestData);
                await SendAsync(new JObj().Set("op", 6).Set("d", d));
                var finished = await Task.WhenAny(pending.Task, Task.Delay(timeoutMs));
                if (finished != pending.Task)
                    throw new ObsException($"OBS didn't answer {requestType}.");
                return await pending.Task;
            }
            finally
            {
                m_Pending.Remove(id);
            }
        }

        /// <summary>obs-websocket 5 authentication: base64(sha256(base64(sha256(password + salt)) + challenge)).</summary>
        internal static string Authentication(string password, string salt, string challenge)
        {
            using (var sha = SHA256.Create())
            {
                var secret = Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(password + salt)));
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(secret + challenge)));
            }
        }

        async void ReceiveLoop()
        {
            string reason = "Disconnected from OBS.";
            try
            {
                while (IsOpen)
                {
                    var message = await ReceiveMessageAsync(Timeout.Infinite);
                    switch (Op(message))
                    {
                        case 5:
                        {
                            var d = Data(message);
                            EventReceived?.Invoke(Str(d, "eventType"), Find(d, "eventData") as List<KeyValuePair<string, object>> ?? new List<KeyValuePair<string, object>>());
                            break;
                        }
                        case 7:
                        {
                            var d = Data(message);
                            var id = Str(d, "requestId");
                            if (id == null || !m_Pending.TryGetValue(id, out var pending))
                                break;
                            var status = Find(d, "requestStatus") as List<KeyValuePair<string, object>>;
                            if (status != null && Find(status, "result") is bool ok && !ok)
                            {
                                var comment = Str(status, "comment");
                                var code = Find(status, "code");
                                pending.TrySetException(new ObsException($"OBS refused {Str(d, "requestType")}: {comment ?? "code " + code}"));
                            }
                            else
                            {
                                pending.TrySetResult(Find(d, "responseData") as List<KeyValuePair<string, object>> ?? new List<KeyValuePair<string, object>>());
                            }
                            break;
                        }
                    }
                }
            }
            catch (ObsException e)
            {
                reason = e.Message;
            }
            catch (Exception e) when (e is WebSocketException || e is OperationCanceledException || e is ObjectDisposedException || e is FormatException)
            {
                reason = "Connection to OBS lost.";
            }
            foreach (var pending in m_Pending.Values)
                pending.TrySetException(new ObsException(reason));
            m_Pending.Clear();
            Closed?.Invoke(reason);
        }

        async Task SendAsync(JObj message)
        {
            var socket = m_Socket ?? throw new ObsException("Not connected to OBS.");
            var bytes = Encoding.UTF8.GetBytes(SchnappJson.Write(message));
            await m_SendLock.WaitAsync();
            try
            {
                await socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, m_Life.Token);
            }
            finally
            {
                m_SendLock.Release();
            }
        }

        async Task<List<KeyValuePair<string, object>>> ReceiveMessageAsync(int timeoutMs)
        {
            var socket = m_Socket ?? throw new ObsException("Not connected to OBS.");
            var buffer = new byte[16 * 1024];
            using (var stream = new MemoryStream())
            using (var timeout = timeoutMs == Timeout.Infinite ? new CancellationTokenSource() : new CancellationTokenSource(timeoutMs))
            using (var linked = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, m_Life.Token))
            {
                while (true)
                {
                    WebSocketReceiveResult result;
                    try
                    {
                        result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), linked.Token);
                    }
                    catch (OperationCanceledException) when (timeout.IsCancellationRequested)
                    {
                        throw new ObsException("OBS didn't answer in time.");
                    }
                    if (result.MessageType == WebSocketMessageType.Close)
                        throw new ObsException(CloseReason(socket.CloseStatus, socket.CloseStatusDescription));
                    stream.Write(buffer, 0, result.Count);
                    if (result.EndOfMessage)
                        break;
                }
                var parsed = SchnappJson.Parse(Encoding.UTF8.GetString(stream.ToArray()));
                return parsed as List<KeyValuePair<string, object>> ?? throw new ObsException("Unexpected message from OBS.");
            }
        }

        static string CloseReason(WebSocketCloseStatus? status, string description)
        {
            switch ((int?)status)
            {
                case 4009:
                    return "OBS rejected the password. Copy it again from OBS: Tools > WebSocket Server Settings > Show Connect Info.";
                case 4010:
                    return "This OBS uses an unsupported obs-websocket version.";
                default:
                    return string.IsNullOrEmpty(description) ? "OBS closed the connection." : "OBS closed the connection: " + description;
            }
        }

        /// <summary>Closes the connection politely (a close frame first), then releases the socket.</summary>
        public void Dispose()
        {
            var socket = m_Socket;
            var life = m_Life;
            m_Socket = null;
            if (socket == null)
                return;
            if (socket.State != WebSocketState.Open)
            {
                life?.Cancel();
                socket.Dispose();
                return;
            }
            try
            {
                socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "Schnapp closing", CancellationToken.None)
                    .ContinueWith(_ =>
                    {
                        life?.Cancel();
                        socket.Dispose();
                    });
            }
            catch (Exception)
            {
                life?.Cancel();
                socket.Dispose();
            }
        }

        // ---------------------------------------------------------------- message helpers

        internal static object Find(List<KeyValuePair<string, object>> obj, string key)
        {
            if (obj == null)
                return null;
            foreach (var item in obj)
            {
                if (item.Key == key)
                    return item.Value;
            }
            return null;
        }

        internal static string Str(List<KeyValuePair<string, object>> obj, string key) => Find(obj, key) as string;

        internal static double? Num(List<KeyValuePair<string, object>> obj, string key) => Find(obj, key) is double d ? d : (double?)null;

        static int Op(List<KeyValuePair<string, object>> message) => Num(message, "op") is double op ? (int)op : -1;

        static List<KeyValuePair<string, object>> Data(List<KeyValuePair<string, object>> message) =>
            Find(message, "d") as List<KeyValuePair<string, object>> ?? new List<KeyValuePair<string, object>>();
    }
}
