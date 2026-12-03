using System.Collections.Generic;
using System.Linq;
using AlienDefense.Environment;
using AlienDefense.EditorTools.TowerModels;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using static AlienDefense.EditorTools.Campaign.CampaignAssets;

namespace AlienDefense.EditorTools.Campaign
{
    /// <summary>Level 05 visual overhaul (2026-11-19, "ABYSSAL NEXUS - the living alien ocean city"):
    ///  - Transit corridors: aqua kerb light + violet dashes + soft centre pulse strips, pearl lane posts, glass
    ///    conduits on straight stretches, transit gates near the spawns (the ground itself is the pearl hex layer).
    ///  - Landmarks: one giant per district inside the play area (scaled to fit the lane gaps, <= 10 m tall so it never
    ///    hides a lane) plus a full-size copy on the outer ridge; the Abyssal Rift Gate behind lane E's spawn.
    ///  - Atmosphere: sea-floor caustics overlay, sun shafts, plankton / marine-snow zones, current streaks, bubbles
    ///    from vents / stations / reactor / rifts / subs.
    ///  - Marine life: habitat tables per district (schools, hoverers, crawlers, bottom dwellers) on validated loops
    ///    that avoid buildings, plus giants circling outside the play area and an intro manta fly-by.
    ///  - City traffic: submarines (with bubble trails), research subs, jellyfish pods, maintenance drones.
    ///  - PostBase: an oxygen / pylon / sub-dock skin round the shared UFO Base HQ complex (the shared prefab is untouched).
    ///  - Quality tiers (UnderwaterAmbienceQuality): Low / Medium / High density from the player's graphics setting.</summary>
    public sealed partial class Level05Recipe
    {
        private readonly List<GameObject> _tierMedium = new List<GameObject>();
        private readonly List<GameObject> _tierHigh = new List<GameObject>();
        private readonly List<ParticleSystem> _tierParticles = new List<ParticleSystem>();
        private readonly List<Bounds> _obstacles = new List<Bounds>();
        private readonly HashSet<string> _species = new HashSet<string>();
        private int _creatures;

        private void ResetOcean()
        {
            _tierMedium.Clear();
            _tierHigh.Clear();
            _tierParticles.Clear();
            _obstacles.Clear();
            _species.Clear();
            _creatures = 0;
        }

        // ------------------------------------------------------------------ ancient stone pathways

        /// <summary>THE LOST ATLANTIS roads (2026-11-20): the lane surface is the terrain's marble flagstone layer inside
        /// a dark stone border; this adds the built edge - a raised weathered kerb with a light coping on both sides -
        /// carved stone bollards with a small gold glyph, stone arches over each lane, low garden walls on straight
        /// stretches and a pair of guardian statues at every lane entrance. No glow strips, no paint, no colliders;
        /// the path data is untouched.</summary>
        private void StonePathways(CampaignContext ctx)
        {
            Material border = Level05Atmosphere.Sea("A_RoadKerb", Hex(0x55686A), 0.15f);
            Material coping = Level05Atmosphere.Sea("A_RoadCoping", Hex(0xB9B095), 0.2f);
            Transform group = ctx.Group("Roads/StoneKerbs");
            int bollards = 0, arches = 0, walls = 0, guardians = 0;
            for (int l = 0; l < 5; l++)
            {
                // Kerb lines are cut wherever they would cross another lane's road surface (2026-11-20: where the five
                // lanes merge the old continuous kerbs ran straight across the neighbouring roads); each side becomes
                // runs of points that only follow open sea floor, so the merge reads as clean stone islands.
                var pm = new ProcMesh();
                List<Vector2> line = DenseRoutes[l];
                foreach (float side in new[] { 1f, -1f })
                {
                    var run = new List<Vector3>();
                    for (int i = 0; i < line.Count; i++)
                    {
                        Vector2 a = line[Mathf.Max(i - 1, 0)], b = line[Mathf.Min(i + 1, line.Count - 1)];
                        Vector2 t = (b - a).normalized;
                        Vector2 kerbPoint = line[i] + new Vector2(-t.y, t.x) * side * 2.42f;
                        bool open = Vector2.Distance(line[i], BaseTarget) > 14f;
                        for (int o = 0; o < 5 && open; o++)
                        {
                            if (o != l && CampaignLevelBuilder.DistanceToPolyline(kerbPoint, DenseRoutes[o]) < RoadWidth * 0.5f + 0.25f)
                            {
                                open = false;
                            }
                        }

                        if (open)
                        {
                            run.Add(new Vector3(kerbPoint.x, ctx.Ground(kerbPoint), kerbPoint.y));
                        }

                        if ((!open || i == line.Count - 1) && run.Count > 0)
                        {
                            if (run.Count >= 3)
                            {
                                pm.Strip(border, run, 0.42f, 0f, 0.16f);
                                pm.Strip(coping, run.Select(q => q + Vector3.up * 0.16f).ToList(), 0.3f, 0f, 0.03f);
                            }

                            run.Clear();
                        }
                    }
                }
                Mesh mesh = SaveMesh(SeaKit.Kit, "L05_StoneKerb_" + l, pm.ToMesh("SM_L05_StoneKerb_" + l));
                var go = new GameObject("StoneKerb_" + LaneNames[l]);
                go.transform.SetParent(group, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = pm.Materials;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);

                float length = ctx.RouteLength(l);
                // carved bollards just outside the kerb, alternating sides every 9 m
                int k = 0;
                for (float s = 6f; s < length - 24f; s += 9f, k++)
                {
                    var (p, t, left) = ctx.AlongRoute(l, s);
                    Vector2 c = p + left * (k % 2 == 0 ? 1f : -1f) * 3.0f;
                    if (ctx.NodeDistance(c) < 3f || ctx.RoadDistance(c) < 2.9f || !ctx.IsFree(c, 0.3f))
                    {
                        continue;
                    }

                    ctx.Place(S("Anc_Bollard"), c, CampaignContext.YawFacing(-left * (k % 2 == 0 ? 1f : -1f)), "Roads/Bollards", 0.32f);
                    bollards++;
                }

                // low garden walls along straight stretches
                k = 0;
                for (float s = 20f; s < length - 28f; s += 26f, k++)
                {
                    var (p, t, left) = ctx.AlongRoute(l, s);
                    Vector2 ta = ctx.AlongRoute(l, s - 2.5f).tangent, tb = ctx.AlongRoute(l, s + 2.5f).tangent;
                    if (Vector2.Dot(ta, tb) < 0.985f)
                    {
                        continue;
                    }

                    Vector2 c = p + left * (k % 2 == 0 ? 1f : -1f) * 3.7f;
                    bool clear = new[] { c, c - t * 1.7f, c + t * 1.7f }.All(q => ctx.RoadDistance(q) >= 3.2f && ctx.NodeDistance(q) >= 3.4f && ctx.IsFree(q, 0.45f) && ctx.InsidePlay(q, 1f));
                    if (!clear)
                    {
                        continue;
                    }

                    ctx.Place(S("Anc_LowWall"), c, CampaignContext.YawFacing(t) + 90f, "Roads/Walls");
                    foreach (Vector2 q in new[] { c, c - t * 1.2f, c + t * 1.2f })
                    {
                        ctx.Reserve(q, 0.55f);
                    }

                    walls++;
                }

                // stone arches: one over each lane shortly after its spawn, one at its middle if there is room
                foreach (float s in new[] { 16f, length * 0.5f })
                {
                    var (p, t, left) = ctx.AlongRoute(l, s);
                    Vector2 ta = ctx.AlongRoute(l, s - 3f).tangent, tb = ctx.AlongRoute(l, s + 3f).tangent;
                    Vector2 a = p + left * 4.0f, b = p - left * 4.0f;
                    if (Vector2.Dot(ta, tb) < 0.97f || new[] { a, b }.Any(q => ctx.NodeDistance(q) < 2.6f || ctx.RoadDistance(q) < 2.9f || !ctx.IsFree(q, 0.7f)))
                    {
                        continue;
                    }

                    ctx.Place(S("Anc_RoadArch"), p, CampaignContext.YawFacing(t), "Roads/Arches", 0f, 0.5f);
                    ctx.Reserve(a, 0.75f);
                    ctx.Reserve(b, 0.75f);
                    arches++;
                }

                // guardian statues flanking the lane entrance
                {
                    var (p, t, left) = ctx.AlongRoute(l, 9f);
                    foreach (float side in new[] { -1f, 1f })
                    {
                        Vector2 c = p + left * side * 4.7f;
                        if (ctx.RoadDistance(c) >= 3.6f && ctx.NodeDistance(c) >= 3f && ctx.IsFree(c, 1.0f) && ctx.InsideTerrain(c, 2f))
                        {
                            ctx.Place(S("Anc_StatueGuardian"), c, CampaignContext.YawFacing(p - c), "Roads/Guardians", 1.0f, 0f, 0.55f);
                            guardians++;
                        }
                    }
                }
            }

            ctx.Report.Add("Ancient stone pathways: marble flagstones in a dark stone border (terrain), raised kerbs with a light coping, "
                + bollards + " carved bollards, " + walls + " low garden walls, " + arches + " stone arches, " + guardians + " lane guardian statues.");
        }

        // ------------------------------------------------------------------ landmarks

        private static readonly (District district, int lane, string key, float maxHeight)[] DistrictLandmarks =
        {
            (District.Coral, LaneA, "Lm_Colosseum", 7.5f), // the Sunken Colosseum in the widest gap left after the villages (2026-11-20)
        };

        /// <summary>One giant per district in its widest lane gap (scaled to the gap, at most maxHeight tall), plus a
        /// full-size twin on the outer ridge behind the district and the Rift Gate behind lane E's spawn.</summary>
        private void GrandLandmarks(CampaignContext ctx)
        {
            var report = new List<string>();
            foreach (var (district, lane, key, maxHeight) in DistrictLandmarks)
            {
                GameObject prefab = S(key);
                if (prefab == null)
                {
                    report.Add(key + " missing");
                    continue;
                }

                float r = Footprint(prefab), h = Mathf.Max(1f, HeightOf(prefab));
                Vector2 heart = ctx.AlongRoute(lane, ctx.RouteLength(lane) * 0.45f).point;
                Vector2 best = Vector2.zero;
                float bestScale = 0f, bestScore = float.MinValue;
                Rect play = PlayBounds;
                for (float x = play.xMin + 8f; x < play.xMax - 8f; x += 2f)
                {
                    for (float z = play.yMin + 8f; z < play.yMax - 8f; z += 2f)
                    {
                        var c = new Vector2(x, z);
                        if (DistrictAt(c, out float laneDistance) != district || Vector2.Distance(c, BaseTarget) < 32f + r)
                        {
                            continue;
                        }

                        float scale = Mathf.Min(1f, maxHeight / h, (laneDistance - 3.2f) / r, (ctx.NodeDistance(c) - 2.5f) / r);
                        if (scale < 0.5f || !ctx.IsFree(c, r * scale) || !ctx.InsidePlay(c, r * scale + 1f))
                        {
                            continue;
                        }

                        // prefer the district's heart (where the player flies) over the empty map corners
                        float score = scale * 10f + laneDistance * 0.05f - Vector2.Distance(c, heart) * 0.09f;
                        if (score > bestScore)
                        {
                            bestScore = score;
                            bestScale = scale;
                            best = c;
                        }
                    }
                }

                if (bestScale > 0f)
                {
                    float yaw = CampaignContext.YawFacing(NearestLanePoint(best) - best);
                    GameObject go = ctx.Place(prefab, best, Mathf.Round(yaw / 15f) * 15f, "Districts/" + district + "/Landmark", r * bestScale, 0f, bestScale);
                    go.name = "Landmark_" + key;
                    Count(district.ToString());
                    report.Add(key + " at " + best.ToString("F0") + " x" + bestScale.ToString("F2") + " (" + (h * bestScale).ToString("F1") + " m)");
                }
                else
                {
                    report.Add(key + " found no in-play gap");
                }

            }

            // THE ABYSSAL RIFT GATE: behind lane E's spawn, facing the city (the final boss walks lane E)
            {
                var (spawn, tangent, _) = ctx.AlongRoute(LaneE, 0f);
                Vector2 gate = spawn - tangent * 14f;
                if (!ctx.InsideTerrain(gate, 9f))
                {
                    gate = spawn - tangent * 9f;
                }

                ctx.Place(S("Lm_RiftGate"), gate, CampaignContext.YawFacing(tangent), "Districts/Abyssal/Landmark", 6f, -0.6f, 1.15f).name = "Landmark_AbyssalRiftGate";
                report.Add("Lm_RiftGate behind lane E's spawn at " + gate.ToString("F0"));
            }

            ctx.Report.Add("Landmarks: " + string.Join("; ", report) + ".");
        }

        private Vector2 OutwardFromPlay(Vector2 p)
        {
            Rect b = PlayBounds;
            float dl = p.x - b.xMin, dr = b.xMax - p.x, db = p.y - b.yMin, dt = b.yMax - p.y;
            float m = Mathf.Min(Mathf.Min(dl, dr), Mathf.Min(db, dt));
            return m == dl ? Vector2.left : m == dr ? Vector2.right : m == db ? Vector2.down : Vector2.up;
        }

        private Vector2 EdgePoint(Vector2 p, Vector2 outward)
        {
            Rect b = PlayBounds;
            if (outward.x < 0f) return new Vector2(b.xMin, p.y);
            if (outward.x > 0f) return new Vector2(b.xMax, p.y);
            if (outward.y < 0f) return new Vector2(p.x, b.yMin);
            return new Vector2(p.x, b.yMax);
        }

        // ------------------------------------------------------------------ atmosphere

        private void Atmosphere(CampaignContext ctx)
        {
            Transform root = ctx.Group("Atmosphere");

            // 1. sea-floor caustics: a subdivided quad over the flat play-area floor (+6 m), additive, depth tested
            {
                Rect area = new Rect(PlayBounds.xMin - 6f, PlayBounds.yMin - 6f, PlayBounds.width + 12f, PlayBounds.height + 12f);
                const int n = 24;
                var vertices = new List<Vector3>();
                var triangles = new List<int>();
                for (int iz = 0; iz <= n; iz++)
                {
                    for (int ix = 0; ix <= n; ix++)
                    {
                        vertices.Add(new Vector3(area.xMin + area.width * ix / n, GroundY + 0.035f, area.yMin + area.height * iz / n));
                    }
                }

                for (int iz = 0; iz < n; iz++)
                {
                    for (int ix = 0; ix < n; ix++)
                    {
                        int a = iz * (n + 1) + ix;
                        triangles.AddRange(new[] { a, a + n + 1, a + 1, a + 1, a + n + 1, a + n + 2 });
                    }
                }

                var mesh = new Mesh { name = "SM_L05_CausticsFloor" };
                mesh.SetVertices(vertices);
                mesh.SetNormals(Enumerable.Repeat(Vector3.up, vertices.Count).ToList());
                mesh.SetUVs(0, vertices.Select(v => new Vector2(v.x, v.z)).ToList());
                mesh.SetTriangles(triangles, 0);
                var go = new GameObject("CausticsFloor");
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(SeaKit.Kit, "L05_CausticsFloor", mesh);
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = Level05Atmosphere.CausticsOverlay();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                _tierMedium.Add(go);
            }

            // 2. sun shafts leaning from the sun, in open water over the city and bigger ones over the ridges
            Transform shafts = ctx.Group("Atmosphere/SunShafts");
            {
                Mesh quad = Level05Atmosphere.ShaftMesh();
                Material[] materials =
                {
                    Level05Atmosphere.LightShaft("Aqua", new Color(0.62f, 1f, 0.94f, 0.3f)),
                    Level05Atmosphere.LightShaft("Gold", new Color(1f, 0.92f, 0.72f, 0.22f)),
                    Level05Atmosphere.LightShaft("Blue", new Color(0.66f, 0.86f, 1f, 0.27f)),
                };
                Vector3 toSun = -(Quaternion.Euler(SunAngles) * Vector3.forward);
                Vector3 axis = Vector3.Slerp(Vector3.up, toSun, 0.45f).normalized;
                int placed = 0;
                for (int i = 0; i < 200 && placed < 18; i++)
                {
                    var p = new Vector2(ctx.Random.Range(PlayBounds.xMin + 6f, PlayBounds.xMax - 6f), ctx.Random.Range(PlayBounds.yMin + 6f, PlayBounds.yMax - 6f));
                    if (Vector2.Distance(p, BaseTarget) < 22f || shafts.Cast<Transform>().Any(s => Vector2.Distance(new Vector2(s.position.x, s.position.z), p) < 16f))
                    {
                        continue;
                    }

                    Shaft(shafts, quad, materials[placed % 3], new Vector3(p.x, GroundY - 0.6f, p.y), axis, ctx.Random.Range(2.6f, 5.2f), ctx.Random.Range(15f, 20f));
                    placed++;
                }

                for (int i = 0; i < 10; i++)
                {
                    float a = i * 36f * Mathf.Deg2Rad;
                    var p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 112f;
                    if (ctx.InsideTerrain(p, 4f))
                    {
                        Shaft(shafts, quad, materials[i % 3], new Vector3(p.x, ctx.Ground(p) - 1f, p.y), axis, ctx.Random.Range(6f, 9f), ctx.Random.Range(24f, 30f));
                    }
                }

                _tierMedium.Add(shafts.gameObject);
                ctx.Report.Add("Sun shafts: " + shafts.childCount + " (camera-facing additive ribbons, Medium+).");
            }

            // 3. plankton / marine snow / bioluminescent motes: 3 x 3 zones over the play area
            {
                GameObject plankton = Level05Atmosphere.PlanktonPrefab();
                for (int i = 0; i < 3; i++)
                {
                    for (int j = 0; j < 3; j++)
                    {
                        var c = new Vector2(PlayBounds.xMin + PlayBounds.width * (i + 0.5f) / 3f, PlayBounds.yMin + PlayBounds.height * (j + 0.5f) / 3f);
                        GameObject go = ctx.Place(plankton, c, 0f, "Atmosphere/Plankton");
                        _tierParticles.Add(go.GetComponent<ParticleSystem>());
                    }
                }
            }

            // 4. current streaks drifting towards +Z (the same current the surge mechanic speeds up)
            {
                GameObject streaks = Level05Atmosphere.CurrentStreakPrefab();
                for (int i = 0; i < 2; i++)
                {
                    for (int j = 0; j < 2; j++)
                    {
                        var c = new Vector2(PlayBounds.xMin + PlayBounds.width * (i + 0.5f) / 2f, PlayBounds.yMin + PlayBounds.height * (j + 0.5f) / 2f);
                        _tierParticles.Add(ctx.Place(streaks, c, 0f, "Atmosphere/Currents").GetComponent<ParticleSystem>());
                    }
                }

                _tierMedium.Add(ctx.Group("Atmosphere/Currents").gameObject);
            }
        }

        private static void Shaft(Transform parent, Mesh quad, Material material, Vector3 position, Vector3 axis, float width, float length)
        {
            var go = new GameObject("SunShaft");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.FromToRotation(Vector3.up, axis));
            go.transform.localScale = new Vector3(width, length, width);
            go.AddComponent<MeshFilter>().sharedMesh = quad;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        // ------------------------------------------------------------------ bubbles

        private void OceanBubbles(CampaignContext ctx)
        {
            GameObject column = Level05Atmosphere.BubblePrefab(Level05Atmosphere.Bubbles.Column);
            GameObject stream = Level05Atmosphere.BubblePrefab(Level05Atmosphere.Bubbles.Stream);
            GameObject burst = Level05Atmosphere.BubblePrefab(Level05Atmosphere.Bubbles.Burst);
            Transform group = ctx.Group("Atmosphere/Bubbles");
            var spots = new List<(GameObject prefab, Vector3 position)>();
            int reef = 0, fissure = 0;
            foreach (Transform t in ctx.Root.GetComponentsInChildren<Transform>(true).ToList())
            {
                string name = t.name;
                float s = t.lossyScale.y;
                if (name.StartsWith("PF_Sea_ThermalVent"))
                {
                    spots.Add((column, t.position + Vector3.up * 0.6f * s));
                }
                else if (name.StartsWith("PF_Sea_GlowFissure") && fissure++ % 2 == 0)
                {
                    spots.Add((burst, t.position + Vector3.up * 0.2f));
                }
                else if (name.StartsWith("PF_Sea_SpawnRift"))
                {
                    spots.Add((burst, t.position + Vector3.up * 0.4f));
                }
                else if (name.StartsWith("PF_Sea_Anc_Fountain") || name.StartsWith("PF_Sea_Anc_Pool"))
                {
                    spots.Add((column, t.position + Vector3.up * 0.6f * s));
                }
                else if (name.StartsWith("Landmark_Lm_Reactor") || name.StartsWith("Giant_Lm_Reactor"))
                {
                    for (int i = 0; i < 4; i++)
                    {
                        float a = (i * 90f + 45f) * Mathf.Deg2Rad;
                        spots.Add((stream, t.TransformPoint(new Vector3(Mathf.Cos(a) * 5f, 7.3f, Mathf.Sin(a) * 5f))));
                    }
                }
                else if (name.StartsWith("PF_Sea_Atl_DrillRig") || name.StartsWith("PF_Sea_Atl_HeatPipes"))
                {
                    spots.Add((stream, t.position + Vector3.up * 0.5f));
                }
                else if (name.StartsWith("PF_Sea_SubFactory") || name.StartsWith("PF_Sea_StorageTanks"))
                {
                    spots.Add((stream, t.position + Vector3.up * (HeightOf(S(name.Substring(7).Split(' ')[0])) * s + 0.2f)));
                }
                else if ((name.StartsWith("PF_Sea_CoralBrain") || name.StartsWith("PF_Sea_CoralTubes")) && reef++ % 5 == 0)
                {
                    spots.Add((column, t.position + Vector3.up * 0.8f));
                }
            }

            int placed = 0;
            foreach (var (prefab, position) in spots.Take(80))
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group);
                go.transform.position = position;
                _tierParticles.Add(go.GetComponent<ParticleSystem>());
                placed++;
            }

            ctx.Report.Add("Bubbles: " + placed + " emitters (columns / streams / bursts from vents, oxygen stations, reactor chimneys, rifts, reef) + sub trails.");
        }

        // ------------------------------------------------------------------ marine life

        private enum Habit
        {
            School,
            Hover,
            Single,
            Bottom,
            Crawler,
        }

        private enum Tier
        {
            Always,
            Medium,
            High,
        }

        private sealed class Habitat
        {
            public string Species;
            public Habit Habit;
            public int Min, Max;
            public float Speed, Beat, Height, Radius, Scale = 1f;
            public Tier Tier;

            public Habitat(string species, Habit habit, int min, int max, float speed, float beat, float height, float radius, Tier tier, float scale = 1f)
            {
                Species = species;
                Habit = habit;
                Min = min;
                Max = max;
                Speed = speed;
                Beat = beat;
                Height = height;
                Radius = radius;
                Tier = tier;
                Scale = scale;
            }
        }

        private static readonly Dictionary<District, Habitat[]> Habitats = new Dictionary<District, Habitat[]>
        {
            {
                District.Coral, new[]
                {
                    new Habitat("Clownfish", Habit.School, 7, 10, 1.9f, 3.2f, 4.0f, 7f, Tier.Always),
                    new Habitat("Butterflyfish", Habit.School, 5, 8, 1.7f, 3.0f, 4.6f, 6f, Tier.Always),
                    new Habitat("SeaTurtle", Habit.Single, 1, 2, 0.9f, 0.45f, 4.4f, 9f, Tier.Always, 1.2f),
                    new Habitat("Seahorse", Habit.Hover, 2, 3, 0.25f, 1.6f, 1.8f, 1.1f, Tier.Always, 1.6f),
                    new Habitat("Crab", Habit.Crawler, 1, 2, 0.5f, 3.2f, 0.02f, 2.6f, Tier.Always, 1.3f),
                    new Habitat("BlueTang", Habit.School, 6, 9, 2.0f, 3.0f, 3.6f, 7f, Tier.Medium),
                    new Habitat("Pufferfish", Habit.Single, 1, 1, 0.6f, 1.6f, 2.6f, 3.5f, Tier.Medium, 1.3f),
                    new Habitat("Octopus", Habit.Crawler, 1, 1, 0.35f, 0.6f, 0.05f, 2.4f, Tier.Medium, 1.4f),
                    new Habitat("Angelfish", Habit.School, 4, 6, 1.4f, 2.4f, 3.2f, 5f, Tier.High),
                    new Habitat("Stingray", Habit.Bottom, 1, 1, 0.8f, 0.6f, 0.5f, 3f, Tier.Always, 1.5f),
                }
            },
            {
                District.Research, new[]
                {
                    new Habitat("CrystalJelly", Habit.Hover, 3, 4, 0.4f, 0.5f, 5.0f, 2.2f, Tier.Always, 1.4f),
                    new Habitat("SpiralFish", Habit.School, 6, 9, 2.1f, 3.4f, 4.2f, 7f, Tier.Always),
                    new Habitat("Nautilus", Habit.Hover, 2, 2, 0.45f, 0.8f, 3.6f, 3f, Tier.Always, 1.5f),
                    new Habitat("PlasmaSeahorse", Habit.Hover, 2, 3, 0.25f, 1.8f, 2.0f, 1.2f, Tier.Medium, 1.6f),
                    new Habitat("Squid", Habit.Single, 2, 2, 1.2f, 1.0f, 3.8f, 6f, Tier.Medium, 1.2f),
                    new Habitat("SeaButterfly", Habit.School, 4, 6, 0.9f, 2.2f, 4.4f, 4f, Tier.Medium, 1.6f),
                }
            },
            {
                District.Neon, new[]
                {
                    new Habitat("SpiralFish", Habit.School, 7, 10, 2.2f, 3.4f, 4.4f, 7f, Tier.Always),
                    new Habitat("Parrotfish", Habit.School, 4, 6, 1.5f, 2.2f, 3.4f, 6f, Tier.Always),
                    new Habitat("Lionfish", Habit.Single, 1, 2, 0.45f, 0.8f, 2.4f, 3f, Tier.Always, 1.4f),
                    new Habitat("SeaButterfly", Habit.School, 4, 6, 0.9f, 2.2f, 4.8f, 4f, Tier.Always, 1.6f),
                    new Habitat("Angelfish", Habit.School, 5, 7, 1.4f, 2.4f, 3.8f, 6f, Tier.Medium),
                    new Habitat("Stingray", Habit.Bottom, 1, 2, 0.9f, 0.6f, 0.5f, 3.2f, Tier.Medium, 1.5f),
                }
            },
            {
                District.Industrial, new[]
                {
                    new Habitat("Lanternfish", Habit.School, 8, 12, 1.6f, 3.6f, 4.0f, 7f, Tier.Always),
                    new Habitat("MorayEel", Habit.Bottom, 1, 1, 0.7f, 0.8f, 0.6f, 3.5f, Tier.Always, 1.3f),
                    new Habitat("Crab", Habit.Crawler, 2, 2, 0.5f, 3.2f, 0.02f, 2.6f, Tier.Always, 1.3f),
                    new Habitat("Octopus", Habit.Crawler, 1, 1, 0.35f, 0.6f, 0.05f, 2.4f, Tier.Medium, 1.4f),
                    new Habitat("Pufferfish", Habit.Single, 1, 1, 0.6f, 1.6f, 2.6f, 3.5f, Tier.Medium, 1.3f),
                    new Habitat("Parrotfish", Habit.School, 4, 5, 1.5f, 2.2f, 3.6f, 6f, Tier.High),
                }
            },
            {
                District.Abyssal, new[]
                {
                    new Habitat("GiantJelly", Habit.Hover, 1, 2, 0.35f, 0.4f, 6.8f, 3f, Tier.Always, 1.2f),
                    new Habitat("Anglerfish", Habit.Single, 1, 2, 0.6f, 1.2f, 2.6f, 4f, Tier.Always, 1.6f),
                    new Habitat("Lanternfish", Habit.School, 8, 12, 1.6f, 3.6f, 4.2f, 7f, Tier.Always),
                    new Habitat("MoonRay", Habit.Single, 1, 2, 1.2f, 0.45f, 5.4f, 8f, Tier.Medium, 1.2f),
                    new Habitat("CrystalJelly", Habit.Hover, 2, 3, 0.4f, 0.5f, 5.2f, 2.2f, Tier.Medium, 1.4f),
                    new Habitat("MorayEel", Habit.Bottom, 1, 1, 0.7f, 0.8f, 0.6f, 3.5f, Tier.Medium, 1.3f),
                }
            },
        };

        private GameObject Fauna(string species) => S("Fauna_" + species);

        /// <summary>World bounds of every placed structure tall enough to matter for a swimmer (buildings, landmarks,
        /// decor, mechanics), collected once before the life is placed.</summary>
        private void CollectObstacles(CampaignContext ctx)
        {
            _obstacles.Clear();
            foreach (string top in new[] { "Districts", "Villages", "Spawn", "Mechanics", "Roads/Arches", "Roads/Walls", "Roads/Guardians", "Skyline" })
            {
                Transform group = ctx.Root.Find(top);
                if (group == null)
                {
                    continue;
                }

                foreach (Renderer r in group.GetComponentsInChildren<Renderer>(true))
                {
                    Bounds b = r.bounds;
                    if (b.max.y - GroundY > 0.6f)
                    {
                        _obstacles.Add(b);
                    }
                }
            }
        }

        private bool Clear(Vector3 p, float pad)
        {
            foreach (Bounds b in _obstacles)
            {
                if (p.x > b.min.x - pad && p.x < b.max.x + pad && p.z > b.min.z - pad && p.z < b.max.z + pad && p.y > b.min.y - pad && p.y < b.max.y + pad)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Highest structure top (world y) whose footprint covers p (XZ, padded); GroundY if none.</summary>
        private float ObstacleTop(Vector3 p, float pad)
        {
            float top = GroundY;
            foreach (Bounds b in _obstacles)
            {
                if (p.x > b.min.x - pad && p.x < b.max.x + pad && p.z > b.min.z - pad && p.z < b.max.z + pad)
                {
                    top = Mathf.Max(top, b.max.y);
                }
            }

            return top;
        }

        /// <summary>Re-samples a closed loop to evenly spaced points (~2.5 m) so MarineSwimmer's Catmull-Rom spline moves
        /// at a steady speed with no speed-ups on long segments or kinks on short ones. Open (one-shot) paths are
        /// returned unchanged.</summary>
        private static Vector3[] SmoothLoop(Vector3[] points, bool open)
        {
            if (open || points.Length < 3)
            {
                return points;
            }

            float perimeter = 0f;
            for (int i = 0; i < points.Length; i++)
            {
                perimeter += Vector3.Distance(points[i], points[(i + 1) % points.Length]);
            }

            int count = Mathf.Clamp(Mathf.RoundToInt(perimeter / 2.5f), 12, 400);
            var result = new Vector3[count];
            float step = perimeter / count, travelled = 0f, target = 0f;
            int seg = 0;
            for (int k = 0; k < count; k++, target += step)
            {
                while (true)
                {
                    Vector3 a = points[seg % points.Length], b = points[(seg + 1) % points.Length];
                    float len = Vector3.Distance(a, b);
                    if (travelled + len >= target || seg >= points.Length * 2)
                    {
                        result[k] = Vector3.Lerp(a, b, len > 1e-5f ? (target - travelled) / len : 0f);
                        break;
                    }

                    travelled += len;
                    seg++;
                }
            }

            return result;
        }

        private static Vector3[] Ellipse(Vector2 c, float rx, float rz, float y, float wave, float rotation, int n = 28)
        {
            var points = new Vector3[n];
            float cr = Mathf.Cos(rotation), sr = Mathf.Sin(rotation);
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                float x = Mathf.Cos(a) * rx, z = Mathf.Sin(a) * rz;
                points[i] = new Vector3(c.x + x * cr - z * sr, y + Mathf.Sin(a * 2f) * wave, c.y + x * sr + z * cr);
            }

            return points;
        }

        private void MarineLife(CampaignContext ctx)
        {
            CollectObstacles(ctx);
            var perDistrict = new Dictionary<District, int>();
            foreach (var pair in Habitats)
            {
                District district = pair.Key;
                foreach (Habitat h in pair.Value)
                {
                    // density: the gameplay view covers ~1 % of the map, so each habitat repeats (Always x3, Medium x2, High x1)
                    int copies = h.Tier == Tier.Always ? 3 : h.Tier == Tier.Medium ? 2 : 1;
                    for (int copy = 0; copy < copies; copy++)
                    {
                        if (PlaceHabitat(ctx, district, h))
                        {
                            perDistrict.TryGetValue(district, out int n);
                            perDistrict[district] = n + 1;
                        }
                    }
                }
            }

            OuterGiants(ctx);
            IntroFlyBy(ctx);
            ctx.Report.Add("Marine life: " + _species.Count + " species (" + string.Join(", ", _species.OrderBy(s => s)) + "), " + _creatures
                + " animals; groups per district " + string.Join(", ", perDistrict.Select(p => p.Key + " " + p.Value)) + ".");
        }

        private bool PlaceHabitat(CampaignContext ctx, District district, Habitat h)
        {
            GameObject prefab = Fauna(h.Species);
            if (prefab == null)
            {
                return false;
            }

            Rect play = PlayBounds;
            bool ground = h.Habit == Habit.Crawler || h.Habit == Habit.Bottom;
            for (int attempt = 0; attempt < 160; attempt++)
            {
                var c = new Vector2(ctx.Random.Range(play.xMin + 8f, play.xMax - 8f), ctx.Random.Range(play.yMin + 8f, play.yMax - 8f));
                if (DistrictAt(c, out float laneDistance) != district || Vector2.Distance(c, BaseTarget) < 26f)
                {
                    continue;
                }

                float radius = h.Radius * ctx.Random.Range(0.8f, 1.15f) * (attempt > 80 ? 0.7f : 1f) * (ground && attempt > 50 ? 0.6f : 1f);
                if (!ground && laneDistance < 4.5f)
                {
                    continue;
                }

                float rx = radius, rz = radius * ctx.Random.Range(0.55f, 0.9f);
                float rotation = ctx.Random.Range(0f, Mathf.PI);
                float floor = ctx.Ground(c);
                float y = floor + h.Height * ctx.Random.Range(0.92f, 1.1f);
                Vector3[] loop = Ellipse(c, rx, rz, y, 0f, rotation);
                if (!loop.All(p => ctx.InsidePlay(new Vector2(p.x, p.z), 2f)))
                {
                    continue;
                }

                bool ok;
                if (ground)
                {
                    // crawlers / bottom dwellers wander between the small props but never into a road, node pad or building
                    ok = loop.All(p =>
                    {
                        var q = new Vector2(p.x, p.z);
                        return ctx.RoadDistance(q) > 3.1f && ctx.NodeDistance(q) > 2.3f && ObstacleTop(p, 0.25f) < floor + (attempt > 50 ? 1.6f : 0.9f);
                    });
                }
                else
                {
                    // swimmers keep their habitat height where the water is open; over a dense block (later attempts)
                    // they rise to swim 1.2 m above the roofs, never higher than 11.5 m (well under the camera)
                    float top = loop.Max(p => ObstacleTop(p, 0.9f));
                    float lifted = Mathf.Max(y, top + 1.2f);
                    ok = lifted - y < 0.01f || (attempt > 50 && lifted - floor <= 11.5f);
                    if (ok)
                    {
                        loop = Ellipse(c, rx, rz, lifted, Mathf.Min(0.5f, h.Height * 0.12f), rotation);
                    }
                }
                if (!ok)
                {
                    continue;
                }

                int count = ctx.Random.Range(h.Min, h.Max + 1);
                // stylised read from the 23 m gameplay camera: reef fish x1.7, everything else x1.15
                float boost = h.Habit == Habit.School ? 1.7f : 1.15f;
                float spread = h.Habit == Habit.School ? 1.1f : h.Habit == Habit.Hover ? radius * 0.5f : 0.4f;
                float spacing = h.Habit == Habit.School ? 0.45f : h.Habit == Habit.Hover ? radius * 1.2f : 3.5f;
                GameObject group = SwimGroup(ctx, "Life/" + district, h.Species + "_" + district, prefab, count, loop, spread, spacing, h.Speed, h.Beat,
                    h.Habit == Habit.Crawler ? 1f : 0.9f, h.Habit == Habit.School ? 0.3f : 0.15f, h.Habit == Habit.Hover ? 0.25f : ground ? 0f : 0.08f,
                    h.Scale * boost * 0.9f, h.Scale * boost * 1.1f, h.Species == "Crab" ? 90f : 0f);
                if (h.Tier == Tier.Medium)
                {
                    _tierMedium.Add(group);
                }
                else if (h.Tier == Tier.High)
                {
                    _tierHigh.Add(group);
                }

                return true;
            }

            return false;
        }

        /// <summary>count members of a prefab driven round loop by one MarineSwimmer (no colliders anywhere).</summary>
        private GameObject SwimGroup(CampaignContext ctx, string parent, string name, GameObject prefab, int count, Vector3[] loop, float spread,
            float spacing, float speed, float beat, float amplitude, float wobble, float bob, float scaleMin, float scaleMax, float heading = 0f,
            bool oneShot = false, float delay = 0f, GameObject trail = null)
        {
            var root = new GameObject(name);
            root.transform.SetParent(ctx.Group(parent), false);
            var members = new Transform[count];
            var offsets = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                go.transform.position = loop[0];
                go.transform.localScale = Vector3.one * ctx.Random.Range(scaleMin, scaleMax);
                foreach (Collider c in go.GetComponentsInChildren<Collider>(true))
                {
                    Object.DestroyImmediate(c);
                }

                if (trail != null)
                {
                    Bounds b = CampaignAssets.Bounds(prefab);
                    var t = (GameObject)PrefabUtility.InstantiatePrefab(trail, go.transform);
                    t.transform.localPosition = new Vector3(0f, b.center.y, b.min.z);
                    t.transform.localRotation = Quaternion.identity;
                    t.transform.localScale = Vector3.one / Mathf.Max(0.1f, go.transform.localScale.x);
                    _tierParticles.Add(t.GetComponent<ParticleSystem>());
                }

                members[i] = go.transform;
                offsets[i] = i == 0 ? Vector3.zero : new Vector3(ctx.Random.Range(-spread, spread), ctx.Random.Range(-spread, spread) * 0.4f, i * spacing + ctx.Random.Range(0f, spacing * 0.5f));
            }

            var swimmer = root.AddComponent<MarineSwimmer>();
            swimmer.Configure(SmoothLoop(loop, oneShot), members, offsets, speed, beat, amplitude, wobble, bob, heading, oneShot, delay);
            // per-species steering: lazy wide turns and banking for the big gliders, quick darting for small fish,
            // no roll for walkers and drifters
            string n = prefab.name;
            if (n.Contains("Manta") || n.Contains("MoonRay") || n.Contains("Stingray"))
            {
                swimmer.ConfigureSteering(1.8f, 45f, 22f);
            }
            else if (n.Contains("Shark") || n.Contains("Hammerhead") || n.Contains("SeaDragon") || n.Contains("Leviathan"))
            {
                swimmer.ConfigureSteering(1.5f, 40f, 15f);
            }
            else if (n.Contains("Turtle"))
            {
                swimmer.ConfigureSteering(1.4f, 35f, 12f);
            }
            else if (n.Contains("Jelly") || n.Contains("Nautilus") || n.Contains("Seahorse"))
            {
                swimmer.ConfigureSteering(1.0f, 25f, 0f);
            }
            else if (n.Contains("Crab") || n.Contains("Octopus") || n.Contains("Moray"))
            {
                swimmer.ConfigureSteering(3f, 80f, 0f);
            }
            else
            {
                swimmer.ConfigureSteering(4.5f, 150f, 10f);
            }
            _species.Add(prefab.name.Replace("PF_Sea_Fauna_", "").Replace("PF_Sea_", ""));
            _creatures += count;
            return root;
        }

        /// <summary>Points round the play area inflated by `inflate` (rounded corners), `height` above the terrain.</summary>
        private List<Vector3> RingPoints(CampaignContext ctx, float inflate, float height)
        {
            Rect b = PlayBounds;
            float corner = 14f;
            Rect r = new Rect(b.xMin - inflate, b.yMin - inflate, b.width + inflate * 2f, b.height + inflate * 2f);
            var outline = new List<Vector2>();
            var centres = new[] { new Vector2(r.xMax - corner, r.yMax - corner), new Vector2(r.xMin + corner, r.yMax - corner),
                new Vector2(r.xMin + corner, r.yMin + corner), new Vector2(r.xMax - corner, r.yMin + corner) };
            for (int c = 0; c < 4; c++)
            {
                for (int k = 0; k <= 6; k++)
                {
                    float a = (c * 90f + k * 15f) * Mathf.Deg2Rad;
                    outline.Add(centres[c] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * corner);
                }
            }

            List<Vector2> dense = Level04Recipe.Dense(outline, 6f);
            dense.RemoveAt(dense.Count - 1);
            return dense.Select((p, i) => new Vector3(p.x, (ctx.InsideTerrain(p, 1f) ? ctx.Ground(p) : GroundY + 10f) + height + Mathf.Sin(i * 0.21f) * 1.2f, p.y)).ToList();
        }

        /// <summary>Depth layer 4: big animals circling the city outside the play area (never between the camera and the
        /// UFO), each at its own distance and height.</summary>
        private void OuterGiants(CampaignContext ctx)
        {
            var giants = new (string species, float inflate, float height, int count, float spacing, float speed, float beat, float scale, Tier tier)[]
            {
                ("Manta", 12f, 11f, 4, 5f, 3.2f, 0.35f, 1.5f, Tier.Always),
                ("ReefShark", 7f, 6.5f, 3, 6f, 3.8f, 0.9f, 1.1f, Tier.Always),
                ("Hammerhead", 19f, 9f, 2, 7f, 3.4f, 0.8f, 1.3f, Tier.Medium),
                ("MoonRay", 15f, 14f, 2, 6f, 2.6f, 0.4f, 1.6f, Tier.Medium),
                ("SeaTurtle", 9f, 5f, 2, 5f, 1.4f, 0.45f, 1.6f, Tier.Medium),
                ("SeaDragon", 26f, 16f, 1, 0f, 4.2f, 0.35f, 1.3f, Tier.High),
                ("PearlLeviathan", 36f, 21f, 1, 0f, 2.4f, 0.2f, 1f, Tier.High),
                ("GiantJelly", 10f, 12f, 3, 30f, 0.6f, 0.35f, 2.2f, Tier.Medium),
            };

            foreach (var g in giants)
            {
                GameObject prefab = Fauna(g.species);
                if (prefab == null)
                {
                    continue;
                }

                List<Vector3> ring = RingPoints(ctx, g.inflate, g.height);
                int shift = ctx.Random.Range(0, ring.Count);
                Vector3[] loop = ring.Skip(shift).Concat(ring.Take(shift)).ToArray();
                if (g.species == "MoonRay" || g.species == "SeaDragon")
                {
                    System.Array.Reverse(loop); // counter-traffic
                }

                GameObject group = SwimGroup(ctx, "Life/Outer", "Outer_" + g.species, prefab, g.count, loop, 2.5f, g.spacing, g.speed, g.beat, 1f, 0.6f, 0.4f,
                    g.scale * 0.95f, g.scale * 1.05f);
                if (g.tier == Tier.Medium)
                {
                    _tierMedium.Add(group);
                }
                else if (g.tier == Tier.High)
                {
                    _tierHigh.Add(group);
                }
            }
        }

        /// <summary>The opening shot: a manta squadron glides once across the base area while the UFO takes off.</summary>
        private void IntroFlyBy(CampaignContext ctx)
        {
            GameObject manta = Fauna("Manta");
            if (manta == null)
            {
                return;
            }

            // low over the base: the opening camera looks down ~50 deg from behind the pad, so only something
            // 15-25 m in front of it and <= 8 m up crosses the frame
            float y = GroundY + 7.5f;
            var path = new[] { new Vector3(BaseTarget.x + 2f, y, -34f), new Vector3(BaseTarget.x + 4f, y + 0.6f, -10f),
                new Vector3(BaseTarget.x + 3f, y + 1f, 12f), new Vector3(BaseTarget.x, y + 0.4f, 40f) };
            SwimGroup(ctx, "Life/Intro", "Intro_MantaFlyBy", manta, 5, path, 3f, 3.2f, 4.2f, 0.4f, 1f, 0.4f, 0.3f, 1.25f, 1.45f, 0f, true, 0.8f);
        }

        // ------------------------------------------------------------------ base skin (after the HQ complex is fitted)

        public override void PostBase(CampaignContext ctx)
        {
            BaseSkin(ctx);
            QualityTiers(ctx); // last: the base skin adds bubble emitters too
            EditTimeCameraPose(ctx);
        }

        /// <summary>The Main Camera's saved pose = the gameplay pose over the UFO's start (TopDownCameraController follow
        /// target + its offset), so the Device Simulator / Game View already frames the base and the city in Edit
        /// mode instead of an empty blue sky. At runtime the controller drives the camera as before.</summary>
        private static void EditTimeCameraPose(CampaignContext ctx)
        {
            var rig = Object.FindFirstObjectByType<AlienDefense.CameraSystem.TopDownCameraController>(FindObjectsInactive.Include);
            if (rig == null)
            {
                ctx.Report.Add("Camera pose: no TopDownCameraController - skipped.");
                return;
            }

            var so = new SerializedObject(rig);
            var target = so.FindProperty("_followTarget").objectReferenceValue as Transform;
            var camera = so.FindProperty("_cameraTransform").objectReferenceValue as Transform;
            if (target == null || camera == null)
            {
                ctx.Report.Add("Camera pose: follow target or camera transform missing - skipped.");
                return;
            }

            Vector3 offset = so.FindProperty("_positionOffset").vector3Value;
            Vector3 lookAt = target.position + so.FindProperty("_lookAtOffset").vector3Value;
            camera.position = target.position + offset;
            camera.rotation = Quaternion.LookRotation(lookAt - camera.position, Vector3.up);
            ctx.Report.Add("Camera pose: edit-time view set over the UFO start at " + target.position.ToString("F0") + ".");
        }

        private void BaseSkin(CampaignContext ctx)
        {
            Scene scene = ctx.Root.gameObject.scene;
            Transform complex = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == "Complex");
            if (complex == null)
            {
                ctx.Report.Add("Base skin: no 'Complex' (UFO Base HQ) found - skipped.");
                return;
            }

            Renderer[] renderers = complex.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                return;
            }

            Bounds b = renderers[0].bounds;
            foreach (Renderer r in renderers)
            {
                b.Encapsulate(r.bounds);
            }

            // THE ANCIENT ATLANTIS DEFENSE CITADEL (Level 05 only, round the shared HQ complex): stone watch towers on
            // the back corners, spear guardians on the front corners, a temple "energy core" shrine on the roomier
            // flank and a ring of stone lanterns along the walls
            var placed = new List<string>();
            var corners = new[] { new Vector2(b.max.x, b.min.z), new Vector2(b.max.x, b.max.z), new Vector2(b.min.x, b.min.z), new Vector2(b.min.x, b.max.z) };
            for (int i = 0; i < corners.Length; i++)
            {
                Vector2 dir = (corners[i] - new Vector2(b.center.x, b.center.z)).normalized;
                GameObject prefab = i < 2 ? S("Anc_WatchTower") : S("Anc_StatueGuardian");
                float scale = i < 2 ? 0.75f : 0.9f;
                for (float off = 2f; off < 12f; off += 1f)
                {
                    Vector2 c = corners[i] + dir * off;
                    if (ctx.InsideTerrain(c, 2f) && ctx.RoadDistance(c) > 4f && ctx.NodeDistance(c) > 3f && ObstacleTop(new Vector3(c.x, 0f, c.y), 1.4f) < GroundY + 0.9f)
                    {
                        placed.Add(ctx.Place(prefab, c, CampaignContext.YawFacing(dir), "BaseSkin", 1.8f, 0f, scale).name);
                        break;
                    }
                }
            }

            GameObject shrine = S("Anc_Shrine");
            float shrineR = shrine != null ? Footprint(shrine) * 0.8f : 4f;
            var spots = new List<(Vector2 p, float yaw)>();
            for (float off = 3f; off <= 14f; off += 2f)
            {
                for (float t = -0.3f; t <= 0.31f; t += 0.3f)
                {
                    spots.Add((new Vector2(b.max.x + off + shrineR * 0.5f, b.center.z + t * b.size.z), 270f));
                    spots.Add((new Vector2(b.center.x + t * b.size.x, b.max.z + off + shrineR * 0.5f), 180f));
                    spots.Add((new Vector2(b.center.x + t * b.size.x, b.min.z - off - shrineR * 0.5f), 0f));
                }
            }

            foreach (var (c, yaw) in spots)
            {
                if (shrine != null && ctx.InsideTerrain(c, shrineR) && ctx.RoadDistance(c) > shrineR + 2f && ctx.NodeDistance(c) > shrineR + 2f
                    && ObstacleTop(new Vector3(c.x, 0f, c.y), shrineR * 0.8f) < GroundY + 0.9f)
                {
                    placed.Add(ctx.Place(shrine, c, yaw, "BaseSkin", shrineR, 0f, 0.8f).name + " (temple energy core)");
                    break;
                }
            }

            int lamps = 0;
            for (int i = 0; i < 16 && lamps < 8; i++)
            {
                float t = i / 16f;
                Vector2 c = t < 0.25f ? new Vector2(Mathf.Lerp(b.min.x, b.max.x, t * 4f), b.min.z - 1.8f)
                    : t < 0.5f ? new Vector2(b.max.x + 1.8f, Mathf.Lerp(b.min.z, b.max.z, (t - 0.25f) * 4f))
                    : t < 0.75f ? new Vector2(Mathf.Lerp(b.max.x, b.min.x, (t - 0.5f) * 4f), b.max.z + 1.8f)
                    : new Vector2(b.min.x - 1.8f, Mathf.Lerp(b.max.z, b.min.z, (t - 0.75f) * 4f));
                if (ctx.InsideTerrain(c, 1f) && ctx.RoadDistance(c) > 2.9f && ctx.NodeDistance(c) > 2.4f && ObstacleTop(new Vector3(c.x, 0f, c.y), 0.5f) < GroundY + 0.9f)
                {
                    ctx.Place(S("Anc_StoneLamp"), c, 0f, "BaseSkin", 0.4f);
                    lamps++;
                }
            }

            placed.Add(lamps + " stone lanterns");
            ctx.Report.Add("Base skin (Level 05 only, shared HQ prefab untouched): Ancient Atlantis citadel round the " + b.size.x.ToString("F0") + " x "
                + b.size.z.ToString("F0") + " m complex - " + string.Join(", ", placed) + ".");
        }

        // ------------------------------------------------------------------ quality tiers

        private void QualityTiers(CampaignContext ctx)
        {
            Transform root = ctx.Group("Atmosphere");
            var tiers = root.gameObject.GetComponent<UnderwaterAmbienceQuality>();
            if (tiers == null)
            {
                tiers = root.gameObject.AddComponent<UnderwaterAmbienceQuality>();
            }

            tiers.Configure(_tierMedium.Where(g => g != null).Distinct().ToArray(), _tierHigh.Where(g => g != null).Distinct().ToArray(),
                _tierParticles.Where(p => p != null).Distinct().ToArray());
            ctx.Report.Add("Quality tiers: " + _tierMedium.Count + " Medium+ groups, " + _tierHigh.Count + " High-only groups, " + _tierParticles.Count
                + " scaled particle systems (Low 35 % / Medium 65 % / High 100 %; Low also switches caustics off).");
        }
    }
}
