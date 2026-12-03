using System;
using AlienDefense.EditorTools.Galactic;
using UnityEditor;
using UnityEngine;
using static AlienDefense.EditorTools.Galactic.GalacticUiArt;

namespace AlienDefense.EditorTools.Social
{
    /// <summary>Icons of the social screens, painted with the project's own cartoon SDF painter (thick navy outline, vertical
    /// gradient, top gloss) into Art/UI/Galactic: the two-alien Friends icon, copy / share / more / search / shield glyphs, the
    /// gold avatar frame and the ON / OFF switch. No external or generated art. Re-runnable.</summary>
    public static class SocialUiArt
    {
        private const int S = 256;

        [MenuItem("AlienDefense/Social/UI 1. Paint Social Icons")]
        public static void PaintMenu() => Debug.Log(PaintAll());

        public static string PaintAll()
        {
            GalacticDataSetup.EnsureFolder(Folder);
            GalacticUiArt.Save("Soc_Friends", Friends(), S, S, Vector4.zero);
            GalacticUiArt.Save("Soc_Copy", Copy(128), 128, 128, Vector4.zero);
            GalacticUiArt.Save("Soc_Share", Share(128), 128, 128, Vector4.zero);
            GalacticUiArt.Save("Soc_More", More(128), 128, 128, Vector4.zero);
            GalacticUiArt.Save("Soc_Search", Search(128), 128, 128, Vector4.zero);
            GalacticUiArt.Save("Soc_Clear", Clear(128), 128, 128, Vector4.zero);
            GalacticUiArt.Save("Soc_Back", Back(128), 128, 128, Vector4.zero);
            GalacticUiArt.Save("Soc_Shield", ShieldOff(128), 128, 128, Vector4.zero);
            GalacticUiArt.Save("Soc_Telescope", Telescope(), S, S, Vector4.zero);
            GalacticUiArt.Save("Soc_Frame", Frame(128), 128, 128, new Vector4(40, 40, 40, 40));
            GalacticUiArt.Save("Soc_SwitchOn", Switch(true), 192, 96, Vector4.zero);
            GalacticUiArt.Save("Soc_SwitchOff", Switch(false), 192, 96, Vector4.zero);
            AssetDatabase.Refresh();
            return "[SocialUiArt] painted 12 social sprites into " + Folder;
        }

        // ------------------------------------------------------------------ shapes

        private static float Ellipse(float x, float y, float cx, float cy, float rx, float ry, float angle = 0f)
        {
            float dx = x - cx, dy = y - cy;
            if (angle != 0f)
            {
                float a = angle * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
                float tx = dx * c + dy * s;
                dy = -dx * s + dy * c;
                dx = tx;
            }

            float px = dx / rx, py = dy / ry;
            return (Mathf.Sqrt(px * px + py * py) - 1f) * Mathf.Min(rx, ry);
        }

        private static float SmoothMin(float a, float b, float k)
        {
            float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
            return Mathf.Lerp(b, a, h) - k * h * (1f - h);
        }

        /// <summary>Alien bust: big domed head narrowing to the chin, shoulders, large glossy eyes, small smile.</summary>
        private static void Alien(Color[] px, float cx, float cy, float k, Color light, Color dark, Color suitLight, Color suitDark)
        {
            Func<float, float, float> body = (x, y) => Mathf.Max(Box(x, y, cx, cy - 74f * k, 46f * k, 34f * k, 24f * k), cy - 100f * k - y);
            Shape(px, S, S, body, suitLight, suitDark, cy - 100f * k, cy - 40f * k, 6f, 0.2f);
            Func<float, float, float> head = (x, y) => SmoothMin(Ellipse(x, y, cx, cy + 16f * k, 56f * k, 52f * k), Ellipse(x, y, cx, cy - 22f * k, 30f * k, 36f * k), 22f * k);
            Shape(px, S, S, head, light, dark, cy - 56f * k, cy + 68f * k, 7f, 0.35f);
            for (int side = -1; side <= 1; side += 2)
            {
                float ex = cx + side * 25f * k, ey = cy + 4f * k;
                Fill(px, S, S, (x, y) => Ellipse(x, y, ex, ey, 14f * k, 22f * k, -side * 24f), Hex(0x0A1022));
                Fill(px, S, S, (x, y) => Circle(x, y, ex - side * 2f * k - 3f * k, ey + 9f * k, 5f * k), Color.white);
                Fill(px, S, S, (x, y) => Circle(x, y, ex + 4f * k, ey - 8f * k, 2.4f * k), new Color(1f, 1f, 1f, 0.75f));
            }

            Fill(px, S, S, (x, y) => Mathf.Max(Mathf.Abs(Circle(x, y, cx, cy - 24f * k, 12f * k)) - 2.2f * k, y - (cy - 29f * k)), Hex(0x0A1022));
        }

        private static Color[] Friends()
        {
            var px = new Color[S * S];
            Alien(px, 168f, 150f, 0.86f, Hex(0x9FF3FF), Hex(0x2C9BE0), Hex(0xFFC65A), Hex(0xE07B18)); // behind: cyan friend
            Alien(px, 96f, 124f, 1.06f, Hex(0xC6FF6E), Hex(0x55B52E), Hex(0xC76BFF), Hex(0x7A2BC4));  // front: the green commander
            return px;
        }

        private static Color[] Copy(int s)
        {
            var px = new Color[s * s];
            Shape(px, s, s, (x, y) => Box(x, y, 76, 74, 34, 38, 10), Hex(0xBFE9FF), Hex(0x5FB4F0), 36, 112, 5f, 0.2f);
            Shape(px, s, s, (x, y) => Box(x, y, 54, 54, 34, 38, 10), Color.white, Hex(0xD6EEFF), 16, 92, 5f, 0f);
            for (int i = 0; i < 3; i++)
            {
                float yy = 70 - i * 16;
                Fill(px, s, s, (x, y) => Segment(x, y, 36, yy, i == 2 ? 60 : 72, yy, 3.5f), Hex(0x2F7FD0));
            }

            return px;
        }

        private static Color[] Share(int s)
        {
            var px = new Color[s * s];
            Func<float, float, float> sd = (x, y) => Mathf.Min(Mathf.Min(Circle(x, y, 34, 64, 17), Mathf.Min(Circle(x, y, 92, 96, 17), Circle(x, y, 92, 32, 17))),
                Mathf.Min(Segment(x, y, 34, 64, 92, 96, 6), Segment(x, y, 34, 64, 92, 32, 6)));
            Shape(px, s, s, sd, Color.white, Hex(0xDDF6E4), 14, 114, 6f, 0f);
            return px;
        }

        private static Color[] More(int s)
        {
            var px = new Color[s * s];
            Shape(px, s, s, (x, y) => Mathf.Min(Circle(x, y, 28, 64, 13), Mathf.Min(Circle(x, y, 64, 64, 13), Circle(x, y, 100, 64, 13))), Color.white, Hex(0xCFE6FF), 50, 78, 5f, 0f);
            return px;
        }

        private static Color[] Search(int s)
        {
            var px = new Color[s * s];
            Shape(px, s, s, (x, y) => Mathf.Min(Mathf.Abs(Circle(x, y, 54, 74, 32)) - 8f, Segment(x, y, 80, 48, 104, 24, 10)), Color.white, Hex(0xCFE6FF), 14, 114, 6f, 0f);
            Fill(px, s, s, (x, y) => Circle(x, y, 54, 74, 24), new Color(0.55f, 0.9f, 1f, 0.45f));
            return px;
        }

        private static Color[] Clear(int s)
        {
            var px = new Color[s * s];
            Shape(px, s, s, (x, y) => Circle(x, y, 64, 64, 46), Hex(0x8FB2DA), Hex(0x4E7DB4), 18, 110, 5f, 0.2f);
            Fill(px, s, s, (x, y) => Mathf.Min(Segment(x, y, 46, 46, 82, 82, 7), Segment(x, y, 46, 82, 82, 46, 7)), Color.white);
            return px;
        }

        private static Color[] Back(int s)
        {
            var px = new Color[s * s];
            Shape(px, s, s, (x, y) => Mathf.Min(Segment(x, y, 26, 64, 102, 64, 10), Mathf.Min(Segment(x, y, 26, 64, 58, 96, 10), Segment(x, y, 26, 64, 58, 32, 10))), Color.white, Hex(0xCFE6FF), 20, 108, 7f, 0f);
            return px;
        }

        private static Color[] ShieldOff(int s)
        {
            var px = new Color[s * s];
            Func<float, float, float> sd = (x, y) => Mathf.Max(SmoothMin(Box(x, y, 64, 80, 38, 30, 12), Ellipse(x, y, 64, 58, 38, 46), 6f), -(y - 8f));
            Shape(px, s, s, sd, Hex(0xFF9A8F), Hex(0xC8323C), 12, 112, 6f, 0.3f);
            Fill(px, s, s, (x, y) => Mathf.Min(Mathf.Abs(Circle(x, y, 64, 64, 22)) - 4.5f, Segment(x, y, 50, 78, 78, 50, 4.5f)), Color.white);
            return px;
        }

        /// <summary>Empty-state illustration: a small alien looking through a radar dish / telescope.</summary>
        private static Color[] Telescope()
        {
            var px = new Color[S * S];
            Alien(px, 100f, 112f, 0.95f, Hex(0xC6FF6E), Hex(0x55B52E), Hex(0x6FC3FF), Hex(0x2666C4));
            Shape(px, S, S, (x, y) => Segment(x, y, 150f, 118f, 216f, 178f, 17f), Hex(0xFFE08A), Hex(0xD98A1E), 100f, 196f, 6f, 0.3f);
            Shape(px, S, S, (x, y) => Segment(x, y, 206f, 168f, 226f, 187f, 24f), Hex(0xBFE9FF), Hex(0x3F8FE0), 150f, 210f, 6f, 0.35f);
            foreach (Vector3 star in new[] { new Vector3(40f, 222f, 12f), new Vector3(150f, 232f, 9f), new Vector3(234f, 92f, 10f) })
            {
                Fill(px, S, S, (x, y) => Star(x, y, star.x, star.y, star.z, star.z * 0.35f), Hex(0xFFF2B0));
            }

            return px;
        }

        private static Color[] Frame(int s)
        {
            var px = new Color[s * s];
            Shape(px, s, s, (x, y) => Mathf.Max(Box(x, y, 64, 64, 56, 56, 22), -Box(x, y, 64, 64, 44, 44, 13)), Hex(0xFFF0A8), Hex(0xE08A12), 8, 120, 5f, 0.25f);
            Fill(px, s, s, (x, y) => Mathf.Abs(Box(x, y, 64, 64, 50, 50, 18)) - 1.2f, new Color(1f, 1f, 1f, 0.55f));
            return px;
        }

        private static Color[] Switch(bool on)
        {
            const int w = 192, h = 96;
            var px = new Color[w * h];
            Shape(px, w, h, (x, y) => Box(x, y, 96, 48, 86, 38, 38), on ? Hex(0x8CF26A) : Hex(0x6E87A8), on ? Hex(0x2E9C34) : Hex(0x3B5270), 10, 86, 6f, 0.2f);
            float kx = on ? 140f : 52f;
            Shape(px, w, h, (x, y) => Circle(x, y, kx, 48, 31), Color.white, Hex(0xC9DCF2), 16, 80, 4f, 0f);
            return px;
        }
    }
}
