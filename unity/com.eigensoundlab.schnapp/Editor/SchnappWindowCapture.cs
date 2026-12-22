using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Eigensoundlab.Schnapp.Editor
{
    /// <summary>
    /// Captures an editor window (Scene view, Inspector, Hierarchy, Console, a tool window) as it appears on screen:
    /// the window is focused, repainted for a few editor frames so it is drawn and on top, then its content area
    /// is read from the screen. The tab header is not included.
    /// </summary>
    internal static class SchnappWindowCapture
    {
        const int SettleFrames = 4;

        /// <summary>Titles of the open editor windows, without duplicates, sorted.</summary>
        public static List<string> OpenWindowTitles()
        {
            return Resources.FindObjectsOfTypeAll<EditorWindow>()
                .Where(w => w != null && w.position.width >= 40 && w.position.height >= 40)
                .Select(Title)
                .Where(t => !string.IsNullOrEmpty(t))
                .Distinct()
                .OrderBy(t => t, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public static string Title(EditorWindow window) => window.titleContent != null ? window.titleContent.text : window.GetType().Name;

        /// <summary>The window with this title, or for an empty title the last focused window that isn't Schnapp's own.</summary>
        public static EditorWindow Find(string title)
        {
            var windows = Resources.FindObjectsOfTypeAll<EditorWindow>();
            if (!string.IsNullOrEmpty(title))
                return windows.FirstOrDefault(w => w != null && Title(w) == title);
            if (s_LastFocused != null)
                return s_LastFocused;
            return windows.FirstOrDefault(w => w != null && w.GetType().Name == "SceneView");
        }

        static EditorWindow s_LastFocused;

        [InitializeOnLoadMethod]
        static void TrackFocus()
        {
            EditorApplication.update += () =>
            {
                var focused = EditorWindow.focusedWindow;
                if (focused != null && !(focused is SchnappWindow) && !(focused is SchnappPreviewWindow))
                    s_LastFocused = focused;
            };
        }

        /// <summary>Focuses the window, waits until it has been drawn, then reads it from the screen.</summary>
        public static void Capture(EditorWindow window, Action<Texture2D> done)
        {
            window.Focus();
            window.Repaint();
            int frames = 0;
            EditorApplication.CallbackFunction tick = null;
            tick = () =>
            {
                if (window == null)
                {
                    EditorApplication.update -= tick;
                    done(null);
                    return;
                }
                if (++frames < SettleFrames)
                {
                    window.Repaint();
                    return;
                }
                EditorApplication.update -= tick;
                Texture2D texture = null;
                try
                {
                    texture = Grab(window);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
                done(texture);
            };
            EditorApplication.update += tick;
        }

        static Texture2D Grab(EditorWindow window)
        {
            // Window positions are in points; the screen is read in pixels.
            float scale = EditorGUIUtility.pixelsPerPoint;
            var area = window.position;
            int width = Mathf.Max(1, Mathf.RoundToInt(area.width * scale));
            int height = Mathf.Max(1, Mathf.RoundToInt(area.height * scale));
            var pixels = InternalEditorUtility.ReadScreenPixel(new Vector2(area.x * scale, area.y * scale), width, height);
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            texture.SetPixels(pixels);
            texture.Apply(false);
            return texture;
        }
    }
}
