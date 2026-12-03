using System.Collections.Generic;
using AlienDefense.EditorTools.TowerModels;
using UnityEngine;
using static AlienDefense.EditorTools.Campaign.CampaignAssets;

namespace AlienDefense.EditorTools.Campaign
{
    /// <summary>ABYSSAL NEXUS - deep-sea kit for Level 05 (2026-11-19): coral, kelp, rocks, sea life, submarines,
    /// industrial / research / military pieces, the abyss rift, spawn rifts, pressure stations and alert beacons.
    /// Same rules as AlienKit: front = +Z, pivot = ground centre, one shared material per colour, emission instead of
    /// lights, no transparency, no colliders, low-poly flat shading. Kelp is named Tree* and rocks *Rock* so
    /// OcclusionSetup treats them as soft scenery (they never fade the UFO). City buildings come from AlienKit's
    /// existing prefabs (loaded, not rebuilt - rebuilding with another seed would change Level 04).</summary>
    public static partial class SeaKit
    {
        public const string Kit = "Sea";

        public sealed class Result
        {
            public readonly Dictionary<string, GameObject> Models = new Dictionary<string, GameObject>();
            public readonly Dictionary<string, GameObject> Props = new Dictionary<string, GameObject>();
            public int Triangles;

            public GameObject this[string name] => Models.TryGetValue(name, out GameObject go) ? go : null;

            public GameObject Prop(string name) => Props.TryGetValue(name, out GameObject go) ? go : null;
        }

        // ------------------------------------------------------------------ palette

        private static Material _coralPink, _coralOrange, _coralPurple, _coralYellow, _coralTeal, _rock, _rockLight, _rockAbyss,
            _kelp, _kelpDark, _sand, _shell, _alloy, _alloyDark, _deep, _glass, _hull, _hullDark, _hullYellow, _red,
            _glowCyan, _glowPurple, _glowGold, _glowPink, _glowRed, _glowTeal, _glowWhite, _jelly, _fish, _fishBlue, _ray;

        private static void Palette()
        {
            // 2026-11-19 visual overhaul palette (user spec): pearl / coral / violet / amber / seaweed materials and
            // aqua / magenta / jelly-blue / coral-gold glows; every material is SeaLit (caustics from above, kelp sway).
            Level05Atmosphere.ResetCache();
            _coralPink = M("CoralPink", Hex(0xFF72AD), 0.3f);
            _coralOrange = M("CoralOrange", Hex(0xFF925E), 0.3f);
            _coralPurple = M("CoralPurple", Hex(0x9D65FF), 0.3f, 0f, Hex(0x9D65FF) * 0.15f);
            _coralYellow = M("CoralYellow", Hex(0xFFC66D), 0.3f);
            _coralTeal = M("CoralTeal", Hex(0x45F4D3), 0.3f, 0f, Hex(0x45F4D3) * 0.12f);
            _rock = M("Rock", Hex(0x4B5874), 0.12f);
            _rockLight = M("RockLight", Hex(0x77849E), 0.12f);
            _rockAbyss = M("RockAbyss", Hex(0x2E2452), 0.12f);
            _kelp = Level05Atmosphere.Sea("Kelp", Hex(0x54BA8C), 0.25f, 0f, default, 0.55f);
            _kelpDark = Level05Atmosphere.Sea("KelpDark", Hex(0x2F8A68), 0.2f, 0f, default, 0.55f);
            _sand = M("Sand", Hex(0xDCD5BF), 0.15f);
            _shell = M("Shell", Hex(0xFFE6D6), 0.5f);
            _alloy = M("Alloy", Hex(0xC9D6E6), 0.5f, 0.2f);
            _alloyDark = M("AlloyDark", Hex(0x2C3A58), 0.35f, 0.2f);
            _deep = M("Deep", Hex(0x073B61), 0.3f);
            _glass = M("GlassTeal", Hex(0x2AA8B8), 0.85f, 0f, Hex(0x45F4D3) * 0.22f);
            _hull = M("Hull", Hex(0xE5F7EC), 0.55f, 0.1f);
            _hullDark = M("HullDark", Hex(0x22385A), 0.4f, 0.2f);
            _hullYellow = M("HullYellow", Hex(0xFFC66D), 0.45f);
            _red = M("Red", Hex(0xE04452), 0.35f);
            _glowCyan = Level05Atmosphere.SeaGlow("GlowCyan", Hex(0x45F4D3), 2.6f);
            _glowPurple = Level05Atmosphere.SeaGlow("GlowPurple", Hex(0x9D65FF), 2.8f);
            _glowGold = Level05Atmosphere.SeaGlow("GlowGold", Hex(0xFFD57A), 2.2f);
            _glowPink = Level05Atmosphere.SeaGlow("GlowPink", Hex(0xE15FFF), 2.4f);
            _glowRed = Level05Atmosphere.SeaGlow("GlowRed", Hex(0xFF3B4E), 3.2f);
            _glowTeal = Level05Atmosphere.SeaGlow("GlowTeal", Hex(0x45F4D3), 2.4f);
            _glowWhite = Level05Atmosphere.SeaGlow("GlowWhite", Hex(0xE8FBFF), 2f);
            _jelly = M("Jelly", Hex(0xC9A6FF), 0.7f, 0f, Hex(0x9D65FF) * 0.9f);
            _fish = M("Fish", Hex(0xFFB347), 0.5f, 0f, Hex(0xFFB347) * 0.1f);
            _fishBlue = M("FishBlue", Hex(0x85CFFF), 0.5f, 0f, Hex(0x85CFFF) * 0.12f);
            _ray = M("Ray", Hex(0x2C4F86), 0.35f);
            AtlantisPalette();
            AncientPalette();
            FaunaPalette();
        }

        private static Material M(string name, Color color, float smoothness = 0.3f, float metallic = 0f, Color emission = default)
        {
            return Level05Atmosphere.Sea(name, color, smoothness, metallic, emission);
        }

        private static Material G(string name, Color color, float intensity)
        {
            return Level05Atmosphere.SeaGlow(name, color, intensity);
        }

        public static Result Build(int seed)
        {
            Palette();
            var random = new CampaignRandom(seed ^ 0x5EA);
            var r = new Result();
            Coral(r, random);
            Plants(r, random);
            Props(r);
            Life(r);
            Submarines(r);
            Industrial(r);
            Research(r);
            Military(r);
            Abyss(r, random);
            Gameplay(r);
            Atlantis(r, random);
            Landmarks(r, random);
            Ancient(r, random);
            Fauna(r);
            Vehicles(r);
            return r;
        }

        private static GameObject Model(Result r, string name, ProcMesh pm, Usage usage = Usage.Static)
        {
            r.Triangles += pm.TriangleCount;
            return r.Models[name] = SavePrefab(Kit, name, usage, pm);
        }

        private static GameObject ModelParts(Result r, string name, Usage usage, params Part[] parts)
        {
            foreach (Part p in parts)
            {
                r.Triangles += p.Mesh.TriangleCount;
            }

            return r.Models[name] = SavePrefab(Kit, name, usage, parts);
        }

        private static GameObject Prop(Result r, string name, ProcMesh pm)
        {
            r.Triangles += pm.TriangleCount;
            return r.Props[name] = SavePrefab(Kit, name, Usage.Absorbable, pm);
        }

        private static Vector2[] Profile(params float[] ry)
        {
            var p = new Vector2[ry.Length / 2];
            for (int i = 0; i < p.Length; i++)
            {
                p[i] = new Vector2(ry[i * 2], ry[i * 2 + 1]);
            }

            return p;
        }

        // ------------------------------------------------------------------ coral

        private static void Branch(ProcMesh pm, Material m, Material tip, Vector3 from, Vector3 dir, float length, float radius, int depth, CampaignRandom random)
        {
            Vector3 to = from + dir.normalized * length;
            Vector3 mid = Vector3.Lerp(from, to, 0.5f) + new Vector3(random.Range(-0.12f, 0.12f), 0f, random.Range(-0.12f, 0.12f)) * length;
            pm.Tube(m, new[] { from, mid, to }, radius, 6, true, radius * 0.7f);
            if (depth <= 0)
            {
                using (pm.At(to))
                {
                    pm.Sphere(tip, radius * 1.25f, 8, 5);
                }

                return;
            }

            int children = depth >= 2 ? 3 : 2;
            for (int i = 0; i < children; i++)
            {
                float yaw = i * 360f / children + random.Range(-25f, 25f);
                Vector3 d = Quaternion.Euler(random.Range(22f, 42f), yaw, 0f) * Vector3.up;
                Branch(pm, m, tip, to, Vector3.Lerp(dir.normalized, d, 0.75f), length * random.Range(0.62f, 0.78f), radius * 0.72f, depth - 1, random);
            }
        }

        private static void Coral(Result r, CampaignRandom random)
        {
            var colours = new[] { (_coralPink, _glowPink), (_coralPurple, _glowPurple), (_coralOrange, _glowGold) };
            for (int v = 0; v < colours.Length; v++)
            {
                var pm = new ProcMesh();
                using (pm.At(Vector3.zero))
                {
                    pm.Cylinder(_rock, 0.55f, 0.35f, 0.25f, 7, false);
                }

                Branch(pm, colours[v].Item1, colours[v].Item2, new Vector3(0f, 0.2f, 0f), Vector3.up, 0.85f, 0.14f, 3, random);
                Model(r, "CoralBranch_" + v, pm);
            }

            // fan coral: a thin round fan on a short stem, ribs in a brighter colour
            for (int v = 0; v < 2; v++)
            {
                Material body = v == 0 ? _coralPurple : _coralYellow, rib = v == 0 ? _glowPink : _coralOrange;
                var pm = new ProcMesh();
                pm.Cylinder(_rock, 0.4f, 0.25f, 0.2f, 6, false);
                var fan = new List<Vector2>();
                for (int i = 0; i <= 12; i++)
                {
                    float a = Mathf.Lerp(-80f, 80f, i / 12f) * Mathf.Deg2Rad;
                    fan.Add(new Vector2(Mathf.Sin(a) * 1.15f, Mathf.Cos(a) * 1.4f));
                }

                fan.Add(new Vector2(0f, 0f));
                using (pm.At(new Vector3(0f, 0.25f, 0.04f), new Vector3(-90f, 0f, 0f)))
                {
                    pm.Extrude(body, fan, 0.08f);
                }

                for (int i = 0; i < 5; i++)
                {
                    float a = Mathf.Lerp(-60f, 60f, i / 4f) * Mathf.Deg2Rad;
                    pm.Tube(rib, new[] { new Vector3(0f, 0.25f, 0f), new Vector3(Mathf.Sin(a) * 1.05f, 0.25f + Mathf.Cos(a) * 1.25f, 0f) }, 0.045f, 5);
                }

                Model(r, "CoralFan_" + v, pm);
            }

            // brain coral: a lumpy dome
            {
                var pm = new ProcMesh();
                pm.Lathe(_coralTeal, Profile(0f, 0f, 0.95f, 0f, 1.0f, 0.35f, 0.85f, 0.75f, 0.5f, 1.0f, 0f, 1.1f), 14,
                    a => 1f + 0.08f * Mathf.Sin(a * 6f), false);
                using (pm.At(new Vector3(0.5f, 0f, 0.4f), Vector3.zero, Vector3.one * 0.55f))
                {
                    pm.Lathe(_coralPink, Profile(0f, 0f, 0.95f, 0f, 1.0f, 0.35f, 0.85f, 0.75f, 0.5f, 1.0f, 0f, 1.1f), 12, null, false);
                }

                Model(r, "CoralBrain", pm);
            }

            // tube coral cluster with glowing rims
            {
                var pm = new ProcMesh();
                var tubes = new[] { (0f, 0f, 1.5f, 0.22f), (0.4f, 0.15f, 1.1f, 0.18f), (-0.35f, 0.25f, 0.9f, 0.16f), (0.1f, -0.4f, 1.25f, 0.2f), (-0.3f, -0.3f, 0.7f, 0.15f) };
                foreach (var (x, z, h, rad) in tubes)
                {
                    using (pm.At(new Vector3(x, 0f, z)))
                    {
                        pm.Cylinder(_coralOrange, rad, rad * 1.15f, h, 8, false, true, false);
                        using (pm.At(new Vector3(0f, h, 0f)))
                        {
                            pm.Torus(_glowGold, rad * 1.1f, 0.045f, 10, 5);
                        }
                    }
                }

                Model(r, "CoralTubes", pm);
            }

            // giant coral spire for the skyline round the city (outside the play area)
            {
                var pm = new ProcMesh();
                pm.Lathe(_rockAbyss, Profile(0f, 0f, 4.5f, 0f, 3.2f, 4f, 2.2f, 10f, 1.4f, 16f, 0.5f, 20f, 0f, 21f), 9, null, false);
                Branch(pm, _coralPurple, _glowPurple, new Vector3(0f, 14f, 0f), Vector3.up + Vector3.right * 0.3f, 3.5f, 0.45f, 2, random);
                Branch(pm, _coralPink, _glowPink, new Vector3(0f, 9f, 0f), Vector3.up + Vector3.forward * 0.6f, 3f, 0.4f, 2, random);
                Model(r, "CoralSpire", pm);
            }
        }

        // ------------------------------------------------------------------ kelp + rocks

        private static void Plants(Result r, CampaignRandom random)
        {
            for (int v = 0; v < 2; v++)
            {
                var pm = new ProcMesh();
                float h = v == 0 ? 5.5f : 4.2f;
                for (int s = 0; s < 3; s++)
                {
                    float yaw = s * 120f + random.Range(-20f, 20f);
                    Vector3 off = Quaternion.Euler(0f, yaw, 0f) * new Vector3(0.25f, 0f, 0f);
                    var stalk = new List<Vector3>();
                    for (int k = 0; k <= 6; k++)
                    {
                        float t = k / 6f;
                        stalk.Add(off + new Vector3(Mathf.Sin(t * 5f + s) * 0.35f, t * h * (0.8f + 0.1f * s), Mathf.Cos(t * 4f + s) * 0.25f));
                    }

                    pm.Tube(_kelpDark, stalk, 0.07f, 5, true, 0.04f);
                    for (int k = 1; k < 6; k++)
                    {
                        using (pm.At(stalk[k], new Vector3(0f, yaw + k * 70f, 60f)))
                        {
                            pm.Box(_kelp, new Vector3(0.65f, 0.06f, 0.26f));
                        }
                    }
                }

                Model(r, "TreeKelp_" + v, pm);
            }

            for (int v = 0; v < 3; v++)
            {
                var pm = new ProcMesh();
                float size = 1.2f + v * 0.9f;
                Material m = v == 2 ? _rockAbyss : _rock;
                pm.NGon(m, size, size * 0.9f, 6, size * 0.45f, random.Range(0f, 60f));
                using (pm.At(new Vector3(size * 0.6f, 0f, size * 0.2f)))
                {
                    pm.NGon(_rockLight, size * 0.55f, size * 0.6f, 5, size * 0.3f, random.Range(0f, 60f));
                }

                if (v > 0)
                {
                    using (pm.At(new Vector3(-size * 0.35f, size * 0.85f, 0f)))
                    {
                        pm.Crystal(v == 2 ? _glowPurple : _coralTeal, size * 0.18f, size * 0.55f, 0.1f, 5);
                    }
                }

                Model(r, "SeaRock_" + v, pm);
            }

            // anemone patch with glowing tips (static scenery)
            {
                var pm = new ProcMesh();
                pm.Cylinder(_coralPink, 0.45f, 0.35f, 0.35f, 8, false);
                for (int i = 0; i < 10; i++)
                {
                    float a = i * 36f * Mathf.Deg2Rad;
                    Vector3 b = new Vector3(Mathf.Cos(a) * 0.25f, 0.33f, Mathf.Sin(a) * 0.25f);
                    Vector3 t = b + new Vector3(Mathf.Cos(a) * 0.3f, 0.45f, Mathf.Sin(a) * 0.3f);
                    pm.Tube(_coralPink, new[] { b, t }, 0.05f, 4);
                    using (pm.At(t))
                    {
                        pm.Sphere(_glowTeal, 0.07f, 6, 4);
                    }
                }

                Model(r, "Anemone", pm);
            }
        }

        // ------------------------------------------------------------------ absorbable props (XP)

        private static void Props(Result r)
        {
            {
                var pm = new ProcMesh();
                pm.Lathe(_shell, Profile(0f, 0f, 0.28f, 0.02f, 0.3f, 0.1f, 0.18f, 0.2f, 0f, 0.24f), 9, a => 1f + 0.12f * Mathf.Abs(Mathf.Sin(a * 4.5f)), false);
                Prop(r, "Shell", pm);
            }

            {
                var pm = new ProcMesh();
                var star = new Vector2[10];
                for (int i = 0; i < 10; i++)
                {
                    float a = i * 36f * Mathf.Deg2Rad, rad = i % 2 == 0 ? 0.32f : 0.13f;
                    star[i] = new Vector2(Mathf.Cos(a) * rad, Mathf.Sin(a) * rad);
                }

                pm.Extrude(_coralOrange, star, 0.07f, 0.04f);
                Prop(r, "Starfish", pm);
            }

            {
                var pm = new ProcMesh();
                pm.Sphere(_rockAbyss, 0.18f, 8, 5);
                for (int i = 0; i < 12; i++)
                {
                    Vector3 d = Quaternion.Euler(i * 47f % 160f - 20f, i * 30f, 0f) * Vector3.up;
                    pm.Tube(_coralPurple, new[] { d * 0.15f, d * 0.38f }, 0.025f, 3, true, 0.005f);
                }

                using (pm.At(Vector3.zero, Vector3.zero, Vector3.one))
                {
                }

                Prop(r, "Urchin", pm);
            }

            {
                var pm = new ProcMesh();
                pm.Lathe(_glowTeal, Profile(0f, 0f, 0.14f, 0.05f, 0.18f, 0.22f, 0.1f, 0.4f, 0f, 0.45f), 8);
                using (pm.At(new Vector3(0.22f, 0f, 0.05f), Vector3.zero, Vector3.one * 0.7f))
                {
                    pm.Lathe(_glowPurple, Profile(0f, 0f, 0.14f, 0.05f, 0.18f, 0.22f, 0.1f, 0.4f, 0f, 0.45f), 8);
                }

                Prop(r, "GlowPods", pm);
            }

            {
                var pm = new ProcMesh();
                pm.Lathe(_coralPink, Profile(0f, 0f, 0.3f, 0f, 0.32f, 0.08f, 0f, 0.12f), 10, a => 1f + 0.1f * Mathf.Sin(a * 9f), false);
                using (pm.At(new Vector3(0f, 0.12f, -0.12f), new Vector3(-55f, 0f, 0f)))
                {
                    pm.Lathe(_coralPink, Profile(0f, 0f, 0.3f, 0f, 0.32f, 0.04f, 0f, 0.06f), 10, null, false);
                }

                using (pm.At(new Vector3(0f, 0.1f, 0.05f)))
                {
                    pm.Sphere(_glowWhite, 0.07f, 6, 4);
                }

                Prop(r, "Clam", pm);
            }

            {
                var pm = new ProcMesh();
                for (int i = 0; i < 3; i++)
                {
                    float a = i * 120f * Mathf.Deg2Rad;
                    using (pm.At(new Vector3(Mathf.Cos(a) * 0.12f, 0f, Mathf.Sin(a) * 0.12f)))
                    {
                        pm.Cylinder(i == 0 ? _coralPurple : _coralPink, 0.07f, 0.05f, 0.3f + i * 0.08f, 6, false);
                    }
                }

                Prop(r, "CoralSprig", pm);
            }

            {
                var pm = new ProcMesh();
                pm.BevelBox(_alloyDark, new Vector3(0.55f, 0.4f, 0.45f), 0.06f);
                using (pm.At(new Vector3(0f, 0.2f, 0.23f)))
                {
                    pm.Box(_glowCyan, new Vector3(0.3f, 0.06f, 0.02f));
                }

                Prop(r, "SupplyCrate", pm);
            }
        }

        // ------------------------------------------------------------------ sea life (moved by runtime components)

        private static void Life(Result r)
        {
            {
                // jellyfish: glowing bell + tentacles, its own bob (AmbientBob added at placement)
                var pm = new ProcMesh();
                pm.Lathe(_jelly, Profile(0f, 0.45f, 0.55f, 0.45f, 0.62f, 0.62f, 0.5f, 0.9f, 0.25f, 1.08f, 0f, 1.12f), 12);
                using (pm.At(new Vector3(0f, 0.45f, 0f)))
                {
                    pm.Torus(_glowPurple, 0.55f, 0.04f, 14, 4);
                }

                for (int i = 0; i < 8; i++)
                {
                    float a = i * 45f * Mathf.Deg2Rad;
                    Vector3 top = new Vector3(Mathf.Cos(a) * 0.35f, 0.45f, Mathf.Sin(a) * 0.35f);
                    pm.Tube(_glowPink, new[] { top, top + new Vector3(Mathf.Cos(a) * 0.12f, -0.45f, Mathf.Sin(a) * 0.12f), top + new Vector3(0f, -0.95f, 0f) }, 0.025f, 3);
                }

                Model(r, "Jellyfish", pm, Usage.Dynamic);
            }

            {
                // a school of nine small fish in one mesh (forward +Z), driven round a loop by AmbientTrafficLoop
                var pm = new ProcMesh();
                var offsets = new[] { (0f, 0f, 0f), (0.7f, 0.2f, -0.6f), (-0.6f, -0.15f, -0.7f), (0.2f, 0.45f, -1.3f), (-0.3f, -0.4f, -1.4f),
                    (0.9f, -0.2f, -1.6f), (-0.9f, 0.3f, -1.5f), (0.4f, 0.1f, -2.2f), (-0.4f, 0.2f, -2.4f) };
                for (int i = 0; i < offsets.Length; i++)
                {
                    var (x, y, z) = offsets[i];
                    Material m = i % 3 == 0 ? _fishBlue : _fish;
                    using (pm.At(new Vector3(x, y + 0.3f, z), new Vector3(90f, 0f, 0f), new Vector3(1f, 1f, 0.6f)))
                    {
                        pm.Lathe(m, Profile(0f, -0.28f, 0.12f, -0.1f, 0.14f, 0.05f, 0.08f, 0.22f, 0f, 0.3f), 6);
                    }

                    using (pm.At(new Vector3(x, y + 0.3f, z - 0.32f)))
                    {
                        pm.Box(m, new Vector3(0.02f, 0.18f, 0.12f));
                    }
                }

                Model(r, "FishSchool", pm, Usage.Dynamic);
            }

            {
                // manta ray: a flat diamond wing body with a tail
                var pm = new ProcMesh();
                var wing = new[] { new Vector2(0f, 1.3f), new Vector2(1.9f, -0.2f), new Vector2(0.6f, -0.6f), new Vector2(0f, -0.9f), new Vector2(-0.6f, -0.6f), new Vector2(-1.9f, -0.2f) };
                using (pm.At(new Vector3(0f, 0.5f, 0f)))
                {
                    pm.Extrude(_ray, wing, 0.16f, 0.25f);
                }

                pm.Tube(_ray, new[] { new Vector3(0f, 0.55f, -0.85f), new Vector3(0f, 0.6f, -2.2f) }, 0.05f, 4, true, 0.01f);
                using (pm.At(new Vector3(0.25f, 0.6f, 0.9f)))
                {
                    pm.Sphere(_glowCyan, 0.06f, 6, 4);
                }

                using (pm.At(new Vector3(-0.25f, 0.6f, 0.9f)))
                {
                    pm.Sphere(_glowCyan, 0.06f, 6, 4);
                }

                Model(r, "MantaRay", pm, Usage.Dynamic);
            }
        }

        // ------------------------------------------------------------------ submarines (traffic, forward +Z)

        private static void Submarine(Result r, string name, Material body, Material stripe, float length, float radius, bool tower, bool turret)
        {
            var hull = new ProcMesh();
            using (hull.At(new Vector3(0f, radius, 0f), new Vector3(90f, 0f, 0f)))
            {
                hull.Lathe(body, Profile(0f, -length * 0.5f, radius * 0.55f, -length * 0.45f, radius, -length * 0.25f, radius, length * 0.25f,
                    radius * 0.75f, length * 0.42f, 0f, length * 0.5f), 12);
            }

            using (hull.At(new Vector3(0f, radius, 0f), new Vector3(90f, 0f, 0f)))
            {
                hull.Cylinder(stripe, radius * 1.01f, radius * 1.01f, length * 0.08f, 12, true, false, false);
            }

            for (int i = -2; i <= 2; i++)
            {
                using (hull.At(new Vector3(radius * 0.97f, radius * 1.1f, i * length * 0.09f)))
                {
                    hull.Box(_glowCyan, new Vector3(0.04f, radius * 0.22f, radius * 0.3f));
                }

                using (hull.At(new Vector3(-radius * 0.97f, radius * 1.1f, i * length * 0.09f)))
                {
                    hull.Box(_glowCyan, new Vector3(0.04f, radius * 0.22f, radius * 0.3f));
                }
            }

            if (tower)
            {
                using (hull.At(new Vector3(0f, radius * 1.8f, length * 0.08f)))
                {
                    hull.BevelBox(body, new Vector3(radius * 0.7f, radius * 0.8f, length * 0.22f), 0.08f);
                }

                using (hull.At(new Vector3(0f, radius * 2.15f, length * 0.19f)))
                {
                    hull.Box(_glowCyan, new Vector3(radius * 0.5f, radius * 0.15f, 0.04f));
                }
            }

            if (turret)
            {
                using (hull.At(new Vector3(0f, radius * 1.85f, length * 0.28f)))
                {
                    hull.Cylinder(_hullDark, radius * 0.35f, radius * 0.3f, radius * 0.3f, 8);
                    using (hull.At(new Vector3(0f, radius * 0.18f, 0f), new Vector3(80f, 0f, 0f)))
                    {
                        hull.Cylinder(_alloyDark, 0.06f, 0.06f, radius * 0.9f, 6);
                    }
                }
            }

            // stern fins + a glowing engine ring
            using (hull.At(new Vector3(0f, radius, -length * 0.42f)))
            {
                hull.Box(stripe, new Vector3(radius * 2.4f, 0.06f, length * 0.12f));
                hull.Box(stripe, new Vector3(0.06f, radius * 2.2f, length * 0.12f));
                using (hull.At(new Vector3(0f, 0f, -length * 0.07f), new Vector3(90f, 0f, 0f)))
                {
                    hull.Torus(_glowCyan, radius * 0.5f, 0.05f, 12, 4);
                }
            }

            var prop = new ProcMesh();
            for (int b = 0; b < 3; b++)
            {
                using (prop.At(Vector3.zero, new Vector3(0f, 0f, b * 120f)))
                {
                    prop.Box(_alloy, new Vector3(0.08f, radius * 0.75f, 0.03f));
                }
            }

            ModelParts(r, name, Usage.Dynamic, new Part("Hull", hull),
                new Part("Propeller", prop) { Position = new Vector3(0f, radius, -length * 0.52f), SpinAxis = Vector3.forward, SpinDegreesPerSecond = 220f });
        }

        private static void Submarines(Result r)
        {
            Submarine(r, "Sub_Passenger", _hull, _coralTeal, 7.5f, 1.05f, true, false);
            Submarine(r, "Sub_Cargo", _hullYellow, _alloyDark, 8.5f, 1.25f, false, false);
            Submarine(r, "Sub_Patrol", _hullDark, _red, 6.5f, 0.9f, true, true);
        }

        // ------------------------------------------------------------------ industrial

        private static void Industrial(Result r)
        {
            {
                var pm = new ProcMesh();
                pm.Tube(_alloy, new[] { new Vector3(0f, 1.5f, -5f), new Vector3(0f, 1.5f, 5f) }, 0.75f, 12);
                foreach (float z in new[] { -4f, 0f, 4f })
                {
                    using (pm.At(new Vector3(0f, 1.5f, z), new Vector3(90f, 0f, 0f)))
                    {
                        pm.Torus(_alloyDark, 0.8f, 0.12f, 14, 5);
                    }

                    using (pm.At(new Vector3(0f, 0f, z)))
                    {
                        pm.BevelBox(_alloyDark, new Vector3(1.2f, 0.75f, 0.4f), 0.06f);
                    }
                }

                using (pm.At(new Vector3(0f, 2.28f, 0f)))
                {
                    pm.Box(_glowCyan, new Vector3(0.14f, 0.05f, 9.6f));
                }

                Model(r, "PipeRun", pm);
            }

            {
                var pm = new ProcMesh();
                pm.Cylinder(_alloyDark, 1.5f, 1.2f, 1.2f, 10, false);
                pm.Tube(_alloy, new[] { new Vector3(0f, 1.2f, 0f), new Vector3(0f, 3.4f, 0f) }, 0.55f, 10);
                using (pm.At(new Vector3(0f, 3.4f, 0f)))
                {
                    pm.Cylinder(_alloyDark, 1.4f, 1.4f, 0.5f, 12);
                    pm.Torus(_glowCyan, 1.42f, 0.06f, 16, 4);
                }

                var rotor = new ProcMesh();
                for (int b = 0; b < 4; b++)
                {
                    using (rotor.At(Vector3.zero, new Vector3(0f, b * 90f, 0f)))
                    {
                        using (rotor.At(new Vector3(0f, 0f, 0.8f), new Vector3(0f, 0f, 25f)))
                        {
                            rotor.Box(_hullYellow, new Vector3(0.12f, 0.5f, 1.2f));
                        }
                    }
                }

                ModelParts(r, "Turbine", Usage.Static, new Part("Base", pm),
                    new Part("Rotor", rotor) { Position = new Vector3(0f, 4.2f, 0f), SpinAxis = Vector3.up, SpinDegreesPerSecond = 60f });
            }

            {
                var pm = new ProcMesh();
                pm.Lathe(_rock, Profile(0f, 0f, 2.2f, 0f, 1.4f, 1.1f, 0.7f, 2.2f, 0.45f, 2.3f), 9, null, false);
                using (pm.At(new Vector3(0f, 2.2f, 0f)))
                {
                    pm.Cylinder(_glowGold, 0.48f, 0.3f, 0.12f, 9);
                }

                using (pm.At(new Vector3(1.2f, 0f, 0.6f)))
                {
                    pm.Lathe(_rockLight, Profile(0f, 0f, 0.9f, 0f, 0.55f, 0.7f, 0.25f, 1.2f, 0.18f, 1.25f), 7, null, false);
                }

                Model(r, "ThermalVent", pm);
            }

            {
                // submarine factory dock: a long hall with a dry dock arch and gantry
                var pm = new ProcMesh();
                pm.BevelBox(_alloyDark, new Vector3(10f, 0.4f, 14f), 0.1f);
                using (pm.At(new Vector3(0f, 0.4f, 0f)))
                {
                    pm.Arch(_alloy, 3.6f, 4.4f, 12f, 12, 1.5f);
                }

                foreach (float x in new[] { -4.4f, 4.4f })
                {
                    using (pm.At(new Vector3(x, 0.4f, 6.4f)))
                    {
                        pm.Box(_hullYellow, new Vector3(0.4f, 7f, 0.4f));
                    }
                }

                using (pm.At(new Vector3(0f, 7.2f, 6.4f)))
                {
                    pm.Box(_hullYellow, new Vector3(9.2f, 0.5f, 0.5f));
                }

                using (pm.At(new Vector3(0f, 0.42f, 0f)))
                {
                    pm.Box(_glowCyan, new Vector3(0.2f, 0.02f, 13f));
                }

                Model(r, "SubFactory", pm);
            }

            {
                var pm = new ProcMesh();
                for (int i = 0; i < 3; i++)
                {
                    using (pm.At(new Vector3((i - 1) * 1.9f, 0f, 0f)))
                    {
                        pm.Cylinder(_alloy, 0.85f, 0.85f, 3.2f + i * 0.4f, 12);
                        using (pm.At(new Vector3(0f, 3.2f + i * 0.4f, 0f)))
                        {
                            pm.Lathe(_alloyDark, Profile(0.85f, 0f, 0.6f, 0.4f, 0f, 0.55f), 12);
                        }

                        using (pm.At(new Vector3(0f, 1.6f, 0.86f)))
                        {
                            pm.Box(_glowGold, new Vector3(0.3f, 1.4f, 0.03f));
                        }
                    }
                }

                Model(r, "StorageTanks", pm);
            }
        }

        // ------------------------------------------------------------------ research

        private static void Research(Result r)
        {
            {
                // bio tank: opaque teal "glass" column with a creature silhouette and caps
                var pm = new ProcMesh();
                pm.Cylinder(_alloyDark, 1.2f, 1.1f, 0.5f, 12);
                using (pm.At(new Vector3(0f, 0.5f, 0f)))
                {
                    pm.Cylinder(_glass, 0.95f, 0.95f, 3.2f, 14);
                }

                using (pm.At(new Vector3(0f, 1.9f, 0f), new Vector3(0f, 30f, 0f), new Vector3(1f, 1.3f, 0.6f)))
                {
                    pm.Sphere(_deep, 0.45f, 8, 6);
                }

                using (pm.At(new Vector3(0f, 3.7f, 0f)))
                {
                    pm.Cylinder(_alloyDark, 1.1f, 0.8f, 0.45f, 12);
                    pm.Torus(_glowTeal, 1.0f, 0.05f, 14, 4);
                }

                pm.Tube(_alloy, new[] { new Vector3(0.9f, 4f, 0f), new Vector3(1.6f, 4.4f, 0f), new Vector3(2.2f, 0.4f, 0f) }, 0.12f, 6);
                Model(r, "BioTank", pm);
            }

            {
                // coral research tower: stacked glowing rings round a core
                var pm = new ProcMesh();
                pm.Cylinder(_alloyDark, 2.2f, 1.9f, 1f, 10, false);
                pm.Tube(_alloy, new[] { new Vector3(0f, 1f, 0f), new Vector3(0f, 8.5f, 0f) }, 0.7f, 10);
                for (int i = 0; i < 4; i++)
                {
                    using (pm.At(new Vector3(0f, 2.4f + i * 1.6f, 0f)))
                    {
                        pm.Cylinder(_alloy, 1.6f - i * 0.15f, 1.5f - i * 0.15f, 0.3f, 12);
                        pm.Torus(i % 2 == 0 ? _glowTeal : _glowPurple, 1.62f - i * 0.15f, 0.05f, 16, 4);
                    }
                }

                using (pm.At(new Vector3(0f, 8.5f, 0f)))
                {
                    pm.Sphere(_glowCyan, 0.55f, 10, 6);
                }

                Branch(pm, _coralPink, _glowPink, new Vector3(0.9f, 1f, 0f), Vector3.up + Vector3.right * 0.4f, 1.1f, 0.14f, 2, new CampaignRandom(7));
                Model(r, "ResearchTower", pm);
            }

            {
                // robot arm on a pedestal (static, posed)
                var pm = new ProcMesh();
                pm.Cylinder(_alloyDark, 0.7f, 0.6f, 0.6f, 10);
                pm.Tube(_hullYellow, new[] { new Vector3(0f, 0.6f, 0f), new Vector3(0.3f, 2.2f, 0.4f) }, 0.2f, 8);
                pm.Tube(_hullYellow, new[] { new Vector3(0.3f, 2.2f, 0.4f), new Vector3(0.6f, 2.6f, 1.8f) }, 0.15f, 8);
                using (pm.At(new Vector3(0.3f, 2.2f, 0.4f)))
                {
                    pm.Sphere(_alloyDark, 0.27f, 8, 5);
                }

                using (pm.At(new Vector3(0.6f, 2.6f, 1.8f)))
                {
                    pm.Sphere(_glowCyan, 0.18f, 8, 5);
                }

                Model(r, "RobotArm", pm);
            }
        }

        // ------------------------------------------------------------------ military

        private static void Military(Result r)
        {
            {
                var basePm = new ProcMesh();
                basePm.Cylinder(_alloyDark, 1.4f, 1.1f, 1.2f, 10, false);
                basePm.Tube(_alloy, new[] { new Vector3(0f, 1.2f, 0f), new Vector3(0f, 3f, 0f) }, 0.3f, 8);
                var dish = new ProcMesh();
                using (dish.At(Vector3.zero, new Vector3(-60f, 0f, 0f)))
                {
                    dish.Lathe(_alloy, Profile(0f, 0f, 1.6f, 0.55f, 1.7f, 0.65f, 0f, 0.15f), 14);
                    using (dish.At(new Vector3(0f, 0.9f, 0f)))
                    {
                        dish.Sphere(_glowRed, 0.14f, 6, 4);
                    }
                }

                ModelParts(r, "RadarDish", Usage.Static, new Part("Base", basePm),
                    new Part("Dish", dish) { Position = new Vector3(0f, 3f, 0f), SpinAxis = Vector3.up, SpinDegreesPerSecond = 24f });
            }

            {
                var pm = new ProcMesh();
                pm.NGon(_alloyDark, 1.6f, 0.8f, 8, 0.2f);
                using (pm.At(new Vector3(0f, 0.8f, 0f)))
                {
                    pm.Cylinder(_hullDark, 1.0f, 0.9f, 0.9f, 10);
                    using (pm.At(new Vector3(0f, 0.55f, 0.3f), new Vector3(80f, 0f, 0f)))
                    {
                        pm.Cylinder(_alloy, 0.12f, 0.1f, 2.2f, 8);
                    }

                    using (pm.At(new Vector3(0.35f, 0.55f, 0.3f), new Vector3(80f, 0f, 0f)))
                    {
                        pm.Cylinder(_alloy, 0.12f, 0.1f, 2.2f, 8);
                    }

                    using (pm.At(new Vector3(0f, 0.9f, -0.5f)))
                    {
                        pm.Box(_glowRed, new Vector3(0.5f, 0.08f, 0.08f));
                    }
                }

                Model(r, "DefenseTurret", pm);
            }

            {
                var pm = new ProcMesh();
                pm.BevelBox(_alloyDark, new Vector3(11f, 0.3f, 9f), 0.08f);
                using (pm.At(new Vector3(0f, 0.3f, 0f), new Vector3(0f, 90f, 0f)))
                {
                    pm.Arch(_alloy, 3.8f, 4.4f, 10f, 12, 0.6f);
                }

                using (pm.At(new Vector3(0f, 0.32f, 4.5f)))
                {
                    pm.Box(_glowRed, new Vector3(8f, 0.04f, 0.15f));
                }

                using (pm.At(new Vector3(0f, 4.6f, 0f)))
                {
                    pm.Box(_glowCyan, new Vector3(10f, 0.08f, 0.12f));
                }

                Model(r, "SubHangar", pm);
            }

            {
                var pm = new ProcMesh();
                pm.NGon(_alloyDark, 1.2f, 0.6f, 6, 0.2f);
                pm.Tube(_alloy, new[] { new Vector3(0f, 0.6f, 0f), new Vector3(0f, 7.5f, 0f) }, 0.25f, 6, true, 0.12f);
                for (int i = 0; i < 4; i++)
                {
                    using (pm.At(new Vector3(0f, 2.2f + i * 1.4f, 0f)))
                    {
                        pm.Torus(_glowPurple, 0.55f - i * 0.08f, 0.06f, 12, 4);
                    }
                }

                using (pm.At(new Vector3(0f, 7.5f, 0f)))
                {
                    pm.Crystal(_glowCyan, 0.35f, 0.7f, 0.3f, 6);
                }

                Model(r, "EnergyPylon", pm);
            }
        }

        // ------------------------------------------------------------------ abyss

        private static void Abyss(Result r, CampaignRandom random)
        {
            // glowing fissures (flat, just above the ground) - a jagged crack with a purple core and cyan edge glints
            for (int v = 0; v < 2; v++)
            {
                var pm = new ProcMesh();
                var outline = new List<Vector2>();
                float length = v == 0 ? 9f : 6f;
                int n = 9;
                for (int i = 0; i <= n; i++)
                {
                    float t = i / (float)n;
                    outline.Add(new Vector2(random.Range(0.35f, 0.75f) * Mathf.Sin(t * Mathf.PI), Mathf.Lerp(-length * 0.5f, length * 0.5f, t)));
                }

                for (int i = n; i >= 0; i--)
                {
                    float t = i / (float)n;
                    outline.Add(new Vector2(-random.Range(0.35f, 0.75f) * Mathf.Sin(t * Mathf.PI), Mathf.Lerp(-length * 0.5f, length * 0.5f, t)));
                }

                using (pm.At(new Vector3(0f, 0.02f, 0f)))
                {
                    pm.Extrude(v == 0 ? _glowPurple : _glowCyan, outline, 0.03f);
                }

                for (int k = 0; k < 4; k++)
                {
                    using (pm.At(new Vector3(random.Range(-0.6f, 0.6f), 0f, random.Range(-length * 0.4f, length * 0.4f))))
                    {
                        pm.Crystal(_rockAbyss, 0.25f, random.Range(0.4f, 0.9f), 0.05f, 5);
                    }
                }

                Model(r, "GlowFissure_" + v, pm);
            }

            {
                // ancient alien arch: worn stone with glyph glow
                var pm = new ProcMesh();
                pm.Arch(_sandstone, 2.4f, 3.2f, 1.2f, 10, 2.5f);
                for (int i = 0; i < 5; i++)
                {
                    float a = Mathf.Lerp(20f, 160f, i / 4f) * Mathf.Deg2Rad;
                    using (pm.At(new Vector3(Mathf.Cos(a) * 2.8f, 2.5f + Mathf.Sin(a) * 2.8f, 0.62f)))
                    {
                        pm.Box(_glyphAqua, new Vector3(0.22f, 0.22f, 0.04f));
                    }
                }

                Model(r, "AncientArch", pm);
            }

            {
                // ancient pillar ruin
                var pm = new ProcMesh();
                pm.NGon(_sandstone, 0.9f, 0.5f, 8, 0.1f);
                using (pm.At(new Vector3(0f, 0.5f, 0f)))
                {
                    pm.NGon(_limestone, 0.6f, 3.2f, 8, 0.12f);
                }

                using (pm.At(new Vector3(0f, 2.2f, 0.6f)))
                {
                    pm.Box(_glyphAqua, new Vector3(0.18f, 1.2f, 0.04f));
                }

                Model(r, "AncientPillar", pm);
            }
        }

        // ------------------------------------------------------------------ gameplay pieces

        private static void Gameplay(Result r)
        {
            {
                // spawn rift: a vertical glowing ring in a rock frame over a dark pit (front +Z = toward the road)
                var pm = new ProcMesh();
                pm.Lathe(_rockAbyss, Profile(3.6f, 0f, 3.2f, 0.4f, 2.6f, 0.45f), 12, null, false);
                using (pm.At(new Vector3(0f, 0.42f, 0f)))
                {
                    pm.Cylinder(_deep, 2.6f, 2.6f, 0.02f, 14);
                }

                using (pm.At(new Vector3(0f, 3.1f, -1.2f), new Vector3(90f, 0f, 0f)))
                {
                    pm.Torus(_rockAbyss, 2.8f, 0.45f, 18, 6);
                    pm.Torus(_glowPurple, 2.8f, 0.14f, 22, 5);
                }

                foreach (float x in new[] { -3.2f, 3.2f })
                {
                    using (pm.At(new Vector3(x, 0f, -1.2f)))
                    {
                        pm.Crystal(_glowPurple, 0.35f, 1.6f, 0.2f, 5);
                    }
                }

                Model(r, "SpawnRift", pm);
            }

            {
                // pressure control station: pad, pump column, lights and two animated rings (children by name)
                var pad = new ProcMesh();
                pad.NGon(_stoneShadow, 2.6f, 0.3f, 8, 0.15f); // ancient altar (2026-11-20 Atlantis)
                using (pad.At(new Vector3(0f, 0.3f, 0f)))
                {
                    pad.Cylinder(_marble, 1.9f, 1.9f, 0.08f, 16);
                }

                foreach (float a in new[] { 45f, 135f, 225f, 315f })
                {
                    Vector3 p = Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0f, 2.15f);
                    using (pad.At(p))
                    {
                        pad.Cylinder(_sandstone, 0.3f, 0.25f, 1.6f, 8, false);
                    }
                }



                var ready = new ProcMesh();
                ready.Torus(_glowCyan, 1.95f, 0.08f, 24, 4);
                foreach (float a in new[] { 45f, 135f, 225f, 315f })
                {
                    using (ready.At(Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 1.6f, 2.15f)))
                    {
                        ready.Sphere(_glowCyan, 0.22f, 8, 5);
                    }
                }

                var cooldown = new ProcMesh();
                cooldown.Torus(_glowRed, 1.95f, 0.06f, 24, 4);
                foreach (float a in new[] { 45f, 135f, 225f, 315f })
                {
                    using (cooldown.At(Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 1.6f, 2.15f)))
                    {
                        cooldown.Sphere(_glowRed, 0.16f, 8, 5);
                    }
                }

                var charge = new ProcMesh();
                charge.Cylinder(_glowCyan, 1.7f, 1.7f, 0.03f, 20);
                var wave = new ProcMesh();
                wave.Torus(_glowCyan, 1f, 0.05f, 40, 4);

                ModelParts(r, "PressureStation", Usage.Dynamic, new Part("Pad", pad),
                    new Part("ReadyLight", ready) { Position = new Vector3(0f, 0.4f, 0f) },
                    new Part("CooldownLight", cooldown) { Position = new Vector3(0f, 0.4f, 0f) },
                    new Part("ChargeRing", charge) { Position = new Vector3(0f, 0.4f, 0f) },
                    new Part("WaveRing", wave) { Position = new Vector3(0f, 0.6f, 0f) });
            }

            {
                // alert beacon (base perimeter): pole + a red glow head shown only during the multi-lane alert
                var pole = new ProcMesh();
                pole.Cylinder(_sandstone, 0.22f, 0.16f, 2.6f, 6, false);
                using (pole.At(new Vector3(0f, 2.6f, 0f)))
                {
                    pole.Cylinder(_gold, 0.3f, 0.3f, 0.12f, 10);
                }

                var head = new ProcMesh();
                head.Sphere(_glowRed, 0.32f, 10, 6);
                ModelParts(r, "AlertBeacon", Usage.Static, new Part("Pole", pole), new Part("AlertGlow", head) { Position = new Vector3(0f, 2.95f, 0f) });
            }

            {
                // current arrows: three flat chevrons (placed along a lane, shown by UnderwaterCurrentSurge)
                var pm = new ProcMesh();
                for (int i = 0; i < 3; i++)
                {
                    float z = i * 1.3f;
                    var chevron = new[] { new Vector2(-1.1f, z), new Vector2(0f, z + 0.9f), new Vector2(1.1f, z), new Vector2(1.1f, z + 0.45f),
                        new Vector2(0f, z + 1.35f), new Vector2(-1.1f, z + 0.45f) };
                    pm.Extrude(_glowCyan, chevron, 0.03f);
                }

                Model(r, "CurrentArrows", pm, Usage.Dynamic);
            }
        }
    }
}
