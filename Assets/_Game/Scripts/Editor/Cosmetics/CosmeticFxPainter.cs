using AlienDefense.UI.Social;
using UnityEngine;
using static AlienDefense.EditorTools.Cosmetics.CosmeticCanvas;

namespace AlienDefense.EditorTools.Cosmetics
{
    /// <summary>Paints the small white overlay sprites used by the cosmetic effects (tinted at runtime). Overlays only - the supplied
    /// avatar / frame artwork is never modified.</summary>
    public static class CosmeticFxPainter
    {
        public static Texture2D Paint(CosmeticFxSprite s)
        {
            int size = s == CosmeticFxSprite.Rays || s == CosmeticFxSprite.Glow || s == CosmeticFxSprite.Ring ? 256 : 128;
            var cv = new CosmeticCanvas(size);
            var c = new Vector2(0.5f, 0.5f);
            Color w = Color.white;
            switch (s)
            {
                case CosmeticFxSprite.SoftDot:
                    cv.Glow(Circle(c, 0.12f), new Color(1f, 1f, 1f, 0.9f), 0.36f);
                    cv.Shape(Circle(c, 0.12f), Solid(w));
                    break;
                case CosmeticFxSprite.Star4:
                {
                    Sdf star = Union(Ellipse(c, 0.46f, 0.07f), Ellipse(c, 0.07f, 0.46f));
                    cv.Glow(Circle(c, 0.08f), new Color(1f, 1f, 1f, 0.8f), 0.2f);
                    cv.Shape(star, p => new Color(1f, 1f, 1f, Mathf.Clamp01(1.2f - (p - c).magnitude * 2.2f)));
                    break;
                }
                case CosmeticFxSprite.Snowflake:
                    for (int k = 0; k < 3; k++)
                    {
                        Vector2 d = (Vector2)(Quaternion.Euler(0, 0, k * 60f) * Vector2.right) * 0.4f;
                        cv.Shape(Capsule(c - d, c + d, 0.035f), Solid(w));
                        for (int sgn = -1; sgn <= 1; sgn += 2)
                        {
                            Vector2 tip = c + d * sgn * 0.7f;
                            Vector2 b1 = (Vector2)(Quaternion.Euler(0, 0, 40f) * (d * sgn)) * 0.3f, b2 = (Vector2)(Quaternion.Euler(0, 0, -40f) * (d * sgn)) * 0.3f;
                            cv.Shape(Capsule(tip, tip + b1, 0.025f), Solid(w));
                            cv.Shape(Capsule(tip, tip + b2, 0.025f), Solid(w));
                        }
                    }

                    break;
                case CosmeticFxSprite.Ember:
                    cv.Glow(Circle(c, 0.1f), new Color(1f, 1f, 1f, 0.85f), 0.38f);
                    cv.Shape(Ellipse(c, 0.1f, 0.16f), Radial(c, 0.16f, w, new Color(1f, 1f, 1f, 0.7f)));
                    break;
                case CosmeticFxSprite.Petal:
                {
                    Sdf petal = Union(Ellipse(c + new Vector2(0f, -0.05f), 0.24f, 0.36f), Ellipse(c + new Vector2(0f, 0.18f), 0.16f, 0.2f));
                    cv.Shape(Subtract(petal, Circle(c + new Vector2(0f, 0.43f), 0.09f)), p => Color.Lerp(w, new Color(1f, 0.85f, 0.92f, 1f), Mathf.Clamp01((p.y - 0.2f) * 1.5f)));
                    break;
                }
                case CosmeticFxSprite.Bubble:
                    cv.Shape(Circle(c, 0.4f), Solid(new Color(1f, 1f, 1f, 0.18f)), 0.06f, w);
                    cv.Shape(Ellipse(c + new Vector2(-0.14f, 0.15f), 0.1f, 0.06f, 35f), Solid(w));
                    break;
                case CosmeticFxSprite.Confetti:
                    cv.Shape(RoundBox(c, new Vector2(0.18f, 0.34f), 0.04f, 12f), Solid(w));
                    break;
                case CosmeticFxSprite.Steam:
                    for (int k = 0; k < 4; k++) cv.Glow(Circle(c + new Vector2(Mathf.Sin(k * 2.1f) * 0.12f, (k - 1.5f) * 0.09f), 0.05f), new Color(1f, 1f, 1f, 0.55f), 0.32f);
                    break;
                case CosmeticFxSprite.Sand:
                    cv.Glow(Circle(c, 0.16f), new Color(1f, 1f, 1f, 0.7f), 0.2f);
                    cv.Shape(Circle(c, 0.16f), Solid(w));
                    break;
                case CosmeticFxSprite.Rune:
                    cv.Glow(Circle(c, 0.25f), new Color(1f, 1f, 1f, 0.35f), 0.25f);
                    cv.Shape(Capsule(c + new Vector2(0f, -0.36f), c + new Vector2(0f, 0.36f), 0.045f), Solid(w));
                    cv.Shape(Capsule(c + new Vector2(0f, 0.3f), c + new Vector2(0.24f, 0.08f), 0.045f), Solid(w));
                    cv.Shape(Capsule(c + new Vector2(0f, 0.05f), c + new Vector2(-0.22f, -0.16f), 0.045f), Solid(w));
                    break;
                case CosmeticFxSprite.Bar:
                    cv.Shape(RoundBox(c, new Vector2(0.4f, 0.48f), 0.18f), VGrad(w, new Color(1f, 1f, 1f, 0.55f), 0f, 1f));
                    break;
                case CosmeticFxSprite.Band:
                    cv.Shape(RoundBox(c, new Vector2(0.5f, 0.5f), 0f), p => new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(p.x - 0.5f) * 2f), 1.6f)));
                    break;
                case CosmeticFxSprite.Ring:
                    cv.Glow(Subtract(Circle(c, 0.44f), Circle(c, 0.4f)), new Color(1f, 1f, 1f, 0.7f), 0.05f);
                    cv.Shape(Subtract(Circle(c, 0.44f), Circle(c, 0.41f)), Solid(w));
                    break;
                case CosmeticFxSprite.Glow:
                    cv.Shape(Circle(c, 0.5f), p => { float d = Mathf.Clamp01((p - c).magnitude / 0.5f); return new Color(1f, 1f, 1f, (1f - d) * (1f - d)); });
                    break;
                case CosmeticFxSprite.Glint:
                {
                    Sdf g = Union(Ellipse(c, 0.48f, 0.045f), Ellipse(c, 0.045f, 0.48f), Ellipse(c, 0.2f, 0.03f, 45f), Ellipse(c, 0.2f, 0.03f, -45f));
                    cv.Glow(Circle(c, 0.06f), new Color(1f, 1f, 1f, 0.9f), 0.18f);
                    cv.Shape(g, p => new Color(1f, 1f, 1f, Mathf.Clamp01(1.25f - (p - c).magnitude * 2.3f)));
                    break;
                }
                case CosmeticFxSprite.Wisp:
                    cv.Glow(Ellipse(c, 0.12f, 0.2f), new Color(1f, 1f, 1f, 0.55f), 0.3f);
                    cv.Shape(Ellipse(c, 0.12f, 0.2f), Solid(new Color(1f, 1f, 1f, 0.6f)));
                    break;
                case CosmeticFxSprite.Bolt:
                {
                    var pts = new[] { new Vector2(0.15f, 0.5f), new Vector2(0.35f, 0.62f), new Vector2(0.48f, 0.42f), new Vector2(0.66f, 0.58f), new Vector2(0.85f, 0.48f) };
                    for (int k = 0; k < pts.Length - 1; k++)
                    {
                        cv.Glow(Capsule(pts[k], pts[k + 1], 0.012f), new Color(1f, 1f, 1f, 0.8f), 0.06f);
                        cv.Shape(Capsule(pts[k], pts[k + 1], 0.016f), Solid(w));
                    }

                    break;
                }
                case CosmeticFxSprite.ScanLine:
                    cv.Shape(RoundBox(c, new Vector2(0.5f, 0.5f), 0f), p => new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(p.y - 0.5f) * 2f), 2.2f)));
                    cv.Shape(RoundBox(c, new Vector2(0.5f, 0.03f), 0f), Solid(w));
                    break;
                case CosmeticFxSprite.Rays:
                    cv.Shape(Circle(c, 0.5f), p =>
                    {
                        Vector2 q = p - c;
                        float ang = Mathf.Atan2(q.y, q.x) / (2f * Mathf.PI) * 14f;
                        float ray = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * Mathf.PI)), 8f);
                        float fall = Mathf.Clamp01(1f - q.magnitude * 2f);
                        return new Color(1f, 1f, 1f, ray * fall * fall);
                    });
                    break;
            }

            return cv.ToTexture();
        }
    }
}
