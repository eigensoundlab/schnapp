using UnityEditor;
using UnityEngine;

namespace Eigensoundlab.Schnapp.Editor
{
    public enum CaptureMode
    {
        /// <summary>The Game view as rendered, including Screen Space Overlay UI. Play mode only.</summary>
        GameView,
        /// <summary>One camera rendered to an exact size. Works in Edit mode and while paused; no overlay UI.</summary>
        Camera
    }

    public enum ImageFormat
    {
        Png,
        Jpg
    }

    public enum ExportProfile
    {
        /// <summary>Full capture record.</summary>
        Archive,
        /// <summary>Capture record without commit, dirty flag and research data.</summary>
        Devlog,
        /// <summary>Image only, no capture record.</summary>
        Store
    }

    public enum FrameMode
    {
        Off,
        /// <summary>Only captures taken while the Device Simulator is active.</summary>
        SimulatorOnly,
        Always
    }

    /// <summary>Per-user Schnapp settings, stored in UserSettings/Schnapp.asset (not shared through version control).</summary>
    [FilePath("UserSettings/Schnapp.asset", FilePathAttribute.Location.ProjectFolder)]
    public sealed class SchnappSettings : ScriptableSingleton<SchnappSettings>
    {
        public const string DefaultFolder = "Schnapp Captures";
        public const string DefaultTemplate = "{scene}_{label}_{preset}_{date}-{time}";

        // Capture
        public CaptureMode mode = CaptureMode.GameView;
        public string presetId = SchnappCapture.GameViewPresetId;
        public int customWidth = 1920;
        public int customHeight = 1080;
        public int supersample = 1;
        public string cameraName = "";
        public LayerMask excludeLayers;

        // Output
        public ImageFormat format = ImageFormat.Png;
        public int jpgQuality = 95;
        public bool keepAlpha;
        public ExportProfile profile = ExportProfile.Archive;
        public string outputFolder = DefaultFolder;
        public string fileNameTemplate = DefaultTemplate;
        public bool recordGit = true;
        public bool revealAfterCapture;

        // Frame (writes an extra <name>.framed.png; the original keeps its exact size)
        public FrameMode frameMode = FrameMode.Off;
        public float frameBezelPercent = 3f;
        public float frameCornerPercent = 6f;
        public float frameMarginPercent = 4f;
        public Color frameColor = new Color(0.07f, 0.07f, 0.08f, 1f);
        public bool frameTransparentBackground = true;
        public Color frameBackground = Color.white;

        // Annotation
        public string title = "";
        public string caption = "";
        public string alt = "";
        public string tags = "";
        public string creatorName = "";
        public string creatorOrcid = "";
        public string creatorUrl = "";
        public string license = "CC-BY-4.0";
        public string language = "en";

        // Research
        public string experiment = "";
        public string condition = "";

        public void SaveSettings() => Save(true);
    }
}
