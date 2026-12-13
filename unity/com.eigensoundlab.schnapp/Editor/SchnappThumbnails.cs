using System;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Eigensoundlab.Schnapp.Editor
{
    /// <summary>Loads capture images from disk as editor-only textures, downscaled to a maximum width.</summary>
    internal static class SchnappThumbnails
    {
        public const string FramedSuffix = ".framed.png";

        public static bool IsCaptureImage(string path)
        {
            var name = Path.GetFileName(path).ToLowerInvariant();
            if (name.EndsWith(FramedSuffix, StringComparison.Ordinal))
                return false;
            return name.EndsWith(".png", StringComparison.Ordinal) || name.EndsWith(".jpg", StringComparison.Ordinal) || name.EndsWith(".jpeg", StringComparison.Ordinal);
        }

        /// <summary>Path of the framed copy of a capture, whether or not it exists.</summary>
        public static string FramedPath(string imagePath) =>
            Path.Combine(Path.GetDirectoryName(imagePath) ?? "", Path.GetFileNameWithoutExtension(imagePath) + FramedSuffix);

        public static Texture2D Load(string path, int maxWidth)
        {
            byte[] bytes;
            try
            {
                bytes = File.ReadAllBytes(path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return null;
            }

            var full = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            if (!full.LoadImage(bytes))
            {
                Object.DestroyImmediate(full);
                return null;
            }
            if (full.width <= maxWidth)
                return full;

            int width = maxWidth;
            int height = Mathf.Max(1, Mathf.RoundToInt(full.height * (maxWidth / (float)full.width)));
            var copy = RenderTexture.GetTemporary(full.width, full.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture small = null;
            try
            {
                Graphics.Blit(full, copy);
                small = SchnappRender.Resize(copy, width, height);
                var texture = SchnappRender.ReadBack(small, true);
                texture.hideFlags = HideFlags.HideAndDontSave;
                return texture;
            }
            finally
            {
                if (small != null && small != copy)
                    RenderTexture.ReleaseTemporary(small);
                RenderTexture.ReleaseTemporary(copy);
                Object.DestroyImmediate(full);
            }
        }
    }
}
