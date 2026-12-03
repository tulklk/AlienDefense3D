using System.Collections.Generic;
using System.Linq;
using AlienDefense.Enemies;
using AlienDefense.Environment;
using AlienDefense.EditorTools.TowerModels;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static AlienDefense.EditorTools.Campaign.CampaignAssets;

namespace AlienDefense.EditorTools.Campaign
{
    /// <summary>Level 04 - NEON QUARANTINE. Layout v5 "The Living City" (2026-11-10, user: city redesign with real
    /// districts). The town is planned in districts separated by streets - the zombie streets are the arterial roads,
    /// quiet district streets (no traffic) close the blocks so every zombie corner is a real junction:
    /// <list type="bullet">
    /// <item>top-left City Hospital, top-centre Quarantine Checkpoint (tents, floodlights), top-right Urban Farm;</item>
    /// <item>left Residential (houses with yards and picket fences, on both sides of the streets), centre Necro Signal
    /// Plaza (the UFO Advertising Signal Tower), right Commercial (Market Street with brand shops + the market square
    /// with the supermarket and stalls);</item>
    /// <item>bottom-left Central Park (pond + bridge, gazebo, paths, statue), bottom-right Playground (slides, swings,
    /// carousel, ice cream), a tree-lined avenue from the plaza toward the base.</item>
    /// </list>
    /// Left zombie street (200 m): wraps the residential block, then loops round a park block. Right zombie street
    /// (188 m, a different shape): along the farm, down Market Street, round the market square and the playground.
    /// The streets never meet before the base and never touch the ring road (traffic, AmbientTrafficLoop).
    /// Placement is district by district (rows, facing the street, intentional open space); no global random scatter.</summary>
    public sealed class Level04Recipe : CampaignLevelRecipe
    {
        public override int Level => 4;
        public override string DisplayName => "Neon Quarantine";

        // ------------------------------------------------------------------ layout v6: "Etoile" (2026-11-10)
        // The town centre is a roundabout (the circus) round the UFO Advertising Signal Tower. Two diagonal boulevards
        // run from the spawns into it like the spokes of a star; each horde takes its own half of the circus (left /
        // right), leaves on a second diagonal and winds through its own districts (park / playground) to the base.
        // The top and bottom quarters of the circus and the straight avenues (north, south, west, east) are quiet
        // district streets, so the town reads as a real street plan. Bigger map than v5: longer streets, 22 nodes.

        private static readonly Vector2 Circus = new Vector2(-12f, 0f);
        private const float CircusRadius = 20f, CircusFillet = 7f, CornerRadius = 5f;
        private static readonly Vector2 Landmark = Circus;
        private static readonly Vector2 BasePoint = new Vector2(64f, 0f);

        // Ring road (traffic only) round the WHOLE town so the cars never cross a zombie street.
        private const float RingMinX = -80f, RingMaxX = 84f, RingHalfZ = 78f, RingCorner = 10f, RingHalfWidth = 3.2f;

        private static Vector2 Dir(float degrees) => new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));

        private static Vector2 OnCircus(float degrees) => Circus + Dir(degrees) * CircusRadius;

        /// <summary>A horde's pass through the circus: comes in along the radial at a0, turns onto the circle with a
        /// real fillet (S-bend like entering a roundabout), follows the circle to a1 and leaves along the radial at a1.
        /// Returns dense points from the entry radial's tangent point to the exit radial's tangent point.</summary>
        private static List<Vector2> CircusPass(float a0, float a1)
        {
            float sign = Mathf.Sign(a1 - a0);
            float R = CircusRadius, rf = CircusFillet;
            float delta = Mathf.Asin(rf / (R + rf)) * Mathf.Rad2Deg;
            float along = (R + rf) * Mathf.Cos(delta * Mathf.Deg2Rad);
            var points = new List<Vector2>();

            Vector2 entryCentre = Circus + Dir(a0 + sign * delta) * (R + rf);
            FilletArc(points, entryCentre, Circus + Dir(a0) * along, Circus + Dir(a0 + sign * delta) * R);
            float start = a0 + sign * delta, end = a1 - sign * delta;
            int steps = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(end - start) / 5f));
            for (int i = 1; i < steps; i++)
            {
                points.Add(OnCircus(Mathf.Lerp(start, end, i / (float)steps)));
            }

            Vector2 exitCentre = Circus + Dir(a1 - sign * delta) * (R + rf);
            FilletArc(points, exitCentre, Circus + Dir(a1 - sign * delta) * R, Circus + Dir(a1) * along);
            return points;
        }

        /// <summary>Appends the short arc round centre from a to b (both on the same circle), 8 steps.</summary>
        private static void FilletArc(List<Vector2> points, Vector2 centre, Vector2 a, Vector2 b)
        {
            float r = Vector2.Distance(centre, a);
            float angleA = Mathf.Atan2(a.y - centre.y, a.x - centre.x), angleB = Mathf.Atan2(b.y - centre.y, b.x - centre.x);
            float sweep = Mathf.DeltaAngle(angleA * Mathf.Rad2Deg, angleB * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            for (int i = 0; i <= 8; i++)
            {
                float t = angleA + sweep * i / 8f;
                points.Add(centre + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * r);
            }
        }

        /// <summary>Left horde: NW boulevard into the circus, west half of the circus, out on the SW boulevard, round
        /// the park (a hook), into the base from the lower left.</summary>
        private static List<Vector2> LeftCorners()
        {
            var p = new List<Vector2> { Circus + Dir(225f) * 79f };
            p.AddRange(CircusPass(225f, 315f));
            p.Add(Circus + Dir(315f) * 42f);
            p.Add(new Vector2(17.7f, -58f));
            p.Add(new Vector2(44f, -58f));
            p.Add(new Vector2(44f, -24f));
            p.Add(BasePoint);
            return p;
        }

        /// <summary>Right horde: NE boulevard, east half of the circus, out on the SE boulevard, round the playground
        /// (a U), into the base from the lower right. Not a mirror of the left one after the circus.</summary>
        private static List<Vector2> RightCorners()
        {
            var p = new List<Vector2> { Circus + Dir(135f) * 79f };
            p.AddRange(CircusPass(135f, 45f));
            p.Add(Circus + Dir(45f) * 36f);
            p.Add(new Vector2(13.5f, 60f));
            p.Add(new Vector2(40f, 60f));
            p.Add(new Vector2(40f, 32f));
            p.Add(new Vector2(52f, 32f));
            p.Add(BasePoint);
            return p;
        }

        /// <summary>Centre horde (three-lane update, 2026-11-11): bursts out of the Necro Signal Plaza on the circus's
        /// east side and marches straight down Signal Avenue into the base. Short and direct, so its lane opens later
        /// and spawns sparser (see ConfigureData).</summary>
        private static List<Vector2> CentreCorners()
        {
            return new List<Vector2> { OnCircus(0f), new Vector2(52f, 0f), BasePoint };
        }

        /// <summary>Route index 0 = LEFT (screen left, -Z side), 1 = RIGHT (+Z side), 2 = CENTRE (Signal Avenue).
        /// WaveController: Path = 0, Additional Paths = 1, 2; lanes and mini bosses use these indices.</summary>
        public const int LeftRoute = 0, RightRoute = 1, CentreRoute = 2;

        private static Vector2[][] _routes;

        public override Vector2[][] Routes => _routes ??= new[]
        {
            Fillet(LeftCorners(), CornerRadius), Fillet(RightCorners(), CornerRadius), Fillet(CentreCorners(), CornerRadius),
        };
        public override int BossRoute => 0;

        // Minimap: all three lanes use the minimap's own path colour (user request 2026-11-12: the centre lane must
        // look like the side lanes), so MinimapRouteColor is not overridden. Never tint a lane blue - the free
        // BuildNode dots are blue.
        public override Vector2 BaseTarget => BasePoint;
        public override Vector2 PreviewFocus => Circus;

        public override Rect PlayBounds => new Rect(-86f, -84f, 174f, 168f);
        public override Rect TerrainRect => new Rect(-100f, -100f, 200f, 200f);

        /// <summary>Rounds every real corner of a polyline with a fillet whose tangent length is capped at 45% of the
        /// shorter neighbouring segment, so two fillets never overlap and the road never folds back on itself (the v5
        /// glitch at the short legs near the base). Gentle bends (&lt; 12 degrees, e.g. already-dense arcs) are kept
        /// as they are. Output is densified (~2 m) so the builder's spline stays on the lines.</summary>
        internal static Vector2[] Fillet(List<Vector2> corners, float radius)
        {
            var p = new List<Vector2> { corners[0] };
            for (int i = 1; i < corners.Count - 1; i++)
            {
                Vector2 prev = corners[i - 1], c = corners[i], next = corners[i + 1];
                Vector2 a = (c - prev), b = (next - c);
                float la = a.magnitude, lb = b.magnitude;
                if (la < 1e-4f || lb < 1e-4f)
                {
                    continue;
                }

                a /= la;
                b /= lb;
                float turn = Vector2.Angle(a, b);
                if (turn < 12f)
                {
                    p.Add(c);
                    continue;
                }

                float tangent = Mathf.Min(radius * Mathf.Tan(turn * 0.5f * Mathf.Deg2Rad), 0.45f * Mathf.Min(la, lb));
                Vector2 s = c - a * tangent, e = c + b * tangent;
                int steps = Mathf.Max(3, Mathf.CeilToInt(turn / 12f));
                for (int k = 0; k <= steps; k++)
                {
                    float t = k / (float)steps;
                    p.Add((1 - t) * (1 - t) * s + 2 * (1 - t) * t * c + t * t * e); // quadratic Bezier ~ circular fillet
                }
            }

            p.Add(corners[corners.Count - 1]);
            return Dense(p, 2f).ToArray();
        }

        // ------------------------------------------------------------------ BuildNodes (computed from the routes)

        private static Vector2[] _nodes;

        /// <summary>22 nodes (11 per street), chosen from candidates 6.3 m off each street: the inside of bends first
        /// (a tower there covers both legs), then even coverage. Every node keeps 5.6 m from any asphalt, 10 m from
        /// other nodes, and clear of the base and the tower plinth.</summary>
        public override Vector2[] BuildNodes => BuildNodesStatic;

        /// <summary>The two base-defence nodes (three-lane update): just outside the forecourt rim (17 m from the base
        /// centre, rim 13.6 m), mirrored across the centre lane at 7.6 m from it, so even a level-1 tower (range 8 m)
        /// covers the centre lane's last stretch; the left one also reaches the left lane (~6 m). The right lane meets
        /// the base at a wider angle (its end is covered by street nodes 14-15). Appended after the 22 street nodes,
        /// which are computed from the left / right streets only and so never move.</summary>
        public static readonly Vector2 BaseNodeLeft = new Vector2(49f, -7.6f);
        public static readonly Vector2 BaseNodeRight = new Vector2(49f, 7.6f);

        /// <summary>Signal Avenue nodes (user request 2026-11-12): three mirrored pairs along both sides of the centre
        /// lane, 6.6 m from its centre line (3.6 m off the asphalt edge), so a level-1 tower (range 8 m) covers the
        /// lane. 11 m apart along the avenue; each keeps >= 10 m from every other node and >= 14 m from the side lanes.
        /// Order: Left 1, Right 1, Left 2, ... (left = -Z = screen left).</summary>
        private static readonly float[] AvenueNodeX = { 15.5f, 26.5f, 37.5f };
        private const float AvenueNodeOffset = 6.6f;

        private static Vector2[] WithBaseNodes(Vector2[] streetNodes)
        {
            var all = new List<Vector2>(streetNodes) { BaseNodeLeft, BaseNodeRight };
            foreach (float x in AvenueNodeX)
            {
                all.Add(new Vector2(x, -AvenueNodeOffset));
                all.Add(new Vector2(x, AvenueNodeOffset));
            }

            return all.ToArray();
        }

        private static int StreetNodeCount => BuildNodesStatic.Length - 2 - AvenueNodeX.Length * 2;
        private static Vector2[] BuildNodesStatic => _nodes ??= WithBaseNodes(ComputeNodes());

        public override string BuildNodeName(int index)
        {
            int streetCount = StreetNodeCount;
            if (index == streetCount)
            {
                return "BuildNode_Base_Left";
            }

            if (index == streetCount + 1)
            {
                return "BuildNode_Base_Right";
            }

            int avenue = index - streetCount - 2;
            if (avenue >= 0 && avenue < AvenueNodeX.Length * 2)
            {
                return "BuildNode_Avenue_" + (avenue % 2 == 0 ? "Left_" : "Right_") + (avenue / 2 + 1);
            }

            return null;
        }

        private static Vector2[] ComputeNodes()
        {
            var routes = new List<List<Vector2>>();
            foreach (Vector2[] r in new[] { Fillet(LeftCorners(), CornerRadius), Fillet(RightCorners(), CornerRadius) })
            {
                routes.Add(Dense(r, 1f));
            }

            var chosen = new List<Vector2>();
            for (int r = 0; r < routes.Count; r++)
            {
                List<Vector2> line = routes[r];
                var candidates = new List<(Vector2 p, float score)>();
                for (int i = 6; i < line.Count - 6; i += 1)
                {
                    Vector2 t = (line[i + 1] - line[i - 1]).normalized, left = new Vector2(-t.y, t.x);
                    foreach (float side in new[] { -1f, 1f })
                    {
                        Vector2 c = line[i] + left * side * 6.3f;
                        if (Vector2.Distance(c, BasePoint) < 15f || Vector2.Distance(c, Circus) < 9f || c.x < -72f || c.x > 76f || Mathf.Abs(c.y) > 70f
                            || InKeepOut(c))
                        {
                            continue;
                        }

                        float asphalt = float.MaxValue;
                        foreach (List<Vector2> other in routes)
                        {
                            asphalt = Mathf.Min(asphalt, PolylineDistance(c, other));
                        }

                        if (asphalt < 5.6f || StreetEdge(c) < 3.4f || RingDistance(c) < RingHalfWidth + 5f)
                        {
                            continue;
                        }

                        int covered = 0;
                        for (int k = 0; k < line.Count; k += 2)
                        {
                            if ((line[k] - c).sqrMagnitude < 64f)
                            {
                                covered++;
                            }
                        }

                        candidates.Add((c, covered));
                    }
                }

                candidates.Sort((x, y) => y.score.CompareTo(x.score));
                int taken = 0;
                foreach (var (p, score) in candidates)
                {
                    if (taken >= 11)
                    {
                        break;
                    }

                    if (chosen.Exists(n => Vector2.Distance(n, p) < 10.5f))
                    {
                        continue;
                    }

                    chosen.Add(p);
                    taken++;
                }
            }

            return chosen.ToArray();
        }

        /// <summary>Planned landmarks that nodes must leave room for: the hospital, the pond, the playground rubber
        /// zones and the farm fields.</summary>
        private static bool InKeepOut(Vector2 p)
        {
            if (p.x > -37f && p.x < -13f && p.y < -51f)
            {
                return true; // City Hospital block
            }

            Vector2 d = p - PondCentre;
            if (d.x * d.x / (9f * 9f) + d.y * d.y / (12f * 12f) < 1f)
            {
                return true;
            }

            foreach (var (centre, half) in RubberZones)
            {
                if (BoxDistance(p, centre, half, 2f) < 2.5f)
                {
                    return true;
                }
            }

            foreach (var (centre, half) in Fields)
            {
                if (BoxDistance(p, centre, half, 1f) < 2.5f)
                {
                    return true;
                }
            }

            return false;
        }

        // ------------------------------------------------------------------ district streets (no traffic)

        private sealed class Street
        {
            public string Name;
            public Vector2[] Points;
            public float Half;
        }

        private static List<Vector2> CircusArc(float from, float to)
        {
            var points = new List<Vector2>();
            int steps = Mathf.CeilToInt(Mathf.Abs(to - from) / 4f);
            for (int i = 0; i <= steps; i++)
            {
                points.Add(OnCircus(Mathf.Lerp(from, to, i / (float)steps)));
            }

            return points;
        }

        /// <summary>Quiet district streets: the circus's top and bottom quarters, the four avenues and the block
        /// streets. They close the city blocks so every zombie corner is a real junction. No moving traffic.</summary>
        /// <summary>Index of "Signal Avenue" in Streets: the centre zombie lane runs down its middle.</summary>
        private const int SignalAvenueIndex = 3;

        private static readonly Street[] Streets =
        {
            new Street { Name = "Circus North", Points = CircusArc(238f, 122f).ToArray(), Half = 2.2f },
            new Street { Name = "Circus South", Points = CircusArc(302f, 418f).ToArray(), Half = 2.2f },
            new Street { Name = "North Avenue", Points = new[] { OnCircus(180f), new Vector2(RingMinX, 0f) }, Half = 2.6f },
            new Street { Name = "Signal Avenue", Points = new[] { OnCircus(0f), new Vector2(52f, 0f) }, Half = 3.0f },
            new Street { Name = "West Street", Points = new[] { OnCircus(270f), new Vector2(-12f, -RingHalfZ) }, Half = 2.2f },
            new Street { Name = "East Street", Points = new[] { OnCircus(90f), new Vector2(-12f, RingHalfZ) }, Half = 2.2f },
            new Street { Name = "Hospital Road", Points = new[] { new Vector2(-50f, -38f), new Vector2(-50f, -RingHalfZ) }, Half = 2.2f },
            new Street { Name = "Farm Road", Points = new[] { new Vector2(-50f, 38f), new Vector2(-50f, RingHalfZ) }, Half = 2.2f },
            new Street { Name = "Maple Street", Points = new[] { new Vector2(-12f, -44f), new Vector2(17.7f, -44f) }, Half = 2.2f },
            new Street { Name = "Market Lane", Points = new[] { new Vector2(-12f, 40f), new Vector2(13.5f, 40f) }, Half = 2.2f },
        };

        /// <summary>Signed distance to the nearest district-street asphalt edge (negative on the asphalt).</summary>
        private static float StreetEdge(Vector2 p)
        {
            float best = float.MaxValue;
            foreach (Street s in Streets)
            {
                best = Mathf.Min(best, PolylineDistance(p, s.Points) - s.Half);
            }

            return best;
        }

        private static float PolylineDistance(Vector2 p, IList<Vector2> pts)
        {
            float best = float.MaxValue;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector2 a = pts[i], ab = pts[i + 1] - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }

            return best;
        }

        internal static List<Vector2> Dense(IList<Vector2> pts, float step)
        {
            var line = new List<Vector2> { pts[0] };
            for (int i = 1; i < pts.Count; i++)
            {
                int steps = Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(pts[i - 1], pts[i]) / step));
                for (int s = 1; s <= steps; s++)
                {
                    line.Add(Vector2.Lerp(pts[i - 1], pts[i], s / (float)steps));
                }
            }

            return line;
        }

        private static (Vector2 point, Vector2 tangent, Vector2 left) Along(IList<Vector2> line, float s)
        {
            float travelled = 0f;
            for (int i = 0; i < line.Count - 1; i++)
            {
                float len = Vector2.Distance(line[i], line[i + 1]);
                if (travelled + len >= s || i == line.Count - 2)
                {
                    float t = len > 1e-4f ? Mathf.Clamp01((s - travelled) / len) : 0f;
                    Vector2 tangent = (line[i + 1] - line[i]).normalized;
                    return (Vector2.Lerp(line[i], line[i + 1], t), tangent, new Vector2(-tangent.y, tangent.x));
                }

                travelled += len;
            }

            return (line[line.Count - 1], Vector2.right, Vector2.up);
        }

        private static float Length(IList<Vector2> line)
        {
            float length = 0f;
            for (int i = 0; i < line.Count - 1; i++)
            {
                length += Vector2.Distance(line[i], line[i + 1]);
            }

            return length;
        }

        // ------------------------------------------------------------------ districts

        private enum Zone
        {
            Lot,
            Hospital,
            Quarantine,
            Farm,
            Residential,
            Plaza,
            Commercial,
            Park,
            Playground,
            Base,
        }

        /// <summary>District map (world X = down the screen, Z = right). First match wins.
        /// Top: Hospital (left corner) | Quarantine + North Market (between the boulevards) | Urban Farm (right).
        /// Middle: Residential (left) | the circus plaza | Commercial (right). Bottom: Park (left) | Playground (right).</summary>
        private static Zone ZoneAt(Vector2 p)
        {
            float x = p.x, z = p.y;
            if (Vector2.Distance(p, BasePoint) < 14f)
            {
                return Zone.Base;
            }

            if (Vector2.Distance(p, Circus) < 15.5f)
            {
                return Zone.Plaza;
            }

            if (x < -12f)
            {
                if (z < x + 12f)
                {
                    return x > -36f && z < -50f ? Zone.Hospital : Zone.Residential;
                }

                if (z > -x - 12f)
                {
                    return Zone.Farm;
                }

                return x < -52f && z < 0f ? Zone.Quarantine : Zone.Commercial;
            }

            if (z < 0f)
            {
                return x < 17.7f && z < -20f ? Zone.Residential : Zone.Park;
            }

            return x < 13.5f && z > 20f ? Zone.Commercial : Zone.Playground;
        }

        // Park layout: pond (long axis along Z), footpaths, gazebo, statue.
        private static readonly Vector2 PondCentre = new Vector2(64f, -50f);
        private static readonly Vector2[][] ParkPaths =
        {
            new[] { new Vector2(22f, -66f), new Vector2(36f, -68f), new Vector2(50f, -66f), new Vector2(58f, -60f) },
            new[] { new Vector2(64f, -38f), new Vector2(60f, -28f), new Vector2(54f, -20f) },
            new[] { new Vector2(58.5f, -50f), new Vector2(69.5f, -50f) }, // over the bridge
            new[] { new Vector2(24f, -48f), new Vector2(31f, -40f), new Vector2(38f, -33f) }, // park block diagonal walk
        };

        private static float ParkPathDistance(Vector2 p)
        {
            float best = float.MaxValue;
            foreach (Vector2[] path in ParkPaths)
            {
                best = Mathf.Min(best, PolylineDistance(p, path));
            }

            Vector2 d = p - PondCentre;
            float k = Mathf.Sqrt(d.x * d.x / (6.4f * 6.4f) + d.y * d.y / (9.6f * 9.6f));
            best = Mathf.Min(best, Mathf.Abs(k - 1f) * 7.5f);
            return best;
        }

        // Playground rubber zones (rounded rects): centre, half size.
        private static readonly (Vector2 centre, Vector2 half)[] RubberZones =
        {
            (new Vector2(26.5f, 43f), new Vector2(6f, 9f)),
            (new Vector2(62f, 56f), new Vector2(7.5f, 7.5f)),
            (new Vector2(66f, 26f), new Vector2(5f, 5f)),
        };

        // Farm fields (soil): centre, half size.
        private static readonly (Vector2 centre, Vector2 half)[] Fields =
        {
            (new Vector2(-26.3f, 49.5f), new Vector2(6.5f, 11f)),
            (new Vector2(-66.5f, 67.7f), new Vector2(4.8f, 4.2f)),
        };

        private static float BoxDistance(Vector2 p, Vector2 centre, Vector2 half, float round)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x - centre.x), Mathf.Abs(p.y - centre.y)) - half + Vector2.one * round;
            return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - round;
        }

        // ------------------------------------------------------------------ ring road

        private static List<Vector2> _ring;

        /// <summary>Ring road centre line, clockwise seen from above (x right, z up), rounded corners, closed (no repeat).</summary>
        private static List<Vector2> Ring()
        {
            if (_ring != null)
            {
                return _ring;
            }

            var corners = new[] { new Vector2(RingMinX, -RingHalfZ), new Vector2(RingMinX, RingHalfZ), new Vector2(RingMaxX, RingHalfZ), new Vector2(RingMaxX, -RingHalfZ) };
            var line = new List<Vector2>();
            for (int i = 0; i < 4; i++)
            {
                Vector2 prev = corners[(i + 3) % 4], cur = corners[i], next = corners[(i + 1) % 4];
                Vector2 a = (cur - prev).normalized, b = (next - cur).normalized;
                Vector2 start = cur - a * RingCorner, centre = start + b * RingCorner;
                for (int k = 0; k <= 6; k++)
                {
                    float t = k / 6f * Mathf.PI * 0.5f;
                    line.Add(centre - b * RingCorner * Mathf.Cos(t) + a * RingCorner * Mathf.Sin(t));
                }

                Vector2 runEnd = next - b * RingCorner;
                Vector2 runStart = cur + b * RingCorner;
                int steps = Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(runStart, runEnd) / 4f));
                for (int s = 1; s < steps; s++)
                {
                    line.Add(Vector2.Lerp(runStart, runEnd, s / (float)steps));
                }
            }

            _ring = line;
            return line;
        }

        private static float RingDistance(Vector2 p)
        {
            List<Vector2> ring = Ring();
            float best = float.MaxValue;
            for (int i = 0; i < ring.Count; i++)
            {
                Vector2 a = ring[i], ab = ring[(i + 1) % ring.Count] - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }

            return best;
        }

        // ------------------------------------------------------------------ ground

        public override GroundLayer[] Layers => new[]
        {
            // Alien metropolis ground set (2026-11-12): futuristic road alloy, silver urban pavement, energy plaza tiles,
            // dark alloy facility floor, synthetic teal-green grass (cooler than the UFO's green), bio-farm substrate,
            // holo play pads, pale park stone. Same slot order as before (Splat indexes by position).
            new GroundLayer { Name = "TL_L04_RoadAlloy", A = Hex(0x343A52), B = Hex(0x262B3F), Tile = 7f, Pattern = GroundPattern.Asphalt },
            new GroundLayer { Name = "TL_L04_AlienPavement", A = Hex(0xC2CCDD), B = Hex(0xA6B2C8), Tile = 4f, Pattern = GroundPattern.Tiles },
            new GroundLayer { Name = "TL_L04_EnergyTiles", A = Hex(0x6E78A8), B = Hex(0x515C8C), Tile = 5f, Pattern = GroundPattern.Pavers },
            new GroundLayer { Name = "TL_L04_FacilityFloor", A = Hex(0x4C5878), B = Hex(0x3C4660), Tile = 6f, Pattern = GroundPattern.Tiles },
            new GroundLayer { Name = "TL_L04_SynthGrass", A = Hex(0x3F9C7E), B = Hex(0x2F7D66), Tile = 6f, Pattern = GroundPattern.Grass },
            new GroundLayer { Name = "TL_L04_BioSubstrate", A = Hex(0x4E3D63), B = Hex(0x3A2C4E), Tile = 3f, Pattern = GroundPattern.Noise },
            new GroundLayer { Name = "TL_L04_HoloPad", A = Hex(0x2B3C7A), B = Hex(0x1F2C5E), Tile = 2.5f, Pattern = GroundPattern.Tiles },
            new GroundLayer { Name = "TL_L04_ParkStone", A = Hex(0xD9DCE8), B = Hex(0xBFC4D4), Tile = 3f, Pattern = GroundPattern.Pavers },
        };

        public override void Splat(Vector2 p, float roadDistance, float[] w)
        {
            float half = RoadWidth * 0.5f;
            float edge = Mathf.Min(roadDistance - half, Mathf.Min(StreetEdge(p), RingDistance(p) - RingHalfWidth));
            float road = Smooth01(0.15f, -0.15f, edge);
            float sidewalk = (1f - road) * Smooth01(2.75f, 2.45f, edge);
            float rest = Mathf.Max(0f, 1f - road - sidewalk);
            for (int i = 0; i < w.Length; i++)
            {
                w[i] = 0f;
            }

            w[0] = road;
            w[1] = sidewalk;
            if (rest <= 0f)
            {
                return;
            }

            float nodeDistance = float.MaxValue;
            foreach (Vector2 node in BuildNodes)
            {
                nodeDistance = Mathf.Min(nodeDistance, Vector2.Distance(p, node));
            }

            // fine noise warps the NATURAL borders (soil, park paths) so they are organic, not geometric
            float warp = Mathf.PerlinNoise(p.x * 0.45f + 3.7f, p.y * 0.45f + 9.1f) - 0.5f;
            int layer;
            switch (ZoneAt(p))
            {
                case Zone.Hospital:
                    layer = 4; // lawns; the car park is a mesh
                    break;
                case Zone.Quarantine:
                    layer = 3;
                    break;
                case Zone.Farm:
                    layer = 4;
                    foreach (var (centre, h) in Fields)
                    {
                        if (BoxDistance(p, centre, h, 1f) + warp * 0.9f < 0f)
                        {
                            layer = 5;
                        }
                    }

                    break;
                case Zone.Residential:
                    layer = 4; // lawns
                    break;
                case Zone.Plaza:
                    layer = 1; // under the plaza paving mesh
                    break;
                case Zone.Commercial:
                    layer = 7; // light pavers (shops, market hall, mall forecourt)
                    break;
                case Zone.Park:
                    layer = ParkPathDistance(p) + warp * 0.4f < 1.15f ? 7 : 4;
                    break;
                case Zone.Playground:
                    layer = 4; // grass; the rubber pads are meshes
                    if (p.x < 26f && p.y < 22f)
                    {
                        layer = 7; // playground entrance plaza by Signal Avenue
                    }

                    break;
                case Zone.Base:
                    layer = 4; // grass round the forecourt mesh
                    break;
                default:
                    layer = 3;
                    break;
            }

            // grass pads round the BuildNodes keep every node readable (except on the plaza)
            if (nodeDistance < 6.2f && layer != 2 && layer != 6)
            {
                layer = 4;
            }

            w[layer] += rest;
        }

        private static float Smooth01(float zeroAt, float oneAt, float value)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(zeroAt, oneAt, value));
        }

        // ------------------------------------------------------------------ look

        public override LevelSkySetup.Look Look => new LevelSkySetup.Look
        {
            Name = "Sky_Level04_NeonNight",
            Source = "Assets/Fantasy Skybox FREE/Cubemaps/Classic/FS000_Night_02.mat",
            Tint = new Color(0.56f, 0.5f, 0.64f, 0.5f),
            Exposure = 1.3f,
            Rotation = 0f,
            SunColor = new Color(0.95f, 0.9f, 0.92f),
            SunIntensity = 1.18f,
            AmbientSky = new Color(0.55f, 0.62f, 0.82f),
            AmbientEquator = new Color(0.52f, 0.5f, 0.6f),
            AmbientGround = new Color(0.32f, 0.31f, 0.35f),
            ReflectionIntensity = 0.6f,
            FogStart = 80f,
            FogEnd = 260f,
            FogTint = new Color(0.3f, 0.34f, 0.52f),
            FogTintAmount = 0.45f,
        };

        public override void Post(VolumeProfile profile)
        {
            if (profile.TryGet(out Bloom bloom))
            {
                bloom.active = true;
                bloom.threshold.Override(0.95f);
                bloom.intensity.Override(0.85f);
            }

            if (profile.TryGet(out ColorAdjustments color))
            {
                color.active = true;
                color.postExposure.Override(0.12f);
                color.contrast.Override(12f);
                color.saturation.Override(12f);
            }
        }

        // ------------------------------------------------------------------ data (blueprint proposals, unchanged)

        public override void ConfigureData(CampaignData d)
        {
            d.Definition.FindProperty("_enemyHealthMultiplier").floatValue = 1.15f;
            d.Definition.FindProperty("_maxAliveEnemies").intValue = MaxAlive;
            d.Definition.FindProperty("_baseMaxHealth").intValue = 100;

            // The seven Level 04 characters (models in Models/Zombie/Prefabs/Level4) - prefabs, Animators and
            // definitions are (re)built here so a rebuild never loses them.
            Level04EnemySetup.EnsureAll(d.Report);
            EnemyDefinition grunt = Level04EnemySetup.Definition(Level04EnemySetup.Grunt);
            EnemyDefinition runner = Level04EnemySetup.Definition(Level04EnemySetup.Runner);
            EnemyDefinition guard = Level04EnemySetup.Definition(Level04EnemySetup.Guard);
            EnemyDefinition heavy = Level04EnemySetup.Definition(Level04EnemySetup.Heavy);

            SerializedObject inv = d.Invasion;
            inv.FindProperty("_bossCountdown").floatValue = InvasionSeconds;
            inv.FindProperty("_spawnIntervalStart").floatValue = 1.0f;
            inv.FindProperty("_spawnIntervalEnd").floatValue = 0.75f;
            // The regular stream: which types a window may spawn is set per window below; these weights only shape
            // the mix inside a window. Base damage on arrival = each role's own definition value (Normal 1, Runner 1
            // as before in Level 04, Shield 2, Tank 3).
            // Every regular enemy of the game walks Level 04 (user request 2026-11-12): the four Level 04 characters
            // plus the six older types, each joining the role it plays (stats untouched - their own definitions).
            // A role's total weight is the same as when it was one type, so the role mix per window is unchanged;
            // inside a role the Level 04 model is the most common.
            EnemyDefinition normal = ExistingEnemy("Normal");
            EnemyDefinition ghoul = ExistingEnemy("Zombie2");
            EnemyDefinition oldRunner = ExistingEnemy("Runner");
            EnemyDefinition shield = ExistingEnemy("Shield");
            EnemyDefinition tank = ExistingEnemy("Tank");
            EnemyDefinition armored = ExistingEnemy("Armored");
            EnemyDefinition[] G = { grunt, normal, ghoul };       // Grunt role
            EnemyDefinition[] R = { runner, oldRunner };          // Runner role
            EnemyDefinition[] D = { guard, shield };              // Guard role
            EnemyDefinition[] H = { heavy, tank, armored };       // Heavy role (none of them can be beamed)

            SerializedProperty enemies = inv.FindProperty("_enemies");
            var stream = new (EnemyDefinition def, float start, float end, int maxConsecutive, int damage)[]
            {
                (grunt, 20f, 16f, 3, 1), (normal, 15f, 12f, 3, 1), (ghoul, 15f, 12f, 3, 1),
                (runner, 18f, 18f, 4, 1), (oldRunner, 12f, 12f, 4, 1),
                (guard, 15f, 15f, 2, 2), (shield, 10f, 10f, 2, 2),
                (heavy, 8f, 10f, 2, 3), (tank, 4f, 5f, 1, 3), (armored, 3f, 5f, 1, 3),
            };
            enemies.arraySize = stream.Length;
            for (int i = 0; i < stream.Length; i++)
            {
                SetEnemy(enemies.GetArrayElementAtIndex(i), stream[i].def, stream[i].start, stream[i].end, 0f,
                    stream[i].maxConsecutive, stream[i].damage);
            }

            // 15-minute campaign (2026-11-12, user-approved timeline): 12:45 of invasion in ten phases, then the final
            // boss (~2-2.5 min). Each phase is one window per lane with its own types, pace and cap; per-lane caps add
            // up to at most 45 = the level's Max Alive. Quiet phases use low caps + long intervals; a lower cap after a
            // busy phase means the lane waits until enough of its enemies are gone (natural breathing room).
            // LEFT = speed (Runner packs), RIGHT = defence (Guard / Heavy), CENTRE = short direct breach, opens later.
            // While a mini boss is alive the other windows slow down (MiniBossIntervalMultiplier).
            var windows = new List<(string label, int route, float start, float end, int cap, float interval, float miniBoss, EnemyDefinition[] types)>
            {
                ("A City Outbreak L", LeftRoute, 0f, 90f, 8, 6f, 1f, Roles(G)),
                ("A City Outbreak R", RightRoute, 12f, 90f, 7, 7f, 1f, Roles(G)),
                ("B First Rush L", LeftRoute, 90f, 180f, 13, 3f, 1f, Roles(G, R)),
                ("B First Rush R", RightRoute, 90f, 180f, 10, 4f, 1f, Roles(G, D)),
                ("C Quarantine Break L", LeftRoute, 180f, 270f, 12, 3.5f, 1f, Roles(G, R)),
                ("C Quarantine Break R", RightRoute, 180f, 270f, 12, 3.5f, 1f, Roles(G, D)),
                ("C Quarantine Break C", CentreRoute, 195f, 270f, 6, 5f, 1f, Roles(G, D)),
                ("D Mini Boss 1 escort R", RightRoute, 270f, 300f, 8, 2.5f, 1f, Roles(D)),
                ("D Mini Boss 1 L", LeftRoute, 270f, 315f, 8, 5f, 1.5f, Roles(G, R)),
                ("D Mini Boss 1 C", CentreRoute, 270f, 315f, 4, 7f, 1.5f, Roles(G)),
                ("E Recovery L", LeftRoute, 315f, 390f, 5, 8f, 1.5f, Roles(G)),
                ("E Recovery R", RightRoute, 315f, 390f, 5, 8f, 1.5f, Roles(G)),
                ("E Recovery C", CentreRoute, 315f, 390f, 3, 10f, 1.5f, Roles(G)),
                ("F Three-Lane Invasion L", LeftRoute, 390f, 480f, 14, 3f, 2f, Roles(G, R, D)),
                ("F Three-Lane Invasion R", RightRoute, 390f, 480f, 14, 3f, 2f, Roles(G, D, H)),
                ("F Three-Lane Invasion C", CentreRoute, 390f, 480f, 9, 4f, 2f, Roles(G, R)),
                ("G Heavy Assault L", LeftRoute, 480f, 570f, 15, 3f, 1.5f, Roles(G, R, H)),
                ("G Heavy Assault R", RightRoute, 480f, 570f, 15, 3f, 1.5f, Roles(G, D, H)),
                ("G Heavy Assault C", CentreRoute, 480f, 570f, 10, 3.5f, 1.5f, Roles(D, R)),
                ("H Mini Boss 2 escort C", CentreRoute, 570f, 600f, 7, 3f, 1f, Roles(D, H)),
                ("H Mini Boss 2 L", LeftRoute, 570f, 615f, 9, 5f, 1.5f, Roles(G, R)),
                ("H Mini Boss 2 R", RightRoute, 570f, 615f, 9, 5f, 1.5f, Roles(G, D)),
                ("I Tactical Recovery L", LeftRoute, 615f, 690f, 5, 8f, 1.5f, Roles(G)),
                ("I Tactical Recovery R", RightRoute, 615f, 690f, 5, 8f, 1.5f, Roles(G)),
                ("I Tactical Recovery C", CentreRoute, 615f, 690f, 3, 10f, 1.5f, Roles(G)),
                ("J Final Outbreak L", LeftRoute, 690f, 760f, 17, 2.5f, 1f, Roles(G, R, D, H)),
                ("J Final Outbreak R", RightRoute, 690f, 760f, 17, 2.5f, 1f, Roles(G, D, H, R)),
                ("J Final Outbreak C", CentreRoute, 690f, 760f, 11, 3f, 1f, Roles(G, R, D)),
            };

            // Denser waves (user request 2026-11-12, "too few enemies"): every window keeps its place and role in the
            // timeline, but holds DensityCap x as many enemies on its lane and releases its packs DensityPace x as
            // far apart (bigger packs too, see below). Quiet phases stay quiet relative to the busy ones.
            for (int i = 0; i < windows.Count; i++)
            {
                var w = windows[i];
                w.cap = Mathf.RoundToInt(w.cap * DensityCap);
                w.interval *= DensityPace;
                windows[i] = w;
            }

            SerializedProperty lanes = inv.FindProperty("_lanes");
            lanes.arraySize = windows.Count;
            for (int i = 0; i < windows.Count; i++)
            {
                var w = windows[i];
                SetLane(lanes.GetArrayElementAtIndex(i), w.label, w.route, w.start, w.end, w.cap, w.interval, w.types);
                lanes.GetArrayElementAtIndex(i).FindPropertyRelative("MiniBossIntervalMultiplier").floatValue = w.miniBoss;
            }

            inv.FindProperty("_maxAlivePerLane").intValue = Mathf.RoundToInt(17 * DensityCap); // fallback only - every window has its own cap

            // Energy scatter: the SAME amount as before (16 clusters at the start, 20 at most, one top-up every 4 s,
            // 10 x 1 Energy each) - only where it lies changes. 30% of clusters in four zones (along both sides of
            // the centre avenue, beside both base nodes), the rest split road / open ground as before, with road
            // clusters now on all three lanes in proportion to their length.
            SerializedObject scatter = d.EnergyScatter;
            scatter.FindProperty("_useAllEnemyPaths").boolValue = true;
            scatter.FindProperty("_zoneShare").floatValue = 0.3f;
            SerializedProperty zones = scatter.FindProperty("_zones");
            zones.arraySize = 4;
            // A / B hug the avenue kerb (z +-4.1), between the asphalt and the avenue BuildNodes at z +-6.6.
            SetZone(zones.GetArrayElementAtIndex(0), "A Centre Left", new Vector2(15f, -4.1f), new Vector2(44f, -4.1f), 0.5f, 1f);
            SetZone(zones.GetArrayElementAtIndex(1), "B Centre Right", new Vector2(15f, 4.1f), new Vector2(44f, 4.1f), 0.5f, 1f);
            SetZone(zones.GetArrayElementAtIndex(2), "C Base Left", new Vector2(58f, -19.5f), new Vector2(67f, -19.5f), 1.5f, 0.75f);
            SetZone(zones.GetArrayElementAtIndex(3), "D Base Right", new Vector2(64f, 20.5f), new Vector2(72f, 20.5f), 1.5f, 0.75f);
            d.Report.Add("Energy: unchanged totals (" + scatter.FindProperty("_initialClusters").intValue + " clusters at start, "
                + scatter.FindProperty("_maxClusters").intValue + " max, x" + scatter.FindProperty("_clusterSize").intValue
                + " balls); 30% in zones A/B (centre avenue sides) and C/D (beside the base nodes), road share over all 3 lanes.");
            inv.FindProperty("_packSizeMin").intValue = 3;
            inv.FindProperty("_packSizeMax").intValue = 5;
            inv.FindProperty("_packStagger").floatValue = 0.45f;

            // Two mini bosses, their own models. HP follows the project rule (N x Normal, shown as N layers): the
            // first is the old Level 04 mini boss (5 layers), the second clearly tougher (9). Neither can be beamed.
            //  4:30 Quarantine Breacher on the RIGHT street (230 m - long enough to meet most right-hand nodes),
            //       Guard escort window behind it.
            //  9:30 Necro City Breaker down the CENTRE avenue (56 m - short, so it walks slowly: x0.55 speed ~1 m/s,
            //       ~55 s to the base past the six avenue nodes and the two base nodes), Guard / Heavy escort.
            SerializedProperty minis = inv.FindProperty("_miniBosses");
            minis.arraySize = 2;
            SetMini(minis.GetArrayElementAtIndex(0), MiniBoss1Time, Level04EnemySetup.Definition(Level04EnemySetup.MiniBoss1), RightRoute,
                5, Level04EnemySetup.MiniBoss1SpeedMultiplier, 3);
            SetMini(minis.GetArrayElementAtIndex(1), MiniBoss2Time, Level04EnemySetup.Definition(Level04EnemySetup.MiniBoss2), CentreRoute,
                9, Level04EnemySetup.MiniBoss2SpeedMultiplier, 4);

            // Final boss: Signal Stalker, now on its own model. Stats unchanged (the existing Level 04 boss data).
            // It appears in Necro Signal Plaza (the left street's pass round the circus, not the spawn gate), with a
            // Guard / Heavy escort, and summons Necro Grunts (BossBehaviorDefinition_Level04: two phases, phase 2 at
            // half HP - faster, tougher, more minions).
            d.BossDefinition.FindProperty("_id").stringValue = "enemy_boss_level4";
            d.BossDefinition.FindProperty("_displayName").stringValue = "Signal Stalker";
            d.BossDefinition.FindProperty("_prefab").objectReferenceValue = Level04EnemySetup.Prefab(Level04EnemySetup.Boss);
            float plaza = BossPlazaDistance();
            SerializedObject encounter = d.BossEncounter;
            encounter.FindProperty("_bossSlot").FindPropertyRelative("DistanceAlongPath").floatValue = plaza;
            encounter.FindProperty("_bossSlot").FindPropertyRelative("LateralOffset").floatValue = 0f;
            encounter.FindProperty("_bossMinionsEnabled").boolValue = true;
            encounter.FindProperty("_delayAfterNormalWaves").floatValue = 0.75f;
            SerializedProperty escorts = encounter.FindProperty("_escorts");
            escorts.arraySize = 2;
            escorts.GetArrayElementAtIndex(0).FindPropertyRelative("_enemyDefinition").objectReferenceValue = guard;
            escorts.GetArrayElementAtIndex(0).FindPropertyRelative("_count").intValue = 3;
            escorts.GetArrayElementAtIndex(1).FindPropertyRelative("_enemyDefinition").objectReferenceValue = heavy;
            escorts.GetArrayElementAtIndex(1).FindPropertyRelative("_count").intValue = 2;
            var slots = new[] { (-3.5f, -1.6f), (-3.5f, 0f), (-3.5f, 1.6f), (-6f, -1f), (-6f, 1f) };
            SerializedProperty escortSlots = encounter.FindProperty("_escortSlots");
            escortSlots.arraySize = slots.Length;
            for (int i = 0; i < slots.Length; i++)
            {
                escortSlots.GetArrayElementAtIndex(i).FindPropertyRelative("DistanceAlongPath").floatValue = plaza + slots[i].Item1;
                escortSlots.GetArrayElementAtIndex(i).FindPropertyRelative("LateralOffset").floatValue = slots[i].Item2;
            }

            string timeline = string.Join("; ", windows.Select(w => $"{w.label} {w.start:0}-{w.end:0}s cap {w.cap} x{w.interval}"));
            d.Report.Add($"Data: Level_04 HP x1.15, {MaxAlive} alive max (caps x{DensityCap}, intervals x{DensityPace}), invasion {InvasionSeconds:0} s ({InvasionSeconds / 60f:0.00} min) in {windows.Count} lane windows; "
                + $"mini boss 1 at {MiniBoss1Time:0} s (right), mini boss 2 at {MiniBoss2Time:0} s (centre); final boss at the end in the plaza "
                + $"({plaza:F1} m along the left street) with 3 Guards + 2 Heavies, minions on.");
            d.Report.Add("Timeline: " + timeline);
        }

        /// <summary>Combat seconds of regular invasion before the final boss (12:45; the boss fight fills the last ~2-2.5
        /// minutes of the 15-minute target).</summary>
        public const float InvasionSeconds = 765f;

        /// <summary>Wave density (2026-11-12): lane caps x1.5, pack intervals x0.65, packs of 3-5, 65 alive at most
        /// (was 45; Level 03 allows 81).</summary>
        private const float DensityCap = 1.5f;
        private const float DensityPace = 0.65f;
        private const int MaxAlive = 65;
        public const float MiniBoss1Time = 270f;
        public const float MiniBoss2Time = 570f;

        /// <summary>Metres along the left street (the boss route) to its point closest to the Signal Tower - the boss
        /// steps out in Necro Signal Plaza instead of at the far spawn gate.</summary>
        private float BossPlazaDistance()
        {
            List<Vector2> line = Dense(Routes[LeftRoute], 0.5f);
            float travelled = 0f, best = float.MaxValue, at = 0f;
            for (int i = 0; i < line.Count; i++)
            {
                if (i > 0)
                {
                    travelled += Vector2.Distance(line[i - 1], line[i]);
                }

                float d = Vector2.Distance(line[i], Circus);
                if (d < best)
                {
                    best = d;
                    at = travelled;
                }
            }

            return at;
        }

        /// <summary>One of the game's existing regular enemies (Data/Enemies/EnemyDefinition_Enemy_&lt;key&gt;).</summary>
        private static EnemyDefinition ExistingEnemy(string key)
        {
            string path = $"Assets/_Game/Data/Enemies/EnemyDefinition_Enemy_{key}.asset";
            EnemyDefinition definition = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(path);
            if (definition == null)
            {
                Debug.LogError("[Level04Recipe] Missing enemy definition " + path);
            }

            return definition;
        }

        /// <summary>The enemy types of the given roles, in order (a lane window's allowed list).</summary>
        private static EnemyDefinition[] Roles(params EnemyDefinition[][] roles)
        {
            return roles.SelectMany(r => r).Where(e => e != null).ToArray();
        }

        private static void SetEnemy(SerializedProperty e, Object enemy, float start, float end, float unlock, int maxConsecutive, int damage)
        {
            e.FindPropertyRelative("Enemy").objectReferenceValue = enemy;
            e.FindPropertyRelative("StartWeight").floatValue = start;
            e.FindPropertyRelative("EndWeight").floatValue = end;
            e.FindPropertyRelative("UnlockTime").floatValue = unlock;
            e.FindPropertyRelative("MaxConsecutive").intValue = maxConsecutive;
            e.FindPropertyRelative("BaseDamage").intValue = damage;
        }

        private static void SetLane(SerializedProperty lane, string label, int path, float start, float end, int maxAlive,
            float intervalMultiplier, params Object[] enemies)
        {
            lane.FindPropertyRelative("Label").stringValue = label;
            lane.FindPropertyRelative("PathIndex").intValue = path;
            lane.FindPropertyRelative("StartTime").floatValue = start;
            lane.FindPropertyRelative("EndTime").floatValue = end;
            lane.FindPropertyRelative("MaxAlive").intValue = maxAlive;
            lane.FindPropertyRelative("IntervalMultiplier").floatValue = intervalMultiplier;
            SerializedProperty list = lane.FindPropertyRelative("Enemies");
            list.arraySize = enemies.Length;
            for (int i = 0; i < enemies.Length; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = enemies[i];
            }
        }

        private static void SetZone(SerializedProperty zone, string label, Vector2 from, Vector2 to, float spread, float weight)
        {
            zone.FindPropertyRelative("Label").stringValue = label;
            zone.FindPropertyRelative("From").vector2Value = from;
            zone.FindPropertyRelative("To").vector2Value = to;
            zone.FindPropertyRelative("Spread").floatValue = spread;
            zone.FindPropertyRelative("Weight").floatValue = weight;
        }

        /// <summary>A mini boss on its own (already full-size) model: base definition = Normal stats, so HP = layers x
        /// Normal.</summary>
        private static void SetMini(SerializedProperty m, float time, Object enemy, int path, int layers, float speed, int damage)
        {
            m.FindPropertyRelative("Time").floatValue = time;
            m.FindPropertyRelative("Enemy").objectReferenceValue = enemy;
            m.FindPropertyRelative("Scale").floatValue = 1f;
            m.FindPropertyRelative("HealthMultiplier").floatValue = layers;
            m.FindPropertyRelative("SpeedMultiplier").floatValue = speed;
            m.FindPropertyRelative("BaseDamage").intValue = damage;
            m.FindPropertyRelative("PathIndex").intValue = path;
            m.FindPropertyRelative("Count").intValue = 1;
            m.FindPropertyRelative("Spacing").floatValue = 2f;
            m.FindPropertyRelative("HealthLayers").intValue = layers;
        }

        // ------------------------------------------------------------------ dressing

        private UrbanKit.Result _kit;

        /// <summary>The alien metropolis kit (2026-11-12 visual overhaul): every building, vehicle, plant and most props
        /// come from here; UrbanKit keeps the signal tower, the spawn gate, the pond and a few absorbable street props.</summary>
        private AlienKit.Result _alien;

        private readonly Dictionary<string, int> _cycle = new Dictionary<string, int>();
        private readonly Dictionary<string, int> _districtCounts = new Dictionary<string, int>();
        private List<List<Vector2>> _streetLines;

        public override void Dress(CampaignContext ctx)
        {
            _ring = null;
            _cycle.Clear();
            _districtCounts.Clear();
            _warnings.Clear();
            _backyards.Clear();
            _houseCount = 0;
            _kit = UrbanKit.Build(Seed);
            _alien = AlienKit.Build(Seed);
            ctx.Report.Add("Alien kit: " + _alien.Models.Count + " district models, " + _alien.Houses.Count + " house types, " + _alien.Shops.Count
                + " shop types, " + _alien.Skyline.Count + " skyline towers, " + _alien.Vehicles.Count + " hover vehicles, " + _alien.Props.Count
                + " absorbable prop types, " + (_alien.Triangles / 1000f).ToString("F0") + "k triangles across all kit models.");
            _streetLines = new List<List<Vector2>>();
            foreach (Street s in Streets)
            {
                _streetLines.Add(Dense(s.Points, 1f));
            }

            ctx.Report.Add("Urban kit: " + (_kit.Shops.Count + _kit.Houses.Count + _kit.Apartments.Count + _kit.Special.Count) + " town buildings + "
                + _kit.District.Count + " district models, " + _kit.Skyline.Count + " skyline towers, " + _kit.Furniture.Count + " furniture, "
                + _kit.Props.Count + " absorbable prop types, " + _kit.Vehicles.Count + " traffic vehicles, "
                + (_kit.Triangles / 1000f).ToString("F0") + "k triangles across all kit models.");

            // Placement treats the ring road and the district streets like streets: nothing is put on them.
            System.Func<Vector2, float> zombieRoads = ctx.RoadDistance;
            float half = RoadWidth * 0.5f;
            ctx.RoadDistance = p => Mathf.Min(zombieRoads(p), Mathf.Min(StreetEdge(p) + half, RingDistance(p) - (RingHalfWidth - half)));

            ctx.Reserve(BaseTarget, 11f);
            SpawnGates(ctx);
            RoadMarkings(ctx);
            StreetFurniture(ctx);
            StreetTrees(ctx);
            Traffic(ctx);
            CircusPaving(ctx);
            BaseForecourt(ctx);
            BaseDefencePads(ctx);
            PlayPads(ctx);

            SignalPlaza(ctx);
            Hospital(ctx);
            Quarantine(ctx);
            Residential(ctx);
            Commercial(ctx);
            Park(ctx);
            Playground(ctx);
            Farm(ctx);
            Avenue(ctx);
            Pedestrians(ctx);
            Landscape(ctx);
            Skyline(ctx);
            Monorail(ctx);
            NecroStains(ctx);
            SidewalkLife(ctx);
            Verges(ctx);
            DistrictPlots(ctx, 2350);

            var parts = new List<string>();
            foreach (var pair in _districtCounts)
            {
                parts.Add(pair.Key + " " + pair.Value);
            }

            ctx.Report.Add("Districts (objects placed): " + string.Join(", ", parts) + ".");
            foreach (string warning in _warnings)
            {
                ctx.Report.Add("WARNING: " + warning);
            }
            ctx.Report.Add("Route lengths: left " + ctx.RouteLength(LeftRoute).ToString("F0") + " m, right " + ctx.RouteLength(RightRoute).ToString("F0")
                + " m, centre " + ctx.RouteLength(CentreRoute).ToString("F0") + " m (spawn " + Routes[CentreRoute][0].ToString("F1") + ").");
            ValidateLanes(ctx);
        }

        /// <summary>Three-lane checks written to the build report: every node keeps 5.6 m from every lane's centre
        /// line (no tower on the asphalt), the two base nodes' distances to their lanes, and the centre lane stays
        /// clear of the side lanes until the base.</summary>
        private void ValidateLanes(CampaignContext ctx)
        {
            int tooClose = 0;
            float closest = float.MaxValue;
            foreach (Vector2 node in BuildNodes)
            {
                foreach (List<Vector2> lane in ctx.RouteSamples)
                {
                    float d = CampaignLevelBuilder.DistanceToPolyline(node, lane);
                    closest = Mathf.Min(closest, d);
                    if (d < 5.6f)
                    {
                        tooClose++;
                    }
                }
            }

            string Lanes(Vector2 p) => "L " + CampaignLevelBuilder.DistanceToPolyline(p, ctx.RouteSamples[LeftRoute]).ToString("F1")
                + " / C " + CampaignLevelBuilder.DistanceToPolyline(p, ctx.RouteSamples[CentreRoute]).ToString("F1")
                + " / R " + CampaignLevelBuilder.DistanceToPolyline(p, ctx.RouteSamples[RightRoute]).ToString("F1") + " m";

            float centreGap = float.MaxValue;
            foreach (Vector2 p in ctx.RouteSamples[CentreRoute])
            {
                if (Vector2.Distance(p, BaseTarget) > 14f)
                {
                    centreGap = Mathf.Min(centreGap, Mathf.Min(CampaignLevelBuilder.DistanceToPolyline(p, ctx.RouteSamples[LeftRoute]),
                        CampaignLevelBuilder.DistanceToPolyline(p, ctx.RouteSamples[RightRoute])));
                }
            }

            string avenue = string.Empty;
            for (int i = StreetNodeCount + 2; i < BuildNodes.Length; i++)
            {
                avenue += (avenue.Length > 0 ? "; " : string.Empty) + BuildNodeName(i).Replace("BuildNode_Avenue_", string.Empty) + " "
                    + BuildNodes[i] + " " + Lanes(BuildNodes[i]);
            }

            ctx.Report.Add("Avenue nodes: " + avenue + ".");
            ctx.Report.Add("Lanes: 3 (LEFT=0, RIGHT=1, CENTRE=2). BuildNodes " + BuildNodes.Length + " (" + StreetNodeCount + " street + 2 base + "
                + AvenueNodeX.Length * 2 + " avenue). Closest node to any lane "
                + closest.ToString("F1") + " m" + (tooClose > 0 ? " - WARNING: " + tooClose + " node/lane pairs under 5.6 m!" : " (all >= 5.6 m)")
                + ". Base Left " + BaseNodeLeft + " -> " + Lanes(BaseNodeLeft) + ", " + Vector2.Distance(BaseNodeLeft, BaseTarget).ToString("F1")
                + " m from the base; Base Right " + BaseNodeRight + " -> " + Lanes(BaseNodeRight) + ", "
                + Vector2.Distance(BaseNodeRight, BaseTarget).ToString("F1") + " m. Centre lane to side lanes (outside 14 m of the base) "
                + centreGap.ToString("F1") + " m.");
        }

        private GameObject Put(CampaignContext ctx, string district, GameObject prefab, Vector2 p, float yaw, float radius, float roadClearance = 0.6f,
            float nodeClearance = 3.2f, float scale = 1f)
        {
            if (prefab == null)
            {
                return null;
            }

            GameObject go = ctx.TryPlace(prefab, p, yaw, "Districts/" + district, radius, RoadWidth * 0.5f + roadClearance, nodeClearance, 12f);
            if (go != null)
            {
                if (!Mathf.Approximately(scale, 1f))
                {
                    go.transform.localScale = Vector3.one * scale;
                }

                _districtCounts.TryGetValue(district, out int n);
                _districtCounts[district] = n + 1;
            }

            return go;
        }

        private readonly List<string> _warnings = new List<string>();
        private int _houseCount;
        private readonly List<(Vector2 back, Vector2 facing, Vector2 right)> _backyards = new List<(Vector2, Vector2, Vector2)>();

        /// <summary>Places a planned building / landmark at an exact spot, facing a direction, and reserves its real
        /// rectangular footprint (circles on a grid). The footprint is checked against the asphalt (any street) and the
        /// BuildNodes: a clash is skipped and reported, so the plan stays honest.</summary>
        private GameObject Building(CampaignContext ctx, string district, GameObject prefab, Vector2 p, Vector2 facing, float scale = 1f,
            float nodeGap = 2.4f, bool warn = true)
        {
            if (prefab == null)
            {
                return null;
            }

            Bounds b = Bounds(prefab);
            Vector2 f = facing.normalized, r = new Vector2(f.y, -f.x);
            Vector2 c = new Vector2(b.center.x, b.center.z) * scale, e = new Vector2(b.extents.x, b.extents.z) * scale;
            float half = RoadWidth * 0.5f;
            var samples = new List<Vector2>();
            for (float lx = -e.x; lx <= e.x + 0.01f; lx += Mathf.Max(0.5f, e.x / 4f))
            {
                for (float lz = -e.y; lz <= e.y + 0.01f; lz += Mathf.Max(0.5f, e.y / 4f))
                {
                    samples.Add(p + r * (c.x + lx) + f * (c.y + lz));
                }
            }

            foreach (Vector2 s in samples)
            {
                if (ctx.RoadDistance(s) < half + 2.5f || ctx.NodeDistance(s) < nodeGap || !ctx.IsFree(s, 0.05f) || !ctx.InsideTerrain(s, 1f))
                {
                    if (warn)
                    {
                        _warnings.Add(district + "/" + prefab.name + " at " + p + " clashes with a street / node - skipped");
                    }

                    return null;
                }
            }

            GameObject go = ctx.Place(prefab, p, Face(f), "Districts/" + district, 0f, 0f, scale);
            float step = 1.6f;
            for (float lx = -e.x + 0.8f; lx <= e.x; lx += step)
            {
                for (float lz = -e.y + 0.8f; lz <= e.y; lz += step)
                {
                    ctx.Reserve(p + r * (c.x + lx) + f * (c.y + lz), 1.0f);
                }
            }

            _districtCounts.TryGetValue(district, out int n);
            _districtCounts[district] = n + 1;
            return go;
        }

        private static float Face(Vector2 dir) => CampaignContext.YawFacing(dir);

        private GameObject Next(string key, List<GameObject> list)
        {
            _cycle.TryGetValue(key, out int i);
            _cycle[key] = i + 1;
            return list[i % list.Count];
        }

        private GameObject D(string name) => _kit.District.TryGetValue(name, out GameObject go) ? go : null;

        private GameObject P(string name) => _kit.Props.TryGetValue(name, out GameObject go) ? go : null;

        /// <summary>Alien kit model (static / dynamic scenery) by name.</summary>
        private GameObject A(string name) => _alien[name];

        /// <summary>Alien kit absorbable prop by name.</summary>
        private GameObject AP(string name) => _alien.Prop(name);

        /// <summary>Absorbable prop from either kit (alien first).</summary>
        private GameObject AnyProp(string name) => _alien.Prop(name) ?? P(name);

        // ------------------------------------------------------------------ spawn gates

        private void SpawnGates(CampaignContext ctx)
        {
            for (int r = 0; r < Routes.Length; r++)
            {
                var (point, tangent, left) = ctx.AlongRoute(r, 1.5f);
                ctx.Place(_kit.SpawnGate, point, CampaignContext.YawFacing(tangent) - 90f, "Spawn", 5.5f);
                foreach (float side in new[] { -1f, 1f })
                {
                    for (int k = 0; k < 3; k++)
                    {
                        Vector2 f = point + left * side * (6.5f + k * 4f) - tangent * 1.5f;
                        if (ctx.NodeDistance(f) > 4f && ctx.RoadDistance(f) > RoadWidth * 0.5f + 1.2f)
                        {
                            ctx.Place(A("EnergyFence"), f, CampaignContext.YawFacing(left) - 90f, "Spawn/Fence", 2f);
                        }
                    }

                    // abandoned checkpoint story: warning sign, hover barriers, a broken drone beside each gate
                    Vector2 w = point + left * side * 5.2f + tangent * 5f;
                    ctx.TryPlace(A("NecroWarning"), w, CampaignContext.YawFacing(tangent), "Spawn/Story", 0.4f, RoadWidth * 0.5f + 0.4f, 3.5f, 12f);
                    ctx.TryPlace(AP("QuarantineBarrier"), w + tangent * 3f + left * side * 1.2f, CampaignContext.YawFacing(left) - 90f + side * 15f, "Spawn/Story", 0.6f, RoadWidth * 0.5f + 0.6f, 3.5f, 12f);
                    if (side > 0f)
                    {
                        ctx.TryPlace(AP("BrokenDrone"), w + tangent * 6.5f + left * 2.4f, ctx.Random.Range(0f, 360f), "Spawn/Story", 0.5f, RoadWidth * 0.5f + 0.5f, 3.5f, 12f);
                    }
                }
            }
        }

        // ------------------------------------------------------------------ traffic

        /// <summary>Two lanes on the ring road (drive on the right), 7 vehicles each, AmbientTrafficLoop per lane.</summary>
        private void Traffic(CampaignContext ctx)
        {
            List<Vector2> ring = Ring();
            float y = GroundY + 0.02f;
            for (int lane = 0; lane < 2; lane++)
            {
                var order = new List<Vector2>(ring);
                if (lane == 1)
                {
                    order.Reverse();
                }

                var points = new Vector3[order.Count];
                for (int i = 0; i < order.Count; i++)
                {
                    Vector2 t = (order[(i + 1) % order.Count] - order[(i - 1 + order.Count) % order.Count]).normalized;
                    Vector2 right = new Vector2(t.y, -t.x);
                    Vector2 p = order[i] + right * 1.6f;
                    points[i] = new Vector3(p.x, y, p.y);
                }

                float length = 0f;
                for (int i = 0; i < points.Length; i++)
                {
                    length += Vector3.Distance(points[i], points[(i + 1) % points.Length]);
                }

                Transform holder = ctx.Group("Traffic/Lane" + lane);
                const int count = 7;
                var cars = new Transform[count];
                var starts = new float[count];
                for (int c = 0; c < count; c++)
                {
                    GameObject prefab = _alien.Vehicles[(c * 3 + lane * 2) % _alien.Vehicles.Count];
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder);
                    cars[c] = go.transform;
                    starts[c] = length * (c + 0.15f * lane) / count + ctx.Random.Range(-3f, 3f);
                    starts[c] = Mathf.Repeat(starts[c], length);
                }

                System.Array.Sort(starts, cars);
                var loop = holder.gameObject.AddComponent<AmbientTrafficLoop>();
                loop.Configure(points, cars, starts, lane == 0 ? 7.5f : 6.8f, LayerMask.GetMask("Enemy"));
                for (int c = 0; c < count; c++)
                {
                    float d = starts[c], walked = 0f;
                    for (int i = 0; i < points.Length; i++)
                    {
                        Vector3 a = points[i], b = points[(i + 1) % points.Length];
                        float seg = Vector3.Distance(a, b);
                        if (walked + seg >= d)
                        {
                            cars[c].position = Vector3.Lerp(a, b, (d - walked) / Mathf.Max(1e-4f, seg));
                            cars[c].rotation = Quaternion.LookRotation(b - a, Vector3.up);
                            break;
                        }

                        walked += seg;
                    }
                }
            }

            ctx.Report.Add("Traffic: ring road " + RingLength().ToString("F0") + " m round the whole town, 2 lanes x 7 hover vehicles (cars, taxi pod, van, bus, energy hauler).");

            float routeGap = float.MaxValue, ringGap = float.MaxValue;
            foreach (Vector2 p in ctx.RouteSamples[0])
            {
                if (Vector2.Distance(p, BaseTarget) > 12f)
                {
                    routeGap = Mathf.Min(routeGap, CampaignLevelBuilder.DistanceToPolyline(p, ctx.RouteSamples[1]));
                }
            }

            foreach (List<Vector2> route in ctx.RouteSamples)
            {
                foreach (Vector2 p in route)
                {
                    ringGap = Mathf.Min(ringGap, RingDistance(p));
                }
            }

            float edge = RoadWidth * 0.5f;
            ctx.Report.Add("Separation: closest approach of the two zombie streets away from the base " + routeGap.ToString("F1") + " m (asphalt edges "
                + (routeGap - 2f * edge).ToString("F1") + " m apart); zombie street to ring-road centre " + ringGap.ToString("F1") + " m (edges "
                + (ringGap - edge - RingHalfWidth).ToString("F1") + " m apart)." + (routeGap - 2f * edge < 2f || ringGap - edge - RingHalfWidth < 2f ? " WARNING: too close!" : ""));
        }

        private static float RingLength()
        {
            List<Vector2> ring = Ring();
            float length = 0f;
            for (int i = 0; i < ring.Count; i++)
            {
                length += Vector2.Distance(ring[i], ring[(i + 1) % ring.Count]);
            }

            return length;
        }

        // ------------------------------------------------------------------ markings

        /// <summary>One mesh for every street: kerbs and white edge lines everywhere; YELLOW dashed centre lines only on
        /// the two zombie streets (they read as the arterial roads); double yellow on the ring road; zebra crossings at
        /// the mouth of every district street. Nothing is drawn across another street's asphalt (junctions).</summary>
        private void RoadMarkings(CampaignContext ctx)
        {
            // alien road dressing: silver alloy kerbs, pale cyan edge lines, amber guide line, and a LED light strip
            // along the outer edge of every sidewalk of the zombie streets and the avenues (the transport network reads
            // as powered). Emissive materials only, one mesh for the whole level.
            Material kerb = Mat(AlienKit.Kit, "Kerb", Hex(0xC8D5EA), 0.45f, 0.3f);
            Material white = Mat(AlienKit.Kit, "LineEdge", Hex(0xDCEEF8), 0.3f, 0f, Hex(0x9FE6F5) * 0.35f);
            Material yellow = Mat(AlienKit.Kit, "LineGuide", Hex(0xFFC46C), 0.3f, 0f, Hex(0xFFC46C) * 0.5f);
            Material led = Glow(AlienKit.Kit, "KerbLed", Hex(0x36DCEC), 1.6f);
            float half = RoadWidth * 0.5f;
            var pm = new ProcMesh();
            float y = GroundY + 0.025f;

            // asphalt test excluding one line (index: 0..routes-1 zombie routes, then the district streets, -1 ring);
            // `also` excludes a second line (the centre lane runs inside Signal Avenue: same road, not a junction)
            int rc = ctx.RouteSamples.Count;
            bool OnAsphalt(Vector2 p, int self, int also = -2)
            {
                if (self != -1 && RingDistance(p) < RingHalfWidth - 0.05f)
                {
                    return true;
                }

                for (int r = 0; r < rc; r++)
                {
                    if (r != self && r != also && CampaignLevelBuilder.DistanceToPolyline(p, ctx.RouteSamples[r]) < half - 0.05f)
                    {
                        return true;
                    }
                }

                for (int s = 0; s < Streets.Length; s++)
                {
                    if (s + rc != self && s + rc != also && PolylineDistance(p, Streets[s].Points) < Streets[s].Half - 0.05f)
                    {
                        return true;
                    }
                }

                return false;
            }

            void Edges(List<Vector2> line, int self, float lineHalf, bool centreYellow, bool sharedCheck)
            {
                // no kerbs / lines on the last metres into the base pad (both streets meet there; v5 drew folded strips)
                bool Shared(int i) => sharedCheck && (Vector2.Distance(line[i], BaseTarget) < 10f
                    || (self == 1 && CampaignLevelBuilder.DistanceToPolyline(line[i], ctx.RouteSamples[0]) < 0.8f));
                foreach (float side in new[] { -1f, 1f })
                {
                    StripRuns(pm, line, y, i => Shared(i) || OnAsphalt(Offset(line, i, side * (lineHalf + 0.11f)), self), kerb, 0.22f, side * (lineHalf + 0.11f), 0.13f);
                    StripRuns(pm, line, y, i => Shared(i) || OnAsphalt(Offset(line, i, side * (lineHalf - 0.3f)), self), white, 0.12f, side * (lineHalf - 0.3f), 0f);
                    if (centreYellow || lineHalf > 2.5f)
                    {
                        // LED strip on top of the kerb, dashed so it reads as a run of light cells
                        StripRuns(pm, line, y + 0.135f, i => Shared(i) || OnAsphalt(Offset(line, i, side * (lineHalf + 0.11f)), self), led, 0.07f, side * (lineHalf + 0.11f), 0f, 2.4f, 0.8f);
                    }
                }

                if (centreYellow)
                {
                    StripRuns(pm, line, y, i => Shared(i) || OnAsphalt(line[i], self), yellow, 0.14f, 0f, 0f, 1.6f, 1.2f);
                }
            }

            for (int r = 0; r < rc; r++)
            {
                if (r == CentreRoute)
                {
                    // The centre lane IS Signal Avenue (the avenue's kerbs and edge lines stay); it only gets the zombie
                    // streets' yellow dashed centre line, which replaces the avenue's white one.
                    List<Vector2> centre = ctx.RouteSamples[r];
                    StripRuns(pm, centre, y, i => Vector2.Distance(centre[i], BaseTarget) < 10f || OnAsphalt(centre[i], r, SignalAvenueIndex + rc),
                        yellow, 0.14f, 0f, 0f, 1.6f, 1.2f);
                    continue;
                }

                Edges(ctx.RouteSamples[r], r, half, true, true);
            }

            for (int s = 0; s < Streets.Length; s++)
            {
                Edges(_streetLines[s], s + rc, Streets[s].Half, false, false);
                if (Streets[s].Half > 2.5f)
                {
                    // the avenues: white dashed centre line (skipped where a zombie lane runs down the middle)
                    StripRuns(pm, _streetLines[s], y, i => OnAsphalt(_streetLines[s][i], s + rc), white, 0.12f, 0f, 0f, 1.2f, 1.4f);
                }
            }

            var ringLine = new List<Vector2>(Ring()) { Ring()[0] };
            foreach (float side in new[] { -1f, 1f })
            {
                StripRuns(pm, ringLine, y, i => OnAsphalt(Offset(ringLine, i, side * (RingHalfWidth + 0.11f)), -1), kerb, 0.22f, side * (RingHalfWidth + 0.11f), 0.13f);
                StripRuns(pm, ringLine, y, i => OnAsphalt(Offset(ringLine, i, side * (RingHalfWidth - 0.3f)), -1), white, 0.12f, side * (RingHalfWidth - 0.3f), 0f);
                StripRuns(pm, ringLine, y, i => OnAsphalt(Offset(ringLine, i, side * 0.13f), -1), yellow, 0.1f, side * 0.13f, 0f);
            }

            // zebra crossings: at both ends of every district street (the junction mouths)
            int zebras = 0;
            for (int s = 0; s < Streets.Length; s++)
            {
                List<Vector2> line = _streetLines[s];
                float length = Length(line);
                foreach (float at in new[] { 5.6f, length - 5.6f })
                {
                    var (p, tangent, left) = Along(line, at);
                    float streetHalf = Streets[s].Half;
                    for (float k = -streetHalf + 0.45f; k <= streetHalf - 0.4f; k += 0.62f)
                    {
                        Vector2 c = p + left * k;
                        using (pm.At(new Vector3(c.x, y + 0.005f, c.y), Quaternion.Euler(0f, CampaignContext.YawFacing(tangent), 0f), Vector3.one))
                        {
                            pm.Box(white, new Vector3(0.34f, 0.02f, 2.2f));
                        }
                    }

                    zebras++;
                }
            }

            Mesh mesh = SaveMesh(Folder, Folder + "_RoadMarkings", pm.ToMesh("SM_" + Folder + "_RoadMarkings"));
            var go = new GameObject("RoadMarkings");
            go.transform.SetParent(ctx.Group("Roads"), false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = pm.Materials;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            ctx.Report.Add("Road markings: " + pm.TriangleCount + " triangles (zombie streets with yellow centre lines, " + Streets.Length
                + " district streets, ring road, " + zebras + " zebra crossings at the junctions).");
        }

        private static Vector2 Offset(List<Vector2> line, int i, float offset)
        {
            Vector2 tangent = (line[Mathf.Min(i + 1, line.Count - 1)] - line[Mathf.Max(i - 1, 0)]).normalized;
            return line[i] + new Vector2(-tangent.y, tangent.x) * offset;
        }

        private static void StripRuns(ProcMesh pm, List<Vector2> line, float y, System.Func<int, bool> skip, Material material, float width,
            float offset, float height, float dash = 0f, float gap = 0f)
        {
            var run = new List<Vector3>();
            for (int i = 0; i <= line.Count; i++)
            {
                if (i < line.Count && !skip(i))
                {
                    run.Add(new Vector3(line[i].x, y, line[i].y));
                    continue;
                }

                if (run.Count >= 2)
                {
                    pm.Strip(material, run, width, offset, height, dash, gap);
                }

                run.Clear();
            }
        }

        // ------------------------------------------------------------------ streets: lamps, trees, sidewalk life

        /// <summary>All street centre lines (zombie streets + district streets) for street-side dressing.</summary>
        private IEnumerable<List<Vector2>> AllStreets(CampaignContext ctx)
        {
            foreach (List<Vector2> route in ctx.RouteSamples)
            {
                yield return route;
            }

            foreach (List<Vector2> line in _streetLines)
            {
                yield return line;
            }
        }

        private float StreetHalf(List<Vector2> line)
        {
            int s = _streetLines.IndexOf(line);
            return s >= 0 ? Streets[s].Half : RoadWidth * 0.5f;
        }

        /// <summary>Lamps every 14 m alternating sides on every street, bus stops on the zombie streets, ring lamps and
        /// traffic lights at the ring corners.</summary>
        private void StreetFurniture(CampaignContext ctx)
        {
            float half = RoadWidth * 0.5f;
            foreach (List<Vector2> line in AllStreets(ctx))
            {
                float length = Length(line), h = StreetHalf(line);
                int i = 0;
                for (float s = 8f; s < length - 6f; s += 14f, i++)
                {
                    var (p, tangent, left) = Along(line, s);
                    float side = i % 2 == 0 ? 1f : -1f;
                    ctx.TryPlace(A("StreetLampAlien"), p + left * side * (h + 1.4f), Face(-left * side), "Street/Lamps", 0.35f, half + 0.8f, 2.6f, 4f);
                }
            }

            for (int r = 0; r < Routes.Length; r++)
            {
                if (r == CentreRoute)
                {
                    continue; // the centre lane is the avenue: its sidewalks are already furnished
                }

                foreach (float s in new[] { 46f, 150f })
                {
                    var (p, tangent, left) = ctx.AlongRoute(r, s);
                    float side = r == 0 ? -1f : 1f;
                    ctx.TryPlace(A("HoverStop"), p + left * side * (half + 1.6f), Face(-left * side), "Street/BusStops", 1.8f, half + 0.6f);
                }
            }

            List<Vector2> ring = Ring();
            for (int i = 0; i < ring.Count; i += 4)
            {
                Vector2 t = (ring[(i + 1) % ring.Count] - ring[(i - 1 + ring.Count) % ring.Count]).normalized;
                Vector2 inward = new Vector2(-t.y, t.x);
                ctx.TryPlace(A("StreetLampAlien"), ring[i] + inward * (RingHalfWidth + 1.4f), Face(-inward), "Street/RingLamps", 0.35f, half + 0.8f, 2.6f, 6f);
            }

            foreach (Vector2 at in new[] { new Vector2(RingMinX + 9f, -RingHalfZ + 4.8f), new Vector2(RingMinX + 9f, RingHalfZ - 4.8f), new Vector2(RingMaxX - 9f, -RingHalfZ + 4.8f), new Vector2(RingMaxX - 9f, RingHalfZ - 4.8f) })
            {
                ctx.TryPlace(A("TrafficLightAlien"), at, Face(new Vector2(-1f, 0f)), "Street/Signals", 0.3f, half + 0.4f, 2f);
            }

            // charging docks and hover vehicle docks along the ring road's inner sidewalk (transport infrastructure)
            for (int i = 2; i < ring.Count; i += 9)
            {
                Vector2 t = (ring[(i + 1) % ring.Count] - ring[(i - 1 + ring.Count) % ring.Count]).normalized;
                Vector2 inward = new Vector2(-t.y, t.x);
                ctx.TryPlace(A(i % 2 == 0 ? "ChargingDock" : "HoverDock"), ring[i] + inward * (RingHalfWidth + 4.2f), Face(-inward), "Street/Docks", 1.6f, half + 1.0f, 3.2f, 8f);
            }
        }

        /// <summary>Street trees every 11 m on both sidewalks of every street (sakura / teal). Named Tree* = soft
        /// scenery, they never fade the UFO.</summary>
        private void StreetTrees(CampaignContext ctx)
        {
            float half = RoadWidth * 0.5f;
            int count = 0, n = 0;
            foreach (List<Vector2> line in AllStreets(ctx))
            {
                float length = Length(line), h = StreetHalf(line);
                foreach (float side in new[] { -1f, 1f })
                {
                    int i = 0;
                    for (float s = 9f + (side > 0f ? 5.5f : 0f); s < length - 6f; s += 11f, i++)
                    {
                        var (p, tangent, left) = Along(line, s);
                        GameObject tree = A((i + n) % 3 == 0 ? "TreeBulb" : (i + n) % 3 == 1 ? "TreeSpiral" : "TreeStar");
                        if (ctx.TryPlace(tree, p + left * side * (h + 1.5f), ctx.Random.Range(0f, 360f), "Street/Trees", 0.6f, half + 0.9f, 3.2f, 6f) != null)
                        {
                            count++;
                        }
                    }
                }

                n++;
            }

            List<Vector2> ring = Ring();
            for (int i = 2; i < ring.Count; i += 4)
            {
                Vector2 t = (ring[(i + 1) % ring.Count] - ring[(i - 1 + ring.Count) % ring.Count]).normalized;
                Vector2 inward = new Vector2(-t.y, t.x);
                if (ctx.TryPlace(A(i % 8 < 4 ? "TreeSpiral" : "TreeBulb"), ring[i] + inward * (RingHalfWidth + 1.6f), ctx.Random.Range(0f, 360f), "Street/Trees", 0.6f, half + 0.9f, 2.8f, 8f) != null)
                {
                    count++;
                }
            }

            ctx.Report.Add("Street trees: " + count + " alien trees (bulb / spiral / star-leaf).");
        }

        /// <summary>Tidy sidewalk rows on every street: hydrants, bins, benches, pot plants, news boxes - absorbable,
        /// spaced like a real street, never in the lane.</summary>
        private void SidewalkLife(CampaignContext ctx)
        {
            float half = RoadWidth * 0.5f;
            string[] cycle = { "NeonBollard", "WastePod", "EnergyCell", "TechBench", "DataTerminal", "LightOrb", "HoloMailbox", "HoverBike", "QuantumContainer", "EnergyCell", "NeonBollard", "TechBench" };
            int i = 0;
            foreach (List<Vector2> line in AllStreets(ctx))
            {
                float length = Length(line), h = StreetHalf(line);
                foreach (float side in new[] { -1f, 1f })
                {
                    for (float s = 7f; s < length - 3f; s += 2.6f)
                    {
                        var (p, tangent, left) = Along(line, s);
                        string key = cycle[i++ % cycle.Length];
                        float yaw = key == "TechBench" || key == "DataTerminal" ? Face(-left * side) : ctx.Random.Range(0f, 360f);
                        ctx.TryPlace(AnyProp(key), p + left * side * (h + 2.05f), yaw, "Props/Sidewalk", 0.45f, half + 0.5f, 2.8f, 10f);
                    }
                }
            }

            // inner sidewalk of the ring road: bins, benches, hydrants, pot plants every 6 m
            List<Vector2> ring = Ring();
            var ringLine = new List<Vector2>(ring) { ring[0] };
            float ringLength = Length(ringLine);
            for (float s = 3f; s < ringLength; s += 6f)
            {
                var (p, tangent, left) = Along(ringLine, s);
                string key = cycle[i++ % cycle.Length];
                float yaw = key == "TechBench" || key == "DataTerminal" ? Face(-left) : ctx.Random.Range(0f, 360f);
                ctx.TryPlace(AnyProp(key), p + left * (RingHalfWidth + 2.0f), yaw, "Props/RingSidewalk", 0.45f, half + 0.5f, 2.8f, 10f);
            }
        }

        /// <summary>Planted verge right behind every sidewalk (Level 2/3 "flower border" rule): a low row of trimmed
        /// shrubs and flower tufts every metre, absorbable. It frames the streets like a real city and carries a large
        /// share of the level's XP without cluttering the blocks. Gaps at junctions, buildings and BuildNodes.</summary>
        private void Verges(CampaignContext ctx)
        {
            float half = RoadWidth * 0.5f;
            string[] pattern = { "ShrubNeon", "ShrubNeon", "GlowTuft_0", "ShrubNeon", "ShrubNeon", "GlowTuft_1", "ShrubNeon", "ShrubNeon", "GlowTuft_2" };
            string[] flowers = { "GlowTuft_0", "GlowTuft_1", "GlowTuft_2" };
            int i = 0, placed = 0;
            foreach (List<Vector2> line in AllStreets(ctx))
            {
                float length = Length(line), h = StreetHalf(line);
                foreach (float side in new[] { -1f, 1f })
                {
                    for (float s = 2f; s < length - 1f; s += 1.5f)
                    {
                        var (p, tangent, left) = Along(line, s);
                        string key = pattern[i++ % pattern.Length];
                        if (ctx.TryPlace(AP(key), p + left * side * (h + 3.0f), ctx.Random.Range(0f, 360f), "Props/Verge", 0.3f, half + 2.45f, 3.0f, 10f) != null)
                        {
                            placed++;
                        }
                    }
                }
            }

            List<Vector2> ring = Ring();
            var ringLine = new List<Vector2>(ring) { ring[0] };
            float ringLength = Length(ringLine);
            for (float s = 0.5f; s < ringLength; s += 2.0f)
            {
                var (p, tangent, left) = Along(ringLine, s);
                string key = pattern[i++ % pattern.Length];
                if (ctx.TryPlace(AP(key), p + left * (RingHalfWidth + 3.0f), ctx.Random.Range(0f, 360f), "Props/Verge", 0.3f, half + 2.45f, 3.0f, 10f) != null)
                {
                    placed++;
                }
            }

            // low flower ring right round every BuildNode pad (inside the pot-plant ring placed later)
            foreach (Vector2 node in BuildNodes)
            {
                for (int k = 0; k < 12; k++)
                {
                    float a = k * 30f * Mathf.Deg2Rad;
                    Vector2 at = node + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 2.6f;
                    if (ctx.RoadDistance(at) > half + 2.9f && ctx.IsFree(at, 0.25f))
                    {
                        ctx.Place(AP(flowers[k % 3]), at, k * 41f, "Districts/NodeRings", 0.25f);
                        placed++;
                    }
                }
            }

            ctx.Report.Add("Planted verges: " + placed + " neon shrubs / glow tufts behind the sidewalks.");
        }

        /// <summary>Landscaping pass for the lawns that were still empty (playground lawns, park, back gardens, hospital
        /// grounds, farm edges): small designed groves on a loose 9 m grid - three trees (orchard rows on the farm)
        /// with a flower bed or a bench facing the nearest street - only where the ground is genuinely free, away from
        /// streets, nodes, paths and planned landmarks. Static scenery only (no extra XP), trees are soft scenery.</summary>
        private void Landscape(CampaignContext ctx)
        {
            var random = new CampaignRandom(Seed + 77);
            int groves = 0;
            for (float x = -70f; x <= 74f; x += 9f)
            {
                for (float z = -70f; z <= 70f; z += 9f)
                {
                    Vector2 c = new Vector2(x + random.Range(-2f, 2f), z + random.Range(-2f, 2f));
                    Zone zone = ZoneAt(c);
                    if (zone != Zone.Park && zone != Zone.Playground && zone != Zone.Residential && zone != Zone.Hospital && zone != Zone.Farm)
                    {
                        continue;
                    }

                    if (ctx.RoadDistance(c) < RoadWidth * 0.5f + 6f || RingDistance(c) < RingHalfWidth + 6f || ctx.NodeDistance(c) < 7f
                        || !ctx.IsFree(c, 3.4f) || InKeepOut(c) || (zone == Zone.Park && ParkPathDistance(c) < 3.6f))
                    {
                        continue;
                    }

                    string d = zone.ToString();
                    if (zone == Zone.Farm)
                    {
                        for (int k = -1; k <= 1; k++)
                        {
                            Put(ctx, d, A("TreeCrystal"), c + new Vector2(k * 2.6f, 0f), random.Range(0f, 360f), 1.0f, 0.4f);
                        }
                    }
                    else
                    {
                        string[] trees = zone == Zone.Playground ? new[] { "TreeBulb", "TreeStar", "TreeSpiral" } : new[] { "TreeSpiral", "TreeBulb", "TreeStar" };
                        for (int k = 0; k < 3; k++)
                        {
                            float a = (k * 120f + random.Range(0f, 40f)) * Mathf.Deg2Rad;
                            Put(ctx, d, A(trees[(k + groves) % trees.Length]), c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 2.3f, random.Range(0f, 360f), 1.1f, 0.4f);
                        }

                        // grove centre: a crystal bed, a rock cluster or a tech bench, in turn
                        GameObject centre = groves % 3 == 0 ? A("CrystalBed") : groves % 3 == 1 ? A("CrystalRock_" + (groves / 3 % 3)) : AP("TechBench");
                        Put(ctx, d, centre, c, random.Range(0f, 180f), 0.8f, 0.4f);
                    }

                    groves++;
                }
            }

            ctx.Report.Add("Landscape: " + groves + " designed groves on the empty lawns.");
        }

        // ------------------------------------------------------------------ constructed surfaces (meshes, crisp edges)
        // Overhaul 2026-11-10: built ground (base forecourt, plaza paving, rubber play pads, car parks) is a mesh laid
        // just above the terrain, so its edges are clean geometry instead of terrain-splat texels. The terrain under
        // it is plain grass / sidewalk. No colliders: gameplay ground stays the terrain (SampleHeight unchanged).

        private void Surface(CampaignContext ctx, string name, ProcMesh pm)
        {
            Mesh mesh = SaveMesh(Folder, Folder + "_" + name, pm.ToMesh("SM_" + Folder + "_" + name));
            var go = new GameObject(name);
            go.transform.SetParent(ctx.Group("Surfaces"), false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = pm.Materials;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }

        /// <summary>Sci-fi defence forecourt round the UFO Base: dark trim ring, lavender paving with radial seams and
        /// a concentric seam, glowing inner and outer rings, eight energy lines, pylons and planters on the rim.</summary>
        private void BaseForecourt(CampaignContext ctx)
        {
            Material trim = Mat(UrbanKit.Kit, "ForecourtTrim", Hex(0x2D3047), 0.45f, 0.4f);
            Material paving = Mat(UrbanKit.Kit, "ForecourtPaving", Hex(0x8E92B4), 0.3f);
            Material inner = Mat(UrbanKit.Kit, "ForecourtInner", Hex(0x6C7096), 0.35f);
            Material seam = Mat(UrbanKit.Kit, "ForecourtSeam", Hex(0x4A4E6E), 0.3f);
            Material glow = Glow(UrbanKit.Kit, "ForecourtGlow", Hex(0x3FE0FF), 2.2f);
            var pm = new ProcMesh();
            float y = GroundY + 0.02f;
            using (pm.At(new Vector3(BasePoint.x, y, BasePoint.y)))
            {
                pm.Cylinder(trim, 13.6f, 13.6f, 0.035f, 64);
                pm.Cylinder(paving, 13f, 13f, 0.05f, 64);
                pm.Cylinder(inner, 7f, 7f, 0.06f, 48);
                using (pm.At(new Vector3(0f, 0.06f, 0f)))
                {
                    pm.Torus(glow, 6.6f, 0.11f, 48, 4);
                    pm.Torus(glow, 12.5f, 0.08f, 64, 4);
                    pm.Torus(seam, 9.8f, 0.07f, 56, 4);
                }

                for (int i = 0; i < 24; i++)
                {
                    float a = i * 15f;
                    using (pm.At(Vector3.up * 0.055f, new Vector3(0f, -a, 0f)))
                    using (pm.At(new Vector3(9.8f, 0f, 0f)))
                    {
                        pm.Box(i % 3 == 0 ? glow : seam, new Vector3(5.6f, 0.012f, i % 3 == 0 ? 0.16f : 0.07f));
                    }
                }
            }

            Surface(ctx, "BaseForecourt", pm);
            for (int i = 0; i < 8; i++)
            {
                float a = (22.5f + i * 45f) * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Put(ctx, "BaseForecourt", D("EnergyPylon"), BasePoint + dir * 14.3f, Face(-dir), 0.55f, 0.3f, 4.5f); // 4.5: room for a Phase 3 tower on the base nodes
                Vector2 side = new Vector2(-dir.y, dir.x);
                Put(ctx, "BaseForecourt", A("AlienPlanter"), BasePoint + dir * 14.6f + side * 2.2f, Face(-dir), 1.0f, 0.3f, 4.5f);
            }
        }

        /// <summary>The last line of defence round the two base nodes: a flush sci-fi pad under each node (dark trim,
        /// lavender paving, a cyan glow ring and ticks, same materials as the forecourt), a glowing energy line from
        /// the forecourt rim to the pad, and two small signal pylons beside it. All flush with the ground (top at
        /// +0.04 m, under the node's own ring), no colliders, nothing tall in front of the camera.</summary>
        private void BaseDefencePads(CampaignContext ctx)
        {
            Material trim = Mat(UrbanKit.Kit, "ForecourtTrim", Hex(0x2D3047), 0.45f, 0.4f);
            Material paving = Mat(UrbanKit.Kit, "ForecourtPaving", Hex(0x8E92B4), 0.3f);
            Material glow = Glow(UrbanKit.Kit, "ForecourtGlow", Hex(0x3FE0FF), 2.2f);
            var pm = new ProcMesh();
            float y = GroundY + 0.004f;
            int pylons = 0;
            foreach (Vector2 node in new[] { BaseNodeLeft, BaseNodeRight })
            {
                Vector2 dir = (node - BasePoint).normalized;
                using (pm.At(new Vector3(node.x, y, node.y)))
                {
                    pm.Cylinder(trim, 3.2f, 3.2f, 0.018f, 40);
                    pm.Cylinder(paving, 2.95f, 2.95f, 0.026f, 40);
                    using (pm.At(new Vector3(0f, 0.026f, 0f)))
                    {
                        pm.Torus(glow, 3.05f, 0.07f, 40, 4);
                    }

                    for (int k = 0; k < 8; k++)
                    {
                        using (pm.At(Vector3.up * 0.03f, new Vector3(0f, -k * 45f, 0f)))
                        using (pm.At(new Vector3(2.55f, 0f, 0f)))
                        {
                            pm.Box(glow, new Vector3(0.5f, 0.008f, 0.08f));
                        }
                    }
                }

                // energy line: forecourt rim -> pad edge
                Vector2 from = BasePoint + dir * 13.6f, to = node - dir * 3.2f;
                Vector2 mid = (from + to) * 0.5f;
                float length = Vector2.Distance(from, to);
                if (length > 0.2f)
                {
                    using (pm.At(new Vector3(mid.x, y + 0.02f, mid.y), new Vector3(0f, Face(dir) - 90f, 0f)))
                    {
                        pm.Box(glow, new Vector3(length, 0.01f, 0.16f));
                    }
                }

                ctx.Reserve(node, 3.3f);

                // two small signal pylons beside the pad, across the line from the base
                Vector2 side = new Vector2(-dir.y, dir.x);
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector2 at = node + side * s * 4.4f + dir * 0.8f;
                    if (ctx.RoadDistance(at) > RoadWidth * 0.5f + 0.6f && ctx.IsFree(at, 0.6f))
                    {
                        ctx.Place(D("EnergyPylon"), at, Face(-dir), "Districts/BaseDefence", 0.6f, 0f, 0.42f);
                        pylons++;
                    }
                }
            }

            Surface(ctx, "BaseDefencePads", pm);
            ctx.Report.Add("Base defence: 2 node pads with glow rings + energy lines from the forecourt, " + pylons + " signal pylons.");
        }

        /// <summary>Plaza paving inside the circus: concentric bands (cream / terracotta / sand), radial seams and an
        /// eight-point star round the tower plinth - reads as a designed square from the gameplay camera.</summary>
        private void CircusPaving(CampaignContext ctx)
        {
            // Alien Signal Nexus paving: dark alloy and silver tech rings, cyan energy rings running round the plaza,
            // radial seams and a purple energy star round the tower (the Necro signal's footprint).
            Material cream = Mat(AlienKit.Kit, "PlazaSilver", Hex(0xB7C3D9), 0.45f, 0.25f);
            Material terracotta = Mat(AlienKit.Kit, "PlazaAlloy", Hex(0x3E4A6C), 0.5f, 0.4f);
            Material sand = Mat(AlienKit.Kit, "PlazaBlue", Hex(0x56669A), 0.4f, 0.2f);
            Material seam = Mat(AlienKit.Kit, "PlazaSeam", Hex(0x22293F), 0.4f);
            Material accent = Mat(AlienKit.Kit, "PlazaNecro", Hex(0x5A3A9E), 0.4f, 0f, Hex(0x8A5CFF) * 0.6f);
            Material glow = Glow(AlienKit.Kit, "PlazaGlow", Hex(0x36DCEC), 2.0f);
            var pm = new ProcMesh();
            float y = GroundY + 0.02f;
            using (pm.At(new Vector3(Circus.x, y, Circus.y)))
            {
                float[] radii = { 15f, 14.2f, 12.4f, 11.6f, 8.8f, 8f };
                Material[] bands = { terracotta, cream, terracotta, sand, terracotta, cream };
                for (int i = 0; i < radii.Length; i++)
                {
                    pm.Cylinder(bands[i], radii[i], radii[i], 0.03f + i * 0.006f, 64);
                }

                using (pm.At(Vector3.up * 0.075f))
                {
                    foreach (float rr in new[] { 14.1f, 11.7f, 8.9f })
                    {
                        pm.Torus(glow, rr, 0.06f, 64, 4);
                    }
                }

                for (int i = 0; i < 32; i++)
                {
                    using (pm.At(Vector3.up * 0.07f, new Vector3(0f, -i * 11.25f, 0f)))
                    using (pm.At(new Vector3(11.5f, 0f, 0f)))
                    {
                        pm.Box(i % 4 == 0 ? glow : seam, new Vector3(6.8f, 0.008f, i % 4 == 0 ? 0.1f : 0.06f));
                    }
                }

                var star = new Vector2[16];
                for (int i = 0; i < 16; i++)
                {
                    float a = i * Mathf.PI / 8f, rr = i % 2 == 0 ? 7.6f : 5.6f;
                    star[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr;
                }

                using (pm.At(Vector3.up * 0.065f))
                {
                    pm.Extrude(accent, star, 0.012f);
                }
            }

            Surface(ctx, "CircusPaving", pm);
        }

        /// <summary>Rubber play pads: rounded slabs with a white border, colourful circles and a hopscotch strip.</summary>
        private void PlayPads(CampaignContext ctx)
        {
            // holo play pads: deep blue pads with a silver rim and glowing play markers
            Material rubber = Mat(AlienKit.Kit, "PadBlue", Hex(0x2B3C7A), 0.3f);
            Material rubber2 = Mat(AlienKit.Kit, "PadPurple", Hex(0x4A3680), 0.3f);
            Material border = Mat(AlienKit.Kit, "PadRim", Hex(0xC8D5EA), 0.45f, 0.3f);
            Material[] dots = { Glow(AlienKit.Kit, "PadGlowCyan", Hex(0x36DCEC), 1.4f), Glow(AlienKit.Kit, "PadGlowMagenta", Hex(0xF64DB7), 1.3f), Glow(AlienKit.Kit, "PadGlowAmber", Hex(0xFFC46C), 1.3f) };
            var pm = new ProcMesh();
            float y = GroundY + 0.02f;
            for (int z = 0; z < RubberZones.Length; z++)
            {
                var (centre, half) = RubberZones[z];
                using (pm.At(new Vector3(centre.x, y, centre.y)))
                {
                    pm.Extrude(border, ProcMesh.RoundedRect(half.x * 2f + 0.8f, half.y * 2f + 0.8f, 2.2f, 4), 0.035f);
                    pm.Extrude(z == 2 ? rubber2 : rubber, ProcMesh.RoundedRect(half.x * 2f, half.y * 2f, 1.8f, 4), 0.05f);
                    var random = new CampaignRandom(Seed + z);
                    for (int k = 0; k < 7; k++)
                    {
                        Vector2 at = new Vector2(random.Range(-half.x + 1.5f, half.x - 1.5f), random.Range(-half.y + 1.5f, half.y - 1.5f));
                        using (pm.At(new Vector3(at.x, 0.05f, at.y)))
                        {
                            pm.Cylinder(dots[k % dots.Length], random.Range(0.5f, 0.9f), random.Range(0.5f, 0.9f), 0.01f, 20);
                        }
                    }

                    for (int k = 0; k < 6; k++)
                    {
                        using (pm.At(new Vector3(-half.x + 1.2f, 0.06f, -half.y + 2f + k * 0.85f)))
                        {
                            pm.Box(dots[k % dots.Length], new Vector3(0.7f, 0.01f, 0.7f));
                        }
                    }
                }
            }

            Surface(ctx, "PlayPads", pm);
        }

        /// <summary>Car park: asphalt slab with a kerb, white bay lines in rows along X, parked cars in about two
        /// thirds of the bays (static), one taxi absorbable per row. Reserves its footprint.</summary>
        private void CarPark(CampaignContext ctx, string name, Rect area, int rows)
        {
            Material asphalt = Mat(AlienKit.Kit, "DockAlloy", Hex(0x2E3550), 0.35f, 0.2f);
            Material kerb = Mat(AlienKit.Kit, "Kerb", Hex(0xC8D5EA), 0.45f, 0.3f);
            Material line = Glow(AlienKit.Kit, "DockLine", Hex(0x3D8BFF), 1.2f);
            var pm = new ProcMesh();
            float y = GroundY + 0.02f;
            using (pm.At(new Vector3(area.center.x, y, area.center.y)))
            {
                pm.Extrude(kerb, ProcMesh.RoundedRect(area.width + 0.5f, area.height + 0.5f, 1.2f, 3), 0.06f);
                pm.Extrude(asphalt, ProcMesh.RoundedRect(area.width, area.height, 1f, 3), 0.07f);
            }

            // bays: rows run along Z, each bay 2.6 m wide (Z) and 5 m deep (X); a 6 m aisle between row pairs
            var random = new CampaignRandom(Seed + name.Length);
            float rowDepth = 5f;
            int carIndex = 0;
            for (int row = 0; row < rows; row++)
            {
                float x = area.xMin + 0.5f + rowDepth * 0.5f + row * (rowDepth + 3.2f); // bay row, then a 3.2 m aisle
                if (x + rowDepth * 0.5f > area.xMax)
                {
                    break;
                }

                bool facePlusX = row % 2 == 0;
                for (float z = area.yMin + 0.8f; z + 2.6f <= area.yMax - 0.5f; z += 2.6f)
                {
                    using (pm.At(new Vector3(x, y + 0.075f, z)))
                    {
                        pm.Box(line, new Vector3(rowDepth, 0.01f, 0.1f));
                    }

                    if (random.Chance(0.65f))
                    {
                        // hover vehicles: two of every three bays hold an absorbable parked hover car, the rest a static
                        // traffic model; all are modelled facing +Z, turned into the bay
                        GameObject car = carIndex % 3 == 2 ? _alien.Vehicles[carIndex % 4] : AP("ParkedHover_" + (carIndex % 2));
                        Vector2 at = new Vector2(x, z + 1.3f);
                        if (ctx.IsFree(at, 1.2f) && ctx.NodeDistance(at) > 4f)
                        {
                            ctx.Place(car, at, facePlusX ? 90f : -90f, "Districts/CarParks/" + name, 1.2f);
                        }

                        carIndex++;
                    }
                }

                using (pm.At(new Vector3(x, y + 0.075f, area.yMax - 0.5f - ((area.height - 1.3f) % 2.6f))))
                {
                    pm.Box(line, new Vector3(rowDepth, 0.01f, 0.1f));
                }
            }

            Surface(ctx, "CarPark_" + name, pm);
            for (float x = area.xMin + 0.8f; x < area.xMax; x += 1.6f)
            {
                for (float z = area.yMin + 0.8f; z < area.yMax; z += 1.6f)
                {
                    ctx.Reserve(new Vector2(x, z), 0.9f);
                }
            }
        }

        // ------------------------------------------------------------------ building rows

        /// <summary>A row of buildings along one side of a street, every one facing the street with its front a fixed
        /// setback behind the sidewalk (yard for houses, a strip for shops). side +1 = the street's left (seen walking
        /// from its first point), -1 = right. from / to in metres along the street (to &lt;= 0 counts from the end).
        /// Spots that clash with a street, a node or another building are skipped quietly.</summary>
        private int Row(CampaignContext ctx, string district, IList<Vector2> streetPoints, float streetHalf, float side, float from, float to,
            List<GameObject> prefabs, string cycleKey, bool houses, float gap = 1.2f)
        {
            List<Vector2> line = Dense(streetPoints, 0.5f);
            float length = Length(line);
            if (to <= 0f)
            {
                to += length;
            }

            int placed = 0, guard = 0;
            float s = from;
            while (s < to && guard++ < 200)
            {
                GameObject prefab = Next(cycleKey, prefabs);
                if (prefab == null)
                {
                    continue;
                }

                Bounds b = Bounds(prefab);
                float width = b.size.x;
                if (s + width > to)
                {
                    break;
                }

                var (p, tangent, left) = Along(line, s + width * 0.5f);
                Vector2 facing = -left * side;
                float offset = streetHalf + 2.75f + (houses ? 1.4f : 0.4f) + b.max.z;
                Vector2 centre = p + left * side * offset;
                GameObject go = houses ? House(ctx, district, prefab, centre, facing, b.max.z) : Building(ctx, district, prefab, centre, facing, 1f, 2.4f, false);
                if (go != null)
                {
                    placed++;
                    s += width + gap;
                }
                else
                {
                    s += 1.5f;
                }
            }

            return placed;
        }

        private List<GameObject> Kit(params string[] names)
        {
            var list = new List<GameObject>();
            foreach (string n in names)
            {
                GameObject go = A(n) ?? _alien.Houses.Find(p => p.name.EndsWith("_" + n)) ?? _alien.Shops.Find(p => p.name.EndsWith("_" + n))
                    ?? D(n) ?? _kit.Special.Find(p => p.name.EndsWith(n)) ?? _kit.Shops.Find(p => p.name.EndsWith(n)) ?? _kit.Houses.Find(p => p.name.EndsWith(n));
                if (go != null)
                {
                    list.Add(go);
                }
            }

            return list;
        }

        // ------------------------------------------------------------------ DISTRICT G: the circus (Necro Signal Plaza)

        private void SignalPlaza(CampaignContext ctx)
        {
            // ALIEN SIGNAL NEXUS PLAZA: the signal tower with orbiting rings and a hologram crown, holo pillars and info
            // pylons round the inner ring, tech benches and alien planters, drones hovering over the plaza.
            const string d = "CityCenter";
            GameObject tower = ctx.Place(_kit.SignalTower, Landmark, 0f, "Districts/" + d, 5.2f);
            float towerTop = tower != null ? Bounds(_kit.SignalTower).max.y : 11f;
            ctx.Place(A("NexusRings"), Landmark, 0f, "Districts/" + d, 0f);
            ctx.Place(A("NexusHologram"), Landmark, 0f, "Districts/" + d, 0f, towerTop + 0.3f);
            for (int i = 0; i < 8; i++)
            {
                float a = (22.5f + i * 45f) * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Put(ctx, d, A("AlienPlanter"), Landmark + dir * 6.6f, -a * Mathf.Rad2Deg, 1.1f);
                Put(ctx, d, AP("TechBench"), Landmark + dir * 8.6f, Face(-dir), 0.6f);
            }

            foreach (float deg in new[] { 45f, 135f, 225f, 315f })
            {
                Put(ctx, d, A("HoloPillar_" + (deg < 180f ? 0 : 1)), Circus + Dir(deg) * 13f, Face(-Dir(deg)), 0.9f);
            }

            foreach (float deg in new[] { 20f, 160f, 200f, 340f })
            {
                Put(ctx, d, A("InfoPylon"), Circus + Dir(deg) * 11.4f, Face(-Dir(deg)), 0.4f);
            }

            // hijacked holo boards at the back (facing the camera), energy pylons on the cross axis, cafe pods in front
            Building(ctx, d, A("HoloAd_Hijacked"), Circus + new Vector2(-12.5f, -4.5f), Vector2.right);
            Building(ctx, d, A("HoloAd_Hijacked"), Circus + new Vector2(-12.5f, 4.5f), Vector2.right);
            Building(ctx, d, D("EnergyPylon"), Circus + new Vector2(0f, -11.8f), Vector2.right, 1f, 2.4f, false);
            Building(ctx, d, D("EnergyPylon"), Circus + new Vector2(0f, 11.8f), Vector2.right, 1f, 2.4f, false);
            foreach (Vector2 c in new[] { Circus + new Vector2(11.5f, -5.5f), Circus + new Vector2(11.5f, 5.5f) })
            {
                Put(ctx, d, AP("PicnicPod"), c, 0f, 0.9f);
                for (int k = 0; k < 3; k++)
                {
                    float a = (30f + k * 120f) * Mathf.Deg2Rad;
                    Vector2 o = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 1.5f;
                    Put(ctx, d, AP("TechBench"), c + o, Face(-o), 0.5f);
                }
            }

            // drones hovering over the plaza (dynamic rotor, no collider)
            foreach (float deg in new[] { 70f, 250f })
            {
                ctx.Place(A("HoverDrone"), Circus + Dir(deg) * 9.5f, deg, "Districts/" + d, 0f, 4.2f);
            }
        }

        // ------------------------------------------------------------------ DISTRICT D: City Hospital (top-left corner)

        private void Hospital(CampaignContext ctx)
        {
            // XENO MEDICAL RESEARCH CENTER: the hospital, a scanner arch at the entrance, recovery capsules, bio tanks,
            // med bots, hover shuttles in the ambulance bay, a hover dock, the antenna and the gate checkpoint.
            const string d = "Hospital";
            Building(ctx, d, A("XenoMedical"), new Vector2(-28.8f, -63f), Vector2.right);
            Building(ctx, d, A("ScannerArch"), new Vector2(-28.8f, -53.4f), Vector2.right, 1f, 2.4f, false);
            Put(ctx, d, AP("MedShuttle"), new Vector2(-20f, -52.4f), 0f, 1.5f, 0.3f);
            Put(ctx, d, AP("MedShuttle"), new Vector2(-25.5f, -52.4f), 0f, 1.5f, 0.3f);
            Put(ctx, d, AP("HoverGurney"), new Vector2(-23f, -50.6f), 90f, 0.6f, 0.3f);

            string[] kit = { "MedPod", "MedPod", "BioTank", "OxygenCells", "MedBot", "BioTank" };
            for (int i = 0; i < kit.Length; i++)
            {
                Put(ctx, d, AP(kit[i]), new Vector2(-34.5f + (i % 4) * 0.95f, -52.6f + (i / 4) * 0.9f), 0f, 0.4f, 0.4f);
            }

            foreach (Vector2 at in new[] { new Vector2(-36.5f, -56.5f), new Vector2(-36.5f, -59.5f) })
            {
                Building(ctx, d, A("RecoveryCapsule"), at, Vector2.right, 1f, 2.4f, false);
            }

            Put(ctx, d, A("CommAntenna"), new Vector2(-36f, -66f), 0f, 0.8f);
            Put(ctx, d, A("HoverDock"), new Vector2(-22f, -70f), 0f, 1.6f, 0.4f);
            CarPark(ctx, "Hospital", new Rect(-45f, -71f, 9f, 15f), 1);
            Building(ctx, d, A("Checkpoint"), new Vector2(-40.5f, -52.5f), Vector2.right, 1f, 2.4f, false);
            Put(ctx, d, AP("MedBot"), new Vector2(-31f, -50.8f), 180f, 0.4f, 0.3f);
        }

        // ------------------------------------------------------------------ Quarantine checkpoint + North Market (top centre)

        private void Quarantine(CampaignContext ctx)
        {
            // QUARANTINE CHECKPOINT: the emergency response camp of the alien city - field hospital pods, recovery
            // capsules, a security checkpoint, Necro warning signs, hover barriers, evacuation pods, a drone dock.
            const string d = "Quarantine";
            Vector2[] north = Streets[2].Points;
            var pods = Kit("RecoveryCapsule");
            Row(ctx, d, north, Streets[2].Half, 1f, 24f, -6f, pods, "podL", false, 2.6f);
            for (int row = 0; row < 2; row++)
            {
                for (int i = 0; i < 3; i++)
                {
                    GameObject model = (row + i) % 2 == 0 ? A("HydroDome") : A("BioLab");
                    if ((row + i) % 2 == 0)
                    {
                        continue; // domes are too big for the camp; keep the labs and fill the gaps with capsules below
                    }

                    Building(ctx, d, model, new Vector2(-70f + i * 6.5f, -25f - row * 7f), Vector2.right, 1f, 2.4f, false);
                }
            }

            foreach (Vector2 at in new[] { new Vector2(-70f, -25f), new Vector2(-57f, -25f), new Vector2(-63.5f, -32f) })
            {
                Building(ctx, d, A("RecoveryCapsule"), at + new Vector2(0f, -1.4f), Vector2.right, 1f, 2.4f, false);
                Building(ctx, d, A("RecoveryCapsule"), at + new Vector2(0f, 1.4f), Vector2.right, 1f, 2.4f, false);
            }

            Building(ctx, d, A("Checkpoint"), new Vector2(-72f, -9.5f), Vector2.left, 1f, 2.4f, false);
            Building(ctx, d, A("NecroWarning"), new Vector2(-55f, -20f), Vector2.right, 1f, 2.4f, false);
            Building(ctx, d, A("NecroWarning"), new Vector2(-64f, -40f), Vector2.down, 1f, 2.4f, false);
            Put(ctx, d, A("CommAntenna"), new Vector2(-73.5f, -21f), 90f, 0.8f);
            Put(ctx, d, A("DroneDock"), new Vector2(-73.5f, -38f), 90f, 0.6f);
            Put(ctx, d, AP("EvacPod"), new Vector2(-60f, -45f), 0f, 1.6f, 0.4f);
            Put(ctx, d, AP("EvacPod"), new Vector2(-66f, -46.5f), 15f, 1.6f, 0.4f);
            Put(ctx, d, A("EnergyHub"), new Vector2(-70f, -14f), 0f, 1.4f, 0.4f);

            // the old empty grey lot on the other side of North Avenue: the Orbit Mall + hover dock + kiosks
            Building(ctx, "Commercial", A("OrbitMall"), new Vector2(-66.5f, 26.5f), Vector2.right);
            CarPark(ctx, "Mall", new Rect(-56.8f, 15.5f, 14f, 8.5f), 2);
            Building(ctx, "Commercial", A("HoloKiosk_1"), new Vector2(-53.5f, 31.5f), Vector2.right, 1f, 2.4f, false);
            foreach (Vector2 at in new[] { new Vector2(-55.5f, 35f), new Vector2(-52f, 29f) })
            {
                Put(ctx, "Commercial", A("AlienPlanter"), at, 0f, 1.0f);
            }

            Put(ctx, "Commercial", A("HoloAd_0"), new Vector2(-58f, 36f), Face(Vector2.right), 0.5f);

            for (int i = 0; i < 6; i++)
            {
                Put(ctx, d, AP("QuarantineBarrier"), new Vector2(-54f, -6f + i * 2.4f), 0f, 0.6f);
            }
        }

        // ------------------------------------------------------------------ DISTRICT A: Residential (left)

        private void Residential(CampaignContext ctx)
        {
            const string d = "Residential";
            // NOVA RESIDENTIAL QUARTER: compact pods (capsule / dome / twin pod) on the narrow blocks, the full set
            // (modular apartment, elevated pod, spiral roof, villa) where the block is deep enough
            var compact = Kit("Capsule", "Dome", "TwinPod", "Capsule2", "Dome2");
            var mixed = Kit("Capsule", "Modular", "Dome", "Elevated", "Spiral", "TwinPod", "Villa", "Capsule2", "Modular", "Dome2");
            Vector2 spawn = Circus + Dir(225f) * 79f, circusEntry = Circus + Dir(225f) * 27f;
            int n = 0;
            n += Row(ctx, d, new[] { spawn, circusEntry }, RoadWidth * 0.5f, -1f, 22f, -3f, mixed, "houseA", true);      // along the NW boulevard
            n += Row(ctx, d, Streets[6].Points, Streets[6].Half, 1f, 7f, -4f, mixed, "houseB", true);                        // Hospital Road, east side
            n += Row(ctx, d, Streets[4].Points, Streets[4].Half, -1f, 7f, -5f, mixed, "houseC", true);                     // West Street, west side
            n += Row(ctx, d, Streets[4].Points, Streets[4].Half, 1f, 7f, -5f, compact, "houseD", true);                      // West Street, east side
            n += Row(ctx, d, Streets[8].Points, Streets[8].Half, 1f, 6f, -6f, compact, "houseE", true);                      // Maple Street, north side
            n += Row(ctx, d, Streets[8].Points, Streets[8].Half, -1f, 6f, -6f, mixed, "houseF", true);                       // Maple Street, south side
            n += Row(ctx, d, new[] { Circus + Dir(315f) * 42f, new Vector2(17.7f, -58f) }, RoadWidth * 0.5f, -1f, 5f, -4f, compact, "houseG", true); // left street, lower leg
            n += Row(ctx, d, Streets[6].Points, Streets[6].Half, -1f, 7f, -4f, compact, "houseH", true);                       // Hospital Road, west side
            n += Row(ctx, d, new[] { new Vector2(-46f, -RingHalfZ), new Vector2(17f, -RingHalfZ) }, RingHalfWidth, 1f, 2f, -2f, mixed, "houseI", true); // facing the ring road (south edge)
            n += Infill(ctx, d, Zone.Residential, compact, "houseJ");
            foreach (var (back, facing, right) in _backyards)
            {
                switch (_houseCount++ % 3)
                {
                    case 0:
                        Building(ctx, d, A("PodShed"), back + right * 1.5f, facing, 1f, 2.4f, false);
                        break;
                    case 1:
                        Put(ctx, d, A("TreeBulb"), back, ctx.Random.Range(0f, 360f), 1.3f, 0.4f);
                        break;
                    default:
                        Put(ctx, d, A("TreeStar"), back, ctx.Random.Range(0f, 360f), 1.3f, 0.4f);
                        Put(ctx, d, AP("GardenDrone"), back + right * 1.6f, ctx.Random.Range(0f, 360f), 0.35f, 0.4f);
                        break;
                }
            }

            ctx.Report.Add("Residential: " + n + " alien houses in rows facing the streets.");
        }

        /// <summary>Fills street-front gaps the rows skipped (a node ring or a street tree broke the run): scans a 2 m
        /// grid of the district, keeps spots whose front lies 3.5-6.5 m behind the asphalt, faces the nearest street
        /// (snapped to 90 degrees so lots stay square) and tries a house there. Interior lots are never used.</summary>
        private int Infill(CampaignContext ctx, string d, Zone zone, List<GameObject> prefabs, string cycleKey)
        {
            int placed = 0;
            float half = RoadWidth * 0.5f;
            for (float x = -80f; x <= 20f; x += 2f)
            {
                for (float z = -80f; z <= 80f; z += 2f)
                {
                    var p = new Vector2(x, z);
                    if (ZoneAt(p) != zone || ctx.NodeDistance(p) < 7f)
                    {
                        continue;
                    }

                    GameObject prefab = Next(cycleKey, prefabs);
                    Bounds b = Bounds(prefab);
                    // direction to the nearest street: minus the gradient of the road distance
                    float dx = ctx.RoadDistance(p + Vector2.right * 0.5f) - ctx.RoadDistance(p - Vector2.right * 0.5f);
                    float dz = ctx.RoadDistance(p + Vector2.up * 0.5f) - ctx.RoadDistance(p - Vector2.up * 0.5f);
                    Vector2 toStreet = -new Vector2(dx, dz);
                    if (toStreet.sqrMagnitude < 1e-4f)
                    {
                        continue;
                    }

                    toStreet = Mathf.Abs(toStreet.x) > Mathf.Abs(toStreet.y) ? new Vector2(Mathf.Sign(toStreet.x), 0f) : new Vector2(0f, Mathf.Sign(toStreet.y));
                    float front = ctx.RoadDistance(p + toStreet * b.max.z) - half;
                    if (front < 3.5f || front > 6.5f)
                    {
                        continue;
                    }

                    if (House(ctx, d, prefab, p, toStreet, b.max.z) != null)
                    {
                        placed++;
                    }
                }
            }

            return placed;
        }

        /// <summary>House + front yard: picket fence either side of the path, mailbox at the gate, garden gnome and a
        /// flower bed - all facing the street. front = pivot-to-porch distance.</summary>
        private GameObject House(CampaignContext ctx, string d, GameObject prefab, Vector2 centre, Vector2 facing, float front)
        {
            GameObject house = Building(ctx, d, prefab, centre, facing, 1f, 2.4f, false);
            if (house == null)
            {
                return null;
            }

            Vector2 right = new Vector2(facing.y, -facing.x);
            Vector2 gate = centre + facing * (front + 0.75f); // alien doors are on the centre line
            foreach (float s in new[] { -1f, 1f })
            {
                ctx.TryPlace(A("EnergyFence"), gate + right * s * 2.4f, Face(facing), "Districts/" + d + "/Fences", 0.3f, RoadWidth * 0.5f + 0.5f, 3.2f, 12f);
            }

            Put(ctx, d, AP("HoloMailbox"), gate + right * 1.1f - facing * 0.3f, Face(facing), 0.25f, 0.4f);
            Put(ctx, d, AP("EnergyCell"), centre + facing * (front + 0.3f) - right * 2.5f, Face(facing), 0.25f, 0.4f);

            // backyard (dressed after ALL rows are placed, so a yard never steals the next row's plot)
            Bounds b = Bounds(prefab);
            _backyards.Add((centre - facing * (-b.min.z + 2.3f), facing, right));

            return house;
        }

        // ------------------------------------------------------------------ DISTRICT F: Commercial (north market + east)

        private void Commercial(CampaignContext ctx)
        {
            // NEON ORBIT MARKET: six alien shop types (tech, food, UFO parts, robots, energy cells, holo cinema) in rows,
            // holo kiosks on Market Lane, the Orbit Market Hall on the square, holo ads and a delivery drone dock.
            const string d = "Commercial";
            var shops = new List<GameObject>(_alien.Shops);
            Vector2[] north = Streets[2].Points;
            int n = 0;
            n += Row(ctx, d, north, Streets[2].Half, 1f, 5f, 23f, shops, "shopN1", false);   // North Market, both sides of North Avenue
            n += Row(ctx, d, north, Streets[2].Half, -1f, 5f, 23f, shops, "shopN2", false);

            // east: shops face the right zombie street (camera side), more along Market Lane and East Street
            Vector2[] rightLeg = { Circus + Dir(45f) * 36f, new Vector2(13.5f, 60f) };
            n += Row(ctx, d, rightLeg, RoadWidth * 0.5f, 1f, 3f, -2f, Kit("Shop_2", "Shop_0", "FoodKiosk", "Shop_3"), "shopE", false, 1.6f);
            n += Row(ctx, d, Streets[9].Points, Streets[9].Half, 1f, 5f, -5f, shops, "shopM1", false);
            n += Row(ctx, d, Streets[9].Points, Streets[9].Half, -1f, 5f, -5f, shops, "shopM2", false);
            n += Row(ctx, d, Streets[5].Points, Streets[5].Half, -1f, 7f, -5f, Kit("HoloKiosk_0", "Shop_1", "HoloKiosk_1", "Shop_4", "HoloKiosk_2", "Shop_5"), "stall", false, 1.4f);
            Building(ctx, d, A("OrbitMarketHall"), new Vector2(0f, 66f), Vector2.up, 1f, 2.4f, false);
            Put(ctx, d, A("HoloAd_1"), new Vector2(-8f, 62f), Face(Vector2.up), 0.5f);
            Put(ctx, d, A("DroneDock"), new Vector2(8f, 62f), 0f, 0.6f);
            Put(ctx, d, A("EnergyHub"), new Vector2(-6f, 72f), 0f, 1.4f, 0.4f);
            ctx.Report.Add("Commercial: " + n + " alien shops / kiosks in rows facing the streets.");
        }

        // ------------------------------------------------------------------ DISTRICT B: Central Park (bottom left)

        private void Park(CampaignContext ctx)
        {
            // CELESTIAL BIO-PARK: the pond stays (organic water), observation deck, tech statue, energy fountain, a
            // crystal garden, park gates, orb lamps and tech benches on the paths, alien tree groves, crystal beds,
            // picnic pods, energy hedges.
            const string d = "CityPark";
            if (Building(ctx, d, D("Pond"), PondCentre, Vector2.right) != null)
            {
                ctx.Place(D("WoodBridge"), PondCentre, 0f, "Districts/" + d, 0f, 0f, 1.3f);
            }

            Building(ctx, d, A("ObservationDeck"), new Vector2(71f, -66f), new Vector2(-0.7f, 0.7f));
            Building(ctx, d, A("TechStatue"), new Vector2(30.5f, -46f), Vector2.right);
            Building(ctx, d, A("EnergyFountain"), new Vector2(21f, -17f), Vector2.right);
            Building(ctx, d, A("CrystalRock_2"), new Vector2(35.5f, -51.5f), Vector2.up, 1f, 2.4f, false);
            Building(ctx, d, A("PodShed"), new Vector2(76f, -70f), Vector2.left, 1f, 2.4f, false);
            Building(ctx, d, A("Shop_1"), new Vector2(14f, -10f), Vector2.up, 1f, 2.4f, false);
            Building(ctx, d, A("FoodKiosk"), new Vector2(29f, -10.5f), Vector2.up, 1f, 2.4f, false);
            Building(ctx, d, A("ParkGate"), new Vector2(22f, -62f), Vector2.right, 1f, 2.4f, false);
            Building(ctx, d, A("ParkGate"), new Vector2(54f, -20f), new Vector2(-0.6f, 0.8f), 1f, 2.4f, false);

            // crystal garden round the statue
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f * Mathf.Deg2Rad;
                Put(ctx, d, A("CrystalRock_" + (i % 3)), new Vector2(30.5f, -46f) + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 5.5f, i * 60f, 1.0f);
            }

            foreach (Vector2[] path in ParkPaths)
            {
                List<Vector2> line = Dense(path, 1f);
                float length = Length(line);
                int i = 0;
                for (float s = 3f; s < length - 1f; s += 7.5f, i++)
                {
                    var (p, tangent, left) = Along(line, s);
                    float side = i % 2 == 0 ? 1f : -1f;
                    Put(ctx, d, i % 3 == 2 ? AP("TechBench") : A("StreetLampOrb"), p + left * side * 1.8f, Face(-left * side), 0.45f);
                }
            }

            Vector2[] groves =
            {
                new Vector2(26f, -34f), new Vector2(36f, -52f), new Vector2(26f, -70f), new Vector2(46f, -70f), new Vector2(56f, -30f),
                new Vector2(74f, -40f), new Vector2(74f, -22f), new Vector2(54f, -64f), new Vector2(66f, -18f), new Vector2(50f, -46f),
            };
            string[] parkTrees = { "TreeSpiral", "TreeBulb", "TreeStar", "TreeCrystal" };
            for (int i = 0; i < groves.Length; i++)
            {
                for (int k = 0; k < 3; k++)
                {
                    float a = (k * 120f + i * 37f) * Mathf.Deg2Rad;
                    Vector2 at = groves[i] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 2.3f;
                    if (ParkPathDistance(at) > 2.2f)
                    {
                        Put(ctx, d, A(parkTrees[(i + k) % parkTrees.Length]), at, ctx.Random.Range(0f, 360f), 1.3f);
                    }
                }
            }

            foreach (Vector2 at in new[] { new Vector2(33f, -40f), new Vector2(28f, -52f), new Vector2(58f, -40f), new Vector2(70f, -58f), new Vector2(60f, -22f) })
            {
                Put(ctx, d, A("CrystalBed"), at, ctx.Random.Range(0f, 180f), 1.1f);
            }

            foreach (Vector2 at in new[] { new Vector2(40f, -64f), new Vector2(34f, -71f), new Vector2(60f, -70f) })
            {
                Put(ctx, d, AP("PicnicPod"), at, 90f, 1.0f);
                Put(ctx, d, AP("LightOrb"), at + new Vector2(1.5f, 0.6f), 0f, 0.3f);
            }

            foreach (Vector2 at in new[] { new Vector2(56f, -38f), new Vector2(56f, -62f), new Vector2(72f, -38f), new Vector2(72f, -62f) })
            {
                Put(ctx, d, A("EnergyHedge"), at, 90f, 1.4f);
            }

            Put(ctx, d, AP("MaintenanceBot"), new Vector2(44f, -60f), 40f, 0.5f);
            Put(ctx, d, AP("MaintenanceBot"), new Vector2(62f, -34f), 200f, 0.5f);
        }

        // ------------------------------------------------------------------ DISTRICT C: Playground (bottom right)

        private void Playground(CampaignContext ctx)
        {
            // GALAXY FUN PARK
            const string d = "Playground";
            // zone A (inside the right street's U): holo playground, jump pads, planet model, hover riders
            Building(ctx, d, A("HoloPlayground"), new Vector2(25.5f, 48f), Vector2.right);
            Building(ctx, d, A("JumpPad"), new Vector2(30f, 38.5f), Vector2.up);
            Building(ctx, d, A("PlanetModel"), new Vector2(22.5f, 37.5f), Vector2.right);
            Building(ctx, d, A("AntiGravSwing"), new Vector2(28.8f, 52.6f), Vector2.right, 1f, 2.4f, false);
            Put(ctx, d, AP("HoverRider_0"), new Vector2(30.5f, 45f), 90f, 0.4f);
            Put(ctx, d, AP("HoverRider_1"), new Vector2(30.5f, 47.5f), 60f, 0.4f);

            // zone B: anti-grav swings, jump pads, a second holo playground
            Building(ctx, d, A("AntiGravSwing"), new Vector2(57.5f, 61f), Vector2.right);
            Building(ctx, d, A("AntiGravSwing"), new Vector2(66f, 61f), Vector2.right);
            Building(ctx, d, A("JumpPad"), new Vector2(56f, 51f), Vector2.right, 1f, 2.4f, false);
            Building(ctx, d, A("JumpPad"), new Vector2(60f, 51f), Vector2.right, 1f, 2.4f, false);
            Building(ctx, d, A("HoloPlayground"), new Vector2(67.5f, 53f), Vector2.down, 1f, 2.4f, false);
            Building(ctx, d, A("FunGate"), new Vector2(61.5f, 55f), Vector2.right, 1f, 2.4f, false);
            Put(ctx, d, AP("HoverRider_0"), new Vector2(56f, 55.5f), 90f, 0.4f);
            Put(ctx, d, AP("HoverRider_1"), new Vector2(68f, 58f), 60f, 0.4f);

            // zone C: the gravity wheel, the food kiosk, a hover cart
            Building(ctx, d, A("GravityWheel"), new Vector2(66f, 26f), Vector2.up);
            Building(ctx, d, A("FoodKiosk"), new Vector2(58f, 38.5f), Vector2.right);
            Put(ctx, d, AP("HoverCart"), new Vector2(73f, 33f), 0f, 0.7f);
            Put(ctx, d, A("HoloAd_1"), new Vector2(72f, 42f), Face(Vector2.left), 0.5f);

            foreach (var (centre, h) in RubberZones)
            {
                for (int side = 0; side < 4; side++)
                {
                    bool alongX = side < 2;
                    float sign = side % 2 == 0 ? -1f : 1f;
                    float span = alongX ? h.y : h.x;
                    for (float t = -span + 2f; t <= span - 1.5f; t += 3.2f)
                    {
                        if (Mathf.Abs(t) < 1.8f)
                        {
                            continue; // entrance gap in the middle of each side
                        }

                        Vector2 at = alongX ? new Vector2(centre.x + sign * (h.x + 0.6f), centre.y + t) : new Vector2(centre.x + t, centre.y + sign * (h.y + 0.6f));
                        ctx.TryPlace(A("LightFence"), at, alongX ? 0f : 90f, "Districts/" + d + "/Fences", 0.4f, RoadWidth * 0.5f + 0.5f, 3.4f, 12f);
                    }
                }
            }

            // entrance plaza by Signal Avenue: fun gate, food kiosk, balloon orbs
            Building(ctx, d, A("FunGate"), new Vector2(16f, 18.5f), Vector2.up, 1f, 2.4f, false);
            Building(ctx, d, A("FoodKiosk"), new Vector2(16f, 12f), Vector2.right);
            foreach (Vector2 at in new[] { new Vector2(10f, 9f), new Vector2(22f, 8.5f), new Vector2(20f, 16f) })
            {
                Put(ctx, d, AP("BalloonOrbs"), at, 0f, 0.4f);
            }
        }

        // ------------------------------------------------------------------ DISTRICT E: Urban Farm (top right)

        private void Farm(CampaignContext ctx)
        {
            // XENOGEN HYDROPONIC FARM: a hero hydro dome, a second dome, the bio lab, nutrient tank, atmosphere
            // processor, hydroponic towers, glowing hydro beds, crystal orchard, fruit pod field, mist pylons.
            const string d = "UrbanFarm";
            Building(ctx, d, A("HydroDome"), new Vector2(-40f, 49f), Vector2.right);
            Building(ctx, d, A("BioLab"), new Vector2(-40f, 64f), Vector2.right);
            Building(ctx, d, A("NutrientTank"), new Vector2(-27f, 68f), Vector2.right);
            Building(ctx, d, A("AtmosProcessor"), new Vector2(-19.5f, 68f), Vector2.right);
            Building(ctx, d, A("HydroTower"), new Vector2(-46f, 70f), Vector2.right, 1f, 2.4f, false);
            Building(ctx, d, A("HydroTower"), new Vector2(-34f, 70.5f), Vector2.right, 1f, 2.4f, false);
            foreach (float x in new[] { -42.5f, -40f, -37.5f })
            {
                Put(ctx, d, A("MistPylon"), new Vector2(x, 40.8f), 0f, 0.4f, 0.3f);
            }

            Building(ctx, d, A("ScannerArch"), new Vector2(-45.5f, 40.5f), Vector2.right, 1f, 2.4f, false);
            Put(ctx, d, A("EnergyHub"), new Vector2(-48f, 58f), 0f, 1.4f, 0.4f);

            for (int row = 0; row < 8; row++)
            {
                for (int col = 0; col < 2; col++)
                {
                    Building(ctx, d, A("HydroBed_" + ((row + col) % 3)), new Vector2(-29.5f + col * 6.4f, 40f + row * 2.7f), Vector2.up, 1f, 2.4f, false);
                }
            }

            // crystal orchard + fruit pod field between the ring road and Farm Road
            for (int i = 0; i < 4; i++)
            {
                Put(ctx, d, A("TreeCrystal"), new Vector2(-58f, 55f + i * 4.5f), ctx.Random.Range(0f, 360f), 1.0f);
            }

            for (int i = 0; i < 20; i++)
            {
                Vector2 at = new Vector2(-70f + (i % 4) * 2.3f, 64.5f + (i / 4) * 1.6f);
                Put(ctx, d, AP(i % 3 == 0 ? "FruitPod_0" : "FruitPod_1"), at, ctx.Random.Range(0f, 360f), 0.35f, 0.4f);
            }

            string[] labFront = { "SporeSack", "SporeSack", "NutrientCrate_0", "NutrientCrate_1", "NutrientCrate_2", "SampleJar" };
            for (int i = 0; i < labFront.Length; i++)
            {
                Put(ctx, d, AP(labFront[i]), new Vector2(-34.5f + (i % 2) * 1.3f, 61f + i * 1.2f), 0f, 0.45f);
            }

            for (int i = 0; i < 4; i++)
            {
                ctx.TryPlace(A("FieldFence"), new Vector2(-31f + i * 3.2f, 72.5f), 0f, "Districts/" + d + "/Fences", 0.3f, RoadWidth * 0.5f + 0.4f, 3.2f, 12f);
            }

            Put(ctx, d, AP("MaintenanceBot"), new Vector2(-24f, 44f), 120f, 0.5f);
        }

        // ------------------------------------------------------------------ Signal Avenue (circus -> base)

        private void Avenue(CampaignContext ctx)
        {
            // SIGNAL AVENUE: alien trees between the avenue BuildNodes, holo pillars at the plaza end, lane studs
            const string d = "Avenue";
            int t = 0;
            for (float x = 13f; x <= 41f; x += 5.5f, t++)
            {
                foreach (float z in new[] { -6.4f, 6.4f })
                {
                    Put(ctx, d, A(t % 2 == 0 ? "TreeSpiral" : "TreeBulb"), new Vector2(x, z), ctx.Random.Range(0f, 360f), 1.0f, 0.3f);
                }
            }

            foreach (float z in new[] { -7.2f, 7.2f })
            {
                Put(ctx, d, A("HoloPillar_0"), new Vector2(10f, z), Face(new Vector2(0f, -z)), 0.9f, 0.3f);
                Put(ctx, d, A("InfoPylon"), new Vector2(44f, z), Face(new Vector2(0f, -z)), 0.4f, 0.3f);
            }

            foreach (Vector2 at in new[] { new Vector2(-52f, 0f), new Vector2(-42f, 0f) })
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    Put(ctx, "Commercial", A("HoloAd_" + (side < 0f ? 0 : 1)), at + new Vector2(0f, side * 6.2f), Face(new Vector2(0f, -side)), 0.5f, 0.3f); // across the North Market
                }
            }
        }

        // ------------------------------------------------------------------ residents (ambient alien pedestrians)

        /// <summary>Alien residents walking the city: round the plaza, along the avenues and district streets (back and
        /// forth on the inner sidewalk lane), round the pond and the playground. Reuses the BaseWorld walker prefabs
        /// (baked ~10k-tri meshes, walk clip in place), one AmbientPedestrianRoute per path, no colliders, Default
        /// layer, never absorbable, never on the zombie asphalt.</summary>
        private void Pedestrians(CampaignContext ctx)
        {
            string[] prefabs = { "Alien1", "Alien2", "Alien5", "Alien6" };
            var walkers = new List<GameObject>();
            foreach (string name in prefabs)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Base/AmbientNpc/" + name + ".prefab");
                if (go != null)
                {
                    walkers.Add(go);
                }
            }

            if (walkers.Count == 0)
            {
                ctx.Report.Add("WARNING: no alien walker prefabs found - residents skipped.");
                return;
            }

            int total = 0, routes = 0;
            void Route(string name, List<Vector2> path, bool loop, int count)
            {
                if (path.Count < 2 || count <= 0)
                {
                    return;
                }

                Transform holder = ctx.Group("Residents/" + name);
                var points = new Vector3[path.Count];
                for (int i = 0; i < path.Count; i++)
                {
                    points[i] = new Vector3(path[i].x, ctx.Ground(path[i]) + 0.05f, path[i].y);
                }

                float length = Length(path) + (loop ? Vector2.Distance(path[path.Count - 1], path[0]) : 0f);
                var transforms = new Transform[count];
                var animators = new Animator[count];
                var starts = new float[count];
                var dirs = new int[count];
                for (int w = 0; w < count; w++)
                {
                    GameObject prefab = walkers[(total + w) % walkers.Count];
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder);
                    go.name = "Resident_" + prefab.name;
                    go.transform.localScale = Vector3.one * 0.85f;
                    foreach (MonoBehaviour behaviour in go.GetComponents<MonoBehaviour>())
                    {
                        if (behaviour is AlienDefense.Base.Ambient.AlienPatrolNpc)
                        {
                            Object.DestroyImmediate(behaviour, true);
                        }
                    }

                    foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
                    {
                        t.gameObject.layer = 0;
                    }

                    transforms[w] = go.transform;
                    animators[w] = go.GetComponentInChildren<Animator>(true);
                    starts[w] = length * (w + ctx.Random.Range(0.1f, 0.6f)) / count;
                    dirs[w] = loop ? (routes % 2 == 0 ? 1 : -1) : (w % 2 == 0 ? 1 : -1);
                    var (p, tangent, _) = Along(path, Mathf.Min(starts[w], Length(path)));
                    go.transform.SetPositionAndRotation(new Vector3(p.x, ctx.Ground(p) + 0.05f, p.y), Quaternion.LookRotation(new Vector3(tangent.x, 0f, tangent.y) * dirs[w]));
                }

                holder.gameObject.AddComponent<AmbientPedestrianRoute>().Configure(points, loop, transforms, animators, starts, dirs, 1.0f);
                total += count;
                routes++;
            }

            // round the plaza (a loop inside the circus, between the benches and the street)
            var plaza = new List<Vector2>();
            for (int i = 0; i < 36; i++)
            {
                plaza.Add(Circus + Dir(i * 10f) * 9.2f);
            }

            Route("PlazaLoop", plaza, true, 6);

            // inner sidewalk lane of the avenues and district streets (back and forth)
            int[] streets = { 2, 3, 4, 5, 6, 7, 8, 9 };
            int[] counts = { 3, 2, 2, 2, 1, 1, 1, 1 };
            for (int k = 0; k < streets.Length; k++)
            {
                Street s = Streets[streets[k]];
                foreach (float side in new[] { -1f, 1f })
                {
                    List<Vector2> line = Dense(s.Points, 1f);
                    var lane = new List<Vector2>();
                    float length = Length(line);
                    for (float d = 6f; d < length - 5f; d += 2f)
                    {
                        var (p, tangent, left) = Along(line, d);
                        Vector2 at = p + left * side * (s.Half + 0.75f);
                        if (CampaignLevelBuilder.RoadDistance(at) > RoadWidth * 0.5f + 0.6f) // never on the zombie asphalt
                        {
                            lane.Add(at);
                        }
                        else if (lane.Count > 0)
                        {
                            break;
                        }
                    }

                    Route(s.Name.Replace(" ", "") + (side > 0f ? "_L" : "_R"), lane, false, counts[k]);
                }
            }

            // round the pond and along the park's south walk, round playground zone B
            var pond = new List<Vector2>();
            for (int i = 0; i < 32; i++)
            {
                float a = i * Mathf.PI * 2f / 32f;
                pond.Add(PondCentre + new Vector2(Mathf.Cos(a) * 6.4f, Mathf.Sin(a) * 9.6f));
            }

            Route("PondLoop", pond, true, 4);
            Route("ParkWalk", Dense(ParkPaths[0], 1f), false, 2);
            var zone = RubberZones[1];
            Route("PlaygroundLoop", new List<Vector2>
            {
                zone.centre + new Vector2(-zone.half.x - 1.4f, -zone.half.y - 1.4f), zone.centre + new Vector2(zone.half.x + 1.4f, -zone.half.y - 1.4f),
                zone.centre + new Vector2(zone.half.x + 1.4f, zone.half.y + 1.4f), zone.centre + new Vector2(-zone.half.x - 1.4f, zone.half.y + 1.4f),
            }, true, 3);

            ctx.Report.Add("Residents: " + total + " alien pedestrians on " + routes + " walking routes (AmbientPedestrianRoute, no colliders).");
        }

        /// <summary>Alien skyline on three edges of the terrain (behind the spawns and along both sides): six tower
        /// types in a staggered double row (the back row further out, so heights overlap instead of forming a wall),
        /// a floating billboard every fifth front slot. Tall buildings stay out of the play area.</summary>
        private void Skyline(CampaignContext ctx)
        {
            // Height rhythm instead of a wall: each slot gets its own scale (0.6-1.25), front-row slots are 14 m apart
            // with a low "pod" scale every third one, the back row sits 11 m further out and is taller, so the
            // silhouettes overlap in depth. Deterministic (seeded) so a rebuild gives the same skyline.
            var sky = new List<GameObject>(_alien.Skyline);
            var random = new CampaignRandom(Seed + 911);
            Rect t = TerrainRect;
            int slot = 0;
            void Front(Vector2 at, float yaw)
            {
                GameObject model = slot % 6 == 5 ? A("SkyBillboard") : Next("sky", sky);
                float scale = model == A("SkyBillboard") ? 1f : (slot % 3 == 1 ? random.Range(0.55f, 0.7f) : random.Range(0.8f, 1.05f));
                ctx.Place(model, at, yaw, "Skyline", 0f, 0f, scale);
                slot++;
            }

            void Back(Vector2 at, float yaw)
            {
                ctx.Place(Next("skyBack", sky), at, yaw, "Skyline", 0f, 0f, random.Range(1.0f, 1.3f));
            }

            for (float z = t.yMin + 7f; z < t.yMax - 5f; z += 14f)
            {
                Front(new Vector2(t.xMin + 6f, z), 90f);
                Back(new Vector2(t.xMin - 6f, z + 7f), 90f);
            }

            foreach (float side in new[] { -1f, 1f })
            {
                for (float x = t.xMin + 20f; x < RingMaxX + 10f; x += 14f)
                {
                    Front(new Vector2(x, side * (t.yMax - 6f)), side > 0f ? 180f : 0f);
                    Back(new Vector2(x + 7f, side * (t.yMax + 6f)), side > 0f ? 180f : 0f);
                }
            }

            ctx.Report.Add("Skyline: " + slot + " front-row slots (alien towers + billboards) and a staggered back row on three edges.");
        }

        // ------------------------------------------------------------------ monorail (elevated loop round the city)

        /// <summary>Elevated alien monorail: a loop outside the ring road, 8 m above the ground (never over a zombie
        /// street), rail + pylons as one static mesh, two stations, two trains driven by AmbientTrafficLoop.</summary>
        private void Monorail(CampaignContext ctx)
        {
            const float railY = 8f, cornerR = 14f;
            float xMin = RingMinX - 8.5f, xMax = RingMaxX + 8.5f, zHalf = RingHalfZ + 8.5f;
            var loop = new List<Vector2>();
            void Corner(Vector2 centre, float a0, float a1)
            {
                for (int i = 0; i <= 6; i++)
                {
                    float a = Mathf.Lerp(a0, a1, i / 6f) * Mathf.Deg2Rad;
                    loop.Add(centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * cornerR);
                }
            }

            Corner(new Vector2(xMin + cornerR, -zHalf + cornerR), 180f, 270f);
            Corner(new Vector2(xMax - cornerR, -zHalf + cornerR), 270f, 360f);
            Corner(new Vector2(xMax - cornerR, zHalf - cornerR), 0f, 90f);
            Corner(new Vector2(xMin + cornerR, zHalf - cornerR), 90f, 180f);
            List<Vector2> dense = Dense(new List<Vector2>(loop) { loop[0] }, 2f);

            Material rail = Mat(AlienKit.Kit, "RailAlloy", Hex(0x4C5B7E), 0.5f, 0.4f);
            Material glow = Glow(AlienKit.Kit, "RailGlow", Hex(0x36DCEC), 1.8f);
            Material pylon = Mat(AlienKit.Kit, "RailPylon", Hex(0xC8D5EA), 0.5f, 0.3f);
            var pm = new ProcMesh();
            float y = GroundY;
            var path = new List<Vector3>();
            var glowPath = new List<Vector3>();
            foreach (Vector2 p in dense)
            {
                path.Add(new Vector3(p.x, y + railY, p.y));
                glowPath.Add(new Vector3(p.x, y + railY + 0.3f, p.y));
            }

            pm.Tube(rail, path, 0.32f, 8, false);
            pm.Tube(glow, glowPath, 0.06f, 5, false);
            int pylons = 0;
            for (float s = 0f; s < Length(dense); s += 12f)
            {
                var (p, tangent, left) = Along(dense, s);
                if (ctx.RoadDistance(p) < RoadWidth * 0.5f + 1.5f)
                {
                    continue; // never a pylon on asphalt
                }

                using (pm.At(new Vector3(p.x, y, p.y)))
                {
                    pm.Cylinder(pylon, 0.7f, 0.45f, railY - 0.3f, 8);
                    using (pm.At(new Vector3(0f, railY - 0.9f, 0f)))
                    {
                        pm.BevelBox(rail, new Vector3(1.6f, 0.4f, 1.6f), 0.1f);
                    }

                    using (pm.At(new Vector3(0f, 1.0f, 0f)))
                    {
                        pm.Cylinder(glow, 0.72f, 0.72f, 0.12f, 8);
                    }
                }

                pylons++;
            }

            Surface(ctx, "Monorail", pm);
            ctx.Place(A("MonoStation"), new Vector2(xMin + 0.4f, -30f), 90f, "Skyline/Stations", 0f);
            ctx.Place(A("MonoStation"), new Vector2(xMin + 0.4f, 34f), 90f, "Skyline/Stations", 0f);

            var points = new Vector3[dense.Count - 1];
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = new Vector3(dense[i].x, y + railY + 0.35f, dense[i].y);
            }

            float length = 0f;
            for (int i = 0; i < points.Length; i++)
            {
                length += Vector3.Distance(points[i], points[(i + 1) % points.Length]);
            }

            Transform holder = ctx.Group("Traffic/Monorail");
            var trains = new Transform[2];
            var starts = new float[2];
            for (int c = 0; c < 2; c++)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(A("MonoTrain"), holder);
                trains[c] = go.transform;
                starts[c] = length * (c * 0.5f + 0.1f);
                go.transform.position = points[0];
            }

            holder.gameObject.AddComponent<AmbientTrafficLoop>().Configure(points, trains, starts, 9f, 0);
            ctx.Report.Add("Monorail: " + length.ToString("F0") + " m elevated loop, " + pylons + " pylons, 2 stations, 2 trains at " + railY + " m.");
        }

        // ------------------------------------------------------------------ Necro storytelling (infected ground)

        /// <summary>Purple Necro signal stains near the spawn gates and behind the plaza: flat emissive splats (one
        /// static mesh), crystal spikes rising from the bigger ones. The city stays bright; the stains say where the
        /// invasion comes from.</summary>
        private void NecroStains(CampaignContext ctx)
        {
            Material stain = Mat(AlienKit.Kit, "NecroStain", Hex(0x4A2A80), 0.3f, 0f, Hex(0x8A5CFF) * 0.9f);
            Material core = Glow(AlienKit.Kit, "NecroStainCore", Hex(0xB14CFF), 2.2f);
            var pm = new ProcMesh();
            float y = GroundY + 0.018f;
            var random = new CampaignRandom(Seed + 404);
            int stains = 0, spikes = 0;
            var spots = new List<(Vector2 at, float size)>();
            for (int r = 0; r < Routes.Length; r++)
            {
                if (r == CentreRoute)
                {
                    continue;
                }

                for (float s = 4f; s < 26f; s += 5.5f)
                {
                    var (p, tangent, left) = ctx.AlongRoute(r, s);
                    foreach (float side in new[] { -1f, 1f })
                    {
                        spots.Add((p + left * side * random.Range(3.6f, 6.5f), random.Range(1.0f, 2.2f)));
                    }
                }
            }

            foreach (float deg in new[] { 160f, 175f, 190f, 205f })
            {
                spots.Add((Circus + Dir(deg) * random.Range(16.5f, 18.5f), random.Range(0.9f, 1.6f)));
            }

            foreach (var (at, size) in spots)
            {
                if (ctx.NodeDistance(at) < 4.5f || ctx.RoadDistance(at) < RoadWidth * 0.5f + 0.4f)
                {
                    continue;
                }

                using (pm.At(new Vector3(at.x, y, at.y), new Vector3(0f, random.Range(0f, 360f), 0f)))
                {
                    pm.Cylinder(stain, size, size, 0.012f, 7, false);
                    using (pm.At(new Vector3(size * 0.3f, 0.012f, 0f)))
                    {
                        pm.Cylinder(core, size * 0.35f, size * 0.35f, 0.01f, 6, false);
                    }

                    for (int k = 0; k < 3; k++)
                    {
                        float a = (k * 120f + random.Range(0f, 60f)) * Mathf.Deg2Rad;
                        using (pm.At(new Vector3(Mathf.Cos(a) * size * 1.1f, 0f, Mathf.Sin(a) * size * 1.1f)))
                        {
                            pm.Cylinder(stain, size * 0.35f, size * 0.35f, 0.012f, 6, false);
                        }
                    }
                }

                stains++;
                if (size > 1.7f && ctx.IsFree(at, 1.2f))
                {
                    ctx.Place(A("NecroSpike"), at, random.Range(0f, 360f), "Districts/Necro", 1.0f);
                    spikes++;
                }
            }

            Surface(ctx, "NecroStains", pm);
            ctx.Report.Add("Necro storytelling: " + stains + " infected stains near the spawns and behind the plaza, " + spikes + " signal spikes.");
        }

        // ------------------------------------------------------------------ district plots (absorbable props)

        private sealed class PlotTheme
        {
            public string Name;
            public string[] Keys;
            public float Along, Across, Yaw;

            public PlotTheme(string name, float along, float across, float yaw, params string[] keys)
            {
                Name = name;
                Along = along;
                Across = across;
                Yaw = yaw;
                Keys = keys;
            }
        }

        /// <summary>Absorbable props as TIDY THEMED PLOTS (the Level 2/3 rule: never a random scatter). PlotPlanner
        /// packs the free ground behind the sidewalks with axis-aligned rectangles separated by walkways; each plot is
        /// filled in rows with a theme that belongs to its district (pumpkin rows on the farm, gift boxes at the
        /// playground, medical supplies by the hospital, stock crates behind the shops...). Park lawns, the plaza, paths,
        /// rubber play areas and the pond stay open on purpose.</summary>
        private void DistrictPlots(CampaignContext ctx, int target)
        {
            var themes = new Dictionary<Zone, PlotTheme[]>
            {
                [Zone.Farm] = new[]
                {
                    new PlotTheme("FruitPodRows", 0.95f, 0.95f, 0f, "FruitPod_1", "FruitPod_1", "FruitPod_0"),
                    new PlotTheme("NutrientCrates", 0.8f, 0.75f, 0f, "NutrientCrate_0", "NutrientCrate_1", "NutrientCrate_2"),
                    new PlotTheme("SporeYard", 1.35f, 0.95f, 0f, "SporeSack"),
                    new PlotTheme("Samples", 0.7f, 0.65f, 0f, "SampleJar", "BioTank"),
                },
                [Zone.Playground] = new[]
                {
                    new PlotTheme("Gifts", 0.75f, 0.75f, 0f, "GiftCapsule_0", "GiftCapsule_1"),
                    new PlotTheme("Toys", 0.95f, 0.85f, 0f, "GlowBall", "ToyBot", "GlowBall"),
                    new PlotTheme("Balloons", 1.25f, 1.2f, 0f, "BalloonOrbs"),
                    new PlotTheme("Riders", 1.35f, 1.05f, 0f, "HoverRider_0", "HoverRider_1"),
                },
                [Zone.Hospital] = new[]
                {
                    new PlotTheme("MedSupply", 1.0f, 0.7f, 0f, "MedPod", "MedPod", "OxygenCells"),
                    new PlotTheme("BioTanks", 1.0f, 0.95f, 0f, "BioTank", "MedBot"),
                },
                [Zone.Quarantine] = new[]
                {
                    new PlotTheme("Barricade", 2.3f, 1.2f, 0f, "QuarantineBarrier"),
                    new PlotTheme("Supply", 0.95f, 0.9f, 0f, "CargoPod", "MedPod", "QuantumContainer"),
                    new PlotTheme("Cells", 0.85f, 0.85f, 0f, "EnergyCell", "BioTank"),
                },
                [Zone.Residential] = new[]
                {
                    new PlotTheme("Garden", 1.1f, 1.0f, 0f, "GlowTuft_0", "GardenDrone", "GlowTuft_2"),
                    new PlotTheme("Cells", 0.95f, 1.0f, 0f, "WastePod", "EnergyCell"),
                    new PlotTheme("Bikes", 0.9f, 2.0f, 90f, "HoverBike"),
                },
                [Zone.Commercial] = new[]
                {
                    new PlotTheme("Stock", 0.9f, 0.85f, 0f, "CargoPod", "QuantumContainer", "CargoPod"),
                    new PlotTheme("Carts", 0.9f, 1.15f, 90f, "HoverCart"),
                    new PlotTheme("Vending", 1.15f, 1.2f, 0f, "VendingPod", "DeliveryDrone", "VendingPod"),
                    new PlotTheme("Terrace", 1.0f, 1.0f, 0f, "TechBench", "PicnicPod", "TechBench"),
                },
                [Zone.Plaza] = new[]
                {
                    new PlotTheme("Orbs", 1.15f, 1.15f, 0f, "LightOrb"),
                    new PlotTheme("Terrace", 1.0f, 1.0f, 0f, "TechBench", "PicnicPod", "TechBench"),
                    new PlotTheme("Terminals", 0.85f, 0.9f, 0f, "DataTerminal", "WastePod", "NeonBollard"),
                },
                [Zone.Park] = new[]
                {
                    new PlotTheme("Shards", 0.8f, 0.8f, 0f, "CrystalShard"),
                    new PlotTheme("Orbs", 1.1f, 1.0f, 0f, "LightOrb"),
                    new PlotTheme("BikeRack", 0.9f, 2.0f, 90f, "HoverBike"),
                },
            };

            float half = RoadWidth * 0.5f;
            bool Free(Vector2 p)
            {
                if (!ctx.InsidePlay(p, 2f))
                {
                    return false;
                }

                Zone zone = ZoneAt(p);
                if (zone == Zone.Base || zone == Zone.Lot || !themes.ContainsKey(zone))
                {
                    return false;
                }

                if (ctx.RoadDistance(p) < half + 2.95f || RingDistance(p) < RingHalfWidth + 2.8f || ctx.NodeDistance(p) < 4.6f
                    || Vector2.Distance(p, Landmark) < 11f || !ctx.IsFree(p, 0.3f))
                {
                    return false;
                }

                if (zone == Zone.Park)
                {
                    Vector2 pd = p - PondCentre;
                    if (ParkPathDistance(p) < 1.6f || (pd.x * pd.x) / (5.6f * 5.6f) + (pd.y * pd.y) / (8.8f * 8.8f) < 1f
                        || Vector2.Distance(p, new Vector2(71f, -66f)) < 5.5f || Vector2.Distance(p, new Vector2(30.5f, -46f)) < 3.5f
                        || Vector2.Distance(p, new Vector2(21f, -17f)) < 4.5f)
                    {
                        return false; // paths, pond shore, gazebo, statue and fountain surroundings stay open
                    }
                }

                return true;
            }

            // flower ring round every BuildNode (Level 2/3 rule): absorbable pot plants on the node's grass pad
            foreach (Vector2 node in BuildNodes)
            {
                for (int k = 0; k < 10; k++)
                {
                    float a = (k * 36f + 18f) * Mathf.Deg2Rad;
                    Vector2 at = node + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 3.5f;
                    if (ctx.RoadDistance(at) > half + 2.9f && ctx.IsFree(at, 0.4f))
                    {
                        ctx.Place(AP(k % 2 == 0 ? "LightOrb" : "CrystalShard"), at, k * 37f, "Districts/NodeRings", 0.4f);
                    }
                }
            }

            var planner = new PlotPlanner(1.0f, 0.5f);
            Rect area = PlayBounds;
            planner.Pack(area, new Vector2(4.2f, 2.6f), 0.8f, Free, 0);
            planner.Pack(area, new Vector2(3.0f, 1.9f), 0.6f, Free, 1);
            planner.Pack(area, new Vector2(2.0f, 1.4f), 0.5f, Free, 2);
            planner.Pack(area, new Vector2(1.4f, 1.0f), 0.5f, Free, 3);

            var themeIndex = new Dictionary<Zone, int>();
            var perTheme = new Dictionary<string, int>();
            int plots = 0;
            foreach (PlotPlanner.Plot plot in planner.Plots)
            {
                if (ctx.AbsorbableCount >= target)
                {
                    break;
                }

                Zone zone = ZoneAt(plot.Center);
                if (!themes.TryGetValue(zone, out PlotTheme[] options))
                {
                    continue;
                }

                themeIndex.TryGetValue(zone, out int t);
                themeIndex[zone] = t + 1;
                PlotTheme theme = options[t % options.Length];
                int nx = Mathf.Max(1, Mathf.FloorToInt((plot.Size.x - 0.5f) / theme.Along) + 1);
                int ny = Mathf.Max(1, Mathf.FloorToInt((plot.Size.y - 0.5f) / theme.Across) + 1);
                nx = Mathf.Min(nx, Mathf.FloorToInt(plot.Size.x / theme.Along));
                ny = Mathf.Min(ny, Mathf.FloorToInt(plot.Size.y / theme.Across));
                if (nx < 1 || ny < 1)
                {
                    continue;
                }

                for (int j = 0; j < ny; j++)
                {
                    for (int i = 0; i < nx; i++)
                    {
                        string key = theme.Keys[(i + j) % theme.Keys.Length];
                        GameObject prefab = AnyProp(key);
                        if (prefab == null)
                        {
                            continue;
                        }

                        Vector2 local = new Vector2(PlotPlanner.RowOffset(i, nx, theme.Along), PlotPlanner.RowOffset(j, ny, theme.Across));
                        Vector2 at = PlotPlanner.ToWorld(plot, local);
                        float yaw = PlotPlanner.ToWorldYaw(plot, theme.Yaw) + (PlotPlanner.Hash(plot.Index, i * 31 + j) - 0.5f) * 14f;
                        ctx.Place(prefab, at, yaw, "Districts/" + zone + "/Plots", 0.3f);
                    }
                }

                perTheme.TryGetValue(theme.Name, out int n);
                perTheme[theme.Name] = n + 1;
                plots++;
            }

            var parts = new List<string>();
            foreach (var pair in perTheme)
            {
                parts.Add(pair.Key + " " + pair.Value);
            }

            ctx.Report.Add("District plots: " + plots + " tidy themed plots (" + string.Join(", ", parts) + ").");
        }

        // ------------------------------------------------------------------ menu

        [MenuItem("AlienDefense/Campaign/Build Level 04 - Neon Quarantine")]
        public static void BuildFromMenu()
        {
            CampaignLevelBuilder.Build(new Level04Recipe());
        }
    }
}
