using System.Collections.Generic;
using System.Linq;
using AlienDefense.Base.Headquarters;
using AlienDefense.EditorTools.TowerModels;
using AlienDefense.Environment;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace AlienDefense.EditorTools.BaseHeadquarters
{
    /// <summary>"Alien military farm outpost" (Level 02, 2026-11-18): a fenced compound around the command HQ instead
    /// of the generic module slots. Everything is authored in the HQ's camera frame in METRES (lat = screen right,
    /// along = screen down, origin = HQ centre), so it follows the HQ if the level's gameplay objects ever move.
    ///
    /// Per run (idempotent, part of menu 47 / ApplyToScene):
    ///  1. Floor: the plan's rectangles are rasterised on a 0.5 m grid; cells on an enemy road (+0.25 m), next to a
    ///     BuildNode or the base target, on scenery or in a farm vehicle's swept lane are dropped. The cells become a
    ///     deck-plate floor that follows the terrain, with a raised dark lip and a cyan edge line.
    ///  2. Fence: titanium posts (cyan joints, purple caps, corner beacons), rails and a blue-violet energy field run
    ///     along the floor outline, except at the HQ front (enemy side), around the landing pad, at the security gate
    ///     and wherever a piece would touch scenery.
    ///  3. Pieces: modules (research, radar, reactor) and outpost kit prefabs at authored spots, each checked against
    ///     roads, nodes, vehicle lanes and the other pieces (a failing piece is skipped and reported).
    ///  4. Crew: soldiers, engineer, scientist, logistics worker, patrol - decoration only (no colliders).
    ///  5. Dressing: XP props inside the compound are moved just outside it (XP total unchanged); small soft
    ///     dressing is switched off (marked, restored first on the next run).
    /// Static meshes go into the level's merged compound mesh (no shadows) and one shadow-casting mesh for the
    /// buildings and craft. Nothing has a collider; gameplay objects are never moved.</summary>
    public static partial class BaseHeadquartersLevelIntegrator
    {
        private sealed class OutpostPlan
        {
            public Rect[] Floor;                 // x = lat, y = along (metres), 0.5 m aligned
            public Rect[] FenceGaps;             // no fence inside (frame metres)
            public float PadGapRadius = 3.0f;    // no fence this close to the landing pad centre
            public Vector2 GateAt;               // security gate centre on the fence line
            public float GateFacing;             // degrees: 0 = screen down, 90 = screen right
            public OutpostItem[] Items;
            public OutpostCrew[] Crew;
        }

        private struct OutpostItem
        {
            public string Prefab;   // "Mod:Name" (module prefab) or "Out:Name" (outpost kit prefab)
            public Vector2 At;
            public float Facing;
            public float Radius;    // world metres kept clear around it (pads, plinths, aprons)

            public OutpostItem(string prefab, float lat, float along, float facing, float radius)
            {
                Prefab = prefab;
                At = new Vector2(lat, along);
                Facing = facing;
                Radius = radius;
            }
        }

        private struct OutpostCrew
        {
            public string Role;
            public Vector2 At;
            public float Facing;
            public Vector2 To;      // shuttle routines only
            public float FacingTo;
            public bool Shuttle;

            public OutpostCrew(string role, float lat, float along, float facing)
            {
                Role = role;
                At = new Vector2(lat, along);
                Facing = facing;
                To = At;
                FacingTo = facing;
                Shuttle = false;
            }

            public OutpostCrew(string role, float lat, float along, float facing, float toLat, float toAlong, float facingTo)
            {
                Role = role;
                At = new Vector2(lat, along);
                Facing = facing;
                To = new Vector2(toLat, toAlong);
                FacingTo = facingTo;
                Shuttle = true;
            }
        }

        private const float OutpostCell = 0.5f;
        private const float FloorLift = 0.05f;       // floor top above the terrain
        private const float RoadHalfWidth = 2.6f;    // painted enemy road (Level 02 main road 5.2 m)
        private const string OutpostRootName = "Outpost";
        private const string CastersName = "Outpost_Casters";

        /// <summary>Compound footprint (floor cells, world XZ) used by the relocation and vehicle checks.</summary>
        private sealed class Compound
        {
            public readonly HashSet<Vector2Int> Cells = new HashSet<Vector2Int>();
            public FitContext Fit;

            public Vector2 WorldOf(Vector2Int cell) => Fit.WorldMetres(new Vector2((cell.x + 0.5f) * OutpostCell, (cell.y + 0.5f) * OutpostCell));

            public bool Contains(Vector2 world, float margin)
            {
                Vector2 f = Fit.FrameMetres(world);
                int r = Mathf.CeilToInt(margin / OutpostCell);
                var c = new Vector2Int(Mathf.FloorToInt(f.x / OutpostCell), Mathf.FloorToInt(f.y / OutpostCell));
                for (int dx = -r; dx <= r; dx++)
                {
                    for (int dy = -r; dy <= r; dy++)
                    {
                        if (Cells.Contains(new Vector2Int(c.x + dx, c.y + dy))) return true;
                    }
                }

                return false;
            }
        }

        /// <summary>Builds the outpost; returns its report fragment. Static meshes are added to merge (no shadows) or
        /// casters (buildings, craft); animated / quality-switched objects to extras.</summary>
        private static string BuildOutpost(Scene scene, Transform hq, OutpostPlan plan, FitContext fit, List<MeshFilter> merge,
            List<MeshFilter> casters, List<GameObject> extras, List<GameObject> temporary)
        {
            BaseHeadquartersBuilder.LoadMaterialLookups();
            Transform old = hq.Find(OutpostRootName);
            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
            }

            var root = new GameObject(OutpostRootName).transform;
            root.SetParent(hq, false);
            var notes = new List<string>();

            // 1. Floor cells.
            var compound = new Compound { Fit = fit };
            int dropped = 0;
            var dropReasons = new Dictionary<string, int>();
            foreach (Rect rect in plan.Floor)
            {
                for (float lat = rect.xMin; lat < rect.xMax - 0.01f; lat += OutpostCell)
                {
                    for (float along = rect.yMin; along < rect.yMax - 0.01f; along += OutpostCell)
                    {
                        var cell = new Vector2Int(Mathf.RoundToInt(lat / OutpostCell), Mathf.RoundToInt(along / OutpostCell));
                        if (compound.Cells.Contains(cell)) continue;
                        Vector2 w = compound.WorldOf(cell);
                        string why = CellBlocked(fit, w);
                        if (why != null)
                        {
                            dropped++;
                            dropReasons[why] = dropReasons.TryGetValue(why, out int n) ? n + 1 : 1;
                            continue;
                        }

                        compound.Cells.Add(cell);
                    }
                }
            }

            fit.Outpost = compound;
            BuildFloor(fit, compound, merge, temporary);
            notes.Add($"floor {compound.Cells.Count * OutpostCell * OutpostCell:0} m2" +
                (dropped > 0 ? $" ({dropped} cells kept clear: {string.Join(", ", dropReasons.Select(kv => kv.Key + " " + kv.Value))})" : ""));

            // 2. Pieces (gate first: the fence leaves its opening).
            var placedItems = new List<string>();
            var skippedItems = new List<string>();
            var gatePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BaseHeadquartersBuilder.OutpostPrefabPath("SecurityGate"));
            if (gatePrefab != null)
            {
                SpawnOutpostPiece(fit, root, gatePrefab, "SecurityGate", plan.GateAt, plan.GateFacing, merge, casters, extras);
                // Keep relocated dressing out of the gate mouth (pieces are authored clear of it).
                fit.Placed.Add(new Placed { Center = fit.WorldMetres(plan.GateAt), Radius = 1.2f });
                placedItems.Add("SecurityGate");
            }

            foreach (OutpostItem item in plan.Items)
            {
                string[] parts = item.Prefab.Split(':');
                string path = parts[0] == "Mod" ? BaseHeadquartersBuilder.ModulePrefabPath(parts[1]) : BaseHeadquartersBuilder.OutpostPrefabPath(parts[1]);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null)
                {
                    skippedItems.Add(parts[1] + " (prefab missing - run 46 / 46c)");
                    continue;
                }

                float radius = item.Radius > 0f ? item.Radius : FootprintMetres(prefab, fit.Scale);
                string why = PieceBlocked(fit, fit.WorldMetres(item.At), radius);
                if (why != null)
                {
                    skippedItems.Add($"{parts[1]} ({why})");
                    continue;
                }

                SpawnOutpostPiece(fit, root, prefab, parts[1], item.At, item.Facing, merge, casters, extras);
                fit.Placed.Add(new Placed { Center = fit.WorldMetres(item.At), Radius = radius });
                placedItems.Add(parts[1]);
            }

            // 3. Fence along the floor outline.
            int posts = BuildPerimeterFence(fit, compound, plan, merge, temporary, out int segments);
            notes.Add($"fence {segments} segments / {posts} posts");

            // 4. Crew.
            int crew = 0;
            foreach (OutpostCrew c in plan.Crew)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BaseHeadquartersBuilder.OutpostPrefabPath("Crew_" + c.Role));
                if (prefab == null) continue;
                GameObject npc = SpawnCrew(fit, root, prefab, c);
                if (npc != null)
                {
                    crew++;
                    if (c.Shuttle) extras.Add(npc);
                }
            }

            notes.Add($"{placedItems.Count} pieces ({string.Join(", ", placedItems.GroupBy(n => n).Select(g => g.Key + (g.Count() > 1 ? " x" + g.Count() : "")))})");
            notes.Add($"{crew} crew");
            if (skippedItems.Count > 0) notes.Add("skipped: " + string.Join("; ", skippedItems));
            return "outpost: " + string.Join(", ", notes);
        }

        // ------------------------------------------------------------------ checks

        private static string CellBlocked(FitContext fit, Vector2 w)
        {
            if (fit.Paths.Any(line => DistanceToPolyline(w, line) < RoadHalfWidth + 0.25f)) return "enemy road";
            if (fit.Nodes.Any(n => n != null && Vector2.Distance(w, XZ(n.BuildPoint.position)) < 2.0f)) return "build node";
            if (fit.BaseTarget != null && Vector2.Distance(w, XZ(fit.BaseTarget.position)) < 1.6f) return "base target";
            if (fit.Obstacles.Any(r => CircleHitsRect(w, 0.3f, r))) return "scenery";
            if (VehicleLaneHit(fit, w, 0.3f)) return "vehicle lane";
            return null;
        }

        private static string PieceBlocked(FitContext fit, Vector2 c, float radius)
        {
            if (fit.Paths.Any(line => DistanceToPolyline(c, line) < radius + RoadHalfWidth + 0.2f)) return "enemy road";
            if (fit.Nodes.Any(n => n != null && Vector2.Distance(c, XZ(n.BuildPoint.position)) < radius + 2.0f)) return "build node";
            if (fit.HasPad && Vector2.Distance(c, fit.PadCenter) < radius + 2.7f) return "landing pad";
            if (Vector2.Distance(c, XZ(fit.Hq.position)) < radius + BaseHeadquartersBuilder.DeckRadius * fit.Scale + 0.1f) return "command deck";
            if (fit.Placed.Any(p => Vector2.Distance(c, p.Center) < radius + p.Radius + 0.1f)) return "another piece";
            int hit = fit.Obstacles.FindIndex(r => CircleHitsRect(c, radius * 0.85f, r));
            if (hit >= 0) return "scenery " + fit.ObstacleNames[hit];
            if (VehicleLaneHit(fit, c, radius)) return "vehicle lane";
            return null;
        }

        /// <summary>Farm vehicles (FarmMachineRoute) drive baked loops; each loop plus the vehicle's half diagonal is a
        /// lane nothing of the base may stand in (and the delivery truck validator checks the reverse).</summary>
        private static bool VehicleLaneHit(FitContext fit, Vector2 p, float radius)
        {
            foreach (VehicleLane lane in fit.Vehicles)
            {
                if (DistanceToPolyline(p, lane.Points) < radius + lane.HalfWidth) return true;
            }

            return false;
        }

        private sealed class VehicleLane
        {
            public string Name;
            public Vector2[] Points; // closed loop (first point repeated at the end)
            public float HalfWidth;
        }

        private static List<VehicleLane> CollectVehicleLanes(Scene scene)
        {
            var lanes = new List<VehicleLane>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (FarmMachineRoute route in root.GetComponentsInChildren<FarmMachineRoute>(true))
                {
                    Vector3[] points = route.Points;
                    if (points == null || points.Length < 2) continue;
                    Renderer[] renderers = route.GetComponentsInChildren<Renderer>(true);
                    float half = 1.2f;
                    if (renderers.Length > 0)
                    {
                        // Half diagonal of the vehicle in its own frame (covers the body swing on turns).
                        Bounds local = new Bounds();
                        bool any = false;
                        foreach (MeshFilter f in route.GetComponentsInChildren<MeshFilter>(true))
                        {
                            if (f.sharedMesh == null) continue;
                            Matrix4x4 m = route.transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
                            Bounds mb = f.sharedMesh.bounds;
                            foreach (Vector3 corner in new[] { mb.min, mb.max, new Vector3(mb.min.x, mb.min.y, mb.max.z), new Vector3(mb.max.x, mb.min.y, mb.min.z) })
                            {
                                Vector3 p = m.MultiplyPoint3x4(corner);
                                if (!any) { local = new Bounds(p, Vector3.zero); any = true; }
                                else local.Encapsulate(p);
                            }
                        }

                        if (any)
                        {
                            Vector3 s = route.transform.lossyScale;
                            float hx = Mathf.Max(Mathf.Abs(local.min.x), Mathf.Abs(local.max.x)) * s.x;
                            float hz = Mathf.Max(Mathf.Abs(local.min.z), Mathf.Abs(local.max.z)) * s.z;
                            half = Mathf.Sqrt(hx * hx + hz * hz);
                        }
                    }

                    lanes.Add(new VehicleLane
                    {
                        Name = route.name,
                        Points = points.Select(XZ).Concat(new[] { XZ(points[0]) }).ToArray(),
                        HalfWidth = half + 0.3f,
                    });
                }
            }

            return lanes;
        }

        private static float FootprintMetres(GameObject prefab, float scale) => Footprint(prefab) * scale * 0.92f;

        // ------------------------------------------------------------------ placement

        private static Quaternion FrameRotation(FitContext fit, float facing)
        {
            float a = facing * Mathf.Deg2Rad;
            Vector3 dir = fit.Right * Mathf.Sin(a) + fit.Down * Mathf.Cos(a);
            return Quaternion.LookRotation(dir, Vector3.up);
        }

        private static float GroundTop(FitContext fit, Vector2 world, float radius)
        {
            return GroundRange(world, Mathf.Max(0.2f, radius * 0.7f), out _, out float high) ? high : fit.Hq.position.y;
        }

        private static GameObject SpawnOutpostPiece(FitContext fit, Transform container, GameObject prefab, string name, Vector2 latAlong,
            float facing, List<MeshFilter> merge, List<MeshFilter> casters, List<GameObject> extras, float scale = 1f)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, container.gameObject.scene);
            instance.name = name;
            Transform t = instance.transform;
            t.SetParent(container, true);
            Vector2 w = fit.WorldMetres(latAlong);
            float radius = Mathf.Min(FootprintMetres(prefab, fit.Scale), 2f);
            float y = (fit.Outpost != null && fit.Outpost.Contains(w, 0f) ? GroundTop(fit, w, radius) + FloorLift : GroundTop(fit, w, radius));
            t.SetPositionAndRotation(new Vector3(w.x, y, w.y), FrameRotation(fit, facing));
            t.localScale = Vector3.one * scale; // inherits the HQ scale through the container

            foreach (Transform child in t.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == "Drone" || child.name == "Crew" || child.name == "Holo")
                {
                    extras.Add(child.gameObject);
                }
            }

            foreach (MeshRenderer renderer in t.GetComponentsInChildren<MeshRenderer>(true))
            {
                var filter = renderer.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null
                    || !GameObjectUtility.GetStaticEditorFlags(renderer.gameObject).HasFlag(StaticEditorFlags.BatchingStatic))
                {
                    continue;
                }

                (renderer.shadowCastingMode != ShadowCastingMode.Off ? casters : merge).Add(filter);
                renderer.enabled = false;
            }

            return instance;
        }

        private static GameObject SpawnCrew(FitContext fit, Transform container, GameObject prefab, OutpostCrew c)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, container.gameObject.scene);
            instance.name = "Crew_" + c.Role + "_" + container.childCount;
            Transform t = instance.transform;
            t.SetParent(container, true);
            Vector2 w = fit.WorldMetres(c.At);
            float y = GroundTop(fit, w, 0.3f) + (fit.Outpost != null && fit.Outpost.Contains(w, 0f) ? FloorLift : 0f);
            t.SetPositionAndRotation(new Vector3(w.x, y, w.y), Quaternion.identity);
            t.localScale = Vector3.one;

            var worker = instance.GetComponentInChildren<BaseHeadquartersWorker>(true);
            if (worker == null)
            {
                return instance;
            }

            // Stations in the worker's parent space ("Crew" group = instance root frame).
            Transform space = worker.transform.parent;
            Vector3 a = space.InverseTransformPoint(new Vector3(w.x, y, w.y));
            float yawA = WorldYawToLocal(space, FrameRotation(fit, c.Facing));
            Vector3 b = a;
            float yawB = yawA;
            if (c.Shuttle)
            {
                Vector2 wb = fit.WorldMetres(c.To);
                b = space.InverseTransformPoint(new Vector3(wb.x, y, wb.y));
                b.y = a.y;
                yawB = WorldYawToLocal(space, FrameRotation(fit, c.FacingTo));
            }

            var so = new SerializedObject(worker);
            so.FindProperty("_stationA").vector3Value = a;
            so.FindProperty("_yawAtA").floatValue = yawA;
            so.FindProperty("_stationB").vector3Value = b;
            so.FindProperty("_yawAtB").floatValue = yawB;
            so.FindProperty("_walkSpeed").floatValue = c.Role == "Patrol" ? 0.42f : 0.5f;
            so.ApplyModifiedPropertiesWithoutUndo();
            worker.transform.localPosition = a;
            worker.transform.localRotation = Quaternion.Euler(0f, yawA, 0f);
            return instance;
        }

        private static float WorldYawToLocal(Transform space, Quaternion world)
        {
            Vector3 f = space.InverseTransformDirection(world * Vector3.forward);
            return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
        }

        // ------------------------------------------------------------------ floor

        private static Vector3 Ground(Vector2 w, float lift)
        {
            // No terrain (Level 03 sand mesh, Level 04 plaza): the HQ's own ground height.
            float h = GroundRange(w, 0.01f, out float low, out _) ? Mathf.Max(low, _floorMinY) : _groundFallbackY;
            return new Vector3(w.x, h + lift, w.y);
        }

        /// <summary>Deck-plate floor over the compound cells (vertices on the terrain), a dark lip down to the ground
        /// along the outline and a cyan line just inside it.</summary>
        private static void BuildFloor(FitContext fit, Compound compound, List<MeshFilter> merge, List<GameObject> temporary)
        {
            if (float.IsNaN(_groundFallbackY) || _groundFallbackY == 0f) _groundFallbackY = fit.Hq.position.y;
            Material deck = BaseHeadquartersBuilder.Mat("deck"), dark = BaseHeadquartersBuilder.Mat("dark"), cyan = BaseHeadquartersBuilder.Mat("cyan");
            var pm = new ProcMesh();
            var corner = new Dictionary<Vector2Int, Vector3>();
            Vector3 Corner(int i, int j)
            {
                var key = new Vector2Int(i, j);
                if (!corner.TryGetValue(key, out Vector3 p))
                {
                    p = Ground(fit.WorldMetres(new Vector2(i * OutpostCell, j * OutpostCell)), FloorLift);
                    corner[key] = p;
                }

                return p;
            }

            foreach (Vector2Int c in compound.Cells)
            {
                Vector3 a = Corner(c.x, c.y), b = Corner(c.x + 1, c.y), d = Corner(c.x + 1, c.y + 1), e = Corner(c.x, c.y + 1);
                pm.WorldQuad(deck, a, b, d, e, Vector3.up, p => new Vector2(p.x, p.z) / 2.2f);
            }

            // Outline: lip faces + cyan edge line on every cell side that borders an empty cell.
            var sides = new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };
            foreach (Vector2Int c in compound.Cells)
            {
                foreach (Vector2Int s in sides)
                {
                    if (compound.Cells.Contains(c + s)) continue;
                    Vector2Int p0, p1;
                    if (s.x == 1) { p0 = new Vector2Int(c.x + 1, c.y); p1 = new Vector2Int(c.x + 1, c.y + 1); }
                    else if (s.x == -1) { p0 = new Vector2Int(c.x, c.y + 1); p1 = new Vector2Int(c.x, c.y); }
                    else if (s.y == 1) { p0 = new Vector2Int(c.x + 1, c.y + 1); p1 = new Vector2Int(c.x, c.y + 1); }
                    else { p0 = new Vector2Int(c.x, c.y); p1 = new Vector2Int(c.x + 1, c.y); }
                    Vector3 top0 = Corner(p0.x, p0.y), top1 = Corner(p1.x, p1.y);
                    Vector3 down = Vector3.down * (FloorLift + 0.06f);
                    Vector3 outward = fit.Right * s.x + fit.Down * s.y;
                    pm.WorldQuad(dark, top0 + down, top1 + down, top1, top0, outward, p => Vector2.zero);

                    // Cyan line 0.12 m inside the edge.
                    Vector3 inward = -outward * 0.12f;
                    Vector3 inward2 = inward * 1.6f;
                    Vector3 lift = Vector3.up * 0.006f;
                    pm.WorldQuad(cyan, top0 + inward + lift, top1 + inward + lift, top1 + inward2 + lift, top0 + inward2 + lift, Vector3.up, p => Vector2.zero);
                }
            }

            AddWorldTemporary(pm, "Outpost_Floor", merge, temporary);
        }

        // ------------------------------------------------------------------ perimeter fence

        private struct FenceRun
        {
            public Vector2 A; // frame metres
            public Vector2 B;
        }

        /// <summary>Merges the outline's cell sides into straight runs, cuts the gaps (HQ front, landing pad, gate,
        /// scenery) and builds posts every 2.4 m at most, rails and the energy field between them.</summary>
        private static int BuildPerimeterFence(FitContext fit, Compound compound, OutpostPlan plan, List<MeshFilter> merge,
            List<GameObject> temporary, out int segments)
        {
            // Horizontal (constant along) and vertical (constant lat) unit sides of the outline, in grid units.
            var hEdges = new HashSet<Vector2Int>(); // side from (i, j) to (i + 1, j)
            var vEdges = new HashSet<Vector2Int>(); // side from (i, j) to (i, j + 1)
            foreach (Vector2Int c in compound.Cells)
            {
                if (!compound.Cells.Contains(c + new Vector2Int(0, -1))) hEdges.Add(new Vector2Int(c.x, c.y));
                if (!compound.Cells.Contains(c + new Vector2Int(0, 1))) hEdges.Add(new Vector2Int(c.x, c.y + 1));
                if (!compound.Cells.Contains(c + new Vector2Int(-1, 0))) vEdges.Add(new Vector2Int(c.x, c.y));
                if (!compound.Cells.Contains(c + new Vector2Int(1, 0))) vEdges.Add(new Vector2Int(c.x + 1, c.y));
            }

            var runs = new List<FenceRun>();
            foreach (Vector2Int e in hEdges.OrderBy(e => e.y).ThenBy(e => e.x))
            {
                if (hEdges.Contains(e + new Vector2Int(-1, 0))) continue; // not a run start
                int len = 1;
                while (hEdges.Contains(e + new Vector2Int(len, 0))) len++;
                runs.Add(new FenceRun { A = new Vector2(e.x, e.y) * OutpostCell, B = new Vector2(e.x + len, e.y) * OutpostCell });
            }

            foreach (Vector2Int e in vEdges.OrderBy(e => e.x).ThenBy(e => e.y))
            {
                if (vEdges.Contains(e + new Vector2Int(0, -1))) continue;
                int len = 1;
                while (vEdges.Contains(e + new Vector2Int(0, len))) len++;
                runs.Add(new FenceRun { A = new Vector2(e.x, e.y) * OutpostCell, B = new Vector2(e.x, e.y + len) * OutpostCell });
            }

            // Open intervals: sample each run every 0.1 m; a sample is fenced unless it is in a gap.
            Vector2 padFrame = fit.HasPad ? fit.FrameMetres(fit.PadCenter) : new Vector2(9999f, 9999f);
            float gateHalf = BaseHeadquartersBuilder.GatePylonX + 0.35f;
            bool Fenced(Vector2 f)
            {
                if (plan.FenceGaps.Any(g => g.Contains(f))) return false;
                if ((f - padFrame).magnitude < plan.PadGapRadius) return false;
                if ((f - plan.GateAt).magnitude < gateHalf) return false;
                Vector2 w = fit.WorldMetres(f);
                if (fit.Obstacles.Any(r => CircleHitsRect(w, 0.12f, r))) return false;
                if (fit.Paths.Any(line => DistanceToPolyline(w, line) < RoadHalfWidth + 0.15f)) return false;
                if (fit.Nodes.Any(n => n != null && Vector2.Distance(w, XZ(n.BuildPoint.position)) < 1.9f)) return false;
                return true;
            }

            var pieces = new List<(Vector2 a, Vector2 b)>();
            foreach (FenceRun run in runs)
            {
                float length = Vector2.Distance(run.A, run.B);
                int steps = Mathf.Max(1, Mathf.RoundToInt(length / 0.1f));
                float start = -1f;
                for (int i = 0; i <= steps; i++)
                {
                    float t = i / (float)steps;
                    bool on = Fenced(Vector2.Lerp(run.A, run.B, t));
                    if (on && start < 0f) start = t;
                    if ((!on || i == steps) && start >= 0f)
                    {
                        float end = on ? t : (i - 1) / (float)steps;
                        if ((end - start) * length > 0.6f)
                        {
                            pieces.Add((Vector2.Lerp(run.A, run.B, start), Vector2.Lerp(run.A, run.B, end)));
                        }

                        start = -1f;
                    }
                }
            }

            // Posts (deduplicated at corners) and segments.
            var pm = new ProcMesh();
            var postAt = new Dictionary<Vector2Int, bool>(); // key: 5 cm grid, value: corner post
            segments = 0;
            foreach ((Vector2 a, Vector2 b) in pieces)
            {
                float length = Vector2.Distance(a, b);
                int spans = Mathf.Max(1, Mathf.CeilToInt(length / 2.4f));
                Vector2 prev = a;
                for (int k = 1; k <= spans; k++)
                {
                    Vector2 next = Vector2.Lerp(a, b, k / (float)spans);
                    FenceSegment(fit, pm, prev, next);
                    segments++;
                    prev = next;
                }

                for (int k = 0; k <= spans; k++)
                {
                    Vector2 p = Vector2.Lerp(a, b, k / (float)spans);
                    var key = new Vector2Int(Mathf.RoundToInt(p.x * 20f), Mathf.RoundToInt(p.y * 20f));
                    bool end = k == 0 || k == spans;
                    postAt[key] = (postAt.TryGetValue(key, out bool was) && was) || end;
                }
            }

            foreach (KeyValuePair<Vector2Int, bool> post in postAt)
            {
                FencePost(fit, pm, new Vector2(post.Key.x, post.Key.y) / 20f, post.Value);
            }

            AddWorldTemporary(pm, "Outpost_Fence", merge, temporary);
            return postAt.Count;
        }

        private static void FencePost(FitContext fit, ProcMesh pm, Vector2 frame, bool corner)
        {
            Material titanium = BaseHeadquartersBuilder.Mat("titanium"), dark = BaseHeadquartersBuilder.Mat("dark"),
                purple = BaseHeadquartersBuilder.Mat("purple"), cyan = BaseHeadquartersBuilder.Mat("cyan"), beacon = BaseHeadquartersBuilder.Mat("beacon");
            Vector3 g = Ground(fit.WorldMetres(frame), 0f);
            float s = corner ? 1.3f : 1f;
            float height = corner ? 1.42f : 1.18f;
            Quaternion yaw = Quaternion.LookRotation(fit.Down, Vector3.up);
            using (pm.At(g, yaw, Vector3.one))
            {
                pm.NGon(dark, 0.17f * s, 0.1f, 4, 0.02f, 45f);
                using (pm.At(new Vector3(0f, 0.1f, 0f)))
                {
                    pm.BevelBlock(titanium, new Vector3(0.15f * s, height - 0.1f, 0.15f * s), 0.03f);
                }

                foreach (float y in new[] { 0.38f, 0.86f })
                {
                    using (pm.At(new Vector3(0f, y, 0f)))
                    {
                        pm.Box(cyan, new Vector3(0.165f * s, 0.035f, 0.165f * s));
                    }
                }

                using (pm.At(new Vector3(0f, height, 0f)))
                {
                    pm.BevelBox(purple, new Vector3(0.22f * s, 0.08f, 0.22f * s), 0.02f);
                }

                if (corner)
                {
                    using (pm.At(new Vector3(0f, height + 0.12f, 0f)))
                    {
                        pm.Sphere(beacon, 0.07f, 10, 6);
                    }
                }
            }
        }

        private static void FenceSegment(FitContext fit, ProcMesh pm, Vector2 frameA, Vector2 frameB)
        {
            Material titanium = BaseHeadquartersBuilder.Mat("titanium"), dark = BaseHeadquartersBuilder.Mat("dark"),
                purple = BaseHeadquartersBuilder.Mat("purple"), field = BaseHeadquartersBuilder.Mat("field");
            Vector3 a = Ground(fit.WorldMetres(frameA), 0f), b = Ground(fit.WorldMetres(frameB), 0f);
            Vector3 span = b - a;
            float length = new Vector2(span.x, span.z).magnitude;
            if (length < 0.05f) return;
            Vector3 mid = (a + b) * 0.5f;
            Quaternion rot = Quaternion.LookRotation(new Vector3(span.x, 0f, span.z), Vector3.up);
            float inner = Mathf.Max(0.05f, length - 0.16f);
            using (pm.At(mid, rot, Vector3.one))
            {
                using (pm.At(new Vector3(0f, 0.17f, 0f))) pm.Box(dark, new Vector3(0.07f, 0.07f, inner));
                using (pm.At(new Vector3(0f, 1.04f, 0f))) pm.Box(titanium, new Vector3(0.08f, 0.07f, inner));
                using (pm.At(new Vector3(0f, 1.085f, 0f))) pm.Box(purple, new Vector3(0.085f, 0.02f, inner));
                using (pm.At(new Vector3(0f, 0.6f, 0f))) pm.Box(dark, new Vector3(0.03f, 0.03f, inner));
            }

            Vector3 lift = Vector3.up * 0.21f;
            Vector3 dir = span.normalized;
            pm.Wall(field, a + dir * 0.08f + lift, b - dir * 0.08f + lift, 0.8f, length / 1.2f, true);
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>Temporary scene object (world space, identity) holding a generated mesh; palette-merged and
        /// queued for the level merge, destroyed after it.</summary>
        private static void AddWorldTemporary(ProcMesh pm, string name, List<MeshFilter> merge, List<GameObject> temporary)
        {
            if (pm.VertexCount == 0) return;
            var go = new GameObject(name);
            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = pm.ToMesh(name);
            go.AddComponent<MeshRenderer>().sharedMaterials = pm.Materials;
            BaseHeadquartersBuilder.PaletteMerge(filter);
            merge.Add(filter);
            temporary.Add(go);
        }

        /// <summary>Switches off small soft dressing and moves XP props that stand inside the compound or under one
        /// of its pieces (the outpost replaces the slot-based ClearDressing for this level).</summary>
        private static int ClearOutpostDressing(FitContext fit, Transform clearRoot = null)
        {
            int count = 0;
            if (fit.Outpost == null) return 0;
            var pieces = new List<Transform>();
            if (fit.SoftDressing != null) pieces.AddRange(fit.SoftDressing.Where(p => p != null));
            if (clearRoot != null) pieces.AddRange(clearRoot.Cast<Transform>());
            foreach (Transform piece in pieces)
            {
                if (!piece.gameObject.activeSelf) continue;
                Renderer[] renderers = piece.GetComponentsInChildren<Renderer>();
                if (renderers.Length == 0) continue;
                Bounds b = renderers[0].bounds;
                foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
                Vector2 c = XZ(b.center);
                float radius = Mathf.Max(b.extents.x, b.extents.z);
                bool inside = fit.Outpost.Contains(c, radius * 0.6f + 0.2f) || fit.Placed.Any(p => Vector2.Distance(c, p.Center) < p.Radius + radius + 0.2f);
                if (!inside) continue;
                // XP props (and anything named "Absorbable") are only ever moved, never switched off.
                bool xp = piece.GetComponentInChildren<TractorAbsorbableProp>(true) != null || piece.GetComponentInParent<TractorAbsorbableProp>(true) != null
                    || PathHas(piece, "absorbable");
                if (xp)
                {
                    if (Relocate(fit, piece, c, radius)) RelocatedNames.Add(piece.name);
                    else UnmovedNames.Add($"{piece.name}@{c.x:0.0},{c.y:0.0}");
                    continue;
                }

                piece.gameObject.SetActive(false);
                ClearedNames.Add(piece.name);
                piece.name += ClearedMarker;
                count++;
            }

            return count;
        }

        private static readonly List<string> UnmovedNames = new List<string>();
    }
}
