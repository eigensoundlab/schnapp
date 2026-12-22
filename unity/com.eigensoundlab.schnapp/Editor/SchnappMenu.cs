using UnityEditor;
using UnityEditor.ShortcutManagement;
using UnityEngine;


namespace Eigensoundlab.Schnapp.Editor
{
    /// <summary>Menu items, the rebindable capture shortcut, and the bridge for runtime Schnapp.Capture calls.</summary>
    [InitializeOnLoad]
    internal static class SchnappMenu
    {
        // The capture hotkey is a main menu shortcut (%#k = Ctrl/Cmd+Shift+K). Unlike global [Shortcut]s, menu
        // shortcuts also work while the Game view has focus in Play mode (unless the Game view's
        // "Unity Shortcuts" toggle is off). Rebind it in Edit > Shortcuts > Main Menu > Tools > Schnapp.
        internal const string ShortcutId = "Main Menu/Tools/Schnapp/Capture";
        internal const string RepositoryUrl = "https://github.com/eigensoundlab/schnapp";
        internal const string ConceptDoi = "10.5281/zenodo.25169098";

        static SchnappMenu()
        {
            Schnapp.CaptureHandler = SchnappCapture.Capture;
        }

        [MenuItem("Tools/Schnapp/Capture %#k", priority = 0)]
        static void CaptureMenu() => EditorApplication.delayCall += () => SchnappCapture.Capture();

        [MenuItem("Tools/Schnapp/Capture with Context Pack", priority = 1)]
        static void CaptureContextMenu() => EditorApplication.delayCall += () => SchnappCapture.CaptureWithContext();

        [MenuItem("Tools/Schnapp/Promo Composer (Latest Capture)", priority = 3)]
        static void PromoMenu() => EditorApplication.delayCall += () => SchnappPromo.Open(SchnappPromo.LatestCapture());

        [MenuItem("Tools/Schnapp/Open Window", priority = 1)]
        static void OpenWindow() => SchnappWindow.Open();

        [MenuItem("Tools/Schnapp/Open Captures Folder", priority = 2)]
        static void OpenFolder()
        {
            var folder = SchnappPaths.OutputFolder(SchnappSettings.instance);
            System.IO.Directory.CreateDirectory(folder);
            EditorUtility.RevealInFinder(folder);
        }

        [MenuItem("Tools/Schnapp/OBS/Start Recording", priority = 20)]
        static void ObsStart() => EditorApplication.delayCall += () => SchnappObs.StartRecording();

        [MenuItem("Tools/Schnapp/OBS/Stop Recording", priority = 21)]
        static void ObsStop() => EditorApplication.delayCall += SchnappObs.StopRecording;

        [MenuItem("Tools/Schnapp/OBS/Add Marker", priority = 22)]
        static void ObsMark() => EditorApplication.delayCall += () => SchnappObs.Mark("marker");

        [MenuItem("Tools/Schnapp/OBS/Fit to App Area", priority = 24)]
        static void ObsFit() => EditorApplication.delayCall += SchnappObs.FitToAppArea;

        [MenuItem("Tools/Schnapp/OBS/Match OBS Canvas", priority = 23)]
        static void ObsMatch() => EditorApplication.delayCall += SchnappObs.MatchCanvas;

        [MenuItem("Tools/Schnapp/About Schnapp", priority = 100)]
        static void About()
        {
            var message = $"Schnapp {SchnappRecord.ToolVersion()}\nCapture record spec {SchnappRecord.SpecVersion}\n\n" +
                          "Daniel Sandner, Eigensound (eigensound.com)\nORCID 0000-0002-1041-814X\n\n" +
                          "Cite: doi.org/" + ConceptDoi + " (all versions)\nApache License 2.0";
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
