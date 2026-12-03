using System.Collections.Generic;
using UnityEngine;

namespace AlienDefense.EditorTools.Saucers
{
    /// <summary>The 45 ability icon compositions, in SaucerAbilityData order (saucer 01..15 x Signature / Advanced /
    /// Ultimate). Each one is its own arrangement of motifs and colours - none is a recolour of another.</summary>
    public static class SaucerIconRecipes
    {
        private static Color C(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out Color c); return c; }

        private static IconRecipe R(string top, string bottom, System.Action<SaucerIconPainter> paint) =>
            new IconRecipe { Top = C(top), Bottom = C(bottom), Paint = paint };

        private static readonly Color Green = new Color(0.35f, 1f, 0.45f), Cyan = new Color(0.3f, 0.9f, 1f), Gold = new Color(1f, 0.78f, 0.25f),
            Orange = new Color(1f, 0.5f, 0.12f), Red = new Color(1f, 0.25f, 0.2f), Lime = new Color(0.65f, 1f, 0.2f), Violet = new Color(0.7f, 0.4f, 1f),
            Ice = new Color(0.65f, 0.92f, 1f), White = new Color(1f, 1f, 1f), Yellow = new Color(1f, 0.92f, 0.3f), Pink = new Color(1f, 0.45f, 0.7f);

        public static readonly IconRecipe[] All =
        {
            // ---- 01 Galactic Scout
            R("2BB38A", "0D3B4A", p => { p.Magnet(new Vector3(-0.3f, 0.2f, 0f), 1.05f, -25f); p.Dots(new Vector3(0.75f, 0.1f, 0f), 0.55f, 6, 0.13f, Green, 11); p.Orb(new Vector3(0.95f, -0.85f, -0.3f), 0.2f, Green); }),
            R("2F7BE0", "11224F", p => { p.Saucer(new Vector3(0.25f, 0.15f, 0f), 1.0f, new Color(0.7f, 0.74f, 0.8f), Cyan, 20f); p.SpeedLines(new Vector3(-0.95f, 0.15f, 0.2f), 1f, Cyan); p.Chevrons(new Vector3(0.65f, -0.95f, -0.2f), 0.42f, Yellow, 2); }),
            R("7B4BE0", "1E1247", p => { p.Burst(new Vector3(0f, 0.1f, 0.5f), 1.45f, Violet); p.Star(new Vector3(0f, 0.15f, 0f), 1.0f, Gold, 5, 0.45f, p.Metal(new Color(1f, 0.9f, 0.6f))); p.Ring(new Vector3(0f, 0.1f, 0f), new Vector3(72f, 0f, 0f), 1.3f, 0.05f, Cyan); p.Saucer(new Vector3(0f, -1.05f, -0.4f), 0.45f, new Color(0.7f, 0.74f, 0.8f), Cyan); }),
            // ---- 02 Nova Defender
            R("2E5FD0", "0C1A3E", p => { p.Shield(new Vector3(0f, 0.25f, 0.5f), 1.25f, new Color(0.25f, 0.55f, 1f), new Color(0.85f, 0.88f, 0.95f)); p.Base(new Vector3(0f, -0.85f, -0.4f), 0.85f, Cyan); }),
            R("D2463A", "45100F", p => { p.Burst(new Vector3(0f, 0.05f, 0.6f), 1.5f, Orange); p.Shield(new Vector3(0f, 0.05f, 0f), 1.15f, new Color(0.95f, 0.3f, 0.2f), new Color(1f, 0.8f, 0.35f)); p.Plus(new Vector3(0f, 0.1f, -0.4f), 0.42f, White); }),
            R("3A4FA8", "101634", p => { p.Burst(new Vector3(0.1f, 0.2f, 0.7f), 1.4f, Orange); p.Tower(new Vector3(-0.55f, -0.75f, 0f), 0.85f, Orange); p.Base(new Vector3(0.6f, -0.95f, -0.2f), 0.55f, Cyan); p.Shield(new Vector3(0.62f, 0.4f, -0.3f), 0.5f, Gold, White); }),
            // ---- 03 Quantum Engineer
            R("24A65C", "0B3323", p => { p.Ring(new Vector3(0f, 0.05f, 0.3f), new Vector3(65f, 25f, 0f), 1.1f, 0.05f, Cyan); p.Magnet(new Vector3(0f, 0.25f, 0f), 0.95f, 180f); p.Dots(new Vector3(0f, -0.75f, 0f), 0.7f, 5, 0.12f, Green, 31); }),
            R("2C9C9E", "0C2E36", p => { p.RoboArm(new Vector3(-0.6f, -1.15f, 0f), 0.95f); p.Tower(new Vector3(0.75f, -0.95f, 0f), 0.62f, Green); p.Gear(new Vector3(0.8f, 0.75f, 0.2f), 0.38f, Gold); }),
            R("5B2FA8", "180C33", p => { p.Gear(new Vector3(0f, 0f, 0.3f), 1.1f, new Color(0.78f, 0.8f, 0.86f)); p.Bolt(new Vector3(0f, 0.02f, -0.3f), 0.75f, Yellow); p.Ring(new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 0f), 1.35f, 0.04f, Violet); }),
            // ---- 04 Velocity X
            R("2B6FE8", "0C1C4C", p => { p.Gear(new Vector3(-0.35f, 0.05f, 0f), 0.95f, new Color(0.92f, 0.94f, 0.98f)); p.Orb(new Vector3(-0.35f, 0.05f, -0.35f), 0.25f, Cyan, 2.6f); p.SpeedLines(new Vector3(0.85f, 0.05f, 0.1f), 0.95f, Orange); }),
            R("E0782B", "4A1A08", p => { p.Saucer(new Vector3(0.05f, 0.35f, 0f), 0.85f, new Color(0.95f, 0.95f, 0.98f), Cyan, 24f); p.Beam(new Vector3(0.05f, -1.05f, 0.1f), 0.95f); p.Zombie(new Vector3(0.05f, -0.75f, -0.3f), 0.32f); p.Flame(new Vector3(-1.05f, 0.25f, 0.1f), 0.45f, Orange, Yellow); }),
            R("1FA3C8", "0A2A3E", p => { p.Ring(new Vector3(0f, -0.05f, 0.2f), new Vector3(75f, 0f, 0f), 1.05f, 0.05f, Cyan); p.Ring(new Vector3(0f, -0.05f, 0.2f), new Vector3(75f, 0f, 0f), 1.4f, 0.04f, Ice); p.Saucer(new Vector3(0f, 0.2f, -0.1f), 0.75f, new Color(0.95f, 0.95f, 0.98f), Cyan); p.Chevrons(new Vector3(0f, -1.15f, -0.3f), 0.35f, Orange, 3); }),
            // ---- 05 Biohazard Reactor
            R("8A35C9", "26093D", p => { p.Beam(new Vector3(0f, -1.25f, 0.2f), 1.05f); p.Saucer(new Vector3(0f, 0.55f, 0f), 0.7f, new Color(0.65f, 0.3f, 0.8f), Lime); p.Zombie(new Vector3(0f, -0.65f, -0.2f), 0.34f); p.Dots(new Vector3(0f, -0.5f, 0f), 0.9f, 6, 0.08f, Lime, 51); }),
            R("6B2FA8", "1C0C33", p => { p.Reactor(new Vector3(-0.2f, -0.85f, 0f), 0.9f, Lime); p.Clock(new Vector3(0.78f, 0.72f, -0.2f), 0.42f, Lime); }),
            R("4A1F7A", "13071F", p => { p.Burst(new Vector3(0f, 0f, 0.7f), 1.6f, Lime); p.Reactor(new Vector3(0f, -0.75f, 0f), 0.85f, Lime); p.Ring(new Vector3(0f, -0.1f, -0.1f), new Vector3(70f, 0f, 0f), 1.25f, 0.05f, Lime); }),
            // ---- 06 Inferno Phoenix
            R("D0502A", "3D0F06", p => { p.Missile(new Vector3(0.25f, 0.2f, 0f), 1.15f, -45f, new Color(0.75f, 0.78f, 0.84f), Red); p.Flame(new Vector3(-0.65f, -0.65f, -0.1f), 0.55f, Orange, Yellow); }),
            R("B8321F", "3A0A06", p => { p.Flame(new Vector3(0.2f, 0.35f, 0.5f), 1.0f, Orange, Yellow); p.Tower(new Vector3(-0.35f, -1.0f, 0f), 0.8f, Red); p.Chevrons(new Vector3(0.95f, -0.25f, -0.2f), 0.32f, Yellow, 3, 90f); }),
            R("E06A1F", "4A1205", p => { p.Burst(new Vector3(0f, 0.05f, 0.7f), 1.55f, Yellow); p.Wing(new Vector3(-0.55f, 0.15f, 0.1f), 0.85f, Orange, true); p.Wing(new Vector3(0.55f, 0.15f, 0.1f), 0.85f, Orange); p.Flame(new Vector3(0f, -0.05f, -0.2f), 0.75f, Red, Yellow); }),
            // ---- 07 Tesla Overdrive
            R("5A3FD0", "140D3A", p => { p.Ring(new Vector3(0f, 0f, 0.3f), new Vector3(78f, 0f, 0f), 1.0f, 0.05f, Cyan); p.Bolt(new Vector3(0f, 0.05f, 0f), 1.05f, Yellow); p.Dots(new Vector3(0f, 0f, 0f), 1.15f, 7, 0.08f, Cyan, 71); }),
            R("2D4FB8", "0B1436", p => { var z = new[] { new Vector3(-0.95f, 0.55f, 0f), new Vector3(0f, -0.6f, 0f), new Vector3(0.95f, 0.5f, 0f) }; foreach (Vector3 v in z) p.Zombie(v, 0.46f); p.Arc(new List<Vector3> { z[0] + new Vector3(0f, 0f, -0.4f), z[1] + new Vector3(0f, 0f, -0.4f), z[2] + new Vector3(0f, 0f, -0.4f) }, Cyan, 0.06f, 7); }),
            R("3A2C8C", "0D0A2A", p => { p.Orb(new Vector3(0f, 0f, 0f), 0.5f, Cyan, 2.6f); p.Ring(new Vector3(0f, 0f, 0f), new Vector3(70f, 0f, 0f), 0.95f, 0.05f, Violet); p.Ring(new Vector3(0f, 0f, 0f), new Vector3(70f, 0f, 60f), 0.95f, 0.05f, Cyan); for (int i = 0; i < 4; i++) { float a = 45f + i * 90f; p.Bolt(Quaternion.Euler(0f, 0f, a) * new Vector3(0f, 1.25f, 0f) + new Vector3(0f, 0f, -0.2f), 0.32f, Yellow, a); } }),
            // ---- 08 Cryo Titan
            R("2E9BD6", "0B2A45", p => { p.Ring(new Vector3(0f, -0.05f, 0.3f), new Vector3(72f, 0f, 0f), 1.2f, 0.05f, Ice); p.Snowflake(new Vector3(0f, 0.05f, 0f), 0.95f, Ice); }),
            R("3A6FD8", "0D1E45", p => { p.Crystal(new Vector3(-0.1f, -0.15f, 0f), 1.35f, Ice); p.Snowflake(new Vector3(0.8f, 0.8f, -0.2f), 0.33f, White); p.Dots(new Vector3(0f, 0f, 0f), 1.2f, 6, 0.06f, White, 81); }),
            R("2A4FA0", "0A1430", p => { p.Saucer(new Vector3(0f, 0.75f, 0f), 0.62f, new Color(0.3f, 0.4f, 0.8f), Ice); p.Crystal(new Vector3(-0.7f, -0.75f, 0.1f), 0.6f, Ice); p.Crystal(new Vector3(0f, -0.8f, -0.1f), 0.8f, Cyan); p.Crystal(new Vector3(0.7f, -0.78f, 0.1f), 0.55f, Ice); }),
            // ---- 09 Phantom Eclipse
            R("3A2463", "0B0716", p => { p.Vortex(new Vector3(0f, 0f, 0.2f), 1.0f, Violet); p.Crosshair(new Vector3(0f, 0f, -0.3f), 0.72f, Green); }),
            R("1E3A36", "070F10", p => { p.Missile(new Vector3(-0.3f, -0.3f, 0f), 1.05f, -50f, new Color(0.15f, 0.16f, 0.2f), Green); p.Crosshair(new Vector3(0.62f, 0.6f, -0.2f), 0.55f, Green); }),
            R("2A1A4A", "080512", p => { p.Burst(new Vector3(0f, 0f, 0.7f), 1.5f, Green); p.Coin(new Vector3(0f, 0f, 0f), 0.85f, new Color(0.08f, 0.07f, 0.12f)); p.Star(new Vector3(0.85f, 0.85f, -0.3f), 0.28f, Green, 4, 0.3f); }),
            // ---- 10 Pharaoh Ascendant
            R("C9952B", "3D2408", p => { p.Saucer(new Vector3(0f, 0.75f, 0f), 0.6f, Gold, new Color(0.3f, 0.5f, 1f)); p.Beam(new Vector3(0f, -1.25f, 0.2f), 1.0f); p.Coin(new Vector3(0f, -0.45f, -0.2f), 0.42f, Gold); p.Dots(new Vector3(0f, -0.4f, 0f), 0.75f, 5, 0.07f, Gold, 101); }),
            R("2B4FA8", "0E1A3D", p => { p.Coin(new Vector3(-0.45f, -0.55f, 0.1f), 0.6f, Gold); p.Coin(new Vector3(0.45f, -0.5f, 0.1f), 0.6f, Gold); p.Coin(new Vector3(0f, 0.25f, -0.1f), 0.72f, Gold); }),
            R("B07A1F", "2E1B05", p => { p.Burst(new Vector3(0f, 0.2f, 0.7f), 1.5f, Gold); p.Flat(new List<Vector2> { new Vector2(-1f, -0.6f), new Vector2(1f, -0.6f), new Vector2(0f, 0.9f) }, p.Metal(Gold), new Vector3(0f, -0.15f, 0.1f), 0f, 1.0f, 0.25f, p.Metal(new Color(0.6f, 0.4f, 0.15f))); p.Star(new Vector3(0f, 0.95f, -0.3f), 0.35f, Cyan, 4, 0.35f); }),
            // ---- 11 Hellstorm Reaper
            R("8C1F1A", "250606", p => { p.Missile(new Vector3(-0.25f, 0.3f, 0f), 1.08f, -45f, new Color(0.18f, 0.16f, 0.16f), Orange); p.Burst(new Vector3(0.6f, -0.65f, 0.2f), 0.9f, Orange); }),
            R("5A1A12", "180505", p => { p.Gear(new Vector3(0f, 0.25f, 0.6f), 1.15f, new Color(0.3f, 0.26f, 0.26f)); p.Reactor(new Vector3(0f, -0.8f, 0f), 0.85f, Orange); }),
            R("A0261A", "2A0603", p => { p.Burst(new Vector3(0f, -0.45f, 0.6f), 1.1f, Red); p.Missile(new Vector3(-0.85f, 0.65f, 0f), 0.55f, -135f, new Color(0.2f, 0.18f, 0.18f), Orange); p.Missile(new Vector3(0f, 0.9f, 0f), 0.55f, 180f, new Color(0.2f, 0.18f, 0.18f), Orange); p.Missile(new Vector3(0.85f, 0.65f, 0f), 0.55f, 135f, new Color(0.2f, 0.18f, 0.18f), Orange); p.Flame(new Vector3(0f, -0.55f, -0.3f), 0.45f, Orange, Yellow); }),
            // ---- 12 Solar Blossom
            R("E0A02B", "4A2A06", p => { p.Burst(new Vector3(0f, 0.25f, 0.6f), 1.3f, Gold); p.Orb(new Vector3(0f, 0.25f, 0f), 0.55f, Gold, 2.4f); p.Dots(new Vector3(0f, -0.95f, 0f), 0.6f, 5, 0.1f, Yellow, 121); }),
            R("D07A2B", "3A1A05", p => { p.Orb(new Vector3(0f, 0f, 0f), 0.42f, Yellow, 2.8f); p.Ring(Vector3.zero, new Vector3(70f, 0f, 0f), 0.95f, 0.045f, Gold); p.Ring(Vector3.zero, new Vector3(70f, 0f, 60f), 0.95f, 0.045f, Orange); p.Ring(Vector3.zero, new Vector3(70f, 0f, -60f), 0.95f, 0.045f, Yellow); }),
            R("C8402B", "3D0D08", p => { p.Burst(new Vector3(0f, 0f, 0.7f), 1.6f, Yellow); p.Flower(new Vector3(0f, 0f, 0f), 1.0f, Orange, White); }),
            // ---- 13 Crimson Predator
            R("C8202B", "3A0508", p => { p.SpeedLines(new Vector3(-0.45f, 0.1f, 0.1f), 1.1f, Red); p.Chevrons(new Vector3(0.6f, 0.05f, -0.1f), 0.6f, White, 3); }),
            R("8C1F2E", "26050A", p => { p.Saucer(new Vector3(0f, 0.6f, 0f), 0.68f, Red, Cyan); p.Beam(new Vector3(0f, -1.3f, 0.2f), 1.15f); p.Zombie(new Vector3(-0.42f, -0.7f, -0.2f), 0.38f); p.Zombie(new Vector3(0.42f, -0.6f, -0.2f), 0.38f); }),
            R("A01828", "2A0408", p => { p.SpeedLines(new Vector3(-0.85f, -0.05f, 0.3f), 0.8f, White); p.Missile(new Vector3(0.05f, 0.4f, 0f), 0.85f, -60f, White, Red); p.Missile(new Vector3(0.5f, -0.35f, 0f), 0.85f, -60f, White, Red); }),
            // ---- 14 Pumpkin Phantom
            R("D06A1F", "2E0D2E", p => { p.Pumpkin(new Vector3(0f, -0.15f, 0f), 0.95f); p.Orb(new Vector3(0.95f, 0.85f, -0.2f), 0.2f, Green, 2.6f); p.Dots(new Vector3(0f, 0.2f, 0f), 1.25f, 5, 0.07f, Orange, 141); }),
            R("5A2A8C", "16081F", p => { p.Tower(new Vector3(-0.45f, -0.95f, 0f), 0.75f, Orange); p.Flame(new Vector3(0.45f, 0.35f, 0f), 0.75f, Green, Lime); p.Dots(new Vector3(0.2f, 0f, 0f), 1.1f, 6, 0.07f, Violet, 142); }),
            R("3D1A5A", "0F0518", p => { p.Pumpkin(new Vector3(0f, 0.55f, 0f), 0.65f); var t = new[] { new Vector3(-0.95f, -0.85f, 0f), new Vector3(0f, -1.05f, 0f), new Vector3(0.95f, -0.85f, 0f) }; foreach (Vector3 v in t) { p.Zombie(v, 0.26f); p.Arc(new List<Vector3> { new Vector3(0f, 0.2f, -0.5f), v + new Vector3(0f, 0.2f, -0.4f) }, Violet, 0.05f, (int)(v.x * 10f) + 9); } }),
            // ---- 15 Genesis Celestial
            R("6A4FD0", "140D3D", p => { p.Ring(Vector3.zero, new Vector3(72f, 0f, 20f), 1.15f, 0.04f, Cyan); p.Ring(Vector3.zero, new Vector3(72f, 0f, -30f), 1.3f, 0.035f, Pink); p.Star(new Vector3(0f, 0.05f, 0f), 0.95f, White, 5, 0.45f, p.Metal(Gold)); p.Dots(Vector3.zero, 1.25f, 6, 0.06f, Violet, 151); }),
            R("4A3FA8", "100C33", p => { p.Wing(new Vector3(-0.62f, 0.2f, 0.1f), 0.8f, new Color(0.92f, 0.9f, 1f), true); p.Wing(new Vector3(0.62f, 0.2f, 0.1f), 0.8f, new Color(0.92f, 0.9f, 1f)); p.Saucer(new Vector3(0f, -0.25f, -0.2f), 0.55f, new Color(0.95f, 0.94f, 1f), Pink); }),
            R("7A3FC8", "1A0A38", p => { p.Burst(new Vector3(0f, 0f, 0.7f), 1.65f, Violet); p.Ring(Vector3.zero, new Vector3(75f, 0f, 0f), 1.2f, 0.05f, Gold); p.Orb(new Vector3(0f, 0f, -0.1f), 0.5f, White, 2.8f); p.Star(new Vector3(0.85f, 0.9f, -0.3f), 0.3f, Cyan, 4, 0.3f); }),
        };
    }
}
