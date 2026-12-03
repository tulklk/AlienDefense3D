using System.Collections.Generic;
using System.Linq;
using AlienDefense.Core;
using AlienDefense.Environment;
using AlienDefense.EditorTools.TowerModels;
using AlienDefense.Levels;
using AlienDefense.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static AlienDefense.EditorTools.Campaign.CampaignAssets;

namespace AlienDefense.EditorTools.Campaign
{
    /// <summary>Level 05 dressing: the five districts (AlienKit buildings loaded from their existing prefabs + SeaKit),
    /// glowing lane edges, spawn rifts, the abyss rift, the skyline ring of coral spires and towers outside the play
    /// area, sea life (jellyfish, fish schools, manta rays, submarines - all decorative, no colliders), bubble columns,
    /// absorbable sea props for XP, and the Level 05 mechanics (current arrows, pressure stations, alert beacons,
    /// banner) wired into LevelCompositionRoot's Level Mechanics list.</summary>
    public sealed partial class Level05Recipe
    {
        private SeaKit.Result _sea;
        private readonly Dictionary<string, GameObject> _alien = new Dictionary<string, GameObject>();
        private readonly Dictionary<GameObject, float> _footprint = new Dictionary<GameObject, float>();
        private readonly Dictionary<GameObject, float> _height = new Dictionary<GameObject, float>();
        private readonly Dictionary<string, int> _districtCounts = new Dictionary<string, int>();

        private const float InPlayMaxHeight = 9.5f; // memory rule: inside the play area keep roofs low (UFO hovers ~3 m up)
        private const string StatusPath = "Assets/_Game/Data/StatusEffects/StatusEffect_PressureWave.asset";
        private const string SlowPath = "Assets/_Game/Data/StatusEffects/StatusEffect_Slow.asset";
        private const string FontPath = "Assets/_Game/Font/Fredoka-Bold SDF.asset";
        private const string FontMaterialPath = "Assets/_Game/Font/Materials/Fredoka_HUD.mat";

        /// <summary>An AlienKit prefab by name, loaded from disk (never rebuilt here - see SeaKit's summary).</summary>
        private GameObject AL(string name)
        {
            if (_alien.TryGetValue(name, out GameObject go))
            {
                return go;
            }

            go = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabRoot + "/Alien/PF_Alien_" + name + ".prefab");
            _alien[name] = go;
            return go;
        }

        private GameObject S(string name) => _sea[name] ?? _sea.Prop(name);

        private float Footprint(GameObject prefab)
        {
            if (!_footprint.TryGetValue(prefab, out float r))
            {
                Bounds b = CampaignAssets.Bounds(prefab);
                r = Mathf.Max(b.extents.x + Mathf.Abs(b.center.x), b.extents.z + Mathf.Abs(b.center.z)) + 0.3f;
                _footprint[prefab] = r;
                _height[prefab] = b.max.y;
            }

            return r;
        }

        private float HeightOf(GameObject prefab)
        {
            Footprint(prefab);
            return _height[prefab];
        }

        private static bool Absorbable(GameObject prefab) => prefab != null && prefab.GetComponent<TractorAbsorbableProp>() != null;

        private void Count(string district)
        {
            _districtCounts.TryGetValue(district, out int n);
            _districtCounts[district] = n + 1;
        }

        public override void Dress(CampaignContext ctx)
        {
            _districtCounts.Clear();
            _footprint.Clear();
            _height.Clear();
            ResetOcean();
            _sea = SeaKit.Build(Seed);
            ctx.Report.Add("Sea kit: " + _sea.Models.Count + " models + " + _sea.Props.Count + " absorbable props, " + (_sea.Triangles / 1000f).ToString("F0") + "k triangles.");
            ctx.Reserve(BaseTarget, 13f);

            StonePathways(ctx);
            SpawnRifts(ctx);
            List<PressureControlStation> stations = PressureStations(ctx);
            Dictionary<int, List<Renderer>> arrows = CurrentArrows(ctx);
            List<Renderer> beacons = AlertBeacons(ctx);

            AbyssRift(ctx);
            Villages(ctx);       // P0 2026-11-20: five structured villages inside the play area, before any scatter
            GrandLandmarks(ctx); // now only the Sanctuary Gate behind lane E (the old lone in-play landmarks became villages)
            DistrictBuildings(ctx);
            DistrictDecor(ctx);
            Verges(ctx);
            ReefEdges(ctx);
            Infill(ctx, 4600);
            Skyline(ctx);
            MarineLife(ctx);
            Atmosphere(ctx);
            OceanBubbles(ctx);

            LevelAlertBanner banner = Banner(ctx);
            WireMechanics(ctx, banner, stations, arrows, beacons);

            ctx.Report.Add("Districts (objects): " + string.Join(", ", _districtCounts.Select(p => p.Key + " " + p.Value)) + ".");
            ctx.Report.Add("Lanes: " + string.Join(", ", Enumerable.Range(0, 5).Select(l => LaneNames[l] + " " + ctx.RouteLength(l).ToString("F0") + " m")) + "; "
                + BuildNodes.Length + " BuildNodes (" + string.Join(" ", Enumerable.Range(0, BuildNodes.Length).Select(BuildNodeName)) + ").");
        }

        // ------------------------------------------------------------------ roads + spawns

        private void SpawnRifts(CampaignContext ctx)
        {
            for (int l = 0; l < 5; l++)
            {
                var (point, tangent, _) = ctx.AlongRoute(l, 0.5f);
                ctx.Place(S("SpawnRift"), point - tangent * 2.2f, CampaignContext.YawFacing(tangent), "Spawn", 4.5f);
                foreach (float side in new[] { -1f, 1f })
                {
                    var (p, t, left) = ctx.AlongRoute(l, 7f);
                    ctx.TryPlace(S("SeaRock_1"), p + left * side * 6.2f, ctx.Random.Range(0f, 360f), "Spawn", 2f, 3.6f, 3f, 12f);
                }
            }
        }

        // ------------------------------------------------------------------ mechanics pieces

        private List<PressureControlStation> PressureStations(CampaignContext ctx)
        {
            var result = new List<PressureControlStation>();
            StatusEffectDefinitionAsset();
            foreach (int lane in new[] { LaneB, LaneD, LaneE })
            {
                float length = ctx.RouteLength(lane);
                GameObject placed = null;
                for (float f = 0.5f; f < 0.8f && placed == null; f += 0.04f)
                {
                    var (p, _, left) = ctx.AlongRoute(lane, length * f);
                    foreach (float side in new[] { 1f, -1f })
                    {
                        Vector2 c = p + left * side * 9.5f;
                        if (ctx.RoadDistance(c) >= 7f && ctx.NodeDistance(c) >= 6.5f && ctx.IsFree(c, 3.4f) && ctx.InsidePlay(c, 6f))
                        {
                            placed = ctx.Place(S("PressureStation"), c, CampaignContext.YawFacing(p - c), "Mechanics/PressureStations", 3.6f);
                            placed.name = "PressureStation_" + LaneNames[lane];
                            break;
                        }
                    }
                }

                if (placed == null)
                {
                    ctx.Report.Add("WARNING: no room for a pressure station on " + LaneNames[lane] + ".");
                    continue;
                }

                var station = placed.AddComponent<PressureControlStation>();
                var so = new SerializedObject(station);
                so.FindProperty("_pathIndex").intValue = lane;
                so.FindProperty("_laneLabel").stringValue = LaneLabels[lane];
                so.FindProperty("_slow").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Object>(StatusPath);
                SetArray(so.FindProperty("_readyLights"), placed.transform.Find("ReadyLight")?.GetComponent<Renderer>());
                Renderer cooldown = placed.transform.Find("CooldownLight")?.GetComponent<Renderer>();
                SetArray(so.FindProperty("_cooldownLights"), cooldown);
                if (cooldown != null)
                {
                    cooldown.enabled = false;
                }

                so.FindProperty("_chargeRing").objectReferenceValue = placed.transform.Find("ChargeRing");
                Transform wave = placed.transform.Find("WaveRing");
                so.FindProperty("_waveRing").objectReferenceValue = wave;
                so.ApplyModifiedPropertiesWithoutUndo();
                if (placed.transform.Find("ChargeRing") is Transform charge)
                {
                    charge.localScale = new Vector3(0f, 1f, 0f);
                }

                if (wave != null)
                {
                    wave.gameObject.SetActive(false);
                }

                result.Add(station);
            }

            ctx.Report.Add("Pressure stations: " + string.Join(", ", result.Select(s => s.name + " at " + s.transform.position.ToString("F0"))) + ".");
            return result;
        }

        /// <summary>The pressure wave's slow: a copy of the towers' Slow without its ice-stun proc - 4 s at 45 %.</summary>
        private static void StatusEffectDefinitionAsset()
        {
            if (AssetDatabase.LoadMainAssetAtPath(StatusPath) == null)
            {
                AssetDatabase.CopyAsset(SlowPath, StatusPath);
            }

            var so = new SerializedObject(AssetDatabase.LoadMainAssetAtPath(StatusPath));
            so.FindProperty("_id").stringValue = "status_pressure_wave";
            so.FindProperty("_displayName").stringValue = "Pressure Wave";
            so.FindProperty("_duration").floatValue = 4f;
            so.FindProperty("_magnitude").floatValue = 0.45f;
            so.FindProperty("_tintColor").colorValue = new Color(0.3f, 0.9f, 1f, 1f);
            SerializedProperty proc = so.FindProperty("_procEffect");
            if (proc != null)
            {
                proc.objectReferenceValue = null;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private Dictionary<int, List<Renderer>> CurrentArrows(CampaignContext ctx)
        {
            var result = new Dictionary<int, List<Renderer>>();
            foreach (int lane in Surges.Select(s => s.lane).Distinct())
            {
                var list = new List<Renderer>();
                float length = ctx.RouteLength(lane);
                for (int k = 0; k < 6; k++)
                {
                    var (p, tangent, _) = ctx.AlongRoute(lane, length * (0.36f + k * 0.05f));
                    GameObject go = ctx.Place(S("CurrentArrows"), p, CampaignContext.YawFacing(tangent), "Mechanics/CurrentArrows/" + LaneNames[lane], 0f, 0.05f);
                    foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
                    {
                        r.enabled = false;
                        list.Add(r);
                    }
                }

                result[lane] = list;
            }

            return result;
        }

        private List<Renderer> AlertBeacons(CampaignContext ctx)
        {
            var glows = new List<Renderer>();
            for (int l = 0; l < 5; l++)
            {
                float length = ctx.RouteLength(l);
                foreach (float side in new[] { -1f, 1f })
                {
                    var (p, tangent, left) = ctx.AlongRoute(l, length - 27f);
                    GameObject go = ctx.TryPlace(S("AlertBeacon"), p + left * side * 4.1f, CampaignContext.YawFacing(tangent), "Mechanics/AlertBeacons", 0.5f, 3.2f, 2.5f, 0f);
                    Renderer glow = go != null ? go.transform.Find("AlertGlow")?.GetComponent<Renderer>() : null;
                    if (glow != null)
                    {
                        glow.enabled = false;
                        glows.Add(glow);
                    }
                }
            }

            return glows;
        }

        // ------------------------------------------------------------------ districts

        // 2026-11-19 overhaul: the districts are built from the organic "Alien Atlantis" SeaKit pieces (shells, domes,
        // bubbles, spirals, crystals); only a few rounded AlienKit pieces remain as accents - no box shops / houses.
        private static readonly Dictionary<District, string[]> Buildings = new Dictionary<District, string[]>
        {
            // 2026-11-20 THE LOST ATLANTIS: Coral = CORAL VILLAGE, Research = ROYAL ATLANTIS, Neon = TEMPLE GARDENS,
            // Industrial = FORGOTTEN RUINS, Abyssal = ABYSSAL SANCTUARY - ancient stone (SeaKit.Ancient) only, no sci-fi kit.
            { District.Coral, new[] { "S:Anc_StoneHouse", "S:Anc_DomeHouse", "S:Anc_StoneHouse", "S:Atl_ShellHouse", "S:Anc_DomeHouse", "S:Atl_ClamHouse", "S:Atl_SeaGarden", "S:Anc_Fountain" } },
            { District.Research, new[] { "S:Anc_Shrine", "S:Anc_Library", "S:Anc_Fountain", "S:Anc_StatueGoddess", "S:Anc_Shrine", "S:Anc_Colonnade", "S:Anc_Lighthouse", "S:Anc_RoyalGate" } },
            { District.Neon, new[] { "S:Anc_Colonnade", "S:Anc_Pool", "S:Anc_StatueGoddess", "S:Anc_FallenColumn", "S:Anc_Shrine", "S:Atl_SeaGarden", "S:Anc_BrokenColumn", "S:Anc_Pool" } },
            { District.Industrial, new[] { "S:Anc_RuinWall", "S:Anc_BrokenArch", "S:Anc_GiantHead", "S:Anc_Rubble", "S:Atl_Wreck", "S:Anc_BrokenColumn", "S:Anc_WatchTower", "S:Anc_RuinWall" } },
            { District.Abyssal, new[] { "S:Anc_SanctuaryPillar", "S:Anc_CrystalShrine", "S:Anc_StatueGuardian", "S:AncientArch", "S:Anc_SanctuaryPillar", "S:Atl_CrystalCluster", "S:Anc_Stele", "S:Anc_RuinWall" } },
        };

        private static readonly Dictionary<District, string[]> Decor = new Dictionary<District, string[]>
        {
            { District.Coral, new[] { "S:CoralBranch_0", "S:CoralBranch_1", "S:CoralBranch_2", "S:CoralFan_0", "S:CoralFan_1", "S:CoralBrain", "S:CoralTubes", "S:TreeKelp_0", "S:Anc_StoneLamp", "S:Anc_LowWall", "S:Anemone" } },
            { District.Research, new[] { "S:Anc_StoneLamp", "S:CoralBrain", "S:Anc_Stele", "S:CoralFan_1", "S:Anemone", "S:Anc_LowWall", "S:TreeKelp_1", "S:CoralTubes" } },
            { District.Neon, new[] { "S:CoralBranch_1", "S:CoralFan_0", "S:Anemone", "S:Anc_StoneLamp", "S:TreeKelp_0", "S:CoralTubes", "S:CoralBranch_2", "S:Anc_BrokenColumn", "S:TreeKelp_1" } },
            { District.Industrial, new[] { "S:Anc_Rubble", "S:ThermalVent", "S:SeaRock_0", "S:TreeKelp_0", "S:Anc_Stele", "S:SeaRock_1", "S:Anc_BrokenColumn", "S:CoralBrain" } },
            { District.Abyssal, new[] { "S:AncientPillar", "S:SeaRock_1", "S:SeaRock_2", "S:GlowFissure_1", "S:Atl_CrystalCluster", "S:Anemone", "S:TreeKelp_1" } },
        };

        private static readonly Dictionary<District, string[]> SmallProps = new Dictionary<District, string[]>
        {
            { District.Coral, new[] { "Shell", "Starfish", "Clam", "CoralSprig", "GlowPods", "Urchin" } },
            { District.Research, new[] { "GlowPods", "Clam", "Shell", "Urchin", "CoralSprig" } },
            { District.Neon, new[] { "Starfish", "Shell", "GlowPods", "CoralSprig", "Clam" } },
            { District.Industrial, new[] { "Clam", "Urchin", "Shell", "Starfish" } },
            { District.Abyssal, new[] { "Urchin", "GlowPods", "Clam", "Shell" } },
        };

        private GameObject Resolve(string key)
        {
            string name = key.Substring(2);
            return key[0] == 'S' ? S(name) : AL(name);
        }

        private GameObject Pick(CampaignContext ctx, string[] pool, System.Func<GameObject, bool> accept)
        {
            for (int tries = 0; tries < 6; tries++)
            {
                GameObject prefab = Resolve(ctx.Random.Pick(pool));
                if (prefab != null && accept(prefab))
                {
                    return prefab;
                }
            }

            return null;
        }

        private static Vector2 NearestLanePoint(Vector2 p)
        {
            Vector2 best = p;
            float bestD = float.MaxValue;
            foreach (List<Vector2> line in DenseRoutes)
            {
                for (int i = 0; i < line.Count; i += 2)
                {
                    float d = (line[i] - p).sqrMagnitude;
                    if (d < bestD)
                    {
                        bestD = d;
                        best = line[i];
                    }
                }
            }

            return best;
        }

        private void DistrictBuildings(CampaignContext ctx)
        {
            Rect play = PlayBounds;
            for (float x = play.xMin + 5f; x < play.xMax - 3f; x += 10.5f) // sparser: the villages carry the architecture
            {
                for (float z = play.yMin + 5f; z < play.yMax - 3f; z += 10.5f)
                {
                    var p = new Vector2(x + ctx.Random.Range(-2f, 2f), z + ctx.Random.Range(-2f, 2f));
                    District district = DistrictAt(p, out float laneDistance);
                    if (laneDistance < 9f || Vector2.Distance(p, BaseTarget) < 26f)
                    {
                        continue;
                    }

                    GameObject prefab = Pick(ctx, Buildings[district], go => HeightOf(go) <= InPlayMaxHeight && Footprint(go) <= 6.5f);
                    if (prefab == null)
                    {
                        continue;
                    }

                    float yaw = CampaignContext.YawFacing(NearestLanePoint(p) - p);
                    if (ctx.TryPlace(prefab, p, Mathf.Round(yaw / 15f) * 15f, "Districts/" + district + "/Buildings", Footprint(prefab), RoadWidth * 0.5f + 2.2f, 4f, 22f) != null)
                    {
                        Count(district.ToString());
                    }
                }
            }
        }

        private void DistrictDecor(CampaignContext ctx)
        {
            Rect play = PlayBounds;
            for (float x = play.xMin + 3f; x < play.xMax - 2f; x += 3.6f)
            {
                for (float z = play.yMin + 3f; z < play.yMax - 2f; z += 3.6f)
                {
                    if (!ctx.Random.Chance(0.72f))
                    {
                        continue;
                    }

                    var p = new Vector2(x + ctx.Random.Range(-1.5f, 1.5f), z + ctx.Random.Range(-1.5f, 1.5f));
                    District district = DistrictAt(p, out float laneDistance);
                    if (laneDistance < 5.2f)
                    {
                        continue;
                    }

                    GameObject prefab = Pick(ctx, Decor[district], go => HeightOf(go) <= InPlayMaxHeight && Footprint(go) <= 3.2f);
                    if (prefab == null)
                    {
                        continue;
                    }

                    float r = Mathf.Min(Footprint(prefab), 2.2f);
                    if (ctx.TryPlace(prefab, p, ctx.Random.Range(0f, 360f), "Districts/" + district + "/Decor", r, RoadWidth * 0.5f + 1.2f, 3.2f, 26f) != null)
                    {
                        Count(district.ToString());
                    }
                }
            }
        }

        /// <summary>Absorbable sea props along both kerbs of every lane (the UFO's main XP source while defending).</summary>
        private void Verges(CampaignContext ctx)
        {
            for (int l = 0; l < 5; l++)
            {
                float length = ctx.RouteLength(l);
                for (float s = 8f; s < length - 14f; s += 2.4f)
                {
                    var (p, tangent, left) = ctx.AlongRoute(l, s);
                    foreach (float side in new[] { -1f, 1f })
                    {
                        Vector2 c = p + left * side * ctx.Random.Range(3.6f, 4.6f);
                        District district = DistrictAt(c, out _);
                        GameObject prefab = S(ctx.Random.Pick(SmallProps[district]));
                        ctx.TryPlace(prefab, c, ctx.Random.Range(0f, 360f), "Props/Verges", 0.42f, RoadWidth * 0.5f + 0.9f, 2.8f, 14f);
                    }
                }
            }
        }

        private static readonly Dictionary<District, string[]> Reef = new Dictionary<District, string[]>
        {
            { District.Coral, new[] { "CoralBranch_0", "CoralBranch_1", "CoralBranch_2", "CoralFan_0", "CoralFan_1", "CoralBrain", "CoralTubes", "Anemone", "TreeKelp_0" } },
            { District.Research, new[] { "CoralBrain", "TreeKelp_1", "Anemone", "CoralTubes", "SeaRock_0", "CoralFan_1" } },
            { District.Neon, new[] { "CoralBranch_1", "CoralFan_0", "Anemone", "CoralTubes", "CoralBranch_0" } },
            { District.Industrial, new[] { "SeaRock_0", "SeaRock_1", "TreeKelp_0", "TreeKelp_1", "ThermalVent", "CoralBrain" } },
            { District.Abyssal, new[] { "SeaRock_1", "SeaRock_2", "AncientPillar", "TreeKelp_1", "Anemone", "CoralBranch_1" } },
        };

        /// <summary>A reef band along both sides of every lane (5.6-7.2 m from the centre, just behind the absorbable
        /// verge props): coral, kelp, rocks and vents in the district's colours, so each lane reads as a passage through
        /// its district. Skips node pads and the base forecourt.</summary>
        private void ReefEdges(CampaignContext ctx)
        {
            int placed = 0;
            for (int l = 0; l < 5; l++)
            {
                float length = ctx.RouteLength(l);
                for (float s = 10f; s < length - 26f; s += 4.2f)
                {
                    var (p, _, left) = ctx.AlongRoute(l, s);
                    foreach (float side in new[] { -1f, 1f })
                    {
                        if (!ctx.Random.Chance(0.8f))
                        {
                            continue;
                        }

                        Vector2 c = p + left * side * ctx.Random.Range(5.6f, 7.2f);
                        District district = DistrictAt(c, out _);
                        GameObject prefab = S(ctx.Random.Pick(Reef[district]));
                        if (prefab == null || HeightOf(prefab) > InPlayMaxHeight)
                        {
                            continue;
                        }

                        if (ctx.TryPlace(prefab, c, ctx.Random.Range(0f, 360f), "Districts/" + district + "/Reef", Mathf.Min(Footprint(prefab), 1.3f),
                            RoadWidth * 0.5f + 2.4f, 3.4f, 24f) != null)
                        {
                            placed++;
                        }
                    }
                }
            }

            ctx.Report.Add("Reef edges: " + placed + " coral / kelp / rock pieces along the five lanes.");
        }

        /// <summary>Absorbable props scattered through the districts until the level holds ~targetXp of absorb XP
        /// (Level 04: ~4700; 5250 maxes every skill).</summary>
        private void Infill(CampaignContext ctx, int targetXp)
        {
            Rect play = PlayBounds;
            for (int pass = 0; pass < 6 && ctx.AbsorbableXp < targetXp; pass++)
            {
                for (float x = play.xMin + 3f; x < play.xMax - 3f && ctx.AbsorbableXp < targetXp; x += 3.1f)
                {
                    for (float z = play.yMin + 3f; z < play.yMax - 3f && ctx.AbsorbableXp < targetXp; z += 3.1f)
                    {
                        if (!ctx.Random.Chance(0.42f))
                        {
                            continue;
                        }

                        var p = new Vector2(x + ctx.Random.Range(-1.2f, 1.2f), z + ctx.Random.Range(-1.2f, 1.2f));
                        District district = DistrictAt(p, out float laneDistance);
                        if (laneDistance < 4.2f)
                        {
                            continue;
                        }

                        ctx.TryPlace(S(ctx.Random.Pick(SmallProps[district])), p, ctx.Random.Range(0f, 360f), "Props/" + district, 0.45f, RoadWidth * 0.5f + 0.9f, 2.6f, 14f);
                    }
                }
            }
        }

        // ------------------------------------------------------------------ abyss + skyline

        private void AbyssRift(CampaignContext ctx)
        {
            List<Vector2> rift = Level04Recipe.Dense(RiftLine, 6.5f);
            for (int i = 0; i < rift.Count - 1; i++)
            {
                Vector2 d = rift[i + 1] - rift[i];
                if (!ctx.InsideTerrain(rift[i], 3f))
                {
                    continue;
                }

                ctx.Place(S(i % 3 == 2 ? "GlowFissure_1" : "GlowFissure_0"), rift[i], CampaignContext.YawFacing(d) + ctx.Random.Range(-12f, 12f), "Districts/Abyssal/Rift", 0f);
                Vector2 side = new Vector2(-d.y, d.x).normalized * ctx.Random.Range(3.5f, 6f) * (i % 2 == 0 ? 1f : -1f);
                ctx.TryPlace(S(i % 4 == 0 ? "SeaRock_2" : "AncientPillar"), rift[i] + side, ctx.Random.Range(0f, 360f), "Districts/Abyssal/Rift", 1.8f, RoadWidth * 0.5f + 2f, 3f, 20f);
            }
        }

        private void Skyline(CampaignContext ctx)
        {
            // depth layer 3: a ring of Atlantis giants (habitat domes, energy columns, pressure pipe works, curved shell
            // towers, coral spires, crystal clusters, ancient statues) on the ridges outside the play area - the fog
            // dissolves them into the deep blue, so the city seems to go on for hundreds of metres
            Rect play = PlayBounds;
            var tall = new (string key, float scale)[]
            {
                ("S:Lm_GrandTemple", 0.8f), ("S:Anc_GiantColumn", 1f), ("S:Lm_AlienKing", 0.9f), ("S:Anc_Lighthouse", 1.8f), ("S:Lm_Colosseum", 0.75f),
                ("S:Anc_WatchTower", 2.0f), ("S:Anc_GiantColumn", 0.8f), ("S:Anc_RuinWall", 2.6f), ("S:Anc_StatueGuardian", 3.0f), ("S:Anc_BrokenArch", 2.4f), ("S:CoralSpire", 1f),
            };
            int placed = 0;
            for (float a = 0f; a < 360f; a += 9f)
            {
                Vector2 dir = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
                if (dir.x > -0.3f)
                {
                    continue; // only the band beyond the TOP edge is ever on screen (the camera looks towards -X); sides / bottom stay empty
                }
                var (key, baseScale) = ctx.Random.Pick(tall);
                GameObject prefab = Resolve(key);
                if (prefab == null)
                {
                    continue;
                }

                // distance to the play rect edge along dir, then the giant's own radius + 4-10 m beyond
                float scale = baseScale * ctx.Random.Range(0.9f, 1.1f);
                float r = Footprint(prefab) * scale;
                float tx = dir.x > 0 ? (play.xMax) / dir.x : dir.x < 0 ? play.xMin / dir.x : float.MaxValue;
                float tz = dir.y > 0 ? (play.yMax) / dir.y : dir.y < 0 ? play.yMin / dir.y : float.MaxValue;
                Vector2 p = dir * (Mathf.Min(tx, tz) + r + ctx.Random.Range(4f, 10f));
                if (!ctx.InsideTerrain(p, 4f) || !ctx.IsFree(p, r * 0.8f))
                {
                    continue;
                }

                ctx.Place(prefab, p, ctx.Random.Range(0f, 360f), "Skyline", r * 0.8f, -0.3f, scale);
                placed++;
                for (int k = 0; k < 3; k++)
                {
                    Vector2 q = p + new Vector2(ctx.Random.Range(-7f, 7f), ctx.Random.Range(-7f, 7f));
                    if (ctx.InsideTerrain(q, 3f) && !play.Contains(q))
                    {
                        ctx.Place(S(ctx.Random.Pick(new[] { "TreeKelp_0", "TreeKelp_1", "CoralBranch_1", "CoralFan_0", "SeaRock_1" })), q, ctx.Random.Range(0f, 360f), "Skyline", 0f, 0f, ctx.Random.Range(1.2f, 1.8f));
                    }
                }
            }

            ctx.Report.Add("Skyline: " + placed + " spires / towers outside the play area.");
        }

        // ------------------------------------------------------------------ UI + wiring

        /// <summary>The level banner under the HUD canvas's WarningLayer (rebuilt every build).</summary>
        private static LevelAlertBanner Banner(CampaignContext ctx)
        {
            Scene scene = ctx.Root.gameObject.scene;
            Canvas canvas = scene.GetRootGameObjects().Select(r => r.GetComponent<Canvas>()).FirstOrDefault(c => c != null && c.name == "Canvas");
            if (canvas == null)
            {
                ctx.Report.Add("WARNING: no root Canvas - level banner not created.");
                return null;
            }

            Transform layer = canvas.transform.Find("WarningLayer") ?? canvas.transform;
            Transform old = layer.Find("LevelAlertBanner");
            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
            }

            var root = new GameObject("LevelAlertBanner", typeof(RectTransform), typeof(CanvasGroup));
            var rect = (RectTransform)root.transform;
            rect.SetParent(layer, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.44f); // below the UFO, clear of the minimap panel
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(1000f, 200f);
            var group = root.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;

            TMP_Text Label(string name, float y, float size)
            {
                var go = new GameObject(name, typeof(RectTransform));
                var r = (RectTransform)go.transform;
                r.SetParent(rect, false);
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
                r.anchoredPosition = new Vector2(0f, y);
                r.sizeDelta = new Vector2(1000f, size * 1.4f);
                var text = go.AddComponent<TextMeshProUGUI>();
                text.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
                var material = AssetDatabase.LoadAssetAtPath<Material>(FontMaterialPath);
                if (material != null)
                {
                    text.fontSharedMaterial = material;
                }

                text.fontSize = size;
                text.fontStyle = FontStyles.Bold;
                text.alignment = TextAlignmentOptions.Center;
                text.enableWordWrapping = false;
                text.raycastTarget = false;
                return text;
            }

            TMP_Text title = Label("Title", 26f, 64f);
            TMP_Text subtitle = Label("Subtitle", -34f, 36f);
            var banner = root.AddComponent<LevelAlertBanner>();
            var so = new SerializedObject(banner);
            so.FindProperty("_group").objectReferenceValue = group;
            so.FindProperty("_title").objectReferenceValue = title;
            so.FindProperty("_subtitle").objectReferenceValue = subtitle;
            so.ApplyModifiedPropertiesWithoutUndo();
            return banner;
        }

        private void WireMechanics(CampaignContext ctx, LevelAlertBanner banner, List<PressureControlStation> stations,
            Dictionary<int, List<Renderer>> arrows, List<Renderer> beacons)
        {
            Transform root = ctx.Group("Mechanics");
            var surge = root.gameObject.AddComponent<UnderwaterCurrentSurge>();
            var surgeSo = new SerializedObject(surge);
            SerializedProperty schedule = surgeSo.FindProperty("_schedule");
            schedule.arraySize = Surges.Length;
            for (int i = 0; i < Surges.Length; i++)
            {
                SerializedProperty e = schedule.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("Time").floatValue = Surges[i].time;
                e.FindPropertyRelative("PathIndex").intValue = Surges[i].lane;
                e.FindPropertyRelative("LaneLabel").stringValue = LaneLabels[Surges[i].lane];
            }

            SerializedProperty lanes = surgeSo.FindProperty("_arrows");
            lanes.arraySize = arrows.Count;
            int k = 0;
            foreach (var pair in arrows)
            {
                SerializedProperty lane = lanes.GetArrayElementAtIndex(k++);
                lane.FindPropertyRelative("PathIndex").intValue = pair.Key;
                SetArray(lane.FindPropertyRelative("Renderers"), pair.Value.ToArray());
            }

            surgeSo.FindProperty("_banner").objectReferenceValue = banner;
            surgeSo.ApplyModifiedPropertiesWithoutUndo();

            var alert = root.gameObject.AddComponent<AbyssalDefenseAlert>();
            var alertSo = new SerializedObject(alert);
            alertSo.FindProperty("_banner").objectReferenceValue = banner;
            alertSo.FindProperty("_title").stringValue = "THE LOST ATLANTIS";
            alertSo.FindProperty("_subtitle").stringValue = "Campaign Level 5 - Defend the ancient kingdom";
            alertSo.FindProperty("_introAlertSeconds").floatValue = 5f;
            SetArray(alertSo.FindProperty("_alertLights"), beacons.ToArray());
            var minimap = Object.FindFirstObjectByType<AlienDefense.UI.Minimap.MinimapController>(FindObjectsInactive.Include);
            if (minimap != null)
            {
                var ms = new SerializedObject(minimap);
                var lines = new List<Object> { ms.FindProperty("_pathGraphic").objectReferenceValue };
                SerializedProperty extra = ms.FindProperty("_extraPathGraphics");
                for (int i = 0; i < extra.arraySize; i++)
                {
                    lines.Add(extra.GetArrayElementAtIndex(i).objectReferenceValue);
                }

                SetArray(alertSo.FindProperty("_minimapLanes"), lines.ToArray());
            }

            alertSo.ApplyModifiedPropertiesWithoutUndo();

            foreach (PressureControlStation station in stations)
            {
                var so = new SerializedObject(station);
                so.FindProperty("_banner").objectReferenceValue = banner;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            var mechanics = new List<Object> { surge, alert };
            mechanics.AddRange(stations);
            var composition = Object.FindFirstObjectByType<LevelCompositionRoot>(FindObjectsInactive.Include);
            if (composition != null)
            {
                var cs = new SerializedObject(composition);
                SetArray(cs.FindProperty("_levelMechanics"), mechanics.ToArray());
            }
            else
            {
                ctx.Report.Add("WARNING: no LevelCompositionRoot - mechanics not wired.");
            }

            ctx.Report.Add("Mechanics: " + Surges.Length + " current surges (" + string.Join(", ", Surges.Select(s => $"{s.time:0}s {LaneNames[s.lane]}")) + "), "
                + stations.Count + " pressure stations, multi-lane alert (" + beacons.Count + " beacons, " + (minimap != null ? "minimap lanes" : "no minimap") + "), banner.");
        }

        private static void SetArray(SerializedProperty array, params Object[] values)
        {
            if (array == null)
            {
                return;
            }

            var list = values.Where(v => v != null).ToArray();
            array.arraySize = list.Length;
            for (int i = 0; i < list.Length; i++)
            {
                array.GetArrayElementAtIndex(i).objectReferenceValue = list[i];
            }

            array.serializedObject.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
