using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Eigensoundlab.Schnapp.Editor
{
    /// <summary>
    /// Promo composer: writes <c>&lt;image&gt;.promo.html</c> next to a capture, with the image and its capture record
    /// embedded, and opens it in the browser. The page lays out cover and social images (game, editor tool, library,
    /// web app templates) and exports PNGs at 1280x640, 1920x1080 and 630x500. It runs offline; nothing is uploaded.
    /// </summary>
    public static class SchnappPromo
    {
        // GUID of Composer/composer.html.meta: found whether the package is in Packages/ or imported into Assets/.
        const string ComposerGuid = "3c3ceddb860e40f2bcf67f58f7375cb2";
        const string Placeholder = "__SCHNAPP_DATA__";

        public static void Open(string imagePath)
        {
            if (string.IsNullOrEmpty(imagePath) || !File.Exists(imagePath))
            {
                Debug.LogWarning("[Schnapp] No capture to compose. Take a capture first.");
                return;
            }
            var templatePath = AssetDatabase.GUIDToAssetPath(ComposerGuid);
            var template = string.IsNullOrEmpty(templatePath) ? null : AssetDatabase.LoadAssetAtPath<TextAsset>(templatePath);
            if (template == null || template.text.IndexOf(Placeholder, StringComparison.Ordinal) < 0)
            {
                Debug.LogWarning("[Schnapp] The promo composer page is missing from the package.");
                return;
            }

            try
            {
                var json = Data(imagePath).Replace("</", "<\\/"); // keep the JSON from closing its <script> tag
                var html = template.text.Replace(Placeholder, json);
                var dir = Path.GetDirectoryName(imagePath) ?? "";
                var output = Path.Combine(dir, Path.GetFileNameWithoutExtension(imagePath) + ".promo.html");
                File.WriteAllText(output, html, new UTF8Encoding(false));
                Application.OpenURL(new Uri(output).AbsoluteUri);
                Debug.Log("[Schnapp] Promo composer opened in your browser: " + output);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[Schnapp] Couldn't write the promo page: " + e.Message);
            }
        }

        /// <summary>The newest capture in the captures folder, or null.</summary>
        public static string LatestCapture()
        {
            var folder = SchnappPaths.OutputFolder(SchnappSettings.instance);
            if (!Directory.Exists(folder))
                return null;
            string newest = null;
            var newestTime = DateTime.MinValue;
            foreach (var file in new DirectoryInfo(folder).GetFiles())
            {
                if (!SchnappThumbnails.IsCaptureImage(file.Name) || file.LastWriteTimeUtc <= newestTime)
                    continue;
                newest = file.FullName;
                newestTime = file.LastWriteTimeUtc;
            }
            return newest;
        }

        static string Data(string imagePath)
        {
            var settings = SchnappSettings.instance;
            string record = null;
            var recordPath = imagePath + ".schnapp.json";
            if (File.Exists(recordPath))
            {
                var text = File.ReadAllText(recordPath);
                try
                {
                    SchnappJson.Parse(text); // embed only valid JSON
                    record = text.Trim();
                }
                catch (FormatException)
                {
                    record = null;
                }
            }

            bool editorWindow = record != null && record.Contains("\"editorWindow\"");
            var ext = Path.GetExtension(imagePath).ToLowerInvariant();
            var mime = ext == ".jpg" || ext == ".jpeg" ? "image/jpeg" : "image/png";
            var chips = new List<object>();
            foreach (var tag in (settings.tags ?? "").Split(','))
            {
                if (tag.Trim().Length > 0)
                    chips.Add(tag.Trim());
            }

            var data = new JObj()
                .Set("template", editorWindow ? "tool" : "game")
                .Set("title", Application.productName)
                .Set("tagline", settings.caption)
                .Set("chips", chips)
                .Set("url", settings.creatorUrl)
                .Set("image", $"data:{mime};base64," + Convert.ToBase64String(File.ReadAllBytes(imagePath)));
            var json = SchnappJson.Write(data).TrimEnd();
            if (record == null)
                return json;
            // Add the record as raw JSON, exactly as written next to the capture.
            return json.Substring(0, json.LastIndexOf('}')).TrimEnd() + ",\n  \"record\": " + record + "\n}";
        }
    }
}
