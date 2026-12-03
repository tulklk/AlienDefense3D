using System.Collections.Generic;
using System.Text;
using AlienDefense.EditorTools.TowerModels;
using AlienDefense.Environment;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static AlienDefense.EditorTools.Level02Farm.FarmKit;

namespace AlienDefense.EditorTools.Level02Farm
{
    /// <summary>Builds the Level 02 "living farm" in the flat ring of land between the combat area (LevelBounds) and
    /// the cliffs - nothing is added inside the play area, the enemy road, the build nodes and the UFO zone are
    /// untouched. Owns ONE root (Level_02/FarmLife) and rebuilds it from scratch every run with fixed seeds, so it
    /// is idempotent: original trees / bushes / rocks under the new fields are switched off (and recorded on the
    /// root so the next run or Remove switches exactly those back on), and the terrain splat is repainted in the
    /// zone rectangles. Zones: A entrance + chickens (top band), B wheat + harvester, C corn + plough (left band),
    /// D ranch, E orchard + greenhouse (right band), F machinery depot, G village + truck loop (bottom band).</summary>
    public static partial class FarmWorldBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/Levels/Level_02.unity";
        private const string RootName = "FarmLife";
        private const string CowPrefab = "Assets/_Game/Prefabs/Level02/Animals/PF_Cow.prefab";
        private const string SheepPrefab = "Assets/_Game/Prefabs/Level02/Animals/PF_Sheep.prefab";
        private const string BuildingFolder = "Assets/_Game/Prefabs/Level02/Buildings/";
        private const string VehicleFolder = "Assets/_Game/Prefabs/Level02/Vehicles/";

        private const int LayerGrass = 0, LayerGrassDry = 1, LayerDirt = 2, LayerDirtDark = 3;

        private sealed class Paint
        {
            public Rect Area;
            public int Layer;
            public float Strength;
        }

        private sealed class Ctx
        {
            public Terrain Terrain;
            public Transform Farm;
            public readonly List<Rect> Footprints = new List<Rect>();
            public readonly List<Paint> Paints = new List<Paint>();
            public readonly StringBuilder Log = new StringBuilder();
            public int Moving, Parked, Workers, Animals;

            public float H(float x, float z) => Terrain.SampleHeight(new Vector3(x, 0f, z)) + Terrain.transform.position.y;
            public Vector3 P(float x, float z) => new Vector3(x, H(x, z), z);
        }

        [MenuItem("AlienDefense/Setup/Level 02/Build Farm World")]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(Build(true));
        }

        [MenuItem("AlienDefense/Setup/Level 02/Remove Farm World")]
        public static void RemoveMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            OpenScene();
            Transform level = LevelRoot();
            if (level != null) RemoveOld(level);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            Debug.Log("[FarmWorld] removed (terrain paint is kept - restore TD_Level02 from the backup to undo it)");
        }

        private static void OpenScene()
        {
            if (EditorSceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        private static Transform LevelRoot()
        {
            GameObject go = GameObject.Find("Level_02");
            return go != null ? go.transform : null;
        }

        private static void RemoveOld(Transform level)
        {
            Transform old = level.Find(RootName);
            if (old == null) return;
            var record = old.GetComponent<FarmWorldRecord>();
            if (record != null)
            {
                foreach (GameObject g in record.HiddenScenery)
                {
                    if (g != null) g.SetActive(true);
                }
            }

            Object.DestroyImmediate(old.gameObject);
        }

        public static string Build(bool save)
        {
            OpenScene();
            Transform level = LevelRoot();
            if (level == null) return "[FarmWorld] Level_02 root not found";
            Terrain terrain = level.GetComponentInChildren<Terrain>(true);
            if (terrain == null) return "[FarmWorld] terrain not found";

            RemoveOld(level);
            FarmModels.ClearCaches();
            FarmWorkers.Report.Clear();
            var farm = new GameObject(RootName);
            farm.transform.SetParent(level, false);
            var record = farm.AddComponent<FarmWorldRecord>();
            var c = new Ctx { Terrain = terrain, Farm = farm.transform };

            BuildEntrance(c);
            BuildWheat(c);
            BuildCornAndPlough(c);
            BuildRanch(c);
            BuildOrchard(c);
            BuildDepot(c);
            BuildVillage(c);

            record.HiddenScenery = HideScenery(level, c);
            PaintTerrain(c);
            Validate(level, farm.transform, c);

            foreach (string r in FarmWorkers.Report) c.Log.AppendLine("  " + r);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            if (save)
            {
                AssetDatabase.SaveAssets();
                EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            }

            return "[FarmWorld] built: moving vehicles " + c.Moving + ", parked " + c.Parked + ", workers " + c.Workers + ", animals " + c.Animals + "\n" + c.Log;
        }

        // ------------------------------------------------------------------ helpers

        private static Transform Zone(Ctx c, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(c.Farm, false);
            return go.transform;
        }

        private static Transform Group(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static Rect R(float x0, float z0, float x1, float z1) => Rect.MinMaxRect(Mathf.Min(x0, x1), Mathf.Min(z0, z1), Mathf.Max(x0, x1), Mathf.Max(z0, z1));

        private static void PaintRect(Ctx c, float x0, float z0, float x1, float z1, int layer, float strength) =>
            c.Paints.Add(new Paint { Area = R(x0, z0, x1, z1), Layer = layer, Strength = strength });

        /// <summary>Static prop: one mesh, the farm material, batching-static.</summary>
        private static GameObject Put(Ctx c, Transform parent, string name, Mesh mesh, float x, float z, float yaw, bool isStatic = true, Material material = null)
        {
            GameObject go = material != null
                ? Part(name, parent, mesh, Vector3.zero, Quaternion.identity, material)
                : Part(name, parent, mesh, Vector3.zero, Quaternion.identity);
            go.transform.SetPositionAndRotation(c.P(x, z), Quaternion.Euler(0f, yaw, 0f));
            if (isStatic) MarkStatic(go);
            return go;
        }

        private static GameObject PutPrefab(Ctx c, Transform parent, string path, float x, float z, float yaw, float scale = 1f)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null)
            {
                c.Log.AppendLine("  missing prefab " + path);
                return null;
            }

            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            // decoration outside the play area: nothing the UFO beam, towers or physics could ever pick up
            foreach (MonoBehaviour mb in go.GetComponentsInChildren<MonoBehaviour>(true))
            {
                string n = mb.GetType().Name;
                if (n.Contains("Absorbable") || n.Contains("Capture") || n.Contains("Immune")) Object.DestroyImmediate(mb);
            }

            foreach (Rigidbody rb in go.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rb);
            foreach (Collider col in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);
            go.transform.position = c.P(x, z);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * asset.transform.rotation;
            go.transform.localScale = asset.transform.localScale * scale;
            return go;
        }

        private static void StaticTree(GameObject go)
        {
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) MarkStatic(t.gameObject);
        }

        private static void Fence(Ctx c, Transform parent, string name, Vector2[] pts, bool white = false)
        {
            Vector3 origin = c.P(pts[0].x, pts[0].y);
            var local = new Vector3[pts.Length];
            for (int i = 0; i < pts.Length; i++) local[i] = c.P(pts[i].x, pts[i].y) - origin;
            GameObject go = Part(name, parent, FarmModels.FenceLine(local, name, white), origin, Quaternion.identity);
            MarkStatic(go);
        }

        private static Vector2 V(float x, float z) => new Vector2(x, z);

        private static Mesh Cluster(string name, System.Action<ProcMesh> build) => FarmModels.PropCluster(name, build);

        // ------------------------------------------------------------------ routes

        /// <summary>Back-and-forth field passes along X (one lane per z), U-turn arcs past the far end, and a return
        /// run along a headland at returnX so the loop closes (even lane count).</summary>
        private static List<Vector3> Serpentine(Ctx c, float xStart, float xEnd, float[] lanes, float bulge, float returnX)
        {
            var pts = new List<Vector3>();
            for (int i = 0; i < lanes.Length; i++)
            {
                bool forward = i % 2 == 0;
                float a = forward ? xStart : xEnd, b = forward ? xEnd : xStart;
                float dir = Mathf.Sign(b - a);
                pts.Add(c.P(a, lanes[i]));
                pts.Add(c.P(b, lanes[i]));
                if (i == lanes.Length - 1) break;
                float zMid = (lanes[i] + lanes[i + 1]) * 0.5f, half = lanes[i] - zMid;
                for (int k = 1; k < 7; k++)
                {
                    float phi = Mathf.PI * k / 7f;
                    pts.Add(c.P(b + dir * bulge * Mathf.Sin(phi), zMid + half * Mathf.Cos(phi)));
                }
            }

            float last = lanes[lanes.Length - 1], first = lanes[0];
            float s = Mathf.Sign(first - last);
            pts.Add(c.P(Mathf.Lerp(xStart, returnX, 0.6f), last));
            pts.Add(c.P(returnX, last + s * 1.2f));
            pts.Add(c.P(returnX, first - s * 1.2f));
            pts.Add(c.P(Mathf.Lerp(xStart, returnX, 0.6f), first));
            return pts;
        }

        private static float RouteDistance(List<Vector3> pts, Vector3 target)
        {
            float best = float.MaxValue, bestD = 0f, acc = 0f;
            var t2 = new Vector2(target.x, target.z);
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 a3 = pts[i], b3 = pts[(i + 1) % pts.Count];
                var a = new Vector2(a3.x, a3.z);
                var b = new Vector2(b3.x, b3.z);
                float len = Vector2.Distance(a, b);
                float u = len > 1e-4f ? Mathf.Clamp01(Vector2.Dot(t2 - a, b - a) / (len * len)) : 0f;
                float d = Vector2.Distance(t2, a + (b - a) * u);
                if (d < best)
                {
                    best = d;
                    bestD = acc + u * len;
                }

                acc += len;
            }

            return bestD;
        }

        private static FarmMachineRoute Drive(Ctx c, FarmModels.VehicleRig rig, List<Vector3> pts, float speed, float startFraction)
        {
            var route = rig.Root.AddComponent<FarmMachineRoute>();
            float length = 0f;
            for (int i = 0; i < pts.Count; i++) length += Vector3.Distance(pts[i], pts[(i + 1) % pts.Count]);
            route.Configure(pts.ToArray(), speed, length * startFraction, rig.Wheels.ToArray(), rig.Radii.ToArray(), rig.Body);
            rig.Root.transform.SetPositionAndRotation(pts[0], Quaternion.LookRotation(pts[1] - pts[0], Vector3.up));
            c.Moving++;
            return route;
        }

        private static void Park(Ctx c, FarmModels.VehicleRig rig, float x, float z, float yaw)
        {
            rig.Root.transform.SetPositionAndRotation(c.P(x, z), Quaternion.Euler(0f, yaw, 0f));
            StaticTree(rig.Root);
            foreach (Transform s in rig.Spinners)
            {
                foreach (Transform t in s.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            }

            c.Parked++;
        }

        private static Material _smokeMaterial;

        /// <summary>The farm houses' own chimney smoke material (soft alpha puff), reused for exhaust and dust.</summary>
        private static Material SmokeMaterial()
        {
            if (_smokeMaterial != null) return _smokeMaterial;
            var house = AssetDatabase.LoadAssetAtPath<GameObject>(BuildingFolder + "PF_FarmHouse_01.prefab");
            var r = house != null ? house.GetComponentInChildren<ParticleSystemRenderer>(true) : null;
            _smokeMaterial = r != null ? r.sharedMaterial : null;
            return _smokeMaterial;
        }

        /// <summary>A few soft puffs (exhaust smoke / plough dust): max 10 particles, world space, no shadows. Off
        /// screen the particle system culls itself.</summary>
        private static void Puff(Ctx c, Transform parent, string name, Vector3 localPos, Color colour, float rate, float size, float life, float rise)
        {
            Material mat = SmokeMaterial();
            if (mat == null)
            {
                c.Log.AppendLine("  no smoke material found, " + name + " skipped");
                return;
            }

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = life;
            main.startSpeed = rise;
            main.startSize = size;
            main.startColor = colour;
            main.maxParticles = 10;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.02f;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = rate;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.06f;
            ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 1.8f)));
            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.55f, 0.15f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = mat;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
        }

        private static void Spin(Transform t, Vector3 axis, float degPerSec, Renderer visibility)
        {
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            t.gameObject.AddComponent<AmbientSpinner>().Configure(axis, degPerSec, visibility);
        }

        /// <summary>Field of swap strips along X lanes: each segment has a Before and After strip; the machine route
        /// flips them as it passes (distance from the projection of the flip point on the route).</summary>
        private static void SwapField(Ctx c, Transform parent, FarmMachineRoute route, List<Vector3> pts, float[] lanes, float x0, float x1, int segments,
            float laneWidth, CropKind before, CropStage beforeStage, CropKind after, CropStage afterStage, float flipOffset, float xStart, float xEnd)
        {
            var entries = new List<(float d, GameObject b, GameObject a)>();
            float segLen = (x1 - x0) / segments;
            for (int i = 0; i < lanes.Length; i++)
            {
                bool forward = i % 2 == 0;
                float dir = forward ? Mathf.Sign(xEnd - xStart) : -Mathf.Sign(xEnd - xStart);
                for (int k = 0; k < segments; k++)
                {
                    float sx0 = x0 + k * segLen, sx1 = sx0 + segLen, cx = (sx0 + sx1) * 0.5f;
                    int seed = (i * segments + k) % 3;
                    GameObject b = Put(c, parent, "Strip_L" + i + "_S" + k + "_Before", FarmModels.CropStrip(before, beforeStage, laneWidth, segLen, seed), cx, lanes[i], 90f, false, WindMaterial);
                    GameObject a = Put(c, parent, "Strip_L" + i + "_S" + k + "_After", FarmModels.CropStrip(after, afterStage, laneWidth, segLen, seed), cx, lanes[i], 90f, false, WindMaterial);
                    a.SetActive(false);
                    float far = dir > 0f ? sx1 : sx0;
                    float flipX = far + dir * flipOffset;
                    float laneEnd = dir > 0f ? Mathf.Max(xStart, xEnd) : Mathf.Min(xStart, xEnd);
                    flipX = dir > 0f ? Mathf.Min(flipX, laneEnd - 0.05f) : Mathf.Max(flipX, laneEnd + 0.05f);
                    entries.Add((RouteDistance(pts, new Vector3(flipX, 0f, lanes[i])), b, a));
                }
            }

            entries.Sort((p, q) => p.d.CompareTo(q.d));
            var d = new float[entries.Count];
            var bs = new GameObject[entries.Count];
            var afters = new GameObject[entries.Count];
            for (int i = 0; i < entries.Count; i++)
            {
                d[i] = entries[i].d;
                bs[i] = entries[i].b;
                afters[i] = entries[i].a;
            }

            route.ConfigureSwaps(d, bs, afters);
        }

        // ------------------------------------------------------------------ A: entrance, main farm road, chickens

        private static void BuildEntrance(Ctx c)
        {
            Transform z = Zone(c, "A_Entrance");
            PaintRect(c, -42.5f, -31f, -39.5f, -4f, LayerDirt, 0.9f);   // main farm road along the top band
            PaintRect(c, -49f, -19.6f, -42.5f, -16.4f, LayerDirt, 0.9f); // spur through the gate from the hills
            PaintRect(c, -46.5f, -27.5f, -43.5f, -22f, LayerDirtDark, 0.55f); // trampled, scorched yard
            c.Footprints.Add(R(-49f, -31.5f, -37.2f, -3f));

            Put(c, z, "FarmGate", FarmModels.Gate(6f), -47f, -18f, 90f);
            Fence(c, z, "GateFenceS", new[] { V(-47f, -30f), V(-47f, -21.2f) });
            Fence(c, z, "GateFenceN", new[] { V(-47f, -14.8f), V(-47f, -4.5f) });
            Put(c, z, "WaterTower", FarmModels.WaterTower(), -44.6f, -27.4f, 20f);
            Put(c, z, "QuarantineSign", FarmModels.WarningSign(), -45.6f, -21.6f, 90f);
            Put(c, z, "Scarecrow", FarmModels.Scarecrow(), -45.2f, -24.2f, 70f);
            Park(c, FarmModels.HayTrailer(z, "HayWagon"), -44.6f, -11f, 180f);
            Put(c, z, "Supplies", Cluster("EntranceSupplies", pm =>
            {
                FarmModels.Sack(pm, new Vector3(0f, 0f, 0f), 10f);
                FarmModels.Sack(pm, new Vector3(0.6f, 0f, 0.3f), -25f);
                FarmModels.Sack(pm, new Vector3(0.2f, 0.42f, 0.15f), 40f);
                FarmModels.Crate(pm, new Vector3(-0.9f, 0f, 0.9f), 8f, FarmKit.Apple);
                FarmModels.Crate(pm, new Vector3(-0.9f, 0.44f, 0.9f), -6f, FarmKit.Carrot);
                FarmModels.HayBale(pm, new Vector3(0.9f, 0.25f, -1.1f), 12f);
                FarmModels.HayBale(pm, new Vector3(-0.1f, 0.25f, -1.3f), -8f);
                FarmModels.HayBale(pm, new Vector3(0.4f, 0.75f, -1.2f), 3f);
                using (pm.At(new Vector3(-1.4f, 0.3f, -0.6f), new Vector3(0f, 0f, 90f))) pm.Cylinder(C(BarnRed), 0.3f, 0.3f, 0.9f, 10); // knocked-over drum
                using (pm.At(new Vector3(-1.5f, 0.02f, -0.6f), Vector3.zero, new Vector3(1.4f, 0.03f, 0.9f))) pm.Sphere(C(Necro), 0.5f, 8, 4);      // necro spill
            }), -44.4f, -6.6f, 0f);
            Put(c, z, "RoundBales", Cluster("EntranceRoundBales", pm =>
            {
                FarmModels.RoundBale(pm, new Vector3(0f, 0f, 0f), 0f);
                FarmModels.RoundBale(pm, new Vector3(1.4f, 0f, 0.2f), 8f);
                FarmModels.RoundBale(pm, new Vector3(0.7f, 1.1f, 0.1f), 4f);
            }), -44.8f, -31.2f, 90f);

            // hay carrier walks the farm road between the bale stack and the wagon
            AddWalker(c, z, "Zombie_HayCarrier", FarmWorkers.DenimPrefab, FarmWorkers.Activity.CarryWalk,
                new[] { c.P(-43.4f, -29.6f), c.P(-41.6f, -25f), c.P(-41.6f, -16f), c.P(-43f, -12.6f) }, 0.75f, 0.2f);

            // chicken run next to the clothes line (top band, right of the spawn barn)
            Transform run = Group(z, "ChickenRun");
            PaintRect(c, -47f, 16.5f, -41f, 27f, LayerGrassDry, 0.65f);
            c.Footprints.Add(R(-48f, 15.5f, -40.6f, 28f));
            Put(c, run, "ChickenCoop", FarmModels.ChickenCoop(), -45.6f, 21.5f, 90f);
            Fence(c, run, "ChickenFence", new[] { V(-47f, 16.5f), V(-41f, 16.5f), V(-41f, 20.5f) });
            Fence(c, run, "ChickenFence2", new[] { V(-41f, 22.5f), V(-41f, 27f), V(-47f, 27f), V(-47f, 16.5f) });
            Put(c, run, "Feeder", FarmModels.Trough(1.6f, FarmKit.Wheat), -43f, 25.6f, 0f);
            for (int i = 0; i < 8; i++)
            {
                FarmModels.CritterRig hen = FarmModels.Chicken(run, "Chicken_" + i, i);
                hen.Root.transform.SetPositionAndRotation(c.P(-44.6f + (i % 4) * 0.9f, 18.4f + (i / 4) * 3.4f + (i % 2) * 0.6f), Quaternion.Euler(0f, i * 47f, 0f));
                var critter = hen.Root.AddComponent<FarmCritter>();
                critter.Configure(hen.Body, hen.Wings, hen.Visibility, c.P(-43.6f, 22f), new Vector2(2.1f, 4.6f), 0.55f, 38f, 0.035f, 101 + i);
                c.Animals++;
            }
        }

        // ------------------------------------------------------------------ B: wheat + combine harvester

        private static void BuildWheat(Ctx c)
        {
            Transform z = Zone(c, "B_WheatField");
            float[] lanes = { -43f, -40f, -37f, -34f };
            const float fx0 = -34f, fx1 = -4f;
            PaintRect(c, fx0 - 1f, -44.8f, fx1 + 1f, -32.2f, LayerDirt, 0.95f);
            PaintRect(c, -38.6f, -44.6f, -35.2f, -32.4f, LayerDirt, 0.7f); // headland track
            c.Footprints.Add(R(-39.5f, -46f, 1f, -31.5f));

            List<Vector3> pts = Serpentine(c, -34.5f, -2.2f, lanes, 2.6f, -37.4f);
            FarmModels.VehicleRig harvester = FarmModels.Harvester(z, "CombineHarvester");
            FarmMachineRoute route = Drive(c, harvester, pts, 1.7f, 0f);
            foreach (Transform reel in harvester.Spinners) Spin(reel, Vector3.right, -120f, harvester.Body);
            Puff(c, harvester.Root.transform, "ExhaustSmoke", new Vector3(0.7f, 4.15f, -2.3f), new Color(0.55f, 0.55f, 0.55f, 1f), 3f, 0.45f, 1.8f, 0.6f);
            Puff(c, harvester.Root.transform, "ChaffDust", new Vector3(0f, 0.9f, -3.2f), new Color(0.86f, 0.74f, 0.45f, 1f), 4f, 0.9f, 1.5f, 0.3f);
            Transform strips = Group(z, "WheatStrips");
            SwapField(c, strips, route, pts, lanes, fx0, fx1, 5, 3f, CropKind.Wheat, CropStage.Mature, CropKind.Stubble, CropStage.Harvested, -2.9f, -34.5f, -2.2f);
            // field edge: scarecrow + a sign of the outbreak
            Put(c, z, "WheatScarecrow", FarmModels.Scarecrow(), -19f, -31.6f, 100f);
        }

        // ------------------------------------------------------------------ C: corn rows, hoed strip, tractor + plough

        private static void BuildCornAndPlough(Ctx c)
        {
            Transform z = Zone(c, "C_CornAndPlough");
            PaintRect(c, 1.5f, -45.2f, 18.5f, -34.8f, LayerDirtDark, 0.9f);
            PaintRect(c, 2.5f, -34.5f, 17.5f, -32.4f, LayerDirtDark, 0.8f);
            PaintRect(c, 23f, -44.8f, 45f, -32.2f, LayerDirt, 0.95f);
            PaintRect(c, 19.4f, -44.6f, 22.4f, -32.6f, LayerDirt, 0.6f);
            c.Footprints.Add(R(1f, -46f, 47.5f, -31.5f));

            Transform corn = Group(z, "Corn");
            for (int i = 0; i < 4; i++)
            {
                Put(c, corn, "CornBlock_" + i, FarmModels.CropStrip(CropKind.Corn, CropStage.Mature, 4f, 10f, i % 2), 4f + i * 4f, -40f, 0f, true, WindMaterial);
            }

            // freshly hoed strip in front of the corn, a zombie farmer working it
            Put(c, corn, "HoedStrip", FarmModels.CropStrip(CropKind.Furrow, CropStage.Mature, 1.6f, 14f, 0), 10f, -33.5f, 90f, true, WindMaterial);
            Put(c, corn, "HoeWheelbarrow", FarmModels.Wheelbarrow(FarmKit.WetSoil), 14.6f, -32.1f, 200f);
            AddWorker(c, corn, "Zombie_Hoeing", FarmWorkers.FarmerPrefab, FarmWorkers.Activity.Hoe, 9.2f, -32.0f, 180f);

            float[] lanes = { -43f, -40f, -37f, -34f };
            List<Vector3> pts = Serpentine(c, 23f, 45f, lanes, 2.2f, 20.9f);
            FarmModels.VehicleRig tractor = FarmModels.Tractor(z, "Tractor_Plough", TractorGreen, TractorGreenDark);
            FarmModels.Plough(tractor.Hitch);
            FarmMachineRoute route = Drive(c, tractor, pts, 2.0f, 0.35f);
            Puff(c, tractor.Root.transform, "ExhaustSmoke", new Vector3(0.32f, 2.72f, 1.45f), new Color(0.5f, 0.5f, 0.5f, 1f), 3f, 0.35f, 1.6f, 0.6f);
            Puff(c, tractor.Root.transform, "PloughDust", new Vector3(0f, 0.35f, -4.2f), new Color(0.62f, 0.47f, 0.33f, 1f), 4f, 0.8f, 1.4f, 0.25f);
            Transform strips = Group(z, "PloughStrips");
            SwapField(c, strips, route, pts, lanes, 24f, 44f, 4, 3f, CropKind.Soil, CropStage.Mature, CropKind.Furrow, CropStage.Mature, 3.9f, 23f, 45f);
        }

        // ------------------------------------------------------------------ D: ranch (cows, sheep, pigs, feed)

        private static void BuildRanch(Ctx c)
        {
            Transform z = Zone(c, "D_Ranch");
            PaintRect(c, -34f, 34f, -17f, 45.5f, LayerGrassDry, 0.45f);
            PaintRect(c, -22f, 33.6f, -17.4f, 36f, LayerDirtDark, 0.75f); // muddy trough corner
            PaintRect(c, -14f, 34f, -6f, 42.5f, LayerDirtDark, 0.95f);   // pig mud
            PaintRect(c, -34f, 31.2f, -4f, 33.4f, LayerDirt, 0.55f);     // service track
            c.Footprints.Add(R(-35f, 30.8f, -3.5f, 46.8f));

            Fence(c, z, "PastureFence", new[] { V(-34f, 34f), V(-34f, 45.6f), V(-17f, 45.6f), V(-17f, 34f), V(-24f, 34f) });
            Fence(c, z, "PastureFenceGate", new[] { V(-27f, 34f), V(-34f, 34f) });
            Put(c, z, "CowTrough", FarmModels.Trough(2.4f, FarmKit.Straw), -19.6f, 34.7f, 0f);
            Put(c, z, "WaterTrough", FarmModels.Trough(1.8f, FarmKit.Water), -32.6f, 42f, 90f);
            AddWorker(c, z, "Zombie_FeedingCows", FarmWorkers.FarmerPrefab, FarmWorkers.Activity.Feed, -19.6f, 33.1f, 0f);

            var cows = new[] { V(-29.5f, 38.5f), V(-25f, 42.2f), V(-23.5f, 38.6f), V(-19.8f, 36.4f) };
            for (int i = 0; i < cows.Length; i++)
            {
                GameObject cow = PutPrefab(c, z, CowPrefab, cows[i].x, cows[i].y, 40f + i * 75f, 0.95f + 0.04f * (i % 3));
                if (cow == null) continue;
                var w = cow.GetComponent<AnimalWanderer>() ?? cow.AddComponent<AnimalWanderer>();
                w.Configure(i == 3 ? 0.8f : 2.6f, 0.8f); // the last one stays at the trough
                c.Animals++;
            }

            var sheep = new[] { V(-31f, 43.4f), V(-29.2f, 44f), V(-27.6f, 42.6f) };
            for (int i = 0; i < sheep.Length; i++)
            {
                GameObject s = PutPrefab(c, z, SheepPrefab, sheep[i].x, sheep[i].y, 120f + i * 50f, 1f);
                if (s == null) continue;
                var w = s.GetComponent<AnimalWanderer>() ?? s.AddComponent<AnimalWanderer>();
                w.Configure(1.2f, 0.45f);
                c.Animals++;
            }

            // pig pen
            Transform pen = Group(z, "PigPen");
            Fence(c, pen, "PigFence", new[] { V(-14f, 34f), V(-14f, 42.5f), V(-6f, 42.5f), V(-6f, 34f), V(-14f, 34f) });
            Put(c, pen, "PigTrough", FarmModels.Trough(1.8f, FarmKit.Pumpkin), -7.2f, 40.6f, 90f);
            for (int i = 0; i < 4; i++)
            {
                FarmModels.CritterRig pig = FarmModels.Pig(pen, "Pig_" + i, i);
                pig.Root.transform.SetPositionAndRotation(c.P(-12f + i * 1.6f, 36f + (i % 2) * 3f), Quaternion.Euler(0f, 30f + i * 80f, 0f));
                var critter = pig.Root.AddComponent<FarmCritter>();
                critter.Configure(pig.Body, null, pig.Visibility, c.P(-10f, 38.2f), new Vector2(3f, 3.2f), 0.45f, 14f, 0.025f, 201 + i);
                critter.ConfigureRest(0.22f, 80f, new Vector3(0f, 0.26f, 0f));
                c.Animals++;
            }

            Put(c, z, "FeedShed", FarmModels.LeanTo(5f, 3f, FarmKit.BarnRed), -10f, 45.2f, 180f);
            Put(c, z, "FeedSacks", Cluster("RanchFeed", pm =>
            {
                for (int i = 0; i < 5; i++) FarmModels.Sack(pm, new Vector3(-1.6f + i * 0.75f, 0f, 0f), i * 33f);
                FarmModels.HayBale(pm, new Vector3(-0.8f, 0.25f, 0.9f), 0f);
                FarmModels.HayBale(pm, new Vector3(0.3f, 0.25f, 0.9f), 6f);
                FarmModels.HayBale(pm, new Vector3(-0.2f, 0.75f, 0.9f), -4f);
            }), -10f, 44.6f, 180f);
            Park(c, FarmModels.Truck(z, "FeedTruck"), -30.2f, 32.2f, 90f);
            Put(c, z, "TrackHay", Cluster("RanchHay", pm =>
            {
                FarmModels.RoundBale(pm, Vector3.zero, 0f);
                FarmModels.RoundBale(pm, new Vector3(1.4f, 0f, 0f), 10f);
            }), -24.6f, 32.4f, 0f);
        }

        // ------------------------------------------------------------------ E: orchard, greenhouse, vegetable beds

        private static void BuildOrchard(Ctx c)
        {
            Transform z = Zone(c, "E_OrchardGreenhouse");
            PaintRect(c, -3f, 32.5f, 14.5f, 45f, LayerGrassDry, 0.35f);
            PaintRect(c, 14.5f, 36f, 25.5f, 44f, LayerDirt, 0.8f);
            PaintRect(c, 26.4f, 33.4f, 36.6f, 44.6f, LayerDirtDark, 0.85f);
            PaintRect(c, -3f, 31.2f, 37f, 33.2f, LayerDirt, 0.55f); // service track along the field edge
            c.Footprints.Add(R(-3.5f, 30.8f, 37.6f, 46.8f));

            Transform orchard = Group(z, "Orchard");
            float[] xs = { -1f, 3.5f, 8f, 12.5f };
            float[] zs = { 34.6f, 39f, 43.4f };
            int n = 0;
            foreach (float tz in zs)
            {
                foreach (float tx in xs)
                {
                    Color fruit = tz == 39f ? FarmKit.Orange : FarmKit.Apple;
                    Put(c, orchard, "FruitTree_" + n, FarmModels.FruitTree(fruit, n % 3), tx, tz, n * 37f);
                    n++;
                }
            }

            Put(c, orchard, "Harvest", Cluster("OrchardHarvest", pm =>
            {
                FarmModels.Crate(pm, new Vector3(-0.5f, 0f, 0f), 4f, FarmKit.Apple);
                FarmModels.Crate(pm, new Vector3(0.4f, 0f, 0.1f), -8f, FarmKit.Orange);
                FarmModels.Crate(pm, new Vector3(-0.05f, 0.44f, 0.05f), 2f, FarmKit.Apple);
                using (pm.At(new Vector3(1.2f, 0f, -0.4f))) pm.Cylinder(C(Wood), 0.26f, 0.3f, 0.32f, 10, true, true, false);
                for (int k = 0; k < 4; k++) using (pm.At(new Vector3(1.2f + (k % 2) * 0.12f - 0.06f, 0.33f, -0.4f + (k / 2) * 0.12f - 0.06f))) pm.Sphere(C(Apple), 0.09f, 6, 4);
            }), 5.8f, 35.4f, 0f);
            AddWorker(c, orchard, "Zombie_Harvesting", FarmWorkers.DenimPrefab, FarmWorkers.Activity.Harvest, 5.6f, 37.2f, 160f);

            Put(c, z, "Greenhouse", FarmModels.Greenhouse(6.5f, 10f), 20f, 40f, 90f);
            FarmModels.VehicleRig irrigator = FarmModels.Irrigator(z, "Irrigator");
            Park(c, irrigator, 19.6f, 33.6f, 90f);
            foreach (Transform s in irrigator.Spinners) Spin(s, Vector3.up, 90f, irrigator.Body);

            Transform beds = Group(z, "VegetableBeds");
            CropKind[] kinds = { CropKind.Cabbage, CropKind.Carrot, CropKind.Tomato, CropKind.Pumpkin, CropKind.Sunflower };
            for (int i = 0; i < kinds.Length; i++)
            {
                Put(c, beds, "Bed_" + kinds[i], FarmModels.CropStrip(kinds[i], CropStage.Mature, 1.3f, 10f, i), 27.6f + i * 2f, 39f, 0f, true, WindMaterial);
            }

            Put(c, beds, "Bed_Seedlings", FarmModels.CropStrip(CropKind.Cabbage, CropStage.Sprout, 1.3f, 4f, 0), 26.4f - 1.6f, 36f, 0f, true, WindMaterial);
            Put(c, beds, "BedScarecrow", FarmModels.Scarecrow(), 33.6f, 44.6f, 260f);
            Put(c, beds, "Barrow", FarmModels.Wheelbarrow(FarmKit.Pumpkin), 25.4f, 34.2f, 30f);
            Mesh sprinklerPost = FarmModels.MeshCache("Farm_SprinklerPost", () =>
            {
                var pm = new ProcMesh();
                pm.Cylinder(C(MetalDark), 0.04f, 0.04f, 1.1f, 6);
                return pm;
            });
            Mesh sprinklerHead = FarmModels.MeshCache("Farm_SprinklerHead", () =>
            {
                var pm = new ProcMesh();
                using (pm.At(Vector3.zero, new Vector3(0f, 0f, 90f))) pm.Cylinder(C(Metal), 0.025f, 0.025f, 0.9f, 5);
                using (pm.At(new Vector3(-0.45f, 0f, 0f), new Vector3(0f, 0f, 90f))) pm.Cylinder(C(Metal), 0.025f, 0.025f, 0.9f, 5);
                foreach (float s in new[] { -1f, 1f }) using (pm.At(new Vector3(s * 0.45f, 0f, 0f))) pm.Sphere(C(Water), 0.06f, 6, 4);
                return pm;
            });
            foreach (Vector2 p in new[] { V(30.6f, 36.4f), V(32.6f, 41.6f) })
            {
                Put(c, beds, "SprinklerPost", sprinklerPost, p.x, p.y, 0f);
                GameObject head = Put(c, beds, "SprinklerHead", sprinklerHead, p.x, p.y, 0f, false);
                head.transform.position += Vector3.up * 1.1f;
                Spin(head.transform, Vector3.up, 140f, head.GetComponent<Renderer>());
            }

            // irrigation canal + pump along the cliff foot
            Transform canal = Group(z, "Canal");
            Mesh canalMesh = FarmModels.MeshCache("Farm_Canal", () =>
            {
                var pm = new ProcMesh();
                using (pm.At(new Vector3(0f, 0.04f, 0f))) pm.Box(C(Water), new Vector3(40f, 0.06f, 0.7f));
                foreach (float s in new[] { -1f, 1f }) using (pm.At(new Vector3(0f, 0.08f, s * 0.48f))) pm.Box(C(WetSoil), new Vector3(40f, 0.16f, 0.26f));
                return pm;
            });
            Put(c, canal, "CanalWater", canalMesh, 17f, 45.9f, 0f);
            Put(c, canal, "Pump", FarmModels.WaterPumpJack(), 14f, 45.0f, 180f);
            GameObject wheel = Put(c, canal, "PumpWheel", FarmModels.PumpWheel(), 14f, 45.0f, 180f, false);
            wheel.transform.position += new Vector3(0f, 1.0f, 0f) + wheel.transform.right * -0.85f;
            Spin(wheel.transform, Vector3.right, 70f, wheel.GetComponent<Renderer>());
        }

        // ------------------------------------------------------------------ F: machinery depot

        private static void BuildDepot(Ctx c)
        {
            Transform z = Zone(c, "F_MachineryDepot");
            PaintRect(c, 41f, -28f, 56f, -7f, LayerDirt, 0.9f);
            c.Footprints.Add(R(40.5f, -28.5f, 56.5f, -6.5f));

            Put(c, z, "Garage", FarmModels.Garage(12f, 8f), 51f, -19f, 270f);
            Park(c, FarmModels.Tractor(z, "Tractor_Repair", BarnRed, BarnRedDark), 49.4f, -19.4f, 270f);
            AddWorker(c, z, "Zombie_Mechanic", FarmWorkers.MechanicPrefab, FarmWorkers.Activity.Repair, 46.9f, -19.3f, 90f);
            Park(c, FarmModels.Harvester(z, "Harvester_Parked"), 44.6f, -27.1f, 0f);
            Park(c, FarmModels.HayTrailer(z, "Trailer_Parked"), 53.8f, -9.4f, 0f);
            Put(c, z, "FuelTank", FarmModels.FuelTank(), 50.2f, -9.6f, 90f);
            Put(c, z, "Tyres_A", FarmModels.TyreStack(4), 54.6f, -26.2f, 0f);
            Put(c, z, "Tyres_B", FarmModels.TyreStack(3), 54.4f, -24.8f, 30f);
            Put(c, z, "Tyres_C", FarmModels.TyreStack(2), 46.2f, -11.2f, 0f);
            Put(c, z, "DepotDrums", Cluster("DepotDrums", pm =>
            {
                for (int i = 0; i < 4; i++) using (pm.At(new Vector3((i % 2) * 0.7f, 0f, (i / 2) * 0.7f))) pm.Cylinder(C(i == 2 ? FarmKit.TractorGreen : FarmKit.BarnRed), 0.3f, 0.3f, 0.9f, 10);
                using (pm.At(new Vector3(1.6f, 0.01f, 0.2f), Vector3.zero, new Vector3(1.6f, 0.02f, 1.2f))) pm.Sphere(C(Black), 0.6f, 8, 4); // oil stain
                FarmModels.Crate(pm, new Vector3(-0.9f, 0f, 0.3f), 10f, FarmKit.MetalDark);
            }), 47.4f, -13.6f, 0f);
            Put(c, z, "DepotLamp", FarmModels.StreetLamp(), 46.6f, -24.6f, 270f);
            Put(c, z, "DepotSign", FarmModels.WarningSign(), 41.6f, -26.6f, 90f);
        }

        // ------------------------------------------------------------------ G: village + truck loop

        private static void BuildVillage(Ctx c)
        {
            Transform z = Zone(c, "G_FarmVillage");
            PaintRect(c, 41.1f, -23.5f, 46.4f, 41.5f, LayerDirt, 0.85f);
            PaintRect(c, 46.4f, 8f, 56f, 45f, LayerGrassDry, 0.35f);
            c.Footprints.Add(R(39f, -24f, 56.5f, 46.5f));

            GameObject owner = PutPrefab(c, z, BuildingFolder + "PF_FarmHouse_06.prefab", 51.6f, 25f, 270f);
            GameObject worker1 = PutPrefab(c, z, BuildingFolder + "PF_FarmHouse_01.prefab", 51.6f, 37.4f, 270f);
            GameObject worker2 = PutPrefab(c, z, BuildingFolder + "PF_FarmHouse_03.prefab", 51.6f, 12.6f, 270f);
            foreach (GameObject h in new[] { owner, worker1, worker2 }) if (h != null) StaticTree(h);
            GameObject well = PutPrefab(c, z, BuildingFolder + "PF_Well.prefab", 48.2f, 19f, 0f);
            if (well != null) StaticTree(well);
            GameObject p1 = PutPrefab(c, z, VehicleFolder + "PF_Vehicle_PickupBlue.prefab", 48.4f, 31.6f, 180f);
            GameObject p2 = PutPrefab(c, z, VehicleFolder + "PF_Vehicle_PickupOld.prefab", 48.4f, 8.4f, 10f);
            foreach (GameObject p in new[] { p1, p2 })
            {
                if (p == null) continue;
                StaticTree(p);
                c.Parked++;
            }

            Put(c, z, "ProduceStand", FarmModels.ProduceStand(), 40.2f, 29.6f, 90f);
            for (int i = 0; i < 5; i++) Put(c, z, "Lamp_" + i, FarmModels.StreetLamp(), 40.4f, 10f + i * 8f, 90f);
            Put(c, z, "ShadeTree_A", FarmModels.FruitTree(FarmKit.Leaf, 5), 55f, 31.2f, 0f);
            Put(c, z, "ShadeTree_B", FarmModels.FruitTree(FarmKit.Leaf, 6), 55f, 18.8f, 0f);
            Put(c, z, "ShadeTree_C", FarmModels.FruitTree(FarmKit.Leaf, 7), 40.6f, 44f, 0f);
            Fence(c, z, "OwnerPicket", new[] { V(47.2f, 21.4f), V(46.8f, 21.4f) }, true);
            Fence(c, z, "YardPicket", new[] { V(47.2f, 33.6f), V(55.6f, 33.6f) }, true);
            Fence(c, z, "YardPicket2", new[] { V(47.2f, 16.6f), V(55.6f, 16.6f) }, true);
            Put(c, z, "Mailbox", Cluster("Mailbox", pm =>
            {
                using (pm.At(Vector3.zero)) pm.Box(C(Wood), new Vector3(0.08f, 2.4f, 0.08f));
                using (pm.At(new Vector3(0f, 1.25f, 0.05f))) pm.Box(C(BarnRed), new Vector3(0.3f, 0.26f, 0.5f));
            }), 46.9f, 23f, 90f);

            AddWalker(c, z, "Zombie_FarmOwnerPatrol", FarmWorkers.FarmerPrefab, FarmWorkers.Activity.PatrolWalk,
                new[] { c.P(46.9f, 21.8f), c.P(47.1f, 25f), c.P(46.9f, 28.6f) }, 0.6f, 0.5f);

            // farm truck: village lane loop with two short stops (selling at the stand, loading at the yard). Since
            // 2026-11-18 the south U-turn is at z 14.5, in front of the UFO base outpost's security gate - the lane
            // further south (old depot run) is the outpost's flight line and the farmhouse moved onto it.
            List<Vector3> pts = FarmVehicleRoutes.VillageTruck(c.P);
            FarmModels.VehicleRig truck = FarmModels.Truck(z, "FarmTruck");
            FarmMachineRoute route = Drive(c, truck, pts, 3.2f, 0.05f);
            FarmVehicleRoutes.ConfigureVillage(route, c.P);
        }

        // ------------------------------------------------------------------ workers

        private static void AddWorker(Ctx c, Transform parent, string name, string prefab, FarmWorkers.Activity activity, float x, float z, float yaw)
        {
            FarmWorkers.Worker w = FarmWorkers.Create(parent, name, prefab, activity);
            if (w == null) return;
            w.Root.transform.SetPositionAndRotation(c.P(x, z), Quaternion.Euler(0f, yaw, 0f));
            c.Workers++;
        }

        private static void AddWalker(Ctx c, Transform parent, string name, string prefab, FarmWorkers.Activity activity, Vector3[] path, float speed, float start)
        {
            Transform holder = Group(parent, name + "_Route");
            FarmWorkers.Worker w = FarmWorkers.Create(holder, name, prefab, activity);
            if (w == null) return;
            float length = 0f;
            for (int i = 0; i < path.Length - 1; i++) length += Vector3.Distance(path[i], path[i + 1]);
            var route = holder.gameObject.AddComponent<AmbientPedestrianRoute>();
            route.Configure(path, false, new[] { w.Root.transform }, new[] { w.Animator }, new[] { length * start }, new[] { 1 }, speed);
            w.Root.transform.SetPositionAndRotation(path[0], Quaternion.LookRotation(path[1] - path[0], Vector3.up));
            c.Workers++;
        }

        // ------------------------------------------------------------------ scenery + terrain

        private static GameObject[] HideScenery(Transform level, Ctx c)
        {
            var hidden = new List<GameObject>();
            var groups = new List<Transform>();
            Transform veg = level.Find("Vegetation");
            if (veg != null) foreach (Transform g in veg) groups.Add(g);
            Transform rocks = level.Find("Environment/Rocks");
            if (rocks != null) groups.Add(rocks);
            foreach (Transform g in groups)
            {
                foreach (Transform item in g)
                {
                    if (!item.gameObject.activeSelf) continue;
                    var p = new Vector2(item.position.x, item.position.z);
                    foreach (Rect r in c.Footprints)
                    {
                        if (!r.Contains(p)) continue;
                        item.gameObject.SetActive(false);
                        hidden.Add(item.gameObject);
                        break;
                    }
                }
            }

            c.Log.AppendLine("  scenery hidden under the farm: " + hidden.Count);
            return hidden.ToArray();
        }

        private static void PaintTerrain(Ctx c)
        {
            TerrainData td = c.Terrain.terrainData;
            int res = td.alphamapResolution, layers = td.alphamapLayers;
            if (layers < 4)
            {
                c.Log.AppendLine("  terrain has " + layers + " layers, paint skipped");
                return;
            }

            float[,,] map = td.GetAlphamaps(0, 0, res, res);
            Vector3 origin = c.Terrain.transform.position, size = td.size;
            const float feather = 0.9f;
            foreach (Paint p in c.Paints)
            {
                int ax0 = Mathf.Clamp(Mathf.FloorToInt((p.Area.xMin - feather - origin.x) / size.x * res), 0, res - 1);
                int ax1 = Mathf.Clamp(Mathf.CeilToInt((p.Area.xMax + feather - origin.x) / size.x * res), 0, res - 1);
                int az0 = Mathf.Clamp(Mathf.FloorToInt((p.Area.yMin - feather - origin.z) / size.z * res), 0, res - 1);
                int az1 = Mathf.Clamp(Mathf.CeilToInt((p.Area.yMax + feather - origin.z) / size.z * res), 0, res - 1);
                for (int az = az0; az <= az1; az++)
                {
                    for (int ax = ax0; ax <= ax1; ax++)
                    {
                        float wx = origin.x + (ax + 0.5f) / res * size.x, wz = origin.z + (az + 0.5f) / res * size.z;
                        float dx = Mathf.Max(p.Area.xMin - wx, 0f, wx - p.Area.xMax), dz = Mathf.Max(p.Area.yMin - wz, 0f, wz - p.Area.yMax);
                        float edge = 1f - Mathf.Clamp01(Mathf.Sqrt(dx * dx + dz * dz) / feather);
                        float noise = 0.85f + 0.15f * Mathf.PerlinNoise(wx * 0.35f, wz * 0.35f);
                        float w = Mathf.Clamp01(p.Strength * edge * noise);
                        if (w <= 0f) continue;
                        float sum = 0f;
                        for (int l = 0; l < layers; l++)
                        {
                            float target = l == p.Layer ? 1f : 0f;
                            map[az, ax, l] = Mathf.Lerp(map[az, ax, l], target, w);
                            sum += map[az, ax, l];
                        }

                        if (sum > 1e-4f) for (int l = 0; l < layers; l++) map[az, ax, l] /= sum;
                    }
                }
            }

            td.SetAlphamaps(0, 0, map);
            EditorUtility.SetDirty(td);
            c.Log.AppendLine("  terrain paint rects: " + c.Paints.Count);
        }

        // ------------------------------------------------------------------ validation

        private static void Validate(Transform level, Transform farm, Ctx c)
        {
            var bounds = level.GetComponentInChildren<AlienDefense.Common.LevelBounds>(true);
            var play = bounds != null ? BoundsRect(bounds) : R(-36f, -30f, 38f, 30f);
            var path = new List<Vector3>();
            Transform enemyPath = level.Find("Gameplay/EnemySpawners/EnemyPath");
            if (enemyPath != null) foreach (Transform w in enemyPath) path.Add(w.position);
            var nodes = new List<Vector3>();
            Transform buildNodes = level.Find("Gameplay/BuildNodes");
            if (buildNodes != null) foreach (Transform n in buildNodes) nodes.Add(n.position);

            int renderers = 0, tris = 0, inside = 0;
            float minPath = float.MaxValue, minNode = float.MaxValue;
            string worstInside = "";
            foreach (Renderer r in farm.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue; // edit-time particle bounds are meaningless
                renderers++;
                Mesh m = r is SkinnedMeshRenderer smr ? smr.sharedMesh : r.TryGetComponent(out MeshFilter mf) ? mf.sharedMesh : null;
                if (m != null) tris += (int)(m.triangles.Length / 3);
                Bounds b = r.bounds;
                var rect = R(b.min.x, b.min.z, b.max.x, b.max.z);
                if (rect.Overlaps(play))
                {
                    inside++;
                    worstInside = r.name;
                }

                for (int i = 0; i < path.Count - 1; i++)
                {
                    for (int k = 0; k <= 8; k++) minPath = Mathf.Min(minPath, GapXZ(b, Vector3.Lerp(path[i], path[i + 1], k / 8f)));
                }

                foreach (Vector3 n in nodes) minNode = Mathf.Min(minNode, GapXZ(b, n));
            }

            c.Log.AppendLine("  renderers " + renderers + ", triangles (all LOD0, incl. swap pairs) " + tris);
            c.Log.AppendLine("  inside LevelBounds: " + inside + (inside > 0 ? " (e.g. " + worstInside + ")" : ""));
            c.Log.AppendLine("  min clearance to enemy path " + minPath.ToString("0.0") + " m, to build nodes " + minNode.ToString("0.0") + " m");
        }

        private static Rect BoundsRect(AlienDefense.Common.LevelBounds bounds)
        {
            Vector2 cv = bounds.Center, ev = bounds.Extents;
            return R(cv.x - ev.x, cv.y - ev.y, cv.x + ev.x, cv.y + ev.y);
        }

        /// <summary>Ground-plane gap between a point and a renderer's bounds (0 when the point is inside them).</summary>
        private static float GapXZ(Bounds b, Vector3 p)
        {
            Vector3 q = b.ClosestPoint(new Vector3(p.x, b.center.y, p.z));
            return Vector2.Distance(new Vector2(p.x, p.z), new Vector2(q.x, q.z));
        }
    }
}
