using System.Collections.Generic;
using AlienDefense.Building;
using AlienDefense.Common;
using AlienDefense.EditorTools.Level02Farm;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AlienDefense.EditorTools
{
    /// <summary>Farm Expansion V2, applied IN PLACE to the existing Level_02 scene (the full builder is not re-run:
    /// the scene carries later per-scene setups - lighting look, sky, occlusion, minimap style, boss intro framing -
    /// that a full rebuild would reset). Everything comes from the same source data the full builder uses
    /// (Level02Layout: MainRoad, SideRoads, Clearings, BuildNodeXZ, Buildings), through the same code paths:
    ///  1. terrain splat repainted by PaintSplat() from the new road / clearings; the fish lake bowl is carved into the
    ///     heights (no holes) and its bed painted dark;
    ///  2. EnemyPath3D waypoints rebuilt by RebuildEnemyPath (minimap and energy scatter read them at runtime);
    ///  3. BuildNodes placed / duplicated by PlaceBuildNodes (13 nodes, all three node lists re-wired);
    ///  4. buildings and vehicles that stood on the new route moved to their new Layout spots (delta move, so a
    ///     second run is a no-op);
    ///  5. Livestock District, chicken run, sheep meadow, fish lake and delivery truck built by FarmWorldBuilder
    ///     (Level_02/FarmExpansion), then the ring farm (Level_02/FarmLife) rebuilt so its terrain paint returns;
    ///  6. ValidateLayout (road gaps, overlaps, node camera rays) + the V2 clearance report.
    /// Rebuild order after a FULL Level 02 build: full build -> this menu -> lighting/sky/occlusion menus.</summary>
    public static partial class Level02Builder
    {
        private const string Level02ScenePath = "Assets/_Game/Scenes/Levels/Level_02.unity";

        private struct Move
        {
            public string Group;
            public string Name;
            public Vector2 From;
            public Vector2 To;
            public float Yaw; // NaN = keep the rotation

            public Move(string group, string name, float fx, float fz, float tx, float tz, float yaw = float.NaN)
            {
                Group = group;
                Name = name;
                From = new Vector2(fx, fz);
                To = new Vector2(tx, tz);
                Yaw = yaw;
            }
        }

        /// <summary>Old -> new spots (must match Level02Layout.Buildings / Level02Dressing.PlaceVehicles).</summary>
        private static readonly Move[] V2Moves =
        {
            // 2026-11-18: 34.5,-1.2 sat half on the UFO landing pad (UFO Base HQ pad, r 2.65 + beacons / charger).
            // Later the same day the square UFO base compound took 1.8 m more (its back fence at x 38.5): 42.8.
            // The extra lines move scenes that still have the house at an earlier spot.
            new Move("Buildings", "House_Village_01", 21.5f, -9.8f, 42.8f, -1.2f),
            new Move("Buildings", "House_Village_01", 34.5f, -1.2f, 42.8f, -1.2f),
            new Move("Buildings", "House_Village_01", 41f, -1.2f, 42.8f, -1.2f),
            new Move("Buildings", "House_Village_03", 16.5f, -25f, 21.6f, -27.6f),
            new Move("Buildings", "Windmill", 29f, -22.5f, 35.6f, -28.2f),
            new Move("Buildings", "MarketStall_01", 4.5f, -17f, 4.1f, -17.3f),
            // Market stalls: north of the square base compound, south of the (moved) delivery lane, a gap for the
            // vendor between them. The emergency wind pump left the base's back-right corner for the old south part
            // of the village lane (the village truck now turns at z 14.5).
            new Move("Buildings", "MarketStall_02", 21.6f, 13f, 21.6f, 12.4f, -14f),
            new Move("Buildings", "MarketStall_02", 22.6f, 11f, 21.6f, 12.4f, -14f),
            new Move("Buildings", "MarketStall_02", 10.5f, -19.2f, 21.6f, 12.4f, -14f),
            // Stall 03 joins the village lane's free south end (the delivery truck's east 3-point turn needs its old spot).
            new Move("Buildings", "MarketStall_03", 26.8f, 12.3f, 44f, -7.5f, 90f),
            new Move("Buildings", "MarketStall_03", 26.8f, 13.25f, 44f, -7.5f, 90f),
            new Move("Buildings", "MarketStall_03", 26.2f, 11.1f, 44f, -7.5f, 90f),
            new Move("Buildings", "MarketStall_03", 15.2f, -15.2f, 44f, -7.5f, 90f),
            new Move("Buildings", "EmergencyTower", 36.8f, 9.4f, 44.6f, 6.7f),
            new Move("Buildings", "PF_Well_Stone", 6f, -2.5f, 3.9f, 8.4f),
            new Move("Buildings", "PF_Well", 3.6f, -10.8f, 3.9f, -6.4f),
            new Move("Vehicles", "PF_Vehicle_Van", 15.8f, -10.8f, 37f, -13.5f),
        };

        [MenuItem("AlienDefense/Setup/Level 02/Apply Play Bounds (cliff to cliff)")]
        public static void ApplyPlayBoundsMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (EditorSceneManager.GetActiveScene().path != Level02ScenePath) EditorSceneManager.OpenScene(Level02ScenePath, OpenSceneMode.Single);
            GameObject level = GameObject.Find("Level_02");
            Debug.Log(ApplyPlayBounds(level != null ? level.transform : null));
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        }

        /// <summary>LevelBounds = Level02Layout MinX..MaxX / MinZ..MaxZ (UFO flight area, camera clamp, minimap
        /// mapping and energy reachability all read it). Same values the full build writes.</summary>
        public static string ApplyPlayBounds(Transform level)
        {
            var bounds = level != null ? level.GetComponentInChildren<LevelBounds>(true) : null;
            if (bounds == null) return "[Level02] LevelBounds not found";
            var so = new SerializedObject(bounds);
            Vector2 oldC = so.FindProperty("_center").vector2Value, oldE = so.FindProperty("_extents").vector2Value;
            so.FindProperty("_center").vector2Value = new Vector2((MinX + MaxX) * 0.5f, (MinZ + MaxZ) * 0.5f);
            so.FindProperty("_extents").vector2Value = new Vector2((MaxX - MinX) * 0.5f, (MaxZ - MinZ) * 0.5f);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(bounds);

            // The follow camera sits ~15 m +X of the UFO: with the UFO at the bottom (+X) edge it looks over the bottom
            // cliff, and the pines on that cliff fill the screen. Those (and only those) are switched off, recorded on
            // Level_02/PlayBoundsRecord so a re-run restores them first.
            Transform recordT = level.Find("PlayBoundsRecord");
            if (recordT == null)
            {
                recordT = new GameObject("PlayBoundsRecord").transform;
                recordT.SetParent(level, false);
            }

            var record = recordT.GetComponent<AlienDefense.Environment.FarmWorldRecord>() ?? recordT.gameObject.AddComponent<AlienDefense.Environment.FarmWorldRecord>();
            foreach (GameObject g in record.HiddenScenery) if (g != null) g.SetActive(true);
            var hidden = new List<GameObject>();
            foreach (string group in new[] { "Vegetation/CliffTrees", "Vegetation/Trees" })
            {
                Transform t = level.Find(group);
                if (t == null) continue;
                foreach (Transform tree in t)
                {
                    Vector3 p = tree.position;
                    if (tree.gameObject.activeSelf && p.x > MaxX + 2f && p.x < MaxX + 20f && Mathf.Abs(p.z) < MaxZ + 4f)
                    {
                        tree.gameObject.SetActive(false);
                        hidden.Add(tree.gameObject);
                    }
                }
            }

            record.HiddenScenery = hidden.ToArray();
            return "[Level02] LevelBounds X " + (oldC.x - oldE.x) + ".." + (oldC.x + oldE.x) + ", Z " + (oldC.y - oldE.y) + ".." + (oldC.y + oldE.y)
                + " -> X " + MinX + ".." + MaxX + ", Z " + MinZ + ".." + MaxZ + "; bottom-cliff trees hidden for the camera: " + hidden.Count;
        }

        [MenuItem("AlienDefense/Setup/Level 02/Apply Farm Expansion V2 (road, nodes, livestock, lake, truck)")]
        public static void ApplyFarmExpansionV2Menu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(ApplyFarmExpansionV2(true));
        }

        public static string ApplyFarmExpansionV2(bool save)
        {
            if (EditorApplication.isPlaying) return "[FarmExpansionV2] stop Play mode first";
            Report.Clear();
            _rng = new System.Random(Seed);
            if (EditorSceneManager.GetActiveScene().path != Level02ScenePath) EditorSceneManager.OpenScene(Level02ScenePath, OpenSceneMode.Single);
            GameObject levelGo = GameObject.Find("Level_02");
            if (levelGo == null) return "[FarmExpansionV2] Level_02 root not found";
            Transform level = levelGo.transform;
            Terrain terrain = level.GetComponentInChildren<Terrain>(true);
            if (terrain == null) return "[FarmExpansionV2] terrain not found";

            float oldLength = PathLength(level.Find("Gameplay/EnemySpawners/EnemyPath"));
            int oldNodes = CountNodes(level.Find("Gameplay/BuildNodes"));

            PrepareRoads();
            BuildDistanceFields();
            BuildYards();

            // 1. terrain: splat from the source data, lake bowl + dark bed
            TerrainData td = terrain.terrainData;
            float[,,] splat = PaintSplat();
            PaintLakeBed(splat);
            td.SetAlphamaps(0, 0, splat);
            CarveLake(td);
            EditorUtility.SetDirty(td);

            // 2. enemy path
            Transform path = level.Find("Gameplay/EnemySpawners/EnemyPath");
            RebuildEnemyPath(path, terrain);
            float newLength = PathLength(path);

            // 3. build nodes
            Transform gameplay = level.Find("Gameplay");
            Transform nodes = level.Find("Gameplay/BuildNodes");
            Transform firstNode = nodes.childCount > 0 ? nodes.GetChild(0) : null;
            float nodeHeight = firstNode != null ? firstNode.position.y - Ground(terrain, new Vector2(firstNode.position.x, firstNode.position.z)) : 0f;
            PlaceBuildNodes(gameplay, new Anchor { Transform = nodes, HeightAboveGround = nodeHeight }, terrain);

            // 4. relocations
            int moved = 0;
            foreach (Move m in V2Moves) moved += MoveObject(level, m, terrain) ? 1 : 0;
            Transform scooter = level.Find("Vehicles/Scooter_Ambient");
            if (scooter != null)
            {
                Object.DestroyImmediate(scooter.gameObject); // replaced at source by the Farm Fresh delivery truck
                Report.Add("Scooter_Ambient removed (Level02Dressing no longer spawns it).");
            }

            // 5. new zones, then the ring farm (its terrain paint was replaced in step 1)
            string content = FarmWorldBuilder.BuildExpansionContent(level, terrain, _mainRoadSamples, BuildNodeXZ, MainRoadWidth);
            string ring = FarmWorldBuilder.Build(false);

            // 6. play area cliff to cliff, then validation
            Report.Add(ApplyPlayBounds(level));
            ValidateLayout(level);
            string summary = "[FarmExpansionV2] EnemyPath " + oldLength.ToString("0.0") + " m -> " + newLength.ToString("0.0") + " m ("
                + ((newLength / Mathf.Max(1f, oldLength) - 1f) * 100f).ToString("+0;-0") + "%), BuildNodes " + oldNodes + " -> " + CountNodes(nodes)
                + ", relocated " + moved + "\n" + string.Join("\n", Report) + "\n" + content + "\n" + ring;

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            if (save)
            {
                AssetDatabase.SaveAssets();
                EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            }

            return summary;
        }

        private static float PathLength(Transform path)
        {
            float length = 0f;
            if (path == null) return 0f;
            for (int i = 1; i < path.childCount; i++) length += Vector3.Distance(path.GetChild(i - 1).position, path.GetChild(i).position);
            return length;
        }

        private static int CountNodes(Transform nodes)
        {
            int n = 0;
            if (nodes == null) return 0;
            foreach (Transform t in nodes)
            {
                if (t.gameObject.activeSelf && t.GetComponent<BuildNode>() != null) n++;
            }

            return n;
        }

        /// <summary>Moves the named object standing near From by (To - From); skips it when it already sits near To.</summary>
        /// <summary>The square UFO base compound's room (called by the base integrator before it lays out Level 02):
        /// applies every V2 relocation (idempotent) and stands the market vendor between the moved stalls. Returns a
        /// short report.</summary>
        public static string ApplyBaseClearanceMoves(UnityEngine.SceneManagement.Scene scene)
        {
            Transform level = null;
            Terrain terrain = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == "Level_02") level = root.transform;
                if (terrain == null) terrain = root.GetComponentInChildren<Terrain>(true);
            }

            if (level == null || terrain == null) return "Level_02 root / terrain not found - no moves";
            Report.Clear();
            int moved = 0;
            foreach (Move m in V2Moves) moved += MoveObject(level, m, terrain) ? 1 : 0;
            foreach (Transform t in level.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != "Zombie_MarketVendor") continue;
                Vector2 spot = FarmWorldBuilder.MarketVendorSpot;
                if (Vector2.Distance(new Vector2(t.position.x, t.position.z), spot) > 0.05f)
                {
                    Undo.RecordObject(t, "Move market vendor");
                    t.SetPositionAndRotation(new Vector3(spot.x, Ground(terrain, spot), spot.y), Quaternion.Euler(0f, FarmWorldBuilder.MarketVendorYaw, 0f));
                    moved++;
                }
            }

            return $"Level 02 base clearance: {moved} moved";
        }

        private static bool MoveObject(Transform level, Move m, Terrain terrain)
        {
            Transform group = level.Find(m.Group);
            if (group == null) return false;
            foreach (Transform t in group.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != m.Name) continue;
                var xz = new Vector2(t.position.x, t.position.z);
                if (Vector2.Distance(xz, m.To) < 0.3f) return false; // already moved
                if (Vector2.Distance(xz, m.From) > 2.5f) continue;
                // Absolute target (objects stand on their layout spots): re-runs and chained moves cannot drift.
                Vector2 target = m.To;
                float lift = t.position.y - Ground(terrain, xz);
                Undo.RecordObject(t, "Move Level 02 building");
                t.position = new Vector3(target.x, Ground(terrain, target) + lift, target.y);
                if (!float.IsNaN(m.Yaw))
                {
                    t.rotation = Quaternion.Euler(0f, m.Yaw, 0f);
                }

                Report.Add("moved " + m.Name + " " + m.From + " -> " + m.To);
                return true;
            }

            Report.Add("WARNING: " + m.Name + " not found near " + m.From);
            return false;
        }

        private static void CarveLake(TerrainData td)
        {
            int res = td.heightmapResolution;
            Vector2 c = FarmWorldBuilder.PondCentre, r = FarmWorldBuilder.PondRadii * 1.05f;
            int x0 = Mathf.Clamp(Mathf.FloorToInt((c.x - r.x - TerrainOrigin.x) / TerrainSize.x * (res - 1)), 0, res - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt((c.x + r.x - TerrainOrigin.x) / TerrainSize.x * (res - 1)), 0, res - 1);
            int z0 = Mathf.Clamp(Mathf.FloorToInt((c.y - r.y - TerrainOrigin.z) / TerrainSize.z * (res - 1)), 0, res - 1);
            int z1 = Mathf.Clamp(Mathf.CeilToInt((c.y + r.y - TerrainOrigin.z) / TerrainSize.z * (res - 1)), 0, res - 1);
            int w = x1 - x0 + 1, h = z1 - z0 + 1;
            var heights = new float[h, w];
            for (int z = 0; z < h; z++)
            {
                for (int x = 0; x < w; x++)
                {
                    var p = new Vector2(TerrainOrigin.x + (x0 + x) / (float)(res - 1) * TerrainSize.x, TerrainOrigin.z + (z0 + z) / (float)(res - 1) * TerrainSize.z);
                    heights[z, x] = (GroundHeightAt(p) - FarmWorldBuilder.PondBowl(p)) / TerrainSize.y;
                }
            }

            td.SetHeights(x0, z0, heights);
            Report.Add("Fish lake bowl carved into the terrain heights (max " + FarmWorldBuilder.PondBowlDepth + " m, no holes, no new collider on the ground).");
        }

        private static void PaintLakeBed(float[,,] splat)
        {
            int n = splat.GetLength(0);
            for (int z = 0; z < n; z++)
            {
                for (int x = 0; x < n; x++)
                {
                    var p = new Vector2(TerrainOrigin.x + (x + 0.5f) / n * TerrainSize.x, TerrainOrigin.z + (z + 0.5f) / n * TerrainSize.z);
                    float e = FarmWorldBuilder.PondEllipse(p);
                    if (e > 1.1f) continue;
                    float bed = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.82f, 1.05f, e));
                    float shore = Mathf.Clamp01(1f - Mathf.Abs(e - 1f) / 0.12f) * 0.6f; // a wet light-dirt band on the waterline
                    float dark = bed, light = Mathf.Max(0f, shore - bed * 0.5f);
                    float rest = Mathf.Max(0f, 1f - dark - light);
                    float g0 = splat[z, x, 0], g1 = splat[z, x, 1];
                    if (g0 + g1 < 1e-3f)
                    {
                        g0 = 1f; // a road or clearing texel: the remainder becomes grass
                        g1 = 0f;
                    }

                    float sum = g0 + g1;
                    splat[z, x, 0] = rest * g0 / sum;
                    splat[z, x, 1] = rest * g1 / sum;
                    splat[z, x, 2] = light;
                    splat[z, x, 3] = dark;
                }
            }
        }
    }
}
