using System.Text;
using AlienDefense.Base.Headquarters;
using AlienDefense.EditorTools.TowerModels;
using UnityEngine;

namespace AlienDefense.EditorTools.BaseHeadquarters
{
    /// <summary>Geometry of the headquarters. Layout (base local space, metres, y = 0 is the ground):
    /// theta is measured from +Z (the landing pad / gameplay camera side, where the door is) towards +X.
    ///
    ///   deck      octagon r 4.85, top 0.32 (skirt down to -0.55 hides uneven ground)
    ///   building  16-sided wall r 3.05 from 0.45 to 1.5, flange to r 3.65, interior floor 1.87
    ///   dome      glass hemisphere r 2.94 on the floor ring, 8 thin ribs, crown + beacon (top 5.1)
    ///   interior  holo command table (centre), energy core (theta 180), technician console (240), lab (120),
    ///             two terminals (60 / 300) the assistant walks between
    ///   deck ring cargo (30-60), energy storage (300-340), research dish (90), radar mast (270),
    ///             shield generators (145 / 215), antennas on the flange (125 / 235)
    ///   fence     octagon r 4.6, 16 posts, gates at 0 (walkway to the pad) and 180 (where the enemy road ends)</summary>
    public static partial class BaseHeadquartersBuilder
    {
        private static GameObject BuildMaster(StringBuilder report)
        {
            Model m = Begin("PF_BaseHQ");
            Transform root = m.Root.transform;

            BuildDeck(m, Group(root, "Deck"));
            BuildBuilding(m, Group(root, "Building"));
            BuildDome(m, Group(root, "Dome"));
            Transform interior = Group(root, "Interior", new Vector3(0f, FloorY, 0f));
            BuildInterior(m, interior);
            BuildCrew(m, Group(root, "Crew", new Vector3(0f, FloorY, 0f)), report);
            BuildProps(m, Group(root, "Props", new Vector3(0f, DeckTop, 0f)));
            BuildFence(m, Group(root, FenceGroupName, new Vector3(0f, DeckTop, 0f)),
                Group(root, OutskirtsGroupName, new Vector3(0f, DeckTop, 0f)));
            BuildThemes(m, root);

            // Shadow budget: only the building body and the tall deck equipment cast shadows. The deck is the ground,
            // the interior sits under glass, the fence is thin - each caster would add shadow-pass draw calls.
            foreach (Transform group in root)
            {
                if (group.name != "Building" && group.name != "Props")
                {
                    NoShadows(group);
                }
            }

            var view = m.Root.AddComponent<BaseHeadquartersView>();
            view.EditorSetup(m.LowQuality.ToArray());
            return SavePersistent(m, MasterPrefabPath, report);
        }

        /// <summary>XZ octagon with corners at theta 22.5 + 45k (flat sides face +-X and +-Z).</summary>
        private static Vector2[] Octagon(float radius)
        {
            var points = new Vector2[8];
            for (int k = 0; k < 8; k++)
            {
                Vector3 p = Polar(22.5f + 45f * k, radius);
                points[k] = new Vector2(p.x, p.z);
            }

            return points;
        }

        private static float Apothem(float radius, int sides) => radius * Mathf.Cos(Mathf.PI / sides);

        private static float EdgeLength(float radius, int sides) => 2f * radius * Mathf.Sin(Mathf.PI / sides);

        // ------------------------------------------------------------------ deck

        private static void BuildDeck(Model m, Transform deck)
        {
            float apothem = Apothem(DeckRadius, 8);
            float edge = EdgeLength(DeckRadius, 8);

            Part(m, deck, SkirtName, pm =>
            {
                using (pm.At(new Vector3(0f, -0.55f, 0f)))
                {
                    pm.Extrude(SkirtMaterials[(int)BaseTheme.Forest], Octagon(DeckRadius + 0.06f), DeckTop + 0.55f - 0.012f, 0.05f, capBottom: false);
                }
            });

            Part(m, deck, "DeckTop", pm =>
            {
                using (pm.At(new Vector3(0f, DeckTop, 0f)))
                {
                    pm.PlanarPolygon(_deck, Octagon(DeckRadius), p => p / 2.2f);
                }

                for (int k = 0; k < 8; k++)
                {
                    using (pm.At(Polar(45f * k, apothem - 0.06f, DeckTop + 0.025f), new Vector3(0f, 45f * k, 0f)))
                    {
                        pm.Box(_gold, new Vector3(edge - 0.12f, 0.05f, 0.1f));
                    }
                }

                foreach (float gate in new[] { 0f, 180f })
                {
                    using (pm.At(Polar(gate, apothem - 0.3f, DeckTop + 0.006f), new Vector3(0f, gate, 0f)))
                    {
                        pm.Box(_hazard, new Vector3(GateHalfWidth * 2f, 0.012f, 0.3f));
                    }
                }

                // Building plinth and the inlaid walkway from the door to the back gate.
                using (pm.At(new Vector3(0f, DeckTop, 0f)))
                {
                    pm.NGon(_darkMetal, 3.32f, 0.13f, 16, 0.04f, 11.25f);
                }

                using (pm.At(new Vector3(0f, DeckTop + 0.004f, (3.3f + apothem) * 0.5f)))
                {
                    pm.Box(_darkMetal, new Vector3(1.5f, 0.008f, apothem - 3.3f));
                }
            });

            Part(m, deck, "DeckLights", pm =>
            {
                foreach (float z in new[] { 3.55f, 3.95f, 4.3f })
                {
                    foreach (float x in new[] { -0.68f, 0.68f })
                    {
                        using (pm.At(new Vector3(x, DeckTop + 0.012f, z)))
                        {
                            pm.Box(_energyCyan, new Vector3(0.14f, 0.02f, 0.14f));
                        }
                    }
                }

                for (int k = 1; k < 7; k++)
                {
                    using (pm.At(Polar(22.5f + 45f * k, 3.45f, DeckTop + 0.012f), new Vector3(0f, 22.5f + 45f * k, 0f)))
                    {
                        pm.Box(_energyCyan, new Vector3(0.22f, 0.02f, 0.1f));
                    }
                }
            }, castShadows: false);
        }

        // ------------------------------------------------------------------ building

        private static void BuildBuilding(Model m, Transform building)
        {
            float apothem = Apothem(WallRadius, 16);

            Part(m, building, "Walls", pm =>
            {
                using (pm.At(new Vector3(0f, DeckTop + 0.13f, 0f)))
                {
                    pm.NGon(_darkMetal, 2.97f, 1.1f, 16, 0f, 11.25f);
                }

                for (int i = 0; i < 16; i++)
                {
                    float theta = i * 22.5f;
                    using (pm.At(Vector3.zero, new Vector3(0f, theta, 0f)))
                    {
                        if (i != 0)
                        {
                            Material panel = i % 4 == 2 ? _purplePanel : _metalPanel;
                            using (pm.At(new Vector3(0f, 1.0f, apothem - 0.02f)))
                            {
                                pm.Box(panel, new Vector3(1.0f, 1.0f, 0.12f));
                            }

                            bool window = i == 2 || i == 3 || i == 5 || i == 6 || i == 10 || i == 11 || i == 13 || i == 14 || i == 8;
                            if (window)
                            {
                                using (pm.At(new Vector3(0f, 1.0f, apothem + 0.045f)))
                                {
                                    pm.Box(_darkMetal, new Vector3(0.72f, 0.27f, 0.02f));
                                }
                            }
                            else
                            {
                                for (int s = 0; s < 3; s++)
                                {
                                    using (pm.At(new Vector3(0f, 0.85f + s * 0.13f, apothem + 0.05f)))
                                    {
                                        pm.Box(_darkMetal, new Vector3(0.62f, 0.05f, 0.03f));
                                    }
                                }
                            }
                        }

                        // Pillar between this face and the next one.
                        using (pm.At(Vector3.zero, new Vector3(0f, 11.25f, 0f)))
                        {
                            using (pm.At(new Vector3(0f, 1.0f, WallRadius - 0.01f)))
                            {
                                pm.BevelBox(_purple, new Vector3(0.17f, 1.1f, 0.22f), 0.03f);
                            }

                            using (pm.At(new Vector3(0f, 0.49f, WallRadius - 0.01f)))
                            {
                                pm.BevelBox(_gold, new Vector3(0.22f, 0.08f, 0.26f), 0.015f);
                            }
                        }
                    }
                }

                BuildDoor(pm, apothem);

                // Flange (the "saucer rim" the dome sits on): steel underside, deep purple top ring, gold lip. Kept
                // narrow (0.33 m overhang) so the panelled walls stay visible from the 50 degree gameplay camera.
                pm.Lathe(_metal, new[]
                {
                    new Vector2(2.9f, 1.47f), new Vector2(3.15f, 1.51f), new Vector2(3.32f, 1.6f), new Vector2(3.38f, 1.69f),
                    new Vector2(3.32f, 1.78f),
                }, 48);
                pm.Lathe(_purple, new[]
                {
                    new Vector2(3.32f, 1.78f), new Vector2(3.15f, 1.845f), new Vector2(2.9f, FloorY),
                }, 48);
                using (pm.At(new Vector3(0f, 1.8f, 0f)))
                {
                    pm.Torus(_gold, 3.3f, 0.028f, 48, 5);
                }

                using (pm.At(new Vector3(0f, 1.49f, 0f)))
                {
                    pm.Torus(_purple, 3.05f, 0.05f, 48, 5);
                }

                // Two antenna masts on the flange.
                foreach (float theta in new[] { 125f, 235f })
                {
                    using (pm.At(Polar(theta, 3.12f, 1.82f)))
                    {
                        pm.Cylinder(_darkMetal, 0.11f, 0.1f, 0.12f, 10);
                        using (pm.At(new Vector3(0f, 0.12f, 0f)))
                        {
                            pm.Cylinder(_metal, 0.065f, 0.06f, 0.7f, 10);
                        }

                        using (pm.At(new Vector3(0f, 0.82f, 0f)))
                        {
                            pm.Cylinder(_purple, 0.05f, 0.045f, 0.55f, 10);
                            pm.Torus(_gold, 0.07f, 0.02f, 12, 5);
                        }

                        using (pm.At(new Vector3(0f, 1.37f, 0f)))
                        {
                            pm.Cylinder(_metal, 0.032f, 0.025f, 0.45f, 8);
                        }

                        using (pm.At(new Vector3(0f, 1.86f, 0f)))
                        {
                            pm.Sphere(_beacon, 0.065f, 10, 6);
                        }
                    }
                }
            });

            Part(m, building, "Windows", pm =>
            {
                foreach (int i in new[] { 2, 3, 5, 6, 8, 10, 11, 13, 14 })
                {
                    using (pm.At(Vector3.zero, new Vector3(0f, i * 22.5f, 0f)))
                    using (pm.At(new Vector3(0f, 1.0f, apothem + 0.06f)))
                    {
                        pm.Box(_window, new Vector3(0.62f, 0.18f, 0.02f));
                    }
                }

                // Door seam + door-side lights.
                using (pm.At(new Vector3(0f, 0.93f, apothem + 0.012f)))
                {
                    pm.Box(_energyCyan, new Vector3(0.035f, 0.9f, 0.075f));
                }

                foreach (float x in new[] { -0.72f, 0.72f })
                {
                    using (pm.At(new Vector3(x, 1.12f, apothem + 0.07f)))
                    {
                        pm.Box(_energyCyan, new Vector3(0.06f, 0.34f, 0.03f));
                    }
                }
            }, castShadows: false);

            Part(m, building, "FlangeLights", pm => pm.Band(_lightStrip, 3.392f, 1.66f, 1.72f, 48, 1f), castShadows: false);
        }

        private static void BuildDoor(ProcMesh pm, float apothem)
        {
            float z = apothem + 0.0f;
            foreach (float x in new[] { -0.52f, 0.52f })
            {
                using (pm.At(new Vector3(x, 0.96f, z)))
                {
                    pm.BevelBox(_gold, new Vector3(0.12f, 1.02f, 0.2f), 0.02f);
                }
            }

            using (pm.At(new Vector3(0f, 1.43f, z)))
            {
                pm.BevelBox(_gold, new Vector3(1.16f, 0.12f, 0.2f), 0.02f);
            }

            foreach (float x in new[] { -0.235f, 0.235f })
            {
                using (pm.At(new Vector3(x, 0.92f, z - 0.01f)))
                {
                    pm.Box(_metalPanel, new Vector3(0.45f, 0.94f, 0.06f));
                }

                foreach (float y in new[] { 0.68f, 1.16f })
                {
                    using (pm.At(new Vector3(x, y, z + 0.015f)))
                    {
                        pm.Box(_purple, new Vector3(0.42f, 0.05f, 0.04f));
                    }
                }
            }

            using (pm.At(new Vector3(0f, 1.5f, z + 0.22f)))
            {
                pm.BevelBox(_purple, new Vector3(1.5f, 0.07f, 0.55f), 0.02f);
            }

            using (pm.At(new Vector3(0f, DeckTop + 0.065f, z + 0.2f)))
            {
                pm.Box(_darkMetal, new Vector3(1.3f, 0.13f, 0.34f));
            }

            using (pm.At(new Vector3(0f, DeckTop + 0.135f, z + 0.33f)))
            {
                pm.Box(_hazard, new Vector3(1.3f, 0.01f, 0.08f));
            }
        }

        // ------------------------------------------------------------------ dome

        private static void BuildDome(Model m, Transform dome)
        {
            Part(m, dome, "DomeFrame", pm =>
            {
                using (pm.At(new Vector3(0f, FloorY + 0.03f, 0f)))
                {
                    pm.Torus(_purple, DomeRadius + 0.02f, 0.085f, 48, 6);
                }

                using (pm.At(new Vector3(0f, FloorY + 0.13f, 0f)))
                {
                    pm.Torus(_gold, DomeRadius + 0.01f, 0.03f, 48, 5);
                }

                for (int k = 0; k < 8; k++)
                {
                    float theta = 22.5f + 45f * k;
                    var path = new Vector3[13];
                    for (int i = 0; i < path.Length; i++)
                    {
                        float elevation = Mathf.Lerp(6f, 80f, i / (float)(path.Length - 1)) * Mathf.Deg2Rad;
                        float r = DomeRadius + 0.02f;
                        path[i] = Polar(theta, r * Mathf.Cos(elevation), FloorY + r * Mathf.Sin(elevation));
                    }

                    pm.Tube(_metal, path, 0.026f, 6, caps: false);
                }

                float crownR = DomeRadius * Mathf.Cos(80f * Mathf.Deg2Rad);
                float crownY = FloorY + DomeRadius * Mathf.Sin(80f * Mathf.Deg2Rad);
                using (pm.At(new Vector3(0f, crownY, 0f)))
                {
                    pm.Torus(_gold, crownR, 0.03f, 24, 5);
                }
            });

            Part(m, dome, "DomeBeacon", pm =>
            {
                using (pm.At(new Vector3(0f, FloorY + DomeRadius + 0.02f, 0f)))
                {
                    pm.Sphere(_beacon, 0.06f, 10, 6);
                }
            }, castShadows: false);

            const int rows = 14;
            var profile = new Vector2[rows];
            for (int i = 0; i < rows; i++)
            {
                float elevation = Mathf.Lerp(3f, 90f, i / (float)(rows - 1)) * Mathf.Deg2Rad;
                profile[i] = new Vector2(DomeRadius * Mathf.Cos(elevation), FloorY + DomeRadius * Mathf.Sin(elevation));
            }

            profile[rows - 1].x = 0f;
            Part(m, dome, "GlassDome", pm => pm.Lathe(_glassDome, profile, 48), castShadows: false);
        }

        // ------------------------------------------------------------------ interior (floor-relative)

        private static void BuildInterior(Model m, Transform interior)
        {
            Part(m, interior, "Floor", pm =>
            {
                using (pm.At(new Vector3(0f, -0.002f, 0f)))
                {
                    pm.PlanarDisc(_floor, DomeRadius + 0.02f, 64);
                }
            });

            // Holo command table (centre).
            Part(m, interior, "CommandTable", pm =>
            {
                using (pm.At(new Vector3(0f, 0f, 0.1f)))
                {
                    pm.NGon(_purple, 0.4f, 0.6f, 6, 0.04f, 0f);
                    using (pm.At(new Vector3(0f, 0.6f, 0f)))
                    {
                        pm.NGon(_metal, 0.52f, 0.07f, 6, 0.02f, 0f);
                    }

                    using (pm.At(new Vector3(0f, 0.64f, 0f)))
                    {
                        pm.Torus(_gold, 0.5f, 0.018f, 24, 5);
                    }
                }
            });

            Part(m, interior, "CommandTableGlow", pm =>
            {
                using (pm.At(new Vector3(0f, 0.672f, 0.1f)))
                {
                    pm.PlanarDisc(_energyCyan, 0.42f, 24);
                }
            }, castShadows: false);

            // Hologram globe: a wire globe (3 meridians, equator, 2 parallels) plus a tilted orbit ring, one renderer
            // in the cyan energy material, slowly spinning above the table.
            Transform globe = Group(interior, "HoloGlobe", new Vector3(0f, 1.12f, 0.1f));
            GameObject wire = Part(m, globe, "Globe", pm =>
            {
                const float r = 0.27f;
                for (int i = 0; i < 3; i++)
                {
                    using (pm.At(Vector3.zero, new Vector3(90f, 60f * i, 0f)))
                    {
                        pm.Torus(_energyCyan, r, 0.008f, 32, 4);
                    }
                }

                pm.Torus(_energyCyan, r, 0.01f, 32, 4);
                foreach (float lat in new[] { -0.55f, 0.55f })
                {
                    using (pm.At(new Vector3(0f, r * Mathf.Sin(lat), 0f)))
                    {
                        pm.Torus(_energyCyan, r * Mathf.Cos(lat), 0.008f, 28, 4);
                    }
                }

                using (pm.At(Vector3.zero, new Vector3(22f, 0f, 0f)))
                {
                    pm.Torus(_energyCyan, 0.4f, 0.01f, 40, 4);
                }

                pm.Sphere(_energyCyan, 0.05f, 10, 6);
            }, isStatic: false, castShadows: false);
            Spin(m, wire.transform, Vector3.up, 20f);

            // Energy core (theta 180) with two bobbing rings.
            Vector3 core = Polar(180f, 2.15f);
            Part(m, interior, "EnergyCore", pm =>
            {
                using (pm.At(core))
                {
                    pm.NGon(_darkMetal, 0.42f, 0.18f, 8, 0.03f, 22.5f);
                    using (pm.At(new Vector3(0f, 0.18f, 0f)))
                    {
                        pm.Cylinder(_purple, 0.32f, 0.3f, 0.2f, 16);
                    }

                    using (pm.At(new Vector3(0f, 1.63f, 0f)))
                    {
                        pm.Cylinder(_purple, 0.3f, 0.32f, 0.16f, 16);
                    }

                    using (pm.At(new Vector3(0f, 1.79f, 0f)))
                    {
                        pm.NGon(_metal, 0.26f, 0.08f, 8, 0.03f, 22.5f);
                    }

                    for (int i = 0; i < 4; i++)
                    {
                        using (pm.At(Polar(45f + 90f * i, 0.27f, 1.005f)))
                        {
                            pm.Box(_gold, new Vector3(0.04f, 1.25f, 0.04f));
                        }
                    }
                }

                foreach (float theta in new[] { 160f, 200f })
                {
                    Vector3 a = core + Polar(theta, 0.3f, 0.12f);
                    Vector3 b = Polar(theta, 2.9f, 0.22f);
                    pm.Tube(_purple, ProcMesh.Bezier(a, a + Vector3.up * 0.05f + (b - a) * 0.3f, b - (b - a) * 0.2f, b, 10), 0.05f, 6);
                }
            });

            Part(m, interior, "EnergyCoreGlow", pm =>
            {
                using (pm.At(core + new Vector3(0f, 0.38f, 0f)))
                {
                    pm.Cylinder(_core, 0.2f, 0.2f, 1.25f, 20, true, false, false);
                }
            }, castShadows: false);

            // Two containment rings riding slowly up and down the core (one renderer).
            Transform holder = Group(interior, "CoreRings", core + new Vector3(0f, 0.75f, 0f));
            GameObject coreRings = Part(m, holder, "Rings", pm =>
            {
                pm.Torus(_gold, 0.29f, 0.028f, 24, 6);
                using (pm.At(new Vector3(0f, 0.5f, 0f)))
                {
                    pm.Torus(_gold, 0.29f, 0.028f, 24, 6);
                }
            }, isStatic: false);
            Bob(m, coreRings.transform, 0.18f, 3.2f);

            // Technician console (240), lab bench (120), operator panel near the core, two terminals (60 / 300).
            Console(m, interior, "Console_Technician", 240f, 2.25f);
            Part(m, interior, "LabBench", pm =>
            {
                using (pm.At(Polar(120f, 2.25f), new Vector3(0f, 300f, 0f)))
                {
                    pm.BevelBlock(_white, new Vector3(1.1f, 0.6f, 0.45f), 0.03f);
                    using (pm.At(new Vector3(0f, 0.6f, 0f)))
                    {
                        pm.Box(_darkMetal, new Vector3(1.14f, 0.04f, 0.48f));
                    }

                    foreach (float x in new[] { -0.36f, 0f, 0.36f })
                    {
                        using (pm.At(new Vector3(x, 0.62f, -0.06f)))
                        {
                            pm.Cylinder(_darkMetal, 0.085f, 0.085f, 0.03f, 12);
                        }
                    }

                    using (pm.At(new Vector3(0.2f, 0.62f, 0.12f)))
                    {
                        pm.BevelBlock(_purple, new Vector3(0.22f, 0.12f, 0.18f), 0.02f);
                        using (pm.At(new Vector3(0f, 0.12f, 0f)))
                        {
                            pm.Cylinder(_metal, 0.035f, 0.03f, 0.22f, 8);
                        }
                    }

                    using (pm.At(new Vector3(0f, 0.3f, 0.235f)))
                    {
                        pm.Box(_purple, new Vector3(1.0f, 0.06f, 0.02f));
                    }
                }
            });

            Part(m, interior, "LabFlasks", pm =>
            {
                Material[] fills = { _energyCyan, _purple, _gold };
                using (pm.At(Polar(120f, 2.25f), new Vector3(0f, 300f, 0f)))
                {
                    for (int i = 0; i < 3; i++)
                    {
                        using (pm.At(new Vector3(-0.36f + 0.36f * i, 0.65f, -0.06f)))
                        {
                            pm.Cylinder(fills[i], 0.055f, 0.055f, 0.16f + 0.04f * i, 12);
                        }
                    }
                }
            }, castShadows: false);

            Part(m, interior, "OperatorPanel", pm =>
            {
                using (pm.At(Polar(222f, 2.3f), new Vector3(0f, 42f, 0f)))
                {
                    pm.Cylinder(_purple, 0.12f, 0.1f, 0.75f, 10);
                    using (pm.At(new Vector3(0f, 0.82f, 0f), new Vector3(-30f, 0f, 0f)))
                    {
                        pm.BevelBox(_metal, new Vector3(0.44f, 0.3f, 0.06f), 0.015f);
                    }
                }
            });

            foreach (float theta in new[] { 60f, 300f })
            {
                Part(m, interior, "Terminal_" + theta, pm =>
                {
                    using (pm.At(Polar(theta, 2.5f), new Vector3(0f, theta + 180f, 0f)))
                    {
                        pm.Cylinder(_purple, 0.12f, 0.1f, 0.72f, 10);
                        using (pm.At(new Vector3(0f, 0.8f, 0f), new Vector3(-25f, 0f, 0f)))
                        {
                            pm.BevelBox(_metal, new Vector3(0.42f, 0.3f, 0.06f), 0.015f);
                        }
                    }
                });
            }

            Part(m, interior, "Screens", pm =>
            {
                ScreenQuad(pm, Polar(222f, 2.3f), 42f, 0.82f, -30f, 0.36f, 0.22f);
                foreach (float theta in new[] { 60f, 300f })
                {
                    ScreenQuad(pm, Polar(theta, 2.5f), theta + 180f, 0.8f, -25f, 0.34f, 0.22f);
                }
            }, castShadows: false);

            Transform holo = Group(interior, "HoloScreens");
            Part(m, holo, "Panels", pm =>
            {
                foreach (float theta in new[] { 240f, 120f })
                {
                    using (pm.At(Polar(theta, 2.05f, 1.45f), new Vector3(0f, theta + 180f, 0f)))
                    {
                        pm.PanelQuad(_hologram, 0.72f, 0.42f, doubleSided: true);
                    }
                }
            }, castShadows: false);
            m.LowQuality.Add(holo.gameObject);
        }

        private static void ScreenQuad(ProcMesh pm, Vector3 position, float yaw, float height, float tilt, float width, float screenHeight)
        {
            using (pm.At(position, new Vector3(0f, yaw, 0f)))
            using (pm.At(new Vector3(0f, height, 0f), new Vector3(tilt, 0f, 0f)))
            using (pm.At(new Vector3(0f, 0f, 0.032f)))
            {
                pm.PanelQuad(_screen, width, screenHeight);
            }
        }

        /// <summary>Operator desk: local +Z faces the room centre (where the operator stands).</summary>
        private static void Console(Model m, Transform parent, string name, float theta, float radius)
        {
            Vector3 position = Polar(theta, radius);
            float yaw = theta + 180f;
            Part(m, parent, name, pm =>
            {
                using (pm.At(position, new Vector3(0f, yaw, 0f)))
                {
                    pm.BevelBlock(_purple, new Vector3(1.0f, 0.55f, 0.42f), 0.03f);
                    using (pm.At(new Vector3(0f, 0.6f, 0.02f), new Vector3(-18f, 0f, 0f)))
                    {
                        pm.Box(_darkMetal, new Vector3(1.0f, 0.05f, 0.44f));
                    }

                    using (pm.At(new Vector3(0f, 0.98f, -0.15f), new Vector3(-12f, 0f, 0f)))
                    {
                        pm.BevelBox(_metal, new Vector3(0.92f, 0.46f, 0.05f), 0.015f);
                    }

                    using (pm.At(new Vector3(0f, 0.3f, 0.215f)))
                    {
                        pm.Box(_gold, new Vector3(0.9f, 0.05f, 0.02f));
                    }
                }
            });

            Part(m, parent, name + "_Glow", pm =>
            {
                using (pm.At(position, new Vector3(0f, yaw, 0f)))
                {
                    using (pm.At(new Vector3(0f, 0.64f, 0.08f), new Vector3(-18f, 0f, 0f)))
                    {
                        pm.Box(_energyCyan, new Vector3(0.6f, 0.012f, 0.14f));
                    }

                    using (pm.At(new Vector3(0f, 0.98f, -0.12f), new Vector3(-12f, 0f, 0f)))
                    {
                        pm.PanelQuad(_screen, 0.82f, 0.38f);
                    }
                }
            }, castShadows: false);
        }

        // ------------------------------------------------------------------ deck equipment (deck-top relative)

        private static void BuildProps(Model m, Transform props)
        {
            // Cargo (theta 30-60).
            Part(m, props, "Cargo", pm =>
            {
                Crate(pm, Polar(36f, 3.85f), 48f, 0.56f, _purple, _purplePanel);
                using (pm.At(new Vector3(0f, 0.56f, 0f)))
                {
                    Crate(pm, Polar(36f, 3.85f), 61f, 0.42f, _metal, _metalPanel);
                }

                using (pm.At(Polar(57f, 3.88f), new Vector3(0f, 57f + 90f, 0f)))
                {
                    pm.BevelBlock(_metal, new Vector3(1.05f, 0.62f, 0.56f), 0.04f);
                    using (pm.At(new Vector3(0f, 0.31f, 0f)))
                    {
                        pm.Box(_purplePanel, new Vector3(0.96f, 0.54f, 0.58f));
                    }

                    using (pm.At(new Vector3(0f, 0.64f, 0f)))
                    {
                        pm.Box(_gold, new Vector3(1.0f, 0.04f, 0.5f));
                    }
                }

                using (pm.At(Polar(22f, 4.12f), new Vector3(0f, 22f + 70f, 0f)))
                {
                    pm.BevelBlock(_purple, new Vector3(0.36f, 0.18f, 0.2f), 0.02f);
                    using (pm.At(new Vector3(0f, 0.22f, 0f)))
                    {
                        pm.Box(_darkMetal, new Vector3(0.2f, 0.03f, 0.04f));
                    }
                }
            });

            // Energy storage (theta 300-340): battery cells, converter, cables.
            Part(m, props, "EnergyStorage", pm =>
            {
                foreach (float theta in new[] { 304f, 316f, 328f })
                {
                    using (pm.At(Polar(theta, 3.95f)))
                    {
                        pm.Cylinder(_darkMetal, 0.23f, 0.23f, 0.06f, 16);
                        pm.Cylinder(_metal, 0.2f, 0.2f, 0.62f, 16);
                        using (pm.At(new Vector3(0f, 0.62f, 0f)))
                        {
                            pm.Cylinder(_gold, 0.17f, 0.15f, 0.05f, 16);
                        }

                        using (pm.At(new Vector3(0f, 0.67f, 0f)))
                        {
                            pm.Cylinder(_darkMetal, 0.05f, 0.05f, 0.08f, 8);
                        }
                    }
                }

                using (pm.At(Polar(342f, 3.78f), new Vector3(0f, 342f, 0f)))
                {
                    pm.BevelBlock(_darkMetal, new Vector3(0.55f, 0.48f, 0.42f), 0.03f);
                    using (pm.At(new Vector3(0f, 0.48f, 0f)))
                    {
                        pm.Box(_purple, new Vector3(0.45f, 0.04f, 0.32f));
                    }
                }

                Vector3 a = Polar(316f, 3.72f, 0.06f), b = Polar(338f, 3.58f, 0.06f), c = Polar(346f, 3.12f, 0.1f);
                pm.Tube(_rubber, ProcMesh.Bezier(a, a + new Vector3(0.1f, 0f, 0.2f), b - new Vector3(0.2f, 0f, 0f), b, 10), 0.045f, 6);
                pm.Tube(_rubber, ProcMesh.Bezier(b, b + (c - b) * 0.3f + Vector3.up * 0.05f, c - (c - b) * 0.3f, c, 8), 0.045f, 6);
            });

            Part(m, props, "EnergyStorageGlow", pm =>
            {
                foreach (float theta in new[] { 304f, 316f, 328f })
                {
                    using (pm.At(Polar(theta, 3.95f, 0.26f)))
                    {
                        pm.Cylinder(_energyCyan, 0.207f, 0.207f, 0.12f, 16, true, false, false);
                    }
                }

                ScreenQuad(pm, Polar(342f, 3.78f), 342f, 0.3f, 0f, 0.36f, 0.2f);
                using (pm.At(Polar(342f, 3.78f), new Vector3(0f, 342f, 0f)))
                using (pm.At(new Vector3(0f, 0.3f, 0.2f)))
                {
                    pm.Box(_darkMetal, new Vector3(0.42f, 0.26f, 0.01f));
                }
            }, castShadows: false);

            // Research: satellite dish (theta 92) that slowly sweeps, scanner pedestal (76).
            Part(m, props, "ResearchMast", pm =>
            {
                using (pm.At(Polar(92f, 3.95f)))
                {
                    pm.NGon(_darkMetal, 0.2f, 0.1f, 6, 0.02f, 0f);
                    using (pm.At(new Vector3(0f, 0.1f, 0f)))
                    {
                        pm.Cylinder(_metal, 0.08f, 0.06f, 1.9f, 10); // as tall as the radar mast opposite (symmetry)
                    }
                }

                using (pm.At(Polar(74f, 4.12f), new Vector3(0f, 74f, 0f)))
                {
                    pm.Cylinder(_purple, 0.1f, 0.08f, 0.62f, 10);
                    using (pm.At(new Vector3(0f, 0.68f, 0f), new Vector3(-30f, 0f, 0f)))
                    {
                        pm.BevelBox(_metal, new Vector3(0.36f, 0.26f, 0.05f), 0.015f);
                    }
                }
            });

            Transform yoke = Group(props, "DishYoke", Polar(92f, 3.95f, 2.0f));
            GameObject yokePart = Part(m, yoke, "Yoke", pm =>
            {
                pm.Box(_purple, new Vector3(0.12f, 0.2f, 0.12f));
                using (pm.At(new Vector3(0f, 0.16f, 0f), new Vector3(-40f, 0f, 0f)))
                {
                    pm.Lathe(_metal, new[] { new Vector2(0f, 0f), new Vector2(0.2f, 0.03f), new Vector2(0.38f, 0.1f), new Vector2(0.48f, 0.17f) }, 24);
                    pm.Lathe(_white, new[] { new Vector2(0.48f, 0.185f), new Vector2(0.38f, 0.115f), new Vector2(0.2f, 0.045f), new Vector2(0f, 0.015f) }, 24);
                    pm.Cylinder(_darkMetal, 0.015f, 0.015f, 0.32f, 6);
                    using (pm.At(new Vector3(0f, 0.32f, 0f)))
                    {
                        pm.Sphere(_beacon, 0.04f, 8, 6);
                    }
                }
            }, isStatic: false);
            Spin(m, yokePart.transform, Vector3.up, 14f);

            Part(m, props, "ResearchGlow", pm => ScreenQuad(pm, Polar(74f, 4.12f), 74f, 0.68f, -30f, 0.3f, 0.2f), castShadows: false);

            // Radar mast (theta 268) with a rotating bar.
            Part(m, props, "RadarMast", pm =>
            {
                using (pm.At(Polar(268f, 3.95f)))
                {
                    pm.NGon(_darkMetal, 0.34f, 0.12f, 4, 0.03f, 45f);
                    using (pm.At(new Vector3(0f, 0.12f, 0f), new Vector3(0f, 45f, 0f)))
                    {
                        pm.Cylinder(_purple, 0.22f, 0.1f, 2.0f, 4, false);
                    }

                    foreach (float y in new[] { 0.7f, 1.35f })
                    {
                        using (pm.At(new Vector3(0f, 0.12f + y, 0f)))
                        {
                            pm.Torus(_gold, Mathf.Lerp(0.22f, 0.1f, y / 2f) * 0.75f + 0.02f, 0.025f, 12, 5);
                        }
                    }

                    using (pm.At(new Vector3(0f, 2.12f, 0f)))
                    {
                        pm.Cylinder(_darkMetal, 0.17f, 0.17f, 0.06f, 8);
                    }

                    using (pm.At(new Vector3(0f, 2.18f, 0f)))
                    {
                        pm.Cylinder(_metal, 0.03f, 0.03f, 0.22f, 6);
                    }

                    using (pm.At(new Vector3(0f, 2.44f, 0f)))
                    {
                        pm.Sphere(_beacon, 0.07f, 10, 6);
                    }
                }
            });

            Transform radar = Group(props, "RadarHead", Polar(268f, 3.95f, 2.26f));
            GameObject bar = Part(m, radar, "Bar", pm =>
            {
                pm.Box(_metal, new Vector3(0.9f, 0.06f, 0.1f));
                pm.Box(_purple, new Vector3(0.14f, 0.12f, 0.14f));
                foreach (float x in new[] { -0.45f, 0.45f })
                {
                    using (pm.At(new Vector3(x, 0f, 0f)))
                    {
                        pm.Sphere(_energyCyan, 0.04f, 8, 6);
                    }
                }
            }, isStatic: false);
            Spin(m, bar.transform, Vector3.up, 50f);

            // Defence: two shield generators (145 / 215) with spinning rings and blinking emitters, cabled to the wall.
            foreach (float theta in new[] { 145f, 215f })
            {
                Part(m, props, "ShieldGenerator_" + theta, pm =>
                {
                    using (pm.At(Polar(theta, 3.92f)))
                    {
                        pm.NGon(_darkMetal, 0.34f, 0.18f, 6, 0.03f, 0f);
                        using (pm.At(new Vector3(0f, 0.18f, 0f)))
                        {
                            pm.Cylinder(_purple, 0.15f, 0.12f, 0.95f, 10);
                        }

                        using (pm.At(new Vector3(0f, 1.1f, 0f)))
                        {
                            pm.Cylinder(_gold, 0.18f, 0.18f, 0.06f, 12);
                        }

                        using (pm.At(new Vector3(0f, 1.32f, 0f)))
                        {
                            pm.Sphere(_beacon, 0.16f, 14, 10);
                        }
                    }

                    Vector3 a = Polar(theta, 3.72f, 0.08f), b = Polar(theta + (theta < 180f ? 6f : -6f), 3.1f, 0.15f);
                    pm.Tube(_purple, ProcMesh.Bezier(a, a + (b - a) * 0.3f + Vector3.up * 0.06f, b - (b - a) * 0.3f, b, 8), 0.05f, 6);
                });

                Transform ringHolder = Group(props, "ShieldRing_" + theta, Polar(theta, 3.92f, 1.32f));
                ringHolder.localRotation = Quaternion.Euler(65f, 0f, 0f);
                GameObject shieldRing = Part(m, ringHolder, "Ring", pm => pm.Torus(_gold, 0.3f, 0.022f, 24, 5), isStatic: false);
                Spin(m, shieldRing.transform, Vector3.up, theta < 180f ? 60f : -60f);
            }
        }

        /// <summary>Bevelled crate with panel-textured faces on every side (bottom on y = 0).</summary>
        private static void Crate(ProcMesh pm, Vector3 position, float yaw, float size, Material frame, Material panel)
        {
            using (pm.At(position, new Vector3(0f, yaw, 0f)))
            {
                pm.BevelBlock(frame, Vector3.one * size, size * 0.07f);
                float inner = size * 0.86f, outer = size + 0.012f;
                using (pm.At(new Vector3(0f, size * 0.5f, 0f)))
                {
                    pm.Box(panel, new Vector3(inner, inner, outer));
                    pm.Box(panel, new Vector3(outer, inner, inner));
                    pm.Box(panel, new Vector3(inner, outer, inner));
                }
            }
        }

        // ------------------------------------------------------------------ fence (each piece its own object: the level
        // integrator switches off pieces that would stand on an enemy road or next to a build node)

        private static void BuildFence(Model m, Transform fence, Transform outskirts)
        {
            float half = FenceRadius * Mathf.Sin(22.5f * Mathf.Deg2Rad);
            Mesh post = MeshOf("BaseHQ_FencePost", pm =>
            {
                pm.NGon(_darkMetal, 0.16f, 0.1f, 6, 0.02f, 0f);
                using (pm.At(new Vector3(0f, 0.1f, 0f)))
                {
                    pm.NGon(_purple, 0.085f, 1.0f, 6, 0.01f, 0f);
                }

                using (pm.At(new Vector3(0f, 0.55f, 0f)))
                {
                    pm.Torus(_gold, 0.095f, 0.022f, 12, 5);
                }

                using (pm.At(new Vector3(0f, 1.1f, 0f)))
                {
                    pm.NGon(_metal, 0.12f, 0.07f, 6, 0.02f, 0f);
                }

                using (pm.At(new Vector3(0f, 1.23f, 0f)))
                {
                    pm.Sphere(_beacon, 0.06f, 10, 6);
                }
            }, out Material[] postMats);

            Mesh segment = MeshOf("BaseHQ_FenceSegment", pm =>
            {
                using (pm.At(new Vector3(0f, 0.14f, half * 0.5f)))
                {
                    pm.Box(_purple, new Vector3(0.07f, 0.08f, half));
                }

                using (pm.At(new Vector3(0f, 1.0f, half * 0.5f)))
                {
                    pm.Box(_metal, new Vector3(0.08f, 0.07f, half));
                }

                using (pm.At(new Vector3(0f, 1.04f, half * 0.5f)))
                {
                    pm.Box(_gold, new Vector3(0.085f, 0.018f, half));
                }

                using (pm.At(new Vector3(0f, 0.58f, half * 0.5f)))
                {
                    pm.Box(_darkMetal, new Vector3(0.035f, 0.035f, half));
                }

                pm.Wall(_shield, new Vector3(0f, 0.19f, 0f), new Vector3(0f, 0.19f, half), 0.78f, half / 1.2f, true);
            }, out Material[] segmentMats);

            Mesh pylon = MeshOf("BaseHQ_GatePylon", pm =>
            {
                pm.NGon(_darkMetal, 0.27f, 0.14f, 8, 0.03f, 22.5f);
                using (pm.At(new Vector3(0f, 0.14f, 0f)))
                {
                    pm.NGon(_purple, 0.16f, 1.5f, 8, 0.02f, 22.5f);
                }

                for (int i = 0; i < 4; i++)
                {
                    using (pm.At(Polar(90f * i, 0.155f, 0.85f), new Vector3(0f, 90f * i, 0f)))
                    {
                        pm.Box(_energyCyan, new Vector3(0.035f, 1.1f, 0.02f));
                    }
                }

                using (pm.At(new Vector3(0f, 1.64f, 0f)))
                {
                    pm.NGon(_gold, 0.2f, 0.08f, 8, 0.02f, 22.5f);
                }

                using (pm.At(new Vector3(0f, 1.8f, 0f)))
                {
                    pm.Sphere(_beacon, 0.09f, 12, 8);
                }
            }, out Material[] pylonMats);

            var corners = new Vector3[8];
            var mids = new Vector3[8];
            for (int k = 0; k < 8; k++)
            {
                corners[k] = Polar(22.5f + 45f * k, FenceRadius);
                mids[k] = Polar(45f * k, Apothem(FenceRadius, 8));
            }

            for (int k = 0; k < 8; k++)
            {
                bool gatePylon = k == 0 || k == 7 || k == 3 || k == 4; // corners beside the back (0) and front (180) gates
                if (gatePylon)
                {
                    Place(m, fence, $"Gate_Pylon_{k}", pylon, pylonMats, true, true, corners[k], Quaternion.identity);
                }
                else
                {
                    Place(m, fence, $"Fence_Post_C{k}", post, postMats, true, true, corners[k], Quaternion.identity);
                }

                if (k == 0 || k == 4)
                {
                    continue; // gate openings
                }

                Place(m, fence, $"Fence_Post_M{k}", post, postMats, true, true, mids[k], Quaternion.identity);
                Vector3 from = corners[(k + 7) % 8];
                Place(m, fence, $"Fence_Segment_{k}a", segment, segmentMats, true, true, from, Quaternion.LookRotation(mids[k] - from));
                Place(m, fence, $"Fence_Segment_{k}b", segment, segmentMats, true, true, mids[k], Quaternion.LookRotation(corners[k] - mids[k]));
            }

            // Sensor posts by the front gate (switched off by the integrator if they would stand on the road).
            Mesh sensor = MeshOf("BaseHQ_SensorPost", pm =>
            {
                pm.NGon(_darkMetal, 0.1f, 0.08f, 6, 0.02f, 0f);
                using (pm.At(new Vector3(0f, 0.08f, 0f)))
                {
                    pm.Cylinder(_metal, 0.045f, 0.035f, 0.6f, 8);
                }

                using (pm.At(new Vector3(0f, 0.7f, 0f)))
                {
                    pm.Sphere(_beacon, 0.06f, 10, 6);
                }
            }, out Material[] sensorMats);
            foreach (float theta in new[] { 168f, 192f, 120f, 240f })
            {
                Place(m, outskirts, "SensorPost_" + theta, sensor, sensorMats, true, true, Polar(theta, 4.2f), Quaternion.identity);
            }
        }

        // ------------------------------------------------------------------ themes (one group active per variant)

        private static void BuildThemes(Model m, Transform root)
        {
            Transform forest = Group(root, ThemeGroupPrefix + BaseTheme.Forest, new Vector3(0f, DeckTop, 0f));
            Part(m, forest, "Planters", pm =>
            {
                foreach (float theta in new[] { 20f, 340f })
                {
                    using (pm.At(Polar(theta, 4.05f), new Vector3(0f, theta, 0f)))
                    {
                        pm.BevelBlock(_purple, new Vector3(0.55f, 0.3f, 0.55f), 0.04f);
                        using (pm.At(new Vector3(0f, 0.3f, 0f)))
                        {
                            pm.Box(_rubber, new Vector3(0.47f, 0.02f, 0.47f));
                        }

                        for (int i = 0; i < 3; i++)
                        {
                            Vector3 start = new Vector3(-0.12f + 0.12f * i, 0.3f, (i % 2) * 0.1f - 0.05f);
                            Vector3 end = start + new Vector3((i - 1) * 0.08f, 0.35f + 0.1f * i, 0.02f);
                            pm.Tube(_plant, ProcMesh.Bezier(start, start + Vector3.up * 0.15f, end - Vector3.up * 0.1f, end, 6), 0.025f, 5);
                            using (pm.At(end))
                            {
                                pm.Sphere(i == 1 ? _gold : _energyCyan, 0.07f, 10, 6);
                            }
                        }
                    }
                }
            });

            Transform farm = Group(root, ThemeGroupPrefix + BaseTheme.Farm, new Vector3(0f, DeckTop, 0f));
            Part(m, farm, "FarmCargo", pm =>
            {
                using (pm.At(Polar(74f, 4.0f, 0.32f), new Vector3(0f, 74f, 90f)))
                {
                    pm.Cylinder(_hay, 0.32f, 0.32f, 0.55f, 14);
                    pm.Torus(_crateWood, 0.322f, 0.015f, 14, 4);
                }

                using (pm.At(Polar(20f, 4.05f), new Vector3(0f, 20f, 0f)))
                {
                    pm.BevelBlock(_crateWood, new Vector3(0.5f, 0.3f, 0.4f), 0.02f);
                    for (int i = 0; i < 6; i++)
                    {
                        using (pm.At(new Vector3(-0.16f + (i % 3) * 0.16f, 0.32f, i < 3 ? -0.08f : 0.08f)))
                        {
                            pm.Sphere(_produce, 0.07f, 10, 6);
                        }
                    }
                }

                using (pm.At(Polar(340f, 4.15f)))
                {
                    pm.Cylinder(_white, 0.13f, 0.11f, 0.42f, 12);
                    using (pm.At(new Vector3(0f, 0.42f, 0f)))
                    {
                        pm.Cylinder(_metal, 0.08f, 0.08f, 0.06f, 12);
                    }
                }
            });

            Transform coastal = Group(root, ThemeGroupPrefix + BaseTheme.Coastal, new Vector3(0f, DeckTop, 0f));
            Part(m, coastal, "SampleTank", pm =>
            {
                using (pm.At(Polar(20f, 4.0f), new Vector3(0f, 20f, 0f)))
                {
                    pm.BevelBlock(_darkMetal, new Vector3(0.62f, 0.08f, 0.42f), 0.02f);
                    using (pm.At(new Vector3(0f, 0.08f, 0f)))
                    {
                        pm.BevelBlock(_water, new Vector3(0.52f, 0.3f, 0.32f), 0.01f);
                    }

                    using (pm.At(new Vector3(-0.1f, 0.12f, 0f)))
                    {
                        pm.Crystal(_purple, 0.05f, 0.18f, 0.02f, 5);
                    }

                    using (pm.At(new Vector3(0.12f, 0.12f, 0.05f)))
                    {
                        pm.Crystal(_energyCyan, 0.04f, 0.13f, 0.02f, 5, 0.3f);
                    }

                    using (pm.At(new Vector3(0f, 0.43f, 0f)))
                    {
                        pm.Box(_metal, new Vector3(0.58f, 0.04f, 0.38f));
                    }
                }

                using (pm.At(Polar(340f, 4.1f), new Vector3(0f, 340f, 0f)))
                {
                    pm.Cylinder(_purple, 0.16f, 0.16f, 0.5f, 12);
                    using (pm.At(new Vector3(0f, 0.25f, 0f)))
                    {
                        pm.Torus(_white, 0.17f, 0.04f, 16, 6);
                    }
                }
            });

            Transform city = Group(root, ThemeGroupPrefix + BaseTheme.NeonCity, new Vector3(0f, 0f, 0f));
            Part(m, city, "NeonSkirt", pm =>
            {
                float apothem = Apothem(DeckRadius + 0.06f, 8);
                float edge = EdgeLength(DeckRadius + 0.06f, 8);
                for (int k = 0; k < 8; k++)
                {
                    using (pm.At(Polar(45f * k, apothem + 0.012f, DeckTop - 0.1f), new Vector3(0f, 45f * k, 0f)))
                    {
                        pm.Box(_energyMagenta, new Vector3(edge - 0.2f, 0.05f, 0.02f));
                    }
                }
            }, castShadows: false);
            Part(m, city, "HoloBillboard", pm =>
            {
                using (pm.At(Polar(20f, 4.1f, DeckTop), new Vector3(0f, 200f, 0f)))
                {
                    pm.Cylinder(_darkMetal, 0.05f, 0.05f, 1.3f, 8);
                    using (pm.At(new Vector3(0f, 1.3f, 0f)))
                    {
                        pm.BevelBox(_metal, new Vector3(0.72f, 0.06f, 0.08f), 0.01f);
                    }
                }
            });
            Part(m, city, "HoloBillboardScreen", pm =>
            {
                using (pm.At(Polar(20f, 4.1f, DeckTop + 1.58f), new Vector3(0f, 200f, 0f)))
                {
                    pm.PanelQuad(_hologram, 0.7f, 0.46f, doubleSided: true);
                }
            }, castShadows: false);

            forest.gameObject.SetActive(false);
            farm.gameObject.SetActive(false);
            coastal.gameObject.SetActive(false);
            city.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ landing pad + walkway

        internal const float PadTop = 0.37f;   // matches the existing take-off ground glow (UFOLanding + 0.37)
        internal const float PadRadius = 2.65f;

        private static GameObject BuildLandingPad(StringBuilder report)
        {
            Model m = Begin("PF_BaseHQ_LandingPad");
            Transform root = m.Root.transform;
            Part(m, root, "Plinth", pm =>
            {
                using (pm.At(new Vector3(0f, -0.45f, 0f)))
                {
                    pm.Extrude(_purple, Octagon(PadRadius), 0.75f, 0.06f, capBottom: false);
                }

                pm.Lathe(_gold, new[]
                {
                    new Vector2(2.3f, 0.3f), new Vector2(2.58f, 0.3f), new Vector2(2.64f, 0.335f), new Vector2(2.58f, 0.378f),
                    new Vector2(2.3f, 0.38f),
                }, 64);
                using (pm.At(new Vector3(0f, PadTop, 0f)))
                {
                    pm.PlanarDisc(_padTop, 2.31f, 64);
                }

                for (int k = 0; k < 4; k++)
                {
                    using (pm.At(Polar(45f + 90f * k, 2.95f, -0.22f)))
                    {
                        pm.NGon(_darkMetal, 0.13f, 0.12f, 6, 0.02f, 0f);
                        using (pm.At(new Vector3(0f, 0.12f, 0f)))
                        {
                            pm.Cylinder(_metal, 0.05f, 0.045f, 0.5f, 8);
                        }

                        using (pm.At(new Vector3(0f, 0.68f, 0f)))
                        {
                            pm.Sphere(_beacon, 0.075f, 10, 6);
                        }
                    }
                }

                using (pm.At(Polar(90f, 3.25f, -0.22f), new Vector3(0f, 270f, 0f)))
                {
                    pm.BevelBlock(_darkMetal, new Vector3(0.5f, 0.85f, 0.4f), 0.03f);
                    using (pm.At(new Vector3(0f, 0.85f, 0f)))
                    {
                        pm.Box(_gold, new Vector3(0.52f, 0.04f, 0.42f));
                    }
                }

                Vector3 a = Polar(90f, 3.05f, -0.15f), b = Polar(90f, 2.62f, 0.05f);
                pm.Tube(_rubber, ProcMesh.Bezier(a, a + Vector3.down * 0.05f, b + new Vector3(0.1f, -0.1f, 0f), b, 8), 0.04f, 6);
            });

            Part(m, root, "Lights", pm =>
            {
                using (pm.At(new Vector3(0f, 0.384f, 0f)))
                {
                    pm.RadialStrip(_padRing, 2.34f, 2.52f, 64, 24f);
                }

                using (pm.At(Polar(90f, 3.25f, -0.22f), new Vector3(0f, 270f, 0f)))
                using (pm.At(new Vector3(0f, 0.55f, 0.205f)))
                {
                    pm.PanelQuad(_screen, 0.34f, 0.24f);
                }
            }, castShadows: false);

            Transform glyph = Group(root, "Glyph", new Vector3(0f, PadTop + 0.016f, 0f));
            GameObject glyphPart = Part(m, glyph, "Disc", pm => pm.PlanarDisc(_padGlyph, 1.15f, 40), isStatic: false, castShadows: false);
            Spin(m, glyphPart.transform, Vector3.up, 8f);
            NoShadows(root); // flat pad: receives shadows, casting them would only cost shadow-pass draws
            return SavePersistent(m, LandingPadPrefabPath, report);
        }

        /// <summary>Unit-length walkway along +Z (0..1), top at y = 0. The integrator stretches it from the back gate
        /// to the landing pad.</summary>
        private static GameObject BuildWalkway(StringBuilder report)
        {
            Model m = Begin("PF_BaseHQ_Walkway");
            Part(m, m.Root.transform, "Walkway", pm =>
            {
                using (pm.At(new Vector3(0f, -0.06f, 0.5f)))
                {
                    pm.Box(_deck, new Vector3(1.3f, 0.12f, 1f));
                }

                using (pm.At(new Vector3(0f, -0.4f, 0.5f)))
                {
                    pm.Box(_darkMetal, new Vector3(1.1f, 0.56f, 1f));
                }

                foreach (float x in new[] { -0.68f, 0.68f })
                {
                    using (pm.At(new Vector3(x, 0.0f, 0.5f)))
                    {
                        pm.Box(_gold, new Vector3(0.07f, 0.05f, 1f));
                    }
                }
            });
            Part(m, m.Root.transform, "WalkwayLights", pm =>
            {
                foreach (float x in new[] { -0.52f, 0.52f })
                {
                    using (pm.At(new Vector3(x, 0.006f, 0.5f)))
                    {
                        pm.Box(_energyCyan, new Vector3(0.05f, 0.012f, 0.98f));
                    }
                }
            }, castShadows: false);
            NoShadows(m.Root.transform);
            return SavePersistent(m, WalkwayPrefabPath, report);
        }
    }
}
