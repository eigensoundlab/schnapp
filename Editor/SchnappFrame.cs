using UnityEngine;

namespace Eigensoundlab.Schnapp.Editor
{
    /// <summary>
    /// Draws a generic device frame (rounded body and screen corners, antialiased) around a capture.
    /// Deliberately not a copy of any real device: no notch, island or buttons, so it can be used anywhere.
    /// </summary>
    internal static class SchnappFrame
    {
        public static Texture2D Apply(Texture2D screen, SchnappSettings s)
        {
            int w = screen.width;
            int h = screen.height;
            float shortSide = Mathf.Min(w, h);
            int bezel = Mathf.Max(0, Mathf.RoundToInt(shortSide * s.frameBezelPercent / 100f));
            int margin = Mathf.Max(0, Mathf.RoundToInt(shortSide * s.frameMarginPercent / 100f));
            float screenRadius = Mathf.Max(0f, shortSide * s.frameCornerPercent / 100f);
            float bodyRadius = screenRadius + bezel;

            int outW = w + 2 * (bezel + margin);
            int outH = h + 2 * (bezel + margin);
            int offset = bezel + margin;

            var source = screen.GetPixels32();
            var pixels = new Color32[outW * outH];
            Color32 background = s.frameTransparentBackground ? new Color32(0, 0, 0, 0) : (Color32)s.frameBackground;
            Color32 body = s.frameColor;
            body.a = 255;

            float cx = outW * 0.5f;
            float cy = outH * 0.5f;
            float bodyHalfW = (outW - 2 * margin) * 0.5f;
            float bodyHalfH = (outH - 2 * margin) * 0.5f;
            float screenHalfW = w * 0.5f;
            float screenHalfH = h * 0.5f;

            for (int y = 0; y < outH; y++)
            {
                float py = y + 0.5f - cy;
                int sy = y - offset;
                for (int x = 0; x < outW; x++)
                {
                    float px = x + 0.5f - cx;
                    var color = background;

                    float bodyCoverage = Coverage(px, py, bodyHalfW, bodyHalfH, bodyRadius);
                    if (bodyCoverage > 0f)
                        color = Over(color, body, bodyCoverage);

                    int sx = x - offset;
                    if (sx >= 0 && sx < w && sy >= 0 && sy < h)
                    {
                        float screenCoverage = Coverage(px, py, screenHalfW, screenHalfH, screenRadius);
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

            var framed = new Texture2D(outW, outH, TextureFormat.RGBA32, false);
            framed.SetPixels32(pixels);
            framed.Apply(false);
            return framed;
        }

        /// <summary>Pixel coverage (0..1) of a rounded rectangle centred at the origin, from its signed distance.</summary>
        static float Coverage(float px, float py, float halfW, float halfH, float radius)
        {
            radius = Mathf.Min(radius, Mathf.Min(halfW, halfH));
            float qx = Mathf.Abs(px) - halfW + radius;
            float qy = Mathf.Abs(py) - halfH + radius;
            float ox = qx > 0f ? qx : 0f;
            float oy = qy > 0f ? qy : 0f;
            float outside = Mathf.Sqrt(ox * ox + oy * oy);
            float inside = Mathf.Min(Mathf.Max(qx, qy), 0f);
            float distance = outside + inside - radius;
            return Mathf.Clamp01(0.5f - distance);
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
