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
        Thumb m_PendingDelete;
        bool m_PickFolder;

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
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            ReloadThumbs();
        }

        void OnDisable()
        {
            SchnappCapture.Captured -= OnCaptured;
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
            DrawAnnotation(settings);
            DrawResearch(settings);
            if (EditorGUI.EndChangeCheck())
                settings.SaveSettings();

            EditorGUILayout.Space();
            DrawCaptureButton(settings);
            EditorGUILayout.Space();
            DrawRecent(settings);

            EditorGUILayout.EndScrollView();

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
            DrawPresetPopup(s);
            if (s.presetId == SchnappCapture.CustomPresetId)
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
                    new GUIContent("Add frame", "Writes an extra <name>.framed.png with a generic device frame. The original keeps its exact size for stores."),
                    s.frameMode);
                using (new EditorGUI.DisabledScope(s.frameMode == FrameMode.Off))
                {
                    s.frameBezelPercent = EditorGUILayout.Slider(new GUIContent("Bezel", "Percent of the image's short side."), s.frameBezelPercent, 0f, 10f);
                    s.frameCornerPercent = EditorGUILayout.Slider(new GUIContent("Screen corners", "Corner radius, percent of the short side."), s.frameCornerPercent, 0f, 20f);
                    s.frameMarginPercent = EditorGUILayout.Slider(new GUIContent("Margin", "Space around the frame, percent of the short side."), s.frameMarginPercent, 0f, 15f);
                    s.frameColor = EditorGUILayout.ColorField(new GUIContent("Frame color"), s.frameColor, true, false, false);
                    s.frameTransparentBackground = EditorGUILayout.Toggle("Transparent margin", s.frameTransparentBackground);
                    if (!s.frameTransparentBackground)
                        s.frameBackground = EditorGUILayout.ColorField(new GUIContent("Margin color"), s.frameBackground, true, false, false);
                }
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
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
