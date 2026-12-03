using System.Collections.Generic;
using System.Text;
using AlienDefense.Base.Headquarters;
using AlienDefense.EditorTools.TowerModels;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace AlienDefense.EditorTools.BaseHeadquarters
{
    /// <summary>"Military farm outpost" kit (2026-11-18, Level 02 first): parked alien craft, a low flight hangar, the
    /// sliding security gate, watch posts, a comms mast, supply sets and outpost crew. Each piece is its own prefab in
    /// Prefabs/Base/Headquarters/Outpost, modelled in its own frame (y = 0 ground, +Z front, centred footprint) with the
    /// headquarters' materials, and stored in its own mesh asset so rebuilding the kit never touches the HQ or module
    /// meshes. The level integrator places the pieces, builds the perimeter fence and the compound floor per level and
    /// merges every static part into the level's one compound mesh.
    ///
    /// Menu: AlienDefense/Setup/46c. Build UFO Base Outpost Kit (assets only; menu 47 or the Level 02 apply places it).</summary>
    public static partial class BaseHeadquartersBuilder
    {
        public const string OutpostFolder = PrefabFolder + "/Outpost";
        private const string OutpostMeshAssetPath = MeshFolder + "/BaseHQ_Outpost_Meshes.asset";

        public static string OutpostPrefabPath(string name) => $"{OutpostFolder}/PF_BaseHQ_Out_{name}.prefab";

        public static readonly string[] OutpostPieces =
        {
            "Interceptor", "PatrolCraft", "CargoShuttle", "FlightHangar", "SecurityGate", "WatchPost", "CommsMast",
            "SupplyDepot", "CargoStack", "ResearchKit", "Armory", "Planter", "LightPole", "SignBoard",
            "Crew_Soldier", "Crew_Patrol", "Crew_Engineer", "Crew_Scientist", "Crew_Logistics",
        };

        [MenuItem("AlienDefense/Setup/46c. Build UFO Base Outpost Kit", priority = 147)]
        private static void BuildOutpostKitMenu()
        {
            var report = new StringBuilder();
            BuildOutpostKit(report);
            Debug.Log(report.ToString());
        }

        /// <summary>Builds or refreshes every outpost prefab (textures / materials are refreshed in place first).</summary>
        public static void BuildOutpostKit(StringBuilder report)
        {
            report.AppendLine("[BaseHQ] Build Outpost Kit");
            EditorFolderUtility.EnsureFolder(MeshFolder);
            EditorFolderUtility.EnsureFolder(OutpostFolder);
            CreateTextures();
            CreateMaterials();
            _meshes.Clear();
            _persisted.Clear();
            _storedByName = null;
            PaletteDone.Clear();
            _meshAssetPath = OutpostMeshAssetPath;
            try
            {
                BuildInterceptor(report);
                BuildPatrolCraft(report);
                BuildCargoShuttle(report);
                BuildFlightHangar(report);
                BuildSecurityGate(report);
                BuildWatchPost(report);
                BuildCommsMast(report);
                BuildSupplyDepot(report);
                BuildCargoStack(report);
                BuildResearchKit(report);
                BuildArmory(report);
                BuildPlanter(report);
                BuildLightPole(report);
                BuildSignBoard(report);
                BuildOutpostCrew(report);
                StoreMeshes(report);
            }
            finally
            {
                _meshAssetPath = MeshAssetPath;
                _storedByName = null;
                _persisted.Clear();
                _meshes.Clear();
            }

            AssetDatabase.SaveAssets();
        }

        private static GameObject SaveOutpost(Model m, string name, StringBuilder report)
        {
            NoShadowsExceptBody(m.Root.transform);
            return SavePersistent(m, OutpostPrefabPath(name), report);
        }

        // ------------------------------------------------------------------ shared pieces

        /// <summary>Round landing pad: dark octagonal slab with a deck-plate top.</summary>
        private static void CraftPad(ProcMesh pm, float radius)
        {
            pm.NGon(_darkMetal, radius, 0.07f, 12, 0.025f, 15f);
            using (pm.At(new Vector3(0f, 0.072f, 0f)))
            {
                pm.PlanarDisc(_deck, radius - 0.12f, 24, 1.1f);
            }
        }

        /// <summary>Pad lights: running-light ring, four corner studs and hazard ticks at the entry side.</summary>
        private static void CraftPadLights(ProcMesh pm, float radius)
        {
            using (pm.At(new Vector3(0f, 0.076f, 0f)))
            {
                pm.RadialStrip(_padRing, radius - 0.34f, radius - 0.24f, 40, 14f);
            }

            for (int i = 0; i < 4; i++)
            {
                Beacon(pm, Polar(45f + 90f * i, radius - 0.07f, 0.1f), 0.05f);
            }
        }

        private static void Leg(ProcMesh pm, Vector3 top, Vector3 foot, float radius = 0.035f)
        {
            pm.Tube(_darkMetal, new[] { top, foot }, radius, 6);
            using (pm.At(foot))
            {
                pm.NGon(_darkMetal, radius * 2.6f, 0.04f, 6, 0.01f, 0f);
            }
        }

        /// <summary>Thin floor strip with the scrolling dash texture (guide lights), U along its length.</summary>
        private static void GuideLine(ProcMesh pm, Vector2 from, Vector2 to, float width, float y)
        {
            Vector2 d = (to - from).normalized, n = new Vector2(-d.y, d.x) * (width * 0.5f);
            float length = Vector2.Distance(from, to);
            Vector2 a = from - n, b = to - n, c = to + n, e = from + n;
            using (pm.At(new Vector3(0f, y, 0f)))
            {
                pm.PlanarPolygon(_padRing, new[] { a, b, c, e }, p =>
                {
                    float u = Vector2.Dot(p - from, d) * 2f;
                    float v = Vector2.Dot(p - (from - n), n.normalized) / width;
                    return new Vector2(u, v);
                });
            }
        }

        // ------------------------------------------------------------------ alien interceptor

        private static readonly Vector2[] InterceptorHull =
        {
            new Vector2(0f, 1.35f), new Vector2(0.2f, 1.0f), new Vector2(0.36f, 0.35f), new Vector2(1.2f, -0.45f),
            new Vector2(1.22f, -0.72f), new Vector2(0.55f, -0.62f), new Vector2(0.4f, -1.0f), new Vector2(-0.4f, -1.0f),
            new Vector2(-0.55f, -0.62f), new Vector2(-1.22f, -0.72f), new Vector2(-1.2f, -0.45f), new Vector2(-0.36f, 0.35f),
            new Vector2(-0.2f, 1.0f),
        };

        /// <summary>Small fighter on its pad: flat delta hull, purple spine and wing stripes, tinted canopy, twin engine
        /// pods with cyan nozzles, tail fins and a three-leg landing gear. Nose = +Z.</summary>
        private static void BuildInterceptor(StringBuilder report)
        {
            Model m = Begin("PF_BaseHQ_Out_Interceptor");
            Transform root = m.Root.transform;
            const float hullY = 0.36f;
            Part(m, Group(root, "Pad"), "Pad", pm => CraftPad(pm, 1.6f), castShadows: false);
            Part(m, Group(root, "Body"), "Craft", pm =>
            {
                using (pm.At(new Vector3(0f, hullY, 0f)))
                {
                    pm.Extrude(_white, InterceptorHull, 0.16f, 0.05f);
                }

                // Wing stripes (purple) and a gold leading-edge trim.
                foreach (float s in new[] { 1f, -1f })
                {
                    using (pm.At(new Vector3(0f, hullY + 0.161f, 0f)))
                    {
                        pm.Extrude(_purple, new[]
                        {
                            new Vector2(0.48f * s, 0.12f), new Vector2(1.12f * s, -0.42f), new Vector2(1.14f * s, -0.58f), new Vector2(0.52f * s, -0.18f),
                        }, 0.012f);
                    }
                }

                using (pm.At(new Vector3(0f, hullY + 0.14f, -0.12f)))
                {
                    pm.BevelBlock(_purple, new Vector3(0.36f, 0.14f, 1.45f), 0.05f);
                }

                // Canopy (palette glass), seated on a white collar.
                using (pm.At(new Vector3(0f, hullY + 0.16f, 0.58f), Vector3.zero, new Vector3(0.26f, 0.17f, 0.48f)))
                {
                    pm.Sphere(_cockpit, 1f, 16, 10);
                }

                using (pm.At(new Vector3(0f, hullY + 0.15f, 0.58f), Vector3.zero, new Vector3(0.3f, 1f, 0.52f)))
                {
                    pm.Torus(_white, 1f, 0.06f, 20, 5);
                }

                // Engine pods along Z (rear nozzles at -Z).
                foreach (float x in new[] { -0.62f, 0.62f })
                {
                    using (pm.At(new Vector3(x, hullY + 0.07f, -1.02f), new Vector3(90f, 0f, 0f)))
                    {
                        pm.Cylinder(_metal, 0.16f, 0.15f, 0.95f, 12);
                        using (pm.At(new Vector3(0f, 0.95f, 0f)))
                        {
                            pm.Cylinder(_purple, 0.15f, 0.08f, 0.16f, 12);
                        }
                    }

                    using (pm.At(new Vector3(x, hullY + 0.07f, -1.02f), new Vector3(-90f, 0f, 0f)))
                    {
                        pm.Cylinder(_darkMetal, 0.15f, 0.12f, 0.12f, 12);
                    }

                    // Tail fins.
                    using (pm.At(new Vector3(x * 0.55f, hullY + 0.16f, -0.82f), new Vector3(0f, 0f, x > 0f ? -14f : 14f)))
                    {
                        pm.BevelBlock(_purple, new Vector3(0.05f, 0.34f, 0.42f), 0.015f);
                    }

                    // Wingtip cannons.
                    using (pm.At(new Vector3(x * 1.88f, hullY + 0.06f, -0.6f), new Vector3(90f, 0f, 0f)))
                    {
                        pm.Cylinder(_darkMetal, 0.035f, 0.03f, 0.55f, 6);
                    }
                }

                // Landing gear.
                Leg(pm, new Vector3(0f, hullY, 0.82f), new Vector3(0f, 0.07f, 0.9f));
                Leg(pm, new Vector3(-0.5f, hullY, -0.52f), new Vector3(-0.6f, 0.07f, -0.58f));
                Leg(pm, new Vector3(0.5f, hullY, -0.52f), new Vector3(0.6f, 0.07f, -0.58f));
            });
            Part(m, Group(root, "Glow"), "Lights", pm =>
            {
                CraftPadLights(pm, 1.6f);
                foreach (float x in new[] { -0.62f, 0.62f })
                {
                    using (pm.At(new Vector3(x, hullY + 0.07f, -1.145f), new Vector3(-90f, 0f, 0f)))
                    {
                        pm.PlanarDisc(_engineGlow, 0.115f, 12);
                    }

                    using (pm.At(new Vector3(x, hullY + 0.07f, -1.14f)))
                    {
                        pm.Torus(_engineGlow, 0.13f, 0.018f, 14, 4);
                    }

                    Beacon(pm, new Vector3(x * 1.97f, hullY + 0.08f, -0.6f), 0.04f);
                }

                using (pm.At(new Vector3(0f, hullY + 0.165f, 0.58f), Vector3.zero, new Vector3(0.31f, 1f, 0.53f)))
                {
                    pm.Torus(_energyCyan, 1f, 0.025f, 20, 4);
                }
            }, castShadows: false);
            SaveOutpost(m, "Interceptor", report);
        }

        // ------------------------------------------------------------------ alien patrol craft

        /// <summary>Small patrol saucer - faceted octagonal hull (never the player's round silver UFO), purple upper
        /// shell, tinted canopy, signal-light rim, twin rear thrusters, sensor pods and four landing legs.</summary>
        private static void BuildPatrolCraft(StringBuilder report)
        {
            Model m = Begin("PF_BaseHQ_Out_PatrolCraft");
            Transform root = m.Root.transform;
            Part(m, Group(root, "Pad"), "Pad", pm => CraftPad(pm, 1.5f), castShadows: false);
            Part(m, Group(root, "Body"), "Craft", pm =>
            {
                for (int i = 0; i < 4; i++)
                {
                    float theta = 45f + 90f * i;
                    Leg(pm, Polar(theta, 0.6f, 0.46f), Polar(theta, 0.92f, 0.07f), 0.04f);
                }

                pm.Lathe(_metal, new[] { new Vector2(0.001f, 0.38f), new Vector2(0.48f, 0.38f), new Vector2(0.98f, 0.5f), new Vector2(1.1f, 0.58f) }, 8, null, false);
                pm.Lathe(_purple, new[] { new Vector2(1.1f, 0.58f), new Vector2(1.04f, 0.66f), new Vector2(0.72f, 0.78f), new Vector2(0.46f, 0.84f) }, 8, null, false);
                pm.Lathe(_metal, new[] { new Vector2(0.46f, 0.84f), new Vector2(0.42f, 0.88f), new Vector2(0.001f, 0.88f) }, 8, null, false);
                using (pm.At(new Vector3(0f, 0.87f, 0.05f), Vector3.zero, new Vector3(0.34f, 0.24f, 0.38f)))
                {
                    pm.Sphere(_cockpit, 1f, 16, 10);
                }

                using (pm.At(new Vector3(0f, 0.86f, 0.05f)))
                {
                    pm.Torus(_gold, 0.36f, 0.025f, 20, 4);
                }

                // Rear thrusters (+ purple fairings) and side sensor pods.
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector3 p = Polar(180f + 32f * s, 0.86f, 0.64f);
                    using (pm.At(p, new Vector3(-90f, 0f, 0f)))
                    {
                        pm.Cylinder(_darkMetal, 0.13f, 0.1f, 0.42f, 10);
                    }

                    using (pm.At(Polar(90f * s, 1.12f, 0.58f)))
                    {
                        pm.Sphere(_white, 0.1f, 10, 6);
                    }
                }

                using (pm.At(new Vector3(0f, 1.06f, -0.2f)))
                {
                    pm.Cylinder(_metal, 0.02f, 0.015f, 0.34f, 6);
                }

                // Underside engine housing.
                using (pm.At(new Vector3(0f, 0.31f, 0f)))
                {
                    pm.Cylinder(_darkMetal, 0.36f, 0.42f, 0.07f, 16);
                }
            });
            Part(m, Group(root, "Glow"), "Lights", pm =>
            {
                CraftPadLights(pm, 1.5f);
                pm.Band(_lightStrip, 1.085f, 0.55f, 0.6f, 8, 8f);
                using (pm.At(new Vector3(0f, 0.305f, 0f)))
                {
                    pm.Torus(_engineGlow, 0.36f, 0.035f, 20, 4);
                }

                foreach (float s in new[] { -1f, 1f })
                {
                    Vector3 p = Polar(180f + 32f * s, 0.86f, 0.64f);
                    using (pm.At(p + new Vector3(0f, 0f, -0.425f), new Vector3(-90f, 0f, 0f)))
                    {
                        pm.PlanarDisc(_engineGlow, 0.095f, 12);
                    }

                    Beacon(pm, Polar(90f * s, 1.2f, 0.6f), 0.04f);
                }

                Beacon(pm, new Vector3(0f, 1.42f, -0.2f), 0.05f);
            }, castShadows: false);
            SaveOutpost(m, "PatrolCraft", report);
        }

        // ------------------------------------------------------------------ alien cargo shuttle

        /// <summary>Cargo shuttle on a long pad: boxy white fuselage with a sloped cockpit nose, open rear ramp onto the
        /// pad (dark cargo bay behind it), engine nacelles on purple pylons, landing gear and crates by the ramp.
        /// Nose = +Z, ramp at -Z.</summary>
        private static void BuildCargoShuttle(StringBuilder report)
        {
            Model m = Begin("PF_BaseHQ_Out_CargoShuttle");
            Transform root = m.Root.transform;
            Part(m, Group(root, "Pad"), "Pad", pm =>
            {
                using (pm.At(new Vector3(0f, 0f, -0.3f)))
                {
                    pm.Extrude(_darkMetal, ProcMesh.RoundedRect(3.1f, 5.3f, 0.32f), 0.07f, 0.02f);
                    using (pm.At(new Vector3(0f, 0.072f, 0f)))
                    {
                        pm.PlanarPolygon(_deck, ProcMesh.RoundedRect(2.88f, 5.08f, 0.26f), p => p / 2.2f);
                    }
                }
            }, castShadows: false);
            Part(m, Group(root, "Body"), "Craft", pm =>
            {
                const float floorY = 0.48f;
                using (pm.At(new Vector3(0f, floorY, 0.1f)))
                {
                    pm.BevelBlock(_white, new Vector3(1.5f, 1.05f, 2.9f), 0.12f);
                }

                using (pm.At(new Vector3(0f, floorY + 1.05f, 0.1f)))
                {
                    pm.BevelBox(_purple, new Vector3(1.16f, 0.06f, 2.5f), 0.02f);
                }

                // Sloped cockpit nose.
                using (pm.At(new Vector3(0f, floorY + 0.42f, 1.62f), new Vector3(24f, 0f, 0f)))
                {
                    pm.BevelBox(_white, new Vector3(1.44f, 0.72f, 0.8f), 0.12f);
                }

                using (pm.At(new Vector3(0f, floorY + 0.66f, 1.83f), new Vector3(-38f, 0f, 0f)))
                {
                    pm.Box(_cockpit, new Vector3(1.12f, 0.34f, 0.06f));
                }

                // Open rear ramp onto the pad + dark cargo bay.
                using (pm.At(new Vector3(0f, floorY * 0.5f, -1.35f - 0.47f), new Vector3(-25f, 0f, 0f)))
                {
                    pm.Box(_darkMetal, new Vector3(1.28f, 0.06f, 1.08f));
                    foreach (float x in new[] { -0.6f, 0.6f })
                    {
                        using (pm.At(new Vector3(x, 0.04f, 0f)))
                        {
                            pm.Box(_hazard, new Vector3(0.08f, 0.02f, 1.04f));
                        }
                    }
                }

                using (pm.At(new Vector3(0f, floorY + 0.5f, -1.33f)))
                {
                    pm.Box(_darkMetal, new Vector3(1.26f, 0.9f, 0.04f));
                }

                // Engine nacelles on pylons.
                foreach (float x in new[] { -1.02f, 1.02f })
                {
                    using (pm.At(new Vector3(x, floorY + 0.55f, -1.3f), new Vector3(90f, 0f, 0f)))
                    {
                        pm.Cylinder(_metal, 0.28f, 0.28f, 1.55f, 14);
                        using (pm.At(new Vector3(0f, 1.55f, 0f)))
                        {
                            pm.Cylinder(_purple, 0.28f, 0.16f, 0.26f, 14);
                        }
                    }

                    using (pm.At(new Vector3(x, floorY + 0.55f, -1.3f), new Vector3(-90f, 0f, 0f)))
                    {
                        pm.Cylinder(_darkMetal, 0.25f, 0.21f, 0.15f, 14);
                    }

                    using (pm.At(new Vector3(x * 0.85f, floorY + 0.55f, -0.45f)))
                    {
                        pm.BevelBox(_purple, new Vector3(0.32f, 0.12f, 0.9f), 0.03f);
                    }

                    foreach (float z in new[] { -0.95f, 1.05f })
                    {
                        Leg(pm, new Vector3(x * 0.6f, floorY, z), new Vector3(x * 0.68f, 0.07f, z + (z > 0f ? 0.08f : -0.08f)), 0.045f);
                    }
                }

                // Door outline (purple) on the right side, roof antenna.
                using (pm.At(new Vector3(0.755f, floorY + 0.5f, 0.55f)))
                {
                    pm.Box(_purple, new Vector3(0.02f, 0.78f, 0.62f));
                }

                using (pm.At(new Vector3(-0.35f, floorY + 1.1f, -0.6f)))
                {
                    pm.Cylinder(_metal, 0.02f, 0.015f, 0.35f, 6);
                }

                // Crates unloaded beside the ramp.
                Crate(pm, new Vector3(-1.05f, 0.072f, -2.45f), 12f, 0.5f, _purple, _purplePanel);
                Crate(pm, new Vector3(-1.05f, 0.572f, -2.45f), -8f, 0.4f, _metal, _metalPanel);
                Crate(pm, new Vector3(1.05f, 0.072f, -2.5f), -10f, 0.55f, _metal, _metalPanel);
            });
            Part(m, Group(root, "Glow"), "Lights", pm =>
            {
                foreach (float x in new[] { -1.02f, 1.02f })
                {
                    using (pm.At(new Vector3(x, 0.48f + 0.55f, -1.455f), new Vector3(-90f, 0f, 0f)))
                    {
                        pm.PlanarDisc(_engineGlow, 0.2f, 14);
                    }

                    Beacon(pm, new Vector3(x, 0.48f + 0.86f, -0.1f), 0.045f);
                }

                using (pm.At(new Vector3(0f, 0.48f + 0.5f, -1.305f)))
                {
                    pm.Box(_energyCyan, new Vector3(1.0f, 0.04f, 0.02f));
                }

                using (pm.At(new Vector3(0.765f, 0.48f + 0.5f, 0.55f)))
                {
                    pm.Box(_energyCyan, new Vector3(0.02f, 0.64f, 0.03f));
                }

                Beacon(pm, new Vector3(-0.35f, 0.48f + 1.47f, -0.6f), 0.045f);
                // Pad corner studs and the running lights along both long edges.
                foreach (float x in new[] { -1.38f, 1.38f })
                {
                    GuideLine(pm, new Vector2(x, -2.7f), new Vector2(x, 2.1f), 0.08f, 0.077f);
                }
            }, castShadows: false);
            SaveOutpost(m, "CargoShuttle", report);
        }

        // ------------------------------------------------------------------ flight hangar

        /// <summary>Low, wide hangar: flattened vault on a plinth, purple ribs with a gold door rib, half-open sliding
        /// doors (dark bay with a craft nose inside), alien emblem on the roof and guide lights on the apron.
        /// Door = +Z.</summary>
        private static void BuildFlightHangar(StringBuilder report)
        {
            Model m = Begin("PF_BaseHQ_Out_FlightHangar");
            Transform root = m.Root.transform;
            var squash = new Vector3(1f, 0.7f, 1f);
            const float plinth = 0.22f, leg = 0.35f;
            Vector3 springs = new Vector3(0f, plinth + leg * squash.y, -0.05f);
            Part(m, Group(root, "Body"), "Shell", pm =>
            {
                Plinth(pm, 3.9f, 3.4f);
                using (pm.At(springs, Vector3.zero, squash))
                {
                    pm.Arch(_metal, 1.6f, 1.72f, 3.0f, 14, leg);
                    foreach (float z in new[] { -1.42f, 0f })
                    {
                        using (pm.At(new Vector3(0f, 0f, z)))
                        {
                            pm.Arch(_purple, 1.7f, 1.82f, 0.16f, 14, leg);
                        }
                    }

                    using (pm.At(new Vector3(0f, 0f, 1.45f)))
                    {
                        pm.Arch(_gold, 1.62f, 1.84f, 0.12f, 14, leg);
                    }

                    using (pm.At(new Vector3(0f, 0f, -1.47f), new Vector3(-90f, 180f, 0f)))
                    {
                        pm.PlanarPolygon(_darkMetal, SemiDisc(1.62f, 12), p => p);
                    }
                }

                // Half-open sliding doors (panelled) and the dark bay floor.
                foreach (float x in new[] { -1.02f, 1.02f })
                {
                    using (pm.At(new Vector3(x, plinth, 1.46f)))
                    {
                        pm.BevelBlock(_metal, new Vector3(1.08f, 1.04f, 0.07f), 0.02f);
                        using (pm.At(new Vector3(0f, 0.52f, 0f)))
                        {
                            pm.Box(_metalPanel, new Vector3(0.96f, 0.92f, 0.08f));
                        }
                    }
                }

                using (pm.At(new Vector3(0f, plinth + 0.004f, 0f)))
                {
                    pm.PlanarPolygon(_darkMetal, ProcMesh.RoundedRect(3.0f, 2.9f, 0.2f), p => p);
                }

                // Craft nose waiting inside.
                using (pm.At(new Vector3(0f, plinth + 0.42f, 0.35f), new Vector3(90f, 0f, 0f)))
                {
                    pm.Lathe(_white, new[] { new Vector2(0f, -0.9f), new Vector2(0.2f, -0.75f), new Vector2(0.26f, -0.2f), new Vector2(0.2f, 0.55f), new Vector2(0.06f, 0.95f), new Vector2(0f, 1.0f) }, 12);
                }

                using (pm.At(new Vector3(0f, plinth + 0.36f, 0.1f)))
                {
                    pm.Extrude(_purple, new[] { new Vector2(-0.8f, -0.45f), new Vector2(0.8f, -0.45f), new Vector2(0.12f, 0.65f), new Vector2(-0.12f, 0.65f) }, 0.04f, 0f);
                }

                // Roof emblem mount + vents.
                float top = springs.y + 1.72f * squash.y;
                using (pm.At(new Vector3(0f, top - 0.01f, -0.1f)))
                {
                    pm.Cylinder(_purple, 0.46f, 0.44f, 0.05f, 20);
                    pm.Torus(_gold, 0.46f, 0.025f, 20, 4);
                }

                foreach (float z in new[] { -1.0f, 0.8f })
                {
                    using (pm.At(new Vector3(0.95f, top - 0.32f, z)))
                    {
                        pm.BevelBlock(_darkMetal, new Vector3(0.36f, 0.2f, 0.3f), 0.03f);
                    }
                }
            });
            Part(m, Group(root, "Glow"), "Lights", pm =>
            {
                float top = springs.y + 1.72f * squash.y;
                using (pm.At(new Vector3(0f, top + 0.045f, -0.1f)))
                {
                    pm.PlanarDisc(_padGlyph, 0.4f, 20);
                }

                // Door header light, side window strips, beacons.
                using (pm.At(new Vector3(0f, plinth + 1.18f, 1.52f)))
                {
                    pm.Box(_energyCyan, new Vector3(1.1f, 0.04f, 0.03f));
                }

                foreach (float x in new[] { -1.66f, 1.66f })
                {
                    using (pm.At(new Vector3(x, plinth + 0.62f, -0.05f)))
                    {
                        pm.Box(_window, new Vector3(0.03f, 0.08f, 2.4f));
                    }

                    Beacon(pm, new Vector3(x * 1.05f, plinth + 0.3f, 1.6f), 0.05f);
                }

                Beacon(pm, new Vector3(0f, plinth + 1.32f, 1.52f), 0.06f);
                // Apron guide lights out of the door.
                foreach (float x in new[] { -0.6f, 0.6f })
                {
                    GuideLine(pm, new Vector2(x, 1.75f), new Vector2(x, 3.9f), 0.09f, 0.03f);
                }
            }, castShadows: false);
            AddDrone(m, root, new Vector3(-1.1f, 2.15f, 1.2f), 0.4f);
            SaveOutpost(m, "FlightHangar", report);
        }

        // ------------------------------------------------------------------ security gate

        public const float GateOpening = 3.4f;
        public const float GatePylonX = 2.05f;
        private const float GateTrackZ = -0.72f; // leaves slide behind the pylon bases (radius 0.6)

        /// <summary>Main security gate: two tapered alien pylons (titanium panels, cyan strips, gold crown with a
        /// glowing emblem, beacon) and two sliding leaves (titanium frame, energy field, hazard kick plate) that run
        /// behind the pylons when open. Opening = 3.4 m across local X; the fence joins the pylons' outer sides.</summary>
        private static void BuildSecurityGate(StringBuilder report)
        {
            Model m = Begin("PF_BaseHQ_Out_SecurityGate");
            Transform root = m.Root.transform;
            Part(m, Group(root, "Body"), "Pylons", pm =>
            {
                foreach (float x in new[] { -GatePylonX, GatePylonX })
                {
                    using (pm.At(new Vector3(x, 0f, 0f)))
                    {
                        pm.NGon(_darkMetal, 0.6f, 0.16f, 8, 0.04f, 22.5f);
                        pm.Lathe(_purple, new[] { new Vector2(0.44f, 0.16f), new Vector2(0.44f, 0.5f), new Vector2(0.36f, 1.95f), new Vector2(0.3f, 2.35f), new Vector2(0.001f, 2.35f) }, 8, null, false);
                        for (int i = 0; i < 4; i++)
                        {
                            using (pm.At(Polar(90f * i + 45f, 0.37f, 0.62f), new Vector3(0f, 90f * i + 45f, -4f)))
                            {
                                pm.BevelBlock(_titanium, new Vector3(0.3f, 1.25f, 0.06f), 0.02f);
                            }
                        }

                        using (pm.At(new Vector3(0f, 2.33f, 0f)))
                        {
                            pm.NGon(_gold, 0.36f, 0.08f, 8, 0.02f, 22.5f);
                        }

                        using (pm.At(new Vector3(0f, 2.78f, 0f), new Vector3(90f, 0f, 0f)))
                        {
                            pm.Torus(_gold, 0.3f, 0.045f, 20, 5);
                        }

                        using (pm.At(new Vector3(0f, 2.41f, 0f)))
                        {
                            pm.Cylinder(_titanium, 0.06f, 0.05f, 0.1f, 8);
                        }
                    }
                }

                // Flush track (behind the pylon bases) with hazard edges.
                using (pm.At(new Vector3(0f, 0.012f, GateTrackZ)))
                {
                    pm.Box(_darkMetal, new Vector3(GatePylonX * 2f + 1.6f, 0.025f, 0.34f));
                }

                foreach (float z in new[] { GateTrackZ - 0.2f, GateTrackZ + 0.2f })
                {
                    using (pm.At(new Vector3(0f, 0.027f, z)))
                    {
                        pm.Box(_hazard, new Vector3(GateOpening, 0.008f, 0.07f));
                    }
                }
            });
            Part(m, Group(root, "Glow"), "Lights", pm =>
            {
                foreach (float x in new[] { -GatePylonX, GatePylonX })
                {
                    foreach (float side in new[] { -1f, 1f })
                    {
                        using (pm.At(new Vector3(x - side * 0.4f, 1.15f, 0f), new Vector3(0f, 0f, side * 3f)))
                        {
                            pm.Box(_energyCyan, new Vector3(0.03f, 1.6f, 0.08f));
                        }
                    }

                    using (pm.At(new Vector3(x, 2.78f, 0f)))
                    {
                        pm.PanelQuad(_padGlyph, 0.48f, 0.48f, doubleSided: true);
                    }

                    Beacon(pm, new Vector3(x, 2.56f, 0f), 0.08f);
                }
            }, castShadows: false);

            // Sliding leaves (animated by BaseOutpostGate, not static).
            Transform leaves = Group(root, "Leaves", new Vector3(0f, 0f, GateTrackZ));
            var leafObjects = new List<GameObject>();
            foreach (float s in new[] { -1f, 1f })
            {
                GameObject leaf = Part(m, leaves, s < 0f ? "LeafL" : "LeafR", pm =>
                {
                    const float w = GateOpening * 0.5f;
                    using (pm.At(new Vector3(0f, 0.06f, 0f)))
                    {
                        pm.Box(_hazard, new Vector3(w - 0.04f, 0.12f, 0.1f));
                    }

                    foreach (float y in new[] { 0.16f, 1.32f })
                    {
                        using (pm.At(new Vector3(0f, y, 0f)))
                        {
                            pm.BevelBox(_titanium, new Vector3(w, 0.09f, 0.1f), 0.02f);
                        }
                    }

                    foreach (float x in new[] { -w * 0.5f + 0.05f, w * 0.5f - 0.05f })
                    {
                        using (pm.At(new Vector3(x, 0.74f, 0f)))
                        {
                            pm.BevelBox(_titanium, new Vector3(0.09f, 1.25f, 0.1f), 0.02f);
                        }
                    }

                    using (pm.At(new Vector3(0f, 0.74f, 0f)))
                    {
                        pm.Box(_purple, new Vector3(w - 0.1f, 0.06f, 0.07f));
                    }

                    using (pm.At(new Vector3(0f, 0.74f, 0f)))
                    {
                        pm.PanelQuad(_fenceField, w - 0.12f, 1.08f, doubleSided: true);
                    }
                }, isStatic: false, castShadows: false, position: new Vector3(s * GateOpening * 0.25f, 0f, 0f));
                leafObjects.Add(leaf);
            }

            var gate = m.Root.AddComponent<BaseOutpostGate>();
            gate.EditorSetup(leafObjects[0].transform, leafObjects[1].transform, GateOpening * 0.5f - 0.05f,
                leafObjects[0].GetComponent<MeshRenderer>(), 0.15f);
            SaveOutpost(m, "SecurityGate", report);
        }

        // ------------------------------------------------------------------ watch post

        /// <summary>Defence post (decor): titanium legs, braced platform with a lookout cabin and rail, rotating
        /// scanner dish, warning lights and a ladder. Never armed, no collider.</summary>
        private static void BuildWatchPost(StringBuilder report)
        {
            Model m = Begin("PF_BaseHQ_Out_WatchPost");
            Transform root = m.Root.transform;
            const float deck = 1.62f;
            Part(m, Group(root, "Body"), "Tower", pm =>
            {
                pm.NGon(_darkMetal, 0.82f, 0.12f, 8, 0.03f, 22.5f);
                foreach (float x in new[] { -0.48f, 0.48f })
                {
                    foreach (float z in new[] { -0.48f, 0.48f })
                    {
                        using (pm.At(new Vector3(x, 0.12f, z)))
                        {
                            pm.BevelBlock(_titanium, new Vector3(0.14f, deck - 0.12f, 0.14f), 0.03f);
                        }
                    }
                }

                for (int i = 0; i < 4; i++)
                {
                    Vector3 a = Polar(45f + 90f * i, 0.68f, 0.3f), b = Polar(135f + 90f * i, 0.68f, deck - 0.2f);
                    pm.Tube(_purple, new[] { a, b }, 0.03f, 5);
                }

                using (pm.At(new Vector3(0f, deck, 0f)))
                {
                    pm.NGon(_purple, 0.86f, 0.1f, 8, 0.02f, 22.5f);
                    using (pm.At(new Vector3(0f, 0.1f, 0f)))
                    {
                        pm.NGon(_white, 0.44f, 0.5f, 8, 0.02f, 22.5f);
                    }

                    using (pm.At(new Vector3(0f, 0.6f, 0f)))
                    {
                        pm.NGon(_purple, 0.54f, 0.08f, 8, 0.02f, 22.5f);
                    }

                    var rail = new Vector3[9];
                    for (int i = 0; i < 9; i++)
                    {
                        rail[i] = Polar(22.5f + 45f * i, 0.8f, 0.48f);
                    }

                    pm.Tube(_titanium, rail, 0.025f, 5, false);
                    for (int i = 0; i < 8; i++)
                    {
                        using (pm.At(Polar(22.5f + 45f * i, 0.8f, 0.1f)))
                        {
                            pm.Cylinder(_titanium, 0.022f, 0.022f, 0.38f, 5);
                        }
                    }
                }

                // Ladder on the front.
                foreach (float x in new[] { -0.16f, 0.16f })
                {
                    pm.Tube(_darkMetal, new[] { new Vector3(x, 0.12f, 0.62f), new Vector3(x, deck, 0.62f) }, 0.022f, 5);
                }

                for (float y = 0.35f; y < deck; y += 0.28f)
                {
                    pm.Tube(_darkMetal, new[] { new Vector3(-0.16f, y, 0.62f), new Vector3(0.16f, y, 0.62f) }, 0.016f, 4);
                }
            });
            Part(m, Group(root, "Glow"), "Lights", pm =>
            {
                using (pm.At(new Vector3(0f, deck + 0.38f, 0f)))
                {
                    pm.Band(_window, 0.445f, 0f, 0.12f, 8, 2f);
                }

                for (int i = 0; i < 4; i++)
                {
                    Beacon(pm, Polar(45f + 90f * i, 0.82f, deck + 0.55f), 0.045f);
                }

                using (pm.At(new Vector3(0f, deck + 0.72f, 0.25f)))
                {
                    pm.Sphere(_energyMagenta, 0.06f, 10, 6);
                }
            }, castShadows: false);

            Transform scanner = Group(root, "Scanner", new Vector3(0f, deck + 0.7f, -0.1f));
            GameObject dish = Part(m, scanner, "Dish", pm =>
            {
                pm.Cylinder(_metal, 0.035f, 0.03f, 0.18f, 6);
                using (pm.At(new Vector3(0f, 0.2f, 0.06f), new Vector3(-65f, 0f, 0f)))
                {
                    pm.Lathe(_white, new[] { new Vector2(0f, 0f), new Vector2(0.15f, 0.03f), new Vector2(0.27f, 0.09f) }, 16);
                    pm.Lathe(_metal, new[] { new Vector2(0.27f, 0.1f), new Vector2(0.15f, 0.04f), new Vector2(0f, 0.01f) }, 16);
                }
            }, isStatic: false, castShadows: false);
            Spin(m, dish.transform, Vector3.up, 28f);
            SaveOutpost(m, "WatchPost", report);
        }

        // ------------------------------------------------------------------ comms mast + holographic scanner

        private static void BuildCommsMast(StringBuilder report)
        {
            Model m = Begin("PF_BaseHQ_Out_CommsMast");
            Transform root = m.Root.transform;
            const float height = 3.3f;
            Part(m, Group(root, "Body"), "Mast", pm =>
            {
                pm.NGon(_darkMetal, 0.5f, 0.12f, 6, 0.03f, 0f);
                using (pm.At(new Vector3(0f, 0.12f, 0f)))
                {
                    pm.Cylinder(_titanium, 0.08f, 0.04f, height, 8);
                }

                foreach (float y in new[] { 1.4f, 2.3f, 3.0f })
                {
                    using (pm.At(new Vector3(0f, y, 0f), new Vector3(0f, y * 40f, 0f)))
                    {
                        pm.Box(_purple, new Vector3(0.55f, 0.04f, 0.04f));
                    }
                }

                for (int i = 0; i < 3; i++)
                {
                    pm.Tube(_rubber, new[] { new Vector3(0f, 2.6f, 0f), Polar(120f * i + 30f, 0.46f, 0.12f) }, 0.008f, 4, false);
                }

                foreach ((float y, float yaw) in new[] { (1.9f, 40f), (2.65f, 200f) })
                {
                    using (pm.At(new Vector3(0f, y, 0f), new Vector3(-60f, yaw, 0f)))
                    {
                        using (pm.At(new Vector3(0f, 0.08f, 0f)))
                        {
                            pm.Lathe(_white, new[] { new Vector2(0f, 0f), new Vector2(0.14f, 0.025f), new Vector2(0.24f, 0.08f) }, 14);
                            pm.Lathe(_metal, new[] { new Vector2(0.24f, 0.09f), new Vector2(0.14f, 0.035f), new Vector2(0f, 0.01f) }, 14);
                        }
                    }
                }

                // Holographic scanner pedestal beside the mast.
                using (pm.At(new Vector3(0.78f, 0f, 0.3f)))
                {
                    pm.NGon(_darkMetal, 0.34f, 0.08f, 8, 0.02f, 22.5f);
                    using (pm.At(new Vector3(0f, 0.08f, 0f)))
                    {
                        pm.Cylinder(_purple, 0.22f, 0.16f, 0.5f, 8, false);
                    }

                    using (pm.At(new Vector3(0f, 0.6f, 0f)))
                    {
                        pm.Torus(_gold, 0.16f, 0.025f, 16, 4);
                    }
                }
            });
            Part(m, Group(root, "Glow"), "Lights", pm =>
            {
                Beacon(pm, new Vector3(0f, height + 0.16f, 0f), 0.07f);
                using (pm.At(new Vector3(0f, 2.3f, 0f)))
                {
                    pm.Sphere(_energyMagenta, 0.05f, 8, 6);
                }

                using (pm.At(new Vector3(0.78f, 0.6f, 0.3f)))
                {
                    pm.Sphere(_energyCyan, 0.06f, 8, 6);
                }
            }, castShadows: false);

            Transform holo = Group(root, "Holo", new Vector3(0.78f, 0.62f, 0.3f));
            GameObject cone = Part(m, holo, "Scan", pm =>
            {
                pm.Lathe(_hologram, new[] { new Vector2(0.04f, 0f), new Vector2(0.4f, 0.62f) }, 18);
                using (pm.At(new Vector3(0f, 0.4f, 0f)))
                {
                    pm.Torus(_energyCyan, 0.27f, 0.008f, 24, 4);
                }
            }, isStatic: false, castShadows: false);
            Spin(m, cone.transform, Vector3.up, 40f);
            Pulse(m, cone.transform, 0.06f, 2.2f);
            m.LowQuality.Add(holo.gameObject);
            SaveOutpost(m, "CommsMast", report);
        }

        // ------------------------------------------------------------------ supply sets

        private static void Container(ProcMesh pm, Vector3 position, float yaw, Material shell, Material panel)
        {
            using (pm.At(position, new Vector3(0f, yaw, 0f)))
            {
                pm.BevelBlock(shell, new Vector3(1.9f, 0.95f, 0.95f), 0.05f);
                using (pm.At(new Vector3(0f, 0.475f, 0f)))
                {
                    pm.Box(panel, new Vector3(1.66f, 0.8f, 0.97f));
                }

                using (pm.At(new Vector3(0.955f, 0.475f, 0f)))
                {
                    pm.Box(_darkMetal, new Vector3(0.03f, 0.82f, 0.82f));
                }

                using (pm.At(new Vector3(0f, 0.955f, 0f)))
                {
                    pm.Box(_hazard, new Vector3(1.5f, 0.012f, 0.14f));
                }
            }
        }

        /// <summary>Supply depot (4.0 x 2.8): two cargo containers, energy cell crates, a storage rack, a charging
        /// station with a hover cart plugged in, a light pole and a warning sign inside a painted hazard border.</summary>
        private static void BuildSupplyDepot(StringBuilder report)
        {
            Model m = Begin("PF_BaseHQ_Out_SupplyDepot");
            Transform root = m.Root.transform;
            Part(m, Group(root, "Body"), "Depot", pm =>
            {
                Container(pm, new Vector3(-0.95f, 0f, -0.78f), 0f, _purple, _purplePanel);
                Container(pm, new Vector3(1.05f, 0f, -0.78f), 0f, _titanium, _metalPanel);
                Container(pm, new Vector3(-0.85f, 0.95f, -0.8f), 4f, _metal, _metalPanel);

                Crate(pm, new Vector3(-1.5f, 0f, 0.55f), 8f, 0.46f, _darkMetal, _metalPanel);
                Crate(pm, new Vector3(-0.98f, 0f, 0.62f), -6f, 0.46f, _darkMetal, _metalPanel);
                Crate(pm, new Vector3(-1.24f, 0.46f, 0.58f), 20f, 0.4f, _purple, _purplePanel);

                // Storage rack.
                using (pm.At(new Vector3(1.55f, 0f, 0.62f)))
                {
                    foreach (float x in new[] { -0.36f, 0.36f })
                    {
                        using (pm.At(new Vector3(x, 0f, 0f)))
                        {
                            pm.BevelBlock(_titanium, new Vector3(0.06f, 1.2f, 0.5f), 0.015f);
                        }
                    }

                    foreach (float y in new[] { 0.1f, 0.55f, 1.0f })
                    {
                        using (pm.At(new Vector3(0f, y, 0f)))
                        {
                            pm.Box(_darkMetal, new Vector3(0.78f, 0.04f, 0.5f));
                        }

                        Crate(pm, new Vector3(-0.15f, y + 0.02f, 0f), y * 30f, 0.3f, _metal, _metalPanel);
                        Crate(pm, new Vector3(0.2f, y + 0.02f, 0.02f), -y * 20f, 0.26f, _purple, _purplePanel);
                    }
                }

                // Charging station + hover cart.
                using (pm.At(new Vector3(0.1f, 0f, 0.8f)))
                {
                    pm.BevelBlock(_white, new Vector3(0.42f, 1.0f, 0.3f), 0.04f);
                    using (pm.At(new Vector3(0f, 1.0f, 0f)))
                    {
                        pm.BevelBox(_purple, new Vector3(0.5f, 0.1f, 0.38f), 0.02f);
                    }
                }

                pm.Tube(_rubber, ProcMesh.Bezier(new Vector3(0.3f, 0.45f, 0.82f), new Vector3(0.55f, 0.2f, 0.9f), new Vector3(0.62f, 0.25f, 1.05f), new Vector3(0.72f, 0.36f, 1.1f), 8), 0.035f, 5);
                using (pm.At(new Vector3(0.95f, 0.18f, 1.12f)))
                {
                    pm.BevelBlock(_white, new Vector3(0.82f, 0.22f, 0.52f), 0.05f);
                    Crate(pm, new Vector3(-0.18f, 0.22f, 0f), 6f, 0.32f, _purple, _purplePanel);
                    Crate(pm, new Vector3(0.2f, 0.22f, 0.02f), -10f, 0.28f, _metal, _metalPanel);
                }

                // Light pole + warning sign.
                using (pm.At(new Vector3(1.85f, 0f, -1.3f)))
                {
                    pm.NGon(_darkMetal, 0.14f, 0.06f, 6, 0.01f, 0f);
                    pm.Cylinder(_titanium, 0.045f, 0.035f, 2.3f, 8);
                    pm.Tube(_titanium, new[] { new Vector3(0f, 2.25f, 0f), new Vector3(-0.35f, 2.35f, 0.15f) }, 0.025f, 5, false);
                }

                using (pm.At(new Vector3(-1.85f, 0f, 1.2f)))
                {
                    pm.Cylinder(_darkMetal, 0.03f, 0.03f, 0.75f, 6);
                    using (pm.At(new Vector3(0f, 0.85f, 0f)))
                    {
                        pm.Box(_hazard, new Vector3(0.5f, 0.34f, 0.03f));
                    }
                }

                // Painted hazard border.
                foreach (float z in new[] { -1.38f, 1.38f })
                {
                    using (pm.At(new Vector3(0f, 0.012f, z)))
                    {
                        pm.Box(_hazard, new Vector3(4.0f, 0.01f, 0.1f));
                    }
                }

                foreach (float x in new[] { -1.98f, 1.98f })
                {
                    using (pm.At(new Vector3(x, 0.012f, 0f)))
                    {
                        pm.Box(_hazard, new Vector3(0.1f, 0.01f, 2.8f));
                    }
                }
            });
            Part(m, Group(root, "Glow"), "Lights", pm =>
            {
                foreach (Vector3 p in new[] { new Vector3(-1.5f, 0.24f, 0.55f), new Vector3(-0.98f, 0.24f, 0.62f), new Vector3(-1.24f, 0.66f, 0.58f) })
                {
                    using (pm.At(p))
                    {
                        pm.Box(_energyCyan, new Vector3(0.48f, 0.04f, 0.48f));
                    }
                }

                using (pm.At(new Vector3(0.1f, 0.72f, 0.96f)))
                {
                    pm.PanelQuad(_screen, 0.32f, 0.26f);
                }

                using (pm.At(new Vector3(0.95f, 0.15f, 1.12f)))
                {
                    pm.Box(_engineGlow, new Vector3(0.7f, 0.03f, 0.42f));
                }

                using (pm.At(new Vector3(1.85f - 0.35f, 2.3f, -1.3f + 0.15f)))
                {
                    pm.Sphere(_beacon, 0.09f, 10, 6);
                }
            }, castShadows: false);
            SaveOutpost(m, "SupplyDepot", report);
        }

        /// <summary>Cargo stack (2.4 x 2.2): containers two high, crates and a light pole.</summary>
        private static void BuildCargoStack(StringBuilder report)
        {
            Model m = Begin("PF_BaseHQ_Out_CargoStack");
            Transform root = m.Root.transform;
            Part(m, Group(root, "Body"), "Stack", pm =>
            {
                Container(pm, new Vector3(0f, 0f, -0.5f), 90f, _titanium, _metalPanel);
                Container(pm, new Vector3(0.0f, 0.95f, -0.5f), 92f, _purple, _purplePanel);
                Container(pm, new Vector3(0f, 0f, 0.55f), 90f, _metal, _metalPanel);
                Crate(pm, new Vector3(0.82f, 0f, 0.6f), 15f, 0.48f, _darkMetal, _metalPanel);
                Crate(pm, new Vector3(0.85f, 0.48f, 0.62f), -10f, 0.36f, _purple, _purplePanel);
                Crate(pm, new Vector3(-0.8f, 0f, 0.2f), -12f, 0.5f, _purple, _purplePanel);
                using (pm.At(new Vector3(-0.95f, 0f, -1.0f)))
                {
                    pm.NGon(_darkMetal, 0.14f, 0.06f, 6, 0.01f, 0f);
                    pm.Cylinder(_titanium, 0.045f, 0.035f, 2.3f, 8);
                }
            });
            Part(m, Group(root, "Glow"), "Lights", pm =>
            {
                using (pm.At(new Vector3(-0.95f, 2.36f, -1.0f)))
                {
                    pm.Sphere(_beacon, 0.09f, 10, 6);
                }

                using (pm.At(new Vector3(0.82f, 0.25f, 0.6f)))
                {
                    pm.Box(_energyCyan, new Vector3(0.5f, 0.04f, 0.5f));
                }
            }, castShadows: false);
            SaveOutpost(m, "CargoStack", report);
        }

        /// <summary>Research kit (2.2 x 1.0): holographic workstation, two bio-sample tanks and a small generator.</summary>
        private static void BuildResearchKit(StringBuilder report)
        {
            Model m = Begin("PF_BaseHQ_Out_ResearchKit");
            Transform root = m.Root.transform;
            Part(m, Group(root, "Body"), "Kit", pm =>
            {
                using (pm.At(new Vector3(0f, 0f, 0f)))
                {
                    pm.BevelBlock(_white, new Vector3(1.1f, 0.72f, 0.5f), 0.04f);
                    using (pm.At(new Vector3(0f, 0.72f, 0f)))
                    {
                        pm.BevelBox(_purple, new Vector3(1.18f, 0.05f, 0.58f), 0.02f);
                    }

                    using (pm.At(new Vector3(0f, 0.75f, -0.18f)))
                    {
                        pm.Box(_darkMetal, new Vector3(0.9f, 0.62f, 0.05f));
                    }
                }

                foreach (float x in new[] { -0.85f, 0.85f })
                {
                    using (pm.At(new Vector3(x, 0f, 0.05f)))
                    {
                        pm.Cylinder(_darkMetal, 0.2f, 0.2f, 0.1f, 12);
                        using (pm.At(new Vector3(0f, 0.1f, 0f)))
                        {
                            pm.Cylinder(_water, 0.16f, 0.16f, 0.62f, 12);
                            using (pm.At(new Vector3(0f, 0.22f, 0f)))
                            {
                                pm.Crystal(x < 0f ? _purple : _gold, 0.06f, 0.16f, 0.05f, 5, x);
                            }
                        }

                        using (pm.At(new Vector3(0f, 0.72f, 0f)))
                        {
                            pm.Cylinder(_metal, 0.19f, 0.17f, 0.07f, 12);
                        }
                    }
                }
            });
            Part(m, Group(root, "Glow"), "Screens", pm =>
            {
                using (pm.At(new Vector3(0f, 1.06f, -0.145f)))
                {
                    pm.PanelQuad(_hologram, 0.84f, 0.54f, doubleSided: true);
                }

                foreach (float x in new[] { -0.85f, 0.85f })
                {
                    using (pm.At(new Vector3(x, 0.1f, 0.05f)))
                    {
                        pm.Torus(_energyCyan, 0.18f, 0.015f, 16, 4);
                    }
                }
            }, castShadows: false);
            SaveOutpost(m, "ResearchKit", report);
        }

        // ------------------------------------------------------------------ square complex dressing

        /// <summary>Armory (3.0 x 2.4): low armoured bunker with a sloped purple roof, blast door, a tilted missile
        /// rack, weapon crates and a warning beacon. Decoration only.</summary>
        private static void BuildArmory(StringBuilder report)
        {
            Model m = Begin("PF_BaseHQ_Out_Armory");
            Transform root = m.Root.transform;
            Part(m, Group(root, "Body"), "Bunker", pm =>
            {
                Plinth(pm, 3.0f, 2.4f, 0.18f);
                PanelBlock(pm, new Vector3(-0.35f, 0.18f, -0.15f), new Vector3(1.9f, 0.95f, 1.7f), _darkMetal, _metalPanel);
                using (pm.At(new Vector3(-0.35f, 1.18f, -0.15f), new Vector3(0f, 0f, -8f)))
                {
                    pm.BevelBox(_purple, new Vector3(2.05f, 0.1f, 1.85f), 0.03f);
                }

                using (pm.At(new Vector3(-0.35f, 0.18f, 0.72f)))
                {
                    pm.BevelBlock(_titanium, new Vector3(0.8f, 0.78f, 0.06f), 0.02f);
                }

                using (pm.At(new Vector3(-0.35f, 0.2f, 0.78f)))
                {
                    pm.Box(_hazard, new Vector3(0.84f, 0.08f, 0.02f));
                }

                // Missile rack on the outer side.
                using (pm.At(new Vector3(1.0f, 0.18f, -0.2f)))
                {
                    pm.BevelBlock(_darkMetal, new Vector3(0.7f, 0.3f, 1.2f), 0.03f);
                    for (int i = 0; i < 3; i++)
                    {
                        using (pm.At(new Vector3(0f, 0.32f, -0.4f + 0.4f * i), new Vector3(-50f, 90f, 0f)))
                        {
                            pm.Cylinder(_white, 0.08f, 0.08f, 0.62f, 8);
                            using (pm.At(new Vector3(0f, 0.62f, 0f)))
                            {
                                pm.Cylinder(_gold, 0.08f, 0f, 0.16f, 8);
                            }
                        }
                    }
                }

                Crate(pm, new Vector3(1.05f, 0.18f, 0.8f), 12f, 0.42f, _purple, _purplePanel);
                Crate(pm, new Vector3(0.6f, 0.18f, 0.88f), -8f, 0.36f, _darkMetal, _metalPanel);
                using (pm.At(new Vector3(-1.1f, 1.15f, -0.6f)))
                {
                    pm.Cylinder(_titanium, 0.03f, 0.025f, 0.55f, 6);
                }
            });
            Part(m, Group(root, "Glow"), "Lights", pm =>
            {
                using (pm.At(new Vector3(-0.35f, 0.62f, 0.76f)))
                {
                    pm.Box(_energyCyan, new Vector3(0.04f, 0.6f, 0.02f));
                }

                using (pm.At(new Vector3(-0.35f, 1.0f, 0.715f)))
                {
                    pm.Box(_window, new Vector3(1.5f, 0.06f, 0.02f));
                }

                using (pm.At(new Vector3(-1.1f, 1.75f, -0.6f)))
                {
                    pm.Sphere(_energyMagenta, 0.07f, 10, 6);
                }

                Beacon(pm, new Vector3(1.0f, 0.55f, 0.42f), 0.04f);
            }, castShadows: false);
            SaveOutpost(m, "Armory", report);
        }

        /// <summary>Raised sci-fi planter (1.2 x 0.6) with alien shrubs and a cyan rim.</summary>
        private static void BuildPlanter(StringBuilder report)
        {
            Model m = Begin("PF_BaseHQ_Out_Planter");
            Transform root = m.Root.transform;
            Part(m, Group(root, "Body"), "Box", pm =>
            {
                pm.Extrude(_titanium, ProcMesh.RoundedRect(1.2f, 0.6f, 0.12f), 0.32f, 0.02f);
                using (pm.At(new Vector3(0f, 0.321f, 0f)))
                {
                    pm.PlanarPolygon(_rubber, ProcMesh.RoundedRect(1.08f, 0.48f, 0.08f), p => p);
                }

                for (int i = 0; i < 3; i++)
                {
                    using (pm.At(new Vector3(-0.36f + 0.36f * i, 0.32f, 0f), new Vector3(0f, i * 40f, 0f)))
                    {
                        pm.Crystal(_plant, 0.13f + 0.03f * (i % 2), 0.36f + 0.1f * (i % 2), 0f, 5, i * 0.5f);
                        using (pm.At(new Vector3(0.08f, 0f, 0.05f)))
                        {
                            pm.Crystal(_plant, 0.08f, 0.24f, 0f, 5, 1f);
                        }
                    }
                }
            });
            Part(m, Group(root, "Glow"), "Rim", pm =>
            {
                using (pm.At(new Vector3(0f, 0.2f, 0.305f)))
                {
                    pm.Box(_energyCyan, new Vector3(1.0f, 0.03f, 0.02f));
                }
            }, castShadows: false);
            SaveOutpost(m, "Planter", report);
        }

        /// <summary>Base light pole (2.5 m): titanium mast, purple arm, cyan lamp head.</summary>
        private static void BuildLightPole(StringBuilder report)
        {
            Model m = Begin("PF_BaseHQ_Out_LightPole");
            Transform root = m.Root.transform;
            Part(m, Group(root, "Body"), "Pole", pm =>
            {
                pm.NGon(_darkMetal, 0.15f, 0.07f, 6, 0.01f, 0f);
                pm.Cylinder(_titanium, 0.05f, 0.04f, 2.45f, 8);
                pm.Tube(_purple, new[] { new Vector3(0f, 2.35f, 0f), new Vector3(0f, 2.48f, 0.38f) }, 0.03f, 5, false);
                using (pm.At(new Vector3(0f, 2.45f, 0.42f)))
                {
                    pm.BevelBox(_darkMetal, new Vector3(0.18f, 0.06f, 0.26f), 0.015f);
                }
            });
            Part(m, Group(root, "Glow"), "Lamp", pm =>
            {
                using (pm.At(new Vector3(0f, 2.41f, 0.42f)))
                {
                    pm.Box(_energyCyan, new Vector3(0.14f, 0.025f, 0.22f));
                }

                using (pm.At(new Vector3(0f, 1.2f, 0.045f)))
                {
                    pm.Box(_energyCyan, new Vector3(0.025f, 0.8f, 0.02f));
                }
            }, castShadows: false);
            SaveOutpost(m, "LightPole", report);
        }

        /// <summary>Sci-fi direction sign (1.1 m): post pair, dark board with a hazard band and a holo read-out.</summary>
        private static void BuildSignBoard(StringBuilder report)
        {
            Model m = Begin("PF_BaseHQ_Out_SignBoard");
            Transform root = m.Root.transform;
            Part(m, Group(root, "Body"), "Board", pm =>
            {
                foreach (float x in new[] { -0.4f, 0.4f })
                {
                    using (pm.At(new Vector3(x, 0f, 0f)))
                    {
                        pm.Cylinder(_titanium, 0.035f, 0.035f, 1.05f, 6);
                    }
                }

                using (pm.At(new Vector3(0f, 0.62f, 0f)))
                {
                    pm.BevelBlock(_darkMetal, new Vector3(1.0f, 0.46f, 0.06f), 0.02f);
                }

                using (pm.At(new Vector3(0f, 0.66f, 0.035f)))
                {
                    pm.Box(_hazard, new Vector3(0.96f, 0.07f, 0.01f));
                }
            });
            Part(m, Group(root, "Glow"), "Holo", pm =>
            {
                using (pm.At(new Vector3(0f, 0.9f, 0.036f)))
                {
                    pm.PanelQuad(_hologram, 0.86f, 0.26f);
                }
            }, castShadows: false);
            SaveOutpost(m, "SignBoard", report);
        }

        // ------------------------------------------------------------------ outpost crew

        /// <summary>One prefab per crew role (alien + routine). Shuttle routes are set per placement by the integrator
        /// (their stations live in the prefab root's local space). All decoration: no collider, never targeted.</summary>
        private static void BuildOutpostCrew(StringBuilder report)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(CrewControllerPath);
            if (controller == null)
            {
                report.AppendLine("  Outpost crew: crew controller missing - run 46 first.");
                return;
            }

            (string role, int alien, string state, BaseHeadquartersWorker.Routine routine, float speed)[] crew =
            {
                ("Soldier", 5, "Idle", BaseHeadquartersWorker.Routine.LookAround, 0.95f),
                ("Patrol", 5, "Idle", BaseHeadquartersWorker.Routine.Shuttle, 1f),
                ("Engineer", 1, "Work", BaseHeadquartersWorker.Routine.Shuttle, 0.95f),
                ("Scientist", 3, "Work", BaseHeadquartersWorker.Routine.Work, 1.02f),
                ("Logistics", 2, "Work", BaseHeadquartersWorker.Routine.Work, 0.9f),
            };

            foreach (var c in crew)
            {
                Model m = Begin("PF_BaseHQ_Out_Crew_" + c.role);
                Transform group = Group(m.Root.transform, "Crew");
                BuildCrewMember(m, group, new CrewSpec
                {
                    Role = c.role, Alien = c.alien, State = c.state, Routine = c.routine, Speed = c.speed, Offset = 0.37f,
                    Position = Vector3.zero, Yaw = 0f, PositionB = new Vector3(0f, 0f, 2f), YawB = 180f,
                }, controller, report);
                SaveOutpost(m, "Crew_" + c.role, report);
            }
        }
    }
}
