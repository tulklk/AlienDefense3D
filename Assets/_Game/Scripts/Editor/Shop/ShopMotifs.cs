using System.Collections.Generic;
using AlienDefense.EditorTools.Saucers;
using AlienDefense.EditorTools.TowerModels;
using UnityEngine;

namespace AlienDefense.EditorTools.Shop
{
    /// <summary>Shop V2 motif library (menu 55): chests, crates, logs, Volt Drip canisters, chips, cards, crowns,
    /// calendars, buildings... built with ProcMesh on top of SaucerIconPainter's lit materials and render scene. Icon
    /// space as SaucerIconPainter: x right, y up, the camera looks along +Z (front faces point to -Z). All original
    /// geometry - nothing is copied from reference games or old Shop art.</summary>
    public sealed class ShopMotifs
    {
        public readonly SaucerIconPainter P;

        public static readonly Color Gold = new Color(1f, 0.78f, 0.22f), GoldDeep = new Color(0.86f, 0.52f, 0.1f), Wood = new Color(0.62f, 0.36f, 0.16f),
            WoodLight = new Color(0.93f, 0.72f, 0.42f), Steel = new Color(0.72f, 0.76f, 0.84f), Dark = new Color(0.14f, 0.16f, 0.24f),
            Cyan = new Color(0.3f, 0.9f, 1f), Volt = new Color(0.35f, 0.95f, 1f), Violet = new Color(0.66f, 0.4f, 1f), Green = new Color(0.38f, 1f, 0.5f),
            Red = new Color(1f, 0.3f, 0.26f), Orange = new Color(1f, 0.55f, 0.15f), Pink = new Color(1f, 0.45f, 0.72f), White = Color.white,
            GemBlue = new Color(0.9f, 0.36f, 1f), Lime = new Color(0.66f, 1f, 0.25f);

        public ShopMotifs(SaucerIconPainter painter) => P = painter;

        private Transform Add(ProcMesh pm, Vector3 pos, Vector3 euler, float scale) => P.Add(pm, pos, euler, scale);

        // ------------------------------------------------------------------ currencies + resources

        public Transform Coin(Vector3 pos, float scale, float tiltX = -62f, float yaw = 0f)
        {
            var pm = new ProcMesh();
            pm.Cylinder(P.Paint(Gold), 0.8f, 0.8f, 0.2f, 36);
            using (pm.At(new Vector3(0f, 0.2f, 0f))) pm.Torus(P.Paint(GoldDeep), 0.66f, 0.06f, 36, 8);
            // concentric swirl rings, echoing the game's coin icon
            using (pm.At(new Vector3(0f, 0.205f, 0f))) pm.Cylinder(P.Paint(new Color(1f, 0.62f, 0.12f)), 0.52f, 0.52f, 0.02f, 32);
            using (pm.At(new Vector3(0f, 0.23f, 0f))) pm.Torus(P.Paint(new Color(1f, 0.92f, 0.5f)), 0.42f, 0.045f, 32, 6);
            using (pm.At(new Vector3(0f, 0.23f, 0f))) pm.Torus(P.Paint(new Color(1f, 0.92f, 0.5f)), 0.26f, 0.045f, 28, 6);
            using (pm.At(new Vector3(0f, 0.23f, 0f))) pm.Sphere(P.Paint(new Color(1f, 0.92f, 0.5f)), 0.09f, 10, 8);
            return Add(pm, pos, new Vector3(tiltX, yaw, 0f), scale);
        }

        public void CoinStack(Vector3 pos, float scale, int count)
        {
            for (int i = 0; i < count; i++) Coin(pos + new Vector3(Mathf.Sin(i * 1.7f) * 0.04f * scale, i * 0.2f * scale, 0f), scale, -8f, i * 13f);
        }

        public Transform Gem(Vector3 pos, float scale, Color c, float rotZ = 0f)
        {
            var pm = new ProcMesh();
            pm.Crystal(P.Paint(c), 0.5f, 0.55f, 0.75f, 8, 0f);
            using (pm.At(new Vector3(0f, 0.02f, 0f))) pm.Crystal(P.Paint(Color.Lerp(c, White, 0.5f)), 0.3f, 0.5f, 0.05f, 8, 0f);
            using (pm.At(new Vector3(0f, 0.02f, 0f))) pm.Torus(P.Metal(Color.Lerp(c, White, 0.6f)), 0.5f, 0.025f, 24, 6);
            return Add(pm, pos, new Vector3(-18f, 22f, rotZ), scale);
        }

        /// <summary>Saturated faceted jewel (opaque toy-like paint + glowing core): reads at icon size, unlike glass.</summary>
        public Transform Jewel(Vector3 pos, float scale, Color c, float rotZ = 0f)
        {
            var pm = new ProcMesh();
            pm.Crystal(P.Paint(c), 0.45f, 1f, 0.55f, 6, 0.3f);
            pm.Crystal(P.Glow(Color.Lerp(c, White, 0.35f), 1.5f), 0.47f, 0.42f, 0.2f, 6, 0.3f);
            using (pm.At(new Vector3(0f, 0.25f, 0f))) pm.Crystal(P.Paint(Color.Lerp(c, White, 0.55f)), 0.2f, 0.62f, 0.1f, 6, 0.3f);
            return Add(pm, pos, new Vector3(-12f, 20f, rotZ), scale);
        }

        public void CrystalCluster(Vector3 pos, float scale, int count, Color c, int seed)
        {
            var rnd = new System.Random(seed);
            Jewel(pos + new Vector3(0f, 0.25f * scale, 0f), scale * 1.05f, c, 0f);
            for (int i = 1; i < count; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI - Mathf.PI * 0.5f;
                float r = 0.35f + 0.5f * (float)rnd.NextDouble();
                float s = scale * (0.45f + 0.35f * (float)rnd.NextDouble());
                Jewel(pos + new Vector3(Mathf.Sin(a) * r * scale * 1.2f, -0.1f * scale + Mathf.Abs(Mathf.Cos(a)) * 0.05f, -0.15f * i * 0.1f), s, Color.Lerp(c, Pink, (float)rnd.NextDouble() * 0.25f), a * -40f);
            }
        }

        public Transform Log(Vector3 pos, float scale, float yaw)
        {
            var pm = new ProcMesh();
            using (pm.At(Vector3.zero, new Vector3(0f, 0f, 90f)))
            {
                pm.Cylinder(P.Paint(Wood), 0.34f, 0.34f, 1.5f, 18, true, false, false);
                using (pm.At(new Vector3(0f, -0.01f, 0f))) pm.Cylinder(P.Paint(WoodLight), 0.31f, 0.31f, 0.03f, 18);
                using (pm.At(new Vector3(0f, 1.49f, 0f))) pm.Cylinder(P.Paint(WoodLight), 0.31f, 0.31f, 0.03f, 18);
                using (pm.At(new Vector3(0f, 1.515f, 0f))) pm.Torus(P.Paint(Wood * 0.8f), 0.18f, 0.02f, 18, 4);
            }

            return Add(pm, pos, new Vector3(0f, yaw, 0f), scale);
        }

        public void LogPile(Vector3 pos, float scale)
        {
            Log(pos + new Vector3(0.2f, 0f, 0.1f) * scale, scale, 28f);
            Log(pos + new Vector3(0.38f, 0f, -0.45f) * scale, scale, 28f);
            Log(pos + new Vector3(0.3f, 0.6f, -0.15f) * scale, scale, 28f);
        }

        public Transform Canister(Vector3 pos, float scale, Color liquid)
        {
            var pm = new ProcMesh();
            pm.Cylinder(P.Metal(Steel), 0.5f, 0.5f, 0.18f, 24);
            using (pm.At(new Vector3(0f, 0.18f, 0f))) pm.Cylinder(P.Glass(Color.Lerp(liquid, White, 0.4f)), 0.44f, 0.44f, 0.95f, 24, true, false, false);
            using (pm.At(new Vector3(0f, 0.2f, 0f))) pm.Cylinder(P.Glow(liquid, 1.9f), 0.36f, 0.36f, 0.72f, 20);
            using (pm.At(new Vector3(0f, 1.13f, 0f))) pm.Cylinder(P.Metal(Steel), 0.5f, 0.42f, 0.2f, 24);
            using (pm.At(new Vector3(0f, 1.33f, 0f))) pm.Cylinder(P.Metal(Dark), 0.16f, 0.16f, 0.14f, 12);
            for (int i = 0; i < 3; i++)
            {
                float a = i * 120f * Mathf.Deg2Rad;
                using (pm.At(new Vector3(Mathf.Sin(a) * 0.46f, 0.18f, Mathf.Cos(a) * 0.46f))) pm.Cylinder(P.Metal(Steel), 0.04f, 0.04f, 0.95f, 8);
            }

            Transform t = Add(pm, pos, new Vector3(-12f, 20f, 0f), scale);
            P.Bolt(pos + new Vector3(0f, 0.72f * scale, -0.5f * scale), 0.28f * scale, new Color(1f, 0.95f, 0.35f));
            return t;
        }

        public Transform Chip(Vector3 pos, float scale, Color core)
        {
            var pm = new ProcMesh();
            pm.BevelBox(P.Paint(new Color(0.08f, 0.32f, 0.22f)), new Vector3(1.3f, 0.14f, 1.3f), 0.04f);
            using (pm.At(new Vector3(0f, 0.1f, 0f))) pm.BevelBox(P.Paint(Dark), new Vector3(0.72f, 0.12f, 0.72f), 0.04f);
            using (pm.At(new Vector3(0f, 0.17f, 0f))) pm.BevelBox(P.Glow(core, 2f), new Vector3(0.34f, 0.04f, 0.34f), 0.02f);
            for (int s = 0; s < 4; s++)
            for (int i = 0; i < 4; i++)
            {
                float o = -0.42f + i * 0.28f;
                Vector3 p = s == 0 ? new Vector3(o, 0f, 0.72f) : s == 1 ? new Vector3(o, 0f, -0.72f) : s == 2 ? new Vector3(0.72f, 0f, o) : new Vector3(-0.72f, 0f, o);
                Vector3 size = s < 2 ? new Vector3(0.1f, 0.05f, 0.22f) : new Vector3(0.22f, 0.05f, 0.1f);
                using (pm.At(p)) pm.BevelBox(P.Metal(Gold), size, 0.015f);
            }

            return Add(pm, pos, new Vector3(-48f, 28f, 0f), scale);
        }

        public Transform EvolutionCoin(Vector3 pos, float scale)
        {
            var pm = new ProcMesh();
            pm.Cylinder(P.Metal(new Color(0.62f, 0.4f, 1f)), 0.8f, 0.8f, 0.2f, 36);
            using (pm.At(new Vector3(0f, 0.2f, 0f))) pm.Torus(P.Metal(new Color(0.85f, 0.75f, 1f)), 0.66f, 0.06f, 36, 8);
            using (pm.At(new Vector3(0f, 0.22f, 0f))) pm.Sphere(P.Glow(Cyan, 2f), 0.16f, 12, 8);
            using (pm.At(new Vector3(0f, 0.22f, 0f), new Vector3(0f, 0f, 0f))) pm.Torus(P.Glow(Cyan, 1.6f), 0.4f, 0.025f, 32, 6);
            using (pm.At(new Vector3(0f, 0.22f, 0f), new Vector3(60f, 0f, 0f))) pm.Torus(P.Glow(Pink, 1.6f), 0.4f, 0.025f, 32, 6);
            using (pm.At(new Vector3(0f, 0.22f, 0f), new Vector3(-60f, 0f, 0f))) pm.Torus(P.Glow(Lime, 1.6f), 0.4f, 0.025f, 32, 6);
            return Add(pm, pos, new Vector3(-64f, 0f, 0f), scale);
        }

        public Transform Card(Vector3 pos, float scale, Color frame, float rotZ, System.Action<Vector3, float> emblem)
        {
            var pm = new ProcMesh();
            pm.BevelBox(P.Metal(frame), new Vector3(1.1f, 1.5f, 0.1f), 0.05f);
            using (pm.At(new Vector3(0f, 0.06f, -0.04f))) pm.BevelBox(P.Paint(new Color(0.12f, 0.2f, 0.42f)), new Vector3(0.92f, 1.08f, 0.06f), 0.03f);
            using (pm.At(new Vector3(0f, -0.6f, -0.05f))) pm.BevelBox(P.Paint(Color.Lerp(frame, White, 0.3f)), new Vector3(0.8f, 0.14f, 0.05f), 0.02f);
            Transform t = Add(pm, pos, new Vector3(-6f, 14f, rotZ), scale);
            emblem?.Invoke(pos + new Vector3(0f, 0.08f * scale, -0.14f * scale), scale);
            return t;
        }

        // ------------------------------------------------------------------ containers

        public Transform Chest(Vector3 pos, float scale, Color body, Color trim, bool open, Color glow)
        {
            var pm = new ProcMesh();
            Material b = P.Paint(body), t = P.Metal(trim);
            using (pm.At(new Vector3(0f, 0.45f, 0f))) pm.BevelBox(b, new Vector3(1.8f, 0.9f, 1.1f), 0.06f);
            foreach (float x in new[] { -0.7f, 0.7f })
                using (pm.At(new Vector3(x, 0.45f, 0f))) pm.BevelBox(t, new Vector3(0.18f, 0.96f, 1.16f), 0.04f);
            using (pm.At(new Vector3(0f, 0.08f, 0f))) pm.BevelBox(t, new Vector3(1.86f, 0.16f, 1.16f), 0.04f);
            using (pm.At(new Vector3(0f, 0.55f, -0.58f))) pm.BevelBox(t, new Vector3(0.34f, 0.4f, 0.1f), 0.04f);
            using (pm.At(new Vector3(0f, 0.55f, -0.64f))) pm.Sphere(P.Glow(glow, 2.2f), 0.08f, 10, 8);
            Vector3 lidPivot = new Vector3(0f, 0.9f, 0.55f);
            using (pm.At(lidPivot, new Vector3(open ? -55f : 0f, 0f, 0f)))
            using (pm.At(new Vector3(0.9f, 0f, -0.55f), new Vector3(0f, 0f, 90f)))
            {
                pm.Cylinder(b, 0.55f, 0.55f, 1.8f, 20, true, true, true);
            }

            if (open)
            {
                using (pm.At(new Vector3(0f, 0.92f, 0f))) pm.BevelBox(P.Glow(glow, 2.4f), new Vector3(1.6f, 0.05f, 0.95f), 0.02f);
            }

            Transform tr = Add(pm, pos, new Vector3(-14f, 28f, 0f), scale);
            if (!open)
            {
                // lid trims sit on the closed half-round lid
                var lid = new ProcMesh();
                foreach (float x in new[] { -0.7f, 0.7f })
                    using (lid.At(new Vector3(x + 0.09f, 0.9f, 0f), new Vector3(0f, 0f, 90f))) lid.Cylinder(t, 0.6f, 0.6f, 0.18f, 20);
                Add(lid, pos, new Vector3(-14f, 28f, 0f), scale);
            }

            return tr;
        }

        public Transform Crate(Vector3 pos, float scale, Color wood, Color band)
        {
            var pm = new ProcMesh();
            pm.BevelBox(P.Paint(wood), new Vector3(1.4f, 1.1f, 1.2f), 0.06f);
            foreach (float y in new[] { -0.36f, 0.36f })
                using (pm.At(new Vector3(0f, y, 0f))) pm.BevelBox(P.Metal(band), new Vector3(1.46f, 0.12f, 1.26f), 0.03f);
            using (pm.At(new Vector3(0f, 0f, -0.62f), new Vector3(0f, 0f, 38f))) pm.BevelBox(P.Paint(wood * 0.78f), new Vector3(1.55f, 0.16f, 0.06f), 0.02f);
            return Add(pm, pos, new Vector3(-12f, 30f, 0f), scale);
        }

        public Transform Suitcase(Vector3 pos, float scale, Color body)
        {
            var pm = new ProcMesh();
            pm.BevelBox(P.Paint(body), new Vector3(2f, 1.3f, 0.7f), 0.12f);
            using (pm.At(new Vector3(0f, 0f, 0f))) pm.BevelBox(P.Metal(Steel), new Vector3(2.04f, 0.1f, 0.74f), 0.03f);
            using (pm.At(new Vector3(0f, 0.72f, 0f), new Vector3(90f, 0f, 0f))) pm.Torus(P.Metal(Dark), 0.28f, 0.06f, 24, 8);
            foreach (float x in new[] { -0.6f, 0.6f })
                using (pm.At(new Vector3(x, 0.38f, -0.37f))) pm.BevelBox(P.Metal(Gold), new Vector3(0.22f, 0.18f, 0.06f), 0.02f);
            return Add(pm, pos, new Vector3(-10f, 24f, 0f), scale);
        }

        public Transform Safe(Vector3 pos, float scale)
        {
            var pm = new ProcMesh();
            pm.BevelBox(P.Metal(new Color(0.42f, 0.48f, 0.6f)), new Vector3(1.7f, 1.8f, 1.5f), 0.1f);
            using (pm.At(new Vector3(0f, 0f, -0.74f))) pm.BevelBox(P.Metal(new Color(0.58f, 0.64f, 0.76f)), new Vector3(1.36f, 1.46f, 0.08f), 0.05f);
            using (pm.At(new Vector3(0.1f, 0.1f, -0.8f), new Vector3(-90f, 0f, 0f))) pm.Cylinder(P.Metal(Gold), 0.3f, 0.3f, 0.1f, 24);
            using (pm.At(new Vector3(0.1f, 0.1f, -0.9f), new Vector3(-90f, 0f, 0f))) pm.Torus(P.Glow(Cyan, 1.8f), 0.36f, 0.03f, 28, 6);
            using (pm.At(new Vector3(-0.45f, 0.1f, -0.85f))) pm.BevelBox(P.Metal(Dark), new Vector3(0.12f, 0.6f, 0.1f), 0.03f);
            return Add(pm, pos, new Vector3(-10f, 26f, 0f), scale);
        }

        public Transform GiftBox(Vector3 pos, float scale, Color body, Color ribbon)
        {
            var pm = new ProcMesh();
            pm.BevelBox(P.Paint(body), new Vector3(1.2f, 1f, 1.2f), 0.06f);
            using (pm.At(new Vector3(0f, 0.55f, 0f))) pm.BevelBox(P.Paint(body * 0.9f), new Vector3(1.32f, 0.24f, 1.32f), 0.05f);
            using (pm.At(Vector3.zero)) pm.BevelBox(P.Paint(ribbon), new Vector3(0.22f, 1.3f, 1.36f), 0.03f);
            using (pm.At(Vector3.zero)) pm.BevelBox(P.Paint(ribbon), new Vector3(1.36f, 1.3f, 0.22f), 0.03f);
            foreach (float a in new[] { -40f, 40f })
                using (pm.At(new Vector3(0f, 0.75f, 0f), new Vector3(0f, 0f, a))) pm.Torus(P.Paint(ribbon), 0.22f, 0.07f, 18, 8);
            return Add(pm, pos, new Vector3(-14f, 30f, 0f), scale);
        }

        // ------------------------------------------------------------------ emblems + tools

        public Transform Crown(Vector3 pos, float scale, Color metal, Color jewel)
        {
            var pm = new ProcMesh();
            Material m = P.Paint(metal);
            pm.Cylinder(m, 0.9f, 0.95f, 0.38f, 40);
            using (pm.At(new Vector3(0f, 0.05f, 0f))) pm.Torus(P.Paint(Color.Lerp(metal, White, 0.35f)), 0.93f, 0.06f, 40, 8);
            for (int i = 0; i < 7; i++)
            {
                float a = i / 7f * Mathf.PI * 2f;
                Vector3 p = new Vector3(Mathf.Sin(a) * 0.86f, 0.38f, Mathf.Cos(a) * 0.86f);
                using (pm.At(p)) pm.Crystal(m, 0.13f, 0.5f, 0.02f, 4);
                using (pm.At(p + new Vector3(0f, 0.52f, 0f))) pm.Sphere(P.Glow(jewel, 1.8f), 0.08f, 10, 8);
            }

            for (int i = 0; i < 5; i++)
            {
                float a = (i / 5f + 0.1f) * Mathf.PI * 2f;
                using (pm.At(new Vector3(Mathf.Sin(a) * 0.93f, 0.2f, Mathf.Cos(a) * 0.93f))) pm.Sphere(P.Glass(i % 2 == 0 ? Red : GemBlue), 0.1f, 10, 8);
            }

            return Add(pm, pos, new Vector3(-20f, 0f, 0f), scale);
        }

        public Transform Calendar(Vector3 pos, float scale, Color band, Color mark)
        {
            var pm = new ProcMesh();
            pm.BevelBox(P.Paint(new Color(0.94f, 0.96f, 1f)), new Vector3(1.5f, 1.5f, 0.18f), 0.06f);
            using (pm.At(new Vector3(0f, 0.58f, -0.02f))) pm.BevelBox(P.Paint(band), new Vector3(1.52f, 0.4f, 0.22f), 0.05f);
            foreach (float x in new[] { -0.4f, 0.4f })
                using (pm.At(new Vector3(x, 0.82f, -0.02f))) pm.BevelBox(P.Metal(Steel), new Vector3(0.1f, 0.3f, 0.1f), 0.03f);
            for (int r = 0; r < 3; r++)
            for (int c = 0; c < 4; c++)
            {
                bool hit = r == 1 && c == 2;
                using (pm.At(new Vector3(-0.48f + c * 0.32f, 0.12f - r * 0.3f, -0.1f)))
                    pm.BevelBox(hit ? P.Glow(mark, 2f) : P.Paint(new Color(0.7f, 0.76f, 0.88f)), new Vector3(0.2f, 0.18f, 0.04f), 0.02f);
            }

            return Add(pm, pos, new Vector3(-6f, 18f, 0f), scale);
        }

        public Transform Hammer(Vector3 pos, float scale, float rotZ)
        {
            var pm = new ProcMesh();
            using (pm.At(new Vector3(0f, -0.9f, 0f))) pm.Cylinder(P.Paint(Wood), 0.09f, 0.08f, 1.5f, 10);
            using (pm.At(new Vector3(0f, -0.95f, 0f))) pm.Cylinder(P.Paint(Red), 0.12f, 0.12f, 0.45f, 10);
            using (pm.At(new Vector3(0.1f, 0.72f, 0f))) pm.BevelBox(P.Metal(Steel), new Vector3(0.95f, 0.36f, 0.36f), 0.06f);
            using (pm.At(new Vector3(-0.42f, 0.72f, 0f))) pm.BevelBox(P.Metal(Gold), new Vector3(0.12f, 0.4f, 0.4f), 0.03f);
            return Add(pm, pos, new Vector3(-8f, 20f, rotZ), scale);
        }

        public Transform Wrench(Vector3 pos, float scale, float rotZ)
        {
            var poly = new List<Vector2>
            {
                new Vector2(-0.12f, -1f), new Vector2(0.12f, -1f), new Vector2(0.12f, 0.45f), new Vector2(0.32f, 0.55f), new Vector2(0.38f, 0.95f),
                new Vector2(0.18f, 1f), new Vector2(0.14f, 0.75f), new Vector2(-0.14f, 0.75f), new Vector2(-0.18f, 1f), new Vector2(-0.38f, 0.95f),
                new Vector2(-0.32f, 0.55f), new Vector2(-0.12f, 0.45f),
            };
            return P.Flat(poly, P.Metal(Steel), pos, rotZ, scale, 0.18f, P.Metal(Dark));
        }

        public Transform Rocket(Vector3 pos, float scale, float rotZ, Color body, Color fin)
        {
            var pm = new ProcMesh();
            pm.Lathe(P.Paint(body), new[] { new Vector2(0.01f, -0.9f), new Vector2(0.3f, -0.8f), new Vector2(0.36f, -0.2f), new Vector2(0.3f, 0.5f), new Vector2(0.01f, 1f) }, 24);
            using (pm.At(new Vector3(0f, 0.2f, -0.31f), new Vector3(-90f, 0f, 0f))) pm.Cylinder(P.Glass(Cyan), 0.14f, 0.14f, 0.06f, 16);
            for (int i = 0; i < 3; i++)
            {
                float a = i * 120f;
                using (pm.At(Vector3.zero, new Vector3(0f, a, 0f)))
                using (pm.At(new Vector3(0f, -0.7f, 0.36f))) pm.BevelBox(P.Paint(fin), new Vector3(0.06f, 0.45f, 0.32f), 0.02f);
            }

            Transform t = Add(pm, pos, new Vector3(0f, 25f, rotZ), scale);
            P.Flame(pos + Quaternion.Euler(0f, 0f, rotZ) * new Vector3(0f, -1.25f, 0f) * scale, 0.42f * scale, Orange, new Color(1f, 0.92f, 0.4f));
            return t;
        }

        public Transform Target(Vector3 pos, float scale)
        {
            var pm = new ProcMesh();
            using (pm.At(Vector3.zero, new Vector3(-90f, 0f, 0f)))
            {
                pm.Cylinder(P.Paint(White), 1f, 1f, 0.12f, 40);
                using (pm.At(new Vector3(0f, 0.02f, 0f))) pm.Cylinder(P.Paint(Red), 0.78f, 0.78f, 0.12f, 40);
                using (pm.At(new Vector3(0f, 0.04f, 0f))) pm.Cylinder(P.Paint(White), 0.55f, 0.55f, 0.12f, 36);
                using (pm.At(new Vector3(0f, 0.06f, 0f))) pm.Cylinder(P.Paint(Red), 0.3f, 0.3f, 0.12f, 32);
            }

            Transform t = Add(pm, pos, new Vector3(0f, 18f, 0f), scale);
            var dart = new ProcMesh();
            using (dart.At(Vector3.zero, new Vector3(-90f, 0f, 0f)))
            {
                dart.Cylinder(P.Metal(Steel), 0.04f, 0.04f, 0.9f, 8);
                using (dart.At(new Vector3(0f, 0.75f, 0f))) dart.BevelBox(P.Paint(Gold), new Vector3(0.36f, 0.25f, 0.03f), 0.01f);
            }

            Add(dart, pos + new Vector3(0.05f, 0.05f, -0.2f) * scale, new Vector3(-25f, -30f, 0f), scale);
            return t;
        }

        public void Friends(Vector3 pos, float scale)
        {
            Person(pos + new Vector3(-0.42f, -0.05f, 0.1f) * scale, scale * 0.9f, Cyan);
            Person(pos + new Vector3(0.42f, -0.1f, -0.1f) * scale, scale, Green);
            Heart(pos + new Vector3(0f, 0.95f, -0.35f) * scale, scale * 0.32f);
        }

        public Transform Person(Vector3 pos, float scale, Color shirt)
        {
            var pm = new ProcMesh();
            pm.Lathe(P.Paint(shirt), new[] { new Vector2(0.01f, -0.6f), new Vector2(0.55f, -0.55f), new Vector2(0.5f, -0.1f), new Vector2(0.3f, 0.12f), new Vector2(0.01f, 0.16f) }, 24);
            using (pm.At(new Vector3(0f, 0.5f, 0f))) pm.Sphere(P.Paint(new Color(0.55f, 0.95f, 0.55f)), 0.34f, 18, 12);
            using (pm.At(new Vector3(-0.12f, 0.55f, -0.3f))) pm.Sphere(P.Paint(Dark), 0.06f, 8, 6);
            using (pm.At(new Vector3(0.12f, 0.55f, -0.3f))) pm.Sphere(P.Paint(Dark), 0.06f, 8, 6);
            return Add(pm, pos, new Vector3(-8f, 0f, 0f), scale);
        }

        public Transform Heart(Vector3 pos, float scale)
        {
            var poly = new List<Vector2>();
            for (int i = 0; i < 40; i++)
            {
                float t = i / 40f * Mathf.PI * 2f;
                poly.Add(new Vector2(16f * Mathf.Pow(Mathf.Sin(t), 3f), 13f * Mathf.Cos(t) - 5f * Mathf.Cos(2f * t) - 2f * Mathf.Cos(3f * t) - Mathf.Cos(4f * t)) / 16f);
            }

            return P.Flat(poly, P.Glow(Pink, 1.8f), pos, 0f, scale, 0.2f, P.Metal(White));
        }

        public Transform Screen(Vector3 pos, float scale)
        {
            var pm = new ProcMesh();
            pm.BevelBox(P.Metal(Dark), new Vector3(1.8f, 1.2f, 0.16f), 0.07f);
            using (pm.At(new Vector3(0f, 0f, -0.06f))) pm.BevelBox(P.Paint(new Color(0.18f, 0.32f, 0.6f)), new Vector3(1.55f, 0.95f, 0.08f), 0.03f);
            using (pm.At(new Vector3(0f, -0.75f, 0f))) pm.BevelBox(P.Metal(Steel), new Vector3(0.5f, 0.12f, 0.4f), 0.03f);
            Transform t = Add(pm, pos, new Vector3(-6f, 16f, 0f), scale);
            P.Flat(new List<Vector2> { new Vector2(-0.3f, 0.36f), new Vector2(0.4f, 0f), new Vector2(-0.3f, -0.36f) }, P.Glow(White, 1.6f), pos + new Vector3(0.03f, 0f, -0.2f) * scale, 0f, scale, 0.08f);
            return t;
        }

        public void Exchange(Vector3 pos, float scale)
        {
            var arrow = new List<Vector2>
            {
                new Vector2(-0.9f, 0.1f), new Vector2(0.35f, 0.1f), new Vector2(0.35f, 0.35f), new Vector2(0.9f, -0.05f),
                new Vector2(0.35f, -0.45f), new Vector2(0.35f, -0.2f), new Vector2(-0.9f, -0.2f),
            };
            P.Flat(arrow, P.Glow(Green, 1.7f), pos + new Vector3(0f, 0.42f, 0f) * scale, 0f, scale, 0.18f, P.Metal(White));
            P.Flat(arrow, P.Glow(Orange, 1.7f), pos + new Vector3(0f, -0.42f, 0f) * scale, 180f, scale, 0.18f, P.Metal(White));
        }

        // ------------------------------------------------------------------ architecture (campaign packs)

        public void CityBlock(Vector3 pos, float scale, Color glass)
        {
            float[] h = { 1.6f, 2.4f, 1.2f, 2f };
            float[] x = { -0.9f, -0.3f, 0.35f, 0.9f };
            for (int i = 0; i < 4; i++)
            {
                var pm = new ProcMesh();
                using (pm.At(new Vector3(0f, h[i] * 0.5f, 0f))) pm.BevelBox(P.Paint(new Color(0.32f, 0.38f, 0.55f)), new Vector3(0.55f, h[i], 0.55f), 0.04f);
                for (int r = 0; r < Mathf.FloorToInt(h[i] / 0.32f) - 1; r++)
                    using (pm.At(new Vector3(0f, 0.3f + r * 0.32f, -0.285f))) pm.BevelBox(P.Glow(glass, 1.4f), new Vector3(0.38f, 0.14f, 0.02f), 0.01f);
                Add(pm, pos + new Vector3(x[i], 0f, i % 2 == 0 ? 0.2f : -0.1f) * scale, new Vector3(-8f, 20f, 0f), scale);
            }
        }

        public void Barn(Vector3 pos, float scale)
        {
            var pm = new ProcMesh();
            using (pm.At(new Vector3(0f, 0.55f, 0f))) pm.BevelBox(P.Paint(new Color(0.85f, 0.22f, 0.18f)), new Vector3(1.6f, 1.1f, 1.2f), 0.04f);
            var roof = new List<Vector2> { new Vector2(-0.95f, 0f), new Vector2(0.95f, 0f), new Vector2(0f, 0.75f) };
            using (pm.At(new Vector3(0f, 0.45f, -0.61f))) pm.BevelBox(P.Paint(White), new Vector3(0.6f, 0.75f, 0.04f), 0.02f);
            using (pm.At(new Vector3(0f, 0.45f, -0.63f), new Vector3(0f, 0f, 45f))) pm.BevelBox(P.Paint(White), new Vector3(0.9f, 0.07f, 0.03f), 0.01f);
            Add(pm, pos, new Vector3(-10f, 25f, 0f), scale);
            P.Flat(roof, P.Paint(new Color(0.52f, 0.3f, 0.2f)), pos + new Vector3(0f, 1.1f * scale, -0.2f * scale), 0f, scale, 1.3f);
        }

        public void Lighthouse(Vector3 pos, float scale)
        {
            var pm = new ProcMesh();
            for (int i = 0; i < 4; i++)
                using (pm.At(new Vector3(0f, i * 0.5f, 0f))) pm.Cylinder(P.Paint(i % 2 == 0 ? White : Red), 0.5f - i * 0.06f, 0.44f - i * 0.06f, 0.5f, 20);
            using (pm.At(new Vector3(0f, 2f, 0f))) pm.Cylinder(P.Glass(new Color(1f, 0.9f, 0.5f)), 0.24f, 0.24f, 0.4f, 16);
            using (pm.At(new Vector3(0f, 2.2f, 0f))) pm.Sphere(P.Glow(new Color(1f, 0.85f, 0.4f), 2.6f), 0.16f, 12, 8);
            using (pm.At(new Vector3(0f, 2.4f, 0f))) pm.Cylinder(P.Paint(Red), 0.3f, 0.02f, 0.35f, 16);
            Add(pm, pos, new Vector3(-8f, 0f, 0f), scale);
            var sea = new ProcMesh();
            sea.Cylinder(P.Paint(new Color(0.2f, 0.6f, 0.9f)), 1.3f, 1.3f, 0.12f, 36);
            Add(sea, pos + new Vector3(0f, -0.1f, 0f) * scale, new Vector3(-8f, 0f, 0f), scale);
        }

        public void Spires(Vector3 pos, float scale, Color neon)
        {
            float[] x = { -0.8f, 0f, 0.8f };
            float[] h = { 1.4f, 2.4f, 1.8f };
            for (int i = 0; i < 3; i++)
            {
                var pm = new ProcMesh();
                pm.Crystal(P.Metal(new Color(0.62f, 0.56f, 0.9f)), 0.38f, h[i], 0.02f, 6);
                using (pm.At(new Vector3(0f, h[i] * 0.45f, 0f))) pm.Torus(P.Glow(neon, 2f), 0.24f, 0.03f, 20, 6);
                using (pm.At(new Vector3(0f, h[i] * 0.2f, 0f))) pm.Torus(P.Glow(i == 1 ? Pink : neon, 2f), 0.32f, 0.03f, 20, 6);
                Add(pm, pos + new Vector3(x[i], 0f, i == 1 ? 0.2f : 0f) * scale, new Vector3(-8f, 0f, 0f), scale);
            }
        }
    }
}
