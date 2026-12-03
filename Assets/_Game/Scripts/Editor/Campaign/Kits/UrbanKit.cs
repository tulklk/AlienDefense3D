using System.Collections.Generic;
using AlienDefense.EditorTools.TowerModels;
using UnityEngine;
using static AlienDefense.EditorTools.Campaign.CampaignAssets;

namespace AlienDefense.EditorTools.Campaign
{
    /// <summary>Kit A - Urban (Level 04 Neon Quarantine, later Level 17). Procedural low-poly town: six building
    /// types with their own architecture (shopfront, townhouse, corner cafe, apartment block, arcade, food kiosk),
    /// skyline towers for the map edge, the UFO Advertising Signal Tower landmark, the quarantine spawn gate, street
    /// furniture and absorbable props. Front of every building = +Z, pivot = ground centre.</summary>
    public static partial class UrbanKit
    {
        public const string Kit = "Urban";

        public sealed class Result
        {
            public readonly List<GameObject> Shops = new List<GameObject>();
            public readonly List<GameObject> Houses = new List<GameObject>();
            public readonly List<GameObject> Apartments = new List<GameObject>();
            public readonly List<GameObject> Special = new List<GameObject>(); // cafe, arcade, kiosk
            public readonly List<GameObject> Skyline = new List<GameObject>();
            public readonly Dictionary<string, GameObject> Furniture = new Dictionary<string, GameObject>();
            public readonly Dictionary<string, GameObject> Props = new Dictionary<string, GameObject>();
            public readonly List<GameObject> Vehicles = new List<GameObject>(); // moving traffic (not absorbable), forward = +Z

            /// <summary>District landmarks and scenery (hospital, park, playground, farm, brand shops, houses...),
            /// see UrbanKit.Districts.cs. Absorbable district props go to <see cref="Props"/>.</summary>
            public readonly Dictionary<string, GameObject> District = new Dictionary<string, GameObject>();

            public GameObject SignalTower;
            public GameObject SpawnGate;
            public int Triangles;
        }

        // ------------------------------------------------------------------ palette

        private sealed class Palette
        {
            public Material[] Walls, Roofs, SkylineWalls;
            public Material Solar;
            public Material Brick, Concrete, Trim, DarkTrim, RoofSlate, RoofRed, Metal, DarkMetal, Glass, GlassLit, ShopGlow,
                Door, Asphalt, Rubber, Taxi, Leaf, Wood, Chrome, White, Black, Hazard, Red, Cream;

            public Material[] Neons; // pink, purple, cyan, amber
            public Material NeonWhite, SignBoard, Necro, NecroCore;
        }

        private static Palette _p;

        private static Palette BuildPalette()
        {
            var p = new Palette
            {
                // Polish pass: warmer, wider palette (the first pass read as one lilac mass at night).
                Walls = new[]
                {
                    Mat(Kit, "WallCream", Hex(0xF0E2C8), 0.2f),
                    Mat(Kit, "WallCoral", Hex(0xEE8A72), 0.2f),
                    Mat(Kit, "WallTeal", Hex(0x4FA3A5), 0.2f),
                    Mat(Kit, "WallSunflower", Hex(0xF2C14E), 0.2f),
                    Mat(Kit, "WallTerracotta", Hex(0xD46F4D), 0.2f),
                    Mat(Kit, "WallMint", Hex(0x9AD6BE), 0.2f),
                    Mat(Kit, "WallSky", Hex(0x7FB2E5), 0.2f),
                    Mat(Kit, "WallChalk", Hex(0xF3F0EA), 0.2f),
                    Mat(Kit, "WallLilac", Hex(0xA592CC), 0.2f),
                },
                Roofs = new[]
                {
                    Mat(Kit, "RoofSlate2", Hex(0x55607F), 0.3f),
                    Mat(Kit, "RoofTeal", Hex(0x3E7F80), 0.3f),
                    Mat(Kit, "RoofTerracotta", Hex(0xB8613F), 0.3f),
                    Mat(Kit, "RoofSand", Hex(0xC9B08A), 0.3f),
                    Mat(Kit, "RoofMint", Hex(0x6FAF97), 0.3f),
                },
                SkylineWalls = new[] { Mat(Kit, "SkylineNavy", Hex(0x34406B), 0.25f), Mat(Kit, "SkylineTeal", Hex(0x2E5E6E), 0.25f) },
                Solar = Mat(Kit, "SolarPanel", Hex(0x23365C), 0.85f, 0.4f),
                Brick = Mat(Kit, "Brick", Hex(0xA9574A), 0.15f),
                Concrete = Mat(Kit, "Concrete", Hex(0x9C9AA6), 0.15f),
                Trim = Mat(Kit, "TrimWhite", Hex(0xF2EFE8), 0.35f),
                DarkTrim = Mat(Kit, "TrimDark", Hex(0x2D3047), 0.35f),
                RoofSlate = Mat(Kit, "RoofSlate", Hex(0x46507A), 0.3f),
                RoofRed = Mat(Kit, "RoofRed", Hex(0xB2493C), 0.3f),
                Metal = Mat(Kit, "Metal", Hex(0x8D96A3), 0.55f, 0.6f),
                DarkMetal = Mat(Kit, "DarkMetal", Hex(0x3A3F4E), 0.5f, 0.6f),
                Glass = Mat(Kit, "GlassDark", Hex(0x22324F), 0.9f, 0.1f),
                GlassLit = Mat(Kit, "GlassLit", Hex(0xFFD98A), 0.6f, 0f, Hex(0xFFC857) * 1.25f),
                ShopGlow = Mat(Kit, "ShopGlow", Hex(0xFFF0C8), 0.6f, 0f, Hex(0xFFE2A0) * 1.6f),
                Door = Mat(Kit, "Door", Hex(0x5A3E4F), 0.3f),
                Asphalt = Mat(Kit, "Asphalt", Hex(0x3B3E52), 0.1f),
                Rubber = Mat(Kit, "Rubber", Hex(0x1E1F26), 0.2f),
                Taxi = Mat(Kit, "TaxiYellow", Hex(0xFFC21C), 0.55f, 0.15f),
                Leaf = Mat(Kit, "Leaf", Hex(0x3F7F5A), 0.15f),
                Wood = Mat(Kit, "Wood", Hex(0x9A6A45), 0.2f),
                Chrome = Mat(Kit, "Chrome", Hex(0xD5DCE6), 0.85f, 0.9f),
                White = Mat(Kit, "White", Hex(0xF4F4F7), 0.4f),
                Black = Mat(Kit, "Black", Hex(0x22232B), 0.35f),
                Hazard = Mat(Kit, "HazardYellow", Hex(0xFFC628), 0.35f),
                Red = Mat(Kit, "Red", Hex(0xD9374A), 0.35f),
                Cream = Mat(Kit, "Cream", Hex(0xFFF3D6), 0.3f),
                Neons = new[]
                {
                    Glow(Kit, "NeonPink", Hex(0xFF4FA3), 3.2f),
                    Glow(Kit, "NeonPurple", Hex(0x8A5CFF), 3.4f),
                    Glow(Kit, "NeonCyan", Hex(0x3FE0FF), 2.8f),
                    Glow(Kit, "NeonAmber", Hex(0xFFC857), 2.6f),
                },
                NeonWhite = Glow(Kit, "NeonWhite", Hex(0xFFF6FF), 2.2f),
                SignBoard = Mat(Kit, "SignBoard", Hex(0x1F2140), 0.4f),
                Necro = Glow(Kit, "NecroPurple", Hex(0xB14CFF), 4f),
                NecroCore = Glow(Kit, "NecroCore", Hex(0xD9A6FF), 5f),
            };
            return p;
        }

        // ------------------------------------------------------------------ entry

        public static Result Build(int seed)
        {
            _p = BuildPalette();
            var random = new CampaignRandom(seed);
            var result = new Result();

            for (int v = 0; v < 6; v++)
            {
                result.Shops.Add(Save("Shopfront_" + v, Usage.Static, Shopfront(v, random), result));
            }

            for (int v = 0; v < 4; v++)
            {
                result.Houses.Add(Save("Townhouse_" + v, Usage.Static, Townhouse(v, random), result));
            }

            for (int v = 0; v < 3; v++)
            {
                result.Apartments.Add(Save("Apartment_" + v, Usage.Static, Apartment(v, random), result));
            }

            result.Special.Add(Save("CornerCafe", Usage.Static, CornerCafe(random), result));
            result.Special.Add(Save("Arcade", Usage.Static, Arcade(random), result));
            result.Special.Add(Save("NoodleKiosk", Usage.Static, Kiosk(random), result));
            result.Special.Add(Save("Diner", Usage.Static, Diner(random), result));
            result.Special.Add(Save("NoodleHouse", Usage.Static, NoodleHouse(random), result));
            result.Apartments.Add(Save("GlassOffice_0", Usage.Static, GlassOffice(0, random), result));
            result.Apartments.Add(Save("GlassOffice_1", Usage.Static, GlassOffice(1, random), result));
            result.Apartments.Add(Save("KaraokeTower", Usage.Static, KaraokeTower(random), result));

            for (int v = 0; v < 5; v++)
            {
                result.Skyline.Add(Save("Skyline_" + v, Usage.Static, SkylineTower(v, random), result));
            }

            result.SignalTower = SignalTower(result);
            result.SpawnGate = Save("QuarantineGate", Usage.Static, QuarantineGate(), result);

            Furniture(result, random);
            result.Furniture["TreeSakura"] = Save("TreeSakura", Usage.Static, StreetTree(true, random), result);
            result.Furniture["TreeTeal"] = Save("TreeTeal", Usage.Static, StreetTree(false, random), result);
            result.Furniture["FlowerBed"] = Save("FlowerBed", Usage.Static, FlowerBed(random), result);
            Props(result, random);
            PolishProps(result, random);
            Traffic(result);
            Districts(result, random);
            return result;
        }

        private static GameObject Save(string name, Usage usage, ProcMesh pm, Result result)
        {
            result.Triangles += pm.TriangleCount;
            return SavePrefab(Kit, name, usage, pm);
        }

        // ------------------------------------------------------------------ buildings

        /// <summary>One-storey shop: plinth, cornice, parapet roof with AC units, lit display window with mullions,
        /// recessed door, striped awning, neon sign board, drain pipe.</summary>
        private static ProcMesh Shopfront(int v, CampaignRandom random)
        {
            var pm = new ProcMesh();
            float w = 6.2f + (v % 3) * 0.4f, d = 5.6f, h = 3.7f;
            Material wall = _p.Walls[v % _p.Walls.Length];
            Material neon = _p.Neons[v % _p.Neons.Length];
            Material stripe = v % 2 == 0 ? _p.Red : _p.Walls[(v + 3) % 6]; // awning stripes: red or a contrasting wall colour

            pm.BevelBlock(_p.Concrete, new Vector3(w + 0.3f, 0.25f, d + 0.3f), 0.06f);
            using (pm.At(new Vector3(0f, 0.25f, 0f)))
            {
                pm.BevelBlock(wall, new Vector3(w, h, d), 0.07f);
                using (pm.At(new Vector3(0f, h, 0f)))
                {
                    pm.BevelBlock(_p.Trim, new Vector3(w + 0.32f, 0.26f, d + 0.32f), 0.07f);
                    using (pm.At(new Vector3(0f, 0.26f, 0f)))
                    {
                        KitParts.Parapet(pm, wall, _p.Trim, _p.Roofs[v % _p.Roofs.Length], w + 0.1f, d + 0.1f, 0.45f);
                        RoofDressing(pm, w, d, v, random);
                        using (pm.At(new Vector3(-w * 0.22f, 0f, -d * 0.18f)))
                        {
                            KitParts.ACUnit(pm, _p.Metal, _p.DarkMetal);
                        }

                        using (pm.At(new Vector3(w * 0.25f, 0f, -d * 0.2f), new Vector3(0f, 90f, 0f)))
                        {
                            KitParts.ACUnit(pm, _p.Metal, _p.DarkMetal, 0.8f);
                        }

                        using (pm.At(new Vector3(w * 0.32f, 0f, d * 0.12f)))
                        {
                            pm.Cylinder(_p.DarkMetal, 0.12f, 0.12f, 0.9f, 8, false);
                            using (pm.At(new Vector3(0f, 0.9f, 0f)))
                            {
                                pm.Cylinder(_p.DarkMetal, 0.22f, 0.05f, 0.18f, 8, false);
                            }
                        }
                    }
                }

                // front: display window (left), door (right)
                float front = d * 0.5f;
                float ww = w * 0.52f;
                using (pm.At(new Vector3(-w * 0.18f, 1.45f, front)))
                {
                    KitParts.Window(pm, _p.DarkTrim, _p.ShopGlow, ww, 1.9f, 2, 0, false, 0.12f);
                }

                using (pm.At(new Vector3(-w * 0.18f, 0.32f, front + 0.08f)))
                {
                    pm.BevelBox(_p.Trim, new Vector3(ww + 0.2f, 0.42f, 0.16f), 0.04f); // stall riser below the window
                }

                using (pm.At(new Vector3(w * 0.3f, 0f, front)))
                {
                    KitParts.Door(pm, _p.DarkTrim, _p.Door, _p.ShopGlow, _p.Chrome, 1.05f, 2.35f);
                }

                using (pm.At(new Vector3(0f, 2.75f, front)))
                {
                    KitParts.Awning(pm, stripe, _p.Cream, w * 0.92f, 1.15f, 7);
                }

                using (pm.At(new Vector3(0f, 3.25f, front)))
                {
                    KitParts.NeonSign(pm, _p.SignBoard, neon, _p.NeonWhite, w * 0.72f, 0.62f, random);
                }

                using (pm.At(new Vector3(-w * 0.5f + 0.12f, 0f, front + 0.08f)))
                {
                    KitParts.DrainPipe(pm, _p.DarkMetal, h + 0.2f);
                }

                // side wall details: a small window and a wall AC unit
                using (pm.At(new Vector3(w * 0.5f, 2.1f, -d * 0.1f), new Vector3(0f, 90f, 0f)))
                {
                    KitParts.Window(pm, _p.Trim, random.Chance(0.5f) ? _p.GlassLit : _p.Glass, 1.1f, 1.0f, 1, 0);
                    using (pm.At(new Vector3(0f, -1.15f, 0.3f)))
                    {
                        KitParts.ACUnit(pm, _p.Metal, _p.DarkMetal, 0.7f);
                    }
                }
            }

            BackFacade(pm, w, d, 1, h, 0.25f, random);
            return pm;
        }

        /// <summary>Roof feature (the gameplay camera looks at roofs more than at walls). Origin = roof level centre;
        /// uses the front half (z &gt; 0) so it never collides with the AC units at the back. kind % 5: solar array,
        /// neon roof billboard, roof garden, satellite dish + antennas, glowing roof-edge letters.</summary>
        private static void RoofDressing(ProcMesh pm, float w, float d, int kind, CampaignRandom random)
        {
            Material neon = _p.Neons[(kind + 1) % _p.Neons.Length];
            switch (kind % 5)
            {
                case 0: // solar array, two tilted rows on frames
                    for (int row = 0; row < 2; row++)
                    {
                        for (int c = 0; c < 3; c++)
                        {
                            using (pm.At(new Vector3(-w * 0.3f + c * 1.15f, 0.35f, 0.4f + row * 1.0f), new Vector3(-25f, 0f, 0f)))
                            {
                                pm.BevelBox(_p.Solar, new Vector3(1.05f, 0.06f, 0.8f), 0.02f);
                                using (pm.At(new Vector3(0f, 0.04f, 0f)))
                                {
                                    pm.Box(_p.Chrome, new Vector3(1.0f, 0.01f, 0.03f));
                                }
                            }

                            using (pm.At(new Vector3(-w * 0.3f + c * 1.15f, 0.15f, 0.55f + row * 1.0f)))
                            {
                                pm.Box(_p.DarkMetal, new Vector3(0.06f, 0.3f, 0.06f));
                            }
                        }
                    }

                    break;
                case 1: // neon billboard on the front edge, facing the street
                    foreach (float x in new[] { -w * 0.25f, w * 0.15f })
                    {
                        using (pm.At(new Vector3(x, 0.6f, d * 0.5f - 0.6f)))
                        {
                            pm.Box(_p.DarkMetal, new Vector3(0.1f, 1.2f, 0.1f));
                        }
                    }

                    using (pm.At(new Vector3(-w * 0.05f, 1.55f, d * 0.5f - 0.6f)))
                    {
                        pm.BevelBox(_p.SignBoard, new Vector3(w * 0.62f, 1.25f, 0.16f), 0.05f);
                        using (pm.At(new Vector3(0f, 0f, 0.09f)))
                        {
                            pm.Box(neon, new Vector3(w * 0.56f, 1.05f, 0.03f));
                        }

                        using (pm.At(new Vector3(0f, 0f, 0.12f)))
                        {
                            pm.Box(_p.NeonWhite, new Vector3(w * 0.3f, 0.16f, 0.02f));
                            using (pm.At(new Vector3(0f, -0.28f, 0f)))
                            {
                                pm.Box(_p.Neons[3], new Vector3(w * 0.2f, 0.1f, 0.02f));
                            }
                        }

                        using (pm.At(new Vector3(0f, 0.68f, 0.25f)))
                        {
                            pm.Box(_p.DarkMetal, new Vector3(w * 0.62f, 0.06f, 0.5f)); // light bar
                        }
                    }

                    break;
                case 2: // roof garden: deck, two planters, parasol, string of bulbs
                    using (pm.At(new Vector3(-w * 0.1f, 0.02f, d * 0.18f)))
                    {
                        pm.Box(_p.Wood, new Vector3(w * 0.62f, 0.05f, d * 0.4f));
                        foreach (float x in new[] { -w * 0.22f, w * 0.22f })
                        {
                            using (pm.At(new Vector3(x, 0.03f, d * 0.12f)))
                            {
                                pm.BevelBlock(_p.Wood, new Vector3(1.0f, 0.4f, 0.5f), 0.03f);
                                using (pm.At(new Vector3(0f, 0.35f, 0f)))
                                {
                                    KitParts.Bush(pm, _p.Leaf, 0.75f, random);
                                }
                            }
                        }

                        pm.Cylinder(_p.White, 0.03f, 0.03f, 1.7f, 6, false);
                        using (pm.At(new Vector3(0f, 1.6f, 0f)))
                        {
                            pm.Cylinder(_p.Neons[0], 0.9f, 0.05f, 0.3f, 8, false, false, false);
                        }
                    }

                    break;
                case 3: // satellite dish + antenna cluster
                    using (pm.At(new Vector3(-w * 0.18f, 0f, d * 0.2f)))
                    {
                        pm.Cylinder(_p.DarkMetal, 0.08f, 0.08f, 0.7f, 6, false);
                        using (pm.At(new Vector3(0f, 0.95f, 0f), new Vector3(-35f, 30f, 0f)))
                        {
                            pm.Lathe(_p.White, new[] { new Vector2(0f, 0f), new Vector2(0.35f, 0.06f), new Vector2(0.6f, 0.2f), new Vector2(0.62f, 0.24f) }, 12, null, false);
                            pm.Cylinder(_p.DarkMetal, 0.02f, 0.02f, 0.5f, 4, false);
                            using (pm.At(new Vector3(0f, 0.5f, 0f)))
                            {
                                pm.Sphere(_p.Neons[2], 0.05f, 5, 3);
                            }
                        }
                    }

                    for (int i = 0; i < 3; i++)
                    {
                        using (pm.At(new Vector3(w * 0.05f + i * 0.45f, 0f, d * 0.3f)))
                        {
                            pm.Cylinder(_p.DarkMetal, 0.03f, 0.02f, 1.2f + i * 0.4f, 4, false);
                            using (pm.At(new Vector3(0f, 1.2f + i * 0.4f, 0f)))
                            {
                                pm.Sphere(_p.Red, 0.05f, 5, 3);
                            }
                        }
                    }

                    break;
                default: // glowing letters standing on the front parapet
                {
                    float x = -w * 0.38f;
                    while (x < w * 0.3f)
                    {
                        float lw = random.Range(0.25f, 0.45f), lh = random.Range(0.55f, 0.85f);
                        using (pm.At(new Vector3(x + lw * 0.5f, 0.45f + lh * 0.5f, d * 0.5f - 0.15f)))
                        {
                            pm.BevelBox(neon, new Vector3(lw, lh, 0.12f), 0.03f);
                        }

                        x += lw + 0.12f;
                    }

                    break;
                }
            }
        }

        /// <summary>Back wall (-Z) detail so blocks seen from behind are not blank: a row of windows per floor
        /// (some lit), a back door with a light, an AC unit and a drain pipe.</summary>
        private static void BackFacade(ProcMesh pm, float w, float d, int floors, float floorHeight, float baseY, CampaignRandom random)
        {
            using (pm.At(new Vector3(0f, baseY, -d * 0.5f), new Vector3(0f, 180f, 0f)))
            {
                int columns = w > 7f ? 3 : 2;
                for (int f = 0; f < floors; f++)
                {
                    for (int c = 0; c < columns; c++)
                    {
                        if (f == 0 && c == 0)
                        {
                            continue; // the door goes here
                        }

                        float x = -w * 0.5f + w * (c + 0.5f) / columns;
                        using (pm.At(new Vector3(x, floorHeight * (f + 0.58f), 0f)))
                        {
                            KitParts.Window(pm, _p.Trim, random.Chance(0.4f) ? _p.GlassLit : _p.Glass, 1.0f, 1.1f, 1, 0);
                        }
                    }
                }

                using (pm.At(new Vector3(-w * 0.5f + w * 0.5f / columns, 0f, 0f)))
                {
                    KitParts.Door(pm, _p.DarkTrim, _p.DarkMetal, _p.Glass, _p.Chrome, 0.95f, 2.1f);
                    using (pm.At(new Vector3(0f, 2.55f, 0.18f)))
                    {
                        pm.Box(_p.Neons[3], new Vector3(0.28f, 0.1f, 0.12f)); // door lamp
                    }
                }

                using (pm.At(new Vector3(w * 0.3f, floorHeight * 0.18f, 0.3f)))
                {
                    KitParts.ACUnit(pm, _p.Metal, _p.DarkMetal, 0.75f);
                }

                using (pm.At(new Vector3(w * 0.5f - 0.15f, 0f, 0.08f)))
                {
                    KitParts.DrainPipe(pm, _p.DarkMetal, floorHeight * floors);
                }
            }
        }

        /// <summary>Two storeys: shop with ribbed roller shutter, trim band, two framed upper windows with flower boxes,
        /// small balcony, gable roof with chimney.</summary>
        private static ProcMesh Townhouse(int v, CampaignRandom random)
        {
            var pm = new ProcMesh();
            float w = 6f, d = 6.8f, h1 = 3.4f, h2 = 3.0f;
            Material wall = _p.Walls[(v + 2) % _p.Walls.Length];
            Material roof = v % 3 == 0 ? _p.RoofRed : _p.Roofs[(v + 1) % _p.Roofs.Length];
            Material neon = _p.Neons[(v + 2) % _p.Neons.Length];

            pm.BevelBlock(_p.Concrete, new Vector3(w + 0.3f, 0.22f, d + 0.3f), 0.05f);
            using (pm.At(new Vector3(0f, 0.22f, 0f)))
            {
                pm.BevelBlock(v % 2 == 0 ? _p.Brick : wall, new Vector3(w, h1, d), 0.07f);
                using (pm.At(new Vector3(0f, h1, 0f)))
                {
                    pm.BevelBlock(_p.Trim, new Vector3(w + 0.22f, 0.2f, d + 0.22f), 0.05f);
                    using (pm.At(new Vector3(0f, 0.2f, 0f)))
                    {
                        pm.BevelBlock(wall, new Vector3(w - 0.1f, h2, d - 0.1f), 0.07f);
                        using (pm.At(new Vector3(0f, h2, 0f)))
                        {
                            pm.BevelBlock(_p.Trim, new Vector3(w + 0.16f, 0.16f, d + 0.16f), 0.04f);
                            using (pm.At(new Vector3(0f, 0.16f, 0f), new Vector3(0f, 90f, 0f)))
                            {
                                pm.GableRoof(roof, wall, new Vector3(d + 0.7f, 1.9f, w + 0.7f));
                            }

                            using (pm.At(new Vector3(w * 0.28f, 0.4f, -d * 0.2f)))
                            {
                                pm.BevelBlock(_p.Brick, new Vector3(0.6f, 1.9f, 0.6f), 0.05f);
                                using (pm.At(new Vector3(0f, 1.9f, 0f)))
                                {
                                    pm.BevelBlock(_p.DarkTrim, new Vector3(0.75f, 0.14f, 0.75f), 0.03f);
                                }
                            }
                        }

                        // upper windows + flower boxes + balcony
                        float front = (d - 0.1f) * 0.5f;
                        foreach (float x in new[] { -w * 0.27f, w * 0.27f })
                        {
                            using (pm.At(new Vector3(x, h2 * 0.55f, front)))
                            {
                                KitParts.Window(pm, _p.Trim, random.Chance(0.55f) ? _p.GlassLit : _p.Glass, 1.15f, 1.45f, 1, 1);
                                using (pm.At(new Vector3(0f, -0.95f, 0.22f)))
                                {
                                    pm.BevelBox(_p.Wood, new Vector3(1.1f, 0.22f, 0.3f), 0.03f);
                                    for (int i = 0; i < 3; i++)
                                    {
                                        using (pm.At(new Vector3(-0.35f + i * 0.35f, 0.18f, 0f)))
                                        {
                                            pm.Sphere(i == 1 ? _p.Neons[0] : _p.Leaf, 0.16f, 6, 4);
                                        }
                                    }
                                }
                            }
                        }

                        if (v % 2 == 1)
                        {
                            using (pm.At(new Vector3(0f, 0.05f, front + 0.45f)))
                            {
                                pm.BevelBlock(_p.Concrete, new Vector3(1.6f, 0.14f, 0.9f), 0.04f);
                                using (pm.At(new Vector3(0f, 0.14f, 0.42f)))
                                {
                                    KitParts.Railing(pm, _p.DarkTrim, 1.55f, 0.85f);
                                }
                            }
                        }
                    }
                }

                // ground floor: roller shutter shop + side door + small sign
                float f = d * 0.5f;
                using (pm.At(new Vector3(-w * 0.12f, 1.25f, f + 0.01f)))
                {
                    pm.Box(_p.Metal, new Vector3(w * 0.56f, 2.3f, 0.06f));
                    for (int i = 0; i < 9; i++)
                    {
                        using (pm.At(new Vector3(0f, -1.05f + i * 0.26f, 0.04f)))
                        {
                            pm.Box(_p.DarkMetal, new Vector3(w * 0.56f, 0.05f, 0.04f));
                        }
                    }

                    using (pm.At(new Vector3(0f, 1.3f, 0.08f)))
                    {
                        pm.BevelBox(_p.DarkTrim, new Vector3(w * 0.64f, 0.32f, 0.22f), 0.05f); // shutter box
                    }
                }

                using (pm.At(new Vector3(w * 0.33f, 0f, f)))
                {
                    KitParts.Door(pm, _p.Trim, _p.Door, _p.GlassLit, _p.Chrome, 0.95f, 2.2f);
                }

                using (pm.At(new Vector3(-w * 0.5f, h1 - 0.2f, f - 0.6f), new Vector3(0f, -90f, 0f)))
                {
                    KitParts.BladeSign(pm, _p.DarkMetal, neon, _p.SignBoard, 1.6f, 0.6f);
                }
            }

            BackFacade(pm, w, d, 2, h1, 0.22f, random);
            return pm;
        }

        /// <summary>Three-storey apartment block: floor bands, window grid (some lit), wall AC units, entrance canopy,
        /// rooftop stair hut, water tank and antenna, a tall neon blade sign on the corner.</summary>
        private static ProcMesh Apartment(int v, CampaignRandom random)
        {
            var pm = new ProcMesh();
            float w = 7.6f, d = 7.4f, floor = 3f;
            int floors = 3 + (v == 2 ? 1 : 0);
            Material wall = _p.Walls[(v * 2 + 1) % _p.Walls.Length];
            Material neon = _p.Neons[(v + 1) % _p.Neons.Length];

            pm.BevelBlock(_p.Concrete, new Vector3(w + 0.4f, 0.3f, d + 0.4f), 0.06f);
            float y = 0.3f;
            for (int f = 0; f < floors; f++)
            {
                using (pm.At(new Vector3(0f, y, 0f)))
                {
                    pm.BevelBlock(f == 0 ? _p.Concrete : wall, new Vector3(w, floor, d), 0.06f);
                    float front = d * 0.5f;
                    int columns = 3;
                    for (int c = 0; c < columns; c++)
                    {
                        float x = -w * 0.5f + w * (c + 0.5f) / columns;
                        if (f == 0 && c == 1)
                        {
                            using (pm.At(new Vector3(x, 0f, front)))
                            {
                                KitParts.Door(pm, _p.DarkTrim, _p.Glass, _p.ShopGlow, _p.Chrome, 1.5f, 2.3f);
                                using (pm.At(new Vector3(0f, 2.55f, 0.55f)))
                                {
                                    pm.BevelBox(_p.DarkTrim, new Vector3(2.4f, 0.14f, 1.2f), 0.04f); // entrance canopy
                                    using (pm.At(new Vector3(0f, -0.09f, 0.45f)))
                                    {
                                        pm.Box(neon, new Vector3(2.2f, 0.04f, 0.06f));
                                    }
                                }
                            }

                            continue;
                        }

                        using (pm.At(new Vector3(x, floor * 0.55f, front)))
                        {
                            bool lit = random.Chance(f == 0 ? 0.7f : 0.45f);
                            KitParts.Window(pm, _p.Trim, lit ? _p.GlassLit : _p.Glass, 1.5f, 1.55f, 1, 1);
                            if (f > 0 && random.Chance(0.4f))
                            {
                                using (pm.At(new Vector3(0.45f, -1.25f, 0.3f)))
                                {
                                    KitParts.ACUnit(pm, _p.White, _p.DarkMetal, 0.6f);
                                }
                            }
                        }
                    }

                    // side windows
                    foreach (float s in new[] { -1f, 1f })
                    {
                        using (pm.At(new Vector3(s * w * 0.5f, floor * 0.55f, 0f), new Vector3(0f, s * 90f, 0f)))
                        {
                            KitParts.Window(pm, _p.Trim, random.Chance(0.4f) ? _p.GlassLit : _p.Glass, 1.3f, 1.4f, 1, 0);
                        }
                    }
                }

                y += floor;
                using (pm.At(new Vector3(0f, y, 0f)))
                {
                    pm.BevelBlock(_p.Trim, new Vector3(w + 0.26f, 0.18f, d + 0.26f), 0.05f);
                }

                y += 0.18f;
            }

            using (pm.At(new Vector3(0f, y, 0f)))
            {
                KitParts.Parapet(pm, wall, _p.Trim, _p.Roofs[(v + 2) % _p.Roofs.Length], w + 0.1f, d + 0.1f, 0.55f);
                using (pm.At(new Vector3(-w * 0.22f, 0f, -d * 0.18f)))
                {
                    pm.BevelBlock(_p.Concrete, new Vector3(2f, 2.1f, 1.8f), 0.06f); // stair hut
                    using (pm.At(new Vector3(0f, 0f, 0.9f)))
                    {
                        KitParts.Door(pm, _p.DarkTrim, _p.Door, _p.Glass, _p.Chrome, 0.8f, 1.8f);
                    }
                }

                using (pm.At(new Vector3(w * 0.22f, 0f, -d * 0.15f)))
                {
                    KitParts.WaterTank(pm, _p.Metal, _p.DarkMetal, 0.75f, 1.2f);
                }

                using (pm.At(new Vector3(w * 0.3f, 0f, d * 0.25f)))
                {
                    pm.Cylinder(_p.DarkMetal, 0.05f, 0.03f, 3.2f, 6, false);
                    using (pm.At(new Vector3(0f, 3.2f, 0f)))
                    {
                        pm.Sphere(_p.Neons[0], 0.1f, 6, 4);
                    }
                }
            }

            using (pm.At(new Vector3(w * 0.5f, y - 0.4f, d * 0.5f - 0.3f), new Vector3(0f, 90f, 0f)))
            {
                KitParts.BladeSign(pm, _p.DarkMetal, neon, _p.SignBoard, floor * (floors - 1) * 0.85f, 0.8f);
            }

            BackFacade(pm, w, d, floors, floor + 0.18f, 0.3f, random);
            return pm;
        }

        /// <summary>Two-storey cafe with a round corner turret, dome cap and neon ring, wrap-around awning.</summary>
        private static ProcMesh CornerCafe(CampaignRandom random)
        {
            var pm = new ProcMesh();
            float w = 7f, d = 6.5f, h = 6.4f;
            Material wall = _p.Walls[0];
            pm.BevelBlock(_p.Concrete, new Vector3(w + 0.3f, 0.25f, d + 0.3f), 0.06f);
            using (pm.At(new Vector3(0f, 0.25f, 0f)))
            {
                pm.BevelBlock(wall, new Vector3(w, h, d), 0.08f);
                using (pm.At(new Vector3(0f, h, 0f)))
                {
                    pm.BevelBlock(_p.Trim, new Vector3(w + 0.3f, 0.24f, d + 0.3f), 0.06f);
                    using (pm.At(new Vector3(0f, 0.24f, 0f)))
                    {
                        KitParts.Parapet(pm, wall, _p.Trim, _p.Roofs[1], w, d, 0.45f);
                        RoofDressing(pm, w, d, 2, random);
                    }
                }

                // turret on the front-left corner
                using (pm.At(new Vector3(-w * 0.5f, 0f, d * 0.5f)))
                {
                    pm.Cylinder(_p.Walls[3], 1.5f, 1.5f, h + 1.2f, 12, false);
                    using (pm.At(new Vector3(0f, h + 1.2f, 0f)))
                    {
                        pm.Cylinder(_p.Trim, 1.7f, 1.7f, 0.22f, 12, false);
                        pm.Lathe(_p.RoofSlate, new[] { new Vector2(1.6f, 0.22f), new Vector2(1.45f, 0.8f), new Vector2(0.9f, 1.4f), new Vector2(0.25f, 1.75f), new Vector2(0f, 1.85f) }, 12, null, false);
                        using (pm.At(new Vector3(0f, 1.85f, 0f)))
                        {
                            pm.Cylinder(_p.Chrome, 0.05f, 0.02f, 0.8f, 6, false);
                        }

                        using (pm.At(new Vector3(0f, -0.35f, 0f)))
                        {
                            pm.Torus(_p.Neons[2], 1.56f, 0.06f, 24, 4);
                        }
                    }

                    for (int i = 0; i < 4; i++)
                    {
                        float a = (200f + i * 50f) * Mathf.Deg2Rad;
                        using (pm.At(new Vector3(Mathf.Cos(a) * 1.5f, h * 0.68f, Mathf.Sin(a) * -1.5f), new Vector3(0f, 90f - (200f + i * 50f), 0f)))
                        {
                            KitParts.Window(pm, _p.Trim, i % 2 == 0 ? _p.GlassLit : _p.Glass, 0.7f, 1.3f, 0, 1, false);
                        }
                    }
                }

                float front = d * 0.5f;
                using (pm.At(new Vector3(w * 0.12f, 1.4f, front)))
                {
                    KitParts.Window(pm, _p.DarkTrim, _p.ShopGlow, w * 0.55f, 1.9f, 3, 0, false);
                }

                using (pm.At(new Vector3(w * 0.38f, 0f, front)))
                {
                    KitParts.Door(pm, _p.DarkTrim, _p.Door, _p.ShopGlow, _p.Chrome);
                }

                using (pm.At(new Vector3(w * 0.12f, 2.8f, front)))
                {
                    KitParts.Awning(pm, _p.Red, _p.White, w * 0.72f, 1.3f, 9);
                }

                for (int i = 0; i < 3; i++)
                {
                    using (pm.At(new Vector3(-w * 0.1f + i * 1.9f, h * 0.7f, front)))
                    {
                        KitParts.Window(pm, _p.Trim, i == 1 ? _p.GlassLit : _p.Glass, 1.1f, 1.4f, 1, 1);
                    }
                }

                using (pm.At(new Vector3(w * 0.12f, 3.3f, front)))
                {
                    KitParts.NeonSign(pm, _p.SignBoard, _p.Neons[3], _p.Neons[0], w * 0.5f, 0.55f, random);
                }
            }

            return pm;
        }

        /// <summary>Arcade hall: tall single storey with a glowing arched entrance, marquee bulbs and a roof billboard.</summary>
        private static ProcMesh Arcade(CampaignRandom random)
        {
            var pm = new ProcMesh();
            float w = 7.6f, d = 6.6f, h = 4.8f;
            pm.BevelBlock(_p.Concrete, new Vector3(w + 0.3f, 0.25f, d + 0.3f), 0.06f);
            using (pm.At(new Vector3(0f, 0.25f, 0f)))
            {
                pm.BevelBlock(_p.Walls[8], new Vector3(w, h, d), 0.08f);
                using (pm.At(new Vector3(0f, h, 0f)))
                {
                    KitParts.Parapet(pm, _p.Walls[8], _p.DarkTrim, _p.Roofs[0], w, d, 0.5f);
                    using (pm.At(new Vector3(0f, 0.5f, -d * 0.25f)))
                    {
                        foreach (float s in new[] { -1f, 1f })
                        {
                            using (pm.At(new Vector3(s * 2f, 0.9f, 0f)))
                            {
                                pm.Box(_p.DarkMetal, new Vector3(0.14f, 1.8f, 0.14f));
                            }
                        }

                        using (pm.At(new Vector3(0f, 2.1f, 0f)))
                        {
                            pm.BevelBox(_p.SignBoard, new Vector3(5.2f, 1.6f, 0.22f), 0.05f);
                            using (pm.At(new Vector3(0f, 0f, 0.13f)))
                            {
                                pm.Box(_p.Neons[1], new Vector3(4.8f, 1.2f, 0.04f));
                            }

                            using (pm.At(new Vector3(0f, 0f, 0.16f)))
                            {
                                pm.Torus(_p.Neons[3], 0.42f, 0.06f, 16, 4);
                            }
                        }
                    }
                }

                float front = d * 0.5f;
                using (pm.At(new Vector3(0f, 2.15f, front + 0.12f)))
                {
                    pm.Arch(_p.Neons[0], 1.75f, 2.05f, 0.24f, 12, 2.0f);
                    using (pm.At(new Vector3(0f, -0.3f, -0.1f)))
                    {
                        pm.Box(_p.Glass, new Vector3(3.4f, 4.0f, 0.05f));
                    }
                }

                using (pm.At(new Vector3(0f, 0f, front)))
                {
                    KitParts.Door(pm, _p.DarkTrim, _p.ShopGlow, _p.ShopGlow, _p.Chrome, 1.6f, 2.4f);
                }

                // marquee bulbs around the top edge
                for (int i = 0; i < 14; i++)
                {
                    float x = -w * 0.46f + w * 0.92f * i / 13f;
                    using (pm.At(new Vector3(x, h - 0.25f, front + 0.08f)))
                    {
                        pm.Sphere(i % 2 == 0 ? _p.NeonWhite : _p.Neons[3], 0.1f, 6, 4);
                    }
                }

                foreach (float s in new[] { -1f, 1f })
                {
                    using (pm.At(new Vector3(s * (w * 0.5f - 0.3f), 0f, front + 0.12f)))
                    {
                        pm.BevelBlock(_p.DarkTrim, new Vector3(0.5f, h, 0.3f), 0.05f);
                        using (pm.At(new Vector3(0f, 0.6f, 0.16f)))
                        {
                            pm.Box(_p.Neons[2], new Vector3(0.08f, h - 1.2f, 0.04f));
                        }
                    }
                }
            }

            return pm;
        }

        /// <summary>Street food kiosk: counter, striped canopy roof, hanging lanterns, menu board.</summary>
        private static ProcMesh Kiosk(CampaignRandom random)
        {
            var pm = new ProcMesh();
            float w = 3.4f, d = 2.6f;
            pm.BevelBlock(_p.Wood, new Vector3(w, 1.1f, d), 0.06f);
            using (pm.At(new Vector3(0f, 1.1f, 0f)))
            {
                pm.BevelBlock(_p.Cream, new Vector3(w + 0.2f, 0.1f, d + 0.2f), 0.03f);
                foreach (var (x, z) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) })
                {
                    using (pm.At(new Vector3(x * (w * 0.5f - 0.1f), 0.95f, z * (d * 0.5f - 0.1f))))
                    {
                        pm.Box(_p.Wood, new Vector3(0.1f, 1.9f, 0.1f));
                    }
                }

                using (pm.At(new Vector3(0f, 1.9f, 0f)))
                {
                    pm.GableRoof(_p.Red, _p.Cream, new Vector3(w + 0.6f, 0.8f, d + 0.8f), 0.08f);
                }

                for (int i = 0; i < 3; i++)
                {
                    using (pm.At(new Vector3(-1f + i, 1.45f, d * 0.5f + 0.25f)))
                    {
                        pm.Lathe(_p.Neons[i % 2 == 0 ? 0 : 3], new[] { new Vector2(0f, -0.2f), new Vector2(0.16f, -0.12f), new Vector2(0.18f, 0.05f), new Vector2(0.12f, 0.18f), new Vector2(0f, 0.22f) }, 8);
                    }
                }

                using (pm.At(new Vector3(0f, 1.25f, -d * 0.5f + 0.05f)))
                {
                    pm.Box(_p.SignBoard, new Vector3(w * 0.8f, 0.6f, 0.06f));
                    using (pm.At(new Vector3(0f, 0f, 0.04f)))
                    {
                        pm.Box(_p.Neons[3], new Vector3(w * 0.7f, 0.08f, 0.02f));
                    }
                }
            }

            using (pm.At(new Vector3(0f, 0.45f, d * 0.5f + 0.02f)))
            {
                KitParts.HazardBand(pm, _p.Red, _p.Cream, w, 0.35f, 0.04f, 8);
            }

            return pm;
        }

        /// <summary>Background tower for the skyline beyond the playable area: tall block with lit window bands,
        /// setbacks and a rooftop beacon. One draw call per material, few triangles.</summary>
        private static ProcMesh SkylineTower(int v, CampaignRandom random)
        {
            var pm = new ProcMesh();
            float w = 7f + v % 3, d = 7f, h = 12f + v * 2.5f;
            Material wall = _p.SkylineWalls[v % 2];
            pm.BevelBlock(wall, new Vector3(w, h, d), 0.1f);
            for (float y = 1.6f; y < h - 1f; y += 2.2f)
            {
                using (pm.At(new Vector3(0f, y, d * 0.5f + 0.01f)))
                {
                    pm.Box(random.Chance(0.55f) ? _p.GlassLit : _p.Glass, new Vector3(w * 0.82f, 0.9f, 0.04f));
                }

                using (pm.At(new Vector3(w * 0.5f + 0.01f, y, 0f)))
                {
                    pm.Box(random.Chance(0.5f) ? _p.GlassLit : _p.Glass, new Vector3(0.04f, 0.9f, d * 0.82f));
                }
            }

            using (pm.At(new Vector3(0f, h, 0f)))
            {
                pm.BevelBlock(_p.Trim, new Vector3(w * 0.7f, 1.4f, d * 0.7f), 0.08f);
                using (pm.At(new Vector3(0f, 1.4f, 0f)))
                {
                    pm.Cylinder(_p.DarkMetal, 0.08f, 0.04f, 3f, 6, false);
                    using (pm.At(new Vector3(0f, 3f, 0f)))
                    {
                        pm.Sphere(_p.Neons[v % 2 == 0 ? 0 : 2], 0.18f, 6, 4);
                    }
                }
            }

            using (pm.At(new Vector3(w * 0.5f, h * 0.7f, d * 0.5f - 0.4f), new Vector3(0f, 90f, 0f)))
            {
                KitParts.BladeSign(pm, _p.DarkMetal, _p.Neons[v % 4], _p.SignBoard, h * 0.35f, 1.1f);
            }

            return pm;
        }

        // ------------------------------------------------------------------ polish pass: more architecture

        /// <summary>Retro diner: rounded front (half-cylinder end), chrome bands, wrap windows, roof sign on a pylon.</summary>
        private static ProcMesh Diner(CampaignRandom random)
        {
            var pm = new ProcMesh();
            float w = 7.4f, d = 5.2f, h = 3.4f;
            Material body = _p.Walls[6];
            pm.BevelBlock(_p.Concrete, new Vector3(w + 0.4f, 0.22f, d + 0.4f), 0.05f);
            using (pm.At(new Vector3(0f, 0.22f, 0f)))
            {
                // body: box + rounded right end
                using (pm.At(new Vector3(-0.8f, 0f, 0f)))
                {
                    pm.BevelBlock(body, new Vector3(w - 1.6f, h, d), 0.08f);
                }

                using (pm.At(new Vector3(w * 0.5f - 2.4f, 0f, 0f)))
                {
                    pm.Cylinder(body, d * 0.5f, d * 0.5f, h, 14, false);
                    using (pm.At(new Vector3(0f, h, 0f)))
                    {
                        pm.Cylinder(_p.Chrome, d * 0.5f + 0.12f, d * 0.5f + 0.12f, 0.22f, 14, false);
                    }
                }

                // chrome bands + red stripe around
                foreach (float y in new[] { 0.55f, h - 0.35f })
                {
                    using (pm.At(new Vector3(-0.8f, y, d * 0.5f + 0.01f)))
                    {
                        pm.Box(y < 1f ? _p.Chrome : _p.Red, new Vector3(w - 1.6f, 0.16f, 0.04f));
                    }
                }

                // wrap windows (lit) along the front
                for (int i = 0; i < 4; i++)
                {
                    using (pm.At(new Vector3(-w * 0.42f + i * 1.3f, 1.7f, d * 0.5f)))
                    {
                        KitParts.Window(pm, _p.Chrome, _p.ShopGlow, 1.05f, 1.2f, 0, 0, false, 0.08f);
                    }
                }

                using (pm.At(new Vector3(w * 0.5f - 2.4f + 0.3f, 0f, d * 0.5f - 0.15f), new Vector3(0f, -30f, 0f)))
                {
                    KitParts.Door(pm, _p.Chrome, _p.Red, _p.ShopGlow, _p.Chrome, 1.0f, 2.3f);
                }

                using (pm.At(new Vector3(-0.8f, h, 0f)))
                {
                    pm.BevelBlock(_p.Chrome, new Vector3(w - 1.4f, 0.22f, d + 0.2f), 0.05f);
                    using (pm.At(new Vector3(0f, 0.22f, 0f)))
                    {
                        pm.Box(_p.Roofs[3], new Vector3(w - 1.8f, 0.04f, d - 0.3f));
                        KitParts.ACUnit(pm, _p.Metal, _p.DarkMetal, 0.8f);
                    }
                }

                // pylon sign: two posts, big rounded neon sign with a star
                using (pm.At(new Vector3(-w * 0.35f, h + 0.22f, -0.5f)))
                {
                    pm.Cylinder(_p.Chrome, 0.1f, 0.1f, 1.6f, 6, false);
                    using (pm.At(new Vector3(0f, 2.3f, 0f)))
                    {
                        pm.Extrude(_p.SignBoard, ProcMesh.RoundedRect(2.8f, 0.3f, 0.12f, 2), 1.4f);
                        using (pm.At(new Vector3(0f, 0.7f, 0.17f), new Vector3(90f, 0f, 0f)))
                        {
                            pm.Box(_p.Neons[0], new Vector3(2.5f, 0.03f, 1.1f));
                        }

                        using (pm.At(new Vector3(1.6f, 1.2f, 0f)))
                        {
                            pm.Crystal(_p.Neons[3], 0.4f, 0.3f, 0.3f, 5);
                        }
                    }
                }
            }

            return pm;
        }

        /// <summary>Noodle house: two-tier curved Asian roof with red lanterns, wooden lattice front, noren curtains.</summary>
        private static ProcMesh NoodleHouse(CampaignRandom random)
        {
            var pm = new ProcMesh();
            float w = 6.6f, d = 6f, h = 3.3f;
            Material wood = Mat(Kit, "WoodRed", Hex(0x8E2F2A), 0.3f);
            pm.BevelBlock(_p.Concrete, new Vector3(w + 0.4f, 0.3f, d + 0.4f), 0.05f);
            using (pm.At(new Vector3(0f, 0.3f, 0f)))
            {
                pm.BevelBlock(_p.Walls[0], new Vector3(w, h, d), 0.06f);
                // posts + lattice
                for (int i = 0; i < 5; i++)
                {
                    using (pm.At(new Vector3(-w * 0.5f + 0.1f + i * (w - 0.2f) / 4f, h * 0.5f, d * 0.5f + 0.08f)))
                    {
                        pm.Box(wood, new Vector3(0.2f, h, 0.2f));
                    }
                }

                using (pm.At(new Vector3(0f, 1.9f, d * 0.5f + 0.02f)))
                {
                    pm.Box(_p.ShopGlow, new Vector3(w - 0.6f, 1.5f, 0.04f));
                    for (int i = 0; i < 8; i++)
                    {
                        using (pm.At(new Vector3(-w * 0.45f + i * w * 0.9f / 7f, 0f, 0.04f)))
                        {
                            pm.Box(wood, new Vector3(0.05f, 1.5f, 0.04f));
                        }
                    }
                }

                // noren (split curtains) over the door
                for (int i = 0; i < 4; i++)
                {
                    using (pm.At(new Vector3(-0.6f + i * 0.4f, 2.45f, d * 0.5f + 0.2f)))
                    {
                        pm.Box(i % 2 == 0 ? _p.Red : _p.Cream, new Vector3(0.36f, 0.6f, 0.03f));
                    }
                }

                // two-tier roof: lower skirt + upper hip roof, curled eaves
                Material tile = Mat(Kit, "RoofJade", Hex(0x2E7D6E), 0.35f);
                using (pm.At(new Vector3(0f, h, 0f)))
                {
                    pm.Extrude(tile, ProcMesh.RoundedRect(w + 1.6f, d + 1.6f, 0.3f, 1), 0.35f, 0.8f);
                    using (pm.At(new Vector3(0f, 0.35f, 0f)))
                    {
                        pm.BevelBlock(_p.Walls[0], new Vector3(w * 0.7f, 1.1f, d * 0.7f), 0.05f);
                        using (pm.At(new Vector3(0f, 1.1f, 0f)))
                        {
                            pm.Extrude(tile, ProcMesh.RoundedRect(w * 0.7f + 1.4f, d * 0.7f + 1.4f, 0.3f, 1), 0.9f, 1.6f);
                            using (pm.At(new Vector3(0f, 0.9f, 0f)))
                            {
                                pm.BevelBox(_p.Hazard, new Vector3(w * 0.4f, 0.16f, 0.2f), 0.04f); // ridge
                            }
                        }
                    }

                    // curled eave tips
                    foreach (var (x, z) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) })
                    {
                        using (pm.At(new Vector3(x * (w * 0.5f + 0.75f), 0.3f, z * (d * 0.5f + 0.75f))))
                        {
                            pm.Cylinder(tile, 0.12f, 0.05f, 0.45f, 6, false);
                        }
                    }
                }

                // hanging red lanterns along the front eave
                for (int i = 0; i < 4; i++)
                {
                    using (pm.At(new Vector3(-w * 0.4f + i * w * 0.8f / 3f, h - 0.55f, d * 0.5f + 0.6f)))
                    {
                        pm.Lathe(Glow(Kit, "LanternRed", Hex(0xFF3B3B), 2.4f), new[] { new Vector2(0f, -0.25f), new Vector2(0.18f, -0.15f), new Vector2(0.21f, 0.05f), new Vector2(0.14f, 0.22f), new Vector2(0f, 0.26f) }, 8);
                        using (pm.At(new Vector3(0f, 0.26f, 0f)))
                        {
                            pm.Box(_p.Black, new Vector3(0.02f, 0.4f, 0.02f));
                        }
                    }
                }
            }

            return pm;
        }

        /// <summary>Glass office: three storeys of curtain wall (mullion grid over lit / dark glass), a stair core, a
        /// rooftop billboard. Taller back-block building.</summary>
        private static ProcMesh GlassOffice(int v, CampaignRandom random)
        {
            var pm = new ProcMesh();
            float w = 8f, d = 7.5f, floor = 3.1f;
            int floors = 3;
            pm.BevelBlock(_p.Concrete, new Vector3(w + 0.4f, 0.3f, d + 0.4f), 0.06f);
            using (pm.At(new Vector3(0f, 0.3f, 0f)))
            {
                pm.BevelBlock(_p.Glass, new Vector3(w, floor * floors, d), 0.05f);
                // lit window panes, random per bay
                for (int f = 0; f < floors; f++)
                {
                    for (int c = 0; c < 5; c++)
                    {
                        foreach (int face in new[] { 0, 1 })
                        {
                            if (!random.Chance(0.45f))
                            {
                                continue;
                            }

                            float x = -w * 0.4f + c * w * 0.2f;
                            Vector3 pos = face == 0 ? new Vector3(x, f * floor + floor * 0.5f, d * 0.5f + 0.01f) : new Vector3(w * 0.5f + 0.01f, f * floor + floor * 0.5f, x * d / w);
                            using (pm.At(pos, new Vector3(0f, face == 0 ? 0f : 90f, 0f)))
                            {
                                pm.Box(_p.GlassLit, new Vector3(w * 0.17f, floor * 0.6f, 0.02f));
                            }
                        }
                    }

                    // floor slab band
                    using (pm.At(new Vector3(0f, (f + 1) * floor - 0.1f, 0f)))
                    {
                        pm.BevelBox(v % 2 == 0 ? _p.Walls[7] : _p.Walls[2], new Vector3(w + 0.2f, 0.22f, d + 0.2f), 0.04f);
                    }
                }

                // vertical mullions
                for (int c = 0; c <= 5; c++)
                {
                    float x = -w * 0.5f + c * w / 5f;
                    using (pm.At(new Vector3(x, floor * floors * 0.5f, d * 0.5f + 0.04f)))
                    {
                        pm.Box(_p.Chrome, new Vector3(0.08f, floor * floors, 0.06f));
                    }
                }

                using (pm.At(new Vector3(0f, 0f, d * 0.5f)))
                {
                    KitParts.Door(pm, _p.Chrome, _p.Glass, _p.ShopGlow, _p.Chrome, 1.8f, 2.4f);
                }

                using (pm.At(new Vector3(0f, floor * floors, 0f)))
                {
                    KitParts.Parapet(pm, v % 2 == 0 ? _p.Walls[7] : _p.Walls[2], _p.Chrome, _p.Roofs[0], w, d, 0.5f);
                    using (pm.At(new Vector3(-w * 0.2f, 0f, -d * 0.15f)))
                    {
                        pm.BevelBlock(_p.Concrete, new Vector3(2.2f, 2f, 2f), 0.05f);
                    }

                    RoofDressing(pm, w, d, 1 + v * 2, random); // billboard or letters
                }
            }

            return pm;
        }

        /// <summary>Karaoke tower: stepped tower (3 setbacks) with vertical neon strips, a big blade sign and a glowing
        /// crown on top - the tall accent of a block.</summary>
        private static ProcMesh KaraokeTower(CampaignRandom random)
        {
            var pm = new ProcMesh();
            float[] widths = { 7f, 5.6f, 4.2f };
            float[] heights = { 4.2f, 3.6f, 3.2f };
            float y = 0f;
            pm.BevelBlock(_p.Concrete, new Vector3(7.4f, 0.3f, 7.4f), 0.06f);
            y = 0.3f;
            for (int t = 0; t < 3; t++)
            {
                float w = widths[t];
                using (pm.At(new Vector3(0f, y, 0f)))
                {
                    pm.BevelBlock(t == 1 ? _p.Walls[4] : _p.Walls[1], new Vector3(w, heights[t], w), 0.08f);
                    foreach (float s in new[] { -1f, 1f })
                    {
                        using (pm.At(new Vector3(s * (w * 0.5f - 0.3f), heights[t] * 0.5f, w * 0.5f + 0.02f)))
                        {
                            pm.Box(_p.Neons[t % 2 == 0 ? 0 : 2], new Vector3(0.1f, heights[t] - 0.5f, 0.05f));
                        }
                    }

                    for (int i = 0; i < 2; i++)
                    {
                        using (pm.At(new Vector3(-w * 0.15f + i * w * 0.3f, heights[t] * 0.55f, w * 0.5f)))
                        {
                            KitParts.Window(pm, _p.DarkTrim, random.Chance(0.6f) ? _p.GlassLit : _p.Glass, w * 0.22f, heights[t] * 0.45f, 0, 0, false, 0.1f);
                        }
                    }

                    using (pm.At(new Vector3(0f, heights[t], 0f)))
                    {
                        pm.BevelBlock(_p.Trim, new Vector3(w + 0.25f, 0.2f, w + 0.25f), 0.05f);
                    }
                }

                y += heights[t] + 0.2f;
            }

            using (pm.At(new Vector3(0f, y, 0f)))
            {
                pm.Cylinder(_p.DarkMetal, 1.2f, 0.9f, 0.4f, 8, false);
                using (pm.At(new Vector3(0f, 0.4f, 0f)))
                {
                    pm.Torus(_p.Neons[3], 0.95f, 0.08f, 20, 4);
                    pm.Crystal(_p.Neons[0], 0.45f, 0.9f, 0.1f, 6);
                }
            }

            using (pm.At(new Vector3(3.5f, 10f, 2.4f), new Vector3(0f, 90f, 0f)))
            {
                KitParts.BladeSign(pm, _p.DarkMetal, _p.Neons[0], _p.SignBoard, 6.5f, 1.1f);
            }

            using (pm.At(new Vector3(0f, 0.3f, 3.5f)))
            {
                KitParts.Door(pm, _p.DarkTrim, _p.ShopGlow, _p.ShopGlow, _p.Chrome, 1.4f, 2.4f);
            }

            return pm;
        }

        /// <summary>Street tree in a square planter: tapered trunk, three stacked low-poly crowns. Sakura (pink
        /// blossom) or teal; never the UFO beam's green.</summary>
        private static ProcMesh StreetTree(bool sakura, CampaignRandom random)
        {
            var pm = new ProcMesh();
            Material crown = sakura ? Mat(Kit, "Blossom", Hex(0xF59AC4), 0.2f) : Mat(Kit, "TealLeaf", Hex(0x2F8F86), 0.15f);
            Material crown2 = sakura ? Mat(Kit, "BlossomLight", Hex(0xFFC2DD), 0.2f) : Mat(Kit, "TealLeafLight", Hex(0x48B3A3), 0.15f);
            pm.BevelBlock(_p.Concrete, new Vector3(1.1f, 0.35f, 1.1f), 0.06f);
            using (pm.At(new Vector3(0f, 0.3f, 0f)))
            {
                pm.Box(Mat(Kit, "Soil", Hex(0x4A3A35), 0.1f), new Vector3(0.9f, 0.06f, 0.9f));
            }

            pm.Cylinder(_p.Wood, 0.14f, 0.09f, 2.3f, 6, false);
            float[] ys = { 2.1f, 2.7f, 3.15f };
            float[] rs = { 1.05f, 0.85f, 0.55f };
            for (int i = 0; i < 3; i++)
            {
                using (pm.At(new Vector3(random.Range(-0.15f, 0.15f), ys[i], random.Range(-0.15f, 0.15f)), new Vector3(0f, random.Range(0f, 60f), 0f), new Vector3(1f, 0.72f, 1f)))
                {
                    pm.Sphere(i == 1 ? crown2 : crown, rs[i], 7, 5);
                }
            }

            return pm;
        }

        /// <summary>Low rounded flower bed (stone rim, soil, rows of pink / yellow / white / coral blooms + leaves).
        /// Under 0.7 m so it never hides a BuildNode, a tower or the UFO.</summary>
        private static ProcMesh FlowerBed(CampaignRandom random)
        {
            var pm = new ProcMesh();
            pm.Extrude(Mat(Kit, "PlazaStone", Hex(0xD7CDBF), 0.2f), ProcMesh.RoundedRect(2.2f, 1.1f, 0.4f, 2), 0.32f, 0.05f);
            using (pm.At(new Vector3(0f, 0.3f, 0f)))
            {
                pm.Extrude(Mat(Kit, "Soil", Hex(0x4A3A35), 0.1f), ProcMesh.RoundedRect(1.95f, 0.85f, 0.3f, 2), 0.04f);
            }

            Material[] blooms = { Mat(Kit, "Blossom", Hex(0xF59AC4), 0.2f), _p.Hazard, _p.White, Mat(Kit, "Coral", Hex(0xFF7F6A), 0.25f) };
            for (int i = 0; i < 10; i++)
            {
                float x = -0.8f + (i % 5) * 0.4f + random.Range(-0.05f, 0.05f);
                float z = -0.2f + (i / 5) * 0.4f + random.Range(-0.05f, 0.05f);
                using (pm.At(new Vector3(x, 0.42f, z)))
                {
                    pm.Sphere(_p.Leaf, 0.16f, 5, 3);
                    using (pm.At(new Vector3(0f, 0.14f, 0f)))
                    {
                        pm.Sphere(blooms[(i + i / 5) % blooms.Length], 0.1f, 5, 3);
                    }
                }
            }

            return pm;
        }

        // ------------------------------------------------------------------ hero landmark

        /// <summary>The UFO Advertising Signal Tower v2 (Level 04 hero landmark, ~11.5 m, polish pass). Signature from the
        /// top-down camera: FOUR giant LED fin screens in a cross (a star of pink / cyan / amber / purple light) around a
        /// tapered column wrapped in a neon helix, on a stepped plaza plinth with stairs on all four sides, four kiosk
        /// pods and up-lights. Above: a spinning news-ticker ring, an observation deck, the hijacking Necro core and
        /// symbol, and the advertised chrome saucer (pink / white lights - never the player's green).</summary>
        private static GameObject SignalTower(Result result)
        {
            var body = new ProcMesh();
            Material plazaStone = Mat(Kit, "PlazaStone", Hex(0xD7CDBF), 0.2f);

            // --- stepped plinth: square base with chamfered corners, two octagon tiers, stairs on the 4 axes
            body.Extrude(plazaStone, ProcMesh.RoundedRect(9.2f, 9.2f, 1.6f, 1), 0.35f, 0.1f);
            using (body.At(new Vector3(0f, 0.35f, 0f)))
            {
                body.NGon(_p.DarkTrim, 3.8f, 0.4f, 8, 0.1f, 22.5f);
                using (body.At(new Vector3(0f, 0.4f, 0f)))
                {
                    body.NGon(plazaStone, 3.1f, 0.45f, 8, 0.1f, 22.5f);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = (i * 45f) * Mathf.Deg2Rad;
                        using (body.At(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 3.42f + Vector3.up * 0.2f, new Vector3(0f, 90f - i * 45f, 0f)))
                        {
                            body.Box(_p.Neons[i % 4], new Vector3(1.3f, 0.1f, 0.06f));
                        }
                    }
                }

                for (int s = 0; s < 4; s++)
                {
                    float yaw = s * 90f + 45f; // stairs between the fins
                    for (int step = 0; step < 3; step++)
                    {
                        using (body.At(Vector3.zero, new Vector3(0f, yaw, 0f)))
                        using (body.At(new Vector3(0f, step * 0.28f, 3.6f + (2 - step) * 0.35f)))
                        {
                            body.BevelBlock(plazaStone, new Vector3(1.8f, 0.28f, 0.4f), 0.03f);
                        }
                    }
                }

                // kiosk pods on the plinth corners + up-lights
                for (int i = 0; i < 4; i++)
                {
                    float a = (i * 90f) * Mathf.Deg2Rad;
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    using (body.At(dir * 4.1f))
                    {
                        body.Cylinder(_p.White, 0.55f, 0.5f, 1.1f, 10, false);
                        using (body.At(new Vector3(0f, 0.55f, 0f)))
                        {
                            body.Torus(_p.Neons[(i + 2) % 4], 0.56f, 0.05f, 14, 3);
                        }

                        using (body.At(new Vector3(0f, 1.1f, 0f)))
                        {
                            body.Lathe(_p.DarkTrim, new[] { new Vector2(0.65f, 0f), new Vector2(0.5f, 0.25f), new Vector2(0f, 0.32f) }, 10, null, false);
                        }
                    }

                    using (body.At(dir * 2.9f + Vector3.up * 0.85f, new Vector3(-70f, 90f - i * 90f, 0f)))
                    {
                        body.Cylinder(_p.DarkMetal, 0.16f, 0.22f, 0.3f, 8, false);
                        using (body.At(new Vector3(0f, 0.3f, 0f)))
                        {
                            body.Cylinder(_p.NeonWhite, 0.2f, 0.2f, 0.02f, 8);
                        }
                    }
                }
            }

            float baseY = 1.2f;
            const float columnHeight = 6.4f, deckY = 5.3f;
            using (body.At(new Vector3(0f, baseY, 0f)))
            {
                // tapered column with trim rings and a neon helix
                body.Cylinder(_p.Metal, 0.8f, 0.5f, columnHeight, 8, false);
                for (float y = 0.9f; y < columnHeight - 0.4f; y += 1.25f)
                {
                    using (body.At(new Vector3(0f, y, 0f)))
                    {
                        body.Cylinder(_p.DarkTrim, 0.86f - y * 0.05f, 0.86f - y * 0.05f, 0.14f, 8, false);
                    }
                }

                body.Tube(_p.Neons[0], ProcMesh.Helix(0.78f, 0.3f, columnHeight - 0.6f, 2.5f, 60), 0.05f, 4, false);

                // FOUR LED fins in a cross: double-sided screens with chunky frames, tapered top
                Material[] screens = { _p.Neons[0], _p.Neons[2], _p.Neons[3], _p.Neons[1] };
                for (int f = 0; f < 4; f++)
                {
                    using (body.At(Vector3.zero, new Vector3(0f, f * 90f, 0f)))
                    {
                        const float inner = 0.7f, outer = 3.9f, bottom = 0.8f, top = 4.4f;
                        var outline = new[] { new Vector2(inner, bottom), new Vector2(outer, bottom + 0.5f), new Vector2(outer, top - 0.6f), new Vector2(inner + 0.6f, top) };
                        // frame slab (outline extruded through Z, in the fin's XY plane)
                        using (body.At(new Vector3(0f, 0f, -0.14f), new Vector3(90f, 0f, 0f))) // extrusion runs +Z: centre it
                        {
                            var flipped = new Vector2[outline.Length];
                            for (int i = 0; i < outline.Length; i++)
                            {
                                flipped[i] = new Vector2(outline[i].x, -outline[i].y);
                            }

                            body.Extrude(_p.DarkTrim, flipped, 0.28f);
                        }

                        // glowing screens on both faces, slightly inset
                        foreach (float side in new[] { -1f, 1f })
                        {
                            using (body.At(new Vector3((inner + outer) * 0.5f + 0.15f, (bottom + top) * 0.5f, side * 0.16f)))
                            {
                                body.Box(screens[f], new Vector3(outer - inner - 0.7f, top - bottom - 1.2f, 0.03f));
                                using (body.At(new Vector3(0f, 0.2f, side * 0.02f)))
                                {
                                    body.Box(_p.NeonWhite, new Vector3((outer - inner) * 0.45f, 0.18f, 0.02f)); // "headline"
                                }

                                using (body.At(new Vector3(-0.3f, -0.45f, side * 0.02f)))
                                {
                                    body.Box(_p.SignBoard, new Vector3((outer - inner) * 0.3f, 0.5f, 0.02f)); // "picture"
                                }
                            }
                        }

                        // fin tip light + bracing strut to the column
                        using (body.At(new Vector3(outer, top - 0.6f, 0f)))
                        {
                            body.Sphere(_p.NeonWhite, 0.14f, 6, 4);
                        }

                        body.Tube(_p.DarkMetal, new[] { new Vector3(inner, top + 0.4f, 0f), new Vector3(outer - 0.2f, top - 0.5f, 0f) }, 0.05f, 4);
                    }
                }

                // observation deck
                using (body.At(new Vector3(0f, deckY, 0f)))
                {
                    body.NGon(_p.DarkTrim, 1.9f, 0.28f, 8, 0.06f, 22.5f);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = (i * 45f) * Mathf.Deg2Rad;
                        var mid = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 1.75f;
                        using (body.At(mid + Vector3.up * 0.28f, new Vector3(0f, 90f - i * 45f, 0f)))
                        {
                            KitParts.Railing(body, _p.Chrome, 1.35f, 0.7f);
                        }
                    }
                }

                // Necro hijack: crystal core in a cage at the column top
                using (body.At(new Vector3(0f, columnHeight, 0f)))
                {
                    body.Cylinder(_p.DarkTrim, 0.65f, 0.85f, 0.35f, 8, false);
                    using (body.At(new Vector3(0f, 1.1f, 0f)))
                    {
                        body.Crystal(_p.NecroCore, 0.45f, 0.8f, 0.8f, 6);
                    }

                    for (int i = 0; i < 4; i++)
                    {
                        float a = (i * 90f + 45f) * Mathf.Deg2Rad;
                        var p0 = new Vector3(Mathf.Cos(a) * 0.7f, 0.35f, Mathf.Sin(a) * 0.7f);
                        var p1 = new Vector3(Mathf.Cos(a) * 0.95f, 1.2f, Mathf.Sin(a) * 0.95f);
                        var p2 = new Vector3(Mathf.Cos(a) * 0.35f, 2.2f, Mathf.Sin(a) * 0.35f);
                        body.Tube(_p.DarkMetal, ProcMesh.Bezier(p0, p1, p1, p2, 6), 0.07f, 5);
                    }

                    using (body.At(new Vector3(0f, 2.2f, 0f)))
                    {
                        body.Cylinder(_p.Metal, 0.1f, 0.04f, 2.2f, 6, false);
                        using (body.At(new Vector3(0f, 2.2f, 0f)))
                        {
                            body.Sphere(_p.Necro, 0.18f, 8, 6);
                        }
                    }
                }
            }

            // Necro symbol panel facing +X (toward the base), bracketed to the core
            using (body.At(new Vector3(0.75f, baseY + columnHeight + 0.4f, 0f)))
            {
                body.Box(_p.DarkMetal, new Vector3(0.9f, 0.12f, 0.12f));
            }

            using (body.At(new Vector3(1.25f, baseY + columnHeight + 0.6f, 0f), new Vector3(0f, 90f, 0f)))
            {
                body.BevelBox(_p.SignBoard, new Vector3(1.5f, 1.5f, 0.2f), 0.06f);
                using (body.At(new Vector3(0f, 0.08f, 0.12f), new Vector3(90f, 0f, 0f)))
                {
                    body.Torus(_p.Necro, 0.58f, 0.04f, 20, 4);
                    body.Torus(_p.Necro, 0.44f, 0.03f, 20, 4);
                }

                using (body.At(new Vector3(0f, 0.12f, 0.16f)))
                {
                    body.Sphere(_p.Necro, 0.24f, 8, 6);
                    using (body.At(new Vector3(0f, -0.26f, 0f)))
                    {
                        body.Box(_p.Necro, new Vector3(0.22f, 0.13f, 0.12f));
                    }
                }
            }

            // spinning news-ticker ring above the fins
            var ring = new ProcMesh();
            ring.Torus(_p.DarkMetal, 2.15f, 0.07f, 32, 4);
            using (ring.At(new Vector3(0f, 0.6f, 0f)))
            {
                ring.Torus(_p.DarkMetal, 2.15f, 0.07f, 32, 4);
            }

            for (int i = 0; i < 16; i++)
            {
                float angle = i * 22.5f;
                float a = angle * Mathf.Deg2Rad;
                using (ring.At(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 2.17f + Vector3.up * 0.3f, new Vector3(0f, 90f - angle, 0f)))
                {
                    ring.Box(i % 2 == 0 ? _p.Neons[3] : _p.NeonWhite, new Vector3(0.82f, 0.36f, 0.04f));
                }
            }

            for (int i = 0; i < 4; i++)
            {
                float a = (i * 90f + 45f) * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                ring.Tube(_p.DarkMetal, new[] { dir * 0.55f + Vector3.up * 0.3f, dir * 2.1f + Vector3.up * 0.3f }, 0.05f, 4);
            }

            // the advertised UFO: chrome saucer, pink / white running lights, purple dome
            var saucer = new ProcMesh();
            saucer.Lathe(_p.Chrome, new[]
            {
                new Vector2(0f, -0.35f), new Vector2(0.9f, -0.28f), new Vector2(2.1f, -0.06f), new Vector2(2.3f, 0.05f),
                new Vector2(2.0f, 0.2f), new Vector2(1.2f, 0.35f), new Vector2(0f, 0.4f),
            }, 20, null, false);
            using (saucer.At(new Vector3(0f, 0.35f, 0f)))
            {
                saucer.Lathe(_p.Neons[1], new[] { new Vector2(0.95f, 0f), new Vector2(0.85f, 0.4f), new Vector2(0.5f, 0.75f), new Vector2(0f, 0.85f) }, 16);
            }

            for (int i = 0; i < 10; i++)
            {
                float a = i * 36f * Mathf.Deg2Rad;
                using (saucer.At(new Vector3(Mathf.Cos(a) * 1.95f, 0.1f, Mathf.Sin(a) * 1.95f)))
                {
                    saucer.Sphere(i % 2 == 0 ? _p.Neons[0] : _p.NeonWhite, 0.13f, 6, 4);
                }
            }

            using (saucer.At(new Vector3(0f, -0.35f, 0f)))
            {
                saucer.Torus(_p.Neons[0], 0.75f, 0.06f, 20, 4);
            }

            result.Triangles += body.TriangleCount + ring.TriangleCount + saucer.TriangleCount;
            return SavePrefab(Kit, "SignalTower", Usage.Dynamic,
                new Part("Body", body),
                new Part("TickerRing", ring) { Position = new Vector3(0f, baseY + 4.6f, 0f), SpinAxis = Vector3.up, SpinDegreesPerSecond = 18f },
                new Part("Saucer", saucer) { Position = new Vector3(0f, baseY + columnHeight + 3.3f, 0f), Euler = new Vector3(0f, 0f, 6f), SpinAxis = Vector3.up, SpinDegreesPerSecond = -22f });
        }

        // ------------------------------------------------------------------ spawn gate

        /// <summary>Quarantine checkpoint the zombies pour out of: steel gate frame with warning beacons, a broken
        /// barrier boom, hazard striped jersey walls, a guard booth and a "danger" sign. The road runs along local +X.</summary>
        private static ProcMesh QuarantineGate()
        {
            var pm = new ProcMesh();
            float span = 7.6f, height = 4.6f;
            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(0f, 0f, s * span * 0.5f)))
                {
                    pm.BevelBlock(_p.Concrete, new Vector3(1.1f, 0.5f, 1.1f), 0.08f);
                    using (pm.At(new Vector3(0f, 0.5f, 0f)))
                    {
                        pm.BevelBlock(_p.DarkMetal, new Vector3(0.6f, height - 0.5f, 0.6f), 0.06f);
                        KitParts.HazardBand(pm, _p.Hazard, _p.Black, 0.62f, 0.9f, 0.62f, 1);
                        using (pm.At(new Vector3(0f, 0.9f, 0f)))
                        {
                            KitParts.HazardBand(pm, _p.Black, _p.Hazard, 0.62f, 0.4f, 0.62f, 1);
                        }
                    }

                    using (pm.At(new Vector3(0f, height + 0.4f, 0f)))
                    {
                        pm.Cylinder(_p.DarkMetal, 0.22f, 0.22f, 0.12f, 8, false);
                        using (pm.At(new Vector3(0f, 0.12f, 0f)))
                        {
                            pm.Lathe(_p.Red, new[] { new Vector2(0.2f, 0f), new Vector2(0.2f, 0.25f), new Vector2(0.12f, 0.4f), new Vector2(0f, 0.43f) }, 10);
                        }
                    }
                }
            }

            using (pm.At(new Vector3(0f, height, 0f)))
            {
                pm.BevelBox(_p.DarkMetal, new Vector3(0.7f, 0.8f, span + 0.8f), 0.08f);
                using (pm.At(new Vector3(0.36f, -0.25f, 0f), new Vector3(0f, 90f, 0f))) // stripes run across the road (local Z)
                {
                    KitParts.HazardBand(pm, _p.Hazard, _p.Black, span + 0.6f, 0.5f, 0.05f, 12);
                }

                using (pm.At(new Vector3(0.45f, 0.75f, 0f), new Vector3(0f, 90f, 0f)))
                {
                    pm.BevelBox(_p.SignBoard, new Vector3(3.4f, 0.8f, 0.14f), 0.05f);
                    using (pm.At(new Vector3(0f, 0f, 0.09f)))
                    {
                        pm.Box(_p.Red, new Vector3(3.1f, 0.55f, 0.03f));
                    }

                    using (pm.At(new Vector3(0f, 0f, 0.11f)))
                    {
                        pm.Box(_p.NeonWhite, new Vector3(2.5f, 0.14f, 0.02f));
                    }
                }
            }

            // broken boom barrier, lying askew
            using (pm.At(new Vector3(1.2f, 0.9f, -span * 0.5f + 0.4f), new Vector3(0f, 0f, -12f)))
            {
                using (pm.At(new Vector3(0f, 0f, 0f), new Vector3(0f, -25f, 0f)))
                using (pm.At(new Vector3(0f, 0f, 2.2f)))
                {
                    KitParts.HazardBand(pm, _p.Red, _p.White, 0.14f, 0.14f, 4.4f, 1);
                }
            }

            // jersey walls flaring away from the gate
            foreach (float s in new[] { -1f, 1f })
            {
                for (int i = 0; i < 2; i++)
                {
                    using (pm.At(new Vector3(-1.5f - i * 2.1f, 0f, s * (span * 0.5f + 0.6f + i * 0.5f)), new Vector3(0f, s * 12f, 0f)))
                    {
                        pm.Extrude(_p.Concrete, new[] { new Vector2(-1f, -0.32f), new Vector2(1f, -0.32f), new Vector2(1f, 0.32f), new Vector2(-1f, 0.32f) }, 0.85f, 0.18f);
                        using (pm.At(new Vector3(0f, 0.45f, 0f)))
                        {
                            KitParts.HazardBand(pm, _p.Hazard, _p.Black, 1.9f, 0.18f, 0.5f, 6);
                        }
                    }
                }
            }

            // guard booth beside the gate
            using (pm.At(new Vector3(-1.6f, 0f, -span * 0.5f - 2.2f)))
            {
                pm.BevelBlock(_p.White, new Vector3(1.8f, 2.4f, 1.8f), 0.07f);
                using (pm.At(new Vector3(0f, 2.4f, 0f)))
                {
                    pm.BevelBlock(_p.DarkTrim, new Vector3(2.2f, 0.18f, 2.2f), 0.04f);
                    using (pm.At(new Vector3(0f, 0.18f, 0f)))
                    {
                        pm.Lathe(_p.Neons[3], new[] { new Vector2(0.15f, 0f), new Vector2(0.15f, 0.2f), new Vector2(0f, 0.28f) }, 8);
                    }
                }

                using (pm.At(new Vector3(0.9f, 1.5f, 0f), new Vector3(0f, 90f, 0f)))
                {
                    KitParts.Window(pm, _p.DarkTrim, _p.GlassLit, 1.3f, 0.9f, 1, 0, false);
                }
            }

            return pm;
        }

        // ------------------------------------------------------------------ furniture (static)

        private static void Furniture(Result result, CampaignRandom random)
        {
            // Street lamp: tapered pole, curved arm, glowing lamp head (no real light - glow material only).
            var lamp = new ProcMesh();
            lamp.Cylinder(_p.DarkMetal, 0.2f, 0.2f, 0.35f, 8, false);
            lamp.Cylinder(_p.DarkMetal, 0.1f, 0.07f, 4.4f, 8);
            using (lamp.At(new Vector3(0f, 4.3f, 0f)))
            {
                lamp.Tube(_p.DarkMetal, ProcMesh.Bezier(Vector3.zero, new Vector3(0f, 0.5f, 0f), new Vector3(0f, 0.6f, 0.6f), new Vector3(0f, 0.45f, 1.2f), 8), 0.06f, 5);
                using (lamp.At(new Vector3(0f, 0.38f, 1.25f)))
                {
                    lamp.Lathe(_p.DarkTrim, new[] { new Vector2(0f, 0.18f), new Vector2(0.32f, 0.02f), new Vector2(0.36f, -0.04f) }, 10);
                    using (lamp.At(new Vector3(0f, -0.06f, 0f)))
                    {
                        lamp.Cylinder(_p.Neons[1], 0.3f, 0.3f, 0.04f, 10);
                    }
                }
            }

            using (lamp.At(new Vector3(0f, 2.6f, 0.12f)))
            {
                lamp.Box(_p.Neons[0], new Vector3(0.05f, 1.2f, 0.05f));
            }

            // pool of light on the ground under the lamp head (additive quad, no real light)
            using (lamp.At(new Vector3(0f, 0.04f, 1.25f)))
            {
                lamp.Box(AdditiveGlow(Kit, "LampPool", new Color(0.75f, 0.55f, 1f, 0.42f)), new Vector3(3.6f, 0.002f, 3.6f));
            }

            result.Furniture["StreetLamp"] = Save("StreetLamp", Usage.Static, lamp, result);

            // String lights hung across a street (9 m span along X, sagging cable, alternating bulbs). No posts, so the
            // occlusion setup never treats it as a building.
            var lights = new ProcMesh();
            const float span = 9f, sag = 0.7f;
            var cable = new Vector3[17];
            for (int i = 0; i < cable.Length; i++)
            {
                float t = i / (cable.Length - 1f);
                cable[i] = new Vector3(-span * 0.5f + span * t, -sag * 4f * t * (1f - t), 0f);
            }

            lights.Tube(_p.Black, cable, 0.025f, 4, false);
            for (int i = 1; i < 15; i++)
            {
                float t = i / 15f;
                using (lights.At(new Vector3(-span * 0.5f + span * t, -sag * 4f * t * (1f - t) - 0.12f, 0f)))
                {
                    lights.Sphere(_p.Neons[i % 4], 0.11f, 6, 4);
                }
            }

            result.Furniture["StringLights"] = Save("StringLights", Usage.Static, lights, result);

            // Bus stop shelter with glowing ad panel.
            var stop = new ProcMesh();
            stop.BevelBlock(_p.Concrete, new Vector3(3.6f, 0.12f, 1.6f), 0.03f);
            foreach (float x in new[] { -1.6f, 1.6f })
            {
                using (stop.At(new Vector3(x, 1.2f, -0.6f)))
                {
                    stop.Box(_p.DarkMetal, new Vector3(0.1f, 2.4f, 0.1f));
                }
            }

            using (stop.At(new Vector3(0f, 2.45f, 0f), new Vector3(-6f, 0f, 0f)))
            {
                stop.BevelBox(_p.DarkTrim, new Vector3(3.8f, 0.12f, 1.8f), 0.04f);
            }

            using (stop.At(new Vector3(0f, 1.3f, -0.62f)))
            {
                stop.Box(_p.Glass, new Vector3(3.1f, 1.9f, 0.04f));
            }

            using (stop.At(new Vector3(1.9f, 1.25f, 0f), new Vector3(0f, 90f, 0f)))
            {
                stop.BevelBox(_p.DarkMetal, new Vector3(1.4f, 2.1f, 0.18f), 0.04f);
                using (stop.At(new Vector3(0f, 0.1f, 0.1f)))
                {
                    stop.Box(_p.Neons[2], new Vector3(1.15f, 1.6f, 0.03f));
                }
            }

            using (stop.At(new Vector3(0f, 0.45f, -0.35f)))
            {
                stop.BevelBox(_p.Wood, new Vector3(2.4f, 0.1f, 0.45f), 0.03f);
            }

            result.Furniture["BusStop"] = Save("BusStop", Usage.Static, stop, result);

            // Billboard on two legs.
            var board = new ProcMesh();
            foreach (float x in new[] { -1.6f, 1.6f })
            {
                using (board.At(new Vector3(x, 0f, 0f)))
                {
                    board.Cylinder(_p.DarkMetal, 0.16f, 0.12f, 4.2f, 6, false);
                }
            }

            using (board.At(new Vector3(0f, 5.2f, 0f)))
            {
                board.BevelBox(_p.SignBoard, new Vector3(5f, 2.4f, 0.3f), 0.06f);
                using (board.At(new Vector3(0f, 0f, 0.17f)))
                {
                    board.Box(_p.Neons[0], new Vector3(4.6f, 2f, 0.03f));
                }

                using (board.At(new Vector3(0f, 0f, 0.2f), new Vector3(90f, 0f, 0f)))
                {
                    board.Torus(_p.NeonWhite, 0.55f, 0.07f, 16, 4);
                }

                using (board.At(new Vector3(0f, -1.45f, 0.35f)))
                {
                    board.Box(_p.DarkMetal, new Vector3(5f, 0.08f, 0.6f));
                }
            }

            result.Furniture["Billboard"] = Save("Billboard", Usage.Static, board, result);

            // Traffic light.
            var light = new ProcMesh();
            light.Cylinder(_p.DarkMetal, 0.09f, 0.08f, 3.6f, 8);
            using (light.At(new Vector3(0f, 3.1f, 0.18f)))
            {
                light.BevelBox(_p.Black, new Vector3(0.36f, 0.95f, 0.3f), 0.05f);
                Material[] lamps = { _p.Red, _p.Neons[3], _p.Black };
                for (int i = 0; i < 3; i++)
                {
                    using (light.At(new Vector3(0f, 0.3f - i * 0.3f, 0.16f), new Vector3(90f, 0f, 0f)))
                    {
                        light.Cylinder(i == 0 ? Glow(Kit, "SignalRed", Hex(0xFF3B4A), 3f) : lamps[i], 0.1f, 0.1f, 0.04f, 8);
                    }
                }
            }

            result.Furniture["TrafficLight"] = Save("TrafficLight", Usage.Static, light, result);

            // Long planter with hedge.
            var planter = new ProcMesh();
            planter.BevelBlock(_p.Concrete, new Vector3(2.4f, 0.55f, 0.8f), 0.06f);
            using (planter.At(new Vector3(0f, 0.5f, 0f)))
            {
                for (int i = 0; i < 3; i++)
                {
                    using (planter.At(new Vector3(-0.75f + i * 0.75f, 0f, 0f)))
                    {
                        KitParts.Bush(planter, _p.Leaf, 0.8f, random);
                    }
                }
            }

            result.Furniture["Planter"] = Save("Planter", Usage.Static, planter, result);

            // Quarantine fence segment (4 m along X).
            var fence = new ProcMesh();
            foreach (float x in new[] { -2f, 0f, 2f })
            {
                using (fence.At(new Vector3(x, 0f, 0f)))
                {
                    fence.BevelBlock(_p.Concrete, new Vector3(0.4f, 0.2f, 0.4f), 0.04f);
                    fence.Cylinder(_p.Metal, 0.05f, 0.05f, 2f, 6, false);
                }
            }

            foreach (float y in new[] { 0.2f, 1.9f })
            {
                using (fence.At(new Vector3(0f, y, 0f)))
                {
                    fence.Box(_p.Metal, new Vector3(4f, 0.05f, 0.05f));
                }
            }

            for (int i = 0; i < 11; i++)
            {
                float x = -2f + i * 0.4f;
                fence.Tube(_p.Metal, new[] { new Vector3(x, 0.2f, 0f), new Vector3(x + 0.4f, 1.9f, 0f) }, 0.012f, 3, false);
                fence.Tube(_p.Metal, new[] { new Vector3(x + 0.4f, 0.2f, 0f), new Vector3(x, 1.9f, 0f) }, 0.012f, 3, false);
            }

            using (fence.At(new Vector3(0f, 1.2f, 0.04f)))
            {
                fence.Box(_p.Hazard, new Vector3(0.9f, 0.5f, 0.03f));
            }

            result.Furniture["Fence"] = Save("Fence", Usage.Static, fence, result);
        }

        // ------------------------------------------------------------------ absorbable props

        private static void Props(Result result, CampaignRandom random)
        {
            void Add(string name, ProcMesh pm) => result.Props[name] = Save(name, Usage.Absorbable, pm, result);

            // Vending machine: lit front panel, drink rows, coin slot, top sign.
            for (int v = 0; v < 3; v++)
            {
                var vm = new ProcMesh();
                Material shell = v == 0 ? _p.Red : v == 1 ? _p.Walls[2] : _p.White;
                vm.BevelBlock(shell, new Vector3(1f, 1.85f, 0.75f), 0.06f);
                using (vm.At(new Vector3(-0.12f, 1.1f, 0.38f)))
                {
                    vm.Box(_p.ShopGlow, new Vector3(0.62f, 1.05f, 0.04f));
                    for (int r = 0; r < 3; r++)
                    {
                        for (int c = 0; c < 4; c++)
                        {
                            using (vm.At(new Vector3(-0.22f + c * 0.15f, -0.36f + r * 0.34f, 0.04f)))
                            {
                                vm.Cylinder(_p.Neons[(r + c + v) % 4], 0.045f, 0.045f, 0.16f, 6);
                            }
                        }
                    }
                }

                using (vm.At(new Vector3(0.33f, 1.1f, 0.38f)))
                {
                    vm.BevelBox(_p.DarkTrim, new Vector3(0.2f, 0.6f, 0.05f), 0.02f);
                }

                using (vm.At(new Vector3(-0.12f, 0.3f, 0.38f)))
                {
                    vm.BevelBox(_p.Black, new Vector3(0.6f, 0.2f, 0.06f), 0.02f);
                }

                using (vm.At(new Vector3(0f, 1.78f, 0.36f)))
                {
                    vm.Box(_p.Neons[v % 4], new Vector3(0.85f, 0.12f, 0.05f));
                }

                Add("VendingMachine_" + v, vm);
            }

            // Trash bin with lid + bag pile.
            var bin = new ProcMesh();
            bin.Cylinder(_p.Walls[2], 0.32f, 0.36f, 0.85f, 10, false);
            using (bin.At(new Vector3(0f, 0.85f, 0f)))
            {
                bin.Lathe(_p.DarkTrim, new[] { new Vector2(0.38f, 0f), new Vector2(0.38f, 0.06f), new Vector2(0.25f, 0.16f), new Vector2(0f, 0.2f) }, 10, null, false);
            }

            foreach (float y in new[] { 0.2f, 0.6f })
            {
                using (bin.At(new Vector3(0f, y, 0f)))
                {
                    bin.Torus(_p.DarkTrim, 0.35f, 0.025f, 14, 3);
                }
            }

            Add("TrashBin", bin);

            var bags = new ProcMesh();
            for (int i = 0; i < 3; i++)
            {
                float a = i * 2.2f;
                using (bags.At(new Vector3(Mathf.Cos(a) * 0.25f, 0.24f, Mathf.Sin(a) * 0.25f), new Vector3(0f, i * 40f, 0f), new Vector3(1f, 0.85f, 1f)))
                {
                    bags.Sphere(_p.Black, 0.28f, 7, 5);
                    using (bags.At(new Vector3(0f, 0.27f, 0f)))
                    {
                        bags.Cylinder(_p.Black, 0.05f, 0.09f, 0.12f, 5, false);
                    }
                }
            }

            Add("TrashBags", bags);

            // Bench.
            var bench = new ProcMesh();
            foreach (float x in new[] { -0.75f, 0.75f })
            {
                using (bench.At(new Vector3(x, 0f, 0f)))
                {
                    bench.BevelBlock(_p.DarkMetal, new Vector3(0.1f, 0.42f, 0.5f), 0.02f);
                    using (bench.At(new Vector3(0f, 0.42f, -0.22f), new Vector3(-12f, 0f, 0f)))
                    {
                        bench.Box(_p.DarkMetal, new Vector3(0.08f, 0.5f, 0.06f));
                    }
                }
            }

            for (int i = 0; i < 3; i++)
            {
                using (bench.At(new Vector3(0f, 0.45f, -0.16f + i * 0.16f)))
                {
                    bench.BevelBox(_p.Wood, new Vector3(1.8f, 0.05f, 0.13f), 0.015f);
                }
            }

            for (int i = 0; i < 2; i++)
            {
                using (bench.At(new Vector3(0f, 0.68f + i * 0.17f, -0.26f), new Vector3(-12f, 0f, 0f)))
                {
                    bench.BevelBox(_p.Wood, new Vector3(1.8f, 0.12f, 0.05f), 0.015f);
                }
            }

            Add("Bench", bench);

            // Cafe table + chair + parasol table.
            var table = new ProcMesh();
            table.Cylinder(_p.DarkMetal, 0.25f, 0.2f, 0.05f, 10);
            table.Cylinder(_p.DarkMetal, 0.04f, 0.04f, 0.72f, 6);
            using (table.At(new Vector3(0f, 0.72f, 0f)))
            {
                table.Cylinder(_p.White, 0.42f, 0.42f, 0.05f, 12);
                using (table.At(new Vector3(0.1f, 0.05f, 0.05f)))
                {
                    table.Cylinder(_p.Red, 0.05f, 0.04f, 0.1f, 8); // cup
                }
            }

            Add("CafeTable", table);

            var chair = new ProcMesh();
            foreach (var (x, z) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) })
            {
                using (chair.At(new Vector3(x * 0.17f, 0.22f, z * 0.17f)))
                {
                    chair.Box(_p.DarkMetal, new Vector3(0.04f, 0.44f, 0.04f));
                }
            }

            using (chair.At(new Vector3(0f, 0.46f, 0f)))
            {
                chair.BevelBox(_p.Red, new Vector3(0.42f, 0.05f, 0.42f), 0.015f);
            }

            using (chair.At(new Vector3(0f, 0.72f, -0.19f), new Vector3(-8f, 0f, 0f)))
            {
                chair.BevelBox(_p.Red, new Vector3(0.42f, 0.45f, 0.04f), 0.015f);
            }

            Add("CafeChair", chair);

            var parasol = new ProcMesh();
            parasol.Cylinder(_p.White, 0.3f, 0.25f, 0.06f, 10);
            parasol.Cylinder(_p.DarkMetal, 0.035f, 0.035f, 2.2f, 6);
            using (parasol.At(new Vector3(0f, 0.72f, 0f)))
            {
                parasol.Cylinder(_p.White, 0.5f, 0.5f, 0.05f, 12);
            }

            using (parasol.At(new Vector3(0f, 1.85f, 0f)))
            {
                for (int i = 0; i < 8; i++)
                {
                    float a0 = i * 45f * Mathf.Deg2Rad, a1 = (i + 1) * 45f * Mathf.Deg2Rad;
                    var tri = new[] { new Vector2(0f, 0f), new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * 1.3f, new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * 1.3f };
                    using (parasol.At(new Vector3(0f, 0f, 0f), Quaternion.identity, new Vector3(1f, 1f, 1f)))
                    {
                        parasol.Extrude(i % 2 == 0 ? _p.Neons[0] : _p.White, tri, 0.04f);
                    }
                }

                using (parasol.At(new Vector3(0f, -0.25f, 0f)))
                {
                    parasol.Cylinder(_p.White, 1.3f, 0.05f, 0.27f, 8, false, false, false);
                }
            }

            Add("ParasolTable", parasol);

            // Delivery box stack + hand cart.
            var boxes = new ProcMesh();
            float stackY = 0f;
            for (int i = 0; i < 3; i++)
            {
                float s = 0.62f - i * 0.1f;
                using (boxes.At(new Vector3(random.Range(-0.05f, 0.05f), stackY, random.Range(-0.05f, 0.05f)), new Vector3(0f, random.Range(-15f, 15f), 0f)))
                {
                    boxes.BevelBlock(_p.Wood, new Vector3(s, s * 0.7f, s), 0.03f);
                    using (boxes.At(new Vector3(0f, s * 0.7f + 0.005f, 0f)))
                    {
                        boxes.Box(_p.Cream, new Vector3(s * 0.25f, 0.01f, s + 0.01f)); // tape
                    }
                }

                stackY += s * 0.7f;
            }

            Add("DeliveryBoxes", boxes);

            // Moped (delivery scooter).
            var moped = new ProcMesh();
            foreach (float x in new[] { -0.55f, 0.55f })
            {
                using (moped.At(new Vector3(x, 0.24f, 0f), new Vector3(90f, 0f, 0f)))
                {
                    moped.Cylinder(_p.Rubber, 0.24f, 0.24f, 0.12f, 10);
                    moped.Cylinder(_p.Chrome, 0.12f, 0.12f, 0.13f, 8);
                }
            }

            using (moped.At(new Vector3(0f, 0.45f, 0f)))
            {
                moped.BevelBox(_p.Walls[1], new Vector3(1.1f, 0.3f, 0.36f), 0.08f);
                using (moped.At(new Vector3(-0.2f, 0.25f, 0f)))
                {
                    moped.BevelBox(_p.Black, new Vector3(0.5f, 0.1f, 0.3f), 0.04f);
                }

                using (moped.At(new Vector3(-0.35f, 0.55f, 0f)))
                {
                    moped.BevelBox(_p.Red, new Vector3(0.42f, 0.42f, 0.42f), 0.04f); // delivery box
                }

                using (moped.At(new Vector3(0.5f, 0.1f, 0f), new Vector3(0f, 0f, 20f)))
                {
                    moped.Box(_p.Walls[1], new Vector3(0.1f, 0.7f, 0.3f));
                    using (moped.At(new Vector3(0f, 0.38f, 0f)))
                    {
                        moped.Box(_p.Chrome, new Vector3(0.05f, 0.05f, 0.6f));
                    }
                }
            }

            Add("Moped", moped);

            // Traffic cone, A-frame barrier, warning sign.
            var cone = new ProcMesh();
            cone.BevelBlock(_p.Black, new Vector3(0.5f, 0.06f, 0.5f), 0.02f);
            cone.Cylinder(Mat(Kit, "ConeOrange", Hex(0xFF7A1F), 0.4f), 0.2f, 0.04f, 0.72f, 10);
            using (cone.At(new Vector3(0f, 0.36f, 0f)))
            {
                cone.Cylinder(_p.White, 0.125f, 0.09f, 0.12f, 10);
            }

            Add("TrafficCone", cone);

            var barrier = new ProcMesh();
            foreach (float x in new[] { -0.6f, 0.6f })
            {
                using (barrier.At(new Vector3(x, 0.45f, 0f)))
                {
                    barrier.Box(_p.DarkMetal, new Vector3(0.05f, 0.9f, 0.4f));
                }
            }

            using (barrier.At(new Vector3(0f, 0.7f, 0f)))
            {
                KitParts.HazardBand(barrier, _p.Red, _p.White, 1.35f, 0.24f, 0.05f, 6);
            }

            using (barrier.At(new Vector3(0f, 0.95f, 0f)))
            {
                barrier.Sphere(Glow(Kit, "BeaconAmber", Hex(0xFFB21C), 3f), 0.07f, 6, 4);
            }

            Add("Barrier", barrier);

            // Hydrant, mailbox, newspaper box.
            var hydrant = new ProcMesh();
            hydrant.Cylinder(_p.Red, 0.16f, 0.14f, 0.6f, 8, false);
            using (hydrant.At(new Vector3(0f, 0.6f, 0f)))
            {
                hydrant.Lathe(_p.Red, new[] { new Vector2(0.17f, 0f), new Vector2(0.15f, 0.1f), new Vector2(0f, 0.18f) }, 8, null, false);
            }

            using (hydrant.At(new Vector3(0f, 0.42f, 0f), new Vector3(0f, 0f, 90f)))
            {
                hydrant.Cylinder(_p.Chrome, 0.06f, 0.06f, 0.42f, 6);
                using (hydrant.At(new Vector3(0f, -0.21f, 0f)))
                {
                    hydrant.Cylinder(_p.Chrome, 0.06f, 0.06f, 0.21f, 6);
                }
            }

            Add("Hydrant", hydrant);

            var mail = new ProcMesh();
            mail.Cylinder(_p.DarkMetal, 0.05f, 0.05f, 0.5f, 6);
            using (mail.At(new Vector3(0f, 0.5f, 0f)))
            {
                mail.BevelBlock(Mat(Kit, "MailBlue", Hex(0x2F5DB8), 0.4f), new Vector3(0.5f, 0.6f, 0.45f), 0.05f);
                using (mail.At(new Vector3(0f, 0.6f, 0f), new Vector3(0f, 0f, 90f)))
                {
                    mail.Cylinder(Mat(Kit, "MailBlue", Hex(0x2F5DB8), 0.4f), 0.225f, 0.225f, 0.5f, 10, true, true, true);
                }
            }

            Add("Mailbox", mail);

            var news = new ProcMesh();
            news.BevelBlock(_p.Walls[4], new Vector3(0.5f, 0.9f, 0.45f), 0.04f);
            using (news.At(new Vector3(0f, 0.65f, 0.23f)))
            {
                news.Box(_p.ShopGlow, new Vector3(0.38f, 0.28f, 0.02f));
            }

            Add("NewsBox", news);

            // Planter pot with flowering bush.
            var pot = new ProcMesh();
            pot.Lathe(_p.Concrete, new[] { new Vector2(0.22f, 0f), new Vector2(0.32f, 0.4f), new Vector2(0.34f, 0.46f), new Vector2(0.28f, 0.46f) }, 10, null, false);
            using (pot.At(new Vector3(0f, 0.36f, 0f)))
            {
                KitParts.Bush(pot, _p.Leaf, 0.7f, random);
                for (int i = 0; i < 4; i++)
                {
                    float a = i * 1.6f;
                    using (pot.At(new Vector3(Mathf.Cos(a) * 0.22f, 0.45f + (i % 2) * 0.1f, Mathf.Sin(a) * 0.22f)))
                    {
                        pot.Sphere(_p.Neons[i % 2 == 0 ? 0 : 3], 0.07f, 5, 3);
                    }
                }
            }

            Add("PotPlant", pot);

            // Glowing sandwich-board sign.
            var sandwich = new ProcMesh();
            foreach (float s in new[] { -1f, 1f })
            {
                using (sandwich.At(new Vector3(0f, 0.5f, s * 0.14f), new Vector3(s * 14f, 0f, 0f)))
                {
                    sandwich.BevelBox(_p.Wood, new Vector3(0.62f, 1f, 0.05f), 0.02f);
                    using (sandwich.At(new Vector3(0f, 0.05f, s * 0.03f)))
                    {
                        sandwich.Box(_p.SignBoard, new Vector3(0.5f, 0.75f, 0.02f));
                        using (sandwich.At(new Vector3(0f, 0.12f, s * 0.012f)))
                        {
                            sandwich.Box(_p.Neons[(int)(s + 1) % 4], new Vector3(0.36f, 0.08f, 0.01f));
                        }
                    }
                }
            }

            Add("SandwichSign", sandwich);

            // Wooden crate + drink crate + barrel.
            var crate = new ProcMesh();
            crate.BevelBlock(_p.Wood, new Vector3(0.7f, 0.6f, 0.7f), 0.04f);
            foreach (float s in new[] { -1f, 1f })
            {
                using (crate.At(new Vector3(0f, 0.3f, s * 0.355f)))
                {
                    crate.Box(Mat(Kit, "WoodDark", Hex(0x6E4A30), 0.2f), new Vector3(0.72f, 0.1f, 0.02f));
                }
            }

            Add("Crate", crate);

            var drinks = new ProcMesh();
            drinks.BevelBlock(_p.Walls[1], new Vector3(0.62f, 0.28f, 0.42f), 0.03f);
            for (int r = 0; r < 2; r++)
            {
                for (int c = 0; c < 3; c++)
                {
                    using (drinks.At(new Vector3(-0.2f + c * 0.2f, 0.28f, -0.1f + r * 0.2f)))
                    {
                        drinks.Cylinder(_p.Neons[(r + c) % 4 == 3 ? 0 : (r + c) % 4], 0.07f, 0.07f, 0.22f, 8);
                    }
                }
            }

            Add("DrinkCrate", drinks);

            var barrel = new ProcMesh();
            barrel.Lathe(_p.Walls[2], new[] { new Vector2(0f, 0f), new Vector2(0.3f, 0f), new Vector2(0.34f, 0.45f), new Vector2(0.3f, 0.9f), new Vector2(0f, 0.9f) }, 12, null, false);
            foreach (float y in new[] { 0.2f, 0.7f })
            {
                using (barrel.At(new Vector3(0f, y, 0f)))
                {
                    barrel.Torus(_p.DarkMetal, 0.33f, 0.025f, 14, 3);
                }
            }

            Add("Barrel", barrel);

            for (int v = 0; v < 2; v++)
            {
                Add("Taxi_" + v, Car(v == 0 ? _p.Taxi : _p.Walls[2], v == 0, false));
            }
        }

        /// <summary>Polish-pass props: food cart, claw machine, bicycle, flower cart (absorbable).</summary>
        private static void PolishProps(Result result, CampaignRandom random)
        {
            void Add(string name, ProcMesh pm) => result.Props[name] = Save(name, Usage.Absorbable, pm, result);

            // Food cart: wheeled cart, striped canopy, glowing menu, steam pot.
            var cart = new ProcMesh();
            foreach (float z in new[] { -0.45f, 0.45f })
            {
                using (cart.At(new Vector3(-0.4f, 0.25f, z), new Vector3(90f, 0f, 0f)))
                {
                    cart.Cylinder(_p.Rubber, 0.25f, 0.25f, 0.08f, 10);
                }
            }

            using (cart.At(new Vector3(0f, 0.4f, 0f)))
            {
                cart.BevelBlock(_p.Walls[3], new Vector3(1.5f, 0.75f, 0.85f), 0.05f);
                using (cart.At(new Vector3(0f, 0.38f, 0.43f)))
                {
                    cart.Box(_p.Neons[0], new Vector3(1.2f, 0.12f, 0.02f));
                }

                using (cart.At(new Vector3(0.35f, 0.75f, 0f)))
                {
                    cart.Cylinder(_p.Chrome, 0.2f, 0.18f, 0.28f, 10);
                }

                foreach (var (x, z) in new[] { (-0.7f, -0.38f), (0.7f, -0.38f), (0.7f, 0.38f), (-0.7f, 0.38f) })
                {
                    using (cart.At(new Vector3(x, 0.75f, z)))
                    {
                        cart.Box(_p.DarkMetal, new Vector3(0.04f, 1.0f, 0.04f));
                    }
                }

                using (cart.At(new Vector3(0f, 1.75f, -0.45f)))
                {
                    KitParts.Awning(cart, _p.Red, _p.Cream, 1.6f, 1.0f, 6, 8f);
                }
            }

            Add("FoodCart", cart);

            // Claw machine: glass cabinet with prizes, glowing marquee, control panel.
            var claw = new ProcMesh();
            claw.BevelBlock(_p.Walls[1], new Vector3(0.95f, 0.8f, 0.9f), 0.05f);
            using (claw.At(new Vector3(0f, 0.8f, 0f)))
            {
                claw.Box(_p.ShopGlow, new Vector3(0.85f, 0.9f, 0.8f));
                for (int i = 0; i < 5; i++)
                {
                    using (claw.At(new Vector3(-0.25f + (i % 3) * 0.25f, 0.12f, -0.15f + (i / 3) * 0.3f)))
                    {
                        claw.Sphere(_p.Neons[i % 4], 0.11f, 6, 4);
                    }
                }

                using (claw.At(new Vector3(0f, 0.9f, 0f)))
                {
                    claw.BevelBlock(_p.Walls[1], new Vector3(0.95f, 0.3f, 0.9f), 0.04f);
                    using (claw.At(new Vector3(0f, 0.15f, 0.46f)))
                    {
                        claw.Box(_p.Neons[3], new Vector3(0.8f, 0.18f, 0.02f));
                    }
                }
            }

            using (claw.At(new Vector3(0f, 0.75f, 0.5f), new Vector3(-20f, 0f, 0f)))
            {
                claw.BevelBox(_p.DarkTrim, new Vector3(0.8f, 0.08f, 0.25f), 0.02f);
                using (claw.At(new Vector3(-0.2f, 0.1f, 0f)))
                {
                    claw.Sphere(_p.Red, 0.05f, 5, 3);
                }
            }

            Add("ClawMachine", claw);

            // Bicycle: two wheels (tori), frame tubes, saddle, basket.
            var bike = new ProcMesh();
            foreach (float x in new[] { -0.55f, 0.55f })
            {
                using (bike.At(new Vector3(x, 0.36f, 0f), new Vector3(90f, 0f, 0f)))
                {
                    bike.Torus(_p.Black, 0.32f, 0.04f, 14, 4);
                }
            }

            Material frame = Mat(Kit, "BikeMint", Hex(0x5FD3B0), 0.4f);
            bike.Tube(frame, new[] { new Vector3(-0.55f, 0.36f, 0f), new Vector3(-0.1f, 0.75f, 0f), new Vector3(0.4f, 0.75f, 0f), new Vector3(0.55f, 0.36f, 0f) }, 0.03f, 5);
            bike.Tube(frame, new[] { new Vector3(-0.1f, 0.75f, 0f), new Vector3(0.05f, 0.36f, 0f), new Vector3(0.4f, 0.75f, 0f) }, 0.03f, 5);
            using (bike.At(new Vector3(-0.12f, 0.85f, 0f)))
            {
                bike.BevelBox(_p.Black, new Vector3(0.22f, 0.06f, 0.12f), 0.02f);
            }

            using (bike.At(new Vector3(0.62f, 0.85f, 0f)))
            {
                bike.Box(_p.Chrome, new Vector3(0.04f, 0.04f, 0.45f));
                using (bike.At(new Vector3(0.12f, -0.05f, 0f)))
                {
                    bike.BevelBox(_p.Wood, new Vector3(0.25f, 0.18f, 0.3f), 0.02f);
                }
            }

            Add("Bicycle", bike);

            // Flower cart: wooden cart with buckets of pink / yellow / white blooms.
            var flowers = new ProcMesh();
            foreach (float z in new[] { -0.42f, 0.42f })
            {
                using (flowers.At(new Vector3(0.45f, 0.28f, z), new Vector3(90f, 0f, 0f)))
                {
                    flowers.Cylinder(_p.Wood, 0.28f, 0.28f, 0.07f, 10);
                }
            }

            using (flowers.At(new Vector3(0f, 0.35f, 0f)))
            {
                flowers.BevelBlock(_p.Wood, new Vector3(1.4f, 0.4f, 0.8f), 0.04f);
                Material[] blooms = { Mat(Kit, "Blossom", Hex(0xF59AC4), 0.2f), _p.Hazard, _p.White, _p.Red };
                for (int i = 0; i < 6; i++)
                {
                    using (flowers.At(new Vector3(-0.45f + (i % 3) * 0.45f, 0.4f, -0.18f + (i / 3) * 0.36f)))
                    {
                        flowers.Cylinder(_p.Metal, 0.13f, 0.11f, 0.25f, 8);
                        using (flowers.At(new Vector3(0f, 0.32f, 0f)))
                        {
                            flowers.Sphere(blooms[i % blooms.Length], 0.17f, 6, 4);
                        }
                    }
                }
            }

            Add("FlowerCart", flowers);
        }

        // ------------------------------------------------------------------ city traffic (moving, never absorbable)

        private static void Traffic(Result result)
        {
            void Add(string name, ProcMesh pm) => result.Vehicles.Add(Save(name, Usage.Dynamic, pm, result));

            Add("TrafficTaxi", Car(_p.Taxi, true, true));
            Material[] paints =
            {
                Mat(Kit, "CarRed", Hex(0xE04A5A), 0.6f, 0.2f), Mat(Kit, "CarBlue", Hex(0x4C7FE0), 0.6f, 0.2f),
                Mat(Kit, "CarWhite", Hex(0xEDEFF5), 0.6f, 0.2f), Mat(Kit, "CarMint", Hex(0x5FD3B0), 0.6f, 0.2f),
            };
            for (int i = 0; i < paints.Length; i++)
            {
                Add("TrafficCar_" + i, Car(paints[i], false, true));
            }

            Add("TrafficVan", Van());
            Add("TrafficBus", Bus());
        }

        /// <summary>Sedan / taxi: chamfered body, tapered cabin, glass, wheels, lights (taxi: roof sign + checker band).
        /// ~3.6 m long. forwardZ = built facing +Z (moving traffic), otherwise along +X (parked prop).</summary>
        private static ProcMesh Car(Material paint, bool taxiTrim, bool forwardZ)
        {
            var car = new ProcMesh();
            using (car.At(Vector3.zero, new Vector3(0f, forwardZ ? -90f : 0f, 0f)))
            {
                foreach (float x in new[] { -1.15f, 1.15f })
                {
                    foreach (float z in new[] { -0.78f, 0.78f })
                    {
                        using (car.At(new Vector3(x, 0.34f, z), new Vector3(90f, 0f, 0f)))
                        {
                            car.Cylinder(_p.Rubber, 0.34f, 0.34f, 0.24f, 12);
                            car.Cylinder(_p.Chrome, 0.18f, 0.18f, 0.25f, 8);
                        }
                    }
                }

                using (car.At(new Vector3(0f, 0.75f, 0f)))
                {
                    car.BevelBox(paint, new Vector3(3.6f, 0.62f, 1.6f), 0.18f);
                    using (car.At(new Vector3(-0.15f, 0.6f, 0f)))
                    {
                        car.Extrude(paint, new[] { new Vector2(-1.0f, -0.72f), new Vector2(1.1f, -0.72f), new Vector2(1.1f, 0.72f), new Vector2(-1.0f, 0.72f) }, 0.62f, 0.22f);
                        foreach (float z in new[] { -0.67f, 0.67f })
                        {
                            using (car.At(new Vector3(0.05f, 0.32f, z)))
                            {
                                car.Box(_p.Glass, new Vector3(1.6f, 0.38f, 0.04f));
                            }
                        }

                        using (car.At(new Vector3(1.0f, 0.32f, 0f), new Vector3(0f, 0f, 30f)))
                        {
                            car.Box(_p.Glass, new Vector3(0.05f, 0.42f, 1.3f));
                        }

                        using (car.At(new Vector3(-0.93f, 0.32f, 0f), new Vector3(0f, 0f, -30f)))
                        {
                            car.Box(_p.Glass, new Vector3(0.05f, 0.4f, 1.3f));
                        }

                        if (taxiTrim)
                        {
                            using (car.At(new Vector3(0.05f, 0.62f, 0f)))
                            {
                                car.BevelBlock(_p.Neons[0], new Vector3(0.5f, 0.2f, 0.28f), 0.04f); // roof sign
                            }
                        }
                    }

                    Lights(car, 1.81f, 0.05f, 0.55f);
                    if (taxiTrim)
                    {
                        foreach (float z in new[] { -0.81f, 0.81f })
                        {
                            using (car.At(new Vector3(0f, -0.05f, z)))
                            {
                                KitParts.HazardBand(car, _p.Black, _p.Taxi, 2.6f, 0.12f, 0.02f, 13); // checker band
                            }
                        }
                    }
                }
            }

            return car;
        }

        /// <summary>Head lights (front, +X) and tail lights (back) of a vehicle built along +X.</summary>
        private static void Lights(ProcMesh pm, float halfLength, float y, float halfWidth)
        {
            foreach (float z in new[] { -halfWidth, halfWidth })
            {
                using (pm.At(new Vector3(halfLength, y, z), new Vector3(0f, 0f, 90f)))
                {
                    pm.Cylinder(_p.ShopGlow, 0.13f, 0.13f, 0.04f, 8);
                }

                using (pm.At(new Vector3(-halfLength, y, z)))
                {
                    pm.Box(Glow(Kit, "TailRed", Hex(0xFF2A3A), 2.5f), new Vector3(0.04f, 0.12f, 0.3f));
                }
            }
        }

        private static void Wheels(ProcMesh pm, float[] xs, float halfTrack, float radius)
        {
            foreach (float x in xs)
            {
                foreach (float z in new[] { -halfTrack, halfTrack })
                {
                    using (pm.At(new Vector3(x, radius, z), new Vector3(90f, 0f, 0f)))
                    {
                        pm.Cylinder(_p.Rubber, radius, radius, 0.28f, 12);
                        pm.Cylinder(_p.Chrome, radius * 0.5f, radius * 0.5f, 0.29f, 8);
                    }
                }
            }
        }

        /// <summary>Delivery van (~4.6 m): tall cargo box with a neon logo panel, sloped cab, side mirrors.</summary>
        private static ProcMesh Van()
        {
            var van = new ProcMesh();
            using (van.At(Vector3.zero, new Vector3(0f, -90f, 0f)))
            {
                Wheels(van, new[] { -1.5f, 1.45f }, 0.86f, 0.38f);
                using (van.At(new Vector3(-0.45f, 0.55f, 0f)))
                {
                    van.BevelBlock(_p.White, new Vector3(3.3f, 1.95f, 1.85f), 0.14f); // cargo box
                    foreach (float z in new[] { -0.94f, 0.94f })
                    {
                        using (van.At(new Vector3(0f, 1.05f, z)))
                        {
                            van.Box(_p.Walls[1], new Vector3(2.8f, 0.9f, 0.03f));
                            using (van.At(new Vector3(0f, 0f, Mathf.Sign(z) * 0.02f)))
                            {
                                van.Box(_p.Neons[2], new Vector3(1.6f, 0.16f, 0.02f));
                            }
                        }
                    }
                }

                using (van.At(new Vector3(1.55f, 0.55f, 0f)))
                {
                    van.Extrude(_p.Walls[1], new[] { new Vector2(-0.45f, -0.9f), new Vector2(0.55f, -0.9f), new Vector2(0.55f, 0.9f), new Vector2(-0.45f, 0.9f) }, 1.45f, 0.25f);
                    using (van.At(new Vector3(0.38f, 1.05f, 0f), new Vector3(0f, 0f, 25f)))
                    {
                        van.Box(_p.Glass, new Vector3(0.05f, 0.62f, 1.5f));
                    }

                    foreach (float z in new[] { -0.96f, 0.96f })
                    {
                        using (van.At(new Vector3(0.1f, 1.05f, z)))
                        {
                            van.Box(_p.Glass, new Vector3(0.6f, 0.5f, 0.03f));
                        }
                    }
                }

                Lights(van, 2.1f, 0.85f, 0.65f);
            }

            return van;
        }

        /// <summary>City bus (~8 m): long body, window band, destination sign, roof unit, three axles.</summary>
        private static ProcMesh Bus()
        {
            var bus = new ProcMesh();
            using (bus.At(Vector3.zero, new Vector3(0f, -90f, 0f)))
            {
                Wheels(bus, new[] { -2.7f, -1.8f, 2.6f }, 1.0f, 0.45f);
                using (bus.At(new Vector3(0f, 0.55f, 0f)))
                {
                    bus.BevelBlock(_p.Walls[2], new Vector3(8f, 2.5f, 2.2f), 0.2f);
                    foreach (float z in new[] { -1.11f, 1.11f })
                    {
                        using (bus.At(new Vector3(0.2f, 1.6f, z)))
                        {
                            bus.Box(_p.GlassLit, new Vector3(6.6f, 0.75f, 0.03f));
                        }

                        using (bus.At(new Vector3(0f, 0.55f, z)))
                        {
                            bus.Box(_p.Neons[0], new Vector3(7.2f, 0.08f, 0.02f));
                        }
                    }

                    using (bus.At(new Vector3(4.01f, 1.55f, 0f)))
                    {
                        bus.Box(_p.Glass, new Vector3(0.04f, 1.0f, 1.9f));
                        using (bus.At(new Vector3(0.01f, 0.72f, 0f)))
                        {
                            bus.Box(_p.Neons[3], new Vector3(0.03f, 0.25f, 1.4f)); // destination sign
                        }
                    }

                    using (bus.At(new Vector3(-0.8f, 2.5f, 0f)))
                    {
                        bus.BevelBlock(_p.Metal, new Vector3(2.2f, 0.3f, 1.4f), 0.06f);
                    }
                }

                Lights(bus, 4.02f, 0.85f, 0.8f);
            }

            return bus;
        }
    }
}
