using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Eigensoundlab.Schnapp.Editor
{
    /// <summary>
    /// Puts a capture into a device frame for devlog and promo images:
    /// either a generic frame (rounded body and screen, no notch or buttons, so it copies no real device)
    /// or a custom PNG whose transparent screen opening is detected automatically or set by hand.
    /// Optional promo styling: bezel shading, soft drop shadow, solid or gradient background.
    /// </summary>
    internal static class SchnappFrame
    {
        internal sealed class Result
        {
            public Texture2D Texture;
            public string FrameName;
        }

        public static Result Apply(Texture2D screen, SchnappSettings s)
        {
            Color32[] device;
            int deviceWidth, deviceHeight;
            string frameName = "generic";

            if (s.frameStyle == FrameStyle.CustomPng)
            {
                if (TryCustom(screen, s, out device, out deviceWidth, out deviceHeight, out string error))
                {
                    frameName = "custom:" + Path.GetFileName(s.customFramePath);
                }
                else
                {
                    Debug.LogWarning("[Schnapp] Custom frame not used: " + error + " Using the generic frame.");
                    Generic(screen, s, out device, out deviceWidth, out deviceHeight);
                }
            }
            else if (s.frameStyle == FrameStyle.Window)
            {
                WindowFrame(screen, s, out device, out deviceWidth, out deviceHeight);
                frameName = "window";
            }
            else
            {
                Generic(screen, s, out device, out deviceWidth, out deviceHeight);
            }

            int margin = Mathf.Max(0, Mathf.RoundToInt(Mathf.Min(deviceWidth, deviceHeight) * s.frameMarginPercent / 100f));
            int width = deviceWidth + 2 * margin;
            int height = deviceHeight + 2 * margin;
            var pixels = Compose(device, deviceWidth, deviceHeight, margin, width, height, s);

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            texture.Apply(false);
            return new Result { Texture = texture, FrameName = frameName };
        }

        // ---------------------------------------------------------------- generic frame

        static void Generic(Texture2D screen, SchnappSettings s, out Color32[] pixels, out int outW, out int outH)
        {
            int w = screen.width;
            int h = screen.height;
            float shortSide = Mathf.Min(w, h);
            int bezel = Mathf.Max(0, Mathf.RoundToInt(shortSide * s.frameBezelPercent / 100f));
            float screenRadius = Mathf.Max(0f, shortSide * s.frameCornerPercent / 100f);
            float bodyRadius = screenRadius + bezel;
            outW = w + 2 * bezel;
            outH = h + 2 * bezel;

            var source = screen.GetPixels32();
            pixels = new Color32[outW * outH];
            Color32 baseColor = s.frameColor;
            baseColor.a = 255;
            float rim = Mathf.Max(1f, bezel * 0.35f);

            float cx = outW * 0.5f;
            float cy = outH * 0.5f;
            for (int y = 0; y < outH; y++)
            {
                float py = y + 0.5f - cy;
                int sy = y - bezel;
                // Rows are bottom-up, so t = 1 at the top edge.
                float t = (y + 0.5f) / outH;
                for (int x = 0; x < outW; x++)
                {
                    float px = x + 0.5f - cx;
                    var color = new Color32(0, 0, 0, 0);

                    float bodyDistance = Distance(px, py, outW * 0.5f, outH * 0.5f, bodyRadius);
                    float bodyCoverage = Mathf.Clamp01(0.5f - bodyDistance);
                    if (bodyCoverage > 0f)
                    {
                        var body = baseColor;
                        if (s.frameShading)
                        {
                            // Light from above: brighter top, darker bottom, and a thin highlight along the outer edge.
                            float shade = Mathf.Lerp(0.8f, 1.25f, t);
                            float edge = Mathf.Clamp01(1f + bodyDistance / rim);
                            float highlight = edge * edge * 0.22f * Mathf.Lerp(0.4f, 1f, t);
                            body = Shade(body, shade, highlight);
                        }
                        color = Over(color, body, bodyCoverage);
                    }

                    int sx = x - bezel;
                    if (sx >= 0 && sx < w && sy >= 0 && sy < h)
                    {
                        float screenCoverage = Mathf.Clamp01(0.5f - Distance(px, py, w * 0.5f, h * 0.5f, screenRadius));
                        if (screenCoverage > 0f)
                        {
                            var p = source[sy * w + sx];
                            p.a = 255;
                            color = Over(color, p, screenCoverage);
                        }
                    }
                    pixels[y * outW + x] = color;
                }
            }
        }

        // ---------------------------------------------------------------- generic window frame

        /// <summary>A generic app window: rounded corners, a title bar with three dots, a thin border. No OS or Unity look.</summary>
        static void WindowFrame(Texture2D screen, SchnappSettings s, out Color32[] pixels, out int outW, out int outH)
        {
            int w = screen.width;
            int h = screen.height;
            float shortSide = Mathf.Min(w, h);
            int bar = Mathf.Max(18, Mathf.RoundToInt(shortSide * 0.055f));
            int border = Mathf.Max(1, Mathf.RoundToInt(shortSide * 0.003f));
            float radius = Mathf.Max(4f, shortSide * s.frameCornerPercent / 100f * 0.5f);
            outW = w + 2 * border;
            outH = h + bar + border;

            var source = screen.GetPixels32();
            pixels = new Color32[outW * outH];
            Color32 body = s.frameColor;
            body.a = 255;
            var barColor = Shade(body, 1.35f, 0.03f);
            var dots = new[] { new Color32(255, 95, 87, 255), new Color32(254, 188, 46, 255), new Color32(40, 200, 64, 255) };
            float dotRadius = bar * 0.17f;
            float cx = outW * 0.5f;
            float cy = outH * 0.5f;

            for (int y = 0; y < outH; y++)
            {
                float py = y + 0.5f - cy;
                int yTop = outH - 1 - y; // rows are bottom-up
                for (int x = 0; x < outW; x++)
                {
                    float px = x + 0.5f - cx;
                    float coverage = Mathf.Clamp01(0.5f - Distance(px, py, outW * 0.5f, outH * 0.5f, radius));
                    if (coverage <= 0f)
                        continue;
                    Color32 color;
                    if (yTop < bar)
                    {
                        color = barColor;
                        for (int d = 0; d < 3; d++)
                        {
                            float dx = x + 0.5f - (bar * 0.55f + d * bar * 0.48f);
                            float dy = yTop + 0.5f - bar * 0.5f;
                            float dotCoverage = Mathf.Clamp01(dotRadius + 0.5f - Mathf.Sqrt(dx * dx + dy * dy));
                            if (dotCoverage > 0f)
                                color = Over(color, dots[d], dotCoverage);
                        }
                    }
                    else
                    {
                        int sx = x - border;
                        int sy = h - 1 - (yTop - bar); // source rows are bottom-up too
                        color = sx >= 0 && sx < w && sy >= 0 && sy < h ? source[sy * w + sx] : body;
                        color.a = 255;
                    }
                    pixels[y * outW + x] = Over(new Color32(0, 0, 0, 0), color, coverage);
                }
            }
        }

        // ---------------------------------------------------------------- custom PNG frame

        static bool TryCustom(Texture2D screen, SchnappSettings s, out Color32[] pixels, out int fw, out int fh, out string error)
        {
            pixels = null;
            fw = fh = 0;
            if (!LoadFrame(s.customFramePath, out var frame, out fw, out fh, out error))
                return false;

            var rect = s.customScreenRect; // top-left origin, frame as loaded
            bool screenLandscape = screen.width > screen.height;
            if (s.customFrameAutoRotate && (fw > fh) != screenLandscape)
            {
                frame = RotateClockwise(frame, fw, fh);
                rect = new RectInt(fh - rect.y - rect.height, rect.x, rect.height, rect.width);
                int t = fw;
                fw = fh;
                fh = t;
            }

            if (s.customFrameAutoDetect && !DetectScreen(frame, fw, fh, out rect))
            {
                error = "couldn't find a transparent screen opening in the middle of the frame. Turn off auto-detect and enter the screen area.";
                return false;
            }
            if (rect.width <= 0 || rect.height <= 0 || rect.x < 0 || rect.y < 0 || rect.xMax > fw || rect.yMax > fh)
            {
                error = $"screen area {rect.x},{rect.y} {rect.width}x{rect.height} is outside the {fw}x{fh} frame.";
                return false;
            }

            float screenAspect = screen.width / (float)screen.height;
            float holeAspect = rect.width / (float)rect.height;
            if (Mathf.Abs(screenAspect / holeAspect - 1f) > 0.03f)
                Debug.Log($"[Schnapp] Capture aspect {screenAspect:0.###} differs from the frame's screen {holeAspect:0.###}; the capture is cropped to fill it.");

            var fitted = ScaleCover(screen, rect.width, rect.height);
            pixels = new Color32[fw * fh];
            int bottom = fh - (rect.y + rect.height); // to bottom-up rows
            for (int y = 0; y < rect.height; y++)
            {
                int row = (bottom + y) * fw + rect.x;
                int src = y * rect.width;
                for (int x = 0; x < rect.width; x++)
                {
                    var p = fitted[src + x];
                    p.a = 255;
                    pixels[row + x] = p;
                }
            }
            for (int i = 0; i < pixels.Length; i++)
            {
                if (frame[i].a > 0)
                    pixels[i] = Over(pixels[i], frame[i], 1f);
            }
            return true;
        }

        static bool LoadFrame(string path, out Color32[] pixels, out int width, out int height, out string error)
        {
            pixels = null;
            width = height = 0;
            error = null;
            if (string.IsNullOrWhiteSpace(path))
            {
                error = "no frame PNG selected.";
                return false;
            }
            var full = Path.IsPathRooted(path) ? path : Path.Combine(SchnappPaths.ProjectRoot, path);
            byte[] bytes;
            try
            {
                bytes = File.ReadAllBytes(full);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                error = "can't read " + full + ".";
                return false;
            }
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!texture.LoadImage(bytes))
                {
                    error = full + " is not a PNG or JPG image.";
                    return false;
                }
                width = texture.width;
                height = texture.height;
                pixels = texture.GetPixels32();
                return true;
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }

        /// <summary>Finds the transparent screen opening by flood fill from the frame's centre. Rect uses a top-left origin.</summary>
        internal static bool DetectScreen(Color32[] frame, int width, int height, out RectInt rect)
        {
            rect = default;
            int cx = width / 2;
            int cyTop = height / 2;
            if (!IsHole(frame, width, height, cx, cyTop))
                return false;

            var visited = new bool[width * height];
            var stack = new Stack<int>();
            int minX = cx, maxX = cx, minY = cyTop, maxY = cyTop, count = 0;
            stack.Push(cyTop * width + cx);
            visited[cyTop * width + cx] = true;
            while (stack.Count > 0)
            {
                int index = stack.Pop();
                int x = index % width;
                int y = index / width;
                count++;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
                if (x == 0 || y == 0 || x == width - 1 || y == height - 1)
                    return false; // leaked to the edge: the opening isn't enclosed by the frame
                TryPush(x + 1, y);
                TryPush(x - 1, y);
                TryPush(x, y + 1);
                TryPush(x, y - 1);
            }
            if (count < width * height / 10)
                return false;
            rect = new RectInt(minX, minY, maxX - minX + 1, maxY - minY + 1);
            return true;

            void TryPush(int x, int y)
            {
                int i = y * width + x;
                if (visited[i] || !IsHole(frame, width, height, x, y))
                    return;
                visited[i] = true;
                stack.Push(i);
            }
        }

        static bool IsHole(Color32[] frame, int width, int height, int x, int yTop) => frame[(height - 1 - yTop) * width + x].a < 128;

        static Color32[] RotateClockwise(Color32[] src, int width, int height)
        {
            // Bottom-up rows: destination (x', y'top) takes source (x = y'top, ytop = height - 1 - x').
            var dst = new Color32[src.Length];
            for (int x2 = 0; x2 < height; x2++)
            {
                for (int y2 = 0; y2 < width; y2++)
                    dst[(width - 1 - y2) * height + x2] = src[x2 * width + y2];
            }
            return dst;
        }

        /// <summary>Scales the capture to fill width x height, cropping the longer side (centred). Returns bottom-up rows.</summary>
        static Color32[] ScaleCover(Texture2D source, int width, int height)
        {
            float sourceAspect = source.width / (float)source.height;
            float targetAspect = width / (float)height;
            var scale = Vector2.one;
            var offset = Vector2.zero;
            if (sourceAspect > targetAspect)
            {
                scale.x = targetAspect / sourceAspect;
                offset.x = (1f - scale.x) * 0.5f;
            }
            else
            {
                scale.y = sourceAspect / targetAspect;
                offset.y = (1f - scale.y) * 0.5f;
            }

            // Crop at full resolution first, then downscale by halving for a clean result.
            int cropWidth = Mathf.Max(width, Mathf.RoundToInt(source.width * scale.x));
            int cropHeight = Mathf.Max(height, Mathf.RoundToInt(source.height * scale.y));
            var crop = RenderTexture.GetTemporary(cropWidth, cropHeight, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture resized = null;
            Texture2D readBack = null;
            try
            {
                source.filterMode = FilterMode.Bilinear;
                Graphics.Blit(source, crop, scale, offset);
                resized = SchnappRender.Resize(crop, width, height);
                readBack = SchnappRender.ReadBack(resized, true);
                return readBack.GetPixels32();
            }
            finally
            {
                if (readBack != null)
                    Object.DestroyImmediate(readBack);
                if (resized != null && resized != crop)
                    RenderTexture.ReleaseTemporary(resized);
                RenderTexture.ReleaseTemporary(crop);
            }
        }

        // ---------------------------------------------------------------- background and shadow

        static Color32[] Compose(Color32[] device, int dw, int dh, int margin, int width, int height, SchnappSettings s)
        {
            var output = new Color32[width * height];

            float[] shadow = null;
            int shadowFactor = 1, shadowWidth = 0, shadowHeight = 0, offsetX = 0, offsetY = 0;
            float opacity = Mathf.Clamp01(s.frameShadowOpacity);
            if (s.frameShadow && opacity > 0f)
            {
                float shortSide = Mathf.Min(dw, dh);
                float blur = Mathf.Max(1f, shortSide * s.frameShadowBlurPercent / 100f);
                offsetY = Mathf.RoundToInt(shortSide * s.frameShadowOffsetPercent / 100f);
                shadowFactor = Mathf.Clamp(Mathf.RoundToInt(blur / 6f), 1, 8);
                shadow = BlurredAlpha(device, dw, dh, margin, width, height, shadowFactor, blur, out shadowWidth, out shadowHeight);
            }

            Color32 top = s.frameBackgroundTop;
            Color32 bottom = s.frameBackgroundBottom;
            for (int y = 0; y < height; y++)
            {
                float t = (y + 0.5f) / height; // 1 at the top
                Color32 background;
                switch (s.frameBackgroundMode)
                {
                    case FrameBackground.Solid:
                        background = top;
                        break;
                    case FrameBackground.Gradient:
                        background = Color32.Lerp(bottom, top, t);
                        break;
                    default:
                        background = new Color32(0, 0, 0, 0);
                        break;
                }
                if (s.frameBackgroundMode != FrameBackground.Transparent)
                    background.a = 255;

                int dy = y - margin;
                for (int x = 0; x < width; x++)
                {
                    var color = background;
                    if (shadow != null)
                    {
                        // The shadow falls downwards: sample the blurred silhouette above this pixel.
                        float a = Sample(shadow, shadowWidth, shadowHeight, (x - offsetX + 0.5f) / shadowFactor - 0.5f, (y + offsetY + 0.5f) / shadowFactor - 0.5f);
                        if (a > 0f)
                            color = Over(color, new Color32(0, 0, 0, 255), a * opacity);
                    }
                    int dx = x - margin;
                    if (dx >= 0 && dx < dw && dy >= 0 && dy < dh)
                    {
                        var d = device[dy * dw + dx];
                        if (d.a > 0)
                            color = Over(color, d, 1f);
                    }
                    output[y * width + x] = color;
                }
            }
            return output;
        }

        /// <summary>Device alpha on the output canvas, downsampled by factor and box-blurred three times (close to a Gaussian).</summary>
        static float[] BlurredAlpha(Color32[] device, int dw, int dh, int margin, int width, int height, int factor, float blur, out int sw, out int sh)
        {
            sw = (width + factor - 1) / factor;
            sh = (height + factor - 1) / factor;
            var small = new float[sw * sh];
            float norm = 1f / (factor * factor * 255f);
            for (int y = 0; y < dh; y++)
            {
                int row = ((y + margin) / factor) * sw;
                for (int x = 0; x < dw; x++)
                    small[row + (x + margin) / factor] += device[y * dw + x].a * norm;
            }
            int radius = Mathf.Max(1, Mathf.RoundToInt(blur / factor / 1.8f));
            var temp = new float[small.Length];
            for (int pass = 0; pass < 3; pass++)
            {
                BoxBlur(small, temp, sw, sh, radius, true);
                BoxBlur(temp, small, sw, sh, radius, false);
            }
            return small;
        }

        static void BoxBlur(float[] src, float[] dst, int w, int h, int r, bool horizontal)
        {
            int length = horizontal ? w : h;
            int lines = horizontal ? h : w;
            float inv = 1f / (2 * r + 1);
            for (int line = 0; line < lines; line++)
            {
                float sum = 0f;
                for (int i = -r; i <= r; i++)
                    sum += At(Mathf.Clamp(i, 0, length - 1));
                for (int i = 0; i < length; i++)
                {
                    Put(i, sum * inv);
                    sum += At(Mathf.Min(i + r + 1, length - 1)) - At(Mathf.Max(i - r, 0));
                }

                float At(int i) => horizontal ? src[line * w + i] : src[i * w + line];
                void Put(int i, float v)
                {
                    if (horizontal)
                        dst[line * w + i] = v;
                    else
                        dst[i * w + line] = v;
                }
            }
        }

        static float Sample(float[] grid, int w, int h, float x, float y)
        {
            if (x < -1f || y < -1f || x > w || y > h)
                return 0f;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            float a = Get(x0, y0), b = Get(x0 + 1, y0), c = Get(x0, y0 + 1), d = Get(x0 + 1, y0 + 1);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);

            float Get(int ix, int iy) => ix < 0 || iy < 0 || ix >= w || iy >= h ? 0f : grid[iy * w + ix];
        }

        // ---------------------------------------------------------------- helpers

        /// <summary>Signed distance to a rounded rectangle centred at the origin (negative inside).</summary>
        static float Distance(float px, float py, float halfW, float halfH, float radius)
        {
            radius = Mathf.Min(radius, Mathf.Min(halfW, halfH));
            float qx = Mathf.Abs(px) - halfW + radius;
            float qy = Mathf.Abs(py) - halfH + radius;
            float ox = qx > 0f ? qx : 0f;
            float oy = qy > 0f ? qy : 0f;
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
        }

        static Color32 Shade(Color32 c, float multiply, float add)
        {
            return new Color32(
                (byte)Mathf.Clamp(Mathf.RoundToInt(c.r * multiply + 255f * add), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(c.g * multiply + 255f * add), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(c.b * multiply + 255f * add), 0, 255),
                c.a);
        }

        /// <summary>Source-over blend with the source scaled by coverage.</summary>
        static Color32 Over(Color32 dst, Color32 src, float coverage)
        {
            float sa = src.a / 255f * coverage;
            float da = dst.a / 255f;
            float outA = sa + da * (1f - sa);
            if (outA <= 0f)
                return new Color32(0, 0, 0, 0);
            float k = da * (1f - sa);
            return new Color32(
                (byte)Mathf.Clamp(Mathf.RoundToInt((src.r * sa + dst.r * k) / outA), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt((src.g * sa + dst.g * k) / outA), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt((src.b * sa + dst.b * k) / outA), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(outA * 255f), 0, 255));
        }
    }
}
