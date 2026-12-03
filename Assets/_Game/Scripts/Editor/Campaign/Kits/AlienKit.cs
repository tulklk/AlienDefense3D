using System;
using System.Collections.Generic;
using AlienDefense.EditorTools.TowerModels;
using UnityEngine;
using static AlienDefense.EditorTools.Campaign.CampaignAssets;

namespace AlienDefense.EditorTools.Campaign
{
    /// <summary>NEON QUARANTINE - ALIEN FUTURE METROPOLIS kit (2026-11-12). Procedural architecture, infrastructure,
    /// vehicles, plants and props of an advanced alien civilisation, used by Level 04 instead of UrbanKit's Earth-style
    /// town (UrbanKit stays for its absorbable street props, the signal tower and anything other levels use).
    ///
    /// Design language: capsules, domes, rings and layered curved facades in silver-white alloy and dark alloy, cyan /
    /// blue energy seams, magenta and amber accents, purple Necro signals where the city is infected. Same technical
    /// rules as UrbanKit: front = +Z, pivot = ground centre, shared materials (one per colour), emission instead of
    /// lights, no transparency, no colliders, flat-shaded low / mid poly. Names: Tree* / Shrub* / StreetLamp* /
    /// TrafficLight* / *Rock* are soft scenery for OcclusionSetup (they never fade the UFO).
    ///
    /// Files: AlienKit.cs (palette, shared shapes, residential, medical), AlienKit.Districts.cs (farm, commercial,
    /// plaza, park, fun park), AlienKit.Infrastructure.cs (transport, skyline, tech props, story props).</summary>
    public static partial class AlienKit
    {
        public const string Kit = "Alien";

        public sealed class Result
        {
            /// <summary>Static district models and landmarks by name.</summary>
            public readonly Dictionary<string, GameObject> Models = new Dictionary<string, GameObject>();

            /// <summary>Absorbable props by name (TractorAbsorbableProp, XP by size).</summary>
            public readonly Dictionary<string, GameObject> Props = new Dictionary<string, GameObject>();

            public readonly List<GameObject> Houses = new List<GameObject>();
            public readonly List<GameObject> Shops = new List<GameObject>();
            public readonly List<GameObject> Skyline = new List<GameObject>();

            /// <summary>Moving traffic (hover cars, pods, shuttles): forward = +Z, never absorbable.</summary>
            public readonly List<GameObject> Vehicles = new List<GameObject>();

            public int Triangles;

            public GameObject this[string name] => Models.TryGetValue(name, out GameObject go) ? go : null;

            public GameObject Prop(string name) => Props.TryGetValue(name, out GameObject go) ? go : null;
        }

        // ------------------------------------------------------------------ palette

        private sealed class Palette
        {
            public Material Alloy, AlloyLight, Silver, White, Midnight, Purple, PurpleDark, Blue, Amber, Magenta, Bronze, Red;
            public Material GlassCyan, GlassPurple, GlassLit, GlassWarm, GlassMagenta;
            public Material GlowCyan, GlowBlue, GlowMagenta, GlowAmber, GlowWhite, GlowNecro, GlowGreenSoft, GlowRed;
            public Material Water, LeafTeal, LeafPurple, LeafBlue, Trunk, Crystal, CrystalPurple, Soil, Pad, Hazard;
        }

        private static Palette _a;

        private static Material M(string name, int hex, float smooth = 0.3f, float metal = 0f) => Mat(Kit, name, Hex(hex), smooth, metal);

        private static Material E(string name, int hex, float smooth, int glowHex, float glow) => Mat(Kit, name, Hex(hex), smooth, 0f, Hex(glowHex) * glow);

        private static Material G(string name, int hex, float intensity) => Glow(Kit, name, Hex(hex), intensity);

        private static Palette BuildPalette()
        {
            return new Palette
            {
                // approved palette: Midnight Blue 151C46, Alien Purple 6536BC, Neon Cyan 36DCEC, Electric Blue 3D8BFF,
                // Magenta F64DB7, Warm Amber FFC46C, Silver White C8D5EA, Dark Alloy 34405E
                Alloy = M("Alloy", 0x34405E, 0.55f, 0.45f),
                AlloyLight = M("AlloyLight", 0x4C5B7E, 0.5f, 0.4f),
                Silver = M("Silver", 0xC8D5EA, 0.6f, 0.35f),
                White = M("White", 0xEEF3FA, 0.45f, 0.1f),
                Midnight = M("Midnight", 0x151C46, 0.4f, 0.2f),
                Purple = M("Purple", 0x6536BC, 0.4f, 0.1f),
                PurpleDark = M("PurpleDark", 0x3A2470, 0.4f, 0.1f),
                Blue = M("Blue", 0x3D8BFF, 0.4f, 0.1f),
                Amber = M("Amber", 0xFFC46C, 0.4f),
                Magenta = M("Magenta", 0xF64DB7, 0.4f),
                Bronze = M("Bronze", 0xB58A5A, 0.6f, 0.6f),
                Red = M("Red", 0xE0485E, 0.35f),
                GlassCyan = M("GlassCyan", 0x2C5A8C, 0.92f, 0.1f),
                GlassPurple = M("GlassPurple", 0x4A3680, 0.92f, 0.1f),
                GlassLit = E("GlassLit", 0x9EE9F5, 0.7f, 0x36DCEC, 0.9f),
                GlassWarm = E("GlassWarm", 0xFFE0AA, 0.7f, 0xFFC46C, 1.0f),
                GlassMagenta = E("GlassMagenta", 0xFFB3E6, 0.7f, 0xF64DB7, 0.8f),
                GlowCyan = G("GlowCyan", 0x36DCEC, 2.6f),
                GlowBlue = G("GlowBlue", 0x3D8BFF, 2.3f),
                GlowMagenta = G("GlowMagenta", 0xF64DB7, 2.4f),
                GlowAmber = G("GlowAmber", 0xFFC46C, 2.2f),
                GlowWhite = G("GlowWhite", 0xE8F6FF, 1.8f),
                GlowNecro = G("GlowNecro", 0xB14CFF, 3.6f),
                GlowGreenSoft = G("GlowTeal", 0x4FD8C0, 1.6f), // teal, never the UFO's green
                GlowRed = G("GlowRed", 0xFF4F6D, 2.2f),
                Water = E("Water", 0x2F7FB8, 0.95f, 0x36DCEC, 0.35f),
                LeafTeal = M("LeafTeal", 0x2E9C86, 0.2f),
                LeafPurple = M("LeafPurple", 0x7E55C2, 0.2f),
                LeafBlue = M("LeafBlue", 0x4E7FD8, 0.2f),
                Trunk = M("Trunk", 0x5C5A7A, 0.3f),
                Crystal = E("Crystal", 0x7FE6F2, 0.85f, 0x36DCEC, 0.7f),
                CrystalPurple = E("CrystalPurple", 0xB48CFF, 0.85f, 0x8A5CFF, 0.7f),
                Soil = M("BioSoil", 0x3E3052, 0.15f),
                Pad = M("HoverPad", 0x1E2340, 0.35f),
                Hazard = M("HazardAmber", 0xFFC46C, 0.35f),
            };
        }

        // ------------------------------------------------------------------ entry

        public static Result Build(int seed)
        {
            _a = BuildPalette();
            var random = new CampaignRandom(seed ^ 0x5A11E);
            var r = new Result();
            Residential(r, random);
            Medical(r, random);
            Farm(r, random);
            Commercial(r, random);
            Plaza(r, random);
            Park(r, random);
            FunPark(r, random);
            Transport(r, random);
            Skyline(r, random);
            TechProps(r, random);
            Story(r, random);
            return r;
        }

        private static GameObject Save(Result r, string name, Usage usage, ProcMesh pm)
        {
            r.Triangles += pm.TriangleCount;
            return SavePrefab(Kit, name, usage, pm);
        }

        private static GameObject SaveParts(Result r, string name, Usage usage, params Part[] parts)
        {
            foreach (Part part in parts)
            {
                r.Triangles += part.Mesh.TriangleCount;
            }

            return SavePrefab(Kit, name, usage, parts);
        }

        private static GameObject Model(Result r, string name, ProcMesh pm) => r.Models[name] = Save(r, name, Usage.Static, pm);

        private static GameObject Prop(Result r, string name, ProcMesh pm) => r.Props[name] = Save(r, name, Usage.Absorbable, pm);

        // ------------------------------------------------------------------ shared shapes

        /// <summary>(radius, y) profile pairs for Lathe.</summary>
        private static Vector2[] Profile(params float[] ry)
        {
            var p = new Vector2[ry.Length / 2];
            for (int i = 0; i < p.Length; i++)
            {
                p[i] = new Vector2(ry[i * 2], ry[i * 2 + 1]);
            }

            return p;
        }

        /// <summary>Vertical capsule standing on y = 0 (total height = height).</summary>
        private static void Capsule(ProcMesh pm, Material m, float radius, float height, int segments = 16, int rings = 5)
        {
            float straight = Mathf.Max(0f, height - radius * 2f);
            var profile = new List<Vector2>();
            for (int i = 0; i <= rings; i++)
            {
                float t = -Mathf.PI * 0.5f + Mathf.PI * 0.5f * i / rings;
                profile.Add(new Vector2(i == 0 ? 0f : Mathf.Cos(t) * radius, radius + Mathf.Sin(t) * radius));
            }

            for (int i = 0; i <= rings; i++)
            {
                float t = Mathf.PI * 0.5f * i / rings;
                profile.Add(new Vector2(i == rings ? 0f : Mathf.Cos(t) * radius, radius + straight + Mathf.Sin(t) * radius));
            }

            pm.Lathe(m, profile.ToArray(), segments);
        }

        /// <summary>Capsule lying along X, centred, resting on y = 0.</summary>
        private static void CapsuleX(ProcMesh pm, Material m, float radius, float length, int segments = 16)
        {
            using (pm.At(new Vector3(length * 0.5f, radius, 0f), new Vector3(0f, 0f, 90f)))
            {
                Capsule(pm, m, radius, length, segments);
            }
        }

        /// <summary>Dome (half ellipsoid) standing on y = 0.</summary>
        private static void Dome(ProcMesh pm, Material m, float radius, float height, int segments = 20, int rings = 6)
        {
            var profile = new Vector2[rings + 1];
            for (int i = 0; i <= rings; i++)
            {
                float t = Mathf.PI * 0.5f * i / rings;
                profile[i] = new Vector2(i == rings ? 0f : Mathf.Cos(t) * radius, Mathf.Sin(t) * height);
            }

            pm.Lathe(m, profile, segments);
        }

        /// <summary>Ellipsoid centred on the origin.</summary>
        private static void Pod(ProcMesh pm, Material m, float rx, float ry, float rz, int segments = 18, int rings = 10)
        {
            using (pm.At(Vector3.zero, Vector3.zero, new Vector3(rx, ry, rz)))
            {
                pm.Sphere(m, 1f, segments, rings);
            }
        }

        /// <summary>Flat disc standing on y = 0.</summary>
        private static void Disc(ProcMesh pm, Material m, float radius, float thickness, int segments = 24)
        {
            pm.Cylinder(m, radius, radius, thickness, segments);
        }

        /// <summary>Flat annulus (ring slab) standing on y = 0: hard edges through doubled profile rows.</summary>
        private static void FlatRing(ProcMesh pm, Material m, float outer, float inner, float height, int segments = 32)
        {
            pm.Lathe(m, Profile(inner, 0f, outer, 0f, outer, 0f, outer, height, outer, height, inner, height, inner, height, inner, 0f), segments);
        }

        /// <summary>Thin glowing torus ring in the XZ plane, centred.</summary>
        private static void Ring(ProcMesh pm, Material m, float radius, float tube, int segments = 32)
        {
            pm.Torus(m, radius, tube, segments, 6);
        }

        /// <summary>Horizontal band of window panes on a wall facing +Z (centred on the local origin, slightly proud).</summary>
        private static void WindowBand(ProcMesh pm, Material frame, Material glass, float width, float height, int panes, float depth = 0.1f)
        {
            pm.Box(frame, new Vector3(width + 0.12f, height + 0.12f, depth));
            float pane = (width - (panes - 1) * 0.08f) / panes;
            for (int i = 0; i < panes; i++)
            {
                float x = -width * 0.5f + pane * 0.5f + i * (pane + 0.08f);
                using (pm.At(new Vector3(x, 0f, depth * 0.5f + 0.01f)))
                {
                    pm.Box(glass, new Vector3(pane, height - 0.1f, 0.04f));
                }
            }
        }

        /// <summary>Round porthole window facing +Z, centred.</summary>
        private static void Porthole(ProcMesh pm, Material frame, Material glass, float radius, float depth = 0.12f)
        {
            using (pm.At(Vector3.zero, new Vector3(90f, 0f, 0f)))
            {
                pm.Cylinder(frame, radius + 0.1f, radius + 0.1f, depth, 14);
                using (pm.At(new Vector3(0f, -0.03f, 0f)))
                {
                    pm.Cylinder(glass, radius, radius, depth, 14);
                }
            }
        }

        /// <summary>Glowing door: recessed frame + lit panel, facing +Z, bottom at y = 0.</summary>
        private static void GlowDoor(ProcMesh pm, Material frame, Material glow, float w = 1.4f, float h = 2.4f)
        {
            using (pm.At(new Vector3(0f, h * 0.5f, 0f)))
            {
                pm.Box(frame, new Vector3(w + 0.24f, h + 0.18f, 0.16f));
                using (pm.At(new Vector3(0f, 0f, 0.06f)))
                {
                    pm.Box(_a.Midnight, new Vector3(w, h - 0.08f, 0.1f));
                }

                using (pm.At(new Vector3(0f, 0f, 0.12f)))
                {
                    pm.Box(glow, new Vector3(0.08f, h - 0.3f, 0.03f));
                    pm.Box(glow, new Vector3(w - 0.3f, 0.06f, 0.03f));
                }
            }
        }

        /// <summary>Thin emissive seam, centred. A shallow depth gives a single line; a depth over 0.5 m means "round a
        /// whole block" and draws a thin glowing frame along the four edges of a length x depth footprint (never a
        /// filled slab - a lit roof would drown the building's shape from the top-down camera).</summary>
        private static void Seam(ProcMesh pm, Material glow, float length, float thickness = 0.06f, float depth = 0.05f)
        {
            if (depth <= 0.5f)
            {
                pm.Box(glow, new Vector3(length, thickness, depth));
                return;
            }

            const float band = 0.09f;
            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(0f, 0f, s * (depth - band) * 0.5f)))
                {
                    pm.Box(glow, new Vector3(length, thickness, band));
                }

                using (pm.At(new Vector3(s * (length - band) * 0.5f, 0f, 0f)))
                {
                    pm.Box(glow, new Vector3(band, thickness, depth - band * 2f));
                }
            }
        }

        /// <summary>Four round stilts under a footprint (halfX, halfZ), from y = 0 to height.</summary>
        private static void Stilts(ProcMesh pm, Material m, float halfX, float halfZ, float height, float radius, float splay = 0f)
        {
            foreach (float sx in new[] { -1f, 1f })
            {
                foreach (float sz in new[] { -1f, 1f })
                {
                    using (pm.At(new Vector3(sx * halfX, 0f, sz * halfZ)))
                    {
                        pm.Cylinder(m, radius * (1f + splay), radius, height, 8);
                    }
                }
            }
        }

        /// <summary>Slim antenna mast with a glowing tip, bottom at y = 0.</summary>
        private static void Antenna(ProcMesh pm, Material mast, Material tip, float height, float radius = 0.06f)
        {
            pm.Cylinder(mast, radius * 1.6f, radius, height, 6);
            using (pm.At(new Vector3(0f, height + 0.1f, 0f)))
            {
                pm.Sphere(tip, radius * 2.4f, 8, 6);
            }
        }

        /// <summary>Floating holographic panel (frame + emissive face) facing +Z, centred.</summary>
        private static void HoloPanel(ProcMesh pm, Material frame, Material glow, float w, float h)
        {
            pm.Box(frame, new Vector3(w + 0.1f, h + 0.1f, 0.06f));
            using (pm.At(new Vector3(0f, 0f, 0.045f)))
            {
                pm.Box(glow, new Vector3(w, h, 0.03f));
                // two darker data bars so the panel reads as a display, not a plain light
                using (pm.At(new Vector3(0f, h * 0.22f, 0.02f)))
                {
                    pm.Box(_a.Midnight, new Vector3(w * 0.7f, h * 0.1f, 0.02f));
                }

                using (pm.At(new Vector3(-w * 0.15f, -h * 0.18f, 0.02f)))
                {
                    pm.Box(_a.Midnight, new Vector3(w * 0.4f, h * 0.1f, 0.02f));
                }
            }
        }

        /// <summary>Hexagon prism standing on y = 0 (flat sides along X).</summary>
        private static void HexPrism(ProcMesh pm, Material m, float radius, float height, float topInset = 0f)
        {
            pm.NGon(m, radius, height, 6, topInset, 30f);
        }

        /// <summary>Energy pipe along +X (centred), with ring couplings and a glowing core line on top.</summary>
        private static void Pipe(ProcMesh pm, Material shell, Material glow, float length, float radius = 0.18f)
        {
            using (pm.At(new Vector3(-length * 0.5f, 0f, 0f), new Vector3(0f, 0f, -90f)))
            {
                pm.Cylinder(shell, radius, radius, length, 10);
            }

            for (float x = -length * 0.5f + 0.4f; x <= length * 0.5f - 0.3f; x += 1.6f)
            {
                using (pm.At(new Vector3(x, 0f, 0f), new Vector3(0f, 0f, 90f)))
                {
                    pm.Cylinder(_a.Alloy, radius + 0.06f, radius + 0.06f, 0.2f, 10);
                }
            }

            using (pm.At(new Vector3(0f, radius * 0.75f, 0f)))
            {
                pm.Box(glow, new Vector3(length - 0.2f, 0.05f, radius * 0.6f));
            }
        }

        /// <summary>Hexagon-tile plinth under a building (reads as an alien foundation slab).</summary>
        private static void Foundation(ProcMesh pm, float w, float d, float height = 0.22f)
        {
            pm.Extrude(_a.Alloy, ProcMesh.RoundedRect(w, d, Mathf.Min(w, d) * 0.22f, 4), height, 0.08f);
            using (pm.At(new Vector3(0f, height - 0.02f, 0f)))
            {
                pm.Extrude(_a.GlowCyan, ProcMesh.RoundedRect(w - 0.2f, d - 0.2f, Mathf.Min(w, d) * 0.2f, 4), 0.03f);
            }

            using (pm.At(new Vector3(0f, height, 0f)))
            {
                pm.Extrude(_a.AlloyLight, ProcMesh.RoundedRect(w - 0.5f, d - 0.5f, Mathf.Min(w, d) * 0.18f, 4), 0.04f);
            }
        }

        /// <summary>Rooftop tech: a solar fin strip, a vent dome and a short antenna.</summary>
        private static void RoofTech(ProcMesh pm, float w, float d, int kind)
        {
            switch (kind % 3)
            {
                case 0:
                    using (pm.At(new Vector3(-w * 0.2f, 0.18f, 0f), new Vector3(0f, 0f, 12f)))
                    {
                        pm.Box(_a.Midnight, new Vector3(w * 0.45f, 0.08f, d * 0.6f));
                        using (pm.At(new Vector3(0f, 0.05f, 0f)))
                        {
                            pm.Box(_a.GlowBlue, new Vector3(w * 0.42f, 0.02f, 0.05f));
                        }
                    }

                    using (pm.At(new Vector3(w * 0.3f, 0f, d * 0.2f)))
                    {
                        Antenna(pm, _a.Silver, _a.GlowMagenta, 1.1f);
                    }

                    break;
                case 1:
                    using (pm.At(new Vector3(w * 0.25f, 0f, -d * 0.15f)))
                    {
                        Dome(pm, _a.Silver, 0.55f, 0.4f, 12, 4);
                        using (pm.At(new Vector3(0f, 0.12f, 0f)))
                        {
                            Ring(pm, _a.GlowCyan, 0.58f, 0.03f, 16);
                        }
                    }

                    using (pm.At(new Vector3(-w * 0.28f, 0f, d * 0.2f)))
                    {
                        pm.Cylinder(_a.Alloy, 0.28f, 0.22f, 0.7f, 8);
                        using (pm.At(new Vector3(0f, 0.7f, 0f)))
                        {
                            pm.Cylinder(_a.GlowAmber, 0.18f, 0.18f, 0.06f, 8);
                        }
                    }

                    break;
                default:
                    using (pm.At(new Vector3(0f, 0f, -d * 0.1f)))
                    {
                        pm.Box(_a.Alloy, new Vector3(1.1f, 0.5f, 0.8f));
                        using (pm.At(new Vector3(0f, 0.5f, 0f)))
                        {
                            Ring(pm, _a.GlowCyan, 0.4f, 0.04f, 16);
                        }
                    }

                    using (pm.At(new Vector3(w * 0.3f, 0f, d * 0.25f)))
                    {
                        Antenna(pm, _a.Silver, _a.GlowCyan, 1.4f);
                    }

                    break;
            }
        }

        /// <summary>A small alien plant: spiral stem with three leaf discs (used on planters and beds).</summary>
        private static void SproutPlant(ProcMesh pm, Material leaf, float height, CampaignRandom random)
        {
            float yaw = random.Range(0f, 360f);
            pm.Cylinder(_a.Trunk, 0.05f, 0.03f, height, 5);
            for (int i = 0; i < 3; i++)
            {
                float y = height * (0.45f + 0.25f * i);
                using (pm.At(new Vector3(0f, y, 0f), new Vector3(18f, yaw + i * 120f, 0f)))
                {
                    using (pm.At(new Vector3(0.22f + 0.05f * i, 0f, 0f)))
                    {
                        pm.Cylinder(leaf, 0.2f - 0.03f * i, 0.2f - 0.03f * i, 0.03f, 6, false);
                    }
                }
            }
        }

        // =================================================================== NOVA RESIDENTIAL QUARTER

        /// <summary>Seven alien house types (capsule, dome, modular apartment, elevated pod, spiral roof, twin pod, villa)
        /// plus yard pieces (energy fence, pod shed, home energy cell, holo mailbox, garden drone).</summary>
        private static void Residential(Result r, CampaignRandom random)
        {
            Material[] shells = { _a.White, _a.Silver, _a.White, _a.AlloyLight, _a.Silver, _a.White, _a.Silver };
            Material[] accents = { _a.GlowCyan, _a.GlowMagenta, _a.GlowBlue, _a.GlowAmber, _a.GlowCyan, _a.GlowMagenta, _a.GlowBlue };

            r.Houses.Add(Model(r, "House_Capsule", CapsuleHouse(shells[0], accents[0])));
            r.Houses.Add(Model(r, "House_Dome", DomeHouse(shells[1], accents[1])));
            r.Houses.Add(Model(r, "House_Modular", ModularApartment(shells[2], accents[2])));
            r.Houses.Add(Model(r, "House_Elevated", ElevatedPod(shells[3], accents[3])));
            r.Houses.Add(Model(r, "House_Spiral", SpiralRoofHouse(shells[4], accents[4])));
            r.Houses.Add(Model(r, "House_TwinPod", TwinPod(shells[5], accents[5])));
            r.Houses.Add(Model(r, "House_Villa", LuxuryVilla(shells[6], accents[6])));
            // second colourways of the compact types, so a street never repeats the same silhouette + colour
            r.Houses.Add(Model(r, "House_Capsule2", CapsuleHouse(_a.AlloyLight, _a.GlowAmber)));
            r.Houses.Add(Model(r, "House_Dome2", DomeHouse(_a.White, _a.GlowBlue)));

            // ---- pod shed (2.3 x 2 m) for backyards
            var shed = new ProcMesh();
            Foundation(shed, 2.5f, 2.2f, 0.12f);
            using (shed.At(new Vector3(0f, 0.12f, 0f)))
            {
                shed.BevelBlock(_a.Silver, new Vector3(2.2f, 1.9f, 1.9f), 0.35f);
                using (shed.At(new Vector3(0f, 0.95f, 0.96f)))
                {
                    shed.Box(_a.Midnight, new Vector3(0.9f, 1.5f, 0.06f));
                    Seam(shed, _a.GlowCyan, 0.7f);
                }

                using (shed.At(new Vector3(0f, 1.9f, 0f)))
                {
                    Dome(shed, _a.Alloy, 0.5f, 0.3f, 10, 3);
                }
            }

            Model(r, "PodShed", shed);

            // ---- energy fence (3 m): two alloy posts, floating glow rail, low plinth strip
            var fence = new ProcMesh();
            using (fence.At(new Vector3(0f, 0.04f, 0f)))
            {
                fence.Box(_a.Alloy, new Vector3(3f, 0.08f, 0.16f));
            }

            foreach (float x in new[] { -1.4f, 1.4f })
            {
                using (fence.At(new Vector3(x, 0f, 0f)))
                {
                    fence.Cylinder(_a.Silver, 0.08f, 0.06f, 1.0f, 6);
                    using (fence.At(new Vector3(0f, 1.0f, 0f)))
                    {
                        fence.Sphere(_a.GlowCyan, 0.07f, 6, 4);
                    }
                }
            }

            using (fence.At(new Vector3(0f, 0.72f, 0f)))
            {
                fence.Box(_a.GlowCyan, new Vector3(2.8f, 0.03f, 0.03f));
            }

            using (fence.At(new Vector3(0f, 0.42f, 0f)))
            {
                fence.Box(_a.GlowCyan, new Vector3(2.8f, 0.03f, 0.03f));
            }

            Model(r, "EnergyFence", fence);

            // ---- home energy cell (absorbable): short cylinder with a glowing core window
            var cell = new ProcMesh();
            cell.Cylinder(_a.Alloy, 0.32f, 0.3f, 0.9f, 10);
            using (cell.At(new Vector3(0f, 0.45f, 0f)))
            {
                cell.Cylinder(_a.GlowBlue, 0.31f, 0.31f, 0.18f, 10);
            }

            using (cell.At(new Vector3(0f, 0.9f, 0f)))
            {
                cell.Cylinder(_a.Silver, 0.2f, 0.16f, 0.12f, 10);
            }

            Prop(r, "EnergyCell", cell);

            // ---- holo mailbox (absorbable): post + floating panel
            var mail = new ProcMesh();
            mail.Cylinder(_a.Silver, 0.06f, 0.05f, 0.9f, 6);
            using (mail.At(new Vector3(0f, 1.05f, 0f)))
            {
                HoloPanel(mail, _a.Alloy, _a.GlowCyan, 0.36f, 0.26f);
            }

            Prop(r, "HoloMailbox", mail);

            // ---- garden drone (absorbable): small disc body with a glowing eye, parked on three legs
            var drone = new ProcMesh();
            for (int i = 0; i < 3; i++)
            {
                using (drone.At(Vector3.zero, new Vector3(0f, i * 120f, 0f)))
                {
                    using (drone.At(new Vector3(0.22f, 0f, 0f), new Vector3(0f, 0f, -20f)))
                    {
                        drone.Cylinder(_a.Alloy, 0.03f, 0.03f, 0.3f, 5);
                    }
                }
            }

            using (drone.At(new Vector3(0f, 0.28f, 0f)))
            {
                Pod(drone, _a.Silver, 0.34f, 0.12f, 0.34f, 12, 6);
                using (drone.At(new Vector3(0f, 0.1f, 0f)))
                {
                    Dome(drone, _a.GlassCyan, 0.16f, 0.1f, 10, 3);
                }

                using (drone.At(new Vector3(0f, 0.02f, 0.3f)))
                {
                    drone.Sphere(_a.GlowMagenta, 0.05f, 6, 4);
                }
            }

            Prop(r, "GardenDrone", drone);
        }

        /// <summary>Horizontal capsule home on a plinth: porthole windows, glowing door arch, solar fin, energy waist ring.</summary>
        private static ProcMesh CapsuleHouse(Material shell, Material accent)
        {
            var pm = new ProcMesh();
            const float length = 6.2f, radius = 1.9f;
            Foundation(pm, 7f, 4.8f);
            using (pm.At(new Vector3(0f, 0.22f, 0f)))
            {
                pm.Box(_a.Alloy, new Vector3(4.6f, 0.5f, 2.6f)); // cradle
                using (pm.At(new Vector3(0f, 0.35f, 0f)))
                {
                    CapsuleX(pm, shell, radius, length, 18);
                    // dark glass waist band + glow seam
                    using (pm.At(new Vector3(0f, radius, 0f), new Vector3(0f, 0f, 90f)))
                    {
                        pm.Cylinder(_a.Midnight, radius + 0.03f, radius + 0.03f, 0.5f, 18);
                        pm.Cylinder(accent, radius + 0.05f, radius + 0.05f, 0.06f, 18);
                    }

                    // front portholes and door (the capsule's +Z flank is the street side)
                    foreach (float x in new[] { -1.9f, 1.9f })
                    {
                        using (pm.At(new Vector3(x, radius + 0.35f, radius - 0.02f)))
                        {
                            Porthole(pm, _a.Alloy, _a.GlassLit, 0.42f);
                        }
                    }

                    using (pm.At(new Vector3(0f, -0.35f, radius - 0.55f)))
                    {
                        GlowDoor(pm, _a.Alloy, accent, 1.2f, 2.2f);
                    }

                    // rear portholes
                    foreach (float x in new[] { -1.6f, 0f, 1.6f })
                    {
                        using (pm.At(new Vector3(x, radius + 0.4f, -radius + 0.02f), new Vector3(0f, 180f, 0f)))
                        {
                            Porthole(pm, _a.Alloy, _a.GlassLit, 0.36f);
                        }
                    }

                    // solar fin strip along the crown + antenna
                    using (pm.At(new Vector3(0f, radius * 2f - 0.05f, 0f)))
                    {
                        pm.Box(_a.Midnight, new Vector3(length * 0.6f, 0.12f, 0.9f));
                        using (pm.At(new Vector3(0f, 0.08f, 0f)))
                        {
                            pm.Box(_a.GlowBlue, new Vector3(length * 0.56f, 0.02f, 0.06f));
                        }

                        using (pm.At(new Vector3(length * 0.32f, 0f, 0f)))
                        {
                            Antenna(pm, _a.Silver, accent, 1.0f);
                        }
                    }
                }
            }

            // entry steps
            using (pm.At(new Vector3(0f, 0.22f, 2.0f)))
            {
                pm.Box(_a.AlloyLight, new Vector3(1.8f, 0.2f, 0.9f));
                using (pm.At(new Vector3(0f, 0.12f, 0f)))
                {
                    pm.Box(accent, new Vector3(1.6f, 0.02f, 0.06f));
                }
            }

            return pm;
        }

        /// <summary>Dome family house: ring base, big dome, side sleeping pod, crown ring, arched glow door.</summary>
        private static ProcMesh DomeHouse(Material shell, Material accent)
        {
            var pm = new ProcMesh();
            Foundation(pm, 7.4f, 6.4f);
            using (pm.At(new Vector3(0f, 0.22f, 0f)))
            {
                pm.Cylinder(_a.Alloy, 3.1f, 3.0f, 0.9f, 24);
                using (pm.At(new Vector3(0f, 0.9f, 0f)))
                {
                    Dome(pm, shell, 3.0f, 3.1f, 24, 7);
                    using (pm.At(new Vector3(0f, 0.02f, 0f)))
                    {
                        Ring(pm, accent, 3.02f, 0.04f, 28);
                    }

                    using (pm.At(new Vector3(0f, 2.95f, 0f)))
                    {
                        pm.Cylinder(_a.Alloy, 0.7f, 0.5f, 0.3f, 12);
                        using (pm.At(new Vector3(0f, 0.3f, 0f)))
                        {
                            Ring(pm, accent, 0.55f, 0.05f, 16);
                            Dome(pm, _a.GlassCyan, 0.45f, 0.3f, 12, 3);
                        }
                    }

                    // porthole windows round the dome
                    for (int i = 0; i < 5; i++)
                    {
                        float a = -60f + i * 30f + 180f * 0f;
                        if (i == 2)
                        {
                            continue; // door
                        }

                        using (pm.At(Vector3.zero, new Vector3(0f, a, 0f)))
                        {
                            using (pm.At(new Vector3(0f, 1.2f, 2.72f), new Vector3(-22f, 0f, 0f)))
                            {
                                Porthole(pm, _a.Alloy, _a.GlassLit, 0.38f);
                            }
                        }
                    }

                    foreach (float a in new[] { 140f, 220f })
                    {
                        using (pm.At(Vector3.zero, new Vector3(0f, a, 0f)))
                        {
                            using (pm.At(new Vector3(0f, 1.3f, 2.7f), new Vector3(-24f, 0f, 0f)))
                            {
                                Porthole(pm, _a.Alloy, _a.GlassLit, 0.34f);
                            }
                        }
                    }
                }

                // entrance tunnel + door
                using (pm.At(new Vector3(0f, 0f, 2.6f)))
                {
                    using (pm.At(new Vector3(0f, 0f, 0.2f)))
                    {
                        pm.BevelBlock(shell, new Vector3(2.2f, 2.7f, 1.4f), 0.4f);
                    }

                    using (pm.At(new Vector3(0f, 0f, 0.9f)))
                    {
                        GlowDoor(pm, _a.Alloy, accent, 1.2f, 2.2f);
                    }
                }

                // side sleeping pod joined by a short neck
                using (pm.At(new Vector3(3.3f, 0f, -0.6f)))
                {
                    pm.Cylinder(_a.Alloy, 1.3f, 1.25f, 0.5f, 16);
                    using (pm.At(new Vector3(0f, 1.6f, 0f)))
                    {
                        Pod(pm, shell, 1.35f, 1.15f, 1.35f, 16, 8);
                        using (pm.At(new Vector3(0f, -0.1f, 1.32f)))
                        {
                            Porthole(pm, _a.Alloy, _a.GlassWarm, 0.3f);
                        }
                    }
                }

                using (pm.At(new Vector3(2.1f, 1.3f, -0.6f), new Vector3(0f, 0f, 90f)))
                {
                    pm.Cylinder(shell, 0.6f, 0.6f, 1.0f, 12);
                }
            }

            return pm;
        }

        /// <summary>Two-floor modular apartment: offset stacked modules, lit window bands, glow seams, balcony rail, roof tech.</summary>
        private static ProcMesh ModularApartment(Material shell, Material accent)
        {
            var pm = new ProcMesh();
            Foundation(pm, 7.2f, 6.2f);
            using (pm.At(new Vector3(0f, 0.22f, 0f)))
            {
                // ground module
                pm.BevelBlock(shell, new Vector3(6.4f, 3.1f, 5.2f), 0.35f);
                using (pm.At(new Vector3(0f, 1.7f, 2.6f)))
                {
                    WindowBand(pm, _a.Alloy, _a.GlassLit, 3.6f, 1.1f, 3);
                }

                using (pm.At(new Vector3(2.3f, 0f, 2.3f)))
                {
                    GlowDoor(pm, _a.Alloy, accent, 1.1f, 2.3f);
                }

                using (pm.At(new Vector3(0f, 3.1f, 0f)))
                {
                    Seam(pm, accent, 6.3f, 0.08f, 5.1f);
                }

                // upper module, shifted back and to the side, resting on two glow columns
                using (pm.At(new Vector3(-0.6f, 3.2f, -0.5f)))
                {
                    pm.BevelBlock(shell, new Vector3(5.6f, 2.9f, 4.6f), 0.35f);
                    foreach (float side in new[] { 1f, -1f })
                    {
                        using (pm.At(new Vector3(0f, 1.55f, side * 2.3f), new Vector3(0f, side > 0f ? 0f : 180f, 0f)))
                        {
                            WindowBand(pm, _a.Alloy, _a.GlassWarm, 3.2f, 1.0f, 4);
                        }
                    }

                    using (pm.At(new Vector3(-2.8f, 1.55f, 0f), new Vector3(0f, -90f, 0f)))
                    {
                        WindowBand(pm, _a.Alloy, _a.GlassLit, 2.6f, 1.0f, 3);
                    }

                    using (pm.At(new Vector3(0f, 2.9f, 0f)))
                    {
                        Seam(pm, accent, 5.5f, 0.08f, 4.5f);
                        pm.Extrude(_a.AlloyLight, ProcMesh.RoundedRect(4.4f, 3.4f, 0.5f, 3), 0.05f);
                        RoofTech(pm, 5.6f, 4.6f, 1);
                    }
                }

                // balcony on the ground module's roof (front right), glass rail
                using (pm.At(new Vector3(2.0f, 3.12f, 1.6f)))
                {
                    pm.Box(_a.AlloyLight, new Vector3(2.4f, 0.08f, 2.0f));
                    using (pm.At(new Vector3(0f, 0.5f, 0.95f)))
                    {
                        pm.Box(_a.GlassCyan, new Vector3(2.4f, 0.9f, 0.05f));
                        pm.Box(accent, new Vector3(2.4f, 0.03f, 0.08f));
                    }

                    using (pm.At(new Vector3(1.18f, 0.5f, 0f)))
                    {
                        pm.Box(_a.GlassCyan, new Vector3(0.05f, 0.9f, 2.0f));
                    }
                }
            }

            return pm;
        }

        /// <summary>Elevated pod residence: lens-shaped pod on three splayed stilts round a lit lift column.</summary>
        private static ProcMesh ElevatedPod(Material shell, Material accent)
        {
            var pm = new ProcMesh();
            Foundation(pm, 6.2f, 6.2f);
            using (pm.At(new Vector3(0f, 0.22f, 0f)))
            {
                // lift column with glowing door at the bottom
                pm.Cylinder(_a.Alloy, 0.7f, 0.6f, 4.2f, 12);
                using (pm.At(new Vector3(0f, 0f, 0.55f)))
                {
                    GlowDoor(pm, _a.Alloy, accent, 0.9f, 2.0f);
                }

                using (pm.At(new Vector3(0f, 0.5f, 0f)))
                {
                    pm.Box(accent, new Vector3(0.08f, 3.2f, 1.46f));
                }

                for (int i = 0; i < 3; i++)
                {
                    using (pm.At(Vector3.zero, new Vector3(0f, 60f + i * 120f, 0f)))
                    {
                        using (pm.At(new Vector3(2.4f, 0f, 0f), new Vector3(0f, 0f, 24f)))
                        {
                            pm.Cylinder(_a.Silver, 0.2f, 0.14f, 4.4f, 8);
                        }
                    }
                }

                using (pm.At(new Vector3(0f, 4.3f, 0f)))
                {
                    pm.Cylinder(_a.Alloy, 2.8f, 2.2f, 0.4f, 20); // underside
                    using (pm.At(new Vector3(0f, 0.4f, 0f)))
                    {
                        Pod(pm, shell, 3.0f, 1.5f, 3.0f, 22, 8);
                        using (pm.At(new Vector3(0f, 0.25f, 0f)))
                        {
                            pm.Cylinder(_a.Midnight, 2.9f, 2.9f, 0.45f, 22); // continuous window band
                            for (int i = 0; i < 8; i++)
                            {
                                using (pm.At(Vector3.zero, new Vector3(0f, i * 45f + 22.5f, 0f)))
                                {
                                    using (pm.At(new Vector3(0f, 0.22f, 2.88f)))
                                    {
                                        pm.Box(_a.GlassLit, new Vector3(1.4f, 0.4f, 0.06f));
                                    }
                                }
                            }
                        }

                        using (pm.At(new Vector3(0f, 1.45f, 0f)))
                        {
                            pm.Cylinder(_a.Alloy, 0.5f, 0.4f, 0.2f, 12);
                            using (pm.At(new Vector3(0f, 0.2f, 0f)))
                            {
                                Ring(pm, accent, 0.45f, 0.05f, 16);
                                Antenna(pm, _a.Silver, accent, 0.8f);
                            }
                        }
                    }

                    Ring(pm, accent, 2.6f, 0.05f, 28);
                }
            }

            return pm;
        }

        /// <summary>Spiral roof house: octagonal body with a twisted stack of roof slabs, glow edges on every slab.</summary>
        private static ProcMesh SpiralRoofHouse(Material shell, Material accent)
        {
            var pm = new ProcMesh();
            Foundation(pm, 7f, 7f);
            using (pm.At(new Vector3(0f, 0.22f, 0f)))
            {
                pm.NGon(shell, 3.1f, 3.0f, 8, 0.1f, 22.5f);
                for (int i = 0; i < 8; i++)
                {
                    if (i == 2)
                    {
                        continue;
                    }

                    using (pm.At(Vector3.zero, new Vector3(0f, i * 45f, 0f)))
                    {
                        using (pm.At(new Vector3(0f, 1.7f, 2.86f)))
                        {
                            pm.Box(_a.Alloy, new Vector3(1.5f, 0.9f, 0.1f));
                            using (pm.At(new Vector3(0f, 0f, 0.05f)))
                            {
                                pm.Box(i % 2 == 0 ? _a.GlassLit : _a.GlassWarm, new Vector3(1.3f, 0.7f, 0.04f));
                            }
                        }
                    }
                }

                using (pm.At(new Vector3(0f, 0f, 2.75f)))
                {
                    GlowDoor(pm, _a.Alloy, accent, 1.2f, 2.3f);
                }

                float y = 3.0f, radius = 3.4f;
                for (int i = 0; i < 6; i++)
                {
                    using (pm.At(new Vector3(0f, y, 0f)))
                    {
                        pm.NGon(i % 2 == 0 ? _a.Alloy : shell, radius, 0.28f, 8, 0f, 22.5f + i * 11f);
                        using (pm.At(new Vector3(0f, 0.28f, 0f)))
                        {
                            pm.NGon(accent, radius - 0.1f, 0.03f, 8, 0f, 22.5f + i * 11f);
                        }
                    }

                    y += 0.34f;
                    radius -= 0.46f;
                }

                using (pm.At(new Vector3(0f, y, 0f)))
                {
                    Dome(pm, _a.GlassCyan, 0.8f, 0.5f, 14, 4);
                    Antenna(pm, _a.Silver, accent, 1.3f);
                }
            }

            return pm;
        }

        /// <summary>Twin pod residence: two vertical capsules joined by a glass bridge, each with a glow ring.</summary>
        private static ProcMesh TwinPod(Material shell, Material accent)
        {
            var pm = new ProcMesh();
            Foundation(pm, 7.4f, 4.6f);
            using (pm.At(new Vector3(0f, 0.22f, 0f)))
            {
                foreach (float x in new[] { -2.1f, 2.1f })
                {
                    using (pm.At(new Vector3(x, 0f, 0f)))
                    {
                        pm.Cylinder(_a.Alloy, 1.6f, 1.5f, 0.4f, 16);
                        using (pm.At(new Vector3(0f, 0.3f, 0f)))
                        {
                            Capsule(pm, shell, 1.5f, 5.2f, 16, 5);
                            using (pm.At(new Vector3(0f, 2.6f, 0f)))
                            {
                                Ring(pm, accent, 1.53f, 0.05f, 20);
                            }

                            using (pm.At(new Vector3(0f, 3.6f, 1.45f)))
                            {
                                Porthole(pm, _a.Alloy, _a.GlassLit, 0.45f);
                            }

                            using (pm.At(new Vector3(0f, 1.9f, 1.47f)))
                            {
                                pm.Box(_a.Alloy, new Vector3(1.3f, 0.6f, 0.08f));
                                using (pm.At(new Vector3(0f, 0f, 0.05f)))
                                {
                                    pm.Box(_a.GlassWarm, new Vector3(1.1f, 0.4f, 0.04f));
                                }
                            }

                            using (pm.At(new Vector3(0f, 5.2f, 0f)))
                            {
                                Antenna(pm, _a.Silver, accent, 0.7f);
                            }
                        }
                    }
                }

                // bridge
                using (pm.At(new Vector3(0f, 3.3f, 0f)))
                {
                    pm.Box(_a.Alloy, new Vector3(1.8f, 1.3f, 1.6f));
                    using (pm.At(new Vector3(0f, 0f, 0.82f)))
                    {
                        pm.Box(_a.GlassLit, new Vector3(1.4f, 0.8f, 0.04f));
                    }

                    using (pm.At(new Vector3(0f, -0.66f, 0f)))
                    {
                        Seam(pm, accent, 1.8f, 0.05f, 1.6f);
                    }
                }

                // shared entrance pavilion between the pods
                using (pm.At(new Vector3(0f, 0f, 1.2f)))
                {
                    pm.BevelBlock(shell, new Vector3(1.9f, 2.6f, 1.6f), 0.3f);
                    using (pm.At(new Vector3(0f, 0f, 0.8f)))
                    {
                        GlowDoor(pm, _a.Alloy, accent, 1.1f, 2.2f);
                    }
                }
            }

            return pm;
        }

        /// <summary>Luxury villa: long low wing with a glass front, upper lounge pod, roof terrace with a glowing pool.</summary>
        private static ProcMesh LuxuryVilla(Material shell, Material accent)
        {
            var pm = new ProcMesh();
            Foundation(pm, 9.4f, 6.4f);
            using (pm.At(new Vector3(0f, 0.22f, 0f)))
            {
                pm.BevelBlock(shell, new Vector3(8.6f, 3.0f, 5.4f), 0.5f);
                using (pm.At(new Vector3(-1.2f, 1.55f, 2.7f)))
                {
                    WindowBand(pm, _a.Alloy, _a.GlassLit, 5.2f, 1.6f, 4);
                }

                using (pm.At(new Vector3(3.0f, 0f, 2.6f)))
                {
                    GlowDoor(pm, _a.Alloy, accent, 1.3f, 2.4f);
                }

                using (pm.At(new Vector3(0f, 3.0f, 0f)))
                {
                    Seam(pm, accent, 8.5f, 0.08f, 5.3f);
                }

                // roof terrace: pool + rail
                using (pm.At(new Vector3(2.2f, 3.0f, -0.4f)))
                {
                    FlatRing(pm, _a.Silver, 1.7f, 1.5f, 0.3f, 20);
                    using (pm.At(new Vector3(0f, 0.22f, 0f)))
                    {
                        Disc(pm, _a.Water, 1.5f, 0.04f, 20);
                    }
                }

                using (pm.At(new Vector3(1.5f, 3.4f, 2.68f)))
                {
                    pm.Box(_a.GlassCyan, new Vector3(5.4f, 0.8f, 0.05f));
                    using (pm.At(new Vector3(0f, 0.4f, 0f)))
                    {
                        pm.Box(accent, new Vector3(5.4f, 0.03f, 0.08f));
                    }
                }

                // upper lounge pod on the left
                using (pm.At(new Vector3(-2.6f, 3.0f, -0.6f)))
                {
                    pm.Cylinder(_a.Alloy, 1.9f, 1.6f, 0.4f, 18);
                    using (pm.At(new Vector3(0f, 0.4f, 0f)))
                    {
                        Pod(pm, shell, 2.2f, 1.3f, 2.2f, 20, 8);
                        using (pm.At(new Vector3(0f, 0.1f, 0f)))
                        {
                            pm.Cylinder(_a.Midnight, 2.14f, 2.14f, 0.4f, 20);
                            for (int i = 0; i < 6; i++)
                            {
                                using (pm.At(Vector3.zero, new Vector3(0f, -60f + i * 36f, 0f)))
                                {
                                    using (pm.At(new Vector3(0f, 0.2f, 2.12f)))
                                    {
                                        pm.Box(_a.GlassWarm, new Vector3(0.9f, 0.34f, 0.06f));
                                    }
                                }
                            }
                        }

                        using (pm.At(new Vector3(0f, 1.25f, 0f)))
                        {
                            Ring(pm, accent, 0.5f, 0.04f, 16);
                        }
                    }
                }

                // carport on the right with a parked hover car silhouette
                using (pm.At(new Vector3(3.6f, 0f, -0.9f)))
                {
                    foreach (float z in new[] { -1.6f, 1.6f })
                    {
                        using (pm.At(new Vector3(0f, 0f, z)))
                        {
                            pm.Cylinder(_a.Silver, 0.09f, 0.07f, 2.4f, 6);
                        }
                    }

                    using (pm.At(new Vector3(0f, 2.4f, 0f)))
                    {
                        pm.BevelBox(_a.Alloy, new Vector3(2.0f, 0.12f, 3.8f), 0.04f);
                        using (pm.At(new Vector3(0f, -0.08f, 0f)))
                        {
                            pm.Box(accent, new Vector3(0.06f, 0.02f, 3.4f));
                        }
                    }
                }
            }

            return pm;
        }

        // =================================================================== XENO MEDICAL RESEARCH CENTER

        /// <summary>The hospital (17 x 11 m, ~10 m): cylindrical core with a dome and ring, two curved wings with lit
        /// window bands, cyan energy pipes, cantilever entrance canopy, alien medical emblem, rooftop shuttle pad. Plus
        /// the medical props: hover shuttle, recovery capsule, scanner arch, bio tank, med bot, supply pods.</summary>
        private static void Medical(Result r, CampaignRandom random)
        {
            Material medWhite = _a.White, medBlue = _a.Blue;
            var h = new ProcMesh();
            Foundation(h, 18.4f, 12.4f, 0.3f);
            using (h.At(new Vector3(0f, 0.3f, 0f)))
            {
                // wings
                foreach (float x in new[] { -5.3f, 5.3f })
                {
                    using (h.At(new Vector3(x, 0f, -0.6f)))
                    {
                        h.BevelBlock(medWhite, new Vector3(7.2f, 6.2f, 8.4f), 0.9f);
                        for (int f = 0; f < 2; f++)
                        {
                            float y = 1.7f + f * 2.9f;
                            using (h.At(new Vector3(0f, y, 4.2f)))
                            {
                                WindowBand(h, medBlue, f == 0 ? _a.GlassLit : _a.GlassCyan, 5.4f, 1.1f, 4);
                            }

                            using (h.At(new Vector3(0f, y, -4.2f), new Vector3(0f, 180f, 0f)))
                            {
                                WindowBand(h, medBlue, _a.GlassLit, 5.4f, 1.1f, 4);
                            }

                            using (h.At(new Vector3(x < 0f ? -3.6f : 3.6f, y, 0f), new Vector3(0f, x < 0f ? -90f : 90f, 0f)))
                            {
                                WindowBand(h, medBlue, _a.GlassCyan, 6.0f, 1.1f, 5);
                            }
                        }

                        using (h.At(new Vector3(0f, 3.1f, 0f)))
                        {
                            Seam(h, _a.GlowCyan, 7.1f, 0.08f, 8.3f);
                        }

                        using (h.At(new Vector3(0f, 6.2f, 0f)))
                        {
                            Seam(h, _a.GlowCyan, 7.1f, 0.08f, 8.3f);
                        }
                    }
                }

                // cyan energy pipes along the wings' front, feeding the core
                using (h.At(new Vector3(0f, 2.55f, 3.75f)))
                {
                    Pipe(h, _a.Silver, _a.GlowCyan, 15.6f, 0.16f);
                }

                // core: cylinder + glass crown + dome + ring
                h.Cylinder(_a.Silver, 4.2f, 4.0f, 7.4f, 28);
                using (h.At(new Vector3(0f, 7.4f, 0f)))
                {
                    h.Cylinder(_a.Midnight, 4.0f, 3.8f, 0.9f, 28);
                    for (int i = 0; i < 12; i++)
                    {
                        using (h.At(Vector3.zero, new Vector3(0f, i * 30f, 0f)))
                        {
                            using (h.At(new Vector3(0f, 0.45f, 3.92f)))
                            {
                                h.Box(_a.GlassLit, new Vector3(1.4f, 0.6f, 0.08f));
                            }
                        }
                    }

                    using (h.At(new Vector3(0f, 0.9f, 0f)))
                    {
                        Dome(h, medWhite, 3.9f, 2.2f, 28, 7);
                        Ring(h, _a.GlowCyan, 3.95f, 0.07f, 32);
                        using (h.At(new Vector3(0f, 2.15f, 0f)))
                        {
                            h.Cylinder(_a.Alloy, 0.6f, 0.45f, 0.5f, 12);
                            using (h.At(new Vector3(0f, 0.5f, 0f)))
                            {
                                Antenna(h, _a.Silver, _a.GlowRed, 1.6f, 0.08f);
                            }
                        }
                    }
                }

                // window bands on the core (two floors)
                for (int f = 0; f < 2; f++)
                {
                    using (h.At(new Vector3(0f, 3.3f + f * 2.4f, 0f)))
                    {
                        h.Cylinder(_a.Midnight, 4.12f - f * 0.05f, 4.12f - f * 0.05f, 0.9f, 28);
                        for (int i = 0; i < 10; i++)
                        {
                            float a = 40f + i * 28f; // the front 320 degrees, leaving the back plain
                            using (h.At(Vector3.zero, new Vector3(0f, a + 180f, 0f)))
                            {
                                using (h.At(new Vector3(0f, 0.45f, 4.1f - f * 0.05f)))
                                {
                                    h.Box((i + f) % 3 == 0 ? _a.GlassWarm : _a.GlassLit, new Vector3(1.2f, 0.62f, 0.08f));
                                }
                            }
                        }
                    }
                }

                // emblem on the core front: white disc, glowing red four-point star + inner ring
                using (h.At(new Vector3(0f, 6.4f, 4.05f), new Vector3(90f, 0f, 0f)))
                {
                    h.Cylinder(medWhite, 1.25f, 1.25f, 0.14f, 20);
                }

                using (h.At(new Vector3(0f, 6.4f, 4.24f)))
                {
                    foreach (float rot in new[] { 0f, 90f })
                    {
                        using (h.At(Vector3.zero, new Vector3(0f, 0f, rot)))
                        {
                            h.Box(_a.GlowRed, new Vector3(1.7f, 0.34f, 0.08f));
                        }
                    }

                    using (h.At(Vector3.zero, new Vector3(90f, 0f, 0f)))
                    {
                        Ring(h, _a.GlowCyan, 0.95f, 0.04f, 24);
                    }
                }

                // entrance: cantilever canopy on two glow columns, sliding glass doors, red emergency band
                using (h.At(new Vector3(0f, 0f, 4.6f)))
                {
                    foreach (float x in new[] { -3.2f, 3.2f })
                    {
                        using (h.At(new Vector3(x, 0f, 1.8f)))
                        {
                            h.Cylinder(_a.Alloy, 0.26f, 0.22f, 3.6f, 10);
                            using (h.At(new Vector3(0f, 0.3f, 0f)))
                            {
                                h.Box(_a.GlowCyan, new Vector3(0.06f, 3.0f, 0.5f));
                            }
                        }
                    }

                    using (h.At(new Vector3(0f, 3.6f, 1.2f)))
                    {
                        h.BevelBox(medWhite, new Vector3(8.4f, 0.4f, 3.6f), 0.12f);
                        using (h.At(new Vector3(0f, -0.22f, 0f)))
                        {
                            h.Box(_a.GlowWhite, new Vector3(7.6f, 0.03f, 2.8f));
                        }

                        using (h.At(new Vector3(0f, 0.22f, 1.75f)))
                        {
                            h.Box(_a.GlowRed, new Vector3(8.0f, 0.3f, 0.1f));
                        }
                    }

                    using (h.At(new Vector3(0f, 1.3f, -0.42f)))
                    {
                        WindowBand(h, _a.Silver, _a.GlowWhite, 3.6f, 2.5f, 3, 0.14f);
                    }
                }

                // rooftop shuttle pad on the right wing: ring + landing lights + a parked shuttle silhouette
                using (h.At(new Vector3(5.3f, 6.2f, -0.6f)))
                {
                    Disc(h, _a.Pad, 3.0f, 0.1f, 24);
                    using (h.At(new Vector3(0f, 0.1f, 0f)))
                    {
                        FlatRing(h, _a.GlowAmber, 2.9f, 2.7f, 0.03f, 24);
                        FlatRing(h, _a.GlowRed, 1.2f, 1.0f, 0.03f, 20);
                        foreach (float rot in new[] { 0f, 90f })
                        {
                            using (h.At(Vector3.zero, new Vector3(0f, rot, 0f)))
                            {
                                h.Box(_a.GlowRed, new Vector3(0.9f, 0.03f, 0.18f));
                            }
                        }
                    }
                }

                // rooftop tech on the left wing: two bio tanks and a scanner dish
                using (h.At(new Vector3(-6.5f, 6.2f, -2.2f)))
                {
                    h.Cylinder(_a.Silver, 0.7f, 0.7f, 1.4f, 14);
                    using (h.At(new Vector3(0f, 0.5f, 0f)))
                    {
                        h.Cylinder(_a.GlowGreenSoft, 0.72f, 0.72f, 0.4f, 14);
                    }
                }

                using (h.At(new Vector3(-4.6f, 6.2f, -2.4f)))
                {
                    h.Cylinder(_a.Silver, 0.55f, 0.55f, 1.1f, 14);
                    using (h.At(new Vector3(0f, 0.4f, 0f)))
                    {
                        h.Cylinder(_a.GlowBlue, 0.57f, 0.57f, 0.3f, 14);
                    }
                }

                using (h.At(new Vector3(-5.6f, 6.2f, 1.6f)))
                {
                    h.Cylinder(_a.Alloy, 0.3f, 0.2f, 1.2f, 8);
                    using (h.At(new Vector3(0f, 1.2f, 0f), new Vector3(-50f, 0f, 0f)))
                    {
                        Dome(h, _a.Silver, 0.9f, 0.3f, 14, 4);
                    }
                }
            }

            Model(r, "XenoMedical", h);

            // ---- medical hover shuttle (absorbable, parked, along +X like the old ambulance)
            var s = new ProcMesh();
            using (s.At(new Vector3(0f, 0.5f, 0f)))
            {
                s.BevelBox(_a.White, new Vector3(4.2f, 1.4f, 1.9f), 0.35f);
                using (s.At(new Vector3(1.4f, 0.55f, 0f)))
                {
                    s.BevelBox(_a.GlassCyan, new Vector3(1.4f, 0.7f, 1.6f), 0.3f);
                }

                using (s.At(new Vector3(-0.6f, 0.2f, 0.96f)))
                {
                    s.Box(_a.GlowRed, new Vector3(0.9f, 0.28f, 0.04f));
                    s.Box(_a.GlowRed, new Vector3(0.28f, 0.9f, 0.04f));
                }

                using (s.At(new Vector3(-0.6f, 0.2f, -0.96f)))
                {
                    s.Box(_a.GlowRed, new Vector3(0.9f, 0.28f, 0.04f));
                    s.Box(_a.GlowRed, new Vector3(0.28f, 0.9f, 0.04f));
                }

                using (s.At(new Vector3(0f, -0.7f, 0f)))
                {
                    s.Box(_a.GlowCyan, new Vector3(3.6f, 0.03f, 0.2f));
                }

                using (s.At(new Vector3(-0.4f, 0.72f, 0f)))
                {
                    s.Box(_a.GlowBlue, new Vector3(0.6f, 0.12f, 0.4f));
                }

                foreach (float x in new[] { -1.4f, 1.4f })
                {
                    foreach (float z in new[] { -0.7f, 0.7f })
                    {
                        using (s.At(new Vector3(x, -0.55f, z)))
                        {
                            s.Cylinder(_a.Alloy, 0.42f, 0.36f, 0.22f, 12);
                            s.Cylinder(_a.GlowCyan, 0.3f, 0.3f, 0.04f, 12);
                        }
                    }
                }
            }

            Prop(r, "MedShuttle", s);

            // ---- recovery capsule (static, 2.4 m): tilted glass capsule on a base with a vitals panel
            var cap = new ProcMesh();
            cap.BevelBlock(_a.Alloy, new Vector3(1.2f, 0.4f, 2.4f), 0.1f);
            using (cap.At(new Vector3(0f, 0.4f, 0f), new Vector3(-70f, 0f, 0f)))
            {
                using (cap.At(new Vector3(0f, 0f, -0.1f)))
                {
                    Capsule(cap, _a.GlassLit, 0.45f, 2.2f, 14, 4);
                }
            }

            using (cap.At(new Vector3(0.7f, 0.9f, -0.6f)))
            {
                HoloPanel(cap, _a.Alloy, _a.GlowGreenSoft, 0.5f, 0.35f);
            }

            Model(r, "RecoveryCapsule", cap);

            // ---- scanner arch (static): ring gate with a sweeping glow bar
            var arch = new ProcMesh();
            using (arch.At(new Vector3(0f, 1.6f, 0f), new Vector3(90f, 0f, 0f)))
            {
                arch.Torus(_a.Silver, 1.4f, 0.14f, 28, 8);
                arch.Torus(_a.GlowBlue, 1.4f, 0.05f, 28, 6);
            }

            foreach (float x in new[] { -1.4f, 1.4f })
            {
                using (arch.At(new Vector3(x, 0f, 0f)))
                {
                    arch.Cylinder(_a.Alloy, 0.3f, 0.2f, 0.4f, 10);
                }
            }

            Model(r, "ScannerArch", arch);

            // ---- bio tank (absorbable): glass cylinder with glowing fluid on an alloy base
            var tank = new ProcMesh();
            tank.Cylinder(_a.Alloy, 0.42f, 0.4f, 0.25f, 12);
            using (tank.At(new Vector3(0f, 0.25f, 0f)))
            {
                tank.Cylinder(_a.GlassCyan, 0.36f, 0.36f, 1.1f, 12);
                tank.Cylinder(_a.GlowGreenSoft, 0.3f, 0.3f, 0.7f, 12);
                using (tank.At(new Vector3(0f, 1.1f, 0f)))
                {
                    tank.Cylinder(_a.Silver, 0.4f, 0.34f, 0.18f, 12);
                }
            }

            Prop(r, "BioTank", tank);

            // ---- med bot (absorbable): rounded body on a hover pad, cross on the chest, two arms
            var bot = new ProcMesh();
            using (bot.At(new Vector3(0f, 0.2f, 0f)))
            {
                Disc(bot, _a.Alloy, 0.32f, 0.12f, 12);
                bot.Cylinder(_a.GlowCyan, 0.26f, 0.26f, 0.03f, 12);
                using (bot.At(new Vector3(0f, 0.6f, 0f)))
                {
                    Pod(bot, _a.White, 0.32f, 0.44f, 0.3f, 12, 8);
                    using (bot.At(new Vector3(0f, 0.05f, 0.29f)))
                    {
                        bot.Box(_a.GlowRed, new Vector3(0.22f, 0.07f, 0.04f));
                        bot.Box(_a.GlowRed, new Vector3(0.07f, 0.22f, 0.04f));
                    }

                    using (bot.At(new Vector3(0f, 0.55f, 0f)))
                    {
                        bot.Sphere(_a.Silver, 0.2f, 10, 7);
                        using (bot.At(new Vector3(0f, 0.02f, 0.17f)))
                        {
                            bot.Box(_a.GlowBlue, new Vector3(0.22f, 0.06f, 0.04f));
                        }
                    }

                    foreach (float x in new[] { -0.36f, 0.36f })
                    {
                        using (bot.At(new Vector3(x, 0.05f, 0.1f), new Vector3(30f, 0f, x < 0f ? 25f : -25f)))
                        {
                            bot.Cylinder(_a.Alloy, 0.05f, 0.04f, 0.45f, 6);
                        }
                    }
                }
            }

            Prop(r, "MedBot", bot);

            // ---- supply pods (absorbable): hexagonal medical crate, oxygen cell pair
            var crate = new ProcMesh();
            HexPrism(crate, _a.White, 0.36f, 0.5f, 0.04f);
            using (crate.At(new Vector3(0f, 0.25f, 0.3f)))
            {
                crate.Box(_a.GlowRed, new Vector3(0.22f, 0.06f, 0.04f));
                crate.Box(_a.GlowRed, new Vector3(0.06f, 0.22f, 0.04f));
            }

            using (crate.At(new Vector3(0f, 0.5f, 0f)))
            {
                HexPrism(crate, _a.GlowCyan, 0.3f, 0.02f);
            }

            Prop(r, "MedPod", crate);

            var cells = new ProcMesh();
            foreach (float x in new[] { -0.17f, 0.17f })
            {
                using (cells.At(new Vector3(x, 0f, 0f)))
                {
                    Capsule(cells, _a.Silver, 0.14f, 0.8f, 10, 3);
                    using (cells.At(new Vector3(0f, 0.4f, 0f)))
                    {
                        Ring(cells, _a.GlowBlue, 0.15f, 0.02f, 12);
                    }
                }
            }

            using (cells.At(new Vector3(0f, 0.3f, 0f)))
            {
                cells.Box(_a.Alloy, new Vector3(0.44f, 0.08f, 0.2f));
            }

            Prop(r, "OxygenCells", cells);

            // ---- hover gurney (absorbable)
            var gurney = new ProcMesh();
            using (gurney.At(new Vector3(0f, 0.55f, 0f)))
            {
                gurney.BevelBox(_a.White, new Vector3(1.9f, 0.16f, 0.7f), 0.05f);
                using (gurney.At(new Vector3(0.7f, 0.14f, 0f), new Vector3(0f, 0f, 25f)))
                {
                    gurney.Box(_a.Silver, new Vector3(0.5f, 0.1f, 0.68f));
                }

                using (gurney.At(new Vector3(0f, -0.3f, 0f)))
                {
                    gurney.Box(_a.Alloy, new Vector3(1.2f, 0.4f, 0.3f));
                    using (gurney.At(new Vector3(0f, -0.21f, 0f)))
                    {
                        gurney.Box(_a.GlowCyan, new Vector3(1.0f, 0.02f, 0.2f));
                    }
                }
            }

            Prop(r, "HoverGurney", gurney);
        }
    }
}
