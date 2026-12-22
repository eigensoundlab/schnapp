using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Eigensoundlab.Schnapp.Editor
{
    /// <summary>Shows one capture with its capture record. Opened by clicking a thumbnail in Window > Schnapp.</summary>
    public sealed class SchnappPreviewWindow : EditorWindow
    {
        const int PreviewMaxWidth = 2048;

        string m_Path;
        Texture2D m_Texture;
        bool m_ShowFramed;
        bool m_HasFramed;
        string m_ImageInfo;
        string m_MetaError;
        readonly List<KeyValuePair<string, string>> m_Meta = new List<KeyValuePair<string, string>>();
        Vector2 m_Scroll;
        GUIStyle m_ValueStyle;

        public static void Open(string imagePath)
        {
            var window = GetWindow<SchnappPreviewWindow>(false, "Schnapp Preview", true);
            window.minSize = new Vector2(320, 300);
            window.Load(imagePath);
            window.Show();
        }

        void OnDisable() => DestroyTexture();

        void Load(string path)
        {
            m_Path = path;
            m_HasFramed = File.Exists(SchnappThumbnails.FramedPath(path));
            if (!m_HasFramed)
                m_ShowFramed = false;
            LoadTexture();
            LoadMeta();
            Repaint();
        }

        void LoadTexture()
        {
            DestroyTexture();
            var path = m_ShowFramed ? SchnappThumbnails.FramedPath(m_Path) : m_Path;
            m_Texture = SchnappThumbnails.Load(path, PreviewMaxWidth);
            try
            {
                var file = new FileInfo(path);
                m_ImageInfo = file.Exists ? $"{Path.GetFileName(path)}   {SizeLabel(file.Length)}" : "File not found";
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                m_ImageInfo = null;
            }
        }

        void LoadMeta()
        {
            m_Meta.Clear();
            m_MetaError = null;
            var recordPath = m_Path + ".schnapp.json";
            if (!File.Exists(recordPath))
            {
                m_MetaError = "No capture record (taken with the Store profile, or outside Schnapp).";
                return;
            }
            try
            {
                Flatten(SchnappJson.Parse(File.ReadAllText(recordPath)), "", m_Meta);
            }
            catch (Exception e) when (e is IOException || e is FormatException || e is UnauthorizedAccessException)
            {
                m_MetaError = "Couldn't read the capture record: " + e.Message;
            }
        }

        void DestroyTexture()
        {
            if (m_Texture != null)
                DestroyImmediate(m_Texture);
            m_Texture = null;
        }

        void OnGUI()
        {
            if (string.IsNullOrEmpty(m_Path))
            {
                EditorGUILayout.HelpBox("Click a capture in Window > Schnapp to preview it here.", MessageType.Info);
                return;
            }

            DrawToolbar();

            float imageHeight = Mathf.Max(140f, position.height * 0.55f);
            var rect = GUILayoutUtility.GetRect(position.width, imageHeight, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(rect, new Color(0.12f, 0.12f, 0.12f));
            if (m_Texture != null)
                GUI.DrawTexture(new Rect(rect.x + 4, rect.y + 4, rect.width - 8, rect.height - 8), m_Texture, ScaleMode.ScaleToFit, true);
            else
                GUI.Label(rect, "Image not available", EditorStyles.centeredGreyMiniLabel);
            if (m_ImageInfo != null)
                EditorGUILayout.LabelField(m_ImageInfo, EditorStyles.miniLabel);

            DrawMeta();
        }

        void DrawToolbar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            GUILayout.Label(Path.GetFileName(m_Path), EditorStyles.toolbarButton);
            GUILayout.FlexibleSpace();
            if (m_HasFramed)
            {
                bool framed = GUILayout.Toggle(m_ShowFramed, new GUIContent("Framed", "Switch between the original and the framed copy."), EditorStyles.toolbarButton);
                if (framed != m_ShowFramed)
                {
                    m_ShowFramed = framed;
                    LoadTexture();
                }
            }
            var current = m_ShowFramed ? SchnappThumbnails.FramedPath(m_Path) : m_Path;
            if (GUILayout.Button(new GUIContent("Open", "Open the image in your default app."), EditorStyles.toolbarButton))
                EditorUtility.OpenWithDefaultApp(current);
            if (GUILayout.Button(new GUIContent("Folder", "Show the file in Explorer / Finder."), EditorStyles.toolbarButton))
                EditorUtility.RevealInFinder(current);
            using (new EditorGUI.DisabledScope(!File.Exists(m_Path + ".schnapp.json")))
            {
                if (GUILayout.Button(new GUIContent("Meta", "Open the capture record (.schnapp.json) in your default app."), EditorStyles.toolbarButton))
                    EditorUtility.OpenWithDefaultApp(m_Path + ".schnapp.json");
            }
            if (GUILayout.Button(new GUIContent("Promo", "Open the promo composer in your browser: cover and social images from this capture (1280x640, 1920x1080, 630x500)."), EditorStyles.toolbarButton))
            {
                var path = m_Path;
                EditorApplication.delayCall += () => SchnappPromo.Open(path);
            }
            if (GUILayout.Button(new GUIContent("Reload", "Reload image and record from disk."), EditorStyles.toolbarButton))
                Load(m_Path);
            EditorGUILayout.EndHorizontal();
        }

        void DrawMeta()
        {
            if (m_ValueStyle == null)
                m_ValueStyle = new GUIStyle(EditorStyles.label) { wordWrap = true };

            m_Scroll = EditorGUILayout.BeginScrollView(m_Scroll);
            if (m_MetaError != null)
            {
                EditorGUILayout.HelpBox(m_MetaError, MessageType.None);
            }
            else
            {
                string section = null;
                float keyWidth = Mathf.Clamp(position.width * 0.35f, 110f, 220f);
                foreach (var item in m_Meta)
                {
                    int dot = item.Key.IndexOf('.');
                    var top = dot < 0 ? item.Key : item.Key.Substring(0, dot);
                    if (top != section)
                    {
                        section = top;
                        EditorGUILayout.Space(4);
                        EditorGUILayout.LabelField(top, EditorStyles.boldLabel);
                    }
                    var key = dot < 0 ? item.Key : item.Key.Substring(dot + 1);
                    float height = m_ValueStyle.CalcHeight(new GUIContent(item.Value), Mathf.Max(60f, position.width - keyWidth - 30f));
                    EditorGUILayout.BeginHorizontal();
                    EditorGUILayout.LabelField(key, EditorStyles.miniLabel, GUILayout.Width(keyWidth));
                    EditorGUILayout.SelectableLabel(item.Value, m_ValueStyle, GUILayout.Height(Mathf.Max(EditorGUIUtility.singleLineHeight, height)));
                    EditorGUILayout.EndHorizontal();
                }
            }
            EditorGUILayout.EndScrollView();
        }

        static void Flatten(object value, string prefix, List<KeyValuePair<string, string>> output)
        {
            if (value is List<KeyValuePair<string, object>> obj)
            {
                foreach (var item in obj)
                    Flatten(item.Value, prefix.Length == 0 ? item.Key : prefix + "." + item.Key, output);
                return;
            }
            if (value is List<object> list)
            {
                bool simple = true;
                foreach (var item in list)
                {
                    if (item is IList || item is List<KeyValuePair<string, object>>)
                        simple = false;
                }
                if (simple)
                {
                    var parts = new List<string>();
                    foreach (var item in list)
                        parts.Add(Format(item));
                    output.Add(new KeyValuePair<string, string>(prefix, string.Join(", ", parts)));
                    return;
                }
                for (int i = 0; i < list.Count; i++)
                    Flatten(list[i], prefix + "[" + i.ToString(CultureInfo.InvariantCulture) + "]", output);
                return;
            }
            output.Add(new KeyValuePair<string, string>(prefix, Format(value)));
        }

        static string Format(object value)
        {
            switch (value)
            {
                case null: return "null";
                case bool b: return b ? "true" : "false";
                case double d: return Math.Round(d, 4).ToString("G", CultureInfo.InvariantCulture);
                default: return Convert.ToString(value, CultureInfo.InvariantCulture);
            }
        }

        static string SizeLabel(long bytes)
        {
            if (bytes >= 1024 * 1024)
                return (bytes / (1024f * 1024f)).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
            return (bytes / 1024f).ToString("0", CultureInfo.InvariantCulture) + " KB";
        }
    }
}
