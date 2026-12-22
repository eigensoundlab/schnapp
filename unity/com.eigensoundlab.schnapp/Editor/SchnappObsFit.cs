using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Eigensoundlab.Schnapp.Editor
{
    /// <summary>
    /// "Fit to app area": finds the game's render area inside the OBS capture source and crops and scales
    /// the source to fill OBS's canvas with exactly that area. Calibration: the render area is filled with
    /// magenta, then green, for a moment each; OBS screenshots of the source show which rectangle changed.
    /// This works for window and display capture, any DPI scaling, monitor layout or OS.
    /// </summary>
    public static partial class SchnappObs
    {
        static readonly Color ProbeA = new Color(1f, 0f, 1f);
        static readonly Color ProbeB = new Color(0f, 1f, 0f);
        const int ProbeDelayMs = 450;

        // Input kinds that capture the screen or a window (Windows, macOS, Linux). Audio and camera inputs are excluded.
        static readonly string[] CaptureKinds =
        {
            "window_capture", "monitor_capture", "game_capture", "screen_capture", "display_capture",
            "xcomposite_input", "xshm_input", "pipewire-desktop-capture-source", "pipewire-window-capture-source",
            "pipewire-screen-capture-source"
        };

        // Display capture kinds, and the names of their monitor list property on Windows, macOS and Linux.
        static readonly string[] DisplayKinds = { "monitor_capture", "display_capture", "screen_capture", "xshm_input" };
        static readonly string[] MonitorProperties = { "monitor_id", "display_uuid", "display", "monitor", "screen" };
        const int MonitorSwitchDelayMs = 800;

        sealed class Calibration
        {
            public RectInt Area;
            public int SourceWidth;
            public int SourceHeight;
        }

        public static bool Fitting { get; private set; }

        /// <summary>Crops and scales the OBS capture source so the canvas shows exactly the game's render area.</summary>
        public static async void FitToAppArea()
        {
            if (!Ready() || Fitting)
                return;
            Fitting = true;
            Changed?.Invoke();
            try
            {
                await FitAsync();
            }
            catch (ObsException e)
            {
                Debug.LogWarning("[Schnapp] " + e.Message);
            }
            finally
            {
                Fitting = false;
                Changed?.Invoke();
            }
        }

        static async Task FitAsync()
        {
            var settings = SchnappSettings.instance;
            var scene = await s_Client.RequestAsync("GetCurrentProgramScene");
            var sceneName = SchnappObsClient.Str(scene, "sceneName") ?? SchnappObsClient.Str(scene, "currentProgramSceneName");
            var items = await s_Client.RequestAsync("GetSceneItemList", new JObj().Set("sceneName", sceneName));
            var item = PickSource(SchnappObsClient.Find(items, "sceneItems") as List<object>, settings.obsSourceName);
            if (item == null)
            {
                throw new ObsException(string.IsNullOrWhiteSpace(settings.obsSourceName)
                    ? $"No window or display capture in the OBS scene \"{sceneName}\". Add one that shows the Unity editor."
                    : $"No source named \"{settings.obsSourceName}\" in the OBS scene \"{sceneName}\".");
            }
            var sourceName = SchnappObsClient.Str(item, "sourceName");
            var sourceKind = SchnappObsClient.Str(item, "inputKind") ?? "";
            int itemId = (int)(SchnappObsClient.Num(item, "sceneItemId") ?? -1);

            if (!Recording)
                await MatchCanvasAsync(false);

            Calibration found;
            var probe = Probe.Begin();
            try
            {
                found = await Calibrate(probe, sourceName);
                if (found == null && Array.IndexOf(DisplayKinds, sourceKind) >= 0)
                    found = await TryOtherMonitors(probe, sourceName);
            }
            finally
            {
                probe.Dispose();
            }
            if (found == null)
            {
                throw new ObsException($"Couldn't find the Game view in the OBS source \"{sourceName}\". " +
                                       "Make sure it shows the Unity editor with the Game view or Simulator visible and not covered.");
            }
            var area = found.Area;
            int sourceWidth = found.SourceWidth;
            int sourceHeight = found.SourceHeight;

            var video = await s_Client.RequestAsync("GetVideoSettings");
            int canvasWidth = (int)(SchnappObsClient.Num(video, "baseWidth") ?? area.width);
            int canvasHeight = (int)(SchnappObsClient.Num(video, "baseHeight") ?? area.height);

            var transform = new JObj()
                .Set("cropLeft", area.x)
                .Set("cropTop", area.y)
                .Set("cropRight", sourceWidth - area.xMax)
                .Set("cropBottom", sourceHeight - area.yMax)
                .Set("positionX", 0)
                .Set("positionY", 0)
                .Set("alignment", 5) // left + top
                .Set("boundsType", "OBS_BOUNDS_SCALE_INNER")
                .Set("boundsWidth", canvasWidth)
                .Set("boundsHeight", canvasHeight)
                .Set("boundsAlignment", 0); // centred in the canvas
            await s_Client.RequestAsync("SetSceneItemTransform", new JObj()
                .Set("sceneName", sceneName)
                .Set("sceneItemId", itemId)
                .Set("sceneItemTransform", transform));

            Debug.Log($"[Schnapp] OBS source \"{sourceName}\" fitted to the app area: {area.width}x{area.height} at {area.x},{area.y} " +
                      $"of {sourceWidth}x{sourceHeight}, scaled into the {canvasWidth}x{canvasHeight} canvas.");
            float areaAspect = area.width / (float)area.height;
            float canvasAspect = canvasWidth / (float)canvasHeight;
            if (Mathf.Abs(areaAspect / canvasAspect - 1f) > 0.01f)
            {
                Debug.Log($"[Schnapp] The app area ({areaAspect:0.###}) and the OBS canvas ({canvasAspect:0.###}) have different shapes, " +
                          "so OBS shows bars. Set the Game view to the preset's resolution, or pick a matching size.");
            }
        }

        /// <summary>Shows magenta, then green, over the render area and looks for the rectangle that changed. Null if not found.</summary>
        static async Task<Calibration> Calibrate(Probe probe, string sourceName)
        {
            probe.SetColor(ProbeA);
            await Task.Delay(ProbeDelayMs);
            var first = await Screenshot(sourceName);
            probe.SetColor(ProbeB);
            await Task.Delay(ProbeDelayMs);
            var second = await Screenshot(sourceName);
            if (first.Width != second.Width || first.Height != second.Height)
                return null;
            if (!FindProbeRect(first.Rgba, second.Rgba, first.Width, first.Height, out var area))
                return null;
            return new Calibration { Area = area, SourceWidth = first.Width, SourceHeight = first.Height };
        }

        /// <summary>
        /// For a display capture showing the wrong monitor: switches the source to each other monitor in turn and
        /// calibrates there. Keeps the monitor where the Game view is found; otherwise puts the original back.
        /// </summary>
        static async Task<Calibration> TryOtherMonitors(Probe probe, string sourceName)
        {
            var current = await s_Client.RequestAsync("GetInputSettings", new JObj().Set("inputName", sourceName));
            var settings = SchnappObsClient.Find(current, "inputSettings") as List<KeyValuePair<string, object>>;
            foreach (var property in MonitorProperties)
            {
                List<object> monitors;
                try
                {
                    var response = await s_Client.RequestAsync("GetInputPropertiesListPropertyItems", new JObj()
                        .Set("inputName", sourceName).Set("propertyName", property));
                    monitors = SchnappObsClient.Find(response, "propertyItems") as List<object>;
                }
                catch (ObsException)
                {
                    continue; // this source kind has no such property
                }
                if (monitors == null || monitors.Count < 2)
                    continue;

                var original = SchnappObsClient.Find(settings, property);
                object firstValue = null;
                foreach (var entry in monitors)
                {
                    if (!(entry is List<KeyValuePair<string, object>> monitor))
                        continue;
                    var value = SchnappObsClient.Find(monitor, "itemValue");
                    if (value == null || (SchnappObsClient.Find(monitor, "itemEnabled") is bool enabled && !enabled))
                        continue;
                    if (firstValue == null)
                        firstValue = value;
                    if (Equals(value, original))
                        continue; // already tried
                    await SetMonitor(sourceName, property, value);
                    var result = await Calibrate(probe, sourceName);
                    if (result != null)
                    {
                        Debug.Log($"[Schnapp] Display capture \"{sourceName}\" switched to {SchnappObsClient.Str(monitor, "itemName") ?? value}, where the Game view is.");
                        return result;
                    }
                }
                // Not found on any monitor: put the original back (OBS leaves defaults out of the settings; the first is the default).
                var restore = original ?? firstValue;
                if (restore != null)
                    await SetMonitor(sourceName, property, restore);
                return null;
            }
            return null;
        }

        static async Task SetMonitor(string sourceName, string property, object value)
        {
            await s_Client.RequestAsync("SetInputSettings", new JObj()
                .Set("inputName", sourceName)
                .Set("inputSettings", new JObj().Set(property, value)));
            await Task.Delay(MonitorSwitchDelayMs);
        }

        static List<KeyValuePair<string, object>> PickSource(List<object> items, string preferred)
        {
            if (items == null)
                return null;
            List<KeyValuePair<string, object>> fallback = null;
            foreach (var entry in items)
            {
                if (!(entry is List<KeyValuePair<string, object>> item))
                    continue;
                var name = SchnappObsClient.Str(item, "sourceName");
                if (!string.IsNullOrWhiteSpace(preferred))
                {
                    if (name == preferred.Trim())
                        return item;
                    continue;
                }
                var kind = SchnappObsClient.Str(item, "inputKind") ?? "";
                bool enabled = !(SchnappObsClient.Find(item, "sceneItemEnabled") is bool on) || on;
                if (Array.IndexOf(CaptureKinds, kind) < 0)
                    continue;
                if (kind == "window_capture" && enabled)
                    return item; // a window capture is the likeliest to show the editor
                if (fallback == null && enabled)
                    fallback = item;
            }
            return fallback;
        }

        sealed class Image
        {
            public int Width;
            public int Height;
            public byte[] Rgba; // top row first
        }

        static async Task<Image> Screenshot(string sourceName)
        {
            var response = await s_Client.RequestAsync("GetSourceScreenshot", new JObj()
                .Set("sourceName", sourceName)
                .Set("imageFormat", "png"), 15000);
            var data = SchnappObsClient.Str(response, "imageData") ?? throw new ObsException("OBS returned no screenshot.");
            int comma = data.IndexOf(',');
            if (data.StartsWith("data:", StringComparison.Ordinal) && comma >= 0)
                data = data.Substring(comma + 1);
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!texture.LoadImage(Convert.FromBase64String(data)))
                    throw new ObsException("Couldn't read the OBS screenshot.");
                var pixels = texture.GetPixels32();
                int w = texture.width, h = texture.height;
                var rgba = new byte[w * h * 4];
                for (int y = 0; y < h; y++)
                {
                    int src = (h - 1 - y) * w; // Unity rows are bottom-up
                    int dst = y * w * 4;
                    for (int x = 0; x < w; x++)
                    {
                        var p = pixels[src + x];
                        rgba[dst++] = p.r;
                        rgba[dst++] = p.g;
                        rgba[dst++] = p.b;
                        rgba[dst++] = p.a;
                    }
                }
                return new Image { Width = w, Height = h, Rgba = rgba };
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }

        /// <summary>
        /// The rectangle (top-left origin) whose pixels are magenta in the first image and green in the second.
        /// Two colours make it immune to anything magenta or green elsewhere on screen.
        /// </summary>
        internal static bool FindProbeRect(byte[] first, byte[] second, int width, int height, out RectInt rect)
        {
            rect = default;
            int minX = width, minY = height, maxX = -1, maxY = -1;
            long count = 0;
            for (int y = 0; y < height; y++)
            {
                int i = y * width * 4;
                for (int x = 0; x < width; x++, i += 4)
                {
                    int r1 = first[i], g1 = first[i + 1], b1 = first[i + 2];
                    int r2 = second[i], g2 = second[i + 1], b2 = second[i + 2];
                    if (r1 - g1 < 110 || b1 - g1 < 110 || g2 - r2 < 110 || g2 - b2 < 110)
                        continue;
                    count++;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
            if (maxX < 0)
                return false;
            int w = maxX - minX + 1;
            int h = maxY - minY + 1;
            // The Simulator rounds screen corners and cuts notches, so allow some missing pixels.
            if (w < 64 || h < 64 || count < 0.85 * w * h)
                return false;
            rect = new RectInt(minX, minY, w, h);
            return true;
        }

        /// <summary>Hides overlay UI and covers the render area with a solid colour; Dispose restores everything.</summary>
        sealed class Probe : IDisposable
        {
            readonly List<Canvas> m_Canvases = new List<Canvas>();
            readonly List<VisualElement> m_Elements = new List<VisualElement>();
            GameObject m_Object;
            SchnappProbeOverlay m_Overlay;

            public static Probe Begin()
            {
                var probe = new Probe();
                foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (!canvas.enabled || !canvas.isRootCanvas || canvas.renderMode != RenderMode.ScreenSpaceOverlay)
                        continue;
                    canvas.enabled = false;
                    probe.m_Canvases.Add(canvas);
                }
                foreach (var document in Object.FindObjectsByType<UIDocument>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    var root = document.rootVisualElement;
                    if (root == null || !root.visible)
                        continue;
                    root.visible = false;
                    probe.m_Elements.Add(root);
                }
                probe.m_Object = new GameObject("Schnapp OBS probe") { hideFlags = HideFlags.HideAndDontSave };
                probe.m_Overlay = probe.m_Object.AddComponent<SchnappProbeOverlay>();
                return probe;
            }

            public void SetColor(Color color)
            {
                if (m_Overlay != null)
                    m_Overlay.color = color;
                InternalEditorUtility.RepaintAllViews();
            }

            public void Dispose()
            {
                if (m_Object != null)
                    Object.DestroyImmediate(m_Object);
                foreach (var canvas in m_Canvases)
                {
                    if (canvas != null)
                        canvas.enabled = true;
                }
                foreach (var element in m_Elements)
                {
                    if (element != null)
                        element.visible = true;
                }
                InternalEditorUtility.RepaintAllViews();
            }
        }
    }
}
