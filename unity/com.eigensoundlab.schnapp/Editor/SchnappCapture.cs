using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Eigensoundlab.Schnapp.Editor
{
    /// <summary>Takes captures with the current <see cref="SchnappSettings"/>.</summary>
    public static class SchnappCapture
    {
        public const string GameViewPresetId = "gameview";
        public const string CustomPresetId = "custom";

        /// <summary>Raised after a capture is saved, with the full image path.</summary>
        public static event Action<string> Captured;

        /// <summary>Captures with the current settings.</summary>
        /// <param name="label">Optional label stored in the record and available as {label} in file names.</param>
        public static void Capture(string label = null) => Capture(label, false);

        /// <summary>Captures and also writes a context pack (<c>&lt;image&gt;.context.md</c>), copied to the clipboard.</summary>
        public static void CaptureWithContext(string label = null) => Capture(label, true);

        public static void Capture(string label, bool contextPack)
        {
            var settings = SchnappSettings.instance;
            s_ContextPack = contextPack;
            try
            {
                if (settings.mode == CaptureMode.GameView)
                    CaptureGameView(settings, label);
                else if (settings.mode == CaptureMode.EditorWindow)
                    CaptureEditorWindow(settings, label);
                else
                    CaptureCamera(settings, label);
            }
            catch (Exception e)
            {
                Debug.LogError("[Schnapp] Capture failed: " + e.Message);
                Debug.LogException(e);
            }
        }

        static bool s_ContextPack;

        static void CaptureEditorWindow(SchnappSettings settings, string label)
        {
            var window = SchnappWindowCapture.Find(settings.editorWindowTitle);
            if (window == null)
            {
                Debug.LogWarning(string.IsNullOrEmpty(settings.editorWindowTitle)
                    ? "[Schnapp] No editor window to capture. Click the window you want, then capture, or pick one in Window > Schnapp."
                    : $"[Schnapp] No open editor window titled \"{settings.editorWindowTitle}\".");
                return;
            }
            var context = NewContext("editorWindow", label, 1, null);
            context.WindowTitle = SchnappWindowCapture.Title(window);
            context.PresetId = "window";
            SchnappWindowCapture.Capture(window, texture =>
            {
                if (texture == null)
                {
                    Debug.LogError("[Schnapp] Couldn't read the editor window from the screen.");
                    return;
                }
                Save(texture, context, settings);
            });
        }

        /// <summary>Size a Camera-mode capture will have, before supersampling.</summary>
        public static bool TryGetTargetSize(SchnappSettings settings, out int width, out int height, out string presetId)
        {
            presetId = settings.presetId;
            width = height = 0;
            if (presetId == CustomPresetId)
            {
                width = settings.customWidth;
                height = settings.customHeight;
            }
            else
            {
                var preset = SchnappPresets.Find(presetId);
                if (preset != null)
                {
                    width = preset.width;
                    height = preset.height;
                }
                else
                {
                    var size = Handles.GetMainGameViewSize();
                    width = Mathf.RoundToInt(size.x);
                    height = Mathf.RoundToInt(size.y);
                    presetId = GameViewPresetId;
                }
            }
            return width > 0 && height > 0;
        }

        static void CaptureGameView(SchnappSettings settings, string label)
        {
            if (!EditorApplication.isPlaying)
            {
                Debug.LogWarning("[Schnapp] Game view capture works in Play mode. Switch to Camera mode to capture in Edit mode.");
                return;
            }
            if (EditorApplication.isPaused)
            {
                Debug.LogWarning("[Schnapp] Game view capture can't run while Play mode is paused. Unpause, or use Camera mode, which also works while paused.");
                return;
            }

            int supersample = SafeSupersample(UnityEngine.Device.Screen.width, UnityEngine.Device.Screen.height, Mathf.Clamp(settings.supersample, 1, 8));
            if (supersample == 0)
            {
                Debug.LogWarning("[Schnapp] The Game view is too large to capture safely in one piece. Lower its resolution.");
                return;
            }
            var context = NewContext("gameView", label, supersample, Camera.main);
            SchnappClean.State clean = null;

            SchnappFrameGrabber.Grab(supersample,
                before: () => clean = SchnappClean.Hide(settings.excludeLayers),
                after: () => SchnappClean.Restore(clean),
                onFrame: texture =>
                {
                    if (texture == null)
                    {
                        Debug.LogError("[Schnapp] The Game view returned no image.");
                        return;
                    }
                    context.CleanRules = clean?.Rules;
                    context.SafeArea = SafeAreaInImage(supersample);
                    ReadSimulator(context);
                    var image = settings.keepAlpha ? texture : SchnappRender.DropAlpha(texture);
                    context.PresetId = MatchPreset(settings, image.width, image.height);
                    Save(image, context, settings);
                });
        }

        static void CaptureCamera(SchnappSettings settings, string label)
        {
            var camera = FindCamera(settings.cameraName);
            if (camera == null)
            {
                Debug.LogWarning("[Schnapp] No camera found. Tag a camera MainCamera or pick one in Window > Schnapp.");
                return;
            }
            if (!TryGetTargetSize(settings, out int width, out int height, out string presetId))
            {
                Debug.LogWarning("[Schnapp] The capture size is not valid.");
                return;
            }
            int supersample = SafeSupersample(width, height, Mathf.Clamp(settings.supersample, 1, 8));
            if (supersample == 0)
            {
                Debug.LogWarning($"[Schnapp] {width}x{height} is too large to render safely in one piece on this GPU. Pick a smaller size.");
                return;
            }

            var context = NewContext("camera", label, supersample, camera);
            context.PresetId = presetId;

            var clean = SchnappClean.Hide(settings.excludeLayers);
            Texture2D image;
            try
            {
                image = SchnappRender.RenderCamera(camera, width, height, supersample, settings.keepAlpha);
            }
            finally
            {
                SchnappClean.Restore(clean);
            }
            context.CleanRules = clean.Rules;
            Save(image, context, settings);
        }

        // One very large render (e.g. 11008x8256 for an iPad preset at 4x) can keep the GPU busy long enough for
        // Windows to reset the graphics driver (TDR), which ends the Editor. Renders are kept below these limits.
        const int MaxRenderSide = 8192;
        const long MaxRenderPixels = 36_000_000;

        /// <summary>The largest supersampling up to the requested one that stays within safe render limits; 0 if even 1x is too large.</summary>
        internal static int SafeSupersample(int width, int height, int requested)
        {
            int max = Mathf.Min(MaxRenderSide, SystemInfo.maxTextureSize);
            for (int s = requested; s >= 1; s--)
            {
                long w = (long)width * s, h = (long)height * s;
                if (w <= max && h <= max && w * h <= MaxRenderPixels)
                {
                    if (s < requested)
                        Debug.Log($"[Schnapp] Supersampling lowered from {requested}x to {s}x for {width}x{height}, to keep the GPU work short.");
                    return s;
                }
            }
            return 0;
        }

        internal static CaptureContext NewContext(string mode, string label, int supersample, Camera camera)
        {
            var scene = SceneManager.GetActiveScene();
            var context = new CaptureContext
            {
                Mode = mode,
                Label = string.IsNullOrWhiteSpace(label) ? null : label.Trim(),
                Supersample = supersample,
                SceneName = scene.IsValid() ? scene.name : null,
                ScenePath = scene.IsValid() ? scene.path : null,
                Camera = camera,
                State = new Dictionary<string, object>(),
                Parameters = new Dictionary<string, object>(),
                WriteContextPack = s_ContextPack
            };
            s_ContextPack = false;
            if (EditorApplication.isPlaying)
            {
                context.Paused = EditorApplication.isPaused;
                context.Frame = Time.frameCount;
                context.TimeSeconds = Time.time;
                foreach (var pair in Schnapp.State)
                    context.State[pair.Key] = pair.Value;
                foreach (var pair in Schnapp.Parameters)
                    context.Parameters[pair.Key] = pair.Value;
            }
            return context;
        }

        /// <summary>
        /// The UnityEngine.Device APIs return simulated values while the Device Simulator is active and the
        /// regular ones otherwise, so a different device model means the capture came from the Simulator.
        /// </summary>
        static void ReadSimulator(CaptureContext context)
        {
            var simulatedModel = UnityEngine.Device.SystemInfo.deviceModel;
            if (string.IsNullOrEmpty(simulatedModel) || simulatedModel == SystemInfo.deviceModel)
                return;
            context.Simulated = true;
            context.Mode = "simulator";
            context.Device = simulatedModel;
            context.Orientation = UnityEngine.Device.Screen.orientation.ToString();
            float dpi = UnityEngine.Device.Screen.dpi;
            context.Dpi = dpi > 0f ? dpi : (float?)null;
        }

        /// <summary>Safe area converted to image pixels with a top-left origin; null when it covers the whole screen.</summary>
        static Rect? SafeAreaInImage(int supersample)
        {
            var area = UnityEngine.Device.Screen.safeArea;
            int screenWidth = UnityEngine.Device.Screen.width;
            int screenHeight = UnityEngine.Device.Screen.height;
            if (area.x <= 0 && area.y <= 0 && area.width >= screenWidth && area.height >= screenHeight)
                return null;
            float top = screenHeight - (area.y + area.height);
            return new Rect(area.x * supersample, top * supersample, area.width * supersample, area.height * supersample);
        }

        static string MatchPreset(SchnappSettings settings, int width, int height)
        {
            if (settings.presetId == GameViewPresetId)
                return GameViewPresetId;
            int expectedWidth, expectedHeight;
            if (settings.presetId == CustomPresetId)
            {
                expectedWidth = settings.customWidth;
                expectedHeight = settings.customHeight;
            }
            else
            {
                var preset = SchnappPresets.Find(settings.presetId);
                if (preset == null)
                    return GameViewPresetId;
                expectedWidth = preset.width;
                expectedHeight = preset.height;
            }
            if (width == expectedWidth && height == expectedHeight)
                return settings.presetId;
            Debug.LogWarning($"[Schnapp] Captured {width}x{height}, but the selected size is {expectedWidth}x{expectedHeight}. " +
                             "Set the Game view resolution (or supersampling) to match, or use Camera mode for exact sizes. Recorded as Game view size.");
            return GameViewPresetId;
        }

        internal static Camera FindCamera(string name)
        {
            var cameras = Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (!string.IsNullOrEmpty(name))
            {
                foreach (var camera in cameras)
                {
                    if (camera.name == name)
                        return camera;
                }
            }
            if (Camera.main != null)
                return Camera.main;
            return cameras.Length > 0 ? cameras[0] : null;
        }

        static void WriteFramed(Texture2D image, string path, CaptureContext context, SchnappSettings settings)
        {
            var result = SchnappFrame.Apply(image, settings);
            var framed = result.Texture;
            try
            {
                var bytes = framed.EncodeToPNG();
                var framedPath = SchnappThumbnails.FramedPath(path);
                File.WriteAllBytes(framedPath, bytes);
                context.Variants.Add(new JObj()
                    .Set("file", Path.GetFileName(framedPath))
                    .Set("role", "framed")
                    .Set("frame", result.FrameName)
                    .Set("format", "png")
                    .Set("width", framed.width)
                    .Set("height", framed.height)
                    .Set("sha256", SchnappRecord.Sha256Hex(bytes)));
            }
            finally
            {
                Object.DestroyImmediate(framed);
            }
        }

        static void Save(Texture2D image, CaptureContext context, SchnappSettings settings)
        {
            try
            {
                bool png = settings.format == ImageFormat.Png;
                var bytes = png ? image.EncodeToPNG() : image.EncodeToJPG(Mathf.Clamp(settings.jpgQuality, 1, 100));
                var folder = SchnappPaths.OutputFolder(settings);
                Directory.CreateDirectory(folder);
                var baseName = SchnappPaths.FileName(settings, context, image.width, image.height);
                var path = SchnappPaths.UniqueFile(folder, baseName, png ? ".png" : ".jpg");
                File.WriteAllBytes(path, bytes);

                if (settings.frameMode == FrameMode.Always || (settings.frameMode == FrameMode.SimulatorOnly && context.Simulated))
                    WriteFramed(image, path, context, settings);

                if (settings.profile != ExportProfile.Store)
                {
                    bool hasAlpha = png && image.format == TextureFormat.RGBA32;
                    var json = SchnappRecord.Build(context, settings, Path.GetFileName(path), bytes, image.width, image.height, hasAlpha);
                    File.WriteAllText(path + ".schnapp.json", json, new UTF8Encoding(false));
                }

                if (context.WriteContextPack)
                    SchnappContextPack.Write(path, context, settings);

                Debug.Log($"[Schnapp] Saved {image.width}x{image.height} capture: {path}");
                if (SchnappPaths.IsInsideAssets(path))
                    AssetDatabase.Refresh();
                if (settings.revealAfterCapture)
                    EditorUtility.RevealInFinder(path);
                Captured?.Invoke(path);
            }
            finally
            {
                Object.DestroyImmediate(image);
            }
        }
    }
}
