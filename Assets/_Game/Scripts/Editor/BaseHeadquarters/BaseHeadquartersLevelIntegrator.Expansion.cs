using System.Collections.Generic;
using System.Linq;
using AlienDefense.Building;
using AlienDefense.EditorTools.TowerModels;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AlienDefense.EditorTools.BaseHeadquarters
{
    /// <summary>The military complex around the command HQ, laid out per level.
    ///
    /// Frame: everything is placed in the HQ's own frame, which the integrator aligns with the gameplay camera:
    /// "along" = screen down (towards the landing pad), "lat" = screen right. Slots come in mirrored pairs (left /
    /// right); a pair is only built when BOTH sides fit, so the complex always stays symmetric. Each pair lists
    /// fallback positions tried in order (both sides use the same one). A slot fits when it keeps clear of the enemy
    /// roads, BuildNodes, the base target, the command deck, the landing pad + walkway corridor, other modules and
    /// the level's scenery (anything taller than 0.5 m, water and bridges), and - when the level names one - stays on
    /// its forecourt (Level 04's round plaza). Nothing here has a collider or touches gameplay.</summary>
    public static partial class BaseHeadquartersLevelIntegrator
    {
        /// <summary>Per-level configuration. Scale = HQ scale; Flagship = full complex (outer pylon ring, tactical
        /// floor ring); Forecourt = optional scene renderer the complex must stay on.</summary>
        private sealed class LevelLayout
        {
            public float Scale = 0.9f;
            public bool Flagship;
            public string Forecourt;

            /// <summary>Optional scene group whose small dressing was laid out around the OLD base (Level 04's
            /// "Districts/BaseForecourt" planters and pylons): pieces under it that collide with the complex are
            /// switched off instead of blocking it. Every other level keeps all of its props.</summary>
            public string ClearableDressing;

            /// <summary>User-approved (Level 02, 2026-11-18): small soft dressing - bushes, flowers, grass tufts - may be
            /// switched off where a module, connector or the ring stands on it. Never houses, trees, pens, animals or
            /// anything with a TractorAbsorbableProp (XP).</summary>
            public bool ClearSoftDressing;

            /// <summary>Fenced outpost compound (BaseHeadquartersLevelIntegrator.Outpost.cs) instead of the generic
            /// module slots: only the main gate, guard posts and front shield pylons come from the slots.</summary>
            public OutpostPlan Outpost;

            /// <summary>Square military compound (BaseHeadquartersLevelIntegrator.Complex.cs) - every campaign level
            /// since 2026-11-18. Replaces the module slots, tactical ring and connectors.</summary>
            public ComplexConfig Complex;
        }

        // Square compound everywhere. Small soft dressing (grass / flowers) under the compound floor is switched off,
        // XP props are moved out of it, Level 04's old forecourt dressing is cleared where the compound stands.
        private static readonly Dictionary<string, LevelLayout> Layouts = new Dictionary<string, LevelLayout>
        {
            { "Level_01", new LevelLayout { Scale = 0.9f, ClearSoftDressing = true, Complex = new ComplexConfig() } },
            { "Level_02", new LevelLayout { Scale = 0.9f, ClearSoftDressing = true, Complex = new ComplexConfig { PreMoves = Level02PreMoves } } },
            { "Level_03", new LevelLayout { Scale = 0.9f, ClearSoftDressing = true, Complex = new ComplexConfig() } },
            { "Level_04", new LevelLayout { Scale = 1.0f, Forecourt = "BaseForecourt", ClearableDressing = "Districts/BaseForecourt", ClearSoftDressing = true,
                Complex = new ComplexConfig { MaxSide = 28f } } },
        };

        /// <summary>Unlisted (future campaign) levels get the square compound at full scale; the fit trims it to the map.</summary>
        private static LevelLayout LayoutFor(string sceneName) =>
            Layouts.TryGetValue(sceneName, out LevelLayout layout) ? layout
                : new LevelLayout { Scale = 1.0f, ClearSoftDressing = true, Complex = new ComplexConfig { MaxSide = 28f } };

        /// <summary>Level 02: the market stalls (between the compound and the delivery lane), the wind pump and the village
        /// house make room for the square compound; the farm vehicles keep their validated routes (all kept in the farm
        /// builders' source).</summary>
        private static string Level02PreMoves(Scene scene)
        {
            string moves = Level02Builder.ApplyBaseClearanceMoves(scene);
            string plan = Level02Farm.FarmVehicleRoutes.EnsureDeliveryPlan(scene, false, new[] { 15.0f, 15.2f, 15.4f });
            string routes = Level02Farm.FarmVehicleRoutes.ApplyRoutes(scene);
            int best = plan.IndexOf("saved", System.StringComparison.Ordinal);
            return moves + "; " + (best >= 0 ? plan.Substring(best) : plan.Substring(Mathf.Max(0, plan.Length - 120))).Replace("\n", " ") + "; " + routes;
        }

        private enum Facing
        {
            Dome,
            Pad,
            Down,
            Out,
        }

        private sealed class SlotPair
        {
            public string Left;
            public string Right;   // null = single slot on the axis
            public Vector2[] Spots; // (lat, along) of the RIGHT side (left is mirrored), unscaled HQ units
            public Facing Facing;
            public bool FlagshipOnly;
            public bool StandardOnly;
            public bool OffForecourt; // may stand outside the forecourt (landing facilities)
            public bool OnAxis;       // allowed in the walkway corridor
        }

        private static Vector2 P(float lat, float along) => new Vector2(lat, along);

        private static Vector2 Ring(float radius, float degreesFromDown) =>
            new Vector2(Mathf.Sin(degreesFromDown * Mathf.Deg2Rad) * radius, Mathf.Cos(degreesFromDown * Mathf.Deg2Rad) * radius);

        /// <summary>Placement order = priority. Screen left gets barracks / reactor / hangar, screen right logistics /
        /// research / maintenance (similar visual weight on both sides).</summary>
        private static readonly SlotPair[] Slots =
        {
            new SlotPair { Left = "MainGate", Spots = new[] { P(0f, 5.7f) }, Facing = Facing.Down, OnAxis = true },
            new SlotPair { Left = "GuardPost", Right = "GuardPost", Spots = new[] { P(2.3f, 5.4f), P(2.5f, 6.2f) }, Facing = Facing.Dome, OnAxis = true },
            new SlotPair { Left = "WingBarracks", Right = "WingLogistics", Spots = new[] { P(8.4f, -0.6f), P(7.8f, 0.6f), P(7.6f, -1.8f), P(7.2f, 1.6f) }, Facing = Facing.Dome },
            new SlotPair { Left = "Reactor", Right = "Research", Spots = new[] { P(7.0f, 4.2f), P(6.5f, 5.0f), P(8.6f, 2.8f), P(6.2f, 6.2f) }, Facing = Facing.Dome },
            new SlotPair { Left = "Radar", Right = "Radar", Spots = new[] { P(11.2f, -4.6f), P(8.2f, -5.6f), P(10.4f, -1.6f), P(6.9f, -5.9f) }, Facing = Facing.Dome },
            new SlotPair { Left = "Hangar", Right = "Maintenance", Spots = new[] { P(5.7f, 9.0f), P(6.0f, 7.8f), P(5.6f, 10.4f) }, Facing = Facing.Pad, OffForecourt = true },
            new SlotPair { Left = "ShieldPylon", Right = "ShieldPylon", Spots = new[] { Ring(12.2f, 62f), Ring(11.6f, 70f) }, Facing = Facing.Out, FlagshipOnly = true },
            new SlotPair { Left = "ShieldPylon", Right = "ShieldPylon", Spots = new[] { Ring(12.4f, 100f), Ring(11.8f, 95f) }, Facing = Facing.Out, FlagshipOnly = true },
            new SlotPair { Left = "ShieldPylon", Right = "ShieldPylon", Spots = new[] { Ring(12.2f, 128f), Ring(11.0f, 122f) }, Facing = Facing.Out, FlagshipOnly = true },
            new SlotPair { Left = "ShieldPylon", Right = "ShieldPylon", Spots = new[] { Ring(6.6f, 105f), Ring(6.4f, 120f), Ring(6.4f, 80f) }, Facing = Facing.Out, StandardOnly = true },
        };

        private const float RingInner = 4.3f;  // tucked under the deck rim
        private const float RingOuter = 10.4f;
        private const float RingTop = 0.13f;
        private const float RingSpan = 128f;   // degrees each side of the pad axis (the enemy side stays open)

        private sealed class Placed
        {
            public Vector2 Center;
            public float Radius;
            public bool OnAxis;
        }

        private sealed class FitContext
        {
            public Transform Hq;
            public float Scale;
            public Vector3 Down;
            public Vector3 Right;
            public Vector2[][] Paths;
            public BuildNode[] Nodes;
            public Transform BaseTarget;
            public Vector2 PadCenter;
            public bool HasPad;
            public float PadAlong;
            public List<Rect> Obstacles;
            public List<string> ObstacleNames;
            public List<Transform> SoftDressing;
            public readonly List<Vector4> ConnectorSegments = new List<Vector4>(); // world XZ a (xy) -> b (zw)
            public float ConnectorHalfWidth;
            public bool HasForecourt;
            public Vector2 ForecourtCenter;
            public float ForecourtRadius;
            public readonly List<Placed> Placed = new List<Placed>();
            public List<VehicleLane> Vehicles = new List<VehicleLane>();
            public Compound Outpost;

            public Vector2 World(Vector2 latAlong)
            {
                Vector3 c = Hq.position + (Right * latAlong.x + Down * latAlong.y) * Scale;
                return new Vector2(c.x, c.z);
            }

            /// <summary>Frame point in metres (no HQ scale) to world XZ.</summary>
            public Vector2 WorldMetres(Vector2 latAlong)
            {
                Vector3 c = Hq.position + Right * latAlong.x + Down * latAlong.y;
                return new Vector2(c.x, c.z);
            }

            /// <summary>World XZ to frame metres (lat, along).</summary>
            public Vector2 FrameMetres(Vector2 world)
            {
                Vector3 rel = new Vector3(world.x - Hq.position.x, 0f, world.y - Hq.position.z);
                return new Vector2(Vector3.Dot(rel, Right), Vector3.Dot(rel, Down));
            }
        }

        /// <summary>Places the complex; returns statics to merge, extras for the quality switch and a report.</summary>
        private static string BuildExpansion(Scene scene, Transform hq, LevelLayout layout, Transform landing, Transform baseTarget,
            Vector2[][] paths, BuildNode[] nodes, Vector3 down, Vector3 right, List<MeshFilter> merge, List<MeshFilter> casters,
            List<GameObject> extras, List<GameObject> temporary)
        {
            Transform old = hq.Find("Modules");
            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
            }

            var container = new GameObject("Modules").transform;
            container.SetParent(hq, false);

            // Bring back everything an earlier run switched off (marked by name), then decide again from scratch.
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform piece in root.GetComponentsInChildren<Transform>(true))
                {
                    if (piece.name.EndsWith(ClearedMarker))
                    {
                        piece.name = piece.name.Substring(0, piece.name.Length - ClearedMarker.Length);
                        piece.gameObject.SetActive(true);
                    }
                }
            }

            // Level-specific room-making first (it moves scenery the fit must see in its new place).
            string preMoves = layout.Complex?.PreMoves != null ? layout.Complex.PreMoves(scene) : null;

            Transform clearRoot = FindByPath(scene, layout.ClearableDressing);
            var fit = new FitContext
            {
                Hq = hq, Scale = layout.Scale, Down = down, Right = right, Paths = paths, Nodes = nodes, BaseTarget = baseTarget,
                Obstacles = CollectObstacles(scene, hq, landing, clearRoot, layout.ClearSoftDressing, layout.Outpost != null || layout.Complex != null,
                    out List<string> obstacleNames, out List<Transform> soft),
                ObstacleNames = obstacleNames,
                SoftDressing = soft,
                Vehicles = CollectVehicleLanes(scene),
            };
            if (landing != null)
            {
                fit.HasPad = true;
                fit.PadCenter = new Vector2(landing.position.x, landing.position.z);
                fit.PadAlong = Vector3.Dot(landing.position - hq.position, down) / layout.Scale;
            }

            if (!string.IsNullOrEmpty(layout.Forecourt))
            {
                Transform fc = FindWithRenderer(scene, layout.Forecourt);
                var renderer = fc != null ? fc.GetComponent<Renderer>() : null;
                if (renderer != null)
                {
                    fit.HasForecourt = true;
                    fit.ForecourtCenter = new Vector2(renderer.bounds.center.x, renderer.bounds.center.z);
                    fit.ForecourtRadius = Mathf.Min(renderer.bounds.extents.x, renderer.bounds.extents.z);
                }
            }

            if (layout.Complex != null)
            {
                ClearedNames.Clear();
                RelocatedNames.Clear();
                RelocatedSpots.Clear();
                UnmovedNames.Clear();
                string square = BuildComplex(scene, hq, layout, fit, landing, clearRoot, merge, casters, extras, temporary);
                int clearedSquare = ClearOutpostDressing(fit, clearRoot);
                if (container.childCount == 0)
                {
                    Object.DestroyImmediate(container.gameObject);
                }

                return (preMoves != null ? "[pre] " + preMoves + "; " : "") + square +
                    (clearedSquare > 0 ? $", {clearedSquare} small dressing props under the compound switched off" : "") +
                    (RelocatedNames.Count > 0 ? $", {RelocatedNames.Count} XP props moved out of the compound" : "") +
                    (UnmovedNames.Count > 0 ? $", {UnmovedNames.Count} XP props could not be moved ({string.Join(", ", UnmovedNames.Distinct().Take(8))})" : "");
            }

            var built = new List<string>();
            var skipped = new List<string>();
            int pylons = 0;
            foreach (SlotPair pair in Slots)
            {
                if ((pair.FlagshipOnly && !layout.Flagship) || (pair.StandardOnly && layout.Flagship))
                {
                    continue;
                }

                // Outpost levels lay out their own modules; the slots only add the gate, guard posts and front pylons.
                if (layout.Outpost != null && !(pair.OnAxis || pair.Left == "ShieldPylon"))
                {
                    continue;
                }

                var left = AssetDatabase.LoadAssetAtPath<GameObject>(BaseHeadquartersBuilder.ModulePrefabPath(pair.Left));
                var rightPrefab = pair.Right != null ? AssetDatabase.LoadAssetAtPath<GameObject>(BaseHeadquartersBuilder.ModulePrefabPath(pair.Right)) : null;
                if (left == null || (pair.Right != null && rightPrefab == null))
                {
                    skipped.Add(pair.Left + " (prefab missing - run 46)");
                    continue;
                }

                float rLeft = Footprint(left) * layout.Scale;
                float rRight = rightPrefab != null ? Footprint(rightPrefab) * layout.Scale : 0f;
                var reasons = new List<string>();
                Vector2 chosen = default;
                bool found = false;
                foreach (Vector2 spot in Candidates(pair))
                {
                    Vector2 leftSpot = pair.Right == null ? spot : new Vector2(-spot.x, spot.y);
                    if (!Fits(fit, leftSpot, rLeft, pair, out string reason))
                    {
                        reasons.Add("L:" + reason);
                        continue;
                    }

                    if (pair.Right != null && !Fits(fit, spot, rRight, pair, out reason))
                    {
                        reasons.Add("R:" + reason);
                        continue;
                    }

                    if (pair.Right != null && Vector2.Distance(fit.World(leftSpot), fit.World(spot)) < rLeft + rRight + 0.25f)
                    {
                        reasons.Add("pair overlaps itself");
                        continue;
                    }

                    chosen = spot;
                    found = true;
                    break;
                }

                if (!found)
                {
                    // Report the most common blockers only.
                    string why = string.Join(", ", reasons.GroupBy(r => r).OrderByDescending(g => g.Count()).Take(3).Select(g => g.Key + " x" + g.Count()));
                    skipped.Add((pair.Right != null ? pair.Left + "/" + pair.Right : pair.Left) + " (" + why + ")");
                    continue;
                }

                Vector2 leftChosen = pair.Right == null ? chosen : new Vector2(-chosen.x, chosen.y);
                Spawn(fit, container, left, pair.Left + (pair.Right != null ? "_L" : ""), leftChosen, rLeft, pair, layout, merge, extras);
                if (pair.Right != null)
                {
                    Spawn(fit, container, rightPrefab, pair.Right + "_R", chosen, rRight, pair, layout, merge, extras);
                }

                if (pair.Left == "ShieldPylon")
                {
                    pylons += 2;
                }
                else
                {
                    built.Add(pair.Right != null && pair.Right != pair.Left ? pair.Left + "+" + pair.Right : pair.Left + (pair.Right != null ? " x2" : ""));
                }
            }

            int ringSegments = 0, connectors = 0;
            if (layout.Flagship)
            {
                ringSegments = BuildRing(fit, hq, merge, temporary);
            }

            connectors = BuildConnectors(fit, hq, container, layout, merge, temporary);
            ClearedNames.Clear();
            RelocatedNames.Clear();
            RelocatedSpots.Clear();
            UnmovedNames.Clear();
            Transform oldOutpost = hq.Find(OutpostRootName);
            if (layout.Outpost == null && oldOutpost != null)
            {
                Object.DestroyImmediate(oldOutpost.gameObject);
            }

            string outpost = layout.Outpost != null ? "; " + BuildOutpost(scene, hq, layout.Outpost, fit, merge, casters, extras, temporary) : "";
            int cleared = layout.Outpost != null ? ClearOutpostDressing(fit) : ClearDressing(fit, clearRoot, layout);
            return $"complex: {string.Join(", ", built)}{(pylons > 0 ? ", " + pylons + " shield pylons" : "")}" + outpost +
                (UnmovedNames.Count > 0 ? $", {UnmovedNames.Count} XP props could not be moved ({string.Join(", ", UnmovedNames.Distinct().Take(8))})" : "") +
                (layout.Flagship ? $", tactical ring {ringSegments} segments" : "") + $", {connectors} connectors" +
                (cleared > 0 ? $", {cleared} dressing props switched off ({string.Join(", ", ClearedNames.Distinct().Take(12))})" : "") +
                (RelocatedNames.Count > 0 ? $", {RelocatedNames.Count} XP props moved out of the complex ({string.Join(", ", RelocatedNames.GroupBy(n => n).Select(g => g.Key + " x" + g.Count()))})" : "") +
                (skipped.Count > 0 ? "; skipped: " + string.Join("; ", skipped) : "");
        }

        private const string ClearedMarker = " [cleared by BaseHQ]";
        private static readonly List<string> ClearedNames = new List<string>();

        /// <summary>The listed spots first, then a 0.5 m grid around the first one (nearest first, up to 5 m away),
        /// so a pair slides to the closest free symmetric position instead of disappearing. On-axis pieces stay put.</summary>
        private static IEnumerable<Vector2> Candidates(SlotPair pair)
        {
            foreach (Vector2 spot in pair.Spots)
            {
                yield return spot;
            }

            if (pair.OnAxis || pair.Right == null)
            {
                yield break;
            }

            Vector2 origin = pair.Spots[0];
            var grid = new List<Vector2>();
            for (float dx = -5f; dx <= 5.01f; dx += 0.5f)
            {
                for (float dz = -5f; dz <= 5.01f; dz += 0.5f)
                {
                    var p = origin + new Vector2(dx, dz);
                    if ((dx != 0f || dz != 0f) && p.x > 2.5f && new Vector2(dx, dz).magnitude <= 5f)
                    {
                        grid.Add(p);
                    }
                }
            }

            foreach (Vector2 p in grid.OrderBy(p => (p - origin).sqrMagnitude))
            {
                yield return p;
            }
        }

        /// <summary>Switches off old-forecourt dressing pieces that now stand inside a module, on the tactical ring or on a
        /// connector (renamed with a marker so the next run brings them back first).</summary>
        private static int ClearDressing(FitContext fit, Transform clearRoot, LevelLayout layout)
        {
            var pieces = new List<Transform>();
            if (clearRoot != null)
            {
                pieces.AddRange(clearRoot.Cast<Transform>());
            }

            if (fit.SoftDressing != null)
            {
                pieces.AddRange(fit.SoftDressing.Where(p => p != null));
            }

            int count = 0;
            foreach (Transform piece in pieces)
            {
                if (!piece.gameObject.activeSelf)
                {
                    continue;
                }

                Renderer[] renderers = piece.GetComponentsInChildren<Renderer>();
                if (renderers.Length == 0)
                {
                    continue;
                }

                Bounds b = renderers[0].bounds;
                foreach (Renderer r in renderers)
                {
                    b.Encapsulate(r.bounds);
                }

                Vector2 c = XZ(b.center);
                float radius = Mathf.Max(b.extents.x, b.extents.z);
                Vector3 rel = new Vector3(c.x, 0f, c.y) - new Vector3(fit.Hq.position.x, 0f, fit.Hq.position.z);
                Vector2 latAlong = new Vector2(Vector3.Dot(rel, fit.Right), Vector3.Dot(rel, fit.Down)) / fit.Scale;
                float angle = Mathf.Abs(Mathf.Atan2(latAlong.x, latAlong.y) * Mathf.Rad2Deg);
                bool onRing = layout.Flagship && latAlong.magnitude < RingOuter + radius / fit.Scale + 0.3f && angle <= RingSpan + 4f;
                bool inModule = fit.Placed.Any(p => Vector2.Distance(c, p.Center) < p.Radius + radius + 0.2f);
                bool onConnector = fit.ConnectorSegments.Any(s =>
                    DistanceToPolyline(c, new[] { new Vector2(s.x, s.y), new Vector2(s.z, s.w) }) < fit.ConnectorHalfWidth + radius * 0.7f);
                if (!(onRing || inModule || onConnector))
                {
                    continue;
                }

                bool xp = piece.GetComponentInChildren<AlienDefense.Environment.TractorAbsorbableProp>(true) != null
                    || piece.GetComponentInParent<AlienDefense.Environment.TractorAbsorbableProp>(true) != null;
                if (xp)
                {
                    // XP prop: move it to the nearest free spot instead (the level's XP total must not change).
                    if (Relocate(fit, piece, c, radius))
                    {
                        RelocatedNames.Add(piece.name);
                    }

                    continue;
                }

                piece.gameObject.SetActive(false);
                ClearedNames.Add(piece.name);
                piece.name += ClearedMarker;
                count++;
            }

            return count;
        }

        private static readonly List<string> RelocatedNames = new List<string>();
        private static readonly List<Vector2> RelocatedSpots = new List<Vector2>();

        /// <summary>Moves an XP prop out of the complex: rings of candidate spots around its current position (0.5 m to
        /// 6 m away), nearest first, that clear the modules, connectors, ring, deck, pad, roads, build nodes, scenery
        /// and the props already moved. Height follows the terrain. False (prop left in place) when nothing fits.</summary>
        private static bool Relocate(FitContext fit, Transform piece, Vector2 from, float radius)
        {
            // Outpost compounds are larger than a module: search further (up to 14 m) so a prop in the middle of the
            // compound still finds the nearest free spot outside it.
            float reach = fit.Outpost != null ? 14f : 6f;
            for (float d = 0.5f; d <= reach; d += 0.5f)
            {
                int directions = d > 6f ? 32 : 16;
                for (int k = 0; k < directions; k++)
                {
                    float a = k * Mathf.PI * 2f / directions;
                    Vector2 p = from + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
                    if (fit.Placed.Any(m => Vector2.Distance(p, m.Center) < m.Radius + radius + 0.3f)
                        || fit.ConnectorSegments.Any(s => DistanceToPolyline(p, new[] { new Vector2(s.x, s.y), new Vector2(s.z, s.w) }) < fit.ConnectorHalfWidth + radius + 0.2f)
                        || Vector2.Distance(p, XZ(fit.Hq.position)) < BaseHeadquartersBuilder.DeckRadius * fit.Scale + radius + 0.4f
                        || (fit.HasPad && Vector2.Distance(p, fit.PadCenter) < 3.2f + radius)
                        || fit.Paths.Any(line => DistanceToPolyline(p, line) < radius + 1.3f)
                        || fit.Nodes.Any(n => n != null && Vector2.Distance(p, XZ(n.BuildPoint.position)) < radius + 2.0f)
                        || fit.Obstacles.Any(r => CircleHitsRect(p, radius, r))
                        || RelocatedSpots.Any(q => Vector2.Distance(p, q) < radius + 0.5f)
                        || (fit.Outpost != null && fit.Outpost.Contains(p, radius + 0.4f))
                        || VehicleLaneHit(fit, p, radius))
                    {
                        continue;
                    }

                    Vector3 delta = new Vector3(p.x - from.x, 0f, p.y - from.y);
                    Vector3 target = piece.position + delta;
                    if (GroundRange(p, 0.05f, out float low, out _))
                    {
                        target.y = piece.position.y + (low - SampleTerrain(from, piece.position.y));
                    }

                    Undo.RecordObject(piece, "Relocate dressing for the UFO Base complex");
                    piece.position = target;
                    RelocatedSpots.Add(p);
                    return true;
                }
            }

            return false;
        }

        private static float SampleTerrain(Vector2 p, float fallback) => GroundRange(p, 0.05f, out float low, out _) ? low : fallback;

        private static Transform FindWithRenderer(Scene scene, string name)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == name && t.GetComponent<Renderer>() != null)
                    {
                        return t;
                    }
                }
            }

            return null;
        }

        /// <summary>Finds "Parent/Child" (the last two names of a path) anywhere in the scene.</summary>
        private static Transform FindByPath(Scene scene, string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return null;
            }

            string[] parts = path.Split('/');
            string leaf = parts[parts.Length - 1], parent = parts.Length > 1 ? parts[parts.Length - 2] : null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == leaf && (parent == null || (t.parent != null && t.parent.name == parent)))
                    {
                        return t;
                    }
                }
            }

            return null;
        }

        private static void Spawn(FitContext fit, Transform container, GameObject prefab, string name, Vector2 latAlong, float radius,
            SlotPair pair, LevelLayout layout, List<MeshFilter> merge, List<GameObject> extras)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, container.gameObject.scene);
            instance.name = name;
            Transform t = instance.transform;
            t.SetParent(container, false);

            // Modules stand on the ground; their 0.22 m plinths rise above the 0.13 m tactical ring where they overlap it.
            // HQ local frame: +Z = screen down (along), +X = screen left (-lat).
            t.localPosition = new Vector3(-latAlong.x, 0f, latAlong.y);
            if (GroundRange(fit.World(latAlong), radius, out _, out float groundTop) && groundTop > t.position.y)
            {
                t.position = new Vector3(t.position.x, groundTop, t.position.z); // never sink into a slope
            }
            Vector3 localPos = t.localPosition;
            Vector3 face;
            switch (pair.Facing)
            {
                case Facing.Pad:
                    face = new Vector3(0f, 0f, fit.PadAlong) - localPos;
                    break;
                case Facing.Down:
                    face = Vector3.forward;
                    break;
                case Facing.Out:
                    face = new Vector3(localPos.x, 0f, localPos.z);
                    break;
                default:
                    face = -new Vector3(localPos.x, 0f, localPos.z);
                    break;
            }

            face.y = 0f;
            t.localRotation = face.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(face) : Quaternion.identity;
            fit.Placed.Add(new Placed { Center = fit.World(latAlong), Radius = radius, OnAxis = pair.OnAxis });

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
                if (filter != null && filter.sharedMesh != null
                    && GameObjectUtility.GetStaticEditorFlags(renderer.gameObject).HasFlag(StaticEditorFlags.BatchingStatic))
                {
                    merge.Add(filter);
                    renderer.enabled = false;
                }
            }
        }

        /// <summary>Footprint radius of a module prefab (its Body / Glow meshes, half of the larger XZ extent, +12%).</summary>
        private static float Footprint(GameObject prefab)
        {
            float extent = 0.5f;
            foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null || UnderDrone(filter.transform))
                {
                    continue;
                }

                Bounds b = filter.sharedMesh.bounds;
                Matrix4x4 m = prefab.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                foreach (Vector3 corner in new[] { new Vector3(b.min.x, 0f, b.min.z), new Vector3(b.max.x, 0f, b.min.z), new Vector3(b.min.x, 0f, b.max.z), new Vector3(b.max.x, 0f, b.max.z) })
                {
                    Vector3 p = m.MultiplyPoint3x4(corner);
                    extent = Mathf.Max(extent, Mathf.Abs(p.x), Mathf.Abs(p.z));
                }
            }

            return extent * 1.12f;
        }

        private static bool Fits(FitContext fit, Vector2 latAlong, float radius, SlotPair pair, out string reason)
        {
            Vector2 c = fit.World(latAlong);
            float s = fit.Scale;
            if (fit.Paths.Any(line => DistanceToPolyline(c, line) < radius + 1.5f))
            {
                reason = "enemy road";
                return false;
            }

            if (fit.Nodes.Any(n => n != null && Vector2.Distance(c, XZ(n.BuildPoint.position)) < radius + 2.1f))
            {
                reason = "build node";
                return false;
            }

            // Farm vehicles' lanes (2026-11-18: a wing module had been placed on Level 02's delivery truck loop - the
            // truck has no collider, so it drove straight through the building).
            if (VehicleLaneHit(fit, c, radius))
            {
                reason = "vehicle lane";
                return false;
            }

            if (fit.BaseTarget != null && Vector2.Distance(c, XZ(fit.BaseTarget.position)) < radius + 1.0f)
            {
                reason = "base target";
                return false;
            }

            if (!pair.OnAxis && latAlong.magnitude * s < radius + BaseHeadquartersBuilder.DeckRadius * s + 0.15f)
            {
                reason = "command deck";
                return false;
            }

            // On-axis pieces (main gate, guard posts) are designed to stand between the deck and the pad.
            if (!pair.OnAxis && fit.HasPad && Vector2.Distance(c, fit.PadCenter) < radius + 3.1f)
            {
                reason = "landing pad";
                return false;
            }

            if (!pair.OnAxis && fit.HasPad && latAlong.y > 3.5f && latAlong.y < fit.PadAlong && Mathf.Abs(latAlong.x) * s < radius + 0.9f)
            {
                reason = "walkway";
                return false;
            }

            if (fit.Placed.Any(p => !(p.OnAxis && pair.OnAxis) && Vector2.Distance(c, p.Center) < radius + p.Radius + 0.25f))
            {
                reason = "another module";
                return false;
            }

            // Uneven ground (Level 01's hills): the plinths are 0.22 m tall, so the footprint must be nearly flat and
            // close to the base's own ground height.
            if (GroundRange(c, radius, out float low, out float high) && (high - low > 0.45f || high - fit.Hq.position.y > 0.6f || fit.Hq.position.y - low > 0.8f))
            {
                reason = "uneven ground";
                return false;
            }

            int hit = fit.Obstacles.FindIndex(r => CircleHitsRect(c, radius + 0.15f, r));
            if (hit >= 0)
            {
                reason = "scenery " + fit.ObstacleNames[hit];
                return false;
            }

            if (fit.HasForecourt && !pair.OffForecourt && Vector2.Distance(c, fit.ForecourtCenter) + radius > fit.ForecourtRadius - 0.15f)
            {
                reason = "off the forecourt";
                return false;
            }

            reason = null;
            return true;
        }

        /// <summary>Lowest / highest terrain height under the centre and eight points on the footprint rim. False when no
        /// terrain covers the spot (flat mesh ground: Level 03 sand, Level 04 plaza).</summary>
        private static bool GroundRange(Vector2 c, float radius, out float low, out float high)
        {
            low = float.MaxValue;
            high = float.MinValue;
            bool any = false;
            for (int i = -1; i < 8; i++)
            {
                Vector2 p = i < 0 ? c : c + new Vector2(Mathf.Cos(i * Mathf.PI / 4f), Mathf.Sin(i * Mathf.PI / 4f)) * radius;
                foreach (Terrain terrain in Terrain.activeTerrains)
                {
                    Vector3 o = terrain.transform.position, size = terrain.terrainData.size;
                    if (p.x < o.x || p.y < o.z || p.x > o.x + size.x || p.y > o.z + size.z)
                    {
                        continue;
                    }

                    float h = terrain.SampleHeight(new Vector3(p.x, 0f, p.y)) + o.y;
                    low = Mathf.Min(low, h);
                    high = Mathf.Max(high, h);
                    any = true;
                    break;
                }
            }

            return any;
        }

        private static bool CircleHitsRect(Vector2 c, float r, Rect rect)
        {
            float x = Mathf.Clamp(c.x, rect.xMin, rect.xMax), y = Mathf.Clamp(c.y, rect.yMin, rect.yMax);
            return (new Vector2(x, y) - c).sqrMagnitude < r * r;
        }

        private static readonly string[] WaterWords = { "water", "river", "lake", "pond", "sea", "ocean", "canal", "bridge", "lagoon", "stream" };

        /// <summary>Scenery the complex must not stand on: anything 0.5 m+ tall with a 0.45-25 m footprint, plus water and
        /// bridges of any height. Trees and palms count with their trunk only (their canopy may hang over a module, the
        /// way it hangs over the ground). The HQ, the landing pad, the player, build nodes, enemies, cameras and the
        /// level's clearable dressing group are ignored.</summary>
        private static List<Rect> CollectObstacles(Scene scene, Transform hq, Transform landing, Transform clearRoot, bool softClearable,
            bool relocateXp, out List<string> names, out List<Transform> soft)
        {
            var rects = new List<Rect>();
            names = new List<string>();
            soft = new List<Transform>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == "Player" || root.name == "CameraRig" || root.name == "EventSystem" || root.GetComponent<Canvas>() != null)
                {
                    continue;
                }

                foreach (Renderer r in root.GetComponentsInChildren<Renderer>(false))
                {
                    if (!r.enabled || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer
                        || r.transform.IsChildOf(hq) || (landing != null && r.transform.IsChildOf(landing))
                        || r.GetComponentInParent<BuildNode>() != null || r.GetComponentInParent<Canvas>() != null
                        || r.GetComponentInParent<AlienDefense.Enemies.EnemyController>() != null
                        || r.GetComponentInParent<AlienDefense.Environment.FarmMachineRoute>() != null // moving: its lane counts
                        || (clearRoot != null && r.transform.IsChildOf(clearRoot)))
                    {
                        continue;
                    }

                    Bounds b = r.bounds;
                    float foot = Mathf.Max(b.size.x, b.size.z);
                    string name = (r.name + " " + (r.sharedMaterial != null ? r.sharedMaterial.name : "")).ToLowerInvariant();
                    string path = (r.transform.parent != null ? r.transform.parent.name + "/" : "") + r.name;
                    if (relocateXp)
                    {
                        // Outpost: any small XP prop (bush, flower, rock, crate...) is moved out of the compound, never
                        // a reason to leave a hole in it.
                        var absorbable = r.GetComponentInParent<AlienDefense.Environment.TractorAbsorbableProp>(true);
                        bool absorbableName = absorbable == null && PathHas(r.transform, "absorbable");
                        if ((absorbable != null || absorbableName) && b.size.y < 2.8f && foot < 6f)
                        {
                            Transform xpPiece = absorbable != null ? absorbable.transform : PieceRoot(r.transform);
                            if (!soft.Contains(xpPiece))
                            {
                                soft.Add(xpPiece);
                            }

                            continue;
                        }

                        // Small decorative props (crates, sacks, boxes) inside the square compound are switched off.
                        if (b.size.y < 1.6f && foot < 2.5f && PathHas(r.transform, "prop") && !PathHas(r.transform, "gameplay") && !PathHas(r.transform, "pickup"))
                        {
                            Transform propPiece = PieceRoot(r.transform);
                            if (!soft.Contains(propPiece))
                            {
                                soft.Add(propPiece);
                            }

                            continue;
                        }
                    }

                    if (softClearable && IsSoftDressing(r, b, out Transform piece))
                    {
                        if (!soft.Contains(piece))
                        {
                            soft.Add(piece);
                        }

                        continue;
                    }
                    bool water = WaterWords.Any(w => name.Contains(w)) && foot < 120f;
                    bool solid = b.size.y >= 0.5f && foot >= 0.45f && foot <= 25f;
                    bool tree = b.size.y > 2.5f && (path.ToLowerInvariant().Contains("tree") || path.ToLowerInvariant().Contains("palm"));
                    if (tree)
                    {
                        // Trunk footprint: the middle 30% of the canopy bounds (min 0.6 m).
                        Vector2 size = new Vector2(Mathf.Max(0.6f, b.size.x * 0.3f), Mathf.Max(0.6f, b.size.z * 0.3f));
                        rects.Add(new Rect(b.center.x - size.x * 0.5f, b.center.z - size.y * 0.5f, size.x, size.y));
                        names.Add(path);
                    }
                    else if (water || solid)
                    {
                        rects.Add(new Rect(b.min.x, b.min.z, b.size.x, b.size.z));
                        names.Add(r.transform.parent != null ? r.transform.parent.name + "/" + r.name : r.name);
                    }
                }
            }

            return rects;
        }

        private static bool PathHas(Transform t, string word)
        {
            for (int i = 0; i < 4 && t != null; i++, t = t.parent)
            {
                if (t.name.IndexOf(word, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }

            return false;
        }

        /// <summary>The whole prop a renderer belongs to: LODGroup owner, else the outermost prefab instance, else the
        /// renderer itself (never a scene group).</summary>
        private static Transform PieceRoot(Transform t)
        {
            var lod = t.GetComponentInParent<LODGroup>(true);
            if (lod != null) return lod.transform;
            GameObject outer = PrefabUtility.GetOutermostPrefabInstanceRoot(t.gameObject);
            return outer != null && outer.transform.parent != null ? outer.transform : t;
        }

        private static readonly string[] SoftWords = { "bush", "flower", "poppy", "daisy", "tulip", "grass", "weed", "fern", "shrub", "clover", "sprout", "tuft", "leafplant" };
        private static readonly string[] HardWords = { "tree", "palm", "house", "barn", "fence", "pen", "coop", "stall", "silo", "mill", "well", "rock", "boulder", "animal", "cow", "pig", "sheep", "chicken", "horse" };

        /// <summary>Small soft dressing: a bush / flower / grass prop under 1.8 m tall and 3 m wide, not XP-absorbable and
        /// not part of anything "hard" (houses, pens, trees, rocks, animals). Returns the prop's own root (outermost
        /// prefab instance, or the renderer itself) - the object that gets switched off.</summary>
        private static bool IsSoftDressing(Renderer r, Bounds b, out Transform piece)
        {
            piece = null;
            // XP-absorbable bushes / flowers count too: they are relocated (never switched off), so the XP total stays.
            if (b.size.y > 1.8f || Mathf.Max(b.size.x, b.size.z) > 3f)
            {
                return false;
            }

            // The piece is the whole prop: the object carrying TractorAbsorbableProp (so its collider and XP move with
            // the visuals), else the LODGroup owner (all LOD levels together), else the outermost prefab instance,
            // else the renderer itself; then up through any "PF_" wrapper.
            var absorbable = r.GetComponentInParent<AlienDefense.Environment.TractorAbsorbableProp>(true);
            var lodGroup = r.GetComponentInParent<LODGroup>(true);
            GameObject outer = PrefabUtility.GetOutermostPrefabInstanceRoot(r.gameObject);
            Transform candidate = absorbable != null ? absorbable.transform
                : lodGroup != null ? lodGroup.transform
                : outer != null && outer.transform.parent != null ? outer.transform
                : r.transform;
            while (absorbable == null && candidate.parent != null && candidate.parent.name.StartsWith("PF_"))
            {
                candidate = candidate.parent;
            }
            string path = "";
            for (Transform t = r.transform; t != null; t = t.parent)
            {
                path += t.name.ToLowerInvariant() + "/";
                if (t == candidate)
                {
                    break;
                }
            }

            // The prop itself (and a couple of its group folders) must read as soft, never as hard.
            string groups = path + (candidate.parent != null ? candidate.parent.name.ToLowerInvariant() : "");
            if (HardWords.Any(w => groups.Contains(w)) || !SoftWords.Any(w => groups.Contains(w)))
            {
                return false;
            }

            // A soft piece must not hide something bigger with it.
            Renderer[] all = candidate.GetComponentsInChildren<Renderer>(true);
            if (all.Length > 6 || all.Any(x => x.bounds.size.y > 1.8f))
            {
                return false;
            }

            piece = candidate;
            return true;
        }

        // ------------------------------------------------------------------ tactical floor ring + connectors

        private static Material LoadMaterial(string name) =>
            AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Game/Art/Base/Headquarters/Materials/{name}.mat");

        /// <summary>Tactical deck ring around the command deck (flagship): segments every 8 degrees over the back and
        /// the sides, each kept only when it clears roads, nodes, the base target, the pad and scenery and stays on the
        /// forecourt. Deck plates, a dark outer skirt, a cyan rim line and radial light lines.</summary>
        private static int BuildRing(FitContext fit, Transform hq, List<MeshFilter> merge, List<GameObject> temporary)
        {
            Material deck = LoadMaterial("M_BaseHQ_DeckPlates"), cyan = LoadMaterial("M_BaseHQ_EnergyCyan");
            if (deck == null || cyan == null)
            {
                return 0;
            }

            var pm = new ProcMesh();
            int kept = 0;
            const float step = 8f;
            for (float a0 = -RingSpan; a0 < RingSpan - 0.01f; a0 += step)
            {
                float a1 = a0 + step;
                Vector2[] corners = { Ring(RingInner, a0), Ring(RingOuter, a0), Ring(RingOuter, a1), Ring(RingInner, a1) };
                Vector2 mid = (Ring(RingInner + 2.5f, a0 + step * 0.5f) + Ring(RingOuter - 1f, a0 + step * 0.5f)) * 0.5f;
                bool clear = corners.Concat(new[] { Ring(RingOuter, a0 + step * 0.5f), mid }).All(p => PointClear(fit, p, 0.9f));
                if (!clear)
                {
                    continue;
                }

                kept++;
                // HQ local: x = -lat, z = along.
                Vector2[] local = corners.Select(p => new Vector2(-p.x, p.y)).ToArray();
                using (pm.At(new Vector3(0f, RingTop, 0f)))
                {
                    pm.PlanarPolygon(deck, local, p => p / 2.2f);
                    Vector2 o0 = new Vector2(-Ring(RingOuter, a0).x, Ring(RingOuter, a0).y);
                    Vector2 o1 = new Vector2(-Ring(RingOuter, a1).x, Ring(RingOuter, a1).y);
                    pm.Wall(deck, new Vector3(o0.x, -0.45f, o0.y), new Vector3(o1.x, -0.45f, o1.y), 0.45f, 1f, false);
                    // Cyan rim line.
                    Vector2 i0 = new Vector2(-Ring(RingOuter - 0.18f, a0).x, Ring(RingOuter - 0.18f, a0).y);
                    Vector2 i1 = new Vector2(-Ring(RingOuter - 0.18f, a1).x, Ring(RingOuter - 0.18f, a1).y);
                    Vector2 e0 = new Vector2(-Ring(RingOuter - 0.08f, a0).x, Ring(RingOuter - 0.08f, a0).y);
                    Vector2 e1 = new Vector2(-Ring(RingOuter - 0.08f, a1).x, Ring(RingOuter - 0.08f, a1).y);
                    using (pm.At(new Vector3(0f, 0.008f, 0f)))
                    {
                        pm.PlanarPolygon(cyan, new[] { i0, e0, e1, i1 }, p => Vector2.zero);
                        if (Mathf.RoundToInt(a0 / step) % 2 == 0)
                        {
                            // Radial light line every other segment.
                            Vector2 r0 = new Vector2(-Ring(5.2f, a0 - 0.25f).x, Ring(5.2f, a0 - 0.25f).y);
                            Vector2 r1 = new Vector2(-Ring(RingOuter - 0.2f, a0 - 0.12f).x, Ring(RingOuter - 0.2f, a0 - 0.12f).y);
                            Vector2 r2 = new Vector2(-Ring(RingOuter - 0.2f, a0 + 0.12f).x, Ring(RingOuter - 0.2f, a0 + 0.12f).y);
                            Vector2 r3 = new Vector2(-Ring(5.2f, a0 + 0.25f).x, Ring(5.2f, a0 + 0.25f).y);
                            pm.PlanarPolygon(cyan, new[] { r0, r1, r2, r3 }, p => Vector2.zero);
                        }
                    }
                }
            }

            if (kept > 0)
            {
                AddTemporary(hq, pm, "TacticalRing", merge, temporary);
            }

            return kept;
        }

        /// <summary>A point (lat, along) of the ground plan is free: roads, nodes, base target, pad, scenery, forecourt.</summary>
        private static bool PointClear(FitContext fit, Vector2 latAlong, float margin)
        {
            Vector2 c = fit.World(latAlong);
            if (fit.Paths.Any(line => DistanceToPolyline(c, line) < margin + 0.6f)) return false;
            if (fit.Nodes.Any(n => n != null && Vector2.Distance(c, XZ(n.BuildPoint.position)) < 2.0f)) return false;
            if (fit.BaseTarget != null && Vector2.Distance(c, XZ(fit.BaseTarget.position)) < 1.2f) return false;
            if (fit.HasPad && Vector2.Distance(c, fit.PadCenter) < 2.8f) return false;
            if (fit.Obstacles.Any(r => CircleHitsRect(c, 0.2f, r))) return false;
            if (fit.HasForecourt && Vector2.Distance(c, fit.ForecourtCenter) > fit.ForecourtRadius - 0.1f) return false;
            return true;
        }

        /// <summary>Paved connectors from the command deck to each wing / reactor / research / radar module (the
        /// flagship's ring already joins the ones standing on it).</summary>
        private static int BuildConnectors(FitContext fit, Transform hq, Transform container, LevelLayout layout, List<MeshFilter> merge,
            List<GameObject> temporary)
        {
            Material deck = LoadMaterial("M_BaseHQ_DeckPlates"), cyan = LoadMaterial("M_BaseHQ_EnergyCyan");
            if (deck == null || cyan == null)
            {
                return 0;
            }

            var pm = new ProcMesh();
            int count = 0;
            foreach (Transform module in container)
            {
                string kind = module.name.Split('_')[0];
                if (kind == "ShieldPylon" || kind == "MainGate" || kind == "GuardPost" || kind == "Hangar" || kind == "Maintenance")
                {
                    continue;
                }

                Vector3 local = module.localPosition;
                Vector2 dir = new Vector2(local.x, local.z);
                float distance = dir.magnitude;
                if (layout.Flagship && distance < RingOuter)
                {
                    continue; // stands on the tactical ring
                }

                dir /= distance;
                float footprint = Footprint(PrefabUtility.GetCorrespondingObjectFromSource(module.gameObject)) ;
                float from = BaseHeadquartersBuilder.DeckRadius - 0.4f, to = distance - footprint * 0.6f;
                if (layout.Flagship)
                {
                    from = RingOuter - 0.3f;
                }

                if (to - from < 0.3f)
                {
                    continue;
                }

                // Skip connectors that would cross a road or scenery.
                bool clear = true;
                for (float d = from; d <= to; d += 0.6f)
                {
                    Vector2 p = dir * d;
                    clear &= PointClearIgnoringForecourt(fit, new Vector2(-p.x, p.y));
                }

                if (!clear)
                {
                    continue;
                }

                Vector2 side = new Vector2(-dir.y, dir.x) * 0.6f;
                Vector2 a = dir * from, b = dir * to;
                Vector3 wa = hq.TransformPoint(new Vector3(a.x, 0f, a.y)), wb = hq.TransformPoint(new Vector3(b.x, 0f, b.y));
                fit.ConnectorSegments.Add(new Vector4(wa.x, wa.z, wb.x, wb.z));
                fit.ConnectorHalfWidth = 0.6f * layout.Scale;
                using (pm.At(new Vector3(0f, layout.Flagship ? RingTop : 0.1f, 0f)))
                {
                    pm.PlanarPolygon(deck, new[] { a - side, b - side, b + side, a + side }, p => p / 2.2f);
                    using (pm.At(new Vector3(0f, 0.008f, 0f)))
                    {
                        Vector2 s1 = side * 0.82f, s2 = side * 0.92f;
                        pm.PlanarPolygon(cyan, new[] { a + s1, b + s1, b + s2, a + s2 }, p => Vector2.zero);
                        pm.PlanarPolygon(cyan, new[] { a - s2, b - s2, b - s1, a - s1 }, p => Vector2.zero);
                    }
                }

                count++;
            }

            if (count > 0)
            {
                AddTemporary(hq, pm, "Connectors", merge, temporary);
            }

            return count;
        }

        /// <summary>Connector check: roads, build nodes and scenery (connectors may leave the forecourt).</summary>
        private static bool PointClearIgnoringForecourt(FitContext fit, Vector2 latAlong)
        {
            Vector2 c = fit.World(latAlong);
            return !fit.Paths.Any(line => DistanceToPolyline(c, line) < 1.2f)
                && !fit.Nodes.Any(n => n != null && Vector2.Distance(c, XZ(n.BuildPoint.position)) < 1.9f)
                && !fit.Obstacles.Any(r => CircleHitsRect(c, 0.2f, r));
        }

        private static bool UnderDrone(Transform t)
        {
            for (; t != null; t = t.parent)
            {
                if (t.name == "Drone")
                {
                    return true;
                }
            }

            return false;
        }

        private static void AddTemporary(Transform hq, ProcMesh pm, string name, List<MeshFilter> merge, List<GameObject> temporary)
        {
            var go = new GameObject(name);
            go.transform.SetParent(hq, false);
            go.AddComponent<MeshFilter>().sharedMesh = pm.ToMesh(name);
            go.AddComponent<MeshRenderer>().sharedMaterials = pm.Materials;
            merge.Add(go.GetComponent<MeshFilter>());
            temporary.Add(go);
        }
    }
}
