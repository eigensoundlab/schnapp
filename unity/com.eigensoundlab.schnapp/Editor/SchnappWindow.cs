using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Eigensoundlab.Schnapp.Editor
{
    /// <summary>Window > Schnapp: settings, capture button and recent captures.</summary>
    public sealed class SchnappWindow : EditorWindow
    {
        const int ThumbWidth = 160;
        const int MaxThumbs = 12;

        static readonly int[] s_SupersampleValues = { 1, 2, 4 };
        static readonly string[] s_SupersampleLabels = { "1x", "2x", "4x" };

        sealed class Thumb
        {
            public string Path;
            public Texture2D Texture;
            public bool HasRecord;
        }

        readonly List<Thumb> m_Thumbs = new List<Thumb>();
        Vector2 m_Scroll;
        bool m_ShowOutput = true;
        bool m_ShowAnnotation = true;
        bool m_ShowResearch;
        bool m_ShowFrame;
        bool m_ShowObs;
        Thumb m_PendingDelete;
        bool m_PickFolder;
        bool m_PickFrame;

        [MenuItem("Window/Schnapp", priority = 3000)]
        public static void Open()
        {
            var window = GetWindow<SchnappWindow>();
            window.titleContent = new GUIContent("Schnapp");
            window.minSize = new Vector2(320, 360);
            window.Show();
        }

        void OnEnable()
        {
            SchnappCapture.Captured += OnCaptured;
            SchnappObs.Changed += Repaint;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            ReloadThumbs();
        }

        void OnDisable()
        {
            SchnappCapture.Captured -= OnCaptured;
            SchnappObs.Changed -= Repaint;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            ClearThumbs();
        }

        void OnPlayModeChanged(PlayModeStateChange change) => Repaint();

        // Captures can finish while this window is drawing; changing the list mid-layout breaks IMGUI,
        // so the new thumbnail is added after the current GUI pass.
        void OnCaptured(string path)
        {
            EditorApplication.delayCall += () =>
            {
                if (this == null)
                    return;
                m_Thumbs.Insert(0, LoadThumb(path));
                while (m_Thumbs.Count > MaxThumbs)
                {
                    DestroyThumb(m_Thumbs[m_Thumbs.Count - 1]);
                    m_Thumbs.RemoveAt(m_Thumbs.Count - 1);
                }
                Repaint();
            };
        }

        void OnGUI()
        {
            var settings = SchnappSettings.instance;
            m_Scroll = EditorGUILayout.BeginScrollView(m_Scroll);

            EditorGUI.BeginChangeCheck();
            DrawCaptureSettings(settings);
            DrawOutput(settings);
            DrawFrame(settings);
            DrawObs(settings);
            DrawAnnotation(settings);
            DrawResearch(settings);
            if (EditorGUI.EndChangeCheck())
                settings.SaveSettings();

            EditorGUILayout.Space();
            DrawCaptureButton(settings);
            EditorGUILayout.Space();
            DrawRecent(settings);
            DrawFooter();

            EditorGUILayout.EndScrollView();

            if (m_PickFrame)
            {
                m_PickFrame = false;
                PickFrame(settings);
                GUIUtility.ExitGUI();
            }

            if (m_PickFolder)
            {
                m_PickFolder = false;
                PickFolder(settings);
                GUIUtility.ExitGUI();
            }

            if (m_PendingDelete != null)
            {
                var thumb = m_PendingDelete;
                m_PendingDelete = null;
                DeleteCapture(thumb);
                GUIUtility.ExitGUI();
            }
        }

        void DrawCaptureSettings(SchnappSettings s)
        {
            EditorGUILayout.LabelField("Capture", EditorStyles.boldLabel);
            s.mode = (CaptureMode)EditorGUILayout.EnumPopup(
                new GUIContent("Mode", "Game View: what the Game view shows, including overlay UI (Play mode).\nCamera: one camera at an exact size (Edit mode, Play mode or paused; no Screen Space Overlay UI)."),
                s.mode);
            if (s.mode == CaptureMode.Camera)
                DrawCameraPopup(s);
            if (s.mode == CaptureMode.EditorWindow)
                DrawEditorWindowPopup(s);
            if (s.mode != CaptureMode.EditorWindow)
                DrawPresetPopup(s);
            if (s.mode != CaptureMode.EditorWindow && s.presetId == SchnappCapture.CustomPresetId)
            {
                s.customWidth = Mathf.Max(1, EditorGUILayout.IntField("Width", s.customWidth));
                s.customHeight = Mathf.Max(1, EditorGUILayout.IntField("Height", s.customHeight));
            }

            int index = Array.IndexOf(s_SupersampleValues, s.supersample);
            index = EditorGUILayout.Popup(new GUIContent("Supersample", "Render larger and scale down (Camera mode), or multiply the Game view size (Game View mode)."),
                Mathf.Max(0, index), s_SupersampleLabels);
            s.supersample = s_SupersampleValues[index];

            int concatenated = InternalEditorUtility.LayerMaskToConcatenatedLayersMask(s.excludeLayers);
            concatenated = EditorGUILayout.MaskField(new GUIContent("Hide layers", "Layers removed from every camera for the capture frame."),
                concatenated, InternalEditorUtility.layers);
            s.excludeLayers = InternalEditorUtility.ConcatenatedLayersMaskToLayerMask(concatenated);

            DrawSizeInfo(s);
        }

        void DrawCameraPopup(SchnappSettings s)
        {
            var names = Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Select(c => c.name).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToList();
            names.Insert(0, "Main camera");
            int index = string.IsNullOrEmpty(s.cameraName) ? 0 : names.IndexOf(s.cameraName);
            if (index < 0)
            {
                names.Add(s.cameraName + " (not in scene)");
                index = names.Count - 1;
            }
            int chosen = EditorGUILayout.Popup("Camera", index, names.ToArray());
            if (chosen != index)
                s.cameraName = chosen == 0 ? "" : names[chosen];
        }

        void DrawEditorWindowPopup(SchnappSettings s)
        {
            var titles = SchnappWindowCapture.OpenWindowTitles();
            titles.Insert(0, "Last focused window");
            int index = string.IsNullOrEmpty(s.editorWindowTitle) ? 0 : titles.IndexOf(s.editorWindowTitle);
            if (index < 0)
            {
                titles.Add(s.editorWindowTitle + " (not open)");
                index = titles.Count - 1;
            }
            int chosen = EditorGUILayout.Popup(new GUIContent("Window", "The editor window to capture, as shown on screen (without its tab)."), index, titles.ToArray());
            if (chosen != index)
                s.editorWindowTitle = chosen == 0 ? "" : titles[chosen];
            EditorGUILayout.HelpBox("Captures the window at its size on screen; the size preset doesn't apply. The window comes to the front for a moment. " +
                                    "Editor windows can show project names and paths: check before sharing.", MessageType.None);
        }

        void DrawPresetPopup(SchnappSettings s)
        {
            var ids = new List<string> { SchnappCapture.GameViewPresetId, SchnappCapture.CustomPresetId };
            var labels = new List<string> { "Game view size", "Custom size" };
            foreach (var group in SchnappPresets.Groups)
            {
                if (group.presets == null)
                    continue;
                foreach (var preset in group.presets)
                {
                    ids.Add(preset.id);
                    labels.Add($"{group.label}/{preset.label}  ({preset.width}x{preset.height})");
                }
            }
            int index = Mathf.Max(0, ids.IndexOf(s.presetId));
            index = EditorGUILayout.Popup("Size", index, labels.ToArray());
            s.presetId = ids[index];
        }

        void DrawSizeInfo(SchnappSettings s)
        {
            if (s.mode == CaptureMode.EditorWindow)
                return;
            if (s.mode == CaptureMode.GameView)
            {
                var gameView = Handles.GetMainGameViewSize();
                int width = Mathf.RoundToInt(gameView.x) * s.supersample;
                int height = Mathf.RoundToInt(gameView.y) * s.supersample;
                if (s.presetId != SchnappCapture.GameViewPresetId
                    && SchnappCapture.TryGetTargetSize(s, out int targetWidth, out int targetHeight, out _)
                    && (targetWidth != width || targetHeight != height))
                {
                    EditorGUILayout.HelpBox($"Output will be {width}x{height}, but the selected size is {targetWidth}x{targetHeight}. " +
                                            "Set the Game view resolution to match, or use Camera mode for exact sizes.", MessageType.Warning);
                }
                else
                {
                    EditorGUILayout.HelpBox($"Output: {width}x{height} (Game view {Mathf.RoundToInt(gameView.x)}x{Mathf.RoundToInt(gameView.y)} x {s.supersample}).", MessageType.None);
                }
                if (!EditorApplication.isPlaying)
                    EditorGUILayout.HelpBox("Enter Play mode to capture the Game view.", MessageType.Info);
                else if (EditorApplication.isPaused)
                    EditorGUILayout.HelpBox("Unpause to capture the Game view, or use Camera mode.", MessageType.Info);
            }
            else if (SchnappCapture.TryGetTargetSize(s, out int width, out int height, out _))
            {
                EditorGUILayout.HelpBox($"Output: {width}x{height}, rendered at {width * s.supersample}x{height * s.supersample}. " +
                                        "Screen Space Overlay UI isn't included in Camera mode.", MessageType.None);
            }
        }

        void DrawOutput(SchnappSettings s)
        {
            m_ShowOutput = EditorGUILayout.BeginFoldoutHeaderGroup(m_ShowOutput, "Output");
            if (m_ShowOutput)
            {
                s.format = (ImageFormat)EditorGUILayout.EnumPopup("Format", s.format);
                if (s.format == ImageFormat.Jpg)
                    s.jpgQuality = EditorGUILayout.IntSlider("JPG quality", s.jpgQuality, 1, 100);
                else
                    s.keepAlpha = EditorGUILayout.Toggle(new GUIContent("Keep alpha", "Off by default: stores such as the App Store reject images with an alpha channel."), s.keepAlpha);

                s.profile = (ExportProfile)EditorGUILayout.EnumPopup(
                    new GUIContent("Profile", "Archive: full capture record.\nDevlog: record without commit, dirty flag and research data.\nStore: image only, no record."),
                    s.profile);

                EditorGUILayout.BeginHorizontal();
                s.outputFolder = EditorGUILayout.TextField(new GUIContent("Folder", "Relative to the project folder, or absolute."), s.outputFolder);
                if (GUILayout.Button("...", GUILayout.Width(28)))
                    m_PickFolder = true; // handled after layout, outside the foldout group
                EditorGUILayout.EndHorizontal();

                s.fileNameTemplate = EditorGUILayout.TextField(
                    new GUIContent("File name", "Tokens: {project} {scene} {label} {preset} {date} {time} {width} {height} {id}"),
                    s.fileNameTemplate);
                s.recordGit = EditorGUILayout.Toggle(new GUIContent("Record git info", "Branch, commit, dirty flag and public repository URL."), s.recordGit);
                s.revealAfterCapture = EditorGUILayout.Toggle("Reveal after capture", s.revealAfterCapture);
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        void DrawAnnotation(SchnappSettings s)
        {
            m_ShowAnnotation = EditorGUILayout.BeginFoldoutHeaderGroup(m_ShowAnnotation, "Annotation");
            if (m_ShowAnnotation)
            {
                s.title = EditorGUILayout.TextField("Title", s.title);
                s.caption = TextArea("Caption", s.caption);
                s.alt = TextArea("Alt text", s.alt);
                s.tags = EditorGUILayout.TextField(new GUIContent("Tags", "Comma-separated."), s.tags);
                s.creatorName = EditorGUILayout.TextField("Creator", s.creatorName);
                s.creatorOrcid = EditorGUILayout.TextField(new GUIContent("ORCID", "e.g. 0000-0002-1041-814X"), s.creatorOrcid);
                if (!string.IsNullOrWhiteSpace(s.creatorOrcid) && SchnappRecord.NormalizeOrcid(s.creatorOrcid) == null)
                    EditorGUILayout.HelpBox("Not a valid ORCID iD; it won't be recorded.", MessageType.Warning);
                s.creatorUrl = EditorGUILayout.TextField("Creator URL", s.creatorUrl);
                s.license = EditorGUILayout.TextField(new GUIContent("Image license", "SPDX id, e.g. CC-BY-4.0, CC0-1.0."), s.license);
                s.language = EditorGUILayout.TextField(new GUIContent("Language", "BCP 47 tag of caption and alt text, e.g. en, cs."), s.language);
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        void DrawFrame(SchnappSettings s)
        {
            m_ShowFrame = EditorGUILayout.BeginFoldoutHeaderGroup(m_ShowFrame, "Frame");
            if (m_ShowFrame)
            {
                s.frameMode = (FrameMode)EditorGUILayout.EnumPopup(
                    new GUIContent("Add frame", "Writes an extra <name>.framed.png. The original keeps its exact size for stores."),
                    s.frameMode);
                using (new EditorGUI.DisabledScope(s.frameMode == FrameMode.Off))
                {
                    s.frameStyle = (FrameStyle)EditorGUILayout.EnumPopup(
                        new GUIContent("Style", "Generic: rounded frame drawn by Schnapp.\nCustom PNG: your own frame image with a transparent screen opening."),
                        s.frameStyle);
                    if (s.frameStyle == FrameStyle.Generic || s.frameStyle == FrameStyle.Window)
                    {
                        s.frameBezelPercent = EditorGUILayout.Slider(new GUIContent("Bezel", "Percent of the image's short side."), s.frameBezelPercent, 0f, 10f);
                        s.frameCornerPercent = EditorGUILayout.Slider(new GUIContent("Screen corners", "Corner radius, percent of the short side."), s.frameCornerPercent, 0f, 20f);
                        s.frameColor = EditorGUILayout.ColorField(new GUIContent("Frame color"), s.frameColor, true, false, false);
                        s.frameShading = EditorGUILayout.Toggle(new GUIContent("Shading", "Light from above and a soft edge highlight for a 3D look."), s.frameShading);
                    }
                    else
                    {
                        EditorGUILayout.BeginHorizontal();
                        s.customFramePath = EditorGUILayout.TextField(new GUIContent("Frame PNG", "Relative to the project folder, or absolute. Use frames whose license allows your use."), s.customFramePath);
                        if (GUILayout.Button("...", GUILayout.Width(28)))
                            m_PickFrame = true; // handled after layout
                        EditorGUILayout.EndHorizontal();
                        s.customFrameAutoRotate = EditorGUILayout.Toggle(new GUIContent("Auto-rotate", "Rotate the frame 90 degrees when its orientation differs from the capture's."), s.customFrameAutoRotate);
                        s.customFrameAutoDetect = EditorGUILayout.Toggle(new GUIContent("Detect screen area", "Find the transparent opening in the middle of the frame."), s.customFrameAutoDetect);
                        if (!s.customFrameAutoDetect)
                            s.customScreenRect = EditorGUILayout.RectIntField(new GUIContent("Screen area", "Pixels in the frame PNG as loaded, top-left origin."), s.customScreenRect);
                        EditorGUILayout.HelpBox("The capture is scaled to fill the screen area (cropped if the aspect differs) and drawn under the frame.", MessageType.None);
                    }

                    EditorGUILayout.LabelField("Promo styling", EditorStyles.miniBoldLabel);
                    s.frameMarginPercent = EditorGUILayout.Slider(new GUIContent("Margin", "Space around the device, percent of its short side."), s.frameMarginPercent, 0f, 20f);
                    s.frameShadow = EditorGUILayout.Toggle("Drop shadow", s.frameShadow);
                    if (s.frameShadow)
                    {
                        s.frameShadowOpacity = EditorGUILayout.Slider("Shadow opacity", s.frameShadowOpacity, 0f, 1f);
                        s.frameShadowBlurPercent = EditorGUILayout.Slider("Shadow softness", s.frameShadowBlurPercent, 0.5f, 10f);
                        s.frameShadowOffsetPercent = EditorGUILayout.Slider("Shadow offset", s.frameShadowOffsetPercent, 0f, 6f);
                    }
                    s.frameBackgroundMode = (FrameBackground)EditorGUILayout.EnumPopup(
                        new GUIContent("Background", "Transparent keeps alpha around the device, shadow included, for placing on web pages and slides. The framed copy is always a PNG."),
                        s.frameBackgroundMode);
                    if (s.frameBackgroundMode != FrameBackground.Transparent)
                        s.frameBackgroundTop = EditorGUILayout.ColorField(new GUIContent(s.frameBackgroundMode == FrameBackground.Gradient ? "Top color" : "Color"), s.frameBackgroundTop, true, false, false);
                    if (s.frameBackgroundMode == FrameBackground.Gradient)
                        s.frameBackgroundBottom = EditorGUILayout.ColorField(new GUIContent("Bottom color"), s.frameBackgroundBottom, true, false, false);
                }
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        void DrawObs(SchnappSettings s)
        {
            m_ShowObs = EditorGUILayout.BeginFoldoutHeaderGroup(m_ShowObs, "OBS");
            if (m_ShowObs)
            {
                EditorGUI.BeginChangeCheck();
                s.obsEnabled = EditorGUILayout.Toggle(new GUIContent("Use OBS", "Connect to OBS Studio 28+ through its built-in WebSocket server."), s.obsEnabled);
                using (new EditorGUI.DisabledScope(!s.obsEnabled))
                {
                    s.obsHost = EditorGUILayout.TextField("Host", s.obsHost);
                    s.obsPort = Mathf.Clamp(EditorGUILayout.IntField("Port", s.obsPort), 1, 65535);
                    var password = EditorGUILayout.PasswordField(
                        new GUIContent("Password", "From OBS: Tools > WebSocket Server Settings > Show Connect Info. Kept in this computer's EditorPrefs, not in the project."),
                        SchnappObs.Password);
                    if (password != SchnappObs.Password)
                        SchnappObs.Password = password;
                    s.obsAutoConnect = EditorGUILayout.Toggle(new GUIContent("Connect automatically", "Keep trying quietly every few seconds, so Schnapp connects whenever OBS is open."), s.obsAutoConnect);
                    s.obsRecordObsStarted = EditorGUILayout.Toggle(new GUIContent("Records for OBS recordings", "Also write a capture record for recordings started in OBS itself."), s.obsRecordObsStarted);
                    s.obsSourceName = EditorGUILayout.TextField(new GUIContent("Capture source", "Name of the OBS window or display capture that shows the Unity editor. Empty: the first one in the current scene."), s.obsSourceName);
                    s.obsFitBeforeRecording = EditorGUILayout.Toggle(new GUIContent("Fit before recording", "Run Fit to app area before each recording (the Game view flashes for about a second, before recording starts)."), s.obsFitBeforeRecording);
                }
                if (EditorGUI.EndChangeCheck())
                    SchnappObs.SettingsChanged();

                if (s.obsEnabled)
                {
                    var color = SchnappObs.Connected ? new Color(0.35f, 0.85f, 0.45f)
                        : SchnappObs.State == SchnappObs.ConnectionState.Connecting ? new Color(1f, 0.75f, 0.3f)
                        : new Color(0.6f, 0.6f, 0.6f);
                    var line = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight * 2);
                    EditorGUI.DrawRect(new Rect(line.x + 2, line.y + 5, 8, 8), color);
                    EditorGUI.LabelField(new Rect(line.x + 16, line.y, line.width - 16, line.height),
                        SchnappObs.Recording ? "Recording.  " + SchnappObs.StatusText : SchnappObs.StatusText, EditorStyles.wordWrappedMiniLabel);

                    EditorGUILayout.BeginHorizontal();
                    if (GUILayout.Button(SchnappObs.Connected ? "Disconnect" : "Connect", EditorStyles.miniButtonLeft))
                    {
                        if (SchnappObs.Connected)
                        {
                            s.obsAutoConnect = false; // otherwise it would reconnect a few seconds later
                            s.SaveSettings();
                            EditorApplication.delayCall += SchnappObs.Disconnect;
                        }
                        else
                        {
                            EditorApplication.delayCall += () => SchnappObs.Connect();
                        }
                    }
                    using (new EditorGUI.DisabledScope(!SchnappObs.Connected))
                    {
                        string size = SchnappCapture.TryGetTargetSize(s, out int w, out int h, out _) ? $" {w}x{h}" : "";
                        if (GUILayout.Button(new GUIContent("Match canvas" + size, "Set OBS's canvas and output resolution to the current Schnapp size."), EditorStyles.miniButtonMid))
                            EditorApplication.delayCall += SchnappObs.MatchCanvas;
                        if (GUILayout.Button(SchnappObs.Recording ? "Stop" : "Record", EditorStyles.miniButtonMid))
                        {
                            if (SchnappObs.Recording)
                                EditorApplication.delayCall += SchnappObs.StopRecording;
                            else
                                EditorApplication.delayCall += () => SchnappObs.StartRecording();
                        }
                        using (new EditorGUI.DisabledScope(!SchnappObs.Recording))
                        {
                            if (GUILayout.Button(new GUIContent("Mark", "Add a marker to the clip record (and an OBS chapter where the format supports it)."), EditorStyles.miniButtonRight))
                                EditorApplication.delayCall += () => SchnappObs.Mark("marker");
                        }
                    }
                    EditorGUILayout.EndHorizontal();

                    using (new EditorGUI.DisabledScope(!SchnappObs.Connected || SchnappObs.Fitting))
                    {
                        var fitLabel = SchnappObs.Fitting ? "Fitting..." : "Fit to app area";
                        if (GUILayout.Button(new GUIContent(fitLabel, "Crop and scale the OBS capture source so the canvas shows exactly the Game view's render area. " +
                                                                      "The Game view flashes magenta and green for about a second while Schnapp finds it."), GUILayout.Height(24)))
                            EditorApplication.delayCall += SchnappObs.FitToAppArea;
                    }

                    if (!SchnappObs.Connected)
                        EditorGUILayout.HelpBox("In OBS: Tools > WebSocket Server Settings > Enable WebSocket server, then press Apply. Show Connect Info gives the password. If OBS runs on this computer, keep host 127.0.0.1.", MessageType.None);
                    EditorGUILayout.HelpBox("Add a window or display capture of the Unity editor in OBS, keep the Game view or Simulator visible, then press Fit to app area. Fit again after moving or resizing the Game view.", MessageType.None);
                }
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        void PickFrame(SchnappSettings s)
        {
            var current = string.IsNullOrEmpty(s.customFramePath) ? SchnappPaths.ProjectRoot : System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(System.IO.Path.Combine(SchnappPaths.ProjectRoot, s.customFramePath)));
            var picked = EditorUtility.OpenFilePanel("Frame PNG", current, "png");
            if (string.IsNullOrEmpty(picked))
                return;
            s.customFramePath = SchnappPaths.ToSettingsFolder(picked);
            s.SaveSettings();
        }

        void DrawFooter()
        {
            EditorGUILayout.Space();
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label($"Schnapp {SchnappRecord.ToolVersion()}  ·  spec {SchnappRecord.SpecVersion}", EditorStyles.miniLabel);
            GUILayout.FlexibleSpace();
            if (EditorGUILayout.LinkButton(new GUIContent("Cite", "doi.org/" + SchnappMenu.ConceptDoi + " (all versions)")))
                Application.OpenURL("https://doi.org/" + SchnappMenu.ConceptDoi);
            if (EditorGUILayout.LinkButton("Docs"))
                Application.OpenURL(SchnappMenu.RepositoryUrl + "/tree/main/unity/com.eigensoundlab.schnapp#readme");
            if (EditorGUILayout.LinkButton("eigensound.com"))
                Application.OpenURL("https://eigensound.com");
            EditorGUILayout.EndHorizontal();
        }

        static string TextArea(string label, string value)
        {
            EditorGUILayout.LabelField(label);
            return EditorGUILayout.TextArea(value ?? "", EditorStyles.textArea, GUILayout.MinHeight(36));
        }

        void PickFolder(SchnappSettings s)
        {
            var picked = EditorUtility.OpenFolderPanel("Schnapp captures folder", SchnappPaths.OutputFolder(s), "");
            if (string.IsNullOrEmpty(picked))
                return;
            s.outputFolder = SchnappPaths.ToSettingsFolder(picked);
            s.SaveSettings();
            ReloadThumbs();
        }

        void DrawResearch(SchnappSettings s)
        {
            m_ShowResearch = EditorGUILayout.BeginFoldoutHeaderGroup(m_ShowResearch, "Research");
            if (m_ShowResearch)
            {
                s.experiment = EditorGUILayout.TextField("Experiment", s.experiment);
                s.condition = EditorGUILayout.TextField("Condition", s.condition);
                EditorGUILayout.HelpBox("Parameters come from code: Schnapp.SetParameter(\"seed\", 42).", MessageType.None);
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        void DrawCaptureButton(SchnappSettings s)
        {
            bool blocked = s.mode == CaptureMode.GameView && (!EditorApplication.isPlaying || EditorApplication.isPaused);
            var shortcut = SchnappMenu.ShortcutLabel();
            var label = shortcut == null ? "Schnapp!" : $"Schnapp!   ({shortcut})";
            using (new EditorGUI.DisabledScope(blocked))
            {
                if (GUILayout.Button(label, GUILayout.Height(32)))
                    EditorApplication.delayCall += () => SchnappCapture.Capture(); // run outside the GUI pass
                if (GUILayout.Button(new GUIContent("Schnapp with context pack",
                        "Capture, and write <name>.context.md next to it (environment, selection, scene outline, recent console errors, packages), copied to the clipboard for an issue or an AI assistant."),
                        EditorStyles.miniButton))
                    EditorApplication.delayCall += () => SchnappCapture.CaptureWithContext();
            }
        }

        void DrawRecent(SchnappSettings s)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Recent captures", EditorStyles.boldLabel);
            if (GUILayout.Button("Open folder", EditorStyles.miniButton, GUILayout.Width(80)))
            {
                var folder = SchnappPaths.OutputFolder(s);
                Directory.CreateDirectory(folder);
                EditorUtility.RevealInFinder(folder);
            }
            if (GUILayout.Button("Refresh", EditorStyles.miniButton, GUILayout.Width(60)))
            {
                ReloadThumbs();
                GUIUtility.ExitGUI();
            }
            EditorGUILayout.EndHorizontal();

            if (m_Thumbs.Count == 0)
            {
                EditorGUILayout.HelpBox("No captures yet.", MessageType.None);
                return;
            }
            EditorGUILayout.LabelField("Click a capture to preview it with its metadata. Double-click opens it in your default app.", EditorStyles.wordWrappedMiniLabel);

            int perRow = Mathf.Max(1, Mathf.FloorToInt((position.width - 24) / (ThumbWidth + 8)));
            for (int i = 0; i < m_Thumbs.Count; i += perRow)
            {
                EditorGUILayout.BeginHorizontal();
                for (int j = i; j < Mathf.Min(i + perRow, m_Thumbs.Count); j++)
                    DrawThumb(m_Thumbs[j]);
                GUILayout.FlexibleSpace();
                EditorGUILayout.EndHorizontal();
            }
        }

        void DrawThumb(Thumb thumb)
        {
            EditorGUILayout.BeginVertical(GUILayout.Width(ThumbWidth));
            var rect = GUILayoutUtility.GetRect(ThumbWidth, ThumbWidth * 0.75f, GUILayout.Width(ThumbWidth), GUILayout.Height(ThumbWidth * 0.75f));
            if (thumb.Texture != null)
                GUI.DrawTexture(rect, thumb.Texture, ScaleMode.ScaleToFit);
            else
                EditorGUI.DrawRect(rect, new Color(0f, 0f, 0f, 0.2f));
            EditorGUIUtility.AddCursorRect(rect, MouseCursor.Zoom);
            var e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && rect.Contains(e.mousePosition))
            {
                var path = thumb.Path;
                if (e.clickCount == 2)
                    EditorUtility.OpenWithDefaultApp(path);
                else
                    EditorApplication.delayCall += () => SchnappPreviewWindow.Open(path);
                e.Use();
            }
            GUILayout.Label(new GUIContent(Path.GetFileName(thumb.Path), thumb.Path), EditorStyles.miniLabel, GUILayout.Width(ThumbWidth));
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent("Folder", "Show the image in Explorer / Finder."), EditorStyles.miniButtonLeft))
                EditorUtility.RevealInFinder(thumb.Path);
            if (thumb.HasRecord && GUILayout.Button(new GUIContent("Meta", "Open the capture record (.schnapp.json) in your default app."), EditorStyles.miniButtonMid))
                EditorUtility.OpenWithDefaultApp(thumb.Path + ".schnapp.json");
            if (GUILayout.Button(new GUIContent("Delete", "Delete the image, its framed copy and its capture record."), EditorStyles.miniButtonRight))
                m_PendingDelete = thumb;
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }

        void DeleteCapture(Thumb thumb)
        {
            var name = Path.GetFileName(thumb.Path);
            if (!EditorUtility.DisplayDialog("Delete capture", $"Delete {name}, its framed copy and its capture record? This can't be undone.", "Delete", "Cancel"))
                return;
            try
            {
                File.Delete(thumb.Path);
                if (File.Exists(thumb.Path + ".schnapp.json"))
                    File.Delete(thumb.Path + ".schnapp.json");
                var framed = SchnappThumbnails.FramedPath(thumb.Path);
                if (File.Exists(framed))
                    File.Delete(framed);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[Schnapp] Couldn't delete " + thumb.Path + ": " + e.Message);
                return;
            }
            DestroyThumb(thumb);
            m_Thumbs.Remove(thumb);
            Repaint();
        }

        void ReloadThumbs()
        {
            ClearThumbs();
            var folder = SchnappPaths.OutputFolder(SchnappSettings.instance);
            if (!Directory.Exists(folder))
                return;
            var files = new DirectoryInfo(folder).GetFiles()
                .Where(f => SchnappThumbnails.IsCaptureImage(f.Name))
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .Take(MaxThumbs);
            foreach (var file in files)
                m_Thumbs.Add(LoadThumb(file.FullName));
        }

        static Thumb LoadThumb(string path) => new Thumb
        {
            Path = path,
            Texture = SchnappThumbnails.Load(path, ThumbWidth * 2),
            HasRecord = File.Exists(path + ".schnapp.json")
        };

        void ClearThumbs()
        {
            foreach (var thumb in m_Thumbs)
                DestroyThumb(thumb);
            m_Thumbs.Clear();
        }

        static void DestroyThumb(Thumb thumb)
        {
            if (thumb.Texture != null)
                DestroyImmediate(thumb.Texture);
            thumb.Texture = null;
        }

    }
}
