using UnityEngine;
using UnityEngine.Rendering;

namespace Eigensoundlab.Schnapp.Editor
{
    /// <summary>Renders a camera to an exact size, with supersampling, and reads the result back.</summary>
    internal static class SchnappRender
    {
        public static Texture2D RenderCamera(Camera camera, int width, int height, int supersample, bool keepAlpha)
        {
            int renderWidth = width * supersample;
            int renderHeight = height * supersample;
            var target = RenderTexture.GetTemporary(renderWidth, renderHeight, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
            RenderTexture resized = null;
            try
            {
                camera.aspect = width / (float)height;

                // URP and HDRP render through a standard render request; the Built-in pipeline uses Camera.Render.
                var request = new RenderPipeline.StandardRequest { destination = target };
                if (GraphicsSettings.currentRenderPipeline != null && RenderPipeline.SupportsRenderRequest(camera, request))
                {
                    RenderPipeline.SubmitRenderRequest(camera, request);
                }
                else
                {
                    var previous = camera.targetTexture;
                    camera.targetTexture = target;
                    try
                    {
                        camera.Render();
                    }
                    finally
                    {
                        camera.targetTexture = previous;
                    }
                }

                resized = Resize(target, width, height);
                return ReadBack(resized, keepAlpha);
            }
            finally
            {
                camera.ResetAspect();
                if (resized != null && resized != target)
                    RenderTexture.ReleaseTemporary(resized);
                RenderTexture.ReleaseTemporary(target);
            }
        }

        /// <summary>
        /// Downscales by repeated halving (a box-like filter that keeps supersampling clean), then a final bilinear step.
        /// Returns <paramref name="source"/> itself when no resize is needed; otherwise a temporary the caller releases.
        /// </summary>
        public static RenderTexture Resize(RenderTexture source, int width, int height)
        {
            var readWrite = source.sRGB ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear;
            var current = source;
            while (current.width / 2 >= width && current.height / 2 >= height && (current.width > width || current.height > height))
            {
                var next = RenderTexture.GetTemporary(current.width / 2, current.height / 2, 0, current.format, readWrite);
                current.filterMode = FilterMode.Bilinear;
                Graphics.Blit(current, next);
                if (current != source)
                    RenderTexture.ReleaseTemporary(current);
                current = next;
            }
            if (current.width != width || current.height != height)
            {
                var final = RenderTexture.GetTemporary(width, height, 0, current.format, readWrite);
                current.filterMode = FilterMode.Bilinear;
                Graphics.Blit(current, final);
                if (current != source)
                    RenderTexture.ReleaseTemporary(current);
                current = final;
            }
            return current;
        }

        public static Texture2D ReadBack(RenderTexture source, bool keepAlpha)
        {
            var previous = RenderTexture.active;
            try
            {
                RenderTexture.active = source;
                var texture = new Texture2D(source.width, source.height, keepAlpha ? TextureFormat.RGBA32 : TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0, false);
                texture.Apply(false);
                return texture;
            }
            finally
            {
                RenderTexture.active = previous;
            }
        }

        /// <summary>Returns an RGB24 copy and destroys <paramref name="source"/>. Stores such as the App Store reject PNGs with alpha.</summary>
        public static Texture2D DropAlpha(Texture2D source)
        {
            var copy = new Texture2D(source.width, source.height, TextureFormat.RGB24, false);
            copy.SetPixels32(source.GetPixels32());
            copy.Apply(false);
            Object.DestroyImmediate(source);
            return copy;
        }
    }
}
