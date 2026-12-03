using System;
using System.Collections.Generic;
using System.Linq;
using AlienDefense.Base.Headquarters;
using AlienDefense.EditorTools.TowerModels;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Theme = AlienDefense.EditorTools.BaseHeadquarters.BaseHeadquartersBuilder.BaseTheme;

namespace AlienDefense.EditorTools.BaseHeadquarters
{
    /// <summary>Square Alien military base (2026-11-18, every campaign level): one closed, near-square compound around
    /// the command HQ instead of modules on long connectors.
    ///
    /// Frame: the HQ's camera frame in metres (lat = screen right, along = screen down, HQ centre = origin), so the
    /// compound is always upright on screen. The enemy road arrives at the HQ front (screen up), the UFO landing pad
    /// lies behind it (screen down).
    ///
    /// 1. Fit: on a 0.5 m grid every cell is classed hard (scenery, water, farm-vehicle lane, uneven ground, enemy
    ///    road behind the HQ front) or "entry" (enemy road in front of the HQ - the road may come into the front
    ///    corner, the floor and fence step around it). The compound is the largest rectangle, symmetric about the HQ
    ///    axis, front edge just ahead of the deck, aspect 1:1 to 1:1.3, no hard cell inside, the landing pad either
    ///    fully inside or fully behind the back edge.
    /// 2. Floor + closed fence along the outline (open only at the HQ facade / enemy entry and at the main gate on
    ///    the back edge, centred, facing the pad), four corner watch towers, main avenue gate -> HQ and a cross avenue
    ///    behind the HQ, with lane markings and running guide lights.
    /// 3. Four facilities, each a list of pieces placed from an anchor (spiral search on the grid, clear of the deck,
    ///    pad, avenues, build nodes, enemy entry and each other): Weapon &amp; Defense (top left), Research (top right),
    ///    UFO Hangar &amp; landing (bottom left), Energy &amp; Supply (bottom right). Narrow sides push the top two
    ///    behind the HQ.
    /// 4. Dressing (light poles, planters, signs - more for some themes) and crew (gate guards, patrol, engineer,
    ///    scientist, logistics, defence soldier). The HQ dome keeps its own five crew.
    /// Gameplay objects never move; nothing gets a collider.</summary>
    public static partial class BaseHeadquartersLevelIntegrator
    {
        /// <summary>Per-level options of the square compound.</summary>
        private sealed class ComplexConfig
        {
            public float MaxSide = 24f;
            public float MaxAspect = 1.3f;

            /// <summary>Level-specific room-making before the fit (Level 02: farm props + truck lane). Returns a report.</summary>
            public Func<Scene, string> PreMoves;
        }

        private const float GridCell = 0.5f;
        private const float GridLat = 15f;       // grid covers lat -15..15
        private const float GridAlongMin = -8f;  // along -8..32
        private const float GridAlongMax = 32f;
        private const float ComplexRoadHalf = 2.8f;
        private const string ComplexRootName = "Complex";

        private static float _groundFallbackY;

        /// <summary>Lowest floor height: the HQ's ground on levels whose base stands on a raised forecourt (Level 04's
        /// plaza sits above the terrain), otherwise no limit.</summary>
        private static float _floorMinY = float.MinValue;

        private enum Facility
        {
            Defense,
            Research,
            Hangar,
            Energy,
        }

        private sealed class PieceSpec
        {
            public Facility Facility;
            public string Prefab;
            public float Radius;  // metres at HQ scale 0.9
            public string Label;
            public bool Flank;    // wants the strip beside the HQ (top corners); falls back to the back half
        }

        /// <summary>Placement order = priority: each facility's signature piece first (hangar, reactor, armory, lab),
        /// then the rest round robin. Defense + Hangar on the left, Research + Energy on the right.</summary>
        private static readonly PieceSpec[] ComplexPieces =
        {
            new PieceSpec { Facility = Facility.Hangar, Prefab = "Out:FlightHangar", Radius = 1.8f, Label = "hangar" },
            new PieceSpec { Facility = Facility.Energy, Prefab = "Mod:Reactor", Radius = 1.8f, Label = "reactor" },
            new PieceSpec { Facility = Facility.Defense, Prefab = "Out:Armory", Radius = 1.7f, Label = "armory", Flank = true },
            new PieceSpec { Facility = Facility.Research, Prefab = "Mod:Research", Radius = 1.65f, Label = "research lab", Flank = true },
            new PieceSpec { Facility = Facility.Hangar, Prefab = "Out:Interceptor", Radius = 1.5f, Label = "interceptor pad" },
            new PieceSpec { Facility = Facility.Energy, Prefab = "Out:SupplyDepot", Radius = 1.95f, Label = "supply depot" },
            new PieceSpec { Facility = Facility.Defense, Prefab = "Mod:Radar", Radius = 1.2f, Label = "radar", Flank = true },
            new PieceSpec { Facility = Facility.Research, Prefab = "Out:ResearchKit", Radius = 1.0f, Label = "holo lab", Flank = true },
            new PieceSpec { Facility = Facility.Hangar, Prefab = "Out:PatrolCraft", Radius = 1.4f, Label = "patrol craft pad" },
            new PieceSpec { Facility = Facility.Energy, Prefab = "Out:CargoStack", Radius = 1.1f, Label = "cargo stack" },
            new PieceSpec { Facility = Facility.Research, Prefab = "Out:CommsMast", Radius = 0.9f, Label = "comms mast", Flank = true },
            new PieceSpec { Facility = Facility.Defense, Prefab = "Mod:ShieldPylon", Radius = 0.6f, Label = "alarm emitter", Flank = true },
            new PieceSpec { Facility = Facility.Hangar, Prefab = "Mod:Maintenance", Radius = 1.55f, Label = "repair station" },
        };

        private sealed class ComplexContext
        {
            public FitContext Fit;
            public float Scale;
            public float Deck;          // deck radius, metres
            public float W, F, Bk;      // compound rectangle (lat -W..W, along F..Bk)
            public bool PadInside;
            public float PadAlong = float.NaN;
            public float PadRadius;
            public bool[,] Hard;
            public bool[,] Entry;
            public bool[,] Street;
            public string[,] Why;   // first reason a cell is hard (report)
            public readonly HashSet<Vector2Int> Road = new HashSet<Vector2Int>(); // avenue cells (frame grid)
            public Compound Compound;

            public int I(float lat) => Mathf.FloorToInt((lat + GridLat) / GridCell);
            public int J(float along) => Mathf.FloorToInt((along - GridAlongMin) / GridCell);
            public static Vector2Int Cell(Vector2 frame) => new Vector2Int(Mathf.FloorToInt(frame.x / GridCell), Mathf.FloorToInt(frame.y / GridCell));
        }

        // ------------------------------------------------------------------ entry point

        private static string BuildComplex(Scene scene, Transform hq, LevelLayout layout, FitContext fit, Transform landing,
            Transform clearRoot, List<MeshFilter> merge, List<MeshFilter> casters, List<GameObject> extras, List<GameObject> temporary)
        {
            BaseHeadquartersBuilder.LoadMaterialLookups();
            _groundFallbackY = hq.position.y;
            _floorMinY = !string.IsNullOrEmpty(layout.Forecourt) ? hq.position.y - 0.02f : float.MinValue;
            foreach (string old in new[] { OutpostRootName, ComplexRootName })
            {
                Transform t = hq.Find(old);
                if (t != null) Object.DestroyImmediate(t.gameObject);
            }

            var root = new GameObject(ComplexRootName).transform;
            root.SetParent(hq, false);
            var cx = new ComplexContext { Fit = fit, Scale = layout.Scale, Deck = BaseHeadquartersBuilder.DeckRadius * layout.Scale };
            if (landing != null)
            {
                cx.PadAlong = Vector3.Dot(landing.position - hq.position, fit.Down);
                cx.PadRadius = BaseHeadquartersBuilder.PadRadius + 0.3f;
            }

            ClassifyGrid(cx);
            if (!FitRectangle(cx, layout.Complex, out string fitNote))
            {
                return "square complex: no room (" + fitNote + ")";
            }

            // Compound cells: the rectangle minus the enemy entry.
            var compound = new Compound { Fit = fit };
            for (float lat = -cx.W; lat < cx.W - 0.01f; lat += GridCell)
            {
                for (float along = cx.F; along < cx.Bk - 0.01f; along += GridCell)
                {
                    if (!cx.Entry[cx.I(lat + 0.01f), cx.J(along + 0.01f)])
                    {
                        compound.Cells.Add(ComplexContext.Cell(new Vector2(lat + 0.01f, along + 0.01f)));
                    }
                }
            }

            cx.Compound = compound;
            fit.Outpost = compound;
            BuildFloor(fit, compound, merge, temporary);

            // Avenues (reserved before pieces are placed).
            BuildAvenues(cx, merge, temporary);

            var placed = new List<string>();
            var skipped = new List<string>();

            // Main gate (back edge centre, facing the pad / camera) and corner watch towers.
            Vector2 gate = new Vector2(0f, cx.Bk);
            var gatePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BaseHeadquartersBuilder.OutpostPrefabPath("SecurityGate"));
            if (gatePrefab != null && compound.Cells.Contains(ComplexContext.Cell(new Vector2(0.01f, cx.Bk - 0.25f))))
            {
                SpawnOutpostPiece(fit, root, gatePrefab, "MainGate", gate, 0f, merge, casters, extras);
                fit.Placed.Add(new Placed { Center = fit.WorldMetres(gate + new Vector2(0f, -0.6f)), Radius = 1.6f });
                placed.Add("main gate");
            }
            else
            {
                skipped.Add("main gate (blocked)");
            }

            float inset = 1.15f * cx.Scale / 0.9f;
            int towers = 0;
            foreach (Vector2 corner in new[]
            {
                new Vector2(-cx.W + inset, cx.F + inset), new Vector2(cx.W - inset, cx.F + inset),
                new Vector2(-cx.W + inset, cx.Bk - inset), new Vector2(cx.W - inset, cx.Bk - inset),
            })
            {
                if (TryPlace(cx, root, "Out:WatchPost", "CornerTower", corner, 0f, 0.8f, 0f, merge, casters, extras))
                {
                    towers++;
                }
            }

            placed.Add(towers + " corner towers");

            // Facilities: flank pieces beside the HQ (top corners) when the strip is wide enough, the rest in the back
            // half on their side of the main avenue. A piece that does not fit is tried once more at 85 %.
            // Quadrants as in the plan: Defense top left, Research top right (beside / ahead of the HQ), Hangar bottom
            // left, Energy bottom right (behind the HQ, either side of the main avenue).
            float depth = cx.Bk - cx.F;
            var topAnchor = new Vector2(Mathf.Max(cx.Deck + 0.5f + Mathf.Max(cx.W - cx.Deck - 0.5f, 0.5f) * 0.5f, cx.W * 0.55f), Mathf.Min(cx.F + depth * 0.25f, 0.5f));
            var bottomAnchor = new Vector2(cx.W * 0.55f, Mathf.Max(cx.Bk - depth * 0.25f, cx.Deck + 1.5f));
            var byFacility = new Dictionary<Facility, List<string>>();
            foreach (PieceSpec spec in ComplexPieces)
            {
                int sideSign = spec.Facility == Facility.Defense || spec.Facility == Facility.Hangar ? -1 : 1;
                float facing = sideSign < 0 ? 90f : -90f; // towards the main avenue
                bool top = spec.Facility == Facility.Defense || spec.Facility == Facility.Research;
                var anchors = new List<Vector2>();
                if (top) anchors.Add(new Vector2(sideSign * topAnchor.x, topAnchor.y));
                anchors.Add(new Vector2(sideSign * bottomAnchor.x, bottomAnchor.y));
                bool done = false;
                foreach (float scale in new[] { 1f, 0.85f })
                {
                    float radius = spec.Radius * cx.Scale / 0.9f * scale;
                    foreach (Vector2 anchor in anchors)
                    {
                        if (TryPlace(cx, root, spec.Prefab, spec.Label.Replace(' ', '_'), anchor, facing, radius, 7f, merge, casters, extras, sideSign, scale))
                        {
                            done = true;
                            break;
                        }
                    }

                    if (done) break;
                }

                if (done)
                {
                    if (!byFacility.TryGetValue(spec.Facility, out List<string> list)) byFacility[spec.Facility] = list = new List<string>();
                    list.Add(spec.Label);
                }
                else
                {
                    skipped.Add(spec.Label);
                }
            }

            // Crew before the dressing (people get their spots first), then the dressing.
            int crew = PlaceComplexCrew(cx, root, extras);
            int dressing = PlaceComplexDressing(cx, root, layout, merge, casters, extras);

            // Fence along the outline: open at the HQ facade / enemy entry and at the gate.
            // HQ at the front edge: its facade stays open (the deck is the front there). Otherwise the fence is closed
            // except where the enemy road comes in (no fence on the road band) and at the gate.
            bool hqAtFront = cx.F > -(cx.Deck + 1.3f);
            var fencePlan = new OutpostPlan
            {
                FenceGaps = hqAtFront ? new[] { new Rect(-cx.Deck - 0.7f, cx.F - 1f, 2f * cx.Deck + 1.4f, cx.Deck + 1.7f - cx.F) } : new Rect[0],
                PadGapRadius = 0f,
                GateAt = gate,
            };
            int posts = BuildPerimeterFence(fit, compound, fencePlan, merge, temporary, out int segments);

            string facilities = string.Join("; ", new[] { Facility.Defense, Facility.Research, Facility.Hangar, Facility.Energy }
                .Select(f => f + ": " + (byFacility.TryGetValue(f, out List<string> l) ? string.Join(", ", l) : "-")));
            return $"square complex {2f * cx.W:0.0} x {cx.Bk - cx.F:0.0} m ({fitNote}), floor {compound.Cells.Count * GridCell * GridCell:0} m2, " +
                $"fence {segments} segments / {posts} posts, {string.Join(", ", placed)}; {facilities}; {dressing} dressing, {crew} crew" +
                (skipped.Count > 0 ? "; no room: " + string.Join(", ", skipped) : "");
        }

        // ------------------------------------------------------------------ fit

        private static void ClassifyGrid(ComplexContext cx)
        {
            FitContext fit = cx.Fit;
            int nl = Mathf.RoundToInt(2f * GridLat / GridCell), na = Mathf.RoundToInt((GridAlongMax - GridAlongMin) / GridCell);
            cx.Hard = new bool[nl, na];
            cx.Entry = new bool[nl, na];
            cx.Why = new string[nl, na];
            cx.Street = new bool[nl, na];
            MarkStreets(cx, nl, na);
            Vector2 CellWorld(int i, int j) => fit.WorldMetres(new Vector2(-GridLat + (i + 0.5f) * GridCell, GridAlongMin + (j + 0.5f) * GridCell));

            // Scenery rectangles, rasterised through the frame.
            for (int o = 0; o < fit.Obstacles.Count; o++)
            {
                Rect r = fit.Obstacles[o];
                Vector2[] corners = { new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMax) };
                Vector2[] f = corners.Select(fit.FrameMetres).ToArray();
                int i0 = Mathf.Max(0, cx.I(f.Min(p => p.x) - 0.3f)), i1 = Mathf.Min(nl - 1, cx.I(f.Max(p => p.x) + 0.3f));
                int j0 = Mathf.Max(0, cx.J(f.Min(p => p.y) - 0.3f)), j1 = Mathf.Min(na - 1, cx.J(f.Max(p => p.y) + 0.3f));
                for (int i = i0; i <= i1; i++)
                {
                    for (int j = j0; j <= j1; j++)
                    {
                        if (!cx.Hard[i, j] && CircleHitsRect(CellWorld(i, j), 0.2f, r))
                        {
                            cx.Hard[i, j] = true;
                            cx.Why[i, j] = fit.ObstacleNames[o];
                        }
                    }
                }
            }

            for (int i = 0; i < nl; i++)
            {
                for (int j = 0; j < na; j++)
                {
                    if (cx.Hard[i, j]) continue;
                    Vector2 w = CellWorld(i, j);
                    float along = GridAlongMin + (j + 0.5f) * GridCell;
                    if (fit.Paths.Any(line => DistanceToPolyline(w, line) < ComplexRoadHalf + 0.25f))
                    {
                        if (along < -0.5f) cx.Entry[i, j] = true;
                        else
                        {
                            cx.Hard[i, j] = true;
                            cx.Why[i, j] = "enemy road";
                        }

                        continue;
                    }

                    if (VehicleLaneHit(fit, w, 0.3f))
                    {
                        cx.Hard[i, j] = true;
                        cx.Why[i, j] = "vehicle lane";
                    }
                    else if (GroundRange(w, 0.01f, out float low, out _) && Mathf.Abs(low - fit.Hq.position.y) > 0.9f)
                    {
                        cx.Hard[i, j] = true;
                        cx.Why[i, j] = "slope";
                    }
                    else if (cx.Street[i, j])
                    {
                        cx.Hard[i, j] = true;
                        cx.Why[i, j] = "street";
                    }
                }
            }
        }

        private static readonly string[] StreetWords = { "road", "street", "asphalt", "highway", "crosswalk", "avenue" };

        /// <summary>Flat street meshes (city roads, crossings) around the HQ, rasterised into the frame grid by their
        /// triangles. The enemy road is classified by its own band (entry in front of the HQ), so a cell on it never
        /// counts as street.</summary>
        private static void MarkStreets(ComplexContext cx, int nl, int na)
        {
            FitContext fit = cx.Fit;
            Scene scene = fit.Hq.gameObject.scene;
            Vector2 c0 = XZ(fit.Hq.position);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(false))
                {
                    var mr = mf.GetComponent<MeshRenderer>();
                    if (mr == null || !mr.enabled || mf.sharedMesh == null || !mf.sharedMesh.isReadable || mf.transform.IsChildOf(fit.Hq)) continue;
                    Bounds b = mr.bounds;
                    if (b.size.y > 0.6f || (new Vector2(b.center.x, b.center.z) - c0).magnitude > 60f + b.extents.magnitude) continue;
                    string key = (mf.name + " " + (mf.transform.parent != null ? mf.transform.parent.name : "") + " " +
                        (mr.sharedMaterial != null ? mr.sharedMaterial.name : "")).ToLowerInvariant();
                    if (!StreetWords.Any(w => key.Contains(w)) || key.Contains("zombie") || key.Contains("enemy") || key.Contains("dirt")) continue;
                    Vector3[] v = mf.sharedMesh.vertices;
                    int[] t = mf.sharedMesh.triangles;
                    Matrix4x4 m = mf.transform.localToWorldMatrix;
                    var f = new Vector2[v.Length];
                    for (int k = 0; k < v.Length; k++) f[k] = fit.FrameMetres(XZ(m.MultiplyPoint3x4(v[k])));
                    for (int k = 0; k < t.Length; k += 3)
                    {
                        Vector2 a = f[t[k]], bb = f[t[k + 1]], c = f[t[k + 2]];
                        int i0 = Mathf.Max(0, cx.I(Mathf.Min(a.x, bb.x, c.x))), i1 = Mathf.Min(nl - 1, cx.I(Mathf.Max(a.x, bb.x, c.x)));
                        int j0 = Mathf.Max(0, cx.J(Mathf.Min(a.y, bb.y, c.y))), j1 = Mathf.Min(na - 1, cx.J(Mathf.Max(a.y, bb.y, c.y)));
                        for (int i = i0; i <= i1; i++)
                        {
                            for (int j = j0; j <= j1; j++)
                            {
                                if (cx.Street[i, j]) continue;
                                var p = new Vector2(-GridLat + (i + 0.5f) * GridCell, GridAlongMin + (j + 0.5f) * GridCell);
                                if (PointInTriangle(p, a, bb, c)) cx.Street[i, j] = true;
                            }
                        }
                    }
                }
            }
        }

        private static bool PointInTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float Cross(Vector2 o, Vector2 u, Vector2 w) => (w.x - u.x) * (o.y - u.y) - (w.y - u.y) * (o.x - u.x);
            float d1 = Cross(p, a, b), d2 = Cross(p, b, c), d3 = Cross(p, c, a);
            return !((d1 < 0 || d2 < 0 || d3 < 0) && (d1 > 0 || d2 > 0 || d3 > 0));
        }

        private static bool FitRectangle(ComplexContext cx, ComplexConfig config, out string note)
        {
            int nl = cx.Hard.GetLength(0), na = cx.Hard.GetLength(1);
            var sum = new int[nl + 1, na + 1];
            for (int i = 0; i < nl; i++)
            {
                for (int j = 0; j < na; j++)
                {
                    sum[i + 1, j + 1] = sum[i, j + 1] + sum[i + 1, j] - sum[i, j] + (cx.Hard[i, j] ? 1 : 0);
                }
            }

            int HardIn(int i0, int i1, int j0, int j1) => sum[i1, j1] - sum[i0, j1] - sum[i1, j0] + sum[i0, j0]; // [i0,i1) x [j0,j1)
            var esum = new int[nl + 1, na + 1];
            for (int i = 0; i < nl; i++)
            {
                for (int j = 0; j < na; j++)
                {
                    esum[i + 1, j + 1] = esum[i, j + 1] + esum[i + 1, j] - esum[i, j] + (cx.Entry[i, j] ? 1 : 0);
                }
            }

            int EntryIn(int i0, int i1, int j0, int j1) => esum[i1, j1] - esum[i0, j1] - esum[i1, j0] + esum[i0, j0];

            // The front edge may sit just ahead of the deck or further forward (the HQ then nearer the middle); the
            // enemy road comes in through the front as an open "entry" lane (at most 35 % of the compound).
            float deckFront = -Mathf.Ceil((cx.Deck + 0.35f) / GridCell) * GridCell;
            float minHalf = Mathf.Ceil((cx.Deck + 1.2f) / GridCell) * GridCell;
            float maxHalf = Mathf.Min(GridLat - 0.5f, config.MaxSide * 0.5f);
            float bestSide = -1f, bestArea = 0f, bestCentre = float.MaxValue;
            float bestW = 0f, bestBk = 0f, bestF = deckFront;
            for (float front = deckFront; front >= Mathf.Max(GridAlongMin + 0.5f, deckFront - 9f) - 0.01f; front -= GridCell)
            {
                for (float w = maxHalf; w >= minHalf - 0.01f; w -= GridCell)
                {
                    float minDepth = Mathf.Max(2f * w / config.MaxAspect, cx.Deck + 1.2f - front);
                    float maxDepth = Mathf.Min(2f * w * config.MaxAspect, config.MaxSide, GridAlongMax - front - 0.5f);
                    for (float depth = Mathf.Ceil(minDepth / GridCell) * GridCell; depth <= maxDepth + 0.01f; depth += GridCell)
                    {
                        float back = front + depth;
                        if (!float.IsNaN(cx.PadAlong) && back > cx.PadAlong - cx.PadRadius && back < cx.PadAlong + cx.PadRadius + 0.1f)
                        {
                            continue; // the back fence would cross the landing pad
                        }

                        int i0 = cx.I(-w + 0.01f), i1 = cx.I(w - 0.01f) + 1, j0 = cx.J(front + 0.01f), j1 = cx.J(back - 0.01f) + 1;
                        if (HardIn(i0, i1, j0, j1) > 0) continue;
                        if (EntryIn(i0, i1, j0, j1) > 0.12f * (i1 - i0) * (j1 - j0)) continue; // keep the front edge clean
                        float sideLen = Mathf.Min(2f * w, depth), area = 2f * w * depth, centre = Mathf.Abs(front + back);
                        bool better = sideLen > bestSide + 0.01f
                            || (Mathf.Abs(sideLen - bestSide) < 0.01f && (centre < bestCentre - 0.4f || (Mathf.Abs(centre - bestCentre) <= 0.4f && area > bestArea)));
                        if (better)
                        {
                            bestSide = sideLen;
                            bestArea = area;
                            bestCentre = centre;
                            bestW = w;
                            bestBk = back;
                            bestF = front;
                        }
                    }
                }
            }

            // What limits it: hard cells in the next size up (or in a pad-including rectangle when nothing fits).
            float probeW = bestSide < 0f ? minHalf + 3f : Mathf.Min(maxHalf, bestW + 1f);
            float probeF = bestSide < 0f ? deckFront - 6f : bestF - 1f;
            float probeBk = bestSide < 0f
                ? (float.IsNaN(cx.PadAlong) ? deckFront + 16f : cx.PadAlong + cx.PadRadius + 0.6f)
                : Mathf.Min(GridAlongMax - 0.5f, bestBk + 1.5f);
            var why = new Dictionary<string, int>();
            for (int i = cx.I(-probeW + 0.01f); i <= cx.I(probeW - 0.01f); i++)
            {
                for (int j = cx.J(probeF + 0.01f); j <= cx.J(probeBk - 0.01f); j++)
                {
                    if (i < 0 || j < 0 || i >= nl || j >= na || !cx.Hard[i, j]) continue;
                    string k = cx.Why[i, j] ?? "?";
                    why[k] = why.TryGetValue(k, out int n) ? n + 1 : 1;
                }
            }

            string limits = string.Join(", ", why.OrderByDescending(kv => kv.Value).Take(6).Select(kv => kv.Key + " x" + kv.Value));
            if (bestSide < 0f)
            {
                note = $"no {2f * minHalf:0} m rectangle clear; blockers: {limits}";
                return false;
            }

            cx.W = bestW;
            cx.F = bestF;
            cx.Bk = bestBk;
            cx.PadInside = !float.IsNaN(cx.PadAlong) && cx.PadAlong + cx.PadRadius <= bestBk;
            note = $"largest clear near-square; landing pad {(cx.PadInside ? "inside" : "outside the gate")}; limited by {limits}";
            return true;
        }

        // ------------------------------------------------------------------ placement

        /// <summary>A disc (frame metres) is free: inside the compound (0.35 m off the fence), off the deck, the pad +
        /// walkway, the avenues, build nodes, the enemy entry and other pieces.</summary>
        private static bool CellsBlocked(ComplexContext cx, Vector2 at, float radius, bool allowRoad = false)
        {
            FitContext fit = cx.Fit;
            if (at.x - radius < -cx.W + 0.3f || at.x + radius > cx.W - 0.3f || at.y - radius < cx.F + 0.3f || at.y + radius > cx.Bk - 0.3f) return true;
            if (at.magnitude < cx.Deck + radius + 0.25f) return true;
            if (cx.PadInside && (at - new Vector2(0f, cx.PadAlong)).magnitude < cx.PadRadius + radius + 0.1f) return true;
            if (Mathf.Abs(at.x) < 1.3f + radius && at.y > 0f && at.y < (cx.PadInside ? cx.PadAlong : cx.Bk) && !allowRoad) return true; // walkway / avenue axis
            Vector2 w = fit.WorldMetres(at);
            if (fit.Nodes.Any(n => n != null && Vector2.Distance(w, XZ(n.BuildPoint.position)) < radius + 2.05f)) return true;
            if (fit.Placed.Any(p => Vector2.Distance(w, p.Center) < radius + p.Radius + 0.12f)) return true;
            int r = Mathf.CeilToInt(radius / GridCell);
            Vector2Int c = ComplexContext.Cell(at);
            for (int dx = -r; dx <= r; dx++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    var k = new Vector2Int(c.x + dx, c.y + dy);
                    Vector2 cellCentre = new Vector2((k.x + 0.5f) * GridCell, (k.y + 0.5f) * GridCell);
                    if ((cellCentre - at).magnitude > radius + 0.2f) continue;
                    if (!cx.Compound.Cells.Contains(k)) return true;           // entry / outside
                    if (!allowRoad && cx.Road.Contains(k)) return true;        // avenue
                }
            }

            return false;
        }

        /// <summary>Places a prefab at the free spot nearest to the anchor (0.5 m grid, up to searchRadius away).</summary>
        private static bool TryPlace(ComplexContext cx, Transform root, string prefabKey, string name, Vector2 anchor, float facing, float radius,
            float searchRadius, List<MeshFilter> merge, List<MeshFilter> casters, List<GameObject> extras, int sideSign = 0, float pieceScale = 1f)
        {
            string[] parts = prefabKey.Split(':');
            string path = parts[0] == "Mod" ? BaseHeadquartersBuilder.ModulePrefabPath(parts[1]) : BaseHeadquartersBuilder.OutpostPrefabPath(parts[1]);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) return false;
            var candidates = new List<Vector2> { anchor };
            for (float d = GridCell; d <= searchRadius + 0.01f; d += GridCell)
            {
                int n = Mathf.Max(8, Mathf.RoundToInt(2f * Mathf.PI * d / GridCell));
                for (int k = 0; k < n; k++)
                {
                    float a = k * Mathf.PI * 2f / n;
                    candidates.Add(anchor + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d);
                }
            }

            foreach (Vector2 c in candidates)
            {
                Vector2 snapped = new Vector2(Mathf.Round(c.x * 4f) / 4f, Mathf.Round(c.y * 4f) / 4f);
                if (sideSign != 0 && Mathf.Sign(snapped.x) != sideSign) continue;
                if (CellsBlocked(cx, snapped, radius)) continue;
                float face = searchRadius > 0f ? (snapped.x < 0f ? Mathf.Abs(facing) : -Mathf.Abs(facing)) : facing;
                if (Mathf.Abs(facing) < 0.01f) face = 0f;
                SpawnOutpostPiece(cx.Fit, root, prefab, name, snapped, face, merge, casters, extras, pieceScale);
                cx.Fit.Placed.Add(new Placed { Center = cx.Fit.WorldMetres(snapped), Radius = radius });
                return true;
            }

            return false;
        }

        // ------------------------------------------------------------------ avenues

        /// <summary>Main avenue (gate -> pad / HQ, 2.6 m) and cross avenue behind the HQ: dark lane plates, cyan edge
        /// lines, a dashed gold centre line, running guide lights along the main avenue and a glowing threshold at the
        /// gate. Their cells are reserved so nothing is placed on them.</summary>
        private static void BuildAvenues(ComplexContext cx, List<MeshFilter> merge, List<GameObject> temporary)
        {
            FitContext fit = cx.Fit;
            Material lane = BaseHeadquartersBuilder.Mat("dark"), cyan = BaseHeadquartersBuilder.Mat("cyan"), gold = BaseHeadquartersBuilder.Mat("gold"),
                lights = BaseHeadquartersBuilder.Mat("padRing");
            var pm = new ProcMesh();
            float lift = FloorLift + 0.012f;

            void Strip(Material m, Vector2 a, Vector2 b, float halfWidth, float y, bool reserve)
            {
                Vector2 d = (b - a).normalized, n = new Vector2(-d.y, d.x) * halfWidth;
                Vector3 P(Vector2 f) => Ground(fit.WorldMetres(f), y);
                float length = Vector2.Distance(a, b);
                pm.WorldQuad(m, P(a - n), P(b - n), P(b + n), P(a + n), Vector3.up, p =>
                {
                    Vector2 f = fit.FrameMetres(new Vector2(p.x, p.z));
                    return new Vector2(Vector2.Dot(f - a, d) * 2f, Vector2.Dot(f - (a - n), n.normalized) / (2f * halfWidth));
                });
                if (!reserve) return;
                for (float t = 0f; t <= length; t += GridCell * 0.5f)
                {
                    Vector2 c = a + d * t;
                    for (float s = -halfWidth; s <= halfWidth; s += GridCell * 0.5f)
                    {
                        cx.Road.Add(ComplexContext.Cell(c + n.normalized * s));
                    }
                }
            }

            void Lane(Vector2 a, Vector2 b, float halfWidth, bool guideLights)
            {
                if (Vector2.Distance(a, b) < 0.6f) return;
                Strip(lane, a, b, halfWidth, lift, true);
                Vector2 d = (b - a).normalized, n = new Vector2(-d.y, d.x);
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector2 o = n * s * (halfWidth - 0.08f);
                    Strip(cyan, a + o, b + o, 0.035f, lift + 0.004f, false);
                }

                float length = Vector2.Distance(a, b);
                for (float t = 0.3f; t + 0.7f <= length; t += 1.4f)
                {
                    Strip(gold, a + d * t, a + d * (t + 0.7f), 0.045f, lift + 0.004f, false);
                }

                if (guideLights)
                {
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Vector2 o = n * s * (halfWidth + 0.18f);
                        Strip(lights, a + o, b + o, 0.05f, lift - 0.004f, false);
                    }
                }
            }

            // Main avenue: gate -> pad rim (pad inside) or -> deck back (pad outside the gate).
            float hqBack = cx.Deck * Mathf.Cos(Mathf.PI / 8f) - 0.1f;
            float mainEnd = cx.PadInside ? cx.PadAlong + cx.PadRadius - 0.2f : hqBack;
            Lane(new Vector2(0f, cx.Bk - 0.05f), new Vector2(0f, mainEnd), 1.3f, true);

            // Cross avenue behind the HQ (between deck and pad when the pad is inside).
            float crossAlong = cx.PadInside ? (cx.Deck + (cx.PadAlong - cx.PadRadius)) * 0.5f : cx.Deck + 1.6f;
            float crossHalf = cx.PadInside ? Mathf.Clamp((cx.PadAlong - cx.PadRadius - cx.Deck) * 0.5f - 0.1f, 0.5f, 1.2f) : 1.2f;
            if (crossAlong + crossHalf < cx.Bk - 1.5f)
            {
                foreach (float s in new[] { -1f, 1f })
                {
                    float inner = Mathf.Max(1.3f, Mathf.Sqrt(Mathf.Max(0f, (cx.Deck + 0.2f) * (cx.Deck + 0.2f) - crossAlong * crossAlong)));
                    if (cx.W - 1.9f > inner + 0.6f)
                    {
                        Lane(new Vector2(s * inner, crossAlong), new Vector2(s * (cx.W - 1.9f), crossAlong), crossHalf, false);
                    }
                }
            }

            // Glowing threshold at the gate.
            Strip(lights, new Vector2(-1.6f, cx.Bk - 0.35f), new Vector2(1.6f, cx.Bk - 0.35f), 0.12f, lift + 0.006f, false);
            if (pm.VertexCount > 0)
            {
                // Only cells inside the compound count as avenue.
                cx.Road.RemoveWhere(k => !cx.Compound.Cells.Contains(k));
                AddWorldTemporary(pm, "Complex_Avenues", merge, temporary);
            }
        }

        // ------------------------------------------------------------------ dressing + crew

        private static int PlaceComplexDressing(ComplexContext cx, Transform root, LevelLayout layout, List<MeshFilter> merge, List<MeshFilter> casters,
            List<GameObject> extras)
        {
            int count = 0;
            float s = cx.Scale / 0.9f;
            // Light poles along the inner fence, every ~6 m (corner towers and pieces already reserve their spots).
            float step = 6f;
            var spots = new List<(Vector2 at, float facing)>();
            for (float lat = -cx.W + 3f; lat <= cx.W - 3f + 0.01f; lat += step)
            {
                spots.Add((new Vector2(lat, cx.Bk - 0.65f), 180f));
                spots.Add((new Vector2(lat, cx.F + 0.65f), 0f));
            }

            for (float along = cx.F + 3f; along <= cx.Bk - 3f + 0.01f; along += step)
            {
                spots.Add((new Vector2(-cx.W + 0.65f, along), 90f));
                spots.Add((new Vector2(cx.W - 0.65f, along), -90f));
            }

            foreach (var (at, facing) in spots)
            {
                if (TryPlace(cx, root, "Out:LightPole", "LightPole", at, facing, 0.3f * s, 0f, merge, casters, extras)) count++;
            }

            // Planters and signs beside the main avenue near the gate, at the cross avenue ends; more for some themes.
            Theme theme = ThemeFor(cx.Fit.Hq.gameObject.scene.name);
            int planters = theme == Theme.Forest || theme == Theme.Coastal ? 4 : 2;
            var planterSpots = new[]
            {
                new Vector2(-2.3f, cx.Bk - 1.4f), new Vector2(2.3f, cx.Bk - 1.4f),
                new Vector2(-cx.W + 1.2f, (cx.F + cx.Bk) * 0.5f), new Vector2(cx.W - 1.2f, (cx.F + cx.Bk) * 0.5f),
            };
            for (int i = 0; i < planterSpots.Length && i < planters; i++)
            {
                if (TryPlace(cx, root, "Out:Planter", "Planter", planterSpots[i], 0f, 0.7f * s, 2.5f, merge, casters, extras)) count++;
            }

            int signs = theme == Theme.NeonCity ? 3 : 1;
            var signSpots = new[] { new Vector2(3.0f, cx.Bk - 2.4f), new Vector2(-3.0f, cx.Bk - 2.4f), new Vector2(0f, cx.F + 1.2f) };
            for (int i = 0; i < signs; i++)
            {
                if (TryPlace(cx, root, "Out:SignBoard", "SignBoard", signSpots[i], 0f, 0.6f * s, 2.5f, merge, casters, extras)) count++;
            }

            return count;
        }

        private static int PlaceComplexCrew(ComplexContext cx, Transform root, List<GameObject> extras)
        {
            FitContext fit = cx.Fit;
            int count = 0;
            bool Free(Vector2 at) => !CellsBlocked(cx, at, 0.35f, allowRoad: true) && !fit.Placed.Any(p => Vector2.Distance(fit.WorldMetres(at), p.Center) < p.Radius + 0.35f);

            void Crew(OutpostCrew c)
            {
                if (!Free(c.At)) return;
                if (c.Shuttle)
                {
                    // The whole walk must be clear (never through a building).
                    float length = Vector2.Distance(c.At, c.To);
                    for (float t = 0.5f; t <= length; t += 0.5f)
                    {
                        if (!Free(Vector2.Lerp(c.At, c.To, t / length))) return;
                    }
                }

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BaseHeadquartersBuilder.OutpostPrefabPath("Crew_" + c.Role));
                if (prefab == null) return;
                GameObject npc = SpawnCrew(fit, root, prefab, c);
                if (npc == null) return;
                count++;
                fit.Placed.Add(new Placed { Center = fit.WorldMetres(c.At), Radius = 0.35f });
                if (c.Shuttle) extras.Add(npc);
            }

            // Gate guards, back-fence patrol.
            Crew(new OutpostCrew("Soldier", -2.45f, cx.Bk - 0.9f, 0f));
            Crew(new OutpostCrew("Soldier", 2.45f, cx.Bk - 0.9f, 0f));
            Crew(new OutpostCrew("Patrol", -cx.W + 2.4f, cx.Bk - 1.0f, 90f, -3.0f, cx.Bk - 1.0f, -90f));

            // One worker by each facility (first piece that has room in front of it, towards the avenue).
            var staffed = new HashSet<string>();
            foreach (Transform piece in root.Cast<Transform>().ToArray())
            {
                string role = piece.name.StartsWith("research_lab") || piece.name.StartsWith("holo_lab") ? "Scientist"
                    : piece.name.StartsWith("hangar") ? "Engineer"
                    : piece.name.StartsWith("supply_depot") || piece.name.StartsWith("reactor") ? "Logistics"
                    : piece.name.StartsWith("armory") || piece.name.StartsWith("radar") ? "Soldier"
                    : null;
                if (role == null || staffed.Contains(role)) continue;
                int before = count;
                Vector2 at = fit.FrameMetres(XZ(piece.position));
                float pieceRadius = fit.Placed.Where(p => Vector2.Distance(p.Center, XZ(piece.position)) < 0.05f).Select(p => p.Radius).DefaultIfEmpty(1.2f).First();
                float toAxis = at.x < 0f ? 1f : -1f;
                // Ring of spots just outside the piece, the one towards the main avenue first.
                for (int k = 0; k < 12 && count == before; k++)
                {
                    float angle = (k % 2 == 0 ? 1 : -1) * ((k + 1) / 2) * 30f * Mathf.Deg2Rad;
                    Vector2 dir = new Vector2(toAxis * Mathf.Cos(angle), Mathf.Sin(angle));
                    Vector2 spot = at + dir * (pieceRadius + 0.55f);
                    Vector2 look = -dir;
                    float facing = Mathf.Atan2(look.x, look.y) * Mathf.Rad2Deg; // frame: 0 = screen down, 90 = screen right
                    if (role == "Engineer")
                    {
                        Vector2 b = spot + new Vector2(0f, 1.6f);
                        Crew(new OutpostCrew(role, spot.x, spot.y, facing, b.x, b.y, facing));
                    }
                    else
                    {
                        Crew(new OutpostCrew(role, spot.x, spot.y, facing));
                    }
                }

                if (count > before) staffed.Add(role);
            }

            return count;
        }
    }
}
