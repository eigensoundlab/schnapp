using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace Eigensoundlab.Schnapp.Editor
{
    internal static class SchnappPaths
    {
        public static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);

        public static string OutputFolder(SchnappSettings settings)
        {
            var folder = string.IsNullOrWhiteSpace(settings.outputFolder) ? SchnappSettings.DefaultFolder : settings.outputFolder.Trim();
            return Path.GetFullPath(Path.IsPathRooted(folder) ? folder : Path.Combine(ProjectRoot, folder));
        }

        /// <summary>Stores folders inside the project as project-relative paths, so settings work on other machines.</summary>
        public static string ToSettingsFolder(string absolute)
        {
            var root = Path.GetFullPath(ProjectRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var full = Path.GetFullPath(absolute);
            if (full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                return full.Substring(root.Length + 1).Replace('\\', '/');
            return full;
        }

        /// <summary>Expands {project} {scene} {label} {preset} {date} {time} {width} {height} {id}.</summary>
        public static string FileName(SchnappSettings settings, CaptureContext context, int width, int height)
        {
            var template = string.IsNullOrWhiteSpace(settings.fileNameTemplate) ? SchnappSettings.DefaultTemplate : settings.fileNameTemplate;
            var name = template
                .Replace("{project}", Application.productName ?? "")
                .Replace("{scene}", context.SceneName ?? "")
                .Replace("{label}", context.Label ?? "")
                .Replace("{preset}", context.PresetId ?? "")
                .Replace("{date}", context.CreatedAt.ToString("yyyyMMdd", CultureInfo.InvariantCulture))
                .Replace("{time}", context.CreatedAt.ToString("HHmmss", CultureInfo.InvariantCulture))
                .Replace("{width}", width.ToString(CultureInfo.InvariantCulture))
                .Replace("{height}", height.ToString(CultureInfo.InvariantCulture))
                .Replace("{id}", context.Id.ToString("N").Substring(0, 8));
            return Sanitize(name);
        }

        public static string UniqueFile(string folder, string baseName, string extension)
        {
            var path = Path.Combine(folder, baseName + extension);
            for (int n = 2; File.Exists(path); n++)
                path = Path.Combine(folder, baseName + "_" + n.ToString(CultureInfo.InvariantCulture) + extension);
            return path;
        }

        public static bool IsInsideAssets(string path)
        {
            var assets = Path.GetFullPath(Application.dataPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return Path.GetFullPath(path).StartsWith(assets + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Portable file names: letters, digits and . _ - only; spaces and other characters become '-'.</summary>
        internal static string Sanitize(string name)
        {
            var sb = new StringBuilder(name.Length);
            char last = '\0';
            foreach (char c in name)
            {
                char next = char.IsLetterOrDigit(c) || c == '.' || c == '_' || c == '-' ? c : '-';
                // Collapse runs left by empty tokens, e.g. "Level1__boss" or "--".
                if ((next == '_' || next == '-') && (last == '_' || last == '-'))
                    continue;
                sb.Append(next);
                last = next;
            }
            var result = sb.ToString().Trim('_', '-', '.');
            return result.Length == 0 ? "capture" : result;
        }
    }
}
