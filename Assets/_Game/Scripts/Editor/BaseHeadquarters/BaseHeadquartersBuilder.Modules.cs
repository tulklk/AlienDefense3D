using System.Collections.Generic;
using System.Text;
using AlienDefense.Base.Headquarters;
using AlienDefense.EditorTools.TowerModels;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.BaseHeadquarters
{
    /// <summary>Military complex modules placed around the command HQ by the level integrator (menu 47). Each module
    /// is its own prefab (shared by every level), modelled in its own local frame: y = 0 is the ground, +Z is its front
    /// (the side that faces the command dome - or the landing pad for the landing facilities), footprint centred on
    /// the origin. Static parts merge into one renderer per module here, and the integrator merges all modules of a
    /// level once more; spinning / bobbing parts (turrets, radar arrays, reactor rings, drones) stay separate.
    ///
    ///   WingBarracks / WingLogistics  armoured defence wing + barracks annex (guard) / + cargo annex (drone)
    ///   Radar        lattice comm tower with a rotating radar array
    ///   Reactor      plasma reactor vessel, pulsing core, spinning containment rings, three storage tanks
    ///   Research     lab block + small glass research dome with a hologram, specimen tanks
    ///   Hangar       arched shuttle hangar (decor shuttle - delta wing, never a saucer) + robotic arm
    ///   Maintenance  charging station, containers, security robot
    ///   ShieldPylon / MainGate / GuardPost  perimeter pieces</summary>
    public static partial class BaseHeadquartersBuilder
    {
        public const string ModuleFolder = PrefabFolder + "/Modules";

        public static readonly string[] ModuleNames =
        {
            "WingBarracks", "WingLogistics", "Radar", "Reactor", "Research", "Hangar", "Maintenance", "ShieldPylon", "MainGate", "GuardPost",
        };

        public static string ModulePrefabPath(string name) => $"{ModuleFolder}/PF_BaseHQ_Mod_{name}.prefab";

        private static void BuildModules(StringBuilder report)
        {
            EditorFolderUtility.EnsureFolder(ModuleFolder);
            BuildWing("WingBarracks", barracks: true, report);
            BuildWing("WingLogistics", barracks: false, report);
            BuildRadar(report);
            BuildReactor(report);
            BuildResearch(report);
            BuildHangar(report);
            BuildMaintenance(report);
            BuildShieldPylon(report);
            BuildMainGate(report);
            BuildGuardPost(report);
        }

        private static GameObject SaveModule(Model m, string name, StringBuilder report)
        {
            NoShadowsExceptBody(m.Root.transform);
            return SavePersistent(m, ModulePrefabPath(name), report);
        }

        /// <summary>Modules cast shadows from their "Body" group only (one merged caster per module).</summary>
        private static void NoShadowsExceptBody(Transform root)
        {
            foreach (Transform child in root)
            {
                if (child.name != "Body")
                {
                    NoShadows(child);
                }
            }
        }

        /// <summary>Plinth (rounded rectangle, dark skirt + deck-plate top) shared by the rectangular modules.</summary>
        private static void Plinth(ProcMesh pm, float width, float depth, float height = 0.22f)
        {
            pm.Extrude(_darkMetal, ProcMesh.RoundedRect(width, depth, 0.45f), height, 0.04f);
            using (pm.At(new Vector3(0f, height + 0.002f, 0f)))
            {
                pm.PlanarPolygon(_deck, ProcMesh.RoundedRect(width - 0.2f, depth - 0.2f, 0.38f), p => p / 2.2f);
            }
        }

        private static void Beacon(ProcMesh pm, Vector3 at, float radius = 0.07f)
        {
            using (pm.At(at))
            {
                pm.Sphere(_beacon, radius, 10, 6);
            }
        }

        /// <summary>Box with panel-textured faces on its four sides + a metal roof slab (bottom on y = 0).</summary>
        private static void PanelBlock(ProcMesh pm, Vector3 position, Vector3 size, Material frame, Material panel)
        {
            using (pm.At(position))
            {
                pm.BevelBlock(frame, size, 0.06f);
                using (pm.At(new Vector3(0f, size.y * 0.48f, 0f)))
                {
                    pm.Box(panel, new Vector3(size.x * 0.88f, size.y * 0.7f, size.z + 0.02f));
                    pm.Box(panel, new Vector3(size.x + 0.02f, size.y * 0.7f, size.z * 0.88f));
                }

                using (pm.At(new Vector3(0f, size.y, 0f)))
                {
                    pm.BevelBox(_metal, new Vector3(size.x + 0.12f, 0.12f, size.z + 0.12f), 0.03f);
                }
            }
        }

        // ------------------------------------------------------------------ defence wings

        private static void BuildWing(string name, bool barracks, StringBuilder report)
        {
            Model m = Begin("PF_BaseHQ_Mod_" + name);
            Transform root = m.Root.transform;
            Transform body = Group(root, "Body");
            Part(m, body, "Hall", pm =>
            {
                Plinth(pm, 4.3f, 3.4f);
                // Armoured main hall, gold-trimmed roof, corner buttresses, front door with an energy seam.
                PanelBlock(pm, new Vector3(-0.35f, 0.22f, -0.2f), new Vector3(2.6f, 1.45f, 2.3f), _purple, _purplePanel);
                foreach (float x in new[] { -1.65f, 0.95f })
                {
                    foreach (float z in new[] { -1.35f, 0.95f })
                    {
                        using (pm.At(new Vector3(x, 0.22f, z)))
                        {
                            pm.BevelBlock(_metal, new Vector3(0.32f, 1.5f, 0.32f), 0.05f);
                        }
                    }
                }

                // Roof: purple armour plate with a thin gold rim (a full gold slab read as a yellow block from above).
                using (pm.At(new Vector3(-0.35f, 1.76f, -0.2f)))
                {
                    pm.Box(_purple, new Vector3(2.5f, 0.05f, 2.2f));
                    foreach (float z in new[] { -1.16f, 1.16f })
                    {
                        using (pm.At(new Vector3(0f, 0.01f, z)))
                        {
                            pm.Box(_gold, new Vector3(2.76f, 0.06f, 0.07f));
                        }
                    }

                    foreach (float x in new[] { -1.34f, 1.34f })
                    {
                        using (pm.At(new Vector3(x, 0.01f, 0f)))
                        {
                            pm.Box(_gold, new Vector3(0.07f, 0.06f, 2.3f));
                        }
                    }
                }

                using (pm.At(new Vector3(-0.35f, 0.8f, 0.95f)))
                {
                    pm.Box(_darkMetal, new Vector3(0.8f, 1.05f, 0.08f));
                }

                // Annex on the outer side: barracks dorm or cargo bay.
                if (barracks)
                {
                    PanelBlock(pm, new Vector3(1.5f, 0.22f, -0.35f), new Vector3(1.0f, 0.95f, 2.1f), _metal, _metalPanel);
                    using (pm.At(new Vector3(1.5f, 0.22f, 1.25f)))
                    {
                        pm.BevelBlock(_white, new Vector3(0.6f, 0.95f, 0.6f), 0.04f); // checkpoint booth
                        using (pm.At(new Vector3(0f, 0.95f, 0f)))
                        {
                            pm.BevelBox(_purple, new Vector3(0.75f, 0.08f, 0.75f), 0.02f);
                        }
                    }

                    using (pm.At(new Vector3(0.6f, 0.95f, 1.45f)))
                    {
                        pm.Box(_hazard, new Vector3(1.0f, 0.06f, 0.06f)); // barrier arm
                    }
                }
                else
                {
                    using (pm.At(new Vector3(1.55f, 0.22f, -0.6f), new Vector3(0f, 90f, 0f)))
                    {
                        pm.BevelBlock(_metal, new Vector3(1.5f, 0.6f, 0.75f), 0.04f);
                        using (pm.At(new Vector3(0f, 0.3f, 0f)))
                        {
                            pm.Box(_metalPanel, new Vector3(1.4f, 0.5f, 0.77f));
                        }
                    }

                    using (pm.At(new Vector3(1.55f, 0.82f, -0.6f), new Vector3(0f, 90f, 0f)))
                    {
                        pm.BevelBlock(_purple, new Vector3(1.3f, 0.55f, 0.7f), 0.04f);
                        using (pm.At(new Vector3(0f, 0.27f, 0f)))
                        {
                            pm.Box(_purplePanel, new Vector3(1.2f, 0.45f, 0.72f));
                        }
                    }

                    foreach (float z in new[] { 0.55f, 1.05f })
                    {
                        using (pm.At(new Vector3(1.55f, 0.22f, z)))
                        {
                            pm.Cylinder(_metal, 0.17f, 0.17f, 0.5f, 12);
                            using (pm.At(new Vector3(0f, 0.5f, 0f)))
                            {
                                pm.Cylinder(_gold, 0.14f, 0.12f, 0.05f, 12);
                            }
                        }
                    }
                }

                // Missile pod rack on the back corner (tilted up and out).
                using (pm.At(new Vector3(-1.55f, 0.22f, -1.3f), new Vector3(0f, 0f, 0f)))
                {
                    pm.BevelBlock(_darkMetal, new Vector3(0.9f, 0.3f, 0.6f), 0.03f);
                    for (int i = 0; i < 3; i++)
                    {
                        using (pm.At(new Vector3(-0.28f + 0.28f * i, 0.32f, 0f), new Vector3(-55f, 0f, 0f)))
                        {
                            pm.Cylinder(_white, 0.07f, 0.07f, 0.6f, 8);
                            using (pm.At(new Vector3(0f, 0.6f, 0f)))
                            {
                                pm.Cylinder(_gold, 0.07f, 0f, 0.16f, 8);
                            }
                        }
                    }
                }

                // Turret ring on the roof and antenna.
                using (pm.At(new Vector3(-0.35f, 1.83f, -0.4f)))
                {
                    pm.Cylinder(_darkMetal, 0.5f, 0.45f, 0.14f, 16);
                }

                using (pm.At(new Vector3(-1.4f, 1.83f, 0.6f)))
                {
                    pm.Cylinder(_metal, 0.03f, 0.02f, 0.8f, 6);
                }
            });

            Transform glow = Group(root, "Glow");
            Part(m, glow, "Lights", pm =>
            {
                using (pm.At(new Vector3(-0.35f, 0.8f, 1.0f)))
                {
                    pm.Box(_energyCyan, new Vector3(0.03f, 1.0f, 0.04f));
                }

                using (pm.At(new Vector3(-0.35f, 1.42f, 0.96f)))
                {
                    pm.Box(_window, new Vector3(2.1f, 0.12f, 0.03f));
                }

                foreach (float x in new[] { -1.65f, 0.95f })
                {
                    foreach (float z in new[] { -1.35f, 0.95f })
                    {
                        Beacon(pm, new Vector3(x, 1.8f, z), 0.07f);
                    }
                }

                Beacon(pm, new Vector3(-1.4f, 2.66f, 0.6f), 0.06f);
                if (barracks)
                {
                    using (pm.At(new Vector3(1.5f, 0.75f, 1.56f)))
                    {
                        pm.Box(_window, new Vector3(0.45f, 0.2f, 0.02f));
                    }

                    using (pm.At(new Vector3(2.01f, 0.75f, -0.35f)))
                    {
                        pm.Box(_window, new Vector3(0.03f, 0.16f, 1.6f));
                    }
                }
            });

            // Turret head: twin plasma cannons slowly sweeping the horizon.
            Transform turret = Group(root, "Turret", new Vector3(-0.35f, 1.97f, -0.4f));
            GameObject head = Part(m, turret, "Head", pm =>
            {
                pm.BevelBox(_metal, new Vector3(0.7f, 0.32f, 0.75f), 0.05f);
                using (pm.At(new Vector3(0f, 0.17f, 0f)))
                {
                    pm.Box(_purple, new Vector3(0.5f, 0.06f, 0.55f));
                }

                foreach (float x in new[] { -0.15f, 0.15f })
                {
                    using (pm.At(new Vector3(x, 0.02f, -0.3f), new Vector3(-90f, 0f, 0f)))
                    {
                        pm.Cylinder(_darkMetal, 0.06f, 0.05f, 0.75f, 8);
                        using (pm.At(new Vector3(0f, 0.75f, 0f)))
                        {
                            pm.Sphere(_energyCyan, 0.06f, 8, 6);
                        }
                    }
                }
            }, isStatic: false);
            Spin(m, head.transform, Vector3.up, barracks ? 7f : -7f);

            if (barracks)
            {
                AddGuard(m, root, new Vector3(1.0f, 0.22f, 1.55f), 0f, 5, report);
            }
            else
            {
                AddDrone(m, root, new Vector3(1.55f, 2.2f, 0.2f), 0.3f);
            }

            SaveModule(m, name, report);
        }

        // ------------------------------------------------------------------ radar & communication

        private static void BuildRadar(StringBuilder report)
        {
            Model m = Begin("PF_BaseHQ_Mod_Radar");
            Transform root = m.Root.transform;
            Transform body = Group(root, "Body");
            const float top = 3.0f;
            Part(m, body, "Tower", pm =>
            {
                pm.NGon(_darkMetal, 1.35f, 0.2f, 8, 0.04f, 22.5f);
                using (pm.At(new Vector3(0f, 0.2f, 0f)))
                {
                    pm.PlanarDisc(_deck, 1.2f, 16, 2.2f);
                }

                var feet = new[] { new Vector3(-0.75f, 0.2f, -0.75f), new Vector3(0.75f, 0.2f, -0.75f), new Vector3(0.75f, 0.2f, 0.75f), new Vector3(-0.75f, 0.2f, 0.75f) };
                for (int i = 0; i < 4; i++)
                {
                    Vector3 headPoint = new Vector3(feet[i].x * 0.35f, top, feet[i].z * 0.35f);
                    pm.Tube(_metal, new[] { feet[i], headPoint }, 0.06f, 6);
                    using (pm.At(feet[i]))
                    {
                        pm.NGon(_purple, 0.16f, 0.14f, 6, 0.02f, 0f);
                    }

                    // Cross braces at two heights.
                    Vector3 nextFoot = feet[(i + 1) % 4];
                    Vector3 nextHead = new Vector3(nextFoot.x * 0.35f, top, nextFoot.z * 0.35f);
                    foreach (float t in new[] { 0.3f, 0.65f })
                    {
                        Vector3 a = Vector3.Lerp(feet[i], headPoint, t);
                        Vector3 b = Vector3.Lerp(nextFoot, nextHead, t + 0.15f);
                        pm.Tube(_purple, new[] { a, b }, 0.03f, 5);
                    }
                }

                using (pm.At(new Vector3(0f, top, 0f)))
                {
                    pm.NGon(_purple, 0.55f, 0.14f, 8, 0.03f, 22.5f);
                    pm.Torus(_gold, 0.56f, 0.03f, 20, 5);
                }

                using (pm.At(new Vector3(0f, top + 0.14f, 0f)))
                {
                    pm.Cylinder(_metal, 0.1f, 0.08f, 0.3f, 10);
                }

                // Small comm dish at the base.
                using (pm.At(new Vector3(0.85f, 0.2f, 0.85f)))
                {
                    pm.Cylinder(_darkMetal, 0.06f, 0.05f, 0.45f, 6);
                    using (pm.At(new Vector3(0f, 0.5f, 0f), new Vector3(-50f, 45f, 0f)))
                    {
                        pm.Lathe(_white, new[] { new Vector2(0f, 0f), new Vector2(0.18f, 0.03f), new Vector2(0.3f, 0.1f) }, 16);
                        pm.Lathe(_metal, new[] { new Vector2(0.3f, 0.11f), new Vector2(0.18f, 0.045f), new Vector2(0f, 0.015f) }, 16);
                    }
                }
            });

            Transform glow = Group(root, "Glow");
            Part(m, glow, "Lights", pm =>
            {
                for (int i = 0; i < 4; i++)
                {
                    Vector3 p = Polar(45f + 90f * i, 0.56f, top + 0.08f);
                    Beacon(pm, p, 0.05f);
                }
            });

            Transform arrayRoot = Group(root, "Array", new Vector3(0f, top + 0.44f, 0f));
            GameObject array = Part(m, arrayRoot, "Dish", pm =>
            {
                pm.Box(_metal, new Vector3(0.14f, 0.14f, 1.05f));
                using (pm.At(new Vector3(0f, 0.05f, 0.5f), new Vector3(-75f, 0f, 0f)))
                {
                    pm.Lathe(_white, new[] { new Vector2(0f, 0f), new Vector2(0.4f, 0.07f), new Vector2(0.78f, 0.26f) }, 24);
                    pm.Lathe(_metal, new[] { new Vector2(0.78f, 0.28f), new Vector2(0.4f, 0.09f), new Vector2(0f, 0.02f) }, 24);
                    pm.Cylinder(_darkMetal, 0.02f, 0.02f, 0.45f, 6);
                    using (pm.At(new Vector3(0f, 0.45f, 0f)))
                    {
                        pm.Sphere(_beacon, 0.06f, 8, 6);
                    }
                }

                using (pm.At(new Vector3(0f, 0f, -0.45f)))
                {
                    pm.BevelBox(_purple, new Vector3(0.36f, 0.3f, 0.3f), 0.03f);
                }
            }, isStatic: false);
            Spin(m, array.transform, Vector3.up, 24f);
            SaveModule(m, "Radar", report);
        }

        // ------------------------------------------------------------------ energy reactor

        private static void BuildReactor(StringBuilder report)
        {
            Model m = Begin("PF_BaseHQ_Mod_Reactor");
            Transform root = m.Root.transform;
            Transform body = Group(root, "Body");
            Part(m, body, "Vessel", pm =>
            {
                pm.NGon(_darkMetal, 1.95f, 0.22f, 12, 0.05f, 15f);
                using (pm.At(new Vector3(0f, 0.222f, 0f)))
                {
                    pm.PlanarDisc(_deck, 1.8f, 24, 2.2f);
                }

                pm.Lathe(_metal, new[]
                {
                    new Vector2(0.95f, 0.22f), new Vector2(1.05f, 0.45f), new Vector2(1.05f, 0.8f), new Vector2(0.98f, 0.85f),
                    new Vector2(0.98f, 1.25f), new Vector2(1.05f, 1.3f), new Vector2(1.0f, 1.6f), new Vector2(0.7f, 1.85f),
                    new Vector2(0.5f, 1.92f),
                }, 28);
                using (pm.At(new Vector3(0f, 1.92f, 0f)))
                {
                    pm.Cylinder(_purple, 0.52f, 0.45f, 0.14f, 16);
                }

                for (int i = 0; i < 6; i++)
                {
                    using (pm.At(Polar(30f + 60f * i, 1.03f, 0.25f), new Vector3(0f, 30f + 60f * i, 0f)))
                    {
                        pm.Box(_gold, new Vector3(0.08f, 1.55f * 0.5f, 0.06f));
                    }
                }

                foreach (float theta in new[] { 60f, 180f, 300f })
                {
                    Vector3 p = Polar(theta, 1.5f, 0.22f);
                    using (pm.At(p))
                    {
                        pm.Cylinder(_metal, 0.3f, 0.3f, 0.9f, 14);
                        using (pm.At(new Vector3(0f, 0.9f, 0f)))
                        {
                            pm.Cylinder(_gold, 0.24f, 0.18f, 0.08f, 14);
                        }
                    }

                    Vector3 a = p + new Vector3(0f, 0.55f, 0f) + (Vector3.zero - p).normalized * 0.28f;
                    Vector3 b = Polar(theta, 1.0f, 1.0f);
                    pm.Tube(_purple, ProcMesh.Bezier(a, a + Vector3.up * 0.2f, b + (p - b).normalized * 0.15f, b, 6), 0.05f, 6);
                }
            });

            Transform glow = Group(root, "Glow");
            Part(m, glow, "Bands", pm =>
            {
                pm.Band(_energyCyan, 0.985f, 0.88f, 1.2f, 28, 6f);
                foreach (float theta in new[] { 60f, 180f, 300f })
                {
                    using (pm.At(Polar(theta, 1.5f, 0.55f)))
                    {
                        pm.Cylinder(_energyCyan, 0.305f, 0.305f, 0.12f, 14, true, false, false);
                    }
                }
            });

            Transform coreRoot = Group(root, "Core", new Vector3(0f, 2.42f, 0f));
            GameObject core = Part(m, coreRoot, "Orb", pm =>
            {
                pm.Sphere(_beacon, 0.36f, 16, 10);
                using (pm.At(Vector3.zero, new Vector3(65f, 0f, 0f)))
                {
                    pm.Torus(_gold, 0.62f, 0.035f, 28, 5);
                }

                using (pm.At(Vector3.zero, new Vector3(-65f, 90f, 0f)))
                {
                    pm.Torus(_gold, 0.7f, 0.035f, 28, 5);
                }
            }, isStatic: false);
            Spin(m, core.transform, Vector3.up, 35f);
            Bob(m, core.transform, 0.08f, 2.6f);
            SaveModule(m, "Reactor", report);
        }

        // ------------------------------------------------------------------ research facility

        private static void BuildResearch(StringBuilder report)
        {
            Model m = Begin("PF_BaseHQ_Mod_Research");
            Transform root = m.Root.transform;
            Transform body = Group(root, "Body");
            Part(m, body, "Lab", pm =>
            {
                Plinth(pm, 3.6f, 3.0f);
                PanelBlock(pm, new Vector3(-0.7f, 0.22f, -0.15f), new Vector3(1.9f, 1.2f, 2.4f), _white, _metalPanel);
                using (pm.At(new Vector3(-0.7f, 0.95f, -0.15f)))
                {
                    pm.Box(_purple, new Vector3(1.94f, 0.1f, 2.44f));
                }

                // Small research dome base (glass is a separate transparent part of the same mesh).
                using (pm.At(new Vector3(0.95f, 0.22f, 0f)))
                {
                    pm.NGon(_purple, 0.95f, 0.32f, 12, 0.03f, 15f);
                    using (pm.At(new Vector3(0f, 0.32f, 0f)))
                    {
                        pm.PlanarDisc(_floor, 0.85f, 24);
                        pm.Torus(_gold, 0.88f, 0.03f, 24, 5);
                    }

                    for (int i = 0; i < 4; i++)
                    {
                        float theta = 45f + 90f * i;
                        var path = new Vector3[8];
                        for (int k = 0; k < path.Length; k++)
                        {
                            float e = Mathf.Lerp(5f, 80f, k / (float)(path.Length - 1)) * Mathf.Deg2Rad;
                            path[k] = Polar(theta, 0.9f * Mathf.Cos(e), 0.32f + 0.9f * Mathf.Sin(e));
                        }

                        pm.Tube(_metal, path, 0.022f, 5, caps: false);
                    }
                }

                // Specimen tanks in front.
                for (int i = 0; i < 3; i++)
                {
                    using (pm.At(new Vector3(-1.3f + 0.42f * i, 0.22f, 1.15f)))
                    {
                        pm.Cylinder(_darkMetal, 0.18f, 0.18f, 0.08f, 12);
                        using (pm.At(new Vector3(0f, 0.08f, 0f)))
                        {
                            pm.Cylinder(_water, 0.15f, 0.15f, 0.55f, 12);
                            using (pm.At(new Vector3(0f, 0.18f, 0f)))
                            {
                                pm.Crystal(i == 1 ? _purple : _gold, 0.05f, 0.14f, 0.04f, 5, i * 0.4f);
                            }
                        }

                        using (pm.At(new Vector3(0f, 0.63f, 0f)))
                        {
                            pm.Cylinder(_metal, 0.17f, 0.17f, 0.06f, 12);
                        }
                    }
                }

                // Roof vents + dish.
                using (pm.At(new Vector3(-1.2f, 1.54f, -0.8f)))
                {
                    pm.BevelBlock(_darkMetal, new Vector3(0.5f, 0.2f, 0.4f), 0.03f);
                }

                using (pm.At(new Vector3(-0.2f, 1.54f, -0.7f)))
                {
                    pm.Cylinder(_metal, 0.04f, 0.03f, 0.5f, 6);
                    using (pm.At(new Vector3(0f, 0.5f, 0f), new Vector3(-45f, 30f, 0f)))
                    {
                        pm.Lathe(_white, new[] { new Vector2(0f, 0f), new Vector2(0.15f, 0.025f), new Vector2(0.25f, 0.08f) }, 14);
                    }
                }

                // Glass research dome.
                const int rows = 8;
                var profile = new Vector2[rows];
                for (int i = 0; i < rows; i++)
                {
                    float e = Mathf.Lerp(3f, 90f, i / (float)(rows - 1)) * Mathf.Deg2Rad;
                    profile[i] = new Vector2(0.88f * Mathf.Cos(e), 0.54f + 0.88f * Mathf.Sin(e));
                }

                profile[rows - 1].x = 0f;
                using (pm.At(new Vector3(0.95f, 0f, 0f)))
                {
                    pm.Lathe(_glassDome, profile, 24);
                }
            });

            Transform glow = Group(root, "Glow");
            Part(m, glow, "Screens", pm =>
            {
                using (pm.At(new Vector3(-0.7f, 0.65f, 1.07f)))
                {
                    pm.PanelQuad(_screen, 1.2f, 0.42f);
                }

                using (pm.At(new Vector3(-1.66f, 0.65f, -0.15f), new Vector3(0f, -90f, 0f)))
                {
                    pm.Box(_window, new Vector3(1.6f, 0.14f, 0.02f));
                }

                Beacon(pm, new Vector3(-0.2f, 2.1f, -0.7f), 0.05f);
            });

            Transform holo = Group(root, "Holo", new Vector3(0.95f, 0.95f, 0f));
            GameObject globe = Part(m, holo, "Globe", pm =>
            {
                for (int i = 0; i < 2; i++)
                {
                    using (pm.At(Vector3.zero, new Vector3(90f, 90f * i, 0f)))
                    {
                        pm.Torus(_energyCyan, 0.22f, 0.007f, 24, 4);
                    }
                }

                pm.Torus(_energyCyan, 0.22f, 0.008f, 24, 4);
                pm.Sphere(_energyCyan, 0.05f, 8, 6);
            }, isStatic: false);
            Spin(m, globe.transform, Vector3.up, 25f);
            m.LowQuality.Add(holo.gameObject);
            SaveModule(m, "Research", report);
        }

        // ------------------------------------------------------------------ landing facilities

        private static void BuildHangar(StringBuilder report)
        {
            Model m = Begin("PF_BaseHQ_Mod_Hangar");
            Transform root = m.Root.transform;
            Transform body = Group(root, "Body");
            Part(m, body, "Shell", pm =>
            {
                Plinth(pm, 3.4f, 3.6f);
                // Arched shell (springs at 0.57, legs down to the plinth), opening towards +Z (the pad).
                using (pm.At(new Vector3(0f, 0.57f, -0.15f)))
                {
                    pm.Arch(_metal, 1.32f, 1.45f, 2.9f, 12, 0.35f);
                    foreach (float z in new[] { -1.2f, 0f, 1.2f })
                    {
                        using (pm.At(new Vector3(0f, 0f, z)))
                        {
                            pm.Arch(_purple, 1.44f, 1.52f, 0.14f, 12, 0.35f);
                        }
                    }

                    // Back wall: the semi-disc drawn in XZ, stood up into the XY plane and turned to face +Z.
                    using (pm.At(new Vector3(0f, 0f, -1.42f), new Vector3(-90f, 180f, 0f)))
                    {
                        pm.PlanarPolygon(_darkMetal, SemiDisc(1.35f, 10), p => p);
                    }
                }

                // Decor shuttle inside: delta wing, white hull lying along Z - clearly not the player's saucer.
                using (pm.At(new Vector3(0f, 0.6f, 0.05f), new Vector3(90f, 0f, 0f)))
                {
                    pm.Lathe(_white, new[]
                    {
                        new Vector2(0f, -1.0f), new Vector2(0.18f, -0.85f), new Vector2(0.24f, -0.3f), new Vector2(0.22f, 0.5f), new Vector2(0.08f, 0.95f), new Vector2(0f, 1.05f),
                    }, 12);
                }

                using (pm.At(new Vector3(0f, 0.5f, -0.1f)))
                {
                    pm.Extrude(_purple, new[] { new Vector2(-0.95f, -0.55f), new Vector2(0.95f, -0.55f), new Vector2(0.12f, 0.75f), new Vector2(-0.12f, 0.75f) }, 0.05f, 0f);
                }

                using (pm.At(new Vector3(0f, 0.6f, -0.95f)))
                {
                    pm.Cylinder(_gold, 0.12f, 0.1f, 0.12f, 10);
                }

                // Robotic arm by the door.
                using (pm.At(new Vector3(1.35f, 0.22f, 1.35f)))
                {
                    pm.Cylinder(_darkMetal, 0.2f, 0.18f, 0.2f, 12);
                    pm.Tube(_gold, ProcMesh.Bezier(new Vector3(0f, 0.2f, 0f), new Vector3(0f, 1.0f, 0f), new Vector3(-0.3f, 1.2f, -0.2f), new Vector3(-0.55f, 0.85f, -0.45f), 8), 0.06f, 6);
                    using (pm.At(new Vector3(-0.55f, 0.85f, -0.45f)))
                    {
                        pm.Sphere(_darkMetal, 0.09f, 8, 6);
                    }
                }
            });

            Part(m, Group(root, "Glow"), "Lights", pm =>
            {
                for (int i = 0; i < 5; i++)
                {
                    float a = Mathf.PI * i / 4f;
                    Beacon(pm, new Vector3(Mathf.Cos(a) * 1.5f, 0.57f + Mathf.Sin(a) * 1.5f, 1.32f), 0.045f);
                }

                using (pm.At(new Vector3(0f, 0.24f, 1.55f)))
                {
                    pm.Box(_energyCyan, new Vector3(2.4f, 0.02f, 0.06f));
                }

                using (pm.At(new Vector3(0f, 0.62f, 0.9f)))
                {
                    pm.Sphere(_energyCyan, 0.08f, 8, 6); // shuttle cockpit glow
                }
            });

            // Hovering maintenance drone over the hangar.
            AddDrone(m, root, new Vector3(-1.0f, 2.3f, 0.8f), 0.6f);
            SaveModule(m, "Hangar", report);
        }

        private static Vector2[] SemiDisc(float radius, int segments)
        {
            var points = new List<Vector2> { new Vector2(radius, -0.35f) };
            for (int i = 0; i <= segments; i++)
            {
                float a = Mathf.PI * i / segments;
                points.Add(new Vector2(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius));
            }

            points.Add(new Vector2(-radius, -0.35f));
            return points.ToArray();
        }

        private static void BuildMaintenance(StringBuilder report)
        {
            Model m = Begin("PF_BaseHQ_Mod_Maintenance");
            Transform root = m.Root.transform;
            Transform body = Group(root, "Body");
            Part(m, body, "Station", pm =>
            {
                Plinth(pm, 3.2f, 3.0f);
                // Charging station facing the pad.
                using (pm.At(new Vector3(0.6f, 0.22f, 0.6f)))
                {
                    pm.BevelBlock(_darkMetal, new Vector3(0.9f, 1.2f, 0.6f), 0.05f);
                    using (pm.At(new Vector3(0f, 1.2f, 0f)))
                    {
                        pm.BevelBox(_purple, new Vector3(1.0f, 0.12f, 0.7f), 0.03f);
                    }
                }

                pm.Tube(_rubber, ProcMesh.Bezier(new Vector3(0.6f, 0.5f, 0.92f), new Vector3(0.6f, 0.3f, 1.3f), new Vector3(0.2f, 0.25f, 1.4f), new Vector3(0f, 0.25f, 1.45f), 8), 0.05f, 6);

                // Containers.
                Crate(pm, new Vector3(-0.85f, 0.22f, -0.6f), 0f, 0.8f, _purple, _purplePanel);
                using (pm.At(new Vector3(0f, 0.8f, 0f)))
                {
                    Crate(pm, new Vector3(-0.85f, 0.22f, -0.6f), 20f, 0.6f, _metal, _metalPanel);
                }

                Crate(pm, new Vector3(0.45f, 0.22f, -0.85f), 10f, 0.7f, _metal, _metalPanel);

                // Security robot: capsule body, visor head.
                using (pm.At(new Vector3(-0.9f, 0.22f, 0.75f)))
                {
                    pm.Lathe(_white, new[] { new Vector2(0f, 0f), new Vector2(0.18f, 0.02f), new Vector2(0.22f, 0.3f), new Vector2(0.2f, 0.55f), new Vector2(0.12f, 0.68f), new Vector2(0f, 0.7f) }, 14);
                    using (pm.At(new Vector3(0f, 0.78f, 0f)))
                    {
                        pm.Sphere(_metal, 0.16f, 12, 8);
                    }

                    foreach (float x in new[] { -0.24f, 0.24f })
                    {
                        using (pm.At(new Vector3(x, 0.35f, 0f), new Vector3(0f, 0f, x > 0 ? -20f : 20f)))
                        {
                            pm.Cylinder(_purple, 0.04f, 0.035f, 0.3f, 6);
                        }
                    }
                }
            });

            Part(m, Group(root, "Glow"), "Lights", pm =>
            {
                using (pm.At(new Vector3(0.6f, 0.95f, 0.91f)))
                {
                    pm.PanelQuad(_screen, 0.6f, 0.4f);
                }

                using (pm.At(new Vector3(-0.9f, 1.0f, 0.88f)))
                {
                    pm.Box(_energyCyan, new Vector3(0.2f, 0.04f, 0.04f)); // robot visor
                }

                Beacon(pm, new Vector3(0.95f, 1.6f, 0.35f), 0.06f);
            });

            AddDrone(m, root, new Vector3(0.2f, 2.0f, 0f), 0.15f);
            SaveModule(m, "Maintenance", report);
        }

        // ------------------------------------------------------------------ perimeter

        private static void BuildShieldPylon(StringBuilder report)
        {
            Model m = Begin("PF_BaseHQ_Mod_ShieldPylon");
            Transform body = Group(m.Root.transform, "Body");
            Part(m, body, "Pylon", pm =>
            {
                pm.NGon(_darkMetal, 0.5f, 0.18f, 6, 0.04f, 0f);
                using (pm.At(new Vector3(0f, 0.18f, 0f)))
                {
                    pm.Cylinder(_purple, 0.2f, 0.12f, 2.0f, 8, false);
                }

                for (int i = 0; i < 3; i++)
                {
                    using (pm.At(Polar(120f * i, 0.2f, 0.9f), new Vector3(0f, 120f * i, 0f)))
                    {
                        pm.BevelBox(_metal, new Vector3(0.06f, 1.2f, 0.22f), 0.02f);
                    }
                }

                using (pm.At(new Vector3(0f, 2.05f, 0f)))
                {
                    pm.Torus(_gold, 0.22f, 0.035f, 16, 5);
                }
            });
            Part(m, Group(m.Root.transform, "Glow"), "Emitter", pm =>
            {
                Beacon(pm, new Vector3(0f, 2.32f, 0f), 0.14f);
                using (pm.At(new Vector3(0f, 0.6f, 0f)))
                {
                    pm.Cylinder(_energyCyan, 0.185f, 0.17f, 0.12f, 8, false, false, false);
                }
            });
            SaveModule(m, "ShieldPylon", report);
        }

        private static void BuildMainGate(StringBuilder report)
        {
            Model m = Begin("PF_BaseHQ_Mod_MainGate");
            Transform body = Group(m.Root.transform, "Body");
            Part(m, body, "Gate", pm =>
            {
                foreach (float x in new[] { -1.35f, 1.35f })
                {
                    using (pm.At(new Vector3(x, 0f, 0f)))
                    {
                        pm.NGon(_darkMetal, 0.42f, 0.16f, 8, 0.03f, 22.5f);
                        using (pm.At(new Vector3(0f, 0.16f, 0f)))
                        {
                            pm.BevelBlock(_purple, new Vector3(0.42f, 2.3f, 0.42f), 0.05f);
                        }

                        using (pm.At(new Vector3(0f, 2.46f, 0f)))
                        {
                            pm.BevelBlock(_gold, new Vector3(0.5f, 0.1f, 0.5f), 0.02f);
                        }
                    }
                }

                using (pm.At(new Vector3(0f, 2.3f, 0f)))
                {
                    pm.BevelBox(_metal, new Vector3(3.2f, 0.26f, 0.36f), 0.05f);
                    using (pm.At(new Vector3(0f, 0.15f, 0f)))
                    {
                        pm.Box(_purple, new Vector3(2.6f, 0.05f, 0.3f));
                    }
                }
            });
            Part(m, Group(m.Root.transform, "Glow"), "Lights", pm =>
            {
                foreach (float x in new[] { -1.35f, 1.35f })
                {
                    foreach (float z in new[] { -0.22f, 0.22f })
                    {
                        using (pm.At(new Vector3(x, 1.2f, z)))
                        {
                            pm.Box(_energyCyan, new Vector3(0.05f, 1.7f, 0.02f));
                        }
                    }

                    Beacon(pm, new Vector3(x, 2.65f, 0f), 0.08f);
                }

                using (pm.At(new Vector3(0f, 2.3f, 0.19f)))
                {
                    pm.PanelQuad(_hologram, 1.5f, 0.2f, doubleSided: true);
                }
            });
            SaveModule(m, "MainGate", report);
        }

        private static void BuildGuardPost(StringBuilder report)
        {
            Model m = Begin("PF_BaseHQ_Mod_GuardPost");
            Transform body = Group(m.Root.transform, "Body");
            Part(m, body, "Booth", pm =>
            {
                pm.NGon(_darkMetal, 0.55f, 0.14f, 8, 0.03f, 22.5f);
                using (pm.At(new Vector3(0f, 0.14f, 0f)))
                {
                    pm.NGon(_white, 0.42f, 1.0f, 8, 0.02f, 22.5f);
                }

                using (pm.At(new Vector3(0f, 1.14f, 0f)))
                {
                    pm.NGon(_purple, 0.52f, 0.12f, 8, 0.03f, 22.5f);
                }
            });
            Part(m, Group(m.Root.transform, "Glow"), "Lights", pm =>
            {
                using (pm.At(new Vector3(0f, 0.75f, 0f)))
                {
                    pm.Band(_window, 0.425f, 0f, 0.18f, 8, 2f);
                }

                Beacon(pm, new Vector3(0f, 1.34f, 0f), 0.07f);
            });
            SaveModule(m, "GuardPost", report);
        }

        // ------------------------------------------------------------------ shared life

        /// <summary>Small hovering maintenance drone (bobs and slowly turns). Hidden on low quality.</summary>
        private static void AddDrone(Model m, Transform parent, Vector3 position, float phase)
        {
            Transform holder = Group(parent, "Drone", position);
            GameObject drone = Part(m, holder, "Body", pm =>
            {
                pm.Sphere(_white, 0.16f, 12, 8);
                using (pm.At(new Vector3(0f, -0.04f, 0f)))
                {
                    pm.Torus(_purple, 0.17f, 0.03f, 16, 5);
                }

                for (int i = 0; i < 4; i++)
                {
                    using (pm.At(Polar(45f + 90f * i, 0.3f, 0.02f)))
                    {
                        pm.Torus(_metal, 0.09f, 0.015f, 12, 4);
                    }

                    pm.Tube(_darkMetal, new[] { Vector3.zero, Polar(45f + 90f * i, 0.3f, 0.02f) }, 0.015f, 4, false);
                }

                using (pm.At(new Vector3(0f, -0.02f, 0.15f)))
                {
                    pm.Sphere(_energyCyan, 0.045f, 8, 6);
                }
            }, isStatic: false, castShadows: false);
            Bob(m, drone.transform, 0.18f, 2.8f, phase);
            Spin(m, holder, Vector3.up, 12f);
            m.LowQuality.Add(holder.gameObject);
        }

        /// <summary>Guard alien standing watch (Idle + look around) - shared crew controller, baked light mesh.</summary>
        private static void AddGuard(Model m, Transform parent, Vector3 position, float yaw, int alien, StringBuilder report)
        {
            var controller = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(CrewControllerPath);
            if (controller == null)
            {
                return;
            }

            Transform crew = Group(parent, "Crew");
            GameObject guard = BuildCrewMember(m, crew, new CrewSpec
            {
                Role = "Guard", Alien = alien, State = "Idle", Routine = BaseHeadquartersWorker.Routine.LookAround,
                Speed = 0.95f, Offset = 0.6f, Position = position, Yaw = yaw,
            }, controller, report);
            if (guard != null)
            {
                m.LowQuality.Add(guard);
            }
        }
    }
}
