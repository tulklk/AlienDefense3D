using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using AlienDefense.Building;
using AlienDefense.Environment;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace AlienDefense.EditorTools.Level02Farm
{
    /// <summary>Routes of Level 02's two road vehicles and the tools that keep them clear of everything (2026-11-18).
    ///
    /// Root cause of "the fruit truck drives into the base": the trucks are decoration (no collider, FarmMachineRoute
    /// moves them along a baked loop), so nothing ever stopped them - (1) the base integrator placed a wing module on
    /// the delivery loop (it did not know about vehicle lanes; it does now), (2) the delivery loop's U-turns were only
    /// 2.6 m wide for a 5.35 m truck, so the body swung over the feed barrow, the district gate posts and towards enemy
    /// road D, and (3) moving the village house onto the village truck's lane made that truck drive through it.
    ///
    /// Fixes, all at the source (the farm builders call these functions, the apply menu writes them into the open
    /// scene in place):
    ///  - Delivery truck ("Farm Fresh", Livestock District): 0.85 scale, one lane past the market stalls, a 3-point turn
    ///    (forward / reverse / forward, FarmMachineRoute gears) at the feed storage and one at the district gate.
    ///    Parameters come from <see cref="PlanDeliveryRoute"/>, a search that sweeps the truck's real body (bounds of its
    ///    meshes) over a distance field of the scene (every mesh under the truck's height, enemy roads, build nodes,
    ///    the base compound) and keeps the turn with the largest clearance.
    ///  - Village truck (FarmLife village lane): same lanes, but the south U-turn now sits at z 14.5, in front of the
    ///    outpost's security gate, instead of running through the farmhouse and the flight line to the old depot.
    /// "Validate Farm Vehicle Clearance" replays the runtime motion (corner slow-down, turn-rate lag, gear pauses) for
    /// several loops and reports the smallest clearance and where it happens.</summary>
    public static class FarmVehicleRoutes
    {
        // ------------------------------------------------------------------ village truck

        // Lanes pulled in from 42.2 / 45.7 (the 2.38 m truck clipped the produce stand, a street lamp, the mailbox and
        // the owner's picket) and the truck shown at 0.85 scale.
        public const float VillageTruckScale = 0.85f;
        public const float VillageLaneCenter = 44.0f;  // between the produce stand (x 41.6) and the owner's patrol / mailbox (46.4)
        public const float VillageLaneHalfGap = 1.05f;
        public const float VillageTurnDepth = 3f;
        public const float VillageTruckNorthEnd = 36f;
        public const float VillageTruckSouthEnd = 14.5f;
        public static readonly Vector2 VillageStandStop = new Vector2(VillageLaneCenter - VillageLaneHalfGap, 29.4f);
        public static readonly Vector2 VillageYardStop = new Vector2(VillageLaneCenter + VillageLaneHalfGap, 19.5f);

        /// <summary>Village lane loop: up the west lane, U-turn at the north end, down the east lane, U-turn at the
        /// south end (in front of the outpost gate).</summary>
        public static List<Vector3> VillageTruck(Func<float, float, Vector3> p)
        {
            float west = VillageLaneCenter - VillageLaneHalfGap, east = VillageLaneCenter + VillageLaneHalfGap;
            var pts = new List<Vector3> { p(west, VillageTruckSouthEnd), p(west, VillageTruckNorthEnd) };
            for (int k = 1; k < 7; k++)
            {
                float phi = Mathf.PI * k / 7f;
                pts.Add(p(VillageLaneCenter - VillageLaneHalfGap * Mathf.Cos(phi), VillageTruckNorthEnd + VillageTurnDepth * Mathf.Sin(phi)));
            }

            pts.Add(p(east, VillageTruckNorthEnd));
            pts.Add(p(east, VillageTruckSouthEnd));
            for (int k = 1; k < 7; k++)
            {
                float phi = Mathf.PI * k / 7f;
                pts.Add(p(VillageLaneCenter + VillageLaneHalfGap * Mathf.Cos(phi), VillageTruckSouthEnd - VillageTurnDepth * Mathf.Sin(phi)));
            }

            return pts;
        }

        /// <summary>Village truck route, stops and scale (the ring farm builder and the apply menu).</summary>
        public static void ConfigureVillage(FarmMachineRoute truck, Func<float, float, Vector3> ground)
        {
            List<Vector3> pts = VillageTruck(ground);
            Undo.RecordObject(truck, "Village truck route");
            Undo.RecordObject(truck.transform, "Village truck route");
            float speed = new SerializedObject(truck).FindProperty("_speed").floatValue;
            float[] radii = ScaledRadii(truck, VillageTruckScale);
            truck.transform.localScale = Vector3.one * VillageTruckScale;
            truck.Configure(pts.ToArray(), speed, Length(pts) * 0.05f, Wheels(truck), radii, Visibility(truck));
            float stand = RouteDistance(pts, VillageStandStop), yard = RouteDistance(pts, VillageYardStop);
            truck.ConfigureStops(new[] { Mathf.Min(stand, yard), Mathf.Max(stand, yard) }, 3f);
            // Body on the path chord (no corner cutting) and a turn rate that keeps up with the U-turns.
            truck.ConfigureGears(new bool[0], 0f, 1f, 0.9f * VillageTruckScale);
            truck.ConfigureSteering(160f, 1.4f);
            truck.transform.SetPositionAndRotation(pts[0], Quaternion.LookRotation(pts[1] - pts[0], Vector3.up));
            EditorUtility.SetDirty(truck);
        }

        /// <summary>Wheel radii for a new uniform scale (spin = distance / world radius), from the current radii and scale.</summary>
        private static float[] ScaledRadii(FarmMachineRoute truck, float newScale)
        {
            float current = Mathf.Max(truck.transform.localScale.x, 1e-4f);
            return Radii(truck).Select(r => r / current * newScale).ToArray();
        }

        // ------------------------------------------------------------------ delivery truck (3-point turns)

        public struct Leg
        {
            public bool Reverse;
            public float Curvature; // 1 / radius, + = heading turns from +X towards +Z
            public float Length;

            public Leg(bool reverse, float curvature, float length)
            {
                Reverse = reverse;
                Curvature = curvature;
                Length = length;
            }
        }

        public static Leg Straight(float length) => new Leg(false, 0f, length);

        public static Leg Arc(bool reverse, float radius, float degrees) =>
            new Leg(reverse, Mathf.Sign(degrees) / radius, Mathf.Abs(degrees) * Mathf.Deg2Rad * radius);

        [Serializable]
        public sealed class TurnSpec
        {
            public float Alpha, Beta, R12, R3;
            public float Gamma => 180f - Alpha - Beta;

            public Leg[] Legs() => new[] { Arc(false, R12, Alpha), Arc(true, R12, Beta), Arc(false, R3, Gamma) };

            public override string ToString() => $"fwd {Alpha:0} deg r{R12:0.0#} / rev {Beta:0} deg r{R12:0.0#} / fwd {Gamma:0} deg r{R3:0.0#}";
        }

        /// <summary>Loop: start at the east turn (x EastX on the eastbound lane, heading +X), east 3-point turn, westbound
        /// lane to WestTurnX, west 3-point turn (its last radius solved so it lands back on the eastbound lane), then the
        /// eastbound lane back to the start (the implicit closing segment, forward).</summary>
        [Serializable]
        public sealed class DeliveryPlan
        {
            public float MinClearance; // planner score (ideal path), for the report
            public float Scale;
            public float LaneZ;      // eastbound lane
            public float EastX;      // east 3-point turn starts here
            public TurnSpec East;
            public float WestTurnX;  // west 3-point turn starts here (end of the westbound lane)
            public TurnSpec West;    // R3 is solved

            public Leg[] Legs(out float westboundZ, out Vector2 end)
            {
                var legs = new List<Leg>(East.Legs());
                Vector2 pos = new Vector2(EastX, LaneZ);
                float heading = 0f;
                foreach (Leg l in legs) Advance(ref pos, ref heading, l);
                westboundZ = pos.y;
                legs.Add(Straight(pos.x - WestTurnX));
                var west = new TurnSpec { Alpha = West.Alpha, Beta = West.Beta, R12 = West.R12, R3 = SolveR3(180f, West.Alpha, West.Beta, West.R12, LaneZ - westboundZ) };
                legs.AddRange(west.Legs());
                pos = new Vector2(EastX, LaneZ);
                heading = 0f;
                foreach (Leg l in legs) Advance(ref pos, ref heading, l);
                end = pos;
                return legs.ToArray();
            }
        }

        /// <summary>The plan the builders use: the planner's saved result (data file, written by
        /// <see cref="EnsureDeliveryPlan"/>) or, without one, the fallback below.</summary>
        public static DeliveryPlan Delivery
        {
            get
            {
                var text = AssetDatabase.LoadAssetAtPath<TextAsset>(DeliveryPlanPath);
                if (text != null)
                {
                    var plan = JsonUtility.FromJson<DeliveryPlan>(text.text);
                    if (plan != null && plan.East != null && plan.West != null) return plan;
                }

                return FallbackDelivery;
            }
        }

        public const string DeliveryPlanPath = "Assets/_Game/Data/Level02/DeliveryTruckPlan.json";

        /// <summary>First plan (2026-11-18, before the square base moved the market north): 0.38 m clearance.</summary>
        private static readonly DeliveryPlan FallbackDelivery = new DeliveryPlan
        {
            Scale = 0.8f,
            LaneZ = 15.2f,
            EastX = 26.8f,
            East = new TurnSpec { Alpha = 60f, Beta = 45f, R12 = 1.8f, R3 = 1.8f },
            WestTurnX = 18.5f, // search: 18.1; +0.4 m off the district gate posts for the runtime turn-rate lag
            West = new TurnSpec { Alpha = 60f, Beta = 45f, R12 = 1.8f },
        };

        public const float DeliverySpeed = 2.4f;
        public const float DeliveryAxleHalfSpan = 0.85f;
        public static readonly Vector2 MarketStop = new Vector2(24.2f, 0f); // x only: on the eastbound lane, by the vendor

        /// <summary>Exact pose integration of one leg (small steps).</summary>
        private static void Advance(ref Vector2 pos, ref float headingDeg, Leg leg)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt(leg.Length / 0.01f));
            float ds = leg.Length / n;
            for (int i = 0; i < n; i++)
            {
                float a = (headingDeg + leg.Curvature * ds * 0.5f * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                Vector2 h = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                pos += (leg.Reverse ? -h : h) * ds;
                headingDeg += leg.Curvature * ds * Mathf.Rad2Deg;
            }
        }

        /// <summary>Samples poses (position, facing heading, gear, leg index) every step along the legs.</summary>
        public static void Trace(Vector2 start, float headingDeg, IList<Leg> legs, float step, List<Vector2> pos, List<float> heading,
            List<bool> reverse, List<int> legIndex)
        {
            Vector2 p = start;
            float h = headingDeg;
            for (int li = 0; li < legs.Count; li++)
            {
                Leg leg = legs[li];
                int n = Mathf.Max(1, Mathf.CeilToInt(leg.Length / step));
                var sub = new Leg(leg.Reverse, leg.Curvature, leg.Length / n);
                for (int i = 0; i < n; i++)
                {
                    pos.Add(p);
                    heading.Add(h);
                    reverse.Add(leg.Reverse);
                    legIndex.Add(li);
                    Advance(ref p, ref h, sub);
                }
            }

            pos.Add(p);
            heading.Add(h);
            reverse.Add(false);
            legIndex.Add(legs.Count);
        }

        /// <summary>Route polyline + per-segment gears for the delivery plan (arcs every 0.35 m). The loop closes with
        /// the implicit last -> first segment (forward, along the eastbound lane).</summary>
        public static void DeliveryRoute(Func<float, float, Vector3> ground, out List<Vector3> points, out List<bool> reverse, out float[] stops)
        {
            DeliveryPlan plan = Delivery;
            Leg[] legs = plan.Legs(out _, out _);
            points = new List<Vector3>();
            reverse = new List<bool>();
            Vector2 p = new Vector2(plan.EastX, plan.LaneZ);
            float h = 0f;
            float distance = 0f, firstCusp = -1f;
            points.Add(ground(p.x, p.y));
            for (int li = 0; li < legs.Length; li++)
            {
                Leg leg = legs[li];
                int n = leg.Curvature == 0f ? 1 : Mathf.Max(2, Mathf.CeilToInt(leg.Length / 0.35f));
                var sub = new Leg(leg.Reverse, leg.Curvature, leg.Length / n);
                for (int i = 0; i < n; i++)
                {
                    Advance(ref p, ref h, sub);
                    reverse.Add(leg.Reverse);
                    points.Add(ground(p.x, p.y));
                    distance += sub.Length;
                }

                if (firstCusp < 0f && li + 1 < legs.Length && legs[li + 1].Reverse != leg.Reverse)
                {
                    firstCusp = distance;
                }
            }

            // The trace ends on the eastbound lane behind the start: drop the end point if it coincides with the start,
            // the closing segment (end -> start) is the implicit wrap and runs forward.
            if (new Vector2(points[points.Count - 1].x - points[0].x, points[points.Count - 1].z - points[0].z).magnitude < 0.05f)
            {
                points.RemoveAt(points.Count - 1);
                reverse.RemoveAt(reverse.Count - 1);
            }

            reverse.Add(false); // closing segment
            float market = RouteDistance(points, new Vector2(MarketStop.x, plan.LaneZ));
            stops = new[] { Mathf.Min(market, firstCusp), Mathf.Max(market, firstCusp) };
        }

        // ------------------------------------------------------------------ scene application

        [MenuItem("AlienDefense/Setup/Level 02/Apply Farm Vehicle Routes (delivery + village truck)")]
        private static void ApplyMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Scene scene = OpenLevel02(out bool opened);
            Debug.Log(ApplyRoutes(scene));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }

        [MenuItem("AlienDefense/Setup/Level 02/Validate Farm Vehicle Clearance")]
        private static void ValidateMenu()
        {
            Scene scene = OpenLevel02(out bool opened);
            Debug.Log(Validate(scene, 3));
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }

        private static Scene OpenLevel02(out bool opened)
        {
            const string path = "Assets/_Game/Scenes/Levels/Level_02.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            opened = !scene.isLoaded;
            return opened ? EditorSceneManager.OpenScene(path, OpenSceneMode.Additive) : scene;
        }

        private static FarmMachineRoute FindRoute(Scene scene, string name) =>
            scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<FarmMachineRoute>(true)).FirstOrDefault(r => r.name == name);

        private static Func<float, float, Vector3> Ground(Scene scene)
        {
            Terrain terrain = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Terrain>(true)).FirstOrDefault();
            return (x, z) => new Vector3(x, terrain != null ? terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y : 0f, z);
        }

        /// <summary>Writes both routes into the open Level 02 scene (in place: same truck objects, models untouched).</summary>
        public static string ApplyRoutes(Scene scene)
        {
            var report = new StringBuilder("[FarmVehicleRoutes] ");
            Func<float, float, Vector3> ground = Ground(scene);
            FarmMachineRoute village = FindRoute(scene, "FarmTruck");
            if (village != null)
            {
                ConfigureVillage(village, ground);
                report.Append($"village truck: scale {VillageTruckScale:0.00}, {village.RouteLength:0} m loop, z {VillageTruckSouthEnd:0.0}..{VillageTruckNorthEnd:0}; ");
            }

            FarmMachineRoute delivery = FindRoute(scene, "FarmFreshDeliveryTruck");
            if (delivery != null)
            {
                ConfigureDelivery(delivery, ground);
                report.Append($"delivery truck: scale {Delivery.Scale:0.00}, lane z {Delivery.LaneZ:0.0}, {delivery.RouteLength:0} m loop with two 3-point turns; ");
            }

            return report.ToString();
        }

        /// <summary>Delivery truck route, gears, stops and scale (also called by the Farm Expansion builder).</summary>
        public static void ConfigureDelivery(FarmMachineRoute truck, Func<float, float, Vector3> ground)
        {
            DeliveryRoute(ground, out List<Vector3> pts, out List<bool> gears, out float[] stops);
            Undo.RecordObject(truck, "Delivery truck route");
            Undo.RecordObject(truck.transform, "Delivery truck route");
            float scale = Delivery.Scale;
            float[] radii = ScaledRadii(truck, scale);
            truck.transform.localScale = Vector3.one * scale;
            truck.Configure(pts.ToArray(), DeliverySpeed, 0f, Wheels(truck), radii, Visibility(truck));
            truck.ConfigureGears(gears.ToArray(), 0.9f, 0.55f, DeliveryAxleHalfSpan * scale);
            truck.ConfigureSteering(140f, 1.4f);
            truck.ConfigureStops(stops, 3f);
            truck.transform.SetPositionAndRotation(pts[0], Quaternion.LookRotation(pts[1] - pts[0], Vector3.up));
            EditorUtility.SetDirty(truck);
        }

        private static Transform[] Wheels(FarmMachineRoute r)
        {
            var so = new SerializedObject(r);
            SerializedProperty p = so.FindProperty("_wheels");
            var list = new Transform[p.arraySize];
            for (int i = 0; i < list.Length; i++) list[i] = p.GetArrayElementAtIndex(i).objectReferenceValue as Transform;
            return list;
        }

        private static float[] Radii(FarmMachineRoute r)
        {
            var so = new SerializedObject(r);
            SerializedProperty p = so.FindProperty("_wheelRadii");
            var list = new float[p.arraySize];
            for (int i = 0; i < list.Length; i++) list[i] = p.GetArrayElementAtIndex(i).floatValue;
            return list;
        }

        private static Renderer Visibility(FarmMachineRoute r) => new SerializedObject(r).FindProperty("_visibilityRenderer").objectReferenceValue as Renderer;

        private static float Length(IList<Vector3> pts)
        {
            float l = 0f;
            for (int i = 0; i < pts.Count; i++) l += Vector3.Distance(pts[i], pts[(i + 1) % pts.Count]);
            return l;
        }

        private static float RouteDistance(IList<Vector3> pts, Vector2 target)
        {
            float best = float.MaxValue, bestD = 0f, acc = 0f;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector2 a = new Vector2(pts[i].x, pts[i].z), b = new Vector2(pts[(i + 1) % pts.Count].x, pts[(i + 1) % pts.Count].z);
                Vector2 ab = b - a;
                float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(target - a, ab) / ab.sqrMagnitude) : 0f;
                float d = (a + ab * t - target).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    bestD = acc + ab.magnitude * t;
                }

                acc += ab.magnitude;
            }

            return bestD;
        }

        // ------------------------------------------------------------------ clearance field

        /// <summary>Distance (m) from every 0.2 m cell to the nearest obstacle: mesh triangles from 0.25 m above the
        /// ground up to the vehicle's height (so arches and canopies above the roof do not count), enemy roads (5.2 m
        /// painted width), build-node pads (1.8 m) - the vehicle itself, other farm vehicles, tiny XP flowers / grass and
        /// the terrain are ignored.</summary>
        public sealed class Field
        {
            public float X0, Z0, Cell;
            public int NX, NZ;
            public float[] Dist;
            public string[] Owner;

            public float At(Vector2 p)
            {
                int i = Mathf.FloorToInt((p.x - X0) / Cell), j = Mathf.FloorToInt((p.y - Z0) / Cell);
                if (i < 0 || j < 0 || i >= NX || j >= NZ) return 0f;
                return Dist[i * NZ + j];
            }

            public string NearestOwner(Vector2 p, float radius)
            {
                int ci = Mathf.FloorToInt((p.x - X0) / Cell), cj = Mathf.FloorToInt((p.y - Z0) / Cell);
                int r = Mathf.CeilToInt(radius / Cell) + 1;
                string best = null;
                float bestD = float.MaxValue;
                for (int i = ci - r; i <= ci + r; i++)
                {
                    for (int j = cj - r; j <= cj + r; j++)
                    {
                        if (i < 0 || j < 0 || i >= NX || j >= NZ || Owner[i * NZ + j] == null) continue;
                        float d = (new Vector2(X0 + (i + 0.5f) * Cell, Z0 + (j + 0.5f) * Cell) - p).sqrMagnitude;
                        if (d < bestD)
                        {
                            bestD = d;
                            best = Owner[i * NZ + j];
                        }
                    }
                }

                return best ?? "-";
            }
        }

        public static Field BuildField(Scene scene, Rect area, float vehicleHeight, float cell = 0.2f)
        {
            var f = new Field { X0 = area.xMin, Z0 = area.yMin, Cell = cell, NX = Mathf.CeilToInt(area.width / cell), NZ = Mathf.CeilToInt(area.height / cell) };
            var solid = new bool[f.NX * f.NZ];
            f.Owner = new string[f.NX * f.NZ];
            Func<float, float, Vector3> ground = Ground(scene);
            void Mark(int i, int j, string owner)
            {
                if (i < 0 || j < 0 || i >= f.NX || j >= f.NZ) return;
                solid[i * f.NZ + j] = true;
                if (f.Owner[i * f.NZ + j] == null) f.Owner[i * f.NZ + j] = owner;
            }

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(false))
                {
                    var mr = mf.GetComponent<MeshRenderer>();
                    if (mr == null || !mr.enabled || mf.sharedMesh == null) continue;
                    Bounds b = mr.bounds;
                    if (b.max.x < area.xMin || b.min.x > area.xMax || b.max.z < area.yMin || b.min.z > area.yMax) continue;
                    if (b.size.x > 60f || b.size.z > 60f) continue;
                    if (mf.GetComponentInParent<FarmMachineRoute>(true) != null || mf.GetComponentInParent<Terrain>() != null) continue;
                    if (IsSoftVegetation(mf.transform, b)) continue;
                    string owner = OwnerName(mf.transform);
                    Mesh mesh = mf.sharedMesh;
                    if (!mesh.isReadable)
                    {
                        float gy = ground(b.center.x, b.center.z).y;
                        if (b.max.y < gy + 0.25f || b.min.y > gy + vehicleHeight + 0.2f) continue;
                        for (float x = b.min.x; x <= b.max.x; x += cell)
                            for (float z = b.min.z; z <= b.max.z; z += cell)
                                Mark(Mathf.FloorToInt((x - f.X0) / cell), Mathf.FloorToInt((z - f.Z0) / cell), owner);
                        continue;
                    }

                    Vector3[] v = mesh.vertices;
                    int[] tris = mesh.triangles;
                    Matrix4x4 m = mf.transform.localToWorldMatrix;
                    var w = new Vector3[v.Length];
                    for (int i = 0; i < v.Length; i++) w[i] = m.MultiplyPoint3x4(v[i]);
                    for (int k = 0; k < tris.Length; k += 3)
                    {
                        Vector3 a = w[tris[k]], bb = w[tris[k + 1]], c = w[tris[k + 2]];
                        float minX = Mathf.Min(a.x, bb.x, c.x), maxX = Mathf.Max(a.x, bb.x, c.x);
                        float minZ = Mathf.Min(a.z, bb.z, c.z), maxZ = Mathf.Max(a.z, bb.z, c.z);
                        if (maxX < area.xMin || minX > area.xMax || maxZ < area.yMin || minZ > area.yMax) continue;
                        float gy = ground((minX + maxX) * 0.5f, (minZ + maxZ) * 0.5f).y;
                        float top = Mathf.Max(a.y, bb.y, c.y), bottom = Mathf.Min(a.y, bb.y, c.y);
                        if (top < gy + 0.25f || bottom > gy + vehicleHeight + 0.2f) continue;
                        for (int i = Mathf.FloorToInt((minX - f.X0) / cell); i <= Mathf.FloorToInt((maxX - f.X0) / cell); i++)
                        {
                            for (int j = Mathf.FloorToInt((minZ - f.Z0) / cell); j <= Mathf.FloorToInt((maxZ - f.Z0) / cell); j++)
                            {
                                var p = new Vector2(f.X0 + (i + 0.5f) * cell, f.Z0 + (j + 0.5f) * cell);
                                if (InTriangle(p, a, bb, c, cell * 0.71f)) Mark(i, j, owner);
                            }
                        }
                    }
                }
            }

            // People and animals (skinned): their rest-pose bounds, shrunk a little (arms / tails).
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (SkinnedMeshRenderer sr in root.GetComponentsInChildren<SkinnedMeshRenderer>(false))
                {
                    if (!sr.enabled || sr.GetComponentInParent<FarmMachineRoute>(true) != null) continue;
                    Bounds b = sr.bounds;
                    if (b.max.x < area.xMin || b.min.x > area.xMax || b.max.z < area.yMin || b.min.z > area.yMax) continue;
                    float gy = ground(b.center.x, b.center.z).y;
                    if (b.min.y > gy + vehicleHeight + 0.2f) continue;
                    Vector3 e = b.extents * 0.8f;
                    string owner = OwnerName(sr.transform);
                    for (float x = b.center.x - e.x; x <= b.center.x + e.x; x += cell)
                        for (float z = b.center.z - e.z; z <= b.center.z + e.z; z += cell)
                            Mark(Mathf.FloorToInt((x - f.X0) / cell), Mathf.FloorToInt((z - f.Z0) / cell), owner);
                }
            }

            // Enemy roads and build-node pads.
            var roads = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<AlienDefense.Enemies.EnemyPath3D>(true))
                .Where(p => p != null && p.Count > 1).Select(p => Enumerable.Range(0, p.Count).Select(i => new Vector2(p.GetPoint(i).x, p.GetPoint(i).z)).ToArray()).ToList();
            var nodes = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BuildNode>(true)).Select(n => new Vector2(n.transform.position.x, n.transform.position.z)).ToList();
            for (int i = 0; i < f.NX; i++)
            {
                for (int j = 0; j < f.NZ; j++)
                {
                    var p = new Vector2(f.X0 + (i + 0.5f) * cell, f.Z0 + (j + 0.5f) * cell);
                    if (roads.Any(r => PolylineDistance(p, r) < 2.6f)) Mark(i, j, "enemy road");
                    else if (nodes.Any(n => (n - p).magnitude < 1.8f)) Mark(i, j, "build node");
                }
            }

            // Two-pass chamfer distance transform (metres).
            f.Dist = new float[f.NX * f.NZ];
            const float big = 1e6f;
            float d1 = cell, d2 = cell * 1.41421f;
            for (int k = 0; k < solid.Length; k++) f.Dist[k] = solid[k] ? 0f : big;
            for (int i = 0; i < f.NX; i++)
            {
                for (int j = 0; j < f.NZ; j++)
                {
                    float d = f.Dist[i * f.NZ + j];
                    if (i > 0) d = Mathf.Min(d, f.Dist[(i - 1) * f.NZ + j] + d1);
                    if (j > 0) d = Mathf.Min(d, f.Dist[i * f.NZ + j - 1] + d1);
                    if (i > 0 && j > 0) d = Mathf.Min(d, f.Dist[(i - 1) * f.NZ + j - 1] + d2);
                    if (i > 0 && j < f.NZ - 1) d = Mathf.Min(d, f.Dist[(i - 1) * f.NZ + j + 1] + d2);
                    f.Dist[i * f.NZ + j] = d;
                }
            }

            for (int i = f.NX - 1; i >= 0; i--)
            {
                for (int j = f.NZ - 1; j >= 0; j--)
                {
                    float d = f.Dist[i * f.NZ + j];
                    if (i < f.NX - 1) d = Mathf.Min(d, f.Dist[(i + 1) * f.NZ + j] + d1);
                    if (j < f.NZ - 1) d = Mathf.Min(d, f.Dist[i * f.NZ + j + 1] + d1);
                    if (i < f.NX - 1 && j < f.NZ - 1) d = Mathf.Min(d, f.Dist[(i + 1) * f.NZ + j + 1] + d2);
                    if (i < f.NX - 1 && j > 0) d = Mathf.Min(d, f.Dist[(i + 1) * f.NZ + j - 1] + d2);
                    f.Dist[i * f.NZ + j] = d;
                }
            }

            // Owner names spread to free cells lazily (NearestOwner searches around).
            return f;
        }

        private static readonly string[] SoftWords = { "grass", "flower", "poppy", "daisy", "tulip", "weed", "leafplant", "tuft", "clover", "sprout", "fern", "reed" };

        /// <summary>Grass tufts, flowers and weeds (under 1.2 m): a truck may roll past them like over a verge. Bushes,
        /// shrubs, rocks and everything built are obstacles.</summary>
        private static bool IsSoftVegetation(Transform t, Bounds b)
        {
            if (b.size.y > 1.2f) return false;
            string path = "";
            for (int i = 0; i < 4 && t != null; i++, t = t.parent) path += t.name.ToLowerInvariant() + "/";
            return SoftWords.Any(w => path.Contains(w)) && !path.Contains("bush") && !path.Contains("shrub");
        }

        private static string OwnerName(Transform t)
        {
            GameObject outer = PrefabUtility.GetOutermostPrefabInstanceRoot(t.gameObject);
            Transform k = outer != null ? outer.transform : t;
            return (k.parent != null ? k.parent.name + "/" : "") + k.name;
        }

        private static bool InTriangle(Vector2 p, Vector3 a, Vector3 b, Vector3 c, float pad)
        {
            Vector2 A = new Vector2(a.x, a.z), B = new Vector2(b.x, b.z), C = new Vector2(c.x, c.z);
            float Cross(Vector2 o, Vector2 u, Vector2 v) => (v.x - u.x) * (o.y - u.y) - (v.y - u.y) * (o.x - u.x);
            float d1 = Cross(p, A, B), d2 = Cross(p, B, C), d3 = Cross(p, C, A);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            if (!(neg && pos)) return true;
            return SegmentDistance(p, A, B) < pad || SegmentDistance(p, B, C) < pad || SegmentDistance(p, C, A) < pad;
        }

        private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = ab.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return (a + ab * t - p).magnitude;
        }

        private static float PolylineDistance(Vector2 p, Vector2[] line)
        {
            float best = float.MaxValue;
            for (int i = 0; i + 1 < line.Length; i++) best = Mathf.Min(best, SegmentDistance(p, line[i], line[i + 1]));
            return best;
        }

        // ------------------------------------------------------------------ body sweep

        /// <summary>Vehicle body rectangle in its own frame (XZ of all its meshes, world scale): centre offset and half
        /// extents.</summary>
        public static void BodyRect(Transform vehicle, float scale, out Vector2 center, out Vector2 half, out float height)
        {
            var b = new Bounds();
            bool any = false;
            foreach (MeshFilter mf in vehicle.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                Matrix4x4 m = vehicle.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                Bounds mb = mf.sharedMesh.bounds;
                for (int k = 0; k < 8; k++)
                {
                    Vector3 c = new Vector3((k & 1) == 0 ? mb.min.x : mb.max.x, (k & 2) == 0 ? mb.min.y : mb.max.y, (k & 4) == 0 ? mb.min.z : mb.max.z);
                    Vector3 p = m.MultiplyPoint3x4(c);
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                    else b.Encapsulate(p);
                }
            }

            center = new Vector2(b.center.x, b.center.z) * scale;
            half = new Vector2(b.extents.x, b.extents.z) * scale;
            height = b.size.y * scale;
        }

        /// <summary>Smallest distance from the body rectangle (perimeter + interior samples every ~0.2 m) to an obstacle.
        /// Negative-free: 0 means touching / overlapping.</summary>
        public static float BodyClearance(Field f, Vector2 pos, float headingDeg, Vector2 center, Vector2 half, out Vector2 worst)
        {
            float a = headingDeg * Mathf.Deg2Rad;
            Vector2 fwd = new Vector2(Mathf.Cos(a), Mathf.Sin(a)), side = new Vector2(-fwd.y, fwd.x);
            // local: x = side (vehicle right/left), z = forward
            Vector2 c = pos + fwd * center.y - side * center.x;
            float best = float.MaxValue;
            worst = c;
            int nu = Mathf.Max(2, Mathf.CeilToInt(half.y * 2f / 0.2f)), nv = Mathf.Max(2, Mathf.CeilToInt(half.x * 2f / 0.2f));
            for (int i = 0; i <= nu; i++)
            {
                float u = -half.y + 2f * half.y * i / nu;
                for (int j = 0; j <= nv; j++)
                {
                    if (i != 0 && i != nu && j != 0 && j != nv && (i % 3 != 0 || j % 3 != 0)) continue;
                    float v = -half.x + 2f * half.x * j / nv;
                    Vector2 p = c + fwd * u - side * v;
                    float d = f.At(p);
                    if (d < best)
                    {
                        best = d;
                        worst = p;
                    }
                }
            }

            return Mathf.Max(0f, best - f.Cell * 0.5f);
        }

        /// <summary>Replays the runtime motion of a configured route (speed, corner slow-down, reverse factor, turn-rate
        /// lag, pauses) for the given number of loops at 30 fps and returns the smallest body clearance.</summary>
        public static float Sweep(FarmMachineRoute route, Field f, Vector2 center, Vector2 half, int loops, out Vector2 where, out float atDistance,
            out float maxLag, HashSet<string> hits = null)
        {
            route.EditorPrepare();
            route.GetPauses(out float[] pauseAt, out float[] pauseFor);
            float length = route.Length;
            float d = 0f, timer = 0f;
            int nextPause = 0;
            Vector3 look = route.FacingAt(0f);
            Quaternion rot = Quaternion.LookRotation(look.sqrMagnitude > 1e-6f ? look.normalized : Vector3.forward);
            float best = float.MaxValue;
            where = Vector2.zero;
            atDistance = 0f;
            maxLag = 0f;
            const float dt = 1f / 30f;
            float travelledTotal = 0f;
            int guard = 0;
            while (travelledTotal < length * loops && guard++ < 400000)
            {
                if (timer > 0f)
                {
                    timer -= dt;
                }
                else
                {
                    float step = route.Speed * route.SpeedFactorAt(d) * dt;
                    float next = d + step;
                    if (nextPause < pauseAt.Length && next >= pauseAt[nextPause])
                    {
                        next = pauseAt[nextPause];
                        timer = pauseFor[nextPause];
                        nextPause++;
                    }

                    travelledTotal += Mathf.Max(0f, next - d);
                    d = next;
                    if (d >= length)
                    {
                        d -= length;
                        nextPause = 0;
                    }
                }

                Vector3 pos3 = route.PositionAt(d);
                Vector3 target = route.FacingAt(d);
                if (target.sqrMagnitude > 1e-6f)
                {
                    Quaternion want = Quaternion.LookRotation(target.normalized, Vector3.up);
                    rot = Quaternion.RotateTowards(rot, want, route.TurnRate * dt);
                    maxLag = Mathf.Max(maxLag, Quaternion.Angle(rot, want));
                }

                Vector3 fwd = rot * Vector3.forward;
                float heading = Mathf.Atan2(fwd.z, fwd.x) * Mathf.Rad2Deg;
                float c = BodyClearance(f, new Vector2(pos3.x, pos3.z), heading, center, half, out Vector2 w);
                if (hits != null && c < 0.02f)
                {
                    hits.Add(f.NearestOwner(w, 0.4f));
                }

                if (c < best)
                {
                    best = c;
                    where = w;
                    atDistance = d;
                }
            }

            return best;
        }

        /// <summary>Validation report for both trucks (body sweep over several loops).</summary>
        public static string Validate(Scene scene, int loops)
        {
            var sb = new StringBuilder("[FarmVehicleRoutes] clearance check (" + loops + " loops each, runtime motion replayed):\n");
            foreach (string name in new[] { "FarmFreshDeliveryTruck", "FarmTruck" })
            {
                FarmMachineRoute route = FindRoute(scene, name);
                if (route == null)
                {
                    sb.AppendLine("  " + name + ": missing");
                    continue;
                }

                BodyRect(route.transform, 1f, out Vector2 center, out Vector2 half, out float height);
                Vector3 s = route.transform.lossyScale;
                center = Vector2.Scale(center, new Vector2(s.x, s.z));
                half = Vector2.Scale(half, new Vector2(s.x, s.z));
                height *= s.y;
                Vector3[] pts = route.Points;
                var area = Rect.MinMaxRect(pts.Min(p => p.x) - 8f, pts.Min(p => p.z) - 8f, pts.Max(p => p.x) + 8f, pts.Max(p => p.z) + 8f);
                Field f = BuildField(scene, area, height, 0.1f);
                var hits = new HashSet<string>();
                float clearance = Sweep(route, f, center, half, loops, out Vector2 where, out float at, out float lag, hits);
                sb.AppendLine($"  {name}: body {half.y * 2f:0.00} x {half.x * 2f:0.00} m, loop {route.Length:0.0} m, min clearance {clearance:0.00} m at " +
                    $"({where.x:0.0}, {where.y:0.0}) d={at:0.0} near {f.NearestOwner(where, clearance + 0.5f)}, max heading lag {lag:0} deg " +
                    (clearance >= 0.2f ? "OK" : "TOO CLOSE") + (hits.Count > 0 ? $"; body overlaps {hits.Count}: {string.Join(", ", hits.Take(14))}" : ""));
            }

            return sb.ToString();
        }

        // ------------------------------------------------------------------ planner (search)

        /// <summary>Searches 3-point-turn parameters for the delivery truck (both ends) on the current scene and
        /// returns a report with the best plan (ideal kinematics: body exactly along the path tangent). The result is
        /// baked into <see cref="Delivery"/> by hand and checked again with <see cref="Validate"/>.</summary>
        /// <summary>Plans the delivery route once (when no saved plan exists, or when forced): tries 0.85 then 0.8
        /// scale on lanes north of the market, saves the best plan as the data file the builders read.</summary>
        public static string EnsureDeliveryPlan(Scene scene, bool force, float[] lanes)
        {
            if (!force && AssetDatabase.LoadAssetAtPath<TextAsset>(DeliveryPlanPath) != null)
            {
                return "[PlanDeliveryRoute] using saved plan " + DeliveryPlanPath;
            }

            var report = new StringBuilder();
            DeliveryPlan best = null;
            foreach (float scale in new[] { 0.85f, 0.8f })
            {
                report.Append(PlanDeliveryRoute(scene, scale, lanes, out DeliveryPlan plan));
                if (plan != null && (best == null || (best.MinClearance < 0.3f && plan.MinClearance > best.MinClearance)))
                {
                    best = plan;
                }

                if (best != null && best.MinClearance >= 0.3f) break;
            }

            if (best == null) return report + "  NO PLAN FOUND - keeping the previous route data.";
            EditorFolderUtility.EnsureFolder(System.IO.Path.GetDirectoryName(DeliveryPlanPath).Replace('\\', '/'));
            System.IO.File.WriteAllText(DeliveryPlanPath, JsonUtility.ToJson(best, true));
            AssetDatabase.ImportAsset(DeliveryPlanPath, ImportAssetOptions.ForceSynchronousImport);
            return report + $"  saved {DeliveryPlanPath} (scale {best.Scale:0.00}, lane {best.LaneZ:0.0}, min {best.MinClearance:0.00} m)";
        }

        public static string PlanDeliveryRoute(Scene scene, float scale, float[] lanes, out DeliveryPlan plan)
        {
            plan = null;
            FarmMachineRoute truck = FindRoute(scene, "FarmFreshDeliveryTruck");
            if (truck == null) return "no delivery truck";
            Vector3 old = truck.transform.localScale;
            BodyRect(truck.transform, 1f, out Vector2 c1, out Vector2 h1, out float height1);
            Vector3 ls = truck.transform.lossyScale;
            Vector2 center = Vector2.Scale(c1, new Vector2(ls.x, ls.z)) / Mathf.Max(ls.x, 1e-4f) * scale;
            Vector2 half = Vector2.Scale(h1, new Vector2(ls.x, ls.z)) / Mathf.Max(ls.x, 1e-4f) * scale;
            float height = height1 * ls.y / Mathf.Max(ls.y, 1e-4f) * scale;
            Field f = BuildField(scene, Rect.MinMaxRect(8f, 6f, 36f, 24f), height);

            float[] alphas = { 60f, 75f, 90f };
            float[] betas = { 45f, 60f, 75f, 90f };
            float[] radii = { 1.8f, 2.2f, 2.6f };
            float[] r3s = { 1.8f, 2.2f, 2.6f, 3.0f };
            var east = new List<(float score, float lane, float x, TurnSpec t, float dz, float endX)>();
            foreach (float lane in lanes)
            {
                foreach (float a in alphas)
                foreach (float b in betas)
                {
                    if (180f - a - b < 20f || 180f - a - b > 100f) continue;
                    foreach (float r in radii)
                    foreach (float r3 in r3s)
                    {
                        var t = new TurnSpec { Alpha = a, Beta = b, R12 = r, R3 = r3 };
                        for (float x = 24.0f; x <= 30.01f; x += 0.4f)
                        {
                            var legs = new List<Leg> { Straight(1.5f) };
                            legs.AddRange(t.Legs());
                            legs.Add(Straight(1.5f));
                            float score = SweepIdeal(f, new Vector2(x - 1.5f, lane), 0f, legs, center, half, out Vector2 end);
                            east.Add((score, lane, x, t, end.y - lane, end.x + 1.5f));
                        }
                    }
                }
            }

            var report = new StringBuilder($"[PlanDeliveryRoute] scale {scale:0.00}, body {half.y * 2f:0.00} x {half.x * 2f:0.00} m, height {height:0.00}\n");
            var topEast = east.OrderByDescending(e => e.score).Take(40).ToList();
            report.AppendLine("  best east turns: " + string.Join(" | ", topEast.Take(5).Select(e => $"{e.score:0.00}m lane {e.lane} x {e.x:0.0} {e.t} dz {e.dz:0.00}")));
            if (topEast.Count > 0)
            {
                var e0 = topEast[0];
                var legs0 = new List<Leg> { Straight(1.5f) };
                legs0.AddRange(e0.t.Legs());
                var pos = new List<Vector2>(); var hd = new List<float>(); var rv = new List<bool>(); var li = new List<int>();
                Trace(new Vector2(e0.x - 1.5f, e0.lane), 0f, legs0, 0.1f, pos, hd, rv, li);
                var blockers = new HashSet<string>();
                for (int i = 0; i < pos.Count; i++)
                {
                    if (BodyClearance(f, pos[i], hd[i], center, half, out Vector2 w) < 0.1f) blockers.Add(f.NearestOwner(w, 0.4f));
                }

                report.AppendLine("  best east turn blockers: " + string.Join(", ", blockers));
            }

            (float score, string text, float lane) best = (-1f, "none", 0f);
            foreach (var e in topEast)
            {
                if (e.score < 0.15f) break;
                float westLane = e.lane + e.dz;
                foreach (float a in alphas)
                foreach (float b in betas)
                {
                    if (180f - a - b < 20f || 180f - a - b > 100f) continue;
                    foreach (float r in radii)
                    {
                        // Solve R3 so the west turn returns to the eastbound lane.
                        float r3 = SolveR3(180f, a, b, r, -e.dz);
                        if (r3 < 1.5f || r3 > 3.5f) continue;
                        var t = new TurnSpec { Alpha = a, Beta = b, R12 = r, R3 = r3 };
                        for (float x = 16.5f; x <= 21.51f; x += 0.4f)
                        {
                            var legs = new List<Leg> { Straight(1.5f) };
                            legs.AddRange(t.Legs());
                            legs.Add(Straight(1.5f));
                            float ws = SweepIdeal(f, new Vector2(x + 1.5f, westLane), 180f, legs, center, half, out Vector2 wend);
                            if (Mathf.Abs(wend.y - e.lane) > 0.06f) continue;
                            // Lanes between the turns (eastbound from the west turn end to the east turn start, westbound back).
                            float eastboundStart = wend.x - 1.5f;
                            float westboundEnd = e.endX - 1.5f;
                            if (eastboundStart > e.x - 2f || x > westboundEnd - 2f) continue;
                            float lanesScore = Mathf.Min(
                                SweepIdeal(f, new Vector2(eastboundStart, e.lane), 0f, new[] { Straight(e.x - eastboundStart) }, center, half, out _),
                                SweepIdeal(f, new Vector2(westboundEnd, westLane), 180f, new[] { Straight(westboundEnd - x) }, center, half, out _));
                            float total = Mathf.Min(e.score, Mathf.Min(ws, lanesScore));
                            if (total > best.score)
                            {
                                best = (total, $"min {total:0.00} m: lane {e.lane:0.0} (westbound {westLane:0.00}), east turn at x {e.x:0.0} [{e.t}], " +
                                    $"west turn at x {x:0.0} [{t}], eastbound starts x {eastboundStart:0.00}", e.lane);
                                plan = new DeliveryPlan
                                {
                                    MinClearance = total, Scale = scale, LaneZ = e.lane, EastX = e.x,
                                    East = new TurnSpec { Alpha = e.t.Alpha, Beta = e.t.Beta, R12 = e.t.R12, R3 = e.t.R3 },
                                    WestTurnX = x,
                                    West = new TurnSpec { Alpha = a, Beta = b, R12 = r },
                                };
                            }
                        }
                    }
                }
            }

            truck.transform.localScale = old;
            report.AppendLine("  BEST " + best.text);
            return report.ToString();
        }

        private static float SolveR3(float startHeading, float a, float b, float r, float targetDz)
        {
            float Fz(float from, float to) => Mathf.Cos(from * Mathf.Deg2Rad) - Mathf.Cos(to * Mathf.Deg2Rad);
            float h0 = startHeading, h1 = h0 + a, h2 = h1 + b, h3 = h0 + 180f;
            float fixedPart = r * Fz(h0, h1) - r * Fz(h1, h2);
            float k = Fz(h2, h3);
            if (Mathf.Abs(k) < 1e-4f) return -1f;
            return (targetDz - fixedPart) / k;
        }

        private static float SweepIdeal(Field f, Vector2 start, float heading, IList<Leg> legs, Vector2 center, Vector2 half, out Vector2 end)
        {
            var pos = new List<Vector2>();
            var hd = new List<float>();
            var rev = new List<bool>();
            var li = new List<int>();
            Trace(start, heading, legs, 0.1f, pos, hd, rev, li);
            float best = float.MaxValue;
            for (int i = 0; i < pos.Count; i++)
            {
                best = Mathf.Min(best, BodyClearance(f, pos[i], hd[i], center, half, out _));
                if (best < 0.05f) break;
            }

            end = pos[pos.Count - 1];
            return best;
        }
    }
}
