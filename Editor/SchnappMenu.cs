using UnityEditor;
using UnityEditor.ShortcutManagement;
using UnityEngine;

namespace Eigensoundlab.Schnapp.Editor
{
    /// <summary>Menu items, the rebindable capture shortcut, and the bridge for runtime Schnapp.Capture calls.</summary>
    [InitializeOnLoad]
    internal static class SchnappMenu
    {
        internal const string ShortcutId = "Schnapp/Capture";
        internal const string RepositoryUrl = "https://github.com/eigensoundlab/schnapp";

        static SchnappMenu()
        {
            Schnapp.CaptureHandler = SchnappCapture.Capture;
        }

        // Ctrl+Shift+K on Windows/Linux, Cmd+Shift+K on macOS. Rebind in Edit > Shortcuts > Schnapp.
        [Shortcut(ShortcutId, KeyCode.K, ShortcutModifiers.Action | ShortcutModifiers.Shift)]
        static void CaptureShortcut() => EditorApplication.delayCall += () => SchnappCapture.Capture();

        [MenuItem("Tools/Schnapp/Capture", priority = 0)]
        static void CaptureMenu() => EditorApplication.delayCall += () => SchnappCapture.Capture();

        [MenuItem("Tools/Schnapp/Open Window", priority = 1)]
        static void OpenWindow() => SchnappWindow.Open();

        [MenuItem("Tools/Schnapp/Open Captures Folder", priority = 2)]
        static void OpenFolder()
        {
            var folder = SchnappPaths.OutputFolder(SchnappSettings.instance);
            System.IO.Directory.CreateDirectory(folder);
            EditorUtility.RevealInFinder(folder);
        }

        [MenuItem("Tools/Schnapp/About Schnapp", priority = 100)]
        static void About()
        {
            var message = $"Schnapp {SchnappRecord.ToolVersion()}\nCapture record spec {SchnappRecord.SpecVersion}\n\n" +
                          "Daniel Sandner, Eigensound (eigensound.com)\nORCID 0000-0002-1041-814X\n\nApache License 2.0";
            if (!EditorUtility.DisplayDialog("About Schnapp", message, "Close", "Open on GitHub"))
                Application.OpenURL(RepositoryUrl);
        }

        internal static string ShortcutLabel()
        {
            try
            {
                var binding = ShortcutManager.instance.GetShortcutBinding(ShortcutId).ToString();
                return string.IsNullOrEmpty(binding) ? null : binding;
            }
            catch (System.ArgumentException)
            {
                return null;
            }
        }
    }
}
