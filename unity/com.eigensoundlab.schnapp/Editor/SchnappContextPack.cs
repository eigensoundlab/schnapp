using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eigensoundlab.Schnapp.Editor
{
    /// <summary>
    /// Context pack: a Markdown file next to a capture with what someone (or an AI assistant) needs to understand
    /// the moment: environment, git state, selection with component values, scene outline, recent console
    /// warnings and errors, packages. Paths under the project and the home folder are shortened.
    /// The text is also copied to the clipboard.
    /// </summary>
    [InitializeOnLoad]
    internal static class SchnappContextPack
    {
        const int MaxLogs = 30;
        const int MaxProperties = 30;
        const int MaxHierarchyLines = 160;
        const int MaxHierarchyDepth = 4;

        struct LogEntry
        {
            public DateTime Time;
            public LogType Type;
            public string Message;
            public string Location;
        }

        static readonly List<LogEntry> s_Logs = new List<LogEntry>();

        static SchnappContextPack()
        {
            Application.logMessageReceived += OnLog;
        }

        static void OnLog(string message, string stackTrace, LogType type)
        {
            if (type == LogType.Log || message == null || message.StartsWith("[Schnapp]", StringComparison.Ordinal))
                return;
            s_Logs.Add(new LogEntry { Time = DateTime.Now, Type = type, Message = message, Location = FirstFrame(stackTrace) });
            if (s_Logs.Count > MaxLogs)
                s_Logs.RemoveAt(0);
        }

        public static void Write(string imagePath, CaptureContext context, SchnappSettings settings)
        {
            try
            {
                var text = Build(Path.GetFileName(imagePath), context);
                var path = Path.Combine(Path.GetDirectoryName(imagePath) ?? "", Path.GetFileNameWithoutExtension(imagePath) + ".context.md");
                File.WriteAllText(path, text, new UTF8Encoding(false));
                EditorGUIUtility.systemCopyBuffer = text;
                Debug.Log("[Schnapp] Context pack written and copied to the clipboard: " + path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[Schnapp] Couldn't write the context pack: " + e.Message);
            }
        }

        internal static string Build(string imageFile, CaptureContext context)
        {
            var sb = new StringBuilder();
            var scene = SceneManager.GetActiveScene();
            sb.Append("# Context: ").Append(Application.productName);
            if (scene.IsValid())
                sb.Append(" / ").Append(scene.name);
            sb.Append("\n\n");
            sb.Append("Captured ").Append(context.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture))
              .Append(" with Schnapp ").Append(SchnappRecord.ToolVersion()).Append(".\n\n");
            sb.Append("![capture](").Append(Uri.EscapeDataString(imageFile)).Append(")\n\n");

            AppendEnvironment(sb, context);
            AppendSelection(sb);
            AppendHierarchy(sb, scene);
            AppendConsole(sb);
            AppendPackages(sb);
            return Clean(sb.ToString());
        }

        static void AppendEnvironment(StringBuilder sb, CaptureContext context)
        {
            sb.Append("## Environment\n\n");
            Line(sb, "Unity", Application.unityVersion);
            Line(sb, "Render pipeline", UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline == null ? "Built-in" : UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.GetType().Name);
            Line(sb, "Graphics API", SystemInfo.graphicsDeviceType.ToString());
            Line(sb, "Build target", EditorUserBuildSettings.activeBuildTarget.ToString());
            Line(sb, "Play mode", EditorApplication.isPlaying ? (EditorApplication.isPaused ? "playing, paused" : "playing") : "edit mode");
            Line(sb, "Project", $"{Application.productName} {Application.version}");
            var git = SchnappGit.Read();
            if (git != null)
            {
                var commit = git.Commit != null && git.Commit.Length > 10 ? git.Commit.Substring(0, 10) : git.Commit;
                Line(sb, "Git", $"{git.Branch ?? "(detached)"} @ {commit}{(git.Dirty == true ? ", uncommitted changes" : "")}");
            }
            Line(sb, "Capture", $"{context.Mode}{(context.WindowTitle != null ? " (" + context.WindowTitle + ")" : "")}{(context.Label != null ? ", label " + context.Label : "")}");
            if (context.State != null && context.State.Count > 0)
            {
                var parts = new List<string>();
                foreach (var pair in context.State)
                    parts.Add($"{pair.Key}={Convert.ToString(pair.Value, CultureInfo.InvariantCulture)}");
                Line(sb, "Game state", string.Join(", ", parts));
            }
            sb.Append('\n');
        }

        static void AppendSelection(StringBuilder sb)
        {
            var selected = Selection.gameObjects;
            sb.Append("## Selection\n\n");
            if (selected == null || selected.Length == 0)
            {
                sb.Append("Nothing selected.\n\n");
                return;
            }
            int shown = 0;
            foreach (var go in selected)
            {
                if (go == null || shown++ >= 3)
                    break;
                sb.Append("### ").Append(PathOf(go.transform)).Append('\n');
                sb.Append("Active: ").Append(go.activeInHierarchy ? "yes" : "no")
                  .Append(" · Layer: ").Append(LayerMask.LayerToName(go.layer))
                  .Append(" · Tag: ").Append(go.tag).Append("\n\n");
                foreach (var component in go.GetComponents<Component>())
                {
                    if (component == null)
                    {
                        sb.Append("- **Missing script**\n");
                        continue;
                    }
                    sb.Append("- **").Append(component.GetType().Name).Append("**");
                    if (component is Behaviour behaviour && !behaviour.enabled)
                        sb.Append(" (disabled)");
                    sb.Append('\n');
                    AppendProperties(sb, component);
                }
                sb.Append('\n');
            }
            if (selected.Length > 3)
                sb.Append("(").Append(selected.Length - 3).Append(" more selected objects not listed.)\n\n");
        }

        static void AppendProperties(StringBuilder sb, Component component)
        {
            using (var serialized = new SerializedObject(component))
            {
                var property = serialized.GetIterator();
                bool enterChildren = true;
                int count = 0;
                while (property.NextVisible(enterChildren))
                {
                    enterChildren = false;
                    if (property.name == "m_Script")
                        continue;
                    if (count++ >= MaxProperties)
                    {
                        sb.Append("  - ...\n");
                        break;
                    }
                    sb.Append("  - ").Append(property.displayName).Append(": ").Append(ValueOf(property)).Append('\n');
                }
            }
        }

        static string ValueOf(SerializedProperty p)
        {
            var c = CultureInfo.InvariantCulture;
            switch (p.propertyType)
            {
                case SerializedPropertyType.Integer: return p.longValue.ToString(c);
                case SerializedPropertyType.Boolean: return p.boolValue ? "true" : "false";
                case SerializedPropertyType.Float: return p.doubleValue.ToString("G6", c);
                case SerializedPropertyType.String: return Quote(p.stringValue);
                case SerializedPropertyType.Color: return "#" + ColorUtility.ToHtmlStringRGBA(p.colorValue);
                case SerializedPropertyType.ObjectReference: return p.objectReferenceValue != null ? p.objectReferenceValue.name + " (" + p.objectReferenceValue.GetType().Name + ")" : "None";
                case SerializedPropertyType.LayerMask: return p.intValue.ToString(c);
                case SerializedPropertyType.Enum:
                    var names = p.enumDisplayNames;
                    return p.enumValueIndex >= 0 && p.enumValueIndex < names.Length ? names[p.enumValueIndex] : p.intValue.ToString(c);
                case SerializedPropertyType.Vector2: return p.vector2Value.ToString("G4");
                case SerializedPropertyType.Vector3: return p.vector3Value.ToString("G4");
                case SerializedPropertyType.Vector4: return p.vector4Value.ToString("G4");
                case SerializedPropertyType.Quaternion: return p.quaternionValue.eulerAngles.ToString("G4") + " (euler)";
                case SerializedPropertyType.Rect: return p.rectValue.ToString("G4");
                case SerializedPropertyType.Bounds: return p.boundsValue.ToString("G4");
                case SerializedPropertyType.Vector2Int: return p.vector2IntValue.ToString();
                case SerializedPropertyType.Vector3Int: return p.vector3IntValue.ToString();
                default:
                    if (p.isArray)
                        return $"[{p.arraySize} items]";
                    return p.hasVisibleChildren ? "{...}" : p.propertyType.ToString();
            }
        }

        static void AppendHierarchy(StringBuilder sb, Scene scene)
        {
            sb.Append("## Scene outline");
            if (scene.IsValid())
                sb.Append(" (").Append(scene.name).Append(')');
            sb.Append("\n\n");
            if (!scene.IsValid() || !scene.isLoaded)
            {
                sb.Append("No scene loaded.\n\n");
                return;
            }
            int lines = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (!AppendObject(sb, root.transform, 0, ref lines))
                    break;
            }
            sb.Append('\n');
        }

        static bool AppendObject(StringBuilder sb, Transform t, int depth, ref int lines)
        {
            if (lines >= MaxHierarchyLines)
            {
                sb.Append("- ... (outline truncated)\n");
                return false;
            }
            lines++;
            sb.Append(' ', depth * 2).Append("- ").Append(t.name);
            if (!t.gameObject.activeSelf)
                sb.Append(" (inactive)");
            if (depth + 1 >= MaxHierarchyDepth && t.childCount > 0)
            {
                sb.Append(" (+").Append(t.childCount).Append(" children)\n");
                return true;
            }
            sb.Append('\n');
            for (int i = 0; i < t.childCount; i++)
            {
                if (!AppendObject(sb, t.GetChild(i), depth + 1, ref lines))
                    return false;
            }
            return true;
        }

        static void AppendConsole(StringBuilder sb)
        {
            sb.Append("## Console: recent warnings and errors\n\n");
            if (s_Logs.Count == 0)
            {
                sb.Append("None since the last script reload.\n\n");
                return;
            }
            foreach (var log in s_Logs)
            {
                var kind = log.Type == LogType.Warning ? "Warning" : log.Type == LogType.Exception ? "Exception" : "Error";
                var message = log.Message.Length > 400 ? log.Message.Substring(0, 400) + "..." : log.Message;
                sb.Append("- **").Append(kind).Append("** ").Append(log.Time.ToString("HH:mm:ss", CultureInfo.InvariantCulture)).Append(": ")
                  .Append(message.Replace("\n", " ").Replace("\r", ""));
                if (!string.IsNullOrEmpty(log.Location))
                    sb.Append(" (`").Append(log.Location).Append("`)");
                sb.Append('\n');
            }
            sb.Append('\n');
        }

        static void AppendPackages(StringBuilder sb)
        {
            sb.Append("## Packages\n\n");
            var manifest = Path.Combine(SchnappPaths.ProjectRoot, "Packages", "manifest.json");
            try
            {
                var root = SchnappJson.Parse(File.ReadAllText(manifest)) as List<KeyValuePair<string, object>>;
                var dependencies = SchnappObsClient.Find(root, "dependencies") as List<KeyValuePair<string, object>>;
                if (dependencies == null || dependencies.Count == 0)
                {
                    sb.Append("None listed.\n");
                    return;
                }
                foreach (var pair in dependencies)
                {
                    var version = pair.Value as string ?? "";
                    if (version.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
                        version = "local";
                    sb.Append("- ").Append(pair.Key).Append(' ').Append(version).Append('\n');
                }
            }
            catch (Exception e) when (e is IOException || e is FormatException || e is UnauthorizedAccessException)
            {
                sb.Append("Couldn't read Packages/manifest.json.\n");
            }
        }

        // ---------------------------------------------------------------- helpers

        static void Line(StringBuilder sb, string key, string value)
        {
            if (!string.IsNullOrEmpty(value))
                sb.Append("- **").Append(key).Append(":** ").Append(value).Append('\n');
        }

        static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (var current = t; current != null; current = current.parent)
                parts.Insert(0, current.name);
            return string.Join(" / ", parts);
        }

        static string Quote(string s)
        {
            if (s == null)
                return "\"\"";
            if (s.Length > 120)
                s = s.Substring(0, 120) + "...";
            return "\"" + s.Replace("\n", " ") + "\"";
        }

        static string FirstFrame(string stackTrace)
        {
            if (string.IsNullOrEmpty(stackTrace))
                return null;
            foreach (var line in stackTrace.Split('\n'))
            {
                int at = line.LastIndexOf("(at ", StringComparison.Ordinal);
                if (at >= 0)
                    return line.Substring(at + 4).TrimEnd(')', ' ', '\r');
            }
            return null;
        }

        /// <summary>Shortens paths inside the project to "./" and the home folder to "~", so the pack can be shared.</summary>
        static string Clean(string text)
        {
            var root = SchnappPaths.ProjectRoot;
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            foreach (var path in new[] { root, home })
            {
                if (string.IsNullOrEmpty(path))
                    continue;
                var replacement = path == root ? "." : "~";
                text = text.Replace(path.Replace('\\', '/'), replacement).Replace(path.Replace('/', '\\'), replacement);
            }
            return text;
        }
    }
}
