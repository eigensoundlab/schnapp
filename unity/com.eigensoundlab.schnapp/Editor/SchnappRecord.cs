using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Eigensoundlab.Schnapp.Editor
{
    /// <summary>What was known at the moment a capture was requested.</summary>
    internal sealed class CaptureContext
    {
        public Guid Id = Guid.NewGuid();
        public DateTimeOffset CreatedAt = DateTimeOffset.Now;
        public string Mode;
        public string Label;
        public string PresetId;
        public int Supersample = 1;
        public string SceneName;
        public string ScenePath;
        public Camera Camera;
        public bool? Paused;
        public int? Frame;
        public float? TimeSeconds;
        public Rect? SafeArea;
        public bool Simulated;
        public string Device;
        public string Orientation;
        public float? Dpi;
        public List<object> Variants = new List<object>();
        public List<string> CleanRules;
        public Dictionary<string, object> State;
        public Dictionary<string, object> Parameters;
        public List<object> Markers = new List<object>();
        public string WindowTitle;
        public bool WriteContextPack;
    }

    /// <summary>The captured file a record describes.</summary>
    internal sealed class MediaInfo
    {
        public string FileName;
        public string Kind = "image";
        public string Format;
        public int Width;
        public int Height;
        public bool? HasAlpha;
        public string ColorSpace;
        public string Sha256;
        public double? DurationSeconds;
    }

    /// <summary>Builds capture records (spec/capture-record.schema.json).</summary>
    internal static class SchnappRecord
    {
        public const string SpecVersion = "0.1";

        /// <summary>Package version, used when the package is imported into Assets/ (kept in sync with package.json by tools/validate_spec.py).</summary>
        public const string PackageVersion = "0.2.0";

        static readonly Regex s_Orcid = new Regex(@"^(?:https?://orcid\.org/)?(\d{4}-\d{4}-\d{4}-\d{3}[\dX])$", RegexOptions.IgnoreCase);

        public static string Build(CaptureContext c, SchnappSettings s, string fileName, byte[] bytes, int width, int height, bool hasAlpha)
        {
            return Build(c, s, new MediaInfo
            {
                FileName = fileName,
                Kind = "image",
                Format = s.format == ImageFormat.Png ? "png" : "jpg",
                Width = width,
                Height = height,
                HasAlpha = hasAlpha,
                ColorSpace = "sRGB",
                Sha256 = Sha256(bytes)
            });
        }

        public static string Build(CaptureContext c, SchnappSettings s, MediaInfo media)
        {
            int width = media.Width;
            int height = media.Height;
            var record = new JObj();

            var header = new JObj()
                .Set("specVersion", SpecVersion)
                .Set("id", c.Id.ToString("D"))
                .Set("createdAt", c.CreatedAt.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture))
                .Set("tool", new JObj().Set("name", "schnapp-unity").Set("version", ToolVersion()))
                .Set("profile", s.profile == ExportProfile.Devlog ? "devlog" : "archive");
            record.Set("schnapp", header);

            record.Set("media", new JObj()
                .Set("file", media.FileName)
                .Set("kind", media.Kind)
                .Set("format", media.Format)
                .Set("width", width > 0 ? (object)width : null)
                .Set("height", height > 0 ? (object)height : null)
                .Set("hasAlpha", media.HasAlpha)
                .Set("colorSpace", media.ColorSpace)
                .Set("durationSeconds", media.DurationSeconds)
                .Set("sha256", media.Sha256)
                .Set("variants", c.Variants));

            var capture = new JObj()
                .Set("mode", c.Mode)
                .Set("label", c.Label)
                .Set("window", c.WindowTitle)
                .Set("preset", c.PresetId)
                .Set("aspect", width > 0 && height > 0 ? Aspect(width, height) : null)
                .Set("supersample", c.Supersample)
                .Set("device", c.Device)
                .Set("simulated", c.Simulated ? (object)true : null)
                .Set("orientation", c.Orientation)
                .Set("dpi", c.Dpi)
                .Set("cleanRules", c.CleanRules)
                .Set("paused", c.Paused)
                .Set("frame", c.Frame)
                .Set("timeSeconds", c.TimeSeconds)
                .Set("markers", c.Markers);
            if (c.SafeArea.HasValue)
            {
                var r = c.SafeArea.Value;
                capture.Set("safeArea", new JObj().Set("x", r.x).Set("y", r.y).Set("width", r.width).Set("height", r.height));
            }
            record.Set("capture", capture);

            record.Set("environment", new JObj()
                .Set("engine", new JObj().Set("name", "Unity").Set("version", Application.unityVersion))
                .Set("renderPipeline", RenderPipelineName())
                .Set("graphicsApi", SystemInfo.graphicsDeviceType.ToString())
                .Set("buildTarget", EditorUserBuildSettings.activeBuildTarget.ToString())
                .Set("qualityLevel", QualityLevelName())
                .Set("inEditor", true));

            var target = EditorUserBuildSettings.activeBuildTarget;
            var project = new JObj()
                .Set("name", Application.productName)
                .Set("version", Application.version)
                .Set("build", BuildNumber(target))
                .Set("applicationId", ApplicationId(target));
            if (s.recordGit)
            {
                var git = SchnappGit.Read();
                if (git != null)
                {
                    project.Set("repository", git.Repository)
                        .Set("branch", git.Branch)
                        .Set("commit", git.Commit)
                        .Set("dirty", git.Dirty);
                }
            }
            record.Set("project", project);

            record.Set("scene", new JObj()
                .Set("name", c.SceneName)
                .Set("path", c.ScenePath)
                .Set("camera", CameraInfo(c.Camera))
                .Set("state", c.State));

            var creators = new List<object>();
            if (!string.IsNullOrWhiteSpace(s.creatorName))
            {
                creators.Add(new JObj()
                    .Set("name", s.creatorName.Trim())
                    .Set("orcid", NormalizeOrcid(s.creatorOrcid))
                    .Set("url", PublicHttpUrl(s.creatorUrl)));
            }
            record.Set("annotation", new JObj()
                .Set("title", s.title?.Trim())
                .Set("caption", s.caption?.Trim())
                .Set("alt", s.alt?.Trim())
                .Set("tags", SplitTags(s.tags))
                .Set("creators", creators)
                .Set("license", s.license?.Trim())
                .Set("language", s.language?.Trim()));

            record.Set("research", new JObj()
                .Set("experiment", s.experiment?.Trim())
                .Set("condition", s.condition?.Trim())
                .Set("parameters", c.Parameters));

            if (s.profile == ExportProfile.Devlog)
                ApplyDevlogProfile(record, header);

            return SchnappJson.Write(record);
        }

        static void ApplyDevlogProfile(JObj record, JObj header)
        {
            var stripped = new List<object>();
            if (record.Get("project") is JObj project)
            {
                if (project.Remove("commit"))
                    stripped.Add("/project/commit");
                if (project.Remove("dirty"))
                    stripped.Add("/project/dirty");
            }
            if (record.Remove("research"))
                stripped.Add("/research");
            header.Set("strippedFields", stripped);
        }

        static JObj CameraInfo(Camera camera)
        {
            if (camera == null)
                return null;
            var t = camera.transform;
            var info = new JObj()
                .Set("name", camera.name)
                .Set("position", t.position)
                .Set("rotation", t.rotation)
                .Set("projection", camera.orthographic ? "orthographic" : "perspective");
            if (camera.orthographic)
                info.Set("orthographicSize", camera.orthographicSize);
            else
                info.Set("fieldOfView", camera.fieldOfView);
            return info
                .Set("near", camera.nearClipPlane)
                .Set("far", camera.farClipPlane)
                .Set("coordinateSystem", "left-handed, Y-up (Unity)");
        }

        internal static string Aspect(int width, int height)
        {
            int a = width, b = height;
            while (b != 0)
            {
                int t = a % b;
                a = b;
                b = t;
            }
            return a <= 0 ? null : (width / a).ToString(CultureInfo.InvariantCulture) + ":" + (height / a).ToString(CultureInfo.InvariantCulture);
        }

        internal static string NormalizeOrcid(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;
            var match = s_Orcid.Match(value.Trim());
            return match.Success ? "https://orcid.org/" + match.Groups[1].Value.ToUpperInvariant() : null;
        }

        static string PublicHttpUrl(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;
            return Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
                ? uri.ToString()
                : null;
        }

        static List<object> SplitTags(string tags)
        {
            var list = new List<object>();
            if (string.IsNullOrWhiteSpace(tags))
                return list;
            foreach (var tag in tags.Split(','))
            {
                var trimmed = tag.Trim();
                if (trimmed.Length > 0 && !list.Contains(trimmed))
                    list.Add(trimmed);
            }
            return list;
        }

        /// <summary>Build number of the active build target, where the platform has one.</summary>
        static string BuildNumber(BuildTarget target)
        {
            switch (target)
            {
                case BuildTarget.iOS:
                    return PlayerSettings.iOS.buildNumber;
                case BuildTarget.tvOS:
                    return PlayerSettings.tvOS.buildNumber;
                case BuildTarget.StandaloneOSX:
                    return PlayerSettings.macOS.buildNumber;
                case BuildTarget.Android:
                    return PlayerSettings.Android.bundleVersionCode.ToString(CultureInfo.InvariantCulture);
                default:
                    return null;
            }
        }

        static string ApplicationId(BuildTarget target)
        {
            var group = BuildPipeline.GetBuildTargetGroup(target);
            if (group == BuildTargetGroup.Unknown)
                return null;
            return PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.FromBuildTargetGroup(group));
        }

        internal static string Sha256Hex(byte[] bytes) => Sha256(bytes);

        static string RenderPipelineName()
        {
            var asset = GraphicsSettings.currentRenderPipeline;
            if (asset == null)
                return "Built-in";
            var typeName = asset.GetType().Name;
            if (typeName.Contains("Universal"))
                return "URP";
            if (typeName.Contains("HDRenderPipeline"))
                return "HDRP";
            return typeName;
        }

        static string QualityLevelName()
        {
            var names = QualitySettings.names;
            int level = QualitySettings.GetQualityLevel();
            return level >= 0 && level < names.Length ? names[level] : null;
        }

        internal static string ToolVersion()
        {
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(SchnappRecord).Assembly);
            return package != null ? package.version : PackageVersion;
        }

        static string Sha256(byte[] bytes)
        {
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(bytes);
                var sb = new StringBuilder(hash.Length * 2);
                foreach (var b in hash)
                    sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }
    }
}
