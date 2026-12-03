using System;
using UnityEngine;

namespace AlienDefense.EditorTools.Cosmetics
{
    /// <summary>Small anti-aliased 2D vector rasterizer for the Galactic Commanders Collection art (avatars + frames). Shapes are signed
    /// distance functions in normalized canvas units (0..1, y up); fills are colour functions; every shape can carry a cartoon outline.
    /// Deterministic: the same code always paints the same pixels, so the art can be regenerated and reviewed.</summary>
    public sealed class CosmeticCanvas
    {
        public readonly int Size;
        private readonly Color[] _px;

        public CosmeticCanvas(int size)
        {
            Size = size;
            _px = new Color[size * size];
        }

        public delegate float Sdf(Vector2 p);
        public delegate Color Fill(Vector2 p);

        /// <summary>Paints a shape. sdf in normalized units (negative inside). outline (normalized) is drawn inside the edge.</summary>
        public void Shape(Sdf sdf, Fill fill, float outline = 0f, Color outlineColor = default, Rect? bounds = null, float opacity = 1f)
        {
            Rect r = bounds ?? new Rect(0f, 0f, 1f, 1f);
            int x0 = Mathf.Clamp(Mathf.FloorToInt(r.xMin * Size) - 2, 0, Size - 1), x1 = Mathf.Clamp(Mathf.CeilToInt(r.xMax * Size) + 2, 0, Size - 1);
            int y0 = Mathf.Clamp(Mathf.FloorToInt(r.yMin * Size) - 2, 0, Size - 1), y1 = Mathf.Clamp(Mathf.CeilToInt(r.yMax * Size) + 2, 0, Size - 1);
            float inv = 1f / Size;
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    var p = new Vector2((x + 0.5f) * inv, (y + 0.5f) * inv);
                    float d = sdf(p) * Size; // pixels
                    float cov = Mathf.Clamp01(0.5f - d);
                    if (cov <= 0f) continue;
                    Color c;
                    if (outline > 0f)
                    {
                        float inner = Mathf.Clamp01(0.5f - (d + outline * Size));
                        Color f = fill(p);
                        c = Color.Lerp(outlineColor, f, inner);
                        c.a = Mathf.Lerp(outlineColor.a, f.a, inner);
                    }
                    else
                    {
                        c = fill(p);
                    }

                    c.a *= cov * opacity;
                    Blend(x, y, c);
                }
            }
        }

        /// <summary>Soft additive-style glow around a shape (alpha falls off with distance).</summary>
        public void Glow(Sdf sdf, Color color, float radius, Rect? bounds = null)
        {
            Rect r = bounds ?? new Rect(0f, 0f, 1f, 1f);
            int x0 = Mathf.Clamp(Mathf.FloorToInt((r.xMin - radius) * Size), 0, Size - 1), x1 = Mathf.Clamp(Mathf.CeilToInt((r.xMax + radius) * Size), 0, Size - 1);
            int y0 = Mathf.Clamp(Mathf.FloorToInt((r.yMin - radius) * Size), 0, Size - 1), y1 = Mathf.Clamp(Mathf.CeilToInt((r.yMax + radius) * Size), 0, Size - 1);
            float inv = 1f / Size;
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    var p = new Vector2((x + 0.5f) * inv, (y + 0.5f) * inv);
                    float d = sdf(p);
                    if (d <= 0f || d >= radius) continue;
                    float k = 1f - d / radius;
                    Color c = color;
                    c.a *= k * k;
                    Blend(x, y, c);
                }
            }
        }

        public void Blend(int x, int y, Color src)
        {
            int i = y * Size + x;
            Color dst = _px[i];
            float a = src.a + dst.a * (1f - src.a);
            if (a <= 0f) { _px[i] = new Color(0f, 0f, 0f, 0f); return; }
            _px[i] = new Color((src.r * src.a + dst.r * dst.a * (1f - src.a)) / a, (src.g * src.a + dst.g * dst.a * (1f - src.a)) / a,
                (src.b * src.a + dst.b * dst.a * (1f - src.a)) / a, a);
        }

        public Color Get(int x, int y) => _px[y * Size + x];

        /// <summary>Multiplies alpha by a mask (e.g. the rounded portrait opening).</summary>
        public void MaskAlpha(Sdf sdf)
        {
            float inv = 1f / Size;
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float d = sdf(new Vector2((x + 0.5f) * inv, (y + 0.5f) * inv)) * Size;
                    float cov = Mathf.Clamp01(0.5f - d);
                    int i = y * Size + x;
                    _px[i].a *= cov;
                }
            }
        }

        public void DrawTexture(Texture2D tex, Rect dst)
        {
            float inv = 1f / Size;
            int x0 = Mathf.Clamp(Mathf.FloorToInt(dst.xMin * Size), 0, Size - 1), x1 = Mathf.Clamp(Mathf.CeilToInt(dst.xMax * Size), 0, Size - 1);
            int y0 = Mathf.Clamp(Mathf.FloorToInt(dst.yMin * Size), 0, Size - 1), y1 = Mathf.Clamp(Mathf.CeilToInt(dst.yMax * Size), 0, Size - 1);
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float u = ((x + 0.5f) * inv - dst.xMin) / dst.width, v = ((y + 0.5f) * inv - dst.yMin) / dst.height;
                    if (u < 0f || u > 1f || v < 0f || v > 1f) continue;
                    Blend(x, y, tex.GetPixelBilinear(u, v));
                }
            }
        }

        public Texture2D ToTexture()
        {
            var t = new Texture2D(Size, Size, TextureFormat.RGBA32, false, false);
            var outPx = new Color[_px.Length];
            for (int i = 0; i < _px.Length; i++)
            {
                Color c = _px[i];
                outPx[i] = c.a <= 0.002f ? new Color(0f, 0f, 0f, 0f) : c; // clean fully transparent pixels (no colour halos)
            }

            t.SetPixels(outPx);
            t.Apply();
            return t;
        }

        // ------------------------------------------------------------------ SDF primitives (normalized units)

        public static Sdf Circle(Vector2 c, float r) => p => (p - c).magnitude - r;

        public static Sdf Ellipse(Vector2 c, float rx, float ry, float angleDeg = 0f)
        {
            float a = angleDeg * Mathf.Deg2Rad, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            return p =>
            {
                Vector2 q = p - c;
                q = new Vector2(q.x * ca + q.y * sa, -q.x * sa + q.y * ca);
                float k0 = new Vector2(q.x / rx, q.y / ry).magnitude;
                if (k0 < 1e-5f) return -Mathf.Min(rx, ry);
                float k1 = new Vector2(q.x / (rx * rx), q.y / (ry * ry)).magnitude;
                return k0 * (k0 - 1f) / k1;
            };
        }

        public static Sdf RoundBox(Vector2 c, Vector2 half, float r, float angleDeg = 0f)
        {
            float a = angleDeg * Mathf.Deg2Rad, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            return p =>
            {
                Vector2 q = p - c;
                q = new Vector2(Mathf.Abs(q.x * ca + q.y * sa), Mathf.Abs(-q.x * sa + q.y * ca)) - half + new Vector2(r, r);
                return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
            };
        }

        public static Sdf Capsule(Vector2 a, Vector2 b, float r) => p =>
        {
            Vector2 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * h).magnitude - r;
        };

        /// <summary>Arc stroke: circle of radius R around c, between angles a0..a1 (degrees, counter-clockwise), thickness w.</summary>
        public static Sdf Arc(Vector2 c, float radius, float a0, float a1, float w) => p =>
        {
            Vector2 q = p - c;
            float ang = Mathf.Atan2(q.y, q.x) * Mathf.Rad2Deg;
            float mid = (a0 + a1) * 0.5f, half = (a1 - a0) * 0.5f;
            float da = Mathf.DeltaAngle(mid, ang);
            if (Mathf.Abs(da) <= half) return Mathf.Abs(q.magnitude - radius) - w;
            float e0 = (a0) * Mathf.Deg2Rad, e1 = (a1) * Mathf.Deg2Rad;
            Vector2 p0 = c + new Vector2(Mathf.Cos(e0), Mathf.Sin(e0)) * radius, p1 = c + new Vector2(Mathf.Cos(e1), Mathf.Sin(e1)) * radius;
            return Mathf.Min((p - p0).magnitude, (p - p1).magnitude) - w;
        };

        public static Sdf Poly(params Vector2[] v) => p =>
        {
            float d = Vector2.Dot(p - v[0], p - v[0]);
            float s = 1f;
            for (int i = 0, j = v.Length - 1; i < v.Length; j = i, i++)
            {
                Vector2 e = v[j] - v[i], w = p - v[i];
                Vector2 b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Vector2.Dot(e, e));
                d = Mathf.Min(d, Vector2.Dot(b, b));
                bool c1 = p.y >= v[i].y, c2 = p.y < v[j].y, c3 = e.x * w.y > e.y * w.x;
                if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) s *= -1f;
            }

            return s * Mathf.Sqrt(d);
        };

        public static Sdf Union(params Sdf[] s) => p =>
        {
            float d = float.MaxValue;
            for (int i = 0; i < s.Length; i++) d = Mathf.Min(d, s[i](p));
            return d;
        };

        public static Sdf SmoothUnion(Sdf a, Sdf b, float k) => p =>
        {
            float d1 = a(p), d2 = b(p);
            float h = Mathf.Clamp01(0.5f + 0.5f * (d2 - d1) / k);
            return Mathf.Lerp(d2, d1, h) - k * h * (1f - h);
        };

        public static Sdf Intersect(Sdf a, Sdf b) => p => Mathf.Max(a(p), b(p));
        public static Sdf Subtract(Sdf a, Sdf b) => p => Mathf.Max(a(p), -b(p));
        public static Sdf Offset(Sdf a, float by) => p => a(p) - by;
        public static Sdf Mirror(Sdf a) => p => Mathf.Min(a(p), a(new Vector2(1f - p.x, p.y)));

        // ------------------------------------------------------------------ fills

        public static Fill Solid(Color c) => _ => c;

        public static Fill VGrad(Color bottom, Color top, float y0, float y1) => p => Color.Lerp(bottom, top, Mathf.Clamp01((p.y - y0) / (y1 - y0)));

        public static Fill Radial(Vector2 c, float r, Color inner, Color outer) => p => Color.Lerp(inner, outer, Mathf.Clamp01((p - c).magnitude / r));

        /// <summary>Cartoon cel shading: the part of the shape that the shifted copy does not cover is the shadow side; a soft highlight
        /// blob sits on the lit side.</summary>
        public static Fill Cel(Sdf shape, Color baseColor, Color shadow, Vector2 lightShift, Vector2? highlightAt = null, float highlightR = 0f,
            float highlightA = 0.35f)
        {
            return p =>
            {
                Color c = shape(p + lightShift) > 0f ? shadow : baseColor;
                if (highlightAt.HasValue)
                {
                    float d = (p - highlightAt.Value).magnitude / highlightR;
                    if (d < 1f) c = Color.Lerp(c, Color.white, (1f - d * d) * highlightA);
                }

                return c;
            };
        }

        // ------------------------------------------------------------------ noise

        public static float Hash(float x, float y)
        {
            float h = Mathf.Sin(x * 127.1f + y * 311.7f) * 43758.5453f;
            return h - Mathf.Floor(h);
        }

        public static float Noise(Vector2 p)
        {
            float ix = Mathf.Floor(p.x), iy = Mathf.Floor(p.y), fx = p.x - ix, fy = p.y - iy;
            float ux = fx * fx * (3f - 2f * fx), uy = fy * fy * (3f - 2f * fy);
            float a = Hash(ix, iy), b = Hash(ix + 1, iy), c = Hash(ix, iy + 1), d = Hash(ix + 1, iy + 1);
            return Mathf.Lerp(Mathf.Lerp(a, b, ux), Mathf.Lerp(c, d, ux), uy);
        }

        public static float Fbm(Vector2 p, int octaves = 4)
        {
            float v = 0f, amp = 0.5f;
            for (int i = 0; i < octaves; i++)
            {
                v += amp * Noise(p);
                p *= 2.03f;
                amp *= 0.5f;
            }

            return v;
        }

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex.StartsWith("#", StringComparison.Ordinal) ? hex : "#" + hex, out Color c);
            return c;
        }

        public static Color Shade(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);
        public static Color Mix(Color a, Color b, float t) => Color.Lerp(a, b, t);

        public static Color HueShift(float h, float s, float v) => Color.HSVToRGB(((h % 1f) + 1f) % 1f, s, v);
    }
}
