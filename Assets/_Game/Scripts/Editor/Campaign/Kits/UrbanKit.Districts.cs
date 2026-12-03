using System;
using System.Collections.Generic;
using AlienDefense.EditorTools.TowerModels;
using UnityEngine;
using static AlienDefense.EditorTools.Campaign.CampaignAssets;

namespace AlienDefense.EditorTools.Campaign
{
    /// <summary>District models for the Level 04 city redesign (2026-11-10): every district gets buildings and props of
    /// its own so it reads at a glance from the gameplay camera - City Hospital, Central Park, Playground, Urban Farm,
    /// Commercial street (brand shops with rooftop icons), Residential houses, the central plaza and the quarantine
    /// checkpoint. Same rules as the rest of the kit: front = +Z, pivot = ground centre, shared materials, no lights
    /// (emission only), no transparency. Big readable shapes on the ROOF side because the camera looks down at ~50 deg.</summary>
    public static partial class UrbanKit
    {
        private static Material M(string name, int hex, float smooth = 0.25f, float metal = 0f) => Mat(Kit, name, Hex(hex), smooth, metal);

        private static Material G(string name, int hex, float intensity) => Glow(Kit, name, Hex(hex), intensity);

        private static void District(Result r, string name, ProcMesh pm) => r.District[name] = Save(name, Usage.Static, pm, r);

        private static void Prop(Result r, string name, ProcMesh pm) => r.Props[name] = Save(name, Usage.Absorbable, pm, r);

        private static GameObject SaveParts(Result r, string name, Usage usage, params Part[] parts)
        {
            foreach (Part part in parts)
            {
                r.Triangles += part.Mesh.TriangleCount;
            }

            return SavePrefab(Kit, name, usage, parts);
        }

        /// <summary>Upright cross in the XY plane (faces +Z), centred.</summary>
        private static void Cross(ProcMesh pm, Material m, float size, float bar, float depth)
        {
            pm.Box(m, new Vector3(size, bar, depth));
            pm.Box(m, new Vector3(bar, size, depth));
        }

        /// <summary>Flat cross lying on the XZ plane (seen from above), bottom at y = 0.</summary>
        private static void FlatCross(ProcMesh pm, Material m, float size, float bar, float height)
        {
            using (pm.At(new Vector3(0f, height * 0.5f, 0f)))
            {
                pm.Box(m, new Vector3(size, height, bar));
                pm.Box(m, new Vector3(bar, height, size));
            }
        }

        private static void Districts(Result r, CampaignRandom random)
        {
            HospitalModels(r, random);
            ParkModels(r, random);
            PlaygroundModels(r, random);
            FarmModels(r, random);
            CommercialModels(r, random);
            ResidentialModels(r, random);
            PlazaModels(r, random);
            OverhaulModels(r, random);
        }

        // =================================================================== OVERHAUL (2026-11-10): mall, market hall, shed,
        // climbing frame, fitness station, energy pylon

        private static void OverhaulModels(Result r, CampaignRandom random)
        {
            Material white = M("HospitalWhite", 0xF5F7FA, 0.35f);
            Material glass = M("HospitalGlass", 0x7FC4EE, 0.9f, 0.1f);
            Material mallWall = M("MallWall", 0xE9E1F2, 0.3f);
            Material mallAccent = M("MallAccent", 0x6B4FD8, 0.35f);
            Material cyanGlow = _p.Neons[2];
            Material pinkGlow = _p.Neons[0];

            // ---- Shopping centre (22 x 12 m, 2 floors, ~9 m): two wings + glass atrium, canopy, signage, rooftop plant
            var mall = new ProcMesh();
            const float mw = 22f, md = 12f, fl = 4.1f;
            mall.BevelBlock(_p.Concrete, new Vector3(mw + 0.6f, 0.3f, md + 0.6f), 0.06f);
            using (mall.At(new Vector3(0f, 0.3f, 0f)))
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    using (mall.At(new Vector3(side * (mw * 0.5f - 4.25f), 0f, 0f)))
                    {
                        mall.BevelBlock(mallWall, new Vector3(8.5f, fl * 2f, md), 0.08f);
                        using (mall.At(new Vector3(0f, fl, 0f)))
                        {
                            mall.BevelBox(mallAccent, new Vector3(8.6f, 0.28f, md + 0.1f), 0.04f);
                        }

                        for (int f = 0; f < 2; f++)
                        {
                            using (mall.At(new Vector3(0f, f * fl + (f == 0 ? 1.6f : 1.9f), md * 0.5f)))
                            {
                                KitParts.Window(mall, _p.DarkTrim, f == 0 ? _p.ShopGlow : glass, 7.2f, f == 0 ? 2.6f : 2.2f, 4, 0, false, 0.12f);
                            }
                        }

                        using (mall.At(new Vector3(0f, 2.95f, md * 0.5f)))
                        {
                            KitParts.Awning(mall, side < 0f ? _p.Red : mallAccent, _p.White, 8f, 1.2f, 9);
                        }

                        using (mall.At(new Vector3(0f, fl * 2f, 0f)))
                        {
                            KitParts.Parapet(mall, mallWall, _p.Trim, _p.Roofs[0], 8.5f, md, 0.5f);
                            using (mall.At(new Vector3(-1.5f, 0f, -2f)))
                            {
                                KitParts.ACUnit(mall, _p.Metal, _p.DarkMetal, 1.4f);
                            }

                            using (mall.At(new Vector3(2f, 0f, -1.5f)))
                            {
                                KitParts.WaterTank(mall, _p.Metal, _p.DarkMetal, 0.7f, 1.0f);
                            }
                        }
                    }
                }

                // atrium: tall glass box with a chrome frame, revolving-door entrance, big lit sign and logo ring
                mall.BevelBlock(glass, new Vector3(5f, fl * 2f + 1.6f, md - 1f), 0.06f);
                for (int i = 0; i <= 4; i++)
                {
                    using (mall.At(new Vector3(-2.5f + i * 1.25f, 0f, (md - 1f) * 0.5f + 0.02f)))
                    {
                        mall.Box(_p.Chrome, new Vector3(0.1f, fl * 2f + 1.6f, 0.1f));
                    }
                }

                using (mall.At(new Vector3(0f, fl * 2f + 1.6f, 0f)))
                {
                    mall.BevelBlock(mallAccent, new Vector3(5.4f, 0.3f, md - 0.6f), 0.05f);
                    using (mall.At(new Vector3(0f, 0.3f, (md - 1f) * 0.5f - 0.6f)))
                    {
                        mall.BevelBox(_p.SignBoard, new Vector3(4.6f, 1.6f, 0.3f), 0.06f);
                        using (mall.At(new Vector3(0f, 0f, 0.18f)))
                        {
                            mall.Torus(pinkGlow, 0.55f, 0.09f, 18, 5);
                            for (int k = 0; k < 4; k++)
                            {
                                using (mall.At(new Vector3(0.9f + k * 0.35f, 0f, 0f)))
                                {
                                    mall.Box(_p.NeonWhite, new Vector3(0.22f, 0.6f, 0.04f));
                                }
                            }
                        }
                    }
                }

                using (mall.At(new Vector3(0f, 0f, (md - 1f) * 0.5f + 0.05f)))
                {
                    KitParts.Door(mall, _p.Chrome, glass, _p.ShopGlow, _p.Chrome, 2.4f, 2.8f);
                }

                // entrance canopy on two pillars
                using (mall.At(new Vector3(0f, 3.4f, md * 0.5f + 1.6f)))
                {
                    mall.BevelBox(white, new Vector3(6.4f, 0.25f, 3.2f), 0.06f);
                    using (mall.At(new Vector3(0f, -0.15f, 1.55f)))
                    {
                        mall.Box(cyanGlow, new Vector3(6.2f, 0.08f, 0.06f));
                    }
                }

                foreach (float x in new[] { -2.9f, 2.9f })
                {
                    using (mall.At(new Vector3(x, 0f, md * 0.5f + 3f)))
                    {
                        mall.Cylinder(_p.Chrome, 0.16f, 0.16f, 3.4f, 10);
                    }
                }
            }

            District(r, "Mall", mall);

            // ---- Covered market hall (14 x 7 m): columns, tinted gable roof, two rows of stalls with produce, lanterns
            var hall = new ProcMesh();
            Material hallRoof = M("MarketRoof", 0x3FA36A, 0.35f);
            hall.BevelBlock(M("PlazaStone", 0xD7CDBF, 0.2f), new Vector3(14.4f, 0.2f, 7.4f), 0.04f);
            for (int i = 0; i < 6; i++)
            {
                foreach (float z in new[] { -3.3f, 3.3f })
                {
                    using (hall.At(new Vector3(-6.8f + i * 2.72f, 0.2f, z)))
                    {
                        hall.Cylinder(_p.DarkMetal, 0.13f, 0.13f, 3.6f, 8);
                    }
                }
            }

            using (hall.At(new Vector3(0f, 3.8f, 0f)))
            {
                hall.Box(_p.DarkMetal, new Vector3(14.2f, 0.18f, 7f));
                using (hall.At(new Vector3(0f, 0.09f, 0f)))
                {
                    hall.GableRoof(hallRoof, _p.White, new Vector3(15f, 1.9f, 8f), 0.12f, 0.2f);
                }
            }

            Material[] produce = { M("Tomato", 0xE8423A, 0.45f), M("Orange", 0xFFA21F, 0.4f), M("AppleGreen", 0x9BD34A, 0.4f), M("Banana", 0xFFE04A, 0.4f), M("Eggplant", 0x6A3F9A, 0.5f) };
            foreach (float z in new[] { -1.9f, 1.9f })
            {
                for (int i = 0; i < 4; i++)
                {
                    using (hall.At(new Vector3(-5.1f + i * 3.4f, 0.2f, z)))
                    {
                        hall.BevelBlock(_p.Wood, new Vector3(2.6f, 0.85f, 1.1f), 0.04f);
                        for (int k = 0; k < 8; k++)
                        {
                            using (hall.At(new Vector3(-1.05f + (k % 4) * 0.7f, 0.95f, -0.25f + (k / 4) * 0.5f)))
                            {
                                hall.Sphere(produce[(i + k + (z > 0 ? 2 : 0)) % produce.Length], 0.14f, 6, 4);
                            }
                        }
                    }
                }
            }

            for (int i = 0; i < 5; i++)
            {
                using (hall.At(new Vector3(-5.6f + i * 2.8f, 3.2f, 0f)))
                {
                    hall.Tube(_p.DarkMetal, new[] { Vector3.zero, Vector3.up * 0.6f }, 0.02f, 3);
                    hall.Sphere(i % 2 == 0 ? _p.Neons[3] : pinkGlow, 0.22f, 8, 5);
                }
            }

            District(r, "MarketHall", hall);

            // ---- Garden / tool shed (2.6 x 2.2 m)
            var shed = new ProcMesh();
            Material shedWall = M("ShedWood", 0x8FB3A0, 0.25f);
            shed.BevelBlock(_p.Concrete, new Vector3(2.8f, 0.15f, 2.4f), 0.03f);
            using (shed.At(new Vector3(0f, 0.15f, 0f)))
            {
                shed.BevelBlock(shedWall, new Vector3(2.6f, 1.9f, 2.2f), 0.04f);
                for (int i = 0; i < 6; i++)
                {
                    using (shed.At(new Vector3(-1.1f + i * 0.44f, 0.95f, 1.11f)))
                    {
                        shed.Box(M("ShedWoodDark", 0x6F9282, 0.25f), new Vector3(0.05f, 1.9f, 0.03f)); // board seams
                    }
                }

                using (shed.At(new Vector3(0.6f, 0f, 1.12f)))
                {
                    KitParts.Door(shed, _p.White, M("ShedDoor", 0xC2453A, 0.3f), _p.Glass, _p.Chrome, 0.8f, 1.6f);
                }

                using (shed.At(new Vector3(-0.6f, 1.25f, 1.12f)))
                {
                    KitParts.Window(shed, _p.White, _p.Glass, 0.6f, 0.5f, 1, 1, true, 0.05f);
                }

                using (shed.At(new Vector3(0f, 1.9f, 0f)))
                {
                    shed.GableRoof(_p.RoofRed, shedWall, new Vector3(3.0f, 0.9f, 2.7f), 0.08f, 0.12f);
                }
            }

            District(r, "Shed", shed);

            // ---- Climbing frame: dome of colourful bars round a central pole + a cargo net platform
            var frame = new ProcMesh();
            Material[] bars = { M("PlayYellow", 0xFFC93C, 0.35f), M("PlayPink", 0xFF6FB5, 0.35f), M("PlayCyan", 0x3FD0E8, 0.35f), M("PlayOrange", 0xFF8A3C, 0.35f) };
            const int arcs = 8;
            for (int i = 0; i < arcs; i++)
            {
                float a = i * Mathf.PI * 2f / arcs;
                var arc = new List<Vector3>();
                for (int k = 0; k <= 8; k++)
                {
                    float t = k / 8f * Mathf.PI * 0.5f;
                    arc.Add(new Vector3(Mathf.Cos(a) * Mathf.Cos(t) * 2.1f, Mathf.Sin(t) * 2.3f, Mathf.Sin(a) * Mathf.Cos(t) * 2.1f));
                }

                frame.Tube(bars[i % bars.Length], arc, 0.06f, 6);
            }

            foreach (float h in new[] { 0.8f, 1.6f })
            {
                float rr = 2.1f * Mathf.Cos(Mathf.Asin(h / 2.3f));
                using (frame.At(new Vector3(0f, h, 0f)))
                {
                    frame.Torus(bars[h < 1f ? 2 : 1], rr, 0.05f, 24, 5);
                }
            }

            frame.Cylinder(_p.Chrome, 0.08f, 0.08f, 2.7f, 8);
            using (frame.At(new Vector3(0f, 2.7f, 0f)))
            {
                frame.Sphere(bars[0], 0.2f, 8, 5);
            }

            District(r, "ClimbingFrame", frame);

            // ---- Outdoor fitness station: pull-up bars, parallel bars, a sit-up bench
            var gym = new ProcMesh();
            Material gymMetal = M("GymGreen", 0x3FA36A, 0.5f, 0.4f);
            foreach (float x in new[] { -2.2f, -0.6f })
            {
                using (gym.At(new Vector3(x, 0f, 0f)))
                {
                    gym.Cylinder(gymMetal, 0.07f, 0.07f, 2.4f, 8);
                }
            }

            gym.Tube(_p.Chrome, new[] { new Vector3(-2.2f, 2.3f, 0f), new Vector3(-0.6f, 2.3f, 0f) }, 0.04f, 6);
            foreach (float z in new[] { -0.3f, 0.3f })
            {
                gym.Tube(_p.Chrome, new[] { new Vector3(0.4f, 1.1f, z), new Vector3(2.0f, 1.1f, z) }, 0.04f, 6);
                foreach (float x in new[] { 0.4f, 2.0f })
                {
                    using (gym.At(new Vector3(x, 0f, z)))
                    {
                        gym.Cylinder(gymMetal, 0.05f, 0.05f, 1.1f, 6);
                    }
                }
            }

            using (gym.At(new Vector3(1.2f, 0.45f, 1.3f), new Vector3(-12f, 0f, 0f)))
            {
                gym.BevelBox(_p.Wood, new Vector3(1.6f, 0.08f, 0.45f), 0.02f);
            }

            gym.BevelBlock(M("RubberMat", 0x3F7F8A, 0.1f), new Vector3(5.2f, 0.04f, 3.4f), 0.02f);
            District(r, "FitnessStation", gym);

            // ---- Energy pylon (base forecourt / plaza): stepped base, slim column, glowing cyan rings and cap
            var pylon = new ProcMesh();
            pylon.NGon(_p.DarkMetal, 0.55f, 0.3f, 6, 0.05f);
            using (pylon.At(new Vector3(0f, 0.3f, 0f)))
            {
                pylon.Cylinder(_p.Metal, 0.22f, 0.16f, 2.2f, 8, false);
                foreach (float y in new[] { 0.7f, 1.3f, 1.9f })
                {
                    using (pylon.At(new Vector3(0f, y, 0f)))
                    {
                        pylon.Torus(cyanGlow, 0.24f, 0.04f, 14, 4);
                    }
                }

                using (pylon.At(new Vector3(0f, 2.2f, 0f)))
                {
                    pylon.Sphere(cyanGlow, 0.2f, 8, 5);
                }
            }

            District(r, "EnergyPylon", pylon);
        }

        // =================================================================== HOSPITAL

        private static void HospitalModels(Result r, CampaignRandom random)
        {
            Material white = M("HospitalWhite", 0xF5F7FA, 0.35f);
            Material blue = M("HospitalBlue", 0x2F7FD8, 0.4f);
            Material cyan = M("HospitalCyan", 0x5FD6E8, 0.35f);
            Material glass = M("HospitalGlass", 0x7FC4EE, 0.9f, 0.1f);
            Material red = G("MedicalRed", 0xFF3B4E, 2.4f);
            Material pad = M("HelipadAsphalt", 0x3A3F52, 0.15f);
            Material amber = G("PadLight", 0xFFC857, 3f);

            // ---- City Hospital (16 x 10 m, 3 floors + entrance wing + helipad, ~10.5 m)
            var h = new ProcMesh();
            const float w = 16f, d = 10f, floor = 3.1f;
            const int floors = 3;
            float H = floor * floors;
            h.BevelBlock(_p.Concrete, new Vector3(w + 0.6f, 0.3f, d + 0.6f), 0.06f);
            using (h.At(new Vector3(0f, 0.3f, 0f)))
            {
                h.BevelBlock(white, new Vector3(w, H, d), 0.08f);
                for (int f = 1; f < floors; f++)
                {
                    using (h.At(new Vector3(0f, f * floor, 0f)))
                    {
                        h.BevelBox(cyan, new Vector3(w + 0.14f, 0.2f, d + 0.14f), 0.04f);
                    }
                }

                // window grid front / back (the entrance wing covers the ground floor centre at the front)
                foreach (float side in new[] { 1f, -1f })
                {
                    for (int f = 0; f < floors; f++)
                    {
                        for (int i = 0; i < 6; i++)
                        {
                            float x = -w * 0.5f + 1.5f + i * (w - 3f) / 5f;
                            if (side > 0f && f == 0 && Mathf.Abs(x) < 4.2f)
                            {
                                continue;
                            }

                            using (h.At(new Vector3(x, f * floor + 1.65f, side * d * 0.5f), new Vector3(0f, side > 0f ? 0f : 180f, 0f)))
                            {
                                KitParts.Window(h, blue, (i + f) % 3 == 0 ? _p.GlassLit : glass, 1.55f, 1.5f, 1, 0, true, 0.1f);
                            }
                        }
                    }
                }

                foreach (float side in new[] { 1f, -1f })
                {
                    for (int f = 0; f < floors; f++)
                    {
                        for (int i = 0; i < 3; i++)
                        {
                            float z = -d * 0.5f + 2f + i * (d - 4f) / 2f;
                            using (h.At(new Vector3(side * w * 0.5f, f * floor + 1.65f, z), new Vector3(0f, side * 90f, 0f)))
                            {
                                KitParts.Window(h, blue, glass, 1.4f, 1.5f, 1, 0, true, 0.1f);
                            }
                        }
                    }
                }

                // blue glass stair tower on the right front corner, taller than the roof, with a cross blade sign
                using (h.At(new Vector3(w * 0.5f - 1.4f, 0f, d * 0.5f - 0.9f)))
                {
                    h.BevelBlock(glass, new Vector3(2.4f, H + 1.6f, 2.4f), 0.06f);
                    for (int f = 1; f <= floors; f++)
                    {
                        using (h.At(new Vector3(0f, f * floor, 0f)))
                        {
                            h.BevelBox(blue, new Vector3(2.5f, 0.16f, 2.5f), 0.03f);
                        }
                    }

                    using (h.At(new Vector3(0f, H + 1.6f, 0f)))
                    {
                        h.BevelBlock(blue, new Vector3(2.7f, 0.25f, 2.7f), 0.05f);
                    }

                    using (h.At(new Vector3(0f, H - 0.4f, 1.32f)))
                    {
                        h.Box(white, new Vector3(1.9f, 1.9f, 0.1f));
                        using (h.At(new Vector3(0f, 0f, 0.08f)))
                        {
                            Cross(h, red, 1.5f, 0.45f, 0.08f);
                        }
                    }
                }

                // big medical emblem high on the facade (white disc + glowing red cross)
                using (h.At(new Vector3(-1.5f, H - 1.1f, d * 0.5f + 0.06f), new Vector3(90f, 0f, 0f)))
                {
                    h.Cylinder(white, 1.15f, 1.15f, 0.12f, 20);
                }

                using (h.At(new Vector3(-1.5f, H - 1.1f, d * 0.5f + 0.2f)))
                {
                    Cross(h, red, 1.5f, 0.46f, 0.1f);
                }

                // entrance wing + emergency canopy
                using (h.At(new Vector3(0f, 0f, d * 0.5f + 1.6f)))
                {
                    h.BevelBlock(cyan, new Vector3(8f, 3.7f, 3.4f), 0.07f);
                    using (h.At(new Vector3(0f, 3.7f, 0f)))
                    {
                        KitParts.Parapet(h, white, white, _p.Roofs[0], 8.1f, 3.5f, 0.35f, 0.18f);
                    }

                    using (h.At(new Vector3(0f, 1.35f, 1.71f)))
                    {
                        KitParts.Window(h, _p.Chrome, _p.ShopGlow, 3.4f, 2.5f, 3, 0, false, 0.12f); // sliding glass doors
                    }

                    foreach (float x in new[] { -3f, 3f })
                    {
                        using (h.At(new Vector3(x, 1.7f, 1.71f)))
                        {
                            KitParts.Window(h, blue, glass, 1.2f, 1.6f, 0, 0, true, 0.1f);
                        }
                    }

                    using (h.At(new Vector3(0f, 3.1f, 1.76f)))
                    {
                        h.Box(red, new Vector3(7.6f, 0.34f, 0.08f)); // EMERGENCY band
                        for (int i = 0; i < 9; i++)
                        {
                            using (h.At(new Vector3(-2.4f + i * 0.6f, 0f, 0.05f)))
                            {
                                h.Box(_p.NeonWhite, new Vector3(0.36f, 0.18f, 0.04f)); // "lettering"
                            }
                        }
                    }

                    using (h.At(new Vector3(0f, 3.3f, 3.4f)))
                    {
                        h.BevelBox(white, new Vector3(6.4f, 0.26f, 3.6f), 0.06f);
                        using (h.At(new Vector3(0f, 0.14f, 0f)))
                        {
                            FlatCross(h, red, 1.6f, 0.45f, 0.06f); // canopy roof cross (reads from above)
                        }
                    }

                    foreach (float x in new[] { -2.9f, 2.9f })
                    {
                        using (h.At(new Vector3(x, 0f, 5f)))
                        {
                            h.Cylinder(white, 0.17f, 0.17f, 3.2f, 10);
                        }
                    }

                    // sign board on the wing roof
                    using (h.At(new Vector3(0f, 4.55f, 1.4f)))
                    {
                        h.BevelBox(white, new Vector3(6.2f, 1.1f, 0.25f), 0.05f);
                        using (h.At(new Vector3(-2.3f, 0f, 0.15f)))
                        {
                            Cross(h, red, 0.8f, 0.24f, 0.08f);
                        }

                        for (int i = 0; i < 8; i++)
                        {
                            using (h.At(new Vector3(-1.4f + i * 0.5f, 0f, 0.15f)))
                            {
                                h.Box(blue, new Vector3(0.34f, 0.5f, 0.06f));
                            }
                        }
                    }
                }

                // roof: parapet, helipad, AC units
                using (h.At(new Vector3(0f, H, 0f)))
                {
                    h.BevelBlock(blue, new Vector3(w + 0.3f, 0.25f, d + 0.3f), 0.05f);
                    using (h.At(new Vector3(0f, 0.25f, 0f)))
                    {
                        KitParts.Parapet(h, white, blue, _p.Roofs[0], w, d, 0.5f);
                        using (h.At(new Vector3(-2.6f, 0f, -0.2f)))
                        {
                            h.Cylinder(pad, 3.7f, 3.7f, 0.12f, 24);
                            h.Cylinder(_p.White, 3.45f, 3.45f, 0.14f, 24);
                            h.Cylinder(pad, 3.15f, 3.15f, 0.16f, 24);
                            using (h.At(new Vector3(0f, 0.17f, 0f)))
                            {
                                foreach (float x in new[] { -0.75f, 0.75f })
                                {
                                    using (h.At(new Vector3(x, 0.02f, 0f)))
                                    {
                                        h.Box(_p.White, new Vector3(0.4f, 0.04f, 2.4f));
                                    }
                                }

                                using (h.At(new Vector3(0f, 0.02f, 0f)))
                                {
                                    h.Box(_p.White, new Vector3(1.5f, 0.04f, 0.4f));
                                }
                            }

                            for (int i = 0; i < 8; i++)
                            {
                                float a = i * Mathf.PI / 4f;
                                using (h.At(new Vector3(Mathf.Cos(a) * 3.55f, 0.18f, Mathf.Sin(a) * 3.55f)))
                                {
                                    h.Sphere(amber, 0.12f, 6, 4);
                                }
                            }
                        }

                        foreach (float x in new[] { 3.2f, 5.4f })
                        {
                            using (h.At(new Vector3(x, 0f, -2.6f)))
                            {
                                KitParts.ACUnit(h, _p.Metal, _p.DarkMetal, 1.3f);
                            }
                        }

                        using (h.At(new Vector3(4.2f, 0f, 1.6f)))
                        {
                            FlatCross(h, red, 2.6f, 0.8f, 0.1f); // second roof cross for the top-down camera
                        }
                    }
                }
            }

            District(r, "Hospital", h);

            // ---- Ambulance (parked, absorbable) - built along +X like the other parked cars
            var amb = new ProcMesh();
            Wheels(amb, new[] { -1.4f, 1.35f }, 0.82f, 0.36f);
            using (amb.At(new Vector3(-0.45f, 0.5f, 0f)))
            {
                amb.BevelBlock(white, new Vector3(3.0f, 2.0f, 1.9f), 0.12f);
                foreach (float z in new[] { -0.96f, 0.96f })
                {
                    using (amb.At(new Vector3(0f, 0.7f, z)))
                    {
                        amb.Box(red, new Vector3(3.02f, 0.26f, 0.03f));
                    }

                    using (amb.At(new Vector3(-0.2f, 1.35f, z * 1.01f), new Vector3(0f, z > 0f ? 0f : 180f, 0f)))
                    {
                        Cross(amb, red, 0.7f, 0.22f, 0.03f);
                    }
                }

                using (amb.At(new Vector3(-0.2f, 2.0f, 0f)))
                {
                    FlatCross(amb, red, 1.2f, 0.36f, 0.03f);
                }

                using (amb.At(new Vector3(-1.5f, 1.0f, 0f), new Vector3(0f, -90f, 0f)))
                {
                    amb.Box(_p.DarkTrim, new Vector3(0.04f, 1.6f, 0.04f)); // rear door split
                }
            }

            using (amb.At(new Vector3(1.75f, 0.5f, 0f)))
            {
                amb.BevelBlock(white, new Vector3(1.5f, 1.45f, 1.85f), 0.14f);
                using (amb.At(new Vector3(0.62f, 1.05f, 0f), new Vector3(0f, 0f, -18f)))
                {
                    amb.Box(_p.Glass, new Vector3(0.06f, 0.6f, 1.6f));
                }

                foreach (float z in new[] { -0.93f, 0.93f })
                {
                    using (amb.At(new Vector3(0.05f, 1.05f, z)))
                    {
                        amb.Box(_p.Glass, new Vector3(0.8f, 0.5f, 0.03f));
                    }
                }
            }

            using (amb.At(new Vector3(1.05f, 2.52f, 0f)))
            {
                amb.BevelBox(_p.DarkTrim, new Vector3(0.36f, 0.12f, 1.5f), 0.03f);
                using (amb.At(new Vector3(0f, 0.11f, -0.4f)))
                {
                    amb.BevelBox(red, new Vector3(0.3f, 0.16f, 0.62f), 0.04f);
                }

                using (amb.At(new Vector3(0f, 0.11f, 0.4f)))
                {
                    amb.BevelBox(G("SirenBlue", 0x3F8BFF, 3f), new Vector3(0.3f, 0.16f, 0.62f), 0.04f);
                }
            }

            foreach (float z in new[] { -0.65f, 0.65f })
            {
                using (amb.At(new Vector3(2.52f, 0.95f, z), new Vector3(0f, 0f, 90f)))
                {
                    amb.Cylinder(_p.ShopGlow, 0.13f, 0.13f, 0.04f, 8);
                }

                using (amb.At(new Vector3(-1.97f, 1.2f, z)))
                {
                    amb.Box(red, new Vector3(0.04f, 0.3f, 0.2f));
                }
            }

            Prop(r, "Ambulance", amb);

            // ---- Medical props
            var crate = new ProcMesh();
            crate.BevelBlock(white, new Vector3(0.72f, 0.46f, 0.5f), 0.05f);
            using (crate.At(new Vector3(0f, 0.46f, 0f)))
            {
                FlatCross(crate, red, 0.36f, 0.11f, 0.02f);
            }

            using (crate.At(new Vector3(0f, 0.25f, 0.26f)))
            {
                Cross(crate, red, 0.26f, 0.08f, 0.02f);
            }

            foreach (float x in new[] { -0.39f, 0.39f })
            {
                using (crate.At(new Vector3(x, 0.32f, 0f)))
                {
                    crate.Box(_p.DarkMetal, new Vector3(0.05f, 0.06f, 0.24f));
                }
            }

            Prop(r, "MedCrate", crate);

            var chair = new ProcMesh();
            Material seat = M("WheelchairSeat", 0x2F6FD8, 0.3f);
            foreach (float z in new[] { -0.3f, 0.3f })
            {
                using (chair.At(new Vector3(-0.05f, 0.33f, z), new Vector3(90f, 0f, 0f)))
                {
                    chair.Torus(_p.Rubber, 0.3f, 0.035f, 18, 5);
                    chair.Torus(_p.Chrome, 0.24f, 0.015f, 14, 4);
                }

                using (chair.At(new Vector3(0.38f, 0.07f, z * 0.85f)))
                {
                    chair.Sphere(_p.Rubber, 0.07f, 6, 4);
                }
            }

            using (chair.At(new Vector3(0.1f, 0.5f, 0f)))
            {
                chair.BevelBox(seat, new Vector3(0.48f, 0.08f, 0.5f), 0.02f);
            }

            using (chair.At(new Vector3(-0.15f, 0.78f, 0f), new Vector3(0f, 0f, 8f)))
            {
                chair.BevelBox(seat, new Vector3(0.07f, 0.5f, 0.5f), 0.02f);
            }

            foreach (float z in new[] { -0.26f, 0.26f })
            {
                chair.Tube(_p.Chrome, new[] { new Vector3(-0.2f, 1.05f, z), new Vector3(-0.15f, 0.5f, z), new Vector3(0.38f, 0.5f, z), new Vector3(0.38f, 0.1f, z) }, 0.02f, 5);
            }

            Prop(r, "Wheelchair", chair);

            var tanks = new ProcMesh();
            tanks.BevelBlock(_p.DarkMetal, new Vector3(0.9f, 0.08f, 0.45f), 0.02f);
            Material tankGreen = M("OxygenGreen", 0x3FBF7A, 0.5f, 0.3f);
            for (int i = 0; i < 3; i++)
            {
                using (tanks.At(new Vector3(-0.28f + i * 0.28f, 0.08f, 0f)))
                {
                    tanks.Cylinder(tankGreen, 0.12f, 0.12f, 0.85f, 10);
                    using (tanks.At(new Vector3(0f, 0.85f, 0f)))
                    {
                        tanks.Sphere(_p.White, 0.12f, 8, 4);
                        tanks.Cylinder(_p.Chrome, 0.04f, 0.04f, 0.2f, 6);
                    }
                }
            }

            Prop(r, "OxygenTanks", tanks);

            // ---- Guard booth + barrier arm (hospital gate / checkpoint)
            var booth = new ProcMesh();
            booth.BevelBlock(_p.Concrete, new Vector3(2.4f, 0.2f, 2.4f), 0.04f);
            using (booth.At(new Vector3(0f, 0.2f, 0f)))
            {
                booth.BevelBlock(white, new Vector3(2f, 1.0f, 2f), 0.05f);
                using (booth.At(new Vector3(0f, 1.0f, 0f)))
                {
                    booth.Box(glass, new Vector3(1.9f, 1.1f, 1.9f));
                    foreach (float x in new[] { -0.95f, 0.95f })
                    {
                        foreach (float z in new[] { -0.95f, 0.95f })
                        {
                            using (booth.At(new Vector3(x, 0.55f, z)))
                            {
                                booth.Box(blue, new Vector3(0.12f, 1.1f, 0.12f));
                            }
                        }
                    }

                    using (booth.At(new Vector3(0f, 1.1f, 0f)))
                    {
                        booth.BevelBlock(blue, new Vector3(2.6f, 0.22f, 2.6f), 0.05f);
                    }
                }
            }

            using (booth.At(new Vector3(1.6f, 0f, 0.4f)))
            {
                booth.BevelBlock(_p.DarkMetal, new Vector3(0.35f, 1.0f, 0.35f), 0.04f);
                using (booth.At(new Vector3(2.1f, 0.95f, 0f)))
                {
                    KitParts.HazardBand(booth, _p.Red, _p.White, 4.0f, 0.14f, 0.12f, 9);
                }
            }

            District(r, "GuardBooth", booth);

            // ---- Medical tent (quarantine checkpoint)
            var tent = new ProcMesh();
            Material canvas = M("TentCanvas", 0xEEF1EC, 0.15f);
            tent.BevelBlock(canvas, new Vector3(4f, 1.7f, 4f), 0.04f);
            using (tent.At(new Vector3(0f, 1.7f, 0f), new Vector3(0f, 45f, 0f)))
            {
                tent.Cylinder(canvas, 2.95f, 0.15f, 1.5f, 4, false);
            }

            using (tent.At(new Vector3(0f, 0.85f, 2.02f)))
            {
                Cross(tent, red, 1.0f, 0.3f, 0.04f);
            }

            using (tent.At(new Vector3(1.2f, 0f, 2.03f)))
            {
                tent.Box(M("TentFlap", 0xC9D3CF, 0.1f), new Vector3(0.9f, 2.6f, 0.04f));
            }

            using (tent.At(new Vector3(0f, 3.2f, 0f)))
            {
                tent.Cylinder(_p.DarkMetal, 0.04f, 0.04f, 0.9f, 5);
                using (tent.At(new Vector3(0.35f, 0.7f, 0f)))
                {
                    tent.Box(_p.White, new Vector3(0.66f, 0.4f, 0.03f));
                    using (tent.At(new Vector3(0f, 0f, 0.02f)))
                    {
                        Cross(tent, red, 0.3f, 0.09f, 0.02f);
                    }
                }
            }

            District(r, "MedicalTent", tent);

            // ---- Floodlight mast
            var flood = new ProcMesh();
            flood.BevelBlock(_p.Hazard, new Vector3(0.8f, 0.4f, 0.8f), 0.05f);
            flood.Cylinder(_p.DarkMetal, 0.1f, 0.07f, 4.4f, 8);
            using (flood.At(new Vector3(0f, 4.4f, 0f)))
            {
                flood.Box(_p.DarkMetal, new Vector3(1.4f, 0.08f, 0.08f));
                foreach (float x in new[] { -0.55f, 0.55f })
                {
                    using (flood.At(new Vector3(x, 0.1f, 0.1f), new Vector3(-30f, 0f, 0f)))
                    {
                        flood.BevelBox(_p.DarkMetal, new Vector3(0.5f, 0.36f, 0.22f), 0.04f);
                        using (flood.At(new Vector3(0f, 0f, 0.12f)))
                        {
                            flood.Box(_p.NeonWhite, new Vector3(0.42f, 0.28f, 0.03f));
                        }
                    }
                }
            }

            District(r, "Floodlight", flood);
        }

        // =================================================================== PARK

        private static void ParkModels(Result r, CampaignRandom random)
        {
            Material water = Mat(Kit, "PondWater", Hex(0x46B4DE), 0.92f, 0f, Hex(0x1C6B96) * 0.5f);
            Material stone = M("RimStone", 0xC9C4BA, 0.2f);
            Material stone2 = M("RimStoneDark", 0x9E9A92, 0.2f);
            Material lily = M("LilyPad", 0x4FA35A, 0.3f);
            Material pink = M("Blossom", 0xF59AC4, 0.2f);
            Material leafDark = M("HedgeGreen", 0x2F7A45, 0.15f);
            Material leaf = M("ParkLeaf", 0x4A9A4E, 0.15f);
            Material leafLight = M("ParkLeafLight", 0x6CBF5C, 0.15f);
            Material darkWood = M("DarkWood", 0x6B4A33, 0.2f);
            Material bronze = M("Bronze", 0xB57A3C, 0.6f, 0.7f);
            Material lampGreen = M("LampGreen", 0x24493F, 0.4f, 0.4f);
            Material warm = G("LanternWarm", 0xFFD58A, 2.4f);

            // ---- Pond (~14 x 8.5 m): organic water shape, stone rim, lily pads, reeds, rocks
            var pond = new ProcMesh();
            var shape = new List<Vector2>();
            const int n = 28;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                float k = 1f + 0.08f * Mathf.Sin(a * 3f + 0.7f) + 0.05f * Mathf.Sin(a * 5f + 1.9f);
                shape.Add(new Vector2(Mathf.Cos(a) * 6.8f * k, Mathf.Sin(a) * 4f * k));
            }

            using (pond.At(new Vector3(0f, 0.02f, 0f)))
            {
                pond.Extrude(water, shape, 0.06f);
            }

            for (int i = 0; i < n; i++)
            {
                Vector2 a = shape[i], b = shape[(i + 1) % n];
                Vector2 mid = (a + b) * 0.5f, t = (b - a);
                float yaw = Mathf.Atan2(t.x, t.y) * Mathf.Rad2Deg;
                using (pond.At(new Vector3(mid.x * 1.03f, 0.12f, mid.y * 1.03f), new Vector3(0f, yaw, 0f)))
                {
                    pond.BevelBox(i % 3 == 0 ? stone2 : stone, new Vector3(0.55f, 0.24f, t.magnitude * 1.05f), 0.08f);
                }
            }

            Vector2[] pads = { new Vector2(-3.5f, 1.2f), new Vector2(-2.6f, 1.9f), new Vector2(3.2f, -1.6f), new Vector2(4.1f, -0.8f), new Vector2(-4.4f, -1.5f), new Vector2(2.2f, 2.2f) };
            for (int i = 0; i < pads.Length; i++)
            {
                using (pond.At(new Vector3(pads[i].x, 0.085f, pads[i].y)))
                {
                    pond.Cylinder(lily, 0.38f, 0.38f, 0.02f, 9);
                    if (i % 2 == 0)
                    {
                        using (pond.At(new Vector3(0.1f, 0.05f, 0.05f)))
                        {
                            pond.Sphere(pink, 0.11f, 6, 4);
                        }
                    }
                }
            }

            foreach (Vector2 c in new[] { new Vector2(-6.2f, 0.9f), new Vector2(5.9f, -1.3f), new Vector2(0.8f, 3.7f) })
            {
                for (int k = 0; k < 6; k++)
                {
                    using (pond.At(new Vector3(c.x + random.Range(-0.4f, 0.4f), 0f, c.y + random.Range(-0.3f, 0.3f)), new Vector3(random.Range(-8f, 8f), 0f, random.Range(-8f, 8f))))
                    {
                        pond.Cylinder(leafDark, 0.04f, 0.02f, random.Range(0.8f, 1.3f), 4, false);
                    }
                }
            }

            foreach (Vector3 rock in new[] { new Vector3(-6.9f, 0f, -1.4f), new Vector3(6.6f, 0f, 1.6f), new Vector3(-2f, 0f, -4.4f) })
            {
                using (pond.At(rock + Vector3.up * 0.25f, new Vector3(0f, random.Range(0f, 90f), 0f), new Vector3(1.3f, 0.7f, 1f)))
                {
                    pond.Sphere(stone2, 0.55f, 7, 4);
                }
            }

            District(r, "Pond", pond);

            // ---- Arched wooden footbridge (along X, 7 m)
            var bridge = new ProcMesh();
            const int segs = 9;
            const float length = 7f, rise = 0.9f;
            var railTop = new[] { new List<Vector3>(), new List<Vector3>() };
            for (int i = 0; i < segs; i++)
            {
                float t0 = i / (float)segs, t1 = (i + 1f) / segs;
                Vector3 p0 = new Vector3(-length * 0.5f + length * t0, 0.25f + rise * Mathf.Sin(Mathf.PI * t0), 0f);
                Vector3 p1 = new Vector3(-length * 0.5f + length * t1, 0.25f + rise * Mathf.Sin(Mathf.PI * t1), 0f);
                Vector3 mid = (p0 + p1) * 0.5f;
                float angle = Mathf.Atan2(p1.y - p0.y, p1.x - p0.x) * Mathf.Rad2Deg;
                using (bridge.At(mid, new Vector3(0f, 0f, angle)))
                {
                    bridge.BevelBox(i % 2 == 0 ? _p.Wood : darkWood, new Vector3((p1 - p0).magnitude + 0.02f, 0.12f, 1.9f), 0.03f);
                }

                for (int s = 0; s < 2; s++)
                {
                    float z = s == 0 ? -0.9f : 0.9f;
                    railTop[s].Add(new Vector3(p0.x, p0.y + 0.85f, z));
                    using (bridge.At(new Vector3(p0.x, p0.y, z)))
                    {
                        bridge.Box(darkWood, new Vector3(0.1f, 1.7f, 0.1f));
                    }
                }
            }

            for (int s = 0; s < 2; s++)
            {
                float z = s == 0 ? -0.9f : 0.9f;
                railTop[s].Add(new Vector3(length * 0.5f, 0.25f + 0.85f, z));
                bridge.Tube(_p.Wood, railTop[s], 0.06f, 5);
                foreach (float x in new[] { -length * 0.5f - 0.1f, length * 0.5f + 0.1f })
                {
                    using (bridge.At(new Vector3(x, 0f, z)))
                    {
                        bridge.BevelBlock(darkWood, new Vector3(0.22f, 1.3f, 0.22f), 0.04f);
                        using (bridge.At(new Vector3(0f, 1.3f, 0f)))
                        {
                            bridge.Sphere(warm, 0.14f, 6, 4);
                        }
                    }
                }
            }

            District(r, "WoodBridge", bridge);

            // ---- Gazebo (octagonal pavilion, ~5 m)
            var gz = new ProcMesh();
            Material gazeboRoof = M("GazeboRoof", 0x3F8E8A, 0.3f);
            gz.NGon(stone, 2.8f, 0.42f, 8, 0.08f, 22.5f);
            for (int i = 0; i < 8; i++)
            {
                float a = (22.5f + i * 45f) * Mathf.Deg2Rad;
                Vector3 p = new Vector3(Mathf.Cos(a) * 2.35f, 0.42f, Mathf.Sin(a) * 2.35f);
                using (gz.At(p))
                {
                    gz.Cylinder(_p.White, 0.13f, 0.11f, 2.5f, 8);
                }

                if (i != 1)
                {
                    float b = (22.5f + (i + 0.5f) * 45f) * Mathf.Deg2Rad;
                    using (gz.At(new Vector3(Mathf.Cos(b) * 2.2f, 1.0f, Mathf.Sin(b) * 2.2f), new Vector3(0f, -(i + 0.5f) * 45f - 22.5f + 90f, 0f)))
                    {
                        gz.Box(_p.White, new Vector3(0.08f, 0.08f, 1.75f));
                        using (gz.At(new Vector3(0f, -0.3f, 0f)))
                        {
                            gz.Box(_p.White, new Vector3(0.05f, 0.05f, 1.75f));
                        }
                    }
                }
            }

            using (gz.At(new Vector3(0f, 2.9f, 0f)))
            {
                gz.NGon(_p.White, 2.6f, 0.22f, 8, 0f, 22.5f);
                using (gz.At(new Vector3(0f, 0.2f, 0f)))
                {
                    gz.Cylinder(gazeboRoof, 3.25f, 0.25f, 1.7f, 8, false);
                    using (gz.At(new Vector3(0f, 1.7f, 0f)))
                    {
                        gz.Cylinder(bronze, 0.12f, 0.03f, 0.6f, 6);
                        using (gz.At(new Vector3(0f, 0.25f, 0f)))
                        {
                            gz.Sphere(bronze, 0.16f, 8, 5);
                        }
                    }
                }
            }

            using (gz.At(new Vector3(Mathf.Cos(67.5f * Mathf.Deg2Rad) * 3.1f, 0f, Mathf.Sin(67.5f * Mathf.Deg2Rad) * 3.1f), new Vector3(0f, -67.5f + 90f, 0f)))
            {
                gz.BevelBlock(stone, new Vector3(1.6f, 0.22f, 0.7f), 0.04f);
            }

            District(r, "Gazebo", gz);

            // ---- Fountain (tiered, glowing water) - park and plaza
            var fountain = new ProcMesh();
            Material fw = G("FountainWater", 0x6FE6FF, 1.1f);
            Material plazaStone = M("PlazaStone", 0xD7CDBF, 0.2f);
            fountain.NGon(plazaStone, 2.6f, 0.55f, 12, 0.06f);
            using (fountain.At(new Vector3(0f, 0.3f, 0f)))
            {
                fountain.Cylinder(water, 2.3f, 2.3f, 0.2f, 24);
            }

            fountain.Lathe(plazaStone, new[] { new Vector2(0.55f, 0f), new Vector2(0.45f, 0.4f), new Vector2(0.3f, 1.3f), new Vector2(0.45f, 1.45f) }, 12);
            using (fountain.At(new Vector3(0f, 1.45f, 0f)))
            {
                fountain.Lathe(plazaStone, new[] { new Vector2(0f, 0f), new Vector2(1.2f, 0.12f), new Vector2(1.3f, 0.35f), new Vector2(1.15f, 0.38f) }, 16);
                using (fountain.At(new Vector3(0f, 0.3f, 0f)))
                {
                    fountain.Cylinder(fw, 1.1f, 1.1f, 0.05f, 16);
                }

                fountain.Lathe(plazaStone, new[] { new Vector2(0.22f, 0.3f), new Vector2(0.16f, 1.0f), new Vector2(0.5f, 1.15f), new Vector2(0.45f, 1.3f), new Vector2(0f, 1.32f) }, 12);
                using (fountain.At(new Vector3(0f, 1.32f, 0f)))
                {
                    fountain.Cylinder(fw, 0.06f, 0.22f, 0.5f, 8);
                    using (fountain.At(new Vector3(0f, 0.55f, 0f)))
                    {
                        fountain.Sphere(fw, 0.2f, 8, 5);
                    }
                }
            }

            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                fountain.Tube(fw, new[] { new Vector3(Mathf.Cos(a) * 1.2f, 1.75f, Mathf.Sin(a) * 1.2f), new Vector3(Mathf.Cos(a) * 1.6f, 1.35f, Mathf.Sin(a) * 1.6f), new Vector3(Mathf.Cos(a) * 1.85f, 0.55f, Mathf.Sin(a) * 1.85f) }, 0.04f, 4);
            }

            District(r, "Fountain", fountain);

            // ---- Park statue: stepped pedestal + bronze flying saucer monument
            var statue = new ProcMesh();
            statue.BevelBlock(stone2, new Vector3(1.9f, 0.3f, 1.9f), 0.05f);
            using (statue.At(new Vector3(0f, 0.3f, 0f)))
            {
                statue.BevelBlock(stone, new Vector3(1.3f, 1.4f, 1.3f), 0.06f);
                using (statue.At(new Vector3(0f, 0.75f, 0.66f)))
                {
                    statue.Box(bronze, new Vector3(0.7f, 0.4f, 0.04f)); // plaque
                }

                using (statue.At(new Vector3(0f, 1.4f, 0f)))
                {
                    statue.Cylinder(bronze, 0.08f, 0.06f, 1.0f, 8);
                    using (statue.At(new Vector3(0f, 1.15f, 0f), new Vector3(14f, 0f, 8f)))
                    {
                        statue.Lathe(bronze, new[] { new Vector2(0f, -0.12f), new Vector2(0.55f, -0.05f), new Vector2(0.95f, 0.04f), new Vector2(0.5f, 0.16f), new Vector2(0.32f, 0.38f), new Vector2(0f, 0.46f) }, 18);
                    }
                }
            }

            District(r, "ParkStatue", statue);

            // ---- Park lamp (classic lantern)
            var lamp = new ProcMesh();
            lamp.Cylinder(lampGreen, 0.2f, 0.16f, 0.4f, 8);
            lamp.Cylinder(lampGreen, 0.07f, 0.06f, 3.0f, 8);
            using (lamp.At(new Vector3(0f, 3.0f, 0f)))
            {
                lamp.Cylinder(lampGreen, 0.12f, 0.2f, 0.12f, 6, false);
                using (lamp.At(new Vector3(0f, 0.12f, 0f)))
                {
                    lamp.Cylinder(warm, 0.16f, 0.2f, 0.42f, 6, false);
                    using (lamp.At(new Vector3(0f, 0.42f, 0f)))
                    {
                        lamp.Cylinder(lampGreen, 0.28f, 0.04f, 0.24f, 6, false);
                    }
                }
            }

            District(r, "ParkLamp", lamp);

            // ---- Trimmed hedge (3 m) and round topiary
            var hedge = new ProcMesh();
            using (hedge.At(new Vector3(0f, 0.48f, 0f)))
            {
                hedge.BevelBox(leafDark, new Vector3(3f, 0.95f, 0.9f), 0.22f);
            }

            foreach (float x in new[] { -1.5f, 1.5f })
            {
                using (hedge.At(new Vector3(x, 0.5f, 0f)))
                {
                    hedge.Sphere(leaf, 0.55f, 8, 5);
                }
            }

            District(r, "Hedge", hedge);

            // ---- Big park trees (named Tree* = soft scenery, never fades the UFO)
            for (int v = 0; v < 2; v++)
            {
                var tree = new ProcMesh();
                tree.Cylinder(darkWood, 0.26f, 0.17f, 2.4f, 7, false);
                Vector3[] blobs = { new Vector3(0f, 2.9f, 0f), new Vector3(0.9f, 2.6f, 0.3f), new Vector3(-0.8f, 2.7f, -0.4f), new Vector3(0.2f, 3.5f, -0.6f), new Vector3(-0.3f, 3.6f, 0.6f) };
                float[] sizes = { 1.5f, 1.05f, 1.1f, 0.95f, 0.9f };
                for (int i = 0; i < blobs.Length; i++)
                {
                    using (tree.At(blobs[i], new Vector3(0f, random.Range(0f, 90f), 0f), new Vector3(1f, 0.82f, 1f)))
                    {
                        tree.Sphere(i % 2 == 0 ? (v == 0 ? leaf : leafDark) : leafLight, sizes[i], 8, 6);
                    }
                }

                District(r, v == 0 ? "TreeOak" : "TreeOakDark", tree);
            }

            // ---- Picnic table (absorbable) + basket (absorbable)
            var picnic = new ProcMesh();
            using (picnic.At(new Vector3(0f, 0.74f, 0f)))
            {
                picnic.BevelBox(_p.Wood, new Vector3(1.8f, 0.07f, 0.8f), 0.02f);
            }

            foreach (float z in new[] { -0.72f, 0.72f })
            {
                using (picnic.At(new Vector3(0f, 0.44f, z)))
                {
                    picnic.BevelBox(_p.Wood, new Vector3(1.8f, 0.06f, 0.3f), 0.02f);
                }
            }

            foreach (float x in new[] { -0.7f, 0.7f })
            {
                foreach (float s in new[] { -1f, 1f })
                {
                    using (picnic.At(new Vector3(x, 0.38f, s * 0.3f), new Vector3(s * 32f, 0f, 0f)))
                    {
                        picnic.Box(darkWood, new Vector3(0.07f, 0.85f, 0.07f));
                    }
                }
            }

            Prop(r, "PicnicTable", picnic);

            var basket = new ProcMesh();
            Material wicker = M("Wicker", 0xC08A4E, 0.2f);
            basket.Lathe(wicker, new[] { new Vector2(0f, 0f), new Vector2(0.22f, 0f), new Vector2(0.27f, 0.22f), new Vector2(0.24f, 0.24f) }, 10);
            using (basket.At(new Vector3(0f, 0.22f, 0f), new Vector3(90f, 0f, 0f)))
            {
                basket.Torus(wicker, 0.2f, 0.02f, 12, 4);
            }

            using (basket.At(new Vector3(0f, 0.23f, 0f)))
            {
                basket.Box(M("CheckRed", 0xE04A5A, 0.2f), new Vector3(0.4f, 0.03f, 0.3f));
            }

            Prop(r, "PicnicBasket", basket);

            // ---- Planted verge: trimmed shrub (2 XP) and flower tufts (1 XP) - the low border behind every sidewalk
            var shrub = new ProcMesh();
            using (shrub.At(new Vector3(0f, 0.27f, 0f), Vector3.zero, new Vector3(1f, 0.8f, 1f)))
            {
                shrub.Sphere(leafDark, 0.33f, 8, 5);
            }

            for (int i = 0; i < 4; i++)
            {
                float a = i * 1.57f + 0.4f;
                using (shrub.At(new Vector3(Mathf.Cos(a) * 0.2f, 0.42f, Mathf.Sin(a) * 0.2f)))
                {
                    shrub.Sphere(i % 2 == 0 ? pink : _p.Hazard, 0.06f, 5, 3);
                }
            }

            Prop(r, "Shrub", shrub);

            Material[] tuftColours = { pink, _p.Hazard, M("FlowerViolet", 0xA77BFF, 0.3f) };
            for (int v = 0; v < 3; v++)
            {
                var tuft = new ProcMesh();
                for (int i = 0; i < 3; i++)
                {
                    float a = i * 2.1f + v;
                    var at = new Vector3(Mathf.Cos(a) * 0.1f, 0f, Mathf.Sin(a) * 0.1f);
                    using (tuft.At(at + Vector3.up * 0.08f, Vector3.zero, new Vector3(1f, 0.7f, 1f)))
                    {
                        tuft.Sphere(leaf, 0.1f, 6, 4);
                    }

                    using (tuft.At(at + Vector3.up * 0.2f))
                    {
                        tuft.Sphere(tuftColours[(v + i) % 3], 0.065f, 5, 3);
                    }
                }

                Prop(r, "FlowerTuft_" + v, tuft);
            }
        }

        // =================================================================== PLAYGROUND

        private static void PlaygroundModels(Result r, CampaignRandom random)
        {
            Material yellow = M("PlayYellow", 0xFFC93C, 0.35f);
            Material orange = M("PlayOrange", 0xFF8A3C, 0.35f);
            Material pinkP = M("PlayPink", 0xFF6FB5, 0.35f);
            Material cyanP = M("PlayCyan", 0x3FD0E8, 0.35f);
            Material purple = M("PlayPurple", 0x9B6BFF, 0.35f);
            Material green = M("PlayGreen", 0x6CCB5F, 0.35f);
            Material[] bright = { yellow, orange, pinkP, cyanP, purple, green };

            // ---- Slide tower
            var slide = new ProcMesh();
            const float deckY = 1.5f;
            foreach (float x in new[] { -0.75f, 0.75f })
            {
                foreach (float z in new[] { -0.75f, 0.75f })
                {
                    using (slide.At(new Vector3(x, 0f, z)))
                    {
                        slide.Cylinder(cyanP, 0.09f, 0.09f, 3.2f, 8);
                    }
                }
            }

            using (slide.At(new Vector3(0f, deckY, 0f)))
            {
                slide.BevelBlock(purple, new Vector3(1.7f, 0.14f, 1.7f), 0.04f);
                foreach (float x in new[] { -0.8f, 0.8f })
                {
                    using (slide.At(new Vector3(x, 0.45f, 0f)))
                    {
                        slide.BevelBox(pinkP, new Vector3(0.08f, 0.6f, 1.5f), 0.03f);
                    }
                }
            }

            using (slide.At(new Vector3(0f, 3.2f, 0f), new Vector3(0f, 45f, 0f)))
            {
                slide.Cylinder(orange, 1.45f, 0.08f, 1.0f, 4, false);
            }

            // ladder at the back (-Z)
            foreach (float x in new[] { -0.35f, 0.35f })
            {
                slide.Tube(yellow, new[] { new Vector3(x, 0f, -1.75f), new Vector3(x, deckY + 0.5f, -0.78f) }, 0.05f, 5);
            }

            for (int i = 1; i <= 4; i++)
            {
                float t = i / 5f;
                using (slide.At(new Vector3(0f, t * (deckY + 0.5f), -1.75f + t * 0.97f)))
                {
                    slide.Box(yellow, new Vector3(0.7f, 0.06f, 0.1f));
                }
            }

            // curved chute at the front (+Z)
            const int chuteSegs = 9;
            for (int i = 0; i < chuteSegs; i++)
            {
                float t0 = i / (float)chuteSegs, t1 = (i + 1f) / chuteSegs;
                Vector3 p0 = new Vector3(0f, deckY - deckY * (t0 * t0 * 0.6f + t0 * 0.4f) + 0.1f, 0.85f + t0 * 3.2f);
                Vector3 p1 = new Vector3(0f, deckY - deckY * (t1 * t1 * 0.6f + t1 * 0.4f) + 0.1f, 0.85f + t1 * 3.2f);
                float pitch = -Mathf.Atan2(p1.y - p0.y, p1.z - p0.z) * Mathf.Rad2Deg;
                using (slide.At((p0 + p1) * 0.5f, new Vector3(pitch, 0f, 0f)))
                {
                    slide.Box(yellow, new Vector3(0.72f, 0.06f, (p1 - p0).magnitude + 0.03f));
                    foreach (float x in new[] { -0.39f, 0.39f })
                    {
                        using (slide.At(new Vector3(x, 0.12f, 0f)))
                        {
                            slide.Box(orange, new Vector3(0.07f, 0.26f, (p1 - p0).magnitude + 0.03f));
                        }
                    }
                }
            }

            District(r, "Slide", slide);

            // ---- Swing set (A-frame, two swings)
            var swing = new ProcMesh();
            using (swing.At(new Vector3(-2.3f, 2.6f, 0f), new Vector3(0f, 0f, -90f)))
            {
                swing.Cylinder(purple, 0.08f, 0.08f, 4.6f, 8);
            }

            foreach (float x in new[] { -2.2f, 2.2f })
            {
                foreach (float z in new[] { -1.0f, 1.0f })
                {
                    swing.Tube(cyanP, new[] { new Vector3(x, 2.65f, 0f), new Vector3(x, 0f, z) }, 0.08f, 6);
                }
            }

            for (int s = 0; s < 2; s++)
            {
                float x = s == 0 ? -0.9f : 0.9f;
                foreach (float z in new[] { -0.22f, 0.22f })
                {
                    swing.Tube(_p.Chrome, new[] { new Vector3(x, 2.55f, 0f), new Vector3(x, 0.6f, z) }, 0.015f, 4);
                }

                using (swing.At(new Vector3(x, 0.56f, 0f)))
                {
                    swing.BevelBox(s == 0 ? pinkP : yellow, new Vector3(0.62f, 0.07f, 0.48f), 0.02f);
                }
            }

            District(r, "SwingSet", swing);

            // ---- Seesaw (absorbable)
            var seesaw = new ProcMesh();
            seesaw.Extrude(purple, new[] { new Vector2(-0.3f, -0.25f), new Vector2(0.3f, -0.25f), new Vector2(0.3f, 0.25f), new Vector2(-0.3f, 0.25f) }, 0.45f, 0.18f);
            using (seesaw.At(new Vector3(0f, 0.5f, 0f), new Vector3(0f, 0f, 9f)))
            {
                seesaw.BevelBox(yellow, new Vector3(3f, 0.08f, 0.32f), 0.03f);
                foreach (float x in new[] { -1.25f, 1.25f })
                {
                    using (seesaw.At(new Vector3(x, 0.08f, 0f)))
                    {
                        seesaw.BevelBox(pinkP, new Vector3(0.36f, 0.08f, 0.36f), 0.03f);
                        using (seesaw.At(new Vector3(x > 0f ? -0.3f : 0.3f, 0.25f, 0f)))
                        {
                            seesaw.Box(cyanP, new Vector3(0.05f, 0.4f, 0.3f));
                        }
                    }
                }
            }

            Prop(r, "Seesaw", seesaw);

            // ---- Spring riders (duck / pony) - absorbable
            for (int v = 0; v < 2; v++)
            {
                var rider = new ProcMesh();
                Material body = v == 0 ? yellow : pinkP;
                rider.Cylinder(_p.DarkTrim, 0.3f, 0.3f, 0.06f, 12);
                rider.Tube(_p.Chrome, ProcMesh.Helix(0.14f, 0.05f, 0.42f, 4f, 40), 0.025f, 4);
                using (rider.At(new Vector3(0f, 0.62f, 0f), Vector3.zero, new Vector3(1.35f, 0.85f, 0.75f)))
                {
                    rider.Sphere(body, 0.3f, 10, 6);
                }

                using (rider.At(new Vector3(0.36f, 0.95f, 0f)))
                {
                    rider.Sphere(body, 0.19f, 9, 6);
                    using (rider.At(new Vector3(0.18f, -0.02f, 0f), new Vector3(0f, 0f, -90f)))
                    {
                        rider.Cylinder(v == 0 ? orange : purple, 0.08f, 0.02f, 0.16f, 6);
                    }

                    foreach (float z in new[] { -0.1f, 0.1f })
                    {
                        using (rider.At(new Vector3(0.1f, 0.06f, z)))
                        {
                            rider.Sphere(_p.Black, 0.03f, 5, 3);
                        }
                    }

                    if (v == 1)
                    {
                        foreach (float z in new[] { -0.08f, 0.08f })
                        {
                            using (rider.At(new Vector3(-0.04f, 0.17f, z)))
                            {
                                rider.Cylinder(purple, 0.05f, 0.01f, 0.14f, 4);
                            }
                        }
                    }
                }

                using (rider.At(new Vector3(0.2f, 1.0f, 0f), new Vector3(90f, 0f, 0f)))
                {
                    rider.Cylinder(_p.Chrome, 0.025f, 0.025f, 0.5f, 6);
                }

                Prop(r, "SpringRider_" + v, rider);
            }

            // ---- Play house on a platform
            var house = new ProcMesh();
            foreach (float x in new[] { -0.9f, 0.9f })
            {
                foreach (float z in new[] { -0.9f, 0.9f })
                {
                    using (house.At(new Vector3(x, 0f, z)))
                    {
                        house.Cylinder(_p.Wood, 0.08f, 0.08f, 0.8f, 6);
                    }
                }
            }

            using (house.At(new Vector3(0f, 0.8f, 0f)))
            {
                house.BevelBlock(green, new Vector3(2.1f, 0.12f, 2.1f), 0.03f);
                using (house.At(new Vector3(0f, 0.12f, 0f)))
                {
                    house.BevelBlock(cyanP, new Vector3(1.8f, 1.35f, 1.6f), 0.04f);
                    using (house.At(new Vector3(0.35f, 0.75f, 0.81f)))
                    {
                        KitParts.Window(house, _p.White, _p.ShopGlow, 0.55f, 0.5f, 1, 1, false, 0.06f);
                    }

                    using (house.At(new Vector3(-0.45f, 0f, 0.81f)))
                    {
                        house.Box(purple, new Vector3(0.6f, 1.05f, 0.04f));
                    }

                    using (house.At(new Vector3(0f, 1.35f, 0f)))
                    {
                        house.GableRoof(_p.RoofRed, cyanP, new Vector3(2.1f, 0.85f, 1.9f), 0.08f, 0.15f);
                    }
                }
            }

            for (int i = 0; i < 3; i++)
            {
                using (house.At(new Vector3(-0.45f, 0.1f + i * 0.25f, 1.6f - i * 0.25f)))
                {
                    house.BevelBox(bright[i], new Vector3(0.7f, 0.1f, 0.3f), 0.02f);
                }
            }

            District(r, "PlayHouse", house);

            // ---- Mini carousel: static base (root) + spinning top
            var baseMesh = new ProcMesh();
            baseMesh.NGon(purple, 2.75f, 0.32f, 16, 0.05f);
            using (baseMesh.At(new Vector3(0f, 0.32f, 0f)))
            {
                baseMesh.Cylinder(yellow, 2.55f, 2.55f, 0.04f, 24);
            }

            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI / 8f;
                using (baseMesh.At(new Vector3(Mathf.Cos(a) * 2.78f, 0.17f, Mathf.Sin(a) * 2.78f)))
                {
                    baseMesh.Sphere(_p.Neons[3], 0.07f, 5, 3);
                }
            }

            var top = new ProcMesh();
            top.Cylinder(_p.Chrome, 0.16f, 0.16f, 3.4f, 10);
            using (top.At(new Vector3(0f, 3.1f, 0f)))
            {
                for (int k = 0; k < 8; k++)
                {
                    using (top.At(Vector3.zero, new Vector3(0f, k * 45f, 0f)))
                    {
                        // striped canopy wedges
                        top.Extrude(k % 2 == 0 ? pinkP : _p.White, new[] { new Vector2(0f, 0f), new Vector2(Mathf.Cos(0f) * 2.9f, Mathf.Sin(0f) * 2.9f), new Vector2(Mathf.Cos(Mathf.PI / 4f) * 2.9f, Mathf.Sin(Mathf.PI / 4f) * 2.9f) }, 0.12f);
                    }
                }

                using (top.At(new Vector3(0f, 0.12f, 0f)))
                {
                    top.Cylinder(pinkP, 1.2f, 0.1f, 0.7f, 8, false);
                    using (top.At(new Vector3(0f, 0.75f, 0f)))
                    {
                        top.Sphere(yellow, 0.2f, 8, 5);
                    }
                }

                for (int i = 0; i < 16; i++)
                {
                    float a = i * Mathf.PI / 8f;
                    using (top.At(new Vector3(Mathf.Cos(a) * 2.85f, -0.12f, Mathf.Sin(a) * 2.85f)))
                    {
                        top.Sphere(i % 2 == 0 ? _p.Neons[3] : _p.Neons[0], 0.09f, 5, 3);
                    }
                }
            }

            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                Vector3 p = new Vector3(Mathf.Cos(a) * 1.9f, 0f, Mathf.Sin(a) * 1.9f);
                using (top.At(p + Vector3.up * 0.36f))
                {
                    top.Cylinder(_p.Chrome, 0.035f, 0.035f, 2.75f, 6);
                }

                float bob = i % 2 == 0 ? 1.0f : 1.3f;
                using (top.At(p + Vector3.up * bob, new Vector3(0f, -a * Mathf.Rad2Deg, 0f)))
                {
                    Material hc = bright[i % bright.Length];
                    top.BevelBox(hc, new Vector3(0.24f, 0.32f, 0.85f), 0.08f); // body (facing tangent)
                    using (top.At(new Vector3(0f, 0.3f, 0.42f), new Vector3(-35f, 0f, 0f)))
                    {
                        top.BevelBox(hc, new Vector3(0.18f, 0.42f, 0.2f), 0.06f); // neck + head
                    }

                    foreach (float z in new[] { -0.28f, 0.28f })
                    {
                        using (top.At(new Vector3(0f, -0.28f, z), new Vector3(z > 0f ? 25f : -25f, 0f, 0f)))
                        {
                            top.Box(_p.White, new Vector3(0.16f, 0.36f, 0.08f));
                        }
                    }

                    using (top.At(new Vector3(0f, 0.18f, -0.05f)))
                    {
                        top.Box(_p.Neons[(i + 1) % 4], new Vector3(0.26f, 0.06f, 0.3f)); // saddle
                    }
                }
            }

            var carousel = SaveParts(r, "Carousel", Usage.Dynamic,
                new Part("Base", baseMesh),
                new Part("Top", top) { SpinAxis = Vector3.up, SpinDegreesPerSecond = 22f });
            r.District["Carousel"] = carousel;

            // ---- Ice cream stand with a giant cone on the roof
            var ice = new ProcMesh();
            Material pastel = M("IcePastel", 0xFFC1DA, 0.3f);
            Material waffle = M("Waffle", 0xD9A35E, 0.25f);
            ice.BevelBlock(pastel, new Vector3(2.6f, 2.3f, 1.9f), 0.06f);
            using (ice.At(new Vector3(0f, 0.95f, 0.97f)))
            {
                ice.BevelBox(_p.White, new Vector3(2.4f, 0.12f, 0.35f), 0.03f); // counter
                using (ice.At(new Vector3(0f, 0.55f, -0.05f)))
                {
                    ice.Box(_p.ShopGlow, new Vector3(2.0f, 0.85f, 0.04f));
                }
            }

            using (ice.At(new Vector3(0f, 2.15f, 0.95f)))
            {
                KitParts.Awning(ice, pinkP, _p.White, 2.7f, 0.8f, 7);
            }

            using (ice.At(new Vector3(0f, 2.3f, 0f)))
            {
                ice.BevelBlock(_p.White, new Vector3(2.75f, 0.14f, 2.05f), 0.04f);
                using (ice.At(new Vector3(0f, 0.14f, 0f)))
                {
                    ice.Cylinder(waffle, 0.04f, 0.55f, 1.2f, 10);
                    Material[] scoops = { pinkP, M("ScoopMint", 0x8FE3C2, 0.35f), M("ScoopVanilla", 0xFFF1C9, 0.35f) };
                    for (int i = 0; i < 3; i++)
                    {
                        using (ice.At(new Vector3(0f, 1.35f + i * 0.42f, 0f)))
                        {
                            ice.Sphere(scoops[i], 0.55f - i * 0.1f, 10, 7);
                        }
                    }

                    using (ice.At(new Vector3(0f, 2.35f, 0f)))
                    {
                        ice.Sphere(_p.Red, 0.12f, 6, 4); // cherry
                    }
                }
            }

            District(r, "IceCreamStand", ice);

            // ---- Balloon bunch, toy box, gift box, play ball - absorbable collectibles
            var balloons = new ProcMesh();
            balloons.BevelBlock(_p.DarkTrim, new Vector3(0.22f, 0.14f, 0.22f), 0.03f);
            Material[] balloonColours = { _p.Red, yellow, cyanP, pinkP, purple };
            for (int i = 0; i < 5; i++)
            {
                float a = i * 1.257f;
                var tip = new Vector3(Mathf.Cos(a) * 0.32f, 1.35f + (i % 2) * 0.22f, Mathf.Sin(a) * 0.32f);
                balloons.Tube(_p.White, new[] { new Vector3(0f, 0.14f, 0f), tip }, 0.008f, 3);
                using (balloons.At(tip + Vector3.up * 0.26f, Vector3.zero, new Vector3(1f, 1.18f, 1f)))
                {
                    balloons.Sphere(balloonColours[i], 0.24f, 9, 6);
                }
            }

            Prop(r, "BalloonBunch", balloons);

            var toyBox = new ProcMesh();
            toyBox.BevelBlock(cyanP, new Vector3(0.8f, 0.5f, 0.5f), 0.04f);
            using (toyBox.At(new Vector3(0f, 0.5f, -0.24f), new Vector3(-60f, 0f, 0f)))
            {
                toyBox.BevelBox(purple, new Vector3(0.82f, 0.04f, 0.5f), 0.02f);
            }

            using (toyBox.At(new Vector3(-0.18f, 0.55f, 0.05f)))
            {
                toyBox.Sphere(_p.Red, 0.14f, 8, 5);
            }

            using (toyBox.At(new Vector3(0.18f, 0.55f, 0f), new Vector3(0f, 25f, 15f)))
            {
                toyBox.BevelBox(yellow, new Vector3(0.18f, 0.18f, 0.18f), 0.03f);
            }

            Prop(r, "ToyBox", toyBox);

            for (int v = 0; v < 2; v++)
            {
                var gift = new ProcMesh();
                Material paper = v == 0 ? pinkP : cyanP, ribbon = v == 0 ? yellow : _p.White;
                gift.BevelBlock(paper, new Vector3(0.5f, 0.42f, 0.5f), 0.03f);
                using (gift.At(new Vector3(0f, 0.21f, 0f)))
                {
                    gift.Box(ribbon, new Vector3(0.52f, 0.43f, 0.08f));
                    gift.Box(ribbon, new Vector3(0.08f, 0.43f, 0.52f));
                }

                foreach (float s in new[] { -1f, 1f })
                {
                    using (gift.At(new Vector3(s * 0.08f, 0.47f, 0f), new Vector3(0f, 0f, s * 40f)))
                    {
                        gift.Torus(ribbon, 0.07f, 0.02f, 10, 4);
                    }
                }

                Prop(r, "GiftBox_" + v, gift);
            }

            var ball = new ProcMesh();
            using (ball.At(new Vector3(0f, 0.25f, 0f)))
            {
                ball.Sphere(_p.White, 0.25f, 10, 7);
                ball.Torus(_p.Red, 0.25f, 0.035f, 16, 4);
                using (ball.At(Vector3.zero, new Vector3(90f, 0f, 0f)))
                {
                    ball.Torus(cyanP, 0.25f, 0.035f, 16, 4);
                }
            }

            Prop(r, "PlayBall", ball);

            // ---- Low colourful play fence (3 m) and sandpit
            var fence = new ProcMesh();
            for (int i = 0; i < 9; i++)
            {
                using (fence.At(new Vector3(-1.4f + i * 0.35f, 0f, 0f)))
                {
                    fence.Cylinder(bright[i % bright.Length], 0.07f, 0.07f, 0.7f, 4, false);
                    using (fence.At(new Vector3(0f, 0.7f, 0f)))
                    {
                        fence.Cylinder(bright[i % bright.Length], 0.07f, 0f, 0.16f, 4, false);
                    }
                }
            }

            foreach (float y in new[] { 0.22f, 0.52f })
            {
                using (fence.At(new Vector3(0f, y, -0.06f)))
                {
                    fence.Box(_p.White, new Vector3(3.1f, 0.08f, 0.04f));
                }
            }

            District(r, "PlayFence", fence);

            var sand = new ProcMesh();
            Material sandMat = M("Sand", 0xEBD39A, 0.1f);
            foreach (float s in new[] { -1f, 1f })
            {
                using (sand.At(new Vector3(0f, 0f, s * 1.3f)))
                {
                    sand.BevelBlock(orange, new Vector3(2.8f, 0.28f, 0.2f), 0.03f);
                }

                using (sand.At(new Vector3(s * 1.3f, 0f, 0f)))
                {
                    sand.BevelBlock(orange, new Vector3(0.2f, 0.28f, 2.4f), 0.03f);
                }
            }

            using (sand.At(new Vector3(0f, 0.05f, 0f)))
            {
                sand.Box(sandMat, new Vector3(2.45f, 0.18f, 2.45f));
            }

            using (sand.At(new Vector3(0.5f, 0.14f, -0.3f)))
            {
                sand.Cylinder(cyanP, 0.14f, 0.18f, 0.24f, 8);
            }

            using (sand.At(new Vector3(-0.4f, 0.3f, 0.4f), new Vector3(70f, 0f, 30f)))
            {
                sand.Sphere(sandMat, 0.35f, 7, 4);
            }

            District(r, "Sandpit", sand);
        }

        // =================================================================== URBAN FARM

        private static void FarmModels(Result r, CampaignRandom random)
        {
            Material glass = Mat(Kit, "GreenhouseGlass", Hex(0xBDEFE6), 0.95f, 0f, Hex(0x6FD9C0) * 0.18f);
            Material frame = M("GreenhouseFrame", 0xF2F4F0, 0.4f, 0.2f);
            Material grow = G("GrowLight", 0xFF5FD2, 2.6f);
            Material soil = M("FarmSoil", 0x5A3E2E, 0.08f);
            Material plank = M("FarmPlank", 0xA87A4F, 0.2f);
            Material plankDark = M("FarmPlankDark", 0x7A5537, 0.2f);
            Material lettuce = M("Lettuce", 0x7BD35A, 0.25f);
            Material cabbage = M("Cabbage", 0x5BB36A, 0.25f);
            Material carrot = M("Carrot", 0xFF8A2A, 0.3f);
            Material tomato = M("Tomato", 0xE8423A, 0.45f);
            Material leafy = M("Leafy", 0x3E9A48, 0.2f);
            Material pumpkin = M("Pumpkin", 0xFF8C1A, 0.35f);
            Material straw = M("Straw", 0xE8C46A, 0.15f);
            Material barnRed = M("BarnRed", 0xC2453A, 0.25f);
            Material roofDark = M("BarnRoof", 0x4A4E63, 0.3f);

            // ---- Modern greenhouse (8 x 5 x 3.4 m): glass vault, white ribs, magenta grow-light ridge
            var gh = new ProcMesh();
            const float L = 8f, R = 2.5f, cy = 0.9f;
            gh.BevelBlock(_p.Concrete, new Vector3(2f * R + 0.4f, 0.2f, L + 0.4f), 0.04f);
            using (gh.At(new Vector3(0f, cy, -L * 0.5f), new Vector3(90f, 0f, 0f)))
            {
                gh.Cylinder(glass, R, R, L, 18);
            }

            for (int i = 0; i <= 6; i++)
            {
                using (gh.At(new Vector3(0f, cy, -L * 0.5f + i * L / 6f)))
                {
                    gh.Arch(frame, R + 0.01f, R + 0.13f, 0.14f, 14, cy);
                }
            }

            using (gh.At(new Vector3(0f, cy + R + 0.08f, 0f)))
            {
                gh.Box(grow, new Vector3(0.16f, 0.08f, L));
            }

            foreach (float x in new[] { -R * 0.62f, R * 0.62f })
            {
                using (gh.At(new Vector3(x, cy + R * 0.78f + 0.06f, 0f), new Vector3(0f, 0f, x > 0f ? -38f : 38f)))
                {
                    gh.Box(frame, new Vector3(0.08f, 0.06f, L));
                }
            }

            using (gh.At(new Vector3(0f, 0f, L * 0.5f + 0.02f)))
            {
                foreach (float x in new[] { -0.6f, 0.6f })
                {
                    using (gh.At(new Vector3(x, 1.1f, 0f)))
                    {
                        gh.Box(frame, new Vector3(0.1f, 2.2f, 0.1f));
                    }
                }

                using (gh.At(new Vector3(0f, 2.2f, 0f)))
                {
                    gh.Box(frame, new Vector3(1.3f, 0.1f, 0.1f));
                }

                using (gh.At(new Vector3(0f, 1.1f, -0.02f)))
                {
                    gh.Box(M("GreenhouseDoor", 0x5FAF9A, 0.6f), new Vector3(1.1f, 2.1f, 0.04f));
                }

                using (gh.At(new Vector3(1.6f, 0f, 0.6f)))
                {
                    gh.Cylinder(_p.Metal, 0.35f, 0.35f, 1.1f, 10); // rain barrel
                    gh.Torus(_p.DarkMetal, 0.36f, 0.025f, 12, 3);
                }
            }

            District(r, "Greenhouse", gh);

            // ---- Raised vegetable beds (lettuce / carrots / tomatoes), 4 x 1.2 m
            for (int v = 0; v < 3; v++)
            {
                var bed = new ProcMesh();
                foreach (float z in new[] { -0.6f, 0.6f })
                {
                    using (bed.At(new Vector3(0f, 0f, z)))
                    {
                        bed.BevelBlock(plank, new Vector3(4.1f, 0.34f, 0.1f), 0.02f);
                    }
                }

                foreach (float x in new[] { -2f, 2f })
                {
                    using (bed.At(new Vector3(x, 0f, 0f)))
                    {
                        bed.BevelBlock(plankDark, new Vector3(0.12f, 0.36f, 1.3f), 0.02f);
                    }
                }

                using (bed.At(new Vector3(0f, 0.28f, 0f)))
                {
                    bed.Box(soil, new Vector3(3.9f, 0.06f, 1.12f));
                }

                for (int row = 0; row < 2; row++)
                {
                    float z = row == 0 ? -0.27f : 0.27f;
                    for (int i = 0; i < 8; i++)
                    {
                        float x = -1.7f + i * 0.486f;
                        using (bed.At(new Vector3(x, 0.32f, z)))
                        {
                            if (v == 0)
                            {
                                using (bed.At(new Vector3(0f, 0.08f, 0f), Vector3.zero, new Vector3(1f, 0.65f, 1f)))
                                {
                                    bed.Sphere((i + row) % 2 == 0 ? lettuce : cabbage, 0.2f, 7, 4);
                                }
                            }
                            else if (v == 1)
                            {
                                bed.Cylinder(carrot, 0.06f, 0.01f, 0.05f, 5);
                                for (int k = 0; k < 3; k++)
                                {
                                    using (bed.At(Vector3.zero, new Vector3(random.Range(-25f, 25f), k * 60f, random.Range(-25f, 25f))))
                                    {
                                        bed.Cylinder(leafy, 0.03f, 0.005f, 0.32f, 3, false);
                                    }
                                }
                            }
                            else if (i % 2 == 0)
                            {
                                bed.Cylinder(plankDark, 0.02f, 0.02f, 0.75f, 4, false);
                                using (bed.At(new Vector3(0f, 0.45f, 0f), Vector3.zero, new Vector3(1f, 1.4f, 1f)))
                                {
                                    bed.Sphere(leafy, 0.2f, 6, 4);
                                }

                                for (int k = 0; k < 3; k++)
                                {
                                    float a = k * 2.1f;
                                    using (bed.At(new Vector3(Mathf.Cos(a) * 0.14f, 0.3f + k * 0.12f, Mathf.Sin(a) * 0.14f)))
                                    {
                                        bed.Sphere(tomato, 0.07f, 6, 4);
                                    }
                                }
                            }
                        }
                    }
                }

                District(r, "VegBed_" + v, bed);
            }

            // ---- Pumpkins (absorbable)
            for (int v = 0; v < 2; v++)
            {
                var pk = new ProcMesh();
                float s = v == 0 ? 0.38f : 0.26f;
                pk.Lathe(pumpkin, new[] { new Vector2(0f, 0f), new Vector2(s * 0.7f, s * 0.08f), new Vector2(s, s * 0.5f), new Vector2(s * 0.85f, s * 0.95f), new Vector2(s * 0.25f, s * 1.1f), new Vector2(0f, s * 1.05f) }, 16, a => 1f + 0.09f * Mathf.Cos(a * 8f));
                using (pk.At(new Vector3(0f, s * 1.02f, 0f), new Vector3(10f, 0f, 8f)))
                {
                    pk.Cylinder(M("PumpkinStem", 0x5C7A2E, 0.2f), s * 0.12f, s * 0.08f, s * 0.4f, 6, false);
                }

                using (pk.At(new Vector3(s * 0.5f, s * 1.0f, 0f), new Vector3(0f, 0f, -25f), new Vector3(1f, 0.15f, 0.7f)))
                {
                    pk.Sphere(leafy, s * 0.35f, 6, 3);
                }

                Prop(r, "Pumpkin_" + v, pk);
            }

            // ---- Produce crates (tomato / carrot / cabbage) - absorbable
            for (int v = 0; v < 3; v++)
            {
                var crate = new ProcMesh();
                foreach (float z in new[] { -0.26f, 0.26f })
                {
                    for (int k = 0; k < 2; k++)
                    {
                        using (crate.At(new Vector3(0f, 0.08f + k * 0.15f, z)))
                        {
                            crate.Box(plank, new Vector3(0.62f, 0.11f, 0.04f));
                        }
                    }
                }

                foreach (float x in new[] { -0.3f, 0.3f })
                {
                    using (crate.At(new Vector3(x, 0.16f, 0f)))
                    {
                        crate.Box(plankDark, new Vector3(0.05f, 0.32f, 0.56f));
                    }
                }

                using (crate.At(new Vector3(0f, 0.03f, 0f)))
                {
                    crate.Box(plankDark, new Vector3(0.6f, 0.04f, 0.52f));
                }

                Material produce = v == 0 ? tomato : v == 1 ? carrot : cabbage;
                for (int i = 0; i < 9; i++)
                {
                    float x = -0.18f + (i % 3) * 0.18f, z = -0.15f + (i / 3) * 0.15f;
                    using (crate.At(new Vector3(x, 0.3f, z)))
                    {
                        crate.Sphere(produce, v == 2 ? 0.11f : 0.085f, 6, 4);
                    }
                }

                Prop(r, "VegCrate_" + v, crate);
            }

            // ---- Hay bale, wheelbarrow, watering can, fruit basket - absorbable
            var hay = new ProcMesh();
            using (hay.At(new Vector3(0f, 0.36f, 0f)))
            {
                hay.BevelBox(straw, new Vector3(1.15f, 0.7f, 0.7f), 0.12f);
                foreach (float x in new[] { -0.3f, 0.3f })
                {
                    using (hay.At(new Vector3(x, 0f, 0f)))
                    {
                        hay.Box(plankDark, new Vector3(0.04f, 0.72f, 0.72f));
                    }
                }
            }

            Prop(r, "HayBale", hay);

            var barrow = new ProcMesh();
            using (barrow.At(new Vector3(0.45f, 0.18f, 0f), new Vector3(90f, 0f, 0f)))
            {
                barrow.Cylinder(_p.Rubber, 0.18f, 0.18f, 0.08f, 10);
            }

            using (barrow.At(new Vector3(-0.05f, 0.35f, 0f)))
            {
                barrow.Extrude(M("BarrowGreen", 0x3FA36A, 0.4f, 0.3f), new[] { new Vector2(-0.45f, -0.3f), new Vector2(0.4f, -0.25f), new Vector2(0.4f, 0.25f), new Vector2(-0.45f, 0.3f) }, 0.3f);
                using (barrow.At(new Vector3(0f, 0.27f, 0f)))
                {
                    barrow.Box(soil, new Vector3(0.75f, 0.06f, 0.48f));
                }
            }

            foreach (float z in new[] { -0.22f, 0.22f })
            {
                barrow.Tube(_p.Wood, new[] { new Vector3(0.45f, 0.2f, z * 0.6f), new Vector3(-0.4f, 0.4f, z), new Vector3(-1.05f, 0.55f, z) }, 0.03f, 5);
                using (barrow.At(new Vector3(-0.35f, 0f, z)))
                {
                    barrow.Box(_p.DarkMetal, new Vector3(0.04f, 0.4f, 0.04f));
                }
            }

            Prop(r, "Wheelbarrow", barrow);

            var can = new ProcMesh();
            Material canMat = M("CanTeal", 0x3FB8B0, 0.5f, 0.4f);
            can.Cylinder(canMat, 0.13f, 0.11f, 0.26f, 10);
            can.Tube(canMat, new[] { new Vector3(0.1f, 0.06f, 0f), new Vector3(0.3f, 0.26f, 0f) }, 0.02f, 5, true, 0.035f);
            using (can.At(new Vector3(0f, 0.3f, 0f), new Vector3(90f, 0f, 0f)))
            {
                can.Torus(canMat, 0.1f, 0.015f, 10, 3);
            }

            Prop(r, "WateringCan", can);

            var fruit = new ProcMesh();
            Material wicker = M("Wicker", 0xC08A4E, 0.2f);
            fruit.Lathe(wicker, new[] { new Vector2(0f, 0f), new Vector2(0.18f, 0f), new Vector2(0.24f, 0.18f), new Vector2(0.22f, 0.2f) }, 10);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 1.05f;
                using (fruit.At(new Vector3(Mathf.Cos(a) * 0.1f, 0.2f + (i % 2) * 0.05f, Mathf.Sin(a) * 0.1f)))
                {
                    fruit.Sphere(i % 3 == 0 ? M("AppleGreen", 0x9BD34A, 0.4f) : tomato, 0.07f, 6, 4);
                }
            }

            Prop(r, "FruitBasket", fruit);

            // ---- Small barn / farm store (7 x 6 m): red walls, white trim, X-braced double door, hayloft, weather vane
            var barn = new ProcMesh();
            const float bw = 6.4f, bd = 6f, bh = 3.2f;
            barn.BevelBlock(_p.Concrete, new Vector3(bw + 0.3f, 0.2f, bd + 0.3f), 0.04f);
            using (barn.At(new Vector3(0f, 0.2f, 0f)))
            {
                barn.BevelBlock(barnRed, new Vector3(bw, bh, bd), 0.06f);
                foreach (float x in new[] { -bw * 0.5f, bw * 0.5f })
                {
                    foreach (float z in new[] { -bd * 0.5f, bd * 0.5f })
                    {
                        using (barn.At(new Vector3(x, 0f, z)))
                        {
                            barn.BevelBlock(_p.White, new Vector3(0.2f, bh, 0.2f), 0.03f);
                        }
                    }
                }

                using (barn.At(new Vector3(0f, bh, 0f), new Vector3(0f, 90f, 0f)))
                {
                    barn.GableRoof(roofDark, barnRed, new Vector3(bd + 0.7f, 2.2f, bw + 0.7f), 0.14f, 0.2f);
                }

                using (barn.At(new Vector3(0f, 0f, bd * 0.5f + 0.04f)))
                {
                    foreach (float x in new[] { -0.75f, 0.75f })
                    {
                        using (barn.At(new Vector3(x, 1.2f, 0f)))
                        {
                            barn.Box(barnRed, new Vector3(1.45f, 2.4f, 0.06f));
                            barn.Box(_p.White, new Vector3(1.45f, 0.1f, 0.08f));
                            using (barn.At(Vector3.zero, new Vector3(0f, 0f, 58f)))
                            {
                                barn.Box(_p.White, new Vector3(0.1f, 2.7f, 0.08f));
                            }

                            using (barn.At(Vector3.zero, new Vector3(0f, 0f, -58f)))
                            {
                                barn.Box(_p.White, new Vector3(0.1f, 2.7f, 0.08f));
                            }
                        }
                    }

                    using (barn.At(new Vector3(0f, 2.45f, 0f)))
                    {
                        barn.Box(_p.White, new Vector3(3.1f, 0.14f, 0.1f));
                    }

                    using (barn.At(new Vector3(0f, bh + 0.7f, -0.05f)))
                    {
                        KitParts.Window(barn, _p.White, M("HayLoft", 0x4A3328, 0.2f), 1.0f, 0.9f, 0, 0, false, 0.12f);
                    }

                    using (barn.At(new Vector3(2.2f, 1.9f, 0.02f)))
                    {
                        barn.BevelBox(_p.White, new Vector3(1.0f, 0.55f, 0.08f), 0.03f); // "FARM SHOP" board
                        using (barn.At(new Vector3(0f, 0f, 0.05f)))
                        {
                            barn.Box(leafy, new Vector3(0.75f, 0.18f, 0.03f));
                        }
                    }
                }

                using (barn.At(new Vector3(0f, bh + 2.25f, 0f)))
                {
                    barn.Cylinder(_p.DarkMetal, 0.03f, 0.03f, 0.9f, 5);
                    using (barn.At(new Vector3(0f, 0.85f, 0f)))
                    {
                        barn.Box(_p.DarkMetal, new Vector3(0.7f, 0.04f, 0.04f));
                        barn.Box(_p.DarkMetal, new Vector3(0.04f, 0.04f, 0.7f));
                        using (barn.At(new Vector3(0f, 0.18f, 0f)))
                        {
                            barn.Box(_p.Hazard, new Vector3(0.45f, 0.2f, 0.03f)); // rooster vane
                        }
                    }
                }
            }

            District(r, "Barn", barn);

            // ---- Farm water tower + pump
            var tank = new ProcMesh();
            KitParts.WaterTank(tank, M("TankBlue", 0x5F9FD8, 0.4f, 0.3f), _p.DarkMetal, 1.0f, 1.8f);
            using (tank.At(new Vector3(1.3f, 0f, 0.2f)))
            {
                tank.BevelBlock(_p.Metal, new Vector3(0.6f, 0.55f, 0.45f), 0.04f);
                tank.Tube(_p.DarkMetal, new[] { new Vector3(0f, 0.45f, 0f), new Vector3(-0.6f, 0.45f, 0f), new Vector3(-0.9f, 1.4f, 0f) }, 0.05f, 6);
            }

            District(r, "FarmTank", tank);

            // ---- Mini windmill (lattice tower + spinning rotor)
            var tower = new ProcMesh();
            Vector3[] feet = { new Vector3(-0.9f, 0f, -0.9f), new Vector3(0.9f, 0f, -0.9f), new Vector3(0.9f, 0f, 0.9f), new Vector3(-0.9f, 0f, 0.9f) };
            for (int i = 0; i < 4; i++)
            {
                Vector3 topCorner = feet[i] * 0.22f + Vector3.up * 5f;
                tower.Tube(_p.White, new[] { feet[i], topCorner }, 0.06f, 5);
                Vector3 nextFoot = feet[(i + 1) % 4], nextTop = nextFoot * 0.22f + Vector3.up * 5f;
                for (int k = 0; k < 3; k++)
                {
                    float t0 = k / 3f, t1 = (k + 1) / 3f;
                    tower.Tube(_p.White, new[] { Vector3.Lerp(feet[i], topCorner, t0), Vector3.Lerp(nextFoot, nextTop, t1) }, 0.025f, 4);
                }
            }

            using (tower.At(new Vector3(0f, 5f, 0f)))
            {
                tower.BevelBlock(_p.Red, new Vector3(0.6f, 0.4f, 0.8f), 0.05f);
                using (tower.At(new Vector3(0f, 0.2f, -0.9f)))
                {
                    tower.Box(_p.Red, new Vector3(0.04f, 0.5f, 0.9f)); // tail vane
                }
            }

            var rotor = new ProcMesh();
            rotor.Sphere(_p.Red, 0.18f, 8, 5);
            for (int i = 0; i < 12; i++)
            {
                using (rotor.At(Vector3.zero, new Vector3(0f, 0f, i * 30f)))
                using (rotor.At(new Vector3(0f, 0.75f, 0f), new Vector3(0f, 18f, 0f)))
                {
                    rotor.Box(i % 2 == 0 ? _p.White : M("BladeBlue", 0x5F9FD8, 0.4f), new Vector3(0.22f, 1.25f, 0.03f));
                }
            }

            r.District["Windmill"] = SaveParts(r, "Windmill", Usage.Dynamic,
                new Part("Tower", tower),
                new Part("Rotor", rotor) { Position = new Vector3(0f, 5.2f, 0.5f), SpinAxis = Vector3.forward, SpinDegreesPerSecond = 70f });

            // ---- Rustic fence, trellis arch, orchard tree
            var farmFence = new ProcMesh();
            foreach (float x in new[] { -1.5f, 0f, 1.5f })
            {
                using (farmFence.At(new Vector3(x, 0f, 0f)))
                {
                    farmFence.BevelBlock(plankDark, new Vector3(0.14f, 1.0f, 0.14f), 0.03f);
                }
            }

            foreach (float y in new[] { 0.4f, 0.78f })
            {
                using (farmFence.At(new Vector3(0f, y, 0.08f), new Vector3(0f, 0f, y > 0.5f ? 1.5f : -1.5f)))
                {
                    farmFence.Box(plank, new Vector3(3.1f, 0.1f, 0.05f));
                }
            }

            District(r, "FarmFence", farmFence);

            var trellis = new ProcMesh();
            foreach (float x in new[] { -1.1f, 1.1f })
            {
                foreach (float z in new[] { -0.4f, 0.4f })
                {
                    using (trellis.At(new Vector3(x, 0f, z)))
                    {
                        trellis.Box(_p.White, new Vector3(0.1f, 4.4f, 0.1f));
                    }
                }
            }

            for (int i = 0; i < 5; i++)
            {
                using (trellis.At(new Vector3(0f, 2.25f, -0.5f + i * 0.25f)))
                {
                    trellis.Box(_p.White, new Vector3(2.6f, 0.07f, 0.07f));
                }
            }

            Material[] flowers = { pinkP(), M("FlowerViolet", 0xA77BFF, 0.3f), _p.White };
            for (int i = 0; i < 14; i++)
            {
                float x = i < 7 ? -1.1f : 1.1f;
                float y = 0.3f + (i % 7) * 0.3f;
                using (trellis.At(new Vector3(x + random.Range(-0.1f, 0.1f), y, random.Range(-0.35f, 0.35f))))
                {
                    trellis.Sphere(leafy, 0.22f, 6, 4);
                    if (i % 2 == 0)
                    {
                        using (trellis.At(new Vector3(0.12f, 0.08f, 0.1f)))
                        {
                            trellis.Sphere(flowers[i % 3], 0.08f, 5, 3);
                        }
                    }
                }
            }

            for (int i = 0; i < 6; i++)
            {
                using (trellis.At(new Vector3(-1f + i * 0.4f, 2.4f, random.Range(-0.3f, 0.3f))))
                {
                    trellis.Sphere(leafy, 0.26f, 6, 4);
                }
            }

            District(r, "Trellis", trellis);

            var orchard = new ProcMesh();
            orchard.Cylinder(M("DarkWood", 0x6B4A33, 0.2f), 0.14f, 0.1f, 1.5f, 6, false);
            using (orchard.At(new Vector3(0f, 2.1f, 0f), Vector3.zero, new Vector3(1f, 0.85f, 1f)))
            {
                orchard.Sphere(M("OrchardLeaf", 0x58B04C, 0.15f), 1.05f, 9, 6);
            }

            for (int i = 0; i < 9; i++)
            {
                float a = i * 0.7f, y = 1.8f + (i % 3) * 0.35f;
                using (orchard.At(new Vector3(Mathf.Cos(a) * 0.95f, y, Mathf.Sin(a) * 0.95f)))
                {
                    orchard.Sphere(i % 3 == 0 ? M("Orange", 0xFFA21F, 0.4f) : tomato, 0.1f, 6, 4);
                }
            }

            District(r, "TreeOrchard", orchard);

            Material pinkP() => M("FlowerPink", 0xFF7FB8, 0.3f);
        }

        // =================================================================== COMMERCIAL

        private enum Brand
        {
            Bakery,
            Pharmacy,
            Electronics,
            ToyStore,
            Florist,
            Supermarket,
        }

        private static void CommercialModels(Result r, CampaignRandom random)
        {
            foreach (Brand brand in (Brand[])Enum.GetValues(typeof(Brand)))
            {
                District(r, "Shop" + brand, BrandShop(brand, random));
            }

            // ---- Market stalls (fruit / vegetables / flowers)
            Material[] canopies = { M("StallRed", 0xE04A5A, 0.3f), M("StallGreen", 0x3FA36A, 0.3f), M("StallViolet", 0x8A5CFF, 0.3f) };
            Material[][] goods =
            {
                new[] { M("Tomato", 0xE8423A, 0.45f), M("Orange", 0xFFA21F, 0.4f), M("AppleGreen", 0x9BD34A, 0.4f), M("Banana", 0xFFE04A, 0.4f) },
                new[] { M("Cabbage", 0x5BB36A, 0.25f), M("Carrot", 0xFF8A2A, 0.3f), M("Eggplant", 0x6A3F9A, 0.5f), M("Lettuce", 0x7BD35A, 0.25f) },
                new[] { M("FlowerPink", 0xFF7FB8, 0.3f), M("FlowerViolet", 0xA77BFF, 0.3f), _p.White, _p.Hazard },
            };
            for (int v = 0; v < 3; v++)
            {
                var stall = new ProcMesh();
                foreach (float x in new[] { -1.15f, 1.15f })
                {
                    foreach (float z in new[] { -0.6f, 0.6f })
                    {
                        using (stall.At(new Vector3(x, 0f, z)))
                        {
                            stall.Cylinder(_p.Wood, 0.05f, 0.05f, z > 0f ? 2.3f : 2.6f, 6);
                        }
                    }
                }

                using (stall.At(new Vector3(0f, 0.8f, 0f)))
                {
                    stall.BevelBlock(_p.Wood, new Vector3(2.4f, 0.1f, 1.2f), 0.02f);
                    for (int c = 0; c < 4; c++)
                    {
                        using (stall.At(new Vector3(-0.85f + c * 0.57f, 0.1f, 0.1f)))
                        {
                            stall.Box(M("FarmPlankDark", 0x7A5537, 0.2f), new Vector3(0.5f, 0.12f, 0.7f));
                            for (int k = 0; k < 6; k++)
                            {
                                using (stall.At(new Vector3(-0.14f + (k % 3) * 0.14f, 0.12f, -0.15f + (k / 3) * 0.3f)))
                                {
                                    stall.Sphere(goods[v][c], 0.08f, 6, 4);
                                }
                            }
                        }
                    }
                }

                for (int i = 0; i < 6; i++)
                {
                    using (stall.At(new Vector3(-1.25f + i * 0.5f + 0.25f, 2.45f, 0f), new Vector3(-7f, 0f, 0f)))
                    {
                        stall.Box(i % 2 == 0 ? canopies[v] : _p.White, new Vector3(0.5f, 0.05f, 1.6f));
                    }
                }

                using (stall.At(new Vector3(0f, 2.15f, 0.85f)))
                {
                    stall.BevelBox(_p.SignBoard, new Vector3(1.4f, 0.3f, 0.05f), 0.02f);
                    using (stall.At(new Vector3(0f, 0f, 0.03f)))
                    {
                        stall.Box(_p.Neons[v % 4], new Vector3(1.1f, 0.1f, 0.02f));
                    }
                }

                District(r, "MarketStall_" + v, stall);
            }

            // ---- Shopping cart (absorbable)
            var cart = new ProcMesh();
            Material wire = M("CartRed", 0xD9374A, 0.5f, 0.4f);
            using (cart.At(new Vector3(0f, 0.6f, 0f)))
            {
                cart.Box(wire, new Vector3(0.8f, 0.03f, 0.5f));
                foreach (float z in new[] { -0.25f, 0.25f })
                {
                    using (cart.At(new Vector3(0f, 0.2f, z)))
                    {
                        cart.Box(wire, new Vector3(0.8f, 0.4f, 0.025f));
                    }
                }

                foreach (float x in new[] { -0.4f, 0.4f })
                {
                    using (cart.At(new Vector3(x, 0.2f, 0f)))
                    {
                        cart.Box(wire, new Vector3(0.025f, 0.4f, 0.5f));
                    }
                }
            }

            cart.Tube(_p.Chrome, new[] { new Vector3(-0.4f, 1.0f, -0.25f), new Vector3(-0.55f, 1.05f, -0.25f), new Vector3(-0.55f, 1.05f, 0.25f), new Vector3(-0.4f, 1.0f, 0.25f) }, 0.02f, 4);
            foreach (float x in new[] { -0.32f, 0.32f })
            {
                foreach (float z in new[] { -0.2f, 0.2f })
                {
                    cart.Tube(_p.Chrome, new[] { new Vector3(x, 0.6f, z), new Vector3(x, 0.08f, z) }, 0.015f, 4);
                    using (cart.At(new Vector3(x, 0.06f, z)))
                    {
                        cart.Sphere(_p.Rubber, 0.06f, 5, 3);
                    }
                }
            }

            Prop(r, "ShoppingCart", cart);
        }

        /// <summary>Brand shop: shopfront architecture (plinth, display window, door, awning, sign) in the brand's colours
        /// plus a big ROOFTOP ICON that identifies the shop from the gameplay camera (green cross, donut, screen, star,
        /// flower, cart). The supermarket is wider (11 m) with a glass front and sliding doors.</summary>
        private static ProcMesh BrandShop(Brand brand, CampaignRandom random)
        {
            var pm = new ProcMesh();
            bool mart = brand == Brand.Supermarket;
            float w = mart ? 11f : 6.8f, d = mart ? 7.5f : 5.8f, h = mart ? 4.4f : 3.8f;
            Material wall, roofTop, awnA, awnB, neon;
            switch (brand)
            {
                case Brand.Bakery:
                    wall = M("BakeryCream", 0xFFE3C2, 0.25f); roofTop = _p.Roofs[2]; awnA = M("BakeryPink", 0xFF8FB8, 0.3f); awnB = _p.White; neon = _p.Neons[0];
                    break;
                case Brand.Pharmacy:
                    wall = _p.Walls[7]; roofTop = _p.Roofs[4]; awnA = M("PharmaGreen", 0x2FB36A, 0.3f); awnB = _p.White; neon = G("PharmaGlow", 0x3CFF8A, 2.6f);
                    break;
                case Brand.Electronics:
                    wall = M("ElectroNavy", 0x34406B, 0.3f); roofTop = _p.Roofs[0]; awnA = _p.Neons[2]; awnB = M("ElectroDark", 0x23284A, 0.3f); neon = _p.Neons[2];
                    break;
                case Brand.ToyStore:
                    wall = _p.Walls[3]; roofTop = _p.Roofs[1]; awnA = _p.Red; awnB = M("ToyBlue", 0x3F7FE0, 0.3f); neon = _p.Neons[3];
                    break;
                case Brand.Florist:
                    wall = _p.Walls[5]; roofTop = _p.Roofs[4]; awnA = M("FloristGreen", 0x4F9A5A, 0.3f); awnB = M("FlowerPink", 0xFF7FB8, 0.3f); neon = _p.Neons[0];
                    break;
                default:
                    wall = _p.White; roofTop = _p.Roofs[0]; awnA = _p.Red; awnB = _p.White; neon = _p.Neons[3];
                    break;
            }

            pm.BevelBlock(_p.Concrete, new Vector3(w + 0.3f, 0.25f, d + 0.3f), 0.06f);
            using (pm.At(new Vector3(0f, 0.25f, 0f)))
            {
                pm.BevelBlock(wall, new Vector3(w, h, d), 0.07f);
                if (mart)
                {
                    using (pm.At(new Vector3(0f, h - 0.55f, 0f)))
                    {
                        pm.BevelBox(_p.Red, new Vector3(w + 0.08f, 0.5f, d + 0.08f), 0.04f); // brand band
                    }
                }

                using (pm.At(new Vector3(0f, h, 0f)))
                {
                    pm.BevelBlock(_p.Trim, new Vector3(w + 0.32f, 0.26f, d + 0.32f), 0.07f);
                    using (pm.At(new Vector3(0f, 0.26f, 0f)))
                    {
                        KitParts.Parapet(pm, wall, _p.Trim, roofTop, w + 0.1f, d + 0.1f, 0.45f);
                        using (pm.At(new Vector3(-w * 0.3f, 0f, -d * 0.25f)))
                        {
                            KitParts.ACUnit(pm, _p.Metal, _p.DarkMetal);
                        }

                        using (pm.At(new Vector3(0f, 0f, d * 0.08f)))
                        {
                            RooftopIcon(pm, brand, neon, random);
                        }
                    }
                }

                float front = d * 0.5f;
                if (mart)
                {
                    using (pm.At(new Vector3(0f, 1.6f, front)))
                    {
                        KitParts.Window(pm, _p.DarkTrim, _p.ShopGlow, w * 0.86f, 2.6f, 5, 0, false, 0.12f);
                    }

                    using (pm.At(new Vector3(0f, 3.85f, front)))
                    {
                        KitParts.NeonSign(pm, _p.Red, _p.NeonWhite, _p.NeonWhite, w * 0.6f, 0.75f, random);
                    }

                    using (pm.At(new Vector3(0f, 3.05f, front)))
                    {
                        pm.BevelBox(_p.White, new Vector3(4.2f, 0.18f, 1.6f), 0.04f); // entrance canopy
                    }
                }
                else
                {
                    using (pm.At(new Vector3(-w * 0.18f, 1.45f, front)))
                    {
                        KitParts.Window(pm, _p.DarkTrim, _p.ShopGlow, w * 0.52f, 1.9f, 2, 0, false, 0.12f);
                    }

                    using (pm.At(new Vector3(-w * 0.18f, 0.32f, front + 0.08f)))
                    {
                        pm.BevelBox(_p.Trim, new Vector3(w * 0.52f + 0.2f, 0.42f, 0.16f), 0.04f);
                    }

                    using (pm.At(new Vector3(w * 0.3f, 0f, front)))
                    {
                        KitParts.Door(pm, _p.DarkTrim, _p.Door, _p.ShopGlow, _p.Chrome, 1.05f, 2.35f);
                    }

                    using (pm.At(new Vector3(0f, 2.75f, front)))
                    {
                        KitParts.Awning(pm, awnA, awnB, w * 0.92f, 1.15f, 7);
                    }

                    using (pm.At(new Vector3(0f, 3.3f, front)))
                    {
                        KitParts.NeonSign(pm, _p.SignBoard, neon, _p.NeonWhite, w * 0.72f, 0.62f, random);
                    }
                }

                // brand details at the shop front
                switch (brand)
                {
                    case Brand.Pharmacy:
                        using (pm.At(new Vector3(w * 0.5f + 0.06f, 2.6f, front - 0.5f), new Vector3(0f, 90f, 0f)))
                        {
                            pm.Box(_p.White, new Vector3(0.9f, 0.9f, 0.08f));
                            using (pm.At(new Vector3(0f, 0f, 0.06f)))
                            {
                                Cross(pm, neon, 0.7f, 0.22f, 0.06f);
                            }
                        }

                        break;
                    case Brand.Florist:
                        for (int i = 0; i < 4; i++)
                        {
                            using (pm.At(new Vector3(-w * 0.38f + i * 0.6f, 0f, front + 0.55f)))
                            {
                                pm.Cylinder(_p.Wood, 0.2f, 0.24f, 0.4f, 8);
                                using (pm.At(new Vector3(0f, 0.5f, 0f)))
                                {
                                    pm.Sphere(i % 2 == 0 ? awnB : _p.Hazard, 0.24f, 7, 4);
                                }
                            }
                        }

                        break;
                }
            }

            BackFacade(pm, w, d, 1, h, 0.25f, random);
            return pm;
        }

        /// <summary>Roof-mounted brand icon on a short frame, ~1.5-2 m tall (origin = roof level).</summary>
        private static void RooftopIcon(ProcMesh pm, Brand brand, Material neon, CampaignRandom random)
        {
            foreach (float x in new[] { -0.5f, 0.5f })
            {
                using (pm.At(new Vector3(x, 0f, 0f)))
                {
                    pm.Box(_p.DarkMetal, new Vector3(0.08f, 1.2f, 0.08f));
                }
            }

            using (pm.At(new Vector3(0f, 1.6f, 0f)))
            {
                switch (brand)
                {
                    case Brand.Pharmacy:
                        using (pm.At(Vector3.zero, new Vector3(-20f, 0f, 0f)))
                        {
                            pm.BevelBox(_p.White, new Vector3(1.8f, 1.8f, 0.2f), 0.06f);
                            using (pm.At(new Vector3(0f, 0f, 0.12f)))
                            {
                                Cross(pm, neon, 1.5f, 0.48f, 0.1f);
                            }
                        }

                        break;
                    case Brand.Bakery:
                        using (pm.At(Vector3.zero, new Vector3(70f, 0f, 0f)))
                        {
                            pm.Torus(M("Dough", 0xE0A35E, 0.3f), 0.62f, 0.3f, 18, 8);
                            using (pm.At(new Vector3(0f, 0.12f, 0f)))
                            {
                                pm.Torus(M("BakeryPink", 0xFF8FB8, 0.3f), 0.62f, 0.24f, 18, 6);
                            }

                            for (int i = 0; i < 10; i++)
                            {
                                float a = i * 0.63f;
                                using (pm.At(new Vector3(Mathf.Cos(a) * 0.62f, 0.36f, Mathf.Sin(a) * 0.62f), new Vector3(0f, i * 40f, 0f)))
                                {
                                    pm.Box(_p.Neons[i % 4], new Vector3(0.14f, 0.04f, 0.04f));
                                }
                            }
                        }

                        break;
                    case Brand.Electronics:
                        using (pm.At(Vector3.zero, new Vector3(-20f, 0f, 0f)))
                        {
                            pm.BevelBox(_p.DarkTrim, new Vector3(2.2f, 1.4f, 0.2f), 0.06f);
                            using (pm.At(new Vector3(0f, 0f, 0.11f)))
                            {
                                pm.Box(neon, new Vector3(1.9f, 1.1f, 0.03f));
                                using (pm.At(new Vector3(0.05f, 0f, 0.02f)))
                                {
                                    pm.Extrude(_p.NeonWhite, new[] { new Vector2(-0.22f, 0f), new Vector2(0.25f, 0f), new Vector2(0f, 0.3f) }, 0.02f); // play icon
                                }
                            }
                        }

                        break;
                    case Brand.ToyStore:
                        using (pm.At(Vector3.zero, new Vector3(-90f + 20f, 0f, 0f)))
                        {
                            var star = new Vector2[10];
                            for (int i = 0; i < 10; i++)
                            {
                                float a = (90f + i * 36f) * Mathf.Deg2Rad, rr = i % 2 == 0 ? 1.0f : 0.45f;
                                star[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr;
                            }

                            pm.Extrude(_p.Neons[3], star, 0.22f);
                        }

                        break;
                    case Brand.Florist:
                        for (int i = 0; i < 6; i++)
                        {
                            float a = i * Mathf.PI / 3f;
                            using (pm.At(new Vector3(Mathf.Cos(a) * 0.5f, Mathf.Sin(a) * 0.5f, 0f), Vector3.zero, new Vector3(1f, 1f, 0.4f)))
                            {
                                pm.Sphere(M("FlowerPink", 0xFF7FB8, 0.3f), 0.38f, 8, 5);
                            }
                        }

                        using (pm.At(new Vector3(0f, 0f, 0.08f)))
                        {
                            pm.Sphere(_p.Hazard, 0.3f, 8, 5);
                        }

                        break;
                    default: // supermarket: giant shopping cart
                        using (pm.At(new Vector3(0f, -0.2f, 0f), new Vector3(0f, 0f, 0f), new Vector3(2.2f, 2.2f, 2.2f)))
                        {
                            pm.Box(_p.Red, new Vector3(0.8f, 0.05f, 0.5f));
                            foreach (float z in new[] { -0.25f, 0.25f })
                            {
                                using (pm.At(new Vector3(0f, 0.2f, z)))
                                {
                                    pm.Box(_p.Red, new Vector3(0.8f, 0.4f, 0.04f));
                                }
                            }

                            using (pm.At(new Vector3(-0.45f, 0.35f, 0f)))
                            {
                                pm.Box(_p.NeonWhite, new Vector3(0.05f, 0.05f, 0.55f));
                            }
                        }

                        break;
                }
            }
        }

        // =================================================================== RESIDENTIAL

        private static void ResidentialModels(Result r, CampaignRandom random)
        {
            Material[] walls = { _p.Walls[0], _p.Walls[6], _p.Walls[5], _p.Walls[1], _p.Walls[7], _p.Walls[3] };
            Material[] roofs = { _p.RoofRed, M("RoofBlue", 0x3F6FB8, 0.3f), M("RoofYellow", 0xE8B23C, 0.3f), M("RoofGreen", 0x3F8E5F, 0.3f), _p.RoofRed, M("RoofBlue", 0x3F6FB8, 0.3f) };
            Material[] shutters = { M("ShutterGreen", 0x3F8E5F, 0.3f), M("ShutterBlue", 0x3F6FB8, 0.3f), _p.Red, M("ShutterNavy", 0x2F3F6B, 0.3f) };
            for (int v = 0; v < 6; v++)
            {
                District(r, "House_" + v, House(v, walls[v], roofs[v], shutters[v % shutters.Length], random));
            }

            // ---- White picket fence (3 m)
            var picket = new ProcMesh();
            for (int i = 0; i < 10; i++)
            {
                using (picket.At(new Vector3(-1.4f + i * 0.31f, 0.42f, 0f)))
                {
                    picket.Box(_p.White, new Vector3(0.1f, 0.84f, 0.04f));
                    using (picket.At(new Vector3(0f, 0.42f, 0f), new Vector3(0f, 0f, 45f)))
                    {
                        picket.Box(_p.White, new Vector3(0.07f, 0.07f, 0.04f));
                    }
                }
            }

            foreach (float y in new[] { 0.25f, 0.62f })
            {
                using (picket.At(new Vector3(0f, y, -0.04f)))
                {
                    picket.Box(_p.White, new Vector3(3.05f, 0.07f, 0.04f));
                }
            }

            District(r, "PicketFence", picket);

            // ---- Garden gnome + dog house (absorbable)
            var gnome = new ProcMesh();
            gnome.Cylinder(M("GnomeBlue", 0x3F6FB8, 0.4f), 0.11f, 0.08f, 0.2f, 8);
            using (gnome.At(new Vector3(0f, 0.24f, 0f)))
            {
                gnome.Sphere(M("Skin", 0xF2C2A0, 0.3f), 0.06f, 6, 4);
                using (gnome.At(new Vector3(0f, -0.04f, 0.04f)))
                {
                    gnome.Sphere(_p.White, 0.05f, 6, 4);
                }

                using (gnome.At(new Vector3(0f, 0.03f, 0f)))
                {
                    gnome.Cylinder(_p.Red, 0.07f, 0f, 0.16f, 8);
                }
            }

            Prop(r, "GardenGnome", gnome);

            var dog = new ProcMesh();
            dog.BevelBlock(_p.Walls[1], new Vector3(0.9f, 0.6f, 1.0f), 0.03f);
            using (dog.At(new Vector3(0f, 0.6f, 0f), new Vector3(0f, 90f, 0f)))
            {
                dog.GableRoof(_p.RoofRed, _p.Walls[1], new Vector3(1.2f, 0.4f, 1.1f), 0.05f, 0.08f);
            }

            using (dog.At(new Vector3(0f, 0.25f, 0.51f)))
            {
                dog.Box(_p.Black, new Vector3(0.36f, 0.42f, 0.02f));
            }

            using (dog.At(new Vector3(0.55f, 0f, 0.5f)))
            {
                dog.Cylinder(_p.Red, 0.12f, 0.1f, 0.06f, 10);
            }

            Prop(r, "DogHouse", dog);
        }

        /// <summary>Suburban house: 1 or 2 storeys, gable roof in a bold colour (red / blue / yellow / green), framed
        /// windows with shutters and flower boxes, porch with posts and a mini gable, chimney, attached garage on some
        /// variants. ~7 x 6 m, 5-8 m tall.</summary>
        private static ProcMesh House(int v, Material wall, Material roof, Material shutter, CampaignRandom random)
        {
            var pm = new ProcMesh();
            bool twoStorey = v % 3 == 1;
            bool garage = v % 2 == 0;
            float w = 6.4f, d = 5.6f, storey = 2.9f;
            float H = storey * (twoStorey ? 2 : 1);
            pm.BevelBlock(_p.Concrete, new Vector3(w + 0.3f, 0.3f, d + 0.3f), 0.05f);
            using (pm.At(new Vector3(0f, 0.3f, 0f)))
            {
                pm.BevelBlock(wall, new Vector3(w, H, d), 0.07f);
                using (pm.At(new Vector3(0f, H, 0f)))
                {
                    pm.BevelBox(_p.Trim, new Vector3(w + 0.2f, 0.16f, d + 0.2f), 0.04f);
                    using (pm.At(new Vector3(0f, 0.08f, 0f)))
                    {
                        pm.GableRoof(roof, wall, new Vector3(w + 0.8f, twoStorey ? 2.0f : 2.3f, d + 0.9f), 0.14f, 0.2f);
                        using (pm.At(new Vector3(w * 0.28f, 0.5f, -d * 0.18f)))
                        {
                            pm.BevelBlock(_p.Brick, new Vector3(0.6f, 2.0f, 0.6f), 0.04f);
                            using (pm.At(new Vector3(0f, 2.0f, 0f)))
                            {
                                pm.BevelBlock(_p.DarkTrim, new Vector3(0.75f, 0.12f, 0.75f), 0.03f);
                            }
                        }

                        if (!twoStorey)
                        {
                            using (pm.At(new Vector3(-w * 0.18f, 0.45f, d * 0.22f)))
                            {
                                pm.BevelBlock(wall, new Vector3(1.3f, 0.95f, 1.1f), 0.04f); // dormer
                                using (pm.At(new Vector3(0f, 0.95f, 0f), new Vector3(0f, 90f, 0f)))
                                {
                                    pm.GableRoof(roof, wall, new Vector3(1.4f, 0.55f, 1.55f), 0.08f, 0.1f);
                                }

                                using (pm.At(new Vector3(0f, 0.5f, 0.56f)))
                                {
                                    KitParts.Window(pm, _p.Trim, _p.GlassLit, 0.7f, 0.55f, 1, 0, false, 0.07f);
                                }
                            }
                        }
                    }
                }

                float front = d * 0.5f;
                int floorsN = twoStorey ? 2 : 1;
                for (int f = 0; f < floorsN; f++)
                {
                    foreach (float x in f == 0 ? new[] { -w * 0.27f } : new[] { -w * 0.27f, w * 0.22f })
                    {
                        using (pm.At(new Vector3(x, f * storey + 1.5f, front)))
                        {
                            KitParts.Window(pm, _p.Trim, random.Chance(0.5f) ? _p.GlassLit : _p.Glass, 1.2f, 1.15f, 1, 1, true, 0.09f);
                            foreach (float s in new[] { -1f, 1f })
                            {
                                using (pm.At(new Vector3(s * 0.85f, 0f, 0.05f)))
                                {
                                    pm.BevelBox(shutter, new Vector3(0.38f, 1.2f, 0.06f), 0.02f);
                                }
                            }

                            using (pm.At(new Vector3(0f, -0.78f, 0.18f)))
                            {
                                pm.BevelBox(_p.Wood, new Vector3(1.2f, 0.18f, 0.24f), 0.03f);
                                for (int k = 0; k < 4; k++)
                                {
                                    using (pm.At(new Vector3(-0.42f + k * 0.28f, 0.14f, 0f)))
                                    {
                                        pm.Sphere(k % 2 == 0 ? M("FlowerPink", 0xFF7FB8, 0.3f) : _p.Hazard, 0.09f, 5, 3);
                                    }
                                }
                            }
                        }
                    }
                }

                // front door + porch
                using (pm.At(new Vector3(w * 0.2f, 0f, front)))
                {
                    KitParts.Door(pm, _p.Trim, shutter, _p.GlassLit, _p.Chrome, 1.0f, 2.2f);
                    using (pm.At(new Vector3(0f, 2.55f, 0.75f)))
                    {
                        pm.GableRoof(roof, _p.Trim, new Vector3(1.9f, 0.5f, 1.6f), 0.08f, 0.1f);
                    }

                    foreach (float x in new[] { -0.8f, 0.8f })
                    {
                        using (pm.At(new Vector3(x, 0f, 1.35f)))
                        {
                            pm.Cylinder(_p.Trim, 0.07f, 0.07f, 2.55f, 8);
                        }
                    }

                    using (pm.At(new Vector3(0f, 0f, 0.8f)))
                    {
                        pm.BevelBlock(_p.Concrete, new Vector3(1.9f, 0.18f, 1.4f), 0.03f);
                    }
                }

                // side windows
                foreach (float s in new[] { -1f, 1f })
                {
                    using (pm.At(new Vector3(s * w * 0.5f, 1.5f, 0f), new Vector3(0f, s * 90f, 0f)))
                    {
                        KitParts.Window(pm, _p.Trim, _p.Glass, 1.0f, 1.0f, 1, 0, true, 0.08f);
                    }
                }
            }

            if (garage)
            {
                using (pm.At(new Vector3(w * 0.5f + 1.9f, 0f, -0.3f)))
                {
                    pm.BevelBlock(_p.Concrete, new Vector3(3.8f, 0.2f, d - 0.3f), 0.04f);
                    using (pm.At(new Vector3(0f, 0.2f, 0f)))
                    {
                        pm.BevelBlock(wall, new Vector3(3.6f, 2.7f, d - 0.6f), 0.06f);
                        using (pm.At(new Vector3(0f, 2.7f, 0f)))
                        {
                            KitParts.Parapet(pm, wall, _p.Trim, _p.Roofs[3], 3.7f, d - 0.5f, 0.25f, 0.15f);
                        }

                        using (pm.At(new Vector3(0f, 1.1f, (d - 0.6f) * 0.5f + 0.03f)))
                        {
                            for (int i = 0; i < 5; i++)
                            {
                                using (pm.At(new Vector3(0f, -0.85f + i * 0.42f, 0f)))
                                {
                                    pm.BevelBox(_p.White, new Vector3(2.7f, 0.38f, 0.06f), 0.02f); // ribbed door
                                }
                            }
                        }
                    }
                }
            }

            BackFacade(pm, w, d, twoStorey ? 2 : 1, storey, 0.3f, random);
            return pm;
        }

        // =================================================================== PLAZA

        private static void PlazaModels(Result r, CampaignRandom random)
        {
            // ---- Flag pole
            var flag = new ProcMesh();
            flag.BevelBlock(_p.Concrete, new Vector3(0.7f, 0.3f, 0.7f), 0.05f);
            flag.Cylinder(_p.Chrome, 0.07f, 0.05f, 6.2f, 8);
            using (flag.At(new Vector3(0f, 6.25f, 0f)))
            {
                flag.Sphere(_p.Hazard, 0.1f, 6, 4);
            }

            using (flag.At(new Vector3(0.75f, 5.55f, 0f)))
            {
                flag.Box(_p.Neons[1], new Vector3(1.4f, 0.9f, 0.03f));
                using (flag.At(new Vector3(0f, 0f, 0.02f)))
                {
                    flag.Torus(_p.NeonWhite, 0.24f, 0.04f, 14, 3);
                }
            }

            District(r, "FlagPole", flag);

            // ---- Hijacked LED warning board (zombie alert)
            var board = new ProcMesh();
            Material alert = G("AlertRed", 0xFF3B4E, 2.8f);
            foreach (float x in new[] { -1.3f, 1.3f })
            {
                using (board.At(new Vector3(x, 0f, 0f)))
                {
                    board.BevelBlock(_p.DarkMetal, new Vector3(0.18f, 2.0f, 0.18f), 0.03f);
                }
            }

            using (board.At(new Vector3(0f, 2.9f, 0f)))
            {
                board.BevelBox(_p.DarkTrim, new Vector3(3.3f, 1.9f, 0.25f), 0.06f);
                using (board.At(new Vector3(0f, 0f, 0.13f)))
                {
                    board.Box(M("LedBlack", 0x14151F, 0.6f), new Vector3(3.0f, 1.6f, 0.02f));
                    using (board.At(new Vector3(-0.75f, 0.1f, 0.02f)))
                    {
                        board.Extrude(alert, new[] { new Vector2(-0.6f, -0.5f), new Vector2(0.6f, -0.5f), new Vector2(0f, 0.55f) }, 0.02f);
                    }

                    using (board.At(new Vector3(0.65f, 0.25f, 0.02f)))
                    {
                        board.Box(_p.Necro, new Vector3(1.2f, 0.18f, 0.02f));
                        using (board.At(new Vector3(0f, -0.35f, 0f)))
                        {
                            board.Box(alert, new Vector3(1.2f, 0.18f, 0.02f));
                        }

                        using (board.At(new Vector3(0f, -0.7f, 0f)))
                        {
                            board.Box(_p.Neons[3], new Vector3(0.9f, 0.14f, 0.02f));
                        }
                    }
                }
            }

            District(r, "WarningBoard", board);
        }
    }
}
