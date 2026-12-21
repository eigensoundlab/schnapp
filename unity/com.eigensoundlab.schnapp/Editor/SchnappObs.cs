using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Eigensoundlab.Schnapp.Editor
{
    /// <summary>
    /// OBS bridge: connects to a running OBS Studio (28+) through its built-in WebSocket server,
    /// sets OBS's canvas to the capture size, starts and stops recordings, adds markers, and writes a
    /// capture record next to each recorded clip. With "Connect automatically" on, it keeps trying quietly
    /// every few seconds, so it connects whenever OBS is open.
    /// </summary>
    [InitializeOnLoad]
    public static partial class SchnappObs
    {
        public enum ConnectionState { Off, Connecting, Connected, Failed }

        const string PasswordKey = "Eigensoundlab.Schnapp.ObsPassword";
        const double RetrySeconds = 5;

        sealed class Clip
        {
            public CaptureContext Context;
            public int Width;
            public int Height;
            public DateTime StartedUtc = DateTime.UtcNow;
            public double? DurationSeconds;
        }

        static SchnappObsClient s_Client;
        static double s_NextAttempt;
        static bool s_RetryBlocked;
        static bool s_ChapterWarned;
        static Clip s_Clip;

        public static ConnectionState State { get; private set; } = ConnectionState.Off;
        public static string StatusText { get; private set; } = "Off";
        public static bool Recording { get; private set; }
        public static bool Connected => State == ConnectionState.Connected && s_Client != null && s_Client.IsOpen;

        /// <summary>Raised on the main thread when the connection or recording state changes.</summary>
        public static event Action Changed;

        /// <summary>The OBS WebSocket password, kept in this computer's EditorPrefs rather than in the project.</summary>
        public static string Password
        {
            get => EditorPrefs.GetString(PasswordKey, "");
            set
            {
                EditorPrefs.SetString(PasswordKey, value ?? "");
                SettingsChanged();
            }
        }

        static SchnappObs()
        {
            EditorApplication.update += Tick;
            AssemblyReloadEvents.beforeAssemblyReload += Disconnect;
            EditorApplication.quitting += Disconnect;
            Schnapp.ClipStartHandler = label => EditorApplication.delayCall += () => StartRecording(label);
            Schnapp.ClipStopHandler = () => EditorApplication.delayCall += StopRecording;
            Schnapp.MarkHandler = label => EditorApplication.delayCall += () => Mark(label);
        }

        /// <summary>Call after host, port or password change: allows an immediate new attempt.</summary>
        internal static void SettingsChanged()
        {
            s_RetryBlocked = false;
            s_NextAttempt = 0;
        }

        static void Tick()
        {
            var settings = SchnappSettings.instance;
            if (!settings.obsEnabled)
            {
                if (s_Client != null || State != ConnectionState.Off)
                    Disconnect();
                return;
            }
            if (!settings.obsAutoConnect || s_RetryBlocked || State == ConnectionState.Connecting || State == ConnectionState.Connected)
                return;
            if (EditorApplication.timeSinceStartup < s_NextAttempt)
                return;
            s_NextAttempt = EditorApplication.timeSinceStartup + RetrySeconds;
            Connect(true);
        }

        public static async void Connect(bool quiet = false)
        {
            if (State == ConnectionState.Connecting)
                return;
            CloseClient();
            var settings = SchnappSettings.instance;
            SetState(ConnectionState.Connecting, $"Connecting to {settings.obsHost}:{settings.obsPort}...");
            var client = new SchnappObsClient();
            try
            {
                await client.ConnectAsync(settings.obsHost, settings.obsPort, Password, 3000);
                s_Client = client;
                client.EventReceived += OnEvent;
                client.Closed += reason =>
                {
                    if (s_Client != client)
                        return;
                    s_Client = null;
                    Recording = false;
                    s_NextAttempt = EditorApplication.timeSinceStartup + RetrySeconds;
                    SetState(ConnectionState.Failed, reason);
                };
                SetState(ConnectionState.Connected, $"Connected to OBS {client.ObsVersion} (obs-websocket {client.WebSocketVersion})");
                if (!quiet)
                    Debug.Log("[Schnapp] " + StatusText);
                var status = await client.RequestAsync("GetRecordStatus");
                Recording = SchnappObsClient.Find(status, "outputActive") is bool active && active;
                Changed?.Invoke();
            }
            catch (Exception e)
            {
                client.Dispose();
                if (s_Client == client)
                    s_Client = null;
                var message = e is ObsException ? e.Message : "Couldn't connect to OBS: " + e.Message;
                bool passwordProblem = message.IndexOf("password", StringComparison.OrdinalIgnoreCase) >= 0;
                if (passwordProblem)
                    s_RetryBlocked = true; // don't keep knocking with a wrong password
                SetState(ConnectionState.Failed, message);
                if (!quiet || passwordProblem)
                    Debug.LogWarning("[Schnapp] " + message);
            }
        }

        public static void Disconnect()
        {
            CloseClient();
            s_Clip = null;
            SetState(ConnectionState.Off, "Off");
        }

        static void CloseClient()
        {
            var client = s_Client;
            s_Client = null;
            Recording = false;
            client?.Dispose();
        }

        /// <summary>Sets OBS's base (canvas) and output resolution to the current Schnapp size.</summary>
        public static async void MatchCanvas()
        {
            if (!Ready())
                return;
            try
            {
                await MatchCanvasAsync(true);
            }
            catch (ObsException e)
            {
                Debug.LogWarning("[Schnapp] " + e.Message);
            }
        }

        static async System.Threading.Tasks.Task MatchCanvasAsync(bool log)
        {
            var settings = SchnappSettings.instance;
            if (!SchnappCapture.TryGetTargetSize(settings, out int width, out int height, out _))
                throw new ObsException("The capture size is not valid.");
            await s_Client.RequestAsync("SetVideoSettings", new JObj()
                .Set("baseWidth", width).Set("baseHeight", height)
                .Set("outputWidth", width).Set("outputHeight", height));
            if (log)
                Debug.Log($"[Schnapp] OBS canvas and output set to {width}x{height}.");
        }

        public static async void StartRecording(string label = null)
        {
            if (!Ready())
                return;
            if (Recording)
            {
                Debug.Log("[Schnapp] OBS is already recording.");
                return;
            }
            if (SchnappSettings.instance.obsFitBeforeRecording && !Fitting)
            {
                Fitting = true;
                try
                {
                    await FitAsync();
                }
                catch (ObsException e)
                {
                    Debug.LogWarning("[Schnapp] Recording without fitting: " + e.Message);
                }
                finally
                {
                    Fitting = false;
                }
            }
            try
            {
                s_Clip = await NewClip(label);
                await s_Client.RequestAsync("StartRecord");
                Debug.Log("[Schnapp] OBS recording started" + (string.IsNullOrEmpty(label) ? "." : ": " + label));
            }
            catch (ObsException e)
            {
                s_Clip = null;
                Debug.LogWarning("[Schnapp] " + e.Message);
            }
        }

        public static async void StopRecording()
        {
            if (!Ready())
                return;
            try
            {
                var status = await s_Client.RequestAsync("GetRecordStatus");
                if (s_Clip != null && SchnappObsClient.Num(status, "outputDuration") is double ms)
                    s_Clip.DurationSeconds = ms / 1000.0;
                var response = await s_Client.RequestAsync("StopRecord");
                FinishClip(SchnappObsClient.Str(response, "outputPath"));
            }
            catch (ObsException e)
            {
                Debug.LogWarning("[Schnapp] " + e.Message);
            }
        }

        /// <summary>Adds a marker to the current clip's record, and a chapter in OBS where its format supports chapters.</summary>
        public static async void Mark(string label)
        {
            var clip = s_Clip;
            if (clip == null || !Recording)
            {
                Debug.Log("[Schnapp] Not recording; marker ignored.");
                return;
            }
            double seconds = Math.Round((DateTime.UtcNow - clip.StartedUtc).TotalSeconds, 3);
            clip.Context.Markers.Add(new JObj().Set("timeSeconds", seconds).Set("label", label));
            if (!Connected)
                return;
            try
            {
                await s_Client.RequestAsync("CreateRecordChapter", new JObj().Set("chapterName", label));
            }
            catch (ObsException e)
            {
                // OBS adds chapters only for some recording formats (Hybrid MP4); the marker is in the record anyway.
                if (!s_ChapterWarned)
                    Debug.Log("[Schnapp] Marker kept in the clip record; OBS didn't add a chapter (" + e.Message + ").");
                s_ChapterWarned = true;
            }
        }

        static async System.Threading.Tasks.Task<Clip> NewClip(string label)
        {
            var settings = SchnappSettings.instance;
            var context = SchnappCapture.NewContext("obs", label, 1, Camera.main);
            context.PresetId = settings.presetId;
            var clip = new Clip { Context = context };
            var video = await s_Client.RequestAsync("GetVideoSettings");
            clip.Width = (int)(SchnappObsClient.Num(video, "outputWidth") ?? 0);
            clip.Height = (int)(SchnappObsClient.Num(video, "outputHeight") ?? 0);
            return clip;
        }

        static async void OnEvent(string type, System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, object>> data)
        {
            if (type != "RecordStateChanged")
                return;
            var state = SchnappObsClient.Str(data, "outputState");
            if (state == "OBS_WEBSOCKET_OUTPUT_STARTED")
            {
                Recording = true;
                if (s_Clip != null)
                {
                    s_Clip.StartedUtc = DateTime.UtcNow;
                }
                else if (SchnappSettings.instance.obsRecordObsStarted && Connected)
                {
                    try
                    {
                        s_Clip = await NewClip(null); // a recording started in OBS itself
                    }
                    catch (ObsException)
                    {
                        s_Clip = null;
                    }
                }
                Changed?.Invoke();
            }
            else if (state == "OBS_WEBSOCKET_OUTPUT_STOPPED")
            {
                Recording = false;
                FinishClip(SchnappObsClient.Str(data, "outputPath"));
                Changed?.Invoke();
            }
        }

        /// <summary>Writes the clip's capture record next to the video. Runs once per clip.</summary>
        static void FinishClip(string path)
        {
            var clip = s_Clip;
            s_Clip = null;
            if (clip == null || string.IsNullOrEmpty(path))
                return;
            var settings = SchnappSettings.instance;
            if (settings.profile == ExportProfile.Store)
                return;
            if (!File.Exists(path))
            {
                Debug.LogWarning($"[Schnapp] OBS saved {path}, which this computer can't see; no clip record written.");
                return;
            }
            double duration = clip.DurationSeconds ?? (DateTime.UtcNow - clip.StartedUtc).TotalSeconds;
            var media = new MediaInfo
            {
                FileName = Path.GetFileName(path),
                Kind = "video",
                Format = Path.GetExtension(path).TrimStart('.').ToLowerInvariant(),
                Width = clip.Width,
                Height = clip.Height,
                DurationSeconds = Math.Round(duration, 3)
            };
            try
            {
                File.WriteAllText(path + ".schnapp.json", SchnappRecord.Build(clip.Context, settings, media), new UTF8Encoding(false));
                Debug.Log("[Schnapp] Clip record written: " + path + ".schnapp.json");
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[Schnapp] Couldn't write the clip record: " + e.Message);
            }
        }

        static bool Ready()
        {
            if (Connected)
                return true;
            Debug.LogWarning("[Schnapp] Not connected to OBS. Turn on OBS in Window > Schnapp, and in OBS: Tools > WebSocket Server Settings > Enable WebSocket server.");
            return false;
        }

        static void SetState(ConnectionState state, string text)
        {
            State = state;
            StatusText = text;
            Changed?.Invoke();
        }
    }
}
