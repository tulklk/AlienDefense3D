using System.IO;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.BattleUi
{
    /// <summary>Generated art for the battle result / pause UI, painted in code so it needs no new source files and
    /// can be regenerated any time (written to Art/Sprite/Play/BattleUI):
    ///  - defeatpanel.png: winpanel.png with the golden banner turned red-orange, the baked "Victory!" wiped (the
    ///    word is live text) and green zombie slime dripping off the banner's top edge;
    ///  - nextbtn.png: continuebtn.png with its baked word wiped (the label is live text);
    ///  - pedestal_gold / _silver / _bronze.png, spotlight.png: the damage-leader podium;
    ///  - reward_tile.png: a grey glossy tile, tinted per reward;
    ///  - hud_button.png, icon_speed.png, icon_pause.png: the in-match pause / speed buttons.
    /// Every painter supersamples 4x per pixel, so edges are smooth at any size.</summary>
    internal static class BattleUiArt
    {
        public const string Dir = "Assets/_Game/Art/Sprite/Play/BattleUI";
        private const string WinPanelPath = "Assets/_Game/Art/Sprite/Play/WinPanel/winpanel.png";
        private const string ContinuePath = "Assets/_Game/Art/Sprite/Play/PausePanel/continuebtn.png";

        public static Sprite DefeatPanel => Load("defeatpanel");
        public static Sprite NextButton => Load("nextbtn");
        public static Sprite PedestalGold => Load("pedestal_gold");
        public static Sprite PedestalSilver => Load("pedestal_silver");
        public static Sprite PedestalBronze => Load("pedestal_bronze");
        public static Sprite Spotlight => Load("spotlight");
        public static Sprite RewardTile => Load("reward_tile");
        public static Sprite HudButton => Load("hud_button");
        public static Sprite SpeedIcon => Load("icon_speed");
        public static Sprite PauseIcon => Load("icon_pause");

        // Pause panel kit (2026-11-11 redesign after the user's reference): all 9-sliced except the band and knob.
        public static Sprite PausePanelFrame => Load("pause_panel");
        public static Sprite TitleTab => Load("title_tab");
        public static Sprite TitleKnob => Load("title_knob");
        public static Sprite GlowBand => Load("glow_band");
        public static Sprite InnerBox => Load("inner_box");
        public static Sprite Slot => Load("slot");
        public static Sprite SlotSelected => Load("slot_selected");
        public static Sprite GridButton => Load("grid_button");

        private static readonly Color Outline = new Color(0.05f, 0.09f, 0.22f, 1f);

        [MenuItem("AlienDefense/Setup/HUD/Battle UI/Regenerate Battle UI Art")]
        private static void RegenerateFromMenu()
        {
            GenerateAll();
            Debug.Log("[BattleUiArt] Regenerated the battle UI sprites in " + Dir);
        }

        /// <summary>Paints every sprite (overwriting older versions in place, so references survive).</summary>
        public static void GenerateAll()
        {
            EnsureFolder(Dir);
            PaintDefeatPanel();
            PaintNextButton();
            PaintPedestal("pedestal_gold", new Color(1f, 0.88f, 0.4f), new Color(0.95f, 0.62f, 0.1f), new Color(0.55f, 0.3f, 0.04f));
            PaintPedestal("pedestal_silver", new Color(0.9f, 0.95f, 1f), new Color(0.64f, 0.72f, 0.83f), new Color(0.34f, 0.4f, 0.52f));
            PaintPedestal("pedestal_bronze", new Color(1f, 0.7f, 0.44f), new Color(0.86f, 0.45f, 0.2f), new Color(0.46f, 0.2f, 0.07f));
            PaintSpotlight();
            PaintRewardTile();
            PaintHudButton();
            PaintSpeedIcon();
            PaintPauseIcon();
            SetBorder("reward_tile", new Vector4(40, 40, 40, 40));
            SetBorder("hud_button", new Vector4(44, 44, 44, 44));

            PaintPausePanelFrame();
            PaintTitleTab();
            PaintTitleKnob();
            PaintGlowBand();
            PaintInnerBox();
            PaintSlot();
            PaintSlotSelected();
            PaintGridButton();
            SetBorder("pause_panel", new Vector4(70, 70, 70, 70));
            SetBorder("title_tab", new Vector4(44, 44, 44, 44));
            SetBorder("inner_box", new Vector4(40, 40, 40, 40));
            SetBorder("slot", new Vector4(30, 30, 30, 30));
            SetBorder("slot_selected", new Vector4(34, 34, 34, 34));
        }

        // ------------------------------------------------------------------------------------------------ panels

        /// <summary>Banner pixels (orange/yellow, top 240 rows) are hue-rotated to red-orange; the plate's baked word
        /// is replaced row by row with a blend of the plate colour on either side of it; slime goes on top.</summary>
        private static void PaintDefeatPanel()
        {
            Texture2D source = Read(WinPanelPath);
            int w = source.width, h = source.height;
            Color[] px = source.GetPixels();
            Object.DestroyImmediate(source);

            // 1. wipe "Victory!" (rows/columns measured on the 1024 x 1536 art; y counted from the top)
            const int textTop = 84, textBottom = 198, textLeft = 345, textRight = 690;
            for (int y = textTop; y <= textBottom; y++)
            {
                Color left = Get(px, w, h, textLeft - 6, y);
                Color right = Get(px, w, h, textRight + 6, y);
                for (int x = textLeft; x <= textRight; x++)
                {
                    float t = (x - textLeft) / (float)(textRight - textLeft);
                    Set(px, w, h, x, y, Color.Lerp(left, right, t));
                }
            }

            // 2. gold -> red-orange on the banner, yellow -> orange in the glow under it
            for (int y = 0; y < 330; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Color c = Get(px, w, h, x, y);
                    if (c.a < 0.02f)
                    {
                        continue;
                    }

                    Color.RGBToHSV(c, out float hue, out float sat, out float val);
                    if (hue < 0.04f || hue > 0.2f || sat < 0.25f)
                    {
                        continue;
                    }

                    // Inside the banner (above its bottom rim) the old orange->yellow hue ramp becomes a red->orange
                    // ramp with matching brightness, so the bevel and gradient survive; the glow under it turns orange.
                    Color shifted;
                    if (y < 203)
                    {
                        float t = Mathf.InverseLerp(0.06f, 0.19f, hue);
                        shifted = Color.HSVToRGB(Mathf.Lerp(0.005f, 0.055f, t), Mathf.Lerp(0.92f, 0.78f, t), val * Mathf.Lerp(0.8f, 1f, t));
                    }
                    else
                    {
                        shifted = Color.HSVToRGB(0.07f, sat * 0.9f, val);
                    }

                    shifted.a = c.a;
                    Set(px, w, h, x, y, shifted);
                }
            }

            // 3. slime along the banner's top edge
            var top = new int[w];
            for (int x = 0; x < w; x++)
            {
                top[x] = -1;
                for (int y = 20; y < 160; y++)
                {
                    if (Get(px, w, h, x, y).a > 0.5f)
                    {
                        top[x] = y;
                        break;
                    }
                }
            }

            var random = new System.Random(7);
            var drips = new System.Collections.Generic.List<Vector4>(); // x, top y, length, radius
            for (int x = 92; x < w - 92; x += 30 + random.Next(34))
            {
                if (top[x] < 0)
                {
                    continue;
                }

                drips.Add(new Vector4(x, top[x] + 8, 8 + random.Next(30), 9 + random.Next(7)));
            }

            Color slimeLight = new Color(0.62f, 0.95f, 0.22f);
            Color slimeDark = new Color(0.3f, 0.72f, 0.08f);
            Color slimeEdge = new Color(0.1f, 0.33f, 0.04f);
            for (int y = 10; y < 230; y++)
            {
                for (int x = 70; x < w - 70; x++)
                {
                    if (top[x] < 0)
                    {
                        continue;
                    }

                    var p = new Vector2(x, y);
                    // band: a wobbly strip hugging the edge
                    float wobble = 3.5f * Mathf.Sin(x * 0.07f) + 2f * Mathf.Sin(x * 0.19f + 1.3f);
                    float bandTop = top[x] - 9 + wobble * 0.4f;
                    float bandBottom = top[x] + 15 + wobble;
                    float d = Mathf.Max(bandTop - y, y - bandBottom);
                    foreach (Vector4 drip in drips)
                    {
                        float dx = x - drip.x;
                        if (Mathf.Abs(dx) > drip.w * 1.3f + 6f)
                        {
                            continue;
                        }

                        // a drip: a column narrowing slightly, ending in a fat drop; smooth-unioned with the band
                        float end = drip.y + drip.z;
                        float cy = Mathf.Clamp(y, drip.y, end);
                        float radius = Mathf.Lerp(drip.w * 0.85f, drip.w, Mathf.InverseLerp(drip.y, end, cy));
                        float column = Vector2.Distance(p, new Vector2(drip.x, cy)) - radius;
                        float drop = Vector2.Distance(p, new Vector2(drip.x, end)) - drip.w * 1.25f;
                        float dd = Mathf.Min(column, drop);
                        float k = 8f; // smooth minimum: goo melts into the band instead of meeting it at an angle
                        float hh = Mathf.Clamp01(0.5f + 0.5f * (dd - d) / k);
                        d = Mathf.Lerp(dd, d, hh) - k * hh * (1f - hh);
                    }

                    if (d > 3f)
                    {
                        continue;
                    }

                    Color body = Color.Lerp(slimeLight, slimeDark, Mathf.InverseLerp(top[x] - 8, top[x] + 50, y));
                    if (d > -8f)
                    {
                        body = Color.Lerp(body, slimeDark * 0.85f, 0.45f); // darker towards the rim
                    }

                    if (y < bandTop + 7f && d < -5f)
                    {
                        body = Color.Lerp(body, new Color(0.85f, 1f, 0.6f), 0.55f); // wet highlight along the top
                    }

                    Color c = d > -3f ? slimeEdge : body;

                    float alpha = Mathf.Clamp01(3f - d) / 1f;
                    alpha = Mathf.Clamp01(alpha);
                    Color under = Get(px, w, h, x, y);
                    Color mixed = Color.Lerp(under, c, alpha);
                    mixed.a = Mathf.Max(under.a, alpha);
                    Set(px, w, h, x, y, mixed);
                }
            }

            Write("defeatpanel", w, h, px);
        }

        /// <summary>The baked "Continue" is replaced by a row-wise blend of the face colour left and right of it.</summary>
        private static void PaintNextButton()
        {
            Texture2D source = Read(ContinuePath);
            int w = source.width, h = source.height;
            Color[] px = source.GetPixels();
            Object.DestroyImmediate(source);

            const int top = 280, bottom = 580, left = 250, right = 1545;
            for (int y = top; y <= bottom; y++)
            {
                Color a = Get(px, w, h, left - 12, y);
                Color b = Get(px, w, h, right + 12, y);
                for (int x = left; x <= right; x++)
                {
                    Set(px, w, h, x, y, Color.Lerp(a, b, (x - left) / (float)(right - left)));
                }
            }

            Write("nextbtn", w, h, px);
        }

        // ------------------------------------------------------------------------------------------------ podium

        /// <summary>Two stacked discs seen from the gameplay angle: a wide base and a narrower top, each with a lit
        /// top face, a cylinder-shaded side and a dark outline.</summary>
        private static void PaintPedestal(string name, Color topColor, Color sideColor, Color edgeColor)
        {
            const int w = 420, h = 230;
            var discs = new[]
            {
                // centre x, top-face centre y, radius x, radius y, thickness
                new[] { 210f, 128f, 196f, 50f, 38f },
                new[] { 210f, 92f, 152f, 38f, 32f },
            };

            Paint(name, w, h, (x, y) =>
            {
                Color result = Color.clear;
                foreach (float[] disc in discs)
                {
                    float cx = disc[0], cy = disc[1], rx = disc[2], ry = disc[3], thick = disc[4];
                    float face = EllipseDistance(x, y, cx, cy, rx, ry);
                    float bottom = EllipseDistance(x, y, cx, cy + thick, rx, ry);
                    float side = Mathf.Max(Mathf.Abs(x - cx) - rx, Mathf.Max(cy - y, y - (cy + thick)));
                    float silhouette = Mathf.Min(face, Mathf.Min(bottom, side));
                    if (silhouette > 1f)
                    {
                        continue;
                    }

                    Color c;
                    if (face <= 0f)
                    {
                        // lit top: brighter towards the back-left, a soft rim near the edge
                        float u = (x - cx) / rx, v = (y - cy) / ry;
                        float light = Mathf.Clamp01(1f - Mathf.Sqrt((u + 0.35f) * (u + 0.35f) + (v + 0.4f) * (v + 0.4f)) * 0.6f);
                        c = Color.Lerp(topColor * 0.92f, Color.Lerp(topColor, Color.white, 0.55f), light);
                        if (face > -6f)
                        {
                            c = Color.Lerp(c, Color.white, 0.45f); // rim highlight
                        }
                    }
                    else
                    {
                        float u = Mathf.Clamp((x - cx) / rx, -1f, 1f);
                        float shade = Mathf.Cos(u * Mathf.PI * 0.5f);
                        c = Color.Lerp(edgeColor, sideColor, Mathf.Pow(shade, 0.7f));
                        if (u > -0.55f && u < -0.35f)
                        {
                            c = Color.Lerp(c, Color.white, 0.25f); // vertical specular streak
                        }
                    }

                    bool edge = silhouette > -4f || (face > -2.5f && face < 1.5f && y > cy);
                    if (edge)
                    {
                        c = Outline;
                    }

                    c.a = Mathf.Clamp01(1f - silhouette);
                    result = Over(result, c);
                }

                return result;
            });
        }

        /// <summary>A soft vertical light beam, wide and bright at the bottom, fading out upwards.</summary>
        private static void PaintSpotlight()
        {
            const int w = 256, h = 384;
            Paint("spotlight", w, h, (x, y) =>
            {
                float v = y / (float)h;              // 0 top, 1 bottom
                float halfWidth = Mathf.Lerp(0.26f, 0.46f, v) * w;
                float dx = Mathf.Abs(x - w * 0.5f);
                float edge = Mathf.Clamp01((halfWidth - dx) / (w * 0.14f));
                float fade = Mathf.Pow(v, 1.6f);
                float core = Mathf.Clamp01(1f - dx / (halfWidth * 0.7f)) * 0.35f;
                float a = Mathf.Clamp01((edge * 0.75f + core) * fade);
                return new Color(1f, 1f, 1f, a);
            });
        }

        // ------------------------------------------------------------------------------------------------ tiles / HUD

        /// <summary>Grey so the reward's colour can tint it: lighter body, darker bottom bevel, light inner rim,
        /// dark outline, gloss on the upper half.</summary>
        private static void PaintRewardTile()
        {
            const int s = 192;
            Paint("reward_tile", s, s, (x, y) =>
            {
                float d = RoundedRectDistance(x, y, s * 0.5f, s * 0.5f, s * 0.5f - 4f, s * 0.5f - 4f, 34f);
                if (d > 1f)
                {
                    return Color.clear;
                }

                float g;
                if (d > -6f)
                {
                    g = 0.22f; // outline
                }
                else
                {
                    float v = y / (float)s;
                    g = v > 0.8f ? 0.66f : Mathf.Lerp(1f, 0.84f, v / 0.8f);
                    if (d > -11f && v < 0.8f)
                    {
                        g = 1f; // inner rim
                    }

                    if (v < 0.42f && d < -14f)
                    {
                        g = Mathf.Lerp(g, 1f, 0.25f); // gloss
                    }
                }

                return new Color(g, g, g, Mathf.Clamp01(1f - d));
            });
        }

        /// <summary>Dark translucent rounded square with a faint light rim (9-sliced).</summary>
        private static void PaintHudButton()
        {
            const int s = 128;
            Paint("hud_button", s, s, (x, y) =>
            {
                float d = RoundedRectDistance(x, y, s * 0.5f, s * 0.5f, s * 0.5f - 3f, s * 0.5f - 3f, 30f);
                if (d > 1f)
                {
                    return Color.clear;
                }

                Color c = d > -3f
                    ? new Color(0f, 0f, 0f, 0.55f)
                    : d > -7f ? new Color(0.75f, 0.85f, 1f, 0.38f) : new Color(0.05f, 0.08f, 0.17f, 0.74f);
                if (d <= -7f && y < s * 0.45f)
                {
                    c = Color.Lerp(c, new Color(0.2f, 0.26f, 0.42f, 0.78f), 0.5f);
                }

                c.a *= Mathf.Clamp01(1f - d);
                return c;
            });
        }

        /// <summary>White ">>" with a dark outline.</summary>
        private static void PaintSpeedIcon()
        {
            const int s = 128;
            var first = new[] { new Vector2(18, 26), new Vector2(62, 64), new Vector2(18, 102) };
            var second = new[] { new Vector2(60, 26), new Vector2(104, 64), new Vector2(60, 102) };
            Paint("icon_speed", s, s, (x, y) =>
            {
                var p = new Vector2(x, y);
                float d = Mathf.Min(PolygonDistance(p, first), PolygonDistance(p, second)) - 5f;
                return Glyph(d);
            });
        }

        private static void PaintPauseIcon()
        {
            const int s = 128;
            Paint("icon_pause", s, s, (x, y) =>
            {
                float d = Mathf.Min(RoundedRectDistance(x, y, 44f, 64f, 13f, 38f, 8f), RoundedRectDistance(x, y, 84f, 64f, 13f, 38f, 8f));
                return Glyph(d);
            });
        }

        private static Color Glyph(float d)
        {
            if (d > 7f)
            {
                return Color.clear;
            }

            Color c = d > -1f ? new Color(0.04f, 0.06f, 0.14f, 1f) : Color.white;
            c.a = Mathf.Clamp01(7f - d);
            return c;
        }

        // ------------------------------------------------------------------------------------------------ pause kit

        private static readonly Color Navy = new Color(0.05f, 0.11f, 0.3f, 1f);

        /// <summary>The panel body: soft cyan halo outside, navy outline, a bright cyan rim (lighter on top), a thin
        /// dark seam, then the blue body (lighter at the top) with an inner glow along its edge. 9-sliced (70 px).</summary>
        private static void PaintPausePanelFrame()
        {
            const int s = 192;
            Paint("pause_panel", s, s, (x, y) =>
            {
                float d = RoundedRectDistance(x, y, s * 0.5f, s * 0.5f, s * 0.5f - 10f, s * 0.5f - 10f, 46f);
                float v = y / s;
                if (d > 0f)
                {
                    float halo = Mathf.Clamp01(1f - d / 10f);
                    return new Color(0.3f, 0.85f, 1f, 0.45f * halo * halo);
                }

                Color c;
                if (d > -5f)
                {
                    c = Navy;
                }
                else if (d > -14f)
                {
                    c = Color.Lerp(new Color(0.55f, 0.95f, 1f), new Color(0.18f, 0.62f, 1f), v);
                    if (d > -8f)
                    {
                        c = Color.Lerp(c, Color.white, 0.25f * (1f - v)); // gloss on the rim's outer half
                    }
                }
                else if (d > -18f)
                {
                    c = new Color(0.06f, 0.26f, 0.66f);
                }
                else
                {
                    c = Color.Lerp(new Color(0.17f, 0.55f, 0.94f), new Color(0.1f, 0.38f, 0.82f), v);
                    float glow = Mathf.Clamp01(1f - (-d - 18f) / 16f);
                    c = Color.Lerp(c, new Color(0.35f, 0.82f, 1f), 0.45f * glow * glow);
                }

                c.a = 1f;
                return c;
            });
        }

        /// <summary>The floating title tab: navy outline, blue frame, glossy mint-green plate (lighter top half,
        /// darker bevel at the bottom, a white highlight line). 9-sliced (44 px).</summary>
        private static void PaintTitleTab()
        {
            const int w = 192, h = 112;
            Paint("title_tab", w, h, (x, y) =>
            {
                float d = RoundedRectDistance(x, y, w * 0.5f, h * 0.5f, w * 0.5f - 3f, h * 0.5f - 3f, 30f);
                if (d > 1f)
                {
                    return Color.clear;
                }

                float v = y / h;
                Color c;
                if (d > -4f)
                {
                    c = Navy;
                }
                else if (d > -11f)
                {
                    c = Color.Lerp(new Color(0.4f, 0.8f, 1f), new Color(0.13f, 0.48f, 0.95f), v);
                }
                else if (d > -14f)
                {
                    c = new Color(0.04f, 0.32f, 0.3f); // dark line between the frame and the plate
                }
                else
                {
                    c = v < 0.5f
                        ? Color.Lerp(new Color(0.55f, 1f, 0.8f), new Color(0.3f, 0.92f, 0.66f), v * 2f)
                        : Color.Lerp(new Color(0.18f, 0.82f, 0.58f), new Color(0.1f, 0.66f, 0.47f), (v - 0.5f) * 2f);
                    if (d > -19f && v < 0.5f)
                    {
                        c = Color.Lerp(c, Color.white, 0.55f); // highlight line under the top edge
                    }
                }

                c.a = Mathf.Clamp01(1f - d);
                return c;
            });
        }

        /// <summary>The little blue capsules that hold the title tab to the panel on both ends.</summary>
        private static void PaintTitleKnob()
        {
            const int w = 48, h = 80;
            Paint("title_knob", w, h, (x, y) =>
            {
                float d = RoundedRectDistance(x, y, w * 0.5f, h * 0.5f, w * 0.5f - 3f, h * 0.5f - 3f, 14f);
                if (d > 1f)
                {
                    return Color.clear;
                }

                float v = y / h;
                Color c = d > -4f ? Navy : Color.Lerp(new Color(0.45f, 0.85f, 1f), new Color(0.12f, 0.45f, 0.92f), v);
                c.a = Mathf.Clamp01(1f - d);
                return c;
            });
        }

        /// <summary>A soft horizontal light streak (white, tinted cyan in the UI) behind the "Perfect Clear" line.</summary>
        private static void PaintGlowBand()
        {
            const int w = 256, h = 64;
            Paint("glow_band", w, h, (x, y) =>
            {
                float u = (x / w - 0.5f) * 2f, v = (y / h - 0.5f) * 2f;
                float a = Mathf.Clamp01(1f - u * u) * Mathf.Clamp01(1f - v * v);
                return new Color(1f, 1f, 1f, a * a);
            });
        }

        /// <summary>The darker sub-panel behind the podium: navy outline, light blue rim, deep blue fill with a
        /// shadow under its top edge. 9-sliced (40 px).</summary>
        private static void PaintInnerBox()
        {
            const int s = 128;
            Paint("inner_box", s, s, (x, y) =>
            {
                float d = RoundedRectDistance(x, y, s * 0.5f, s * 0.5f, s * 0.5f - 2f, s * 0.5f - 2f, 22f);
                if (d > 1f)
                {
                    return Color.clear;
                }

                Color c;
                if (d > -3f)
                {
                    c = new Color(0.04f, 0.13f, 0.36f);
                }
                else if (d > -6f)
                {
                    c = new Color(0.22f, 0.52f, 0.92f);
                }
                else
                {
                    c = Color.Lerp(new Color(0.06f, 0.21f, 0.52f), new Color(0.09f, 0.29f, 0.66f), y / s);
                    if (y < 18f)
                    {
                        c = Color.Lerp(c, new Color(0.03f, 0.12f, 0.33f), 0.5f * (1f - y / 18f)); // inner shadow
                    }
                }

                c.a = Mathf.Clamp01(1f - d);
                return c;
            });
        }

        /// <summary>An empty ability slot: rounded square, navy outline, blue rim, deep blue inside. 9-sliced.</summary>
        private static void PaintSlot()
        {
            const int s = 96;
            Paint("slot", s, s, (x, y) =>
            {
                float d = RoundedRectDistance(x, y, s * 0.5f, s * 0.5f, s * 0.5f - 2f, s * 0.5f - 2f, 16f);
                if (d > 1f)
                {
                    return Color.clear;
                }

                Color c;
                if (d > -3f)
                {
                    c = Navy;
                }
                else if (d > -6f)
                {
                    c = new Color(0.2f, 0.5f, 0.92f);
                }
                else
                {
                    c = Color.Lerp(new Color(0.05f, 0.18f, 0.46f), new Color(0.08f, 0.26f, 0.6f), y / s);
                    if (y < 14f)
                    {
                        c = Color.Lerp(c, new Color(0.02f, 0.1f, 0.3f), 0.5f * (1f - y / 14f));
                    }
                }

                c.a = Mathf.Clamp01(1f - d);
                return c;
            });
        }

        /// <summary>The "selected" overlay of a slot: a dashed silver frame with solid corner brackets.</summary>
        private static void PaintSlotSelected()
        {
            const int s = 112;
            Paint("slot_selected", s, s, (x, y) =>
            {
                float d = RoundedRectDistance(x, y, s * 0.5f, s * 0.5f, s * 0.5f - 3f, s * 0.5f - 3f, 18f);
                if (d > 1f || d < -9f)
                {
                    return Color.clear;
                }

                float fromLeft = x, fromRight = s - x, fromTop = y, fromBottom = s - y;
                bool corner = Mathf.Min(fromLeft, fromRight) < 30f && Mathf.Min(fromTop, fromBottom) < 30f;
                bool horizontalEdge = Mathf.Min(fromTop, fromBottom) < Mathf.Min(fromLeft, fromRight);
                float along = horizontalEdge ? x : y;
                bool dash = corner || Mathf.Repeat(along, 14f) < 8f;
                if (!dash)
                {
                    return Color.clear;
                }

                Color c = d > -2f || d < -7f ? Navy : new Color(0.92f, 0.95f, 1f);
                c.a = Mathf.Clamp01(1f - d) * Mathf.Clamp01(d + 9f);
                return c;
            });
        }

        /// <summary>The bright blue square at the end of the ability row with a 2 x 2 grid of white tiles.</summary>
        private static void PaintGridButton()
        {
            const int s = 112;
            Paint("grid_button", s, s, (x, y) =>
            {
                float d = RoundedRectDistance(x, y, s * 0.5f, s * 0.5f, s * 0.5f - 3f, s * 0.5f - 3f, 18f);
                if (d > 1f)
                {
                    return Color.clear;
                }

                float v = y / s;
                Color c;
                if (d > -4f)
                {
                    c = Navy;
                }
                else if (d > -9f)
                {
                    c = Color.Lerp(new Color(0.75f, 0.95f, 1f), new Color(0.35f, 0.75f, 1f), v);
                }
                else
                {
                    c = Color.Lerp(new Color(0.3f, 0.66f, 1f), new Color(0.14f, 0.45f, 0.95f), v);
                }

                // 2 x 2 white rounded tiles with a dark rim
                float tile = float.MaxValue;
                foreach (float tx in new[] { 40f, 72f })
                {
                    foreach (float ty in new[] { 40f, 72f })
                    {
                        tile = Mathf.Min(tile, RoundedRectDistance(x, y, tx, ty, 12f, 12f, 4f));
                    }
                }

                if (tile < 3f && d < -9f)
                {
                    c = tile > 0f ? Navy : Color.white;
                }

                c.a = Mathf.Clamp01(1f - d);
                return c;
            });
        }

        // ------------------------------------------------------------------------------------------------ helpers

        private static float EllipseDistance(float x, float y, float cx, float cy, float rx, float ry)
        {
            float u = (x - cx) / rx, v = (y - cy) / ry;
            return (Mathf.Sqrt(u * u + v * v) - 1f) * Mathf.Min(rx, ry);
        }

        private static float RoundedRectDistance(float x, float y, float cx, float cy, float hx, float hy, float r)
        {
            float qx = Mathf.Abs(x - cx) - hx + r;
            float qy = Mathf.Abs(y - cy) - hy + r;
            float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
            return outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        private static float PolygonDistance(Vector2 p, Vector2[] v)
        {
            float d = (p - v[0]).sqrMagnitude;
            float sign = 1f;
            for (int i = 0, j = v.Length - 1; i < v.Length; j = i, i++)
            {
                Vector2 e = v[j] - v[i];
                Vector2 w = p - v[i];
                Vector2 b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Vector2.Dot(e, e));
                d = Mathf.Min(d, b.sqrMagnitude);
                bool c1 = p.y >= v[i].y, c2 = p.y < v[j].y, c3 = e.x * w.y > e.y * w.x;
                if ((c1 && c2 && c3) || (!c1 && !c2 && !c3))
                {
                    sign = -sign;
                }
            }

            return sign * Mathf.Sqrt(d);
        }

        private static Color Over(Color under, Color over)
        {
            float a = over.a + under.a * (1f - over.a);
            if (a <= 0f)
            {
                return Color.clear;
            }

            Color c = (over * over.a + under * under.a * (1f - over.a)) / a;
            c.a = a;
            return c;
        }

        /// <summary>Paints a w x h sprite; <paramref name="shade"/> gets (x, y) with y counted from the TOP and is
        /// sampled 4 times per pixel.</summary>
        private static void Paint(string name, int w, int h, System.Func<float, float, Color> shade)
        {
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Color sum = Color.clear;
                    for (int s = 0; s < 4; s++)
                    {
                        float sx = x + 0.25f + 0.5f * (s & 1);
                        float sy = y + 0.25f + 0.5f * (s >> 1);
                        Color c = shade(sx, sy);
                        sum += new Color(c.r * c.a, c.g * c.a, c.b * c.a, c.a);
                    }

                    sum /= 4f;
                    Color outColor = sum.a > 0f ? new Color(sum.r / sum.a, sum.g / sum.a, sum.b / sum.a, sum.a) : Color.clear;
                    px[(h - 1 - y) * w + x] = outColor;
                }
            }

            Write(name, w, h, px);
        }

        private static Color Get(Color[] px, int w, int h, int x, int yFromTop)
        {
            x = Mathf.Clamp(x, 0, w - 1);
            yFromTop = Mathf.Clamp(yFromTop, 0, h - 1);
            return px[(h - 1 - yFromTop) * w + x];
        }

        private static void Set(Color[] px, int w, int h, int x, int yFromTop, Color c)
        {
            if (x < 0 || x >= w || yFromTop < 0 || yFromTop >= h)
            {
                return;
            }

            px[(h - 1 - yFromTop) * w + x] = c;
        }

        private static Texture2D Read(string path)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.LoadImage(File.ReadAllBytes(path));
            return texture;
        }

        private static void Write(string name, int w, int h, Color[] px)
        {
            string path = Dir + "/" + name + ".png";
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false);
            texture.SetPixels(px);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single; // the project preset defaults to Multiple
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();
        }

        private static void SetBorder(string name, Vector4 border)
        {
            string path = Dir + "/" + name + ".png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null)
            {
                return;
            }

            importer.spriteBorder = border;
            importer.SaveAndReimport();
        }

        private static Sprite Load(string name)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>(Dir + "/" + name + ".png");
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
