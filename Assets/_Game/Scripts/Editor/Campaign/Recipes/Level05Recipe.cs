using System.Collections.Generic;
using System.Linq;
using AlienDefense.Enemies;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static AlienDefense.EditorTools.Campaign.CampaignAssets;

namespace AlienDefense.EditorTools.Campaign
{
    /// <summary>Campaign Level 05 - ABYSSAL NEXUS, the lost alien underwater city (2026-11-19).
    ///
    /// Layout (world frame as every campaign level: screen up = -X, screen right = +Z, the base at the bottom):
    /// FIVE independent enemy lanes from five districts converge on one base target at (70, 0); they never cross and
    /// keep >= 13 m apart until the last ~18 m where they enter the base forecourt side by side.
    ///   0 Lane_A_Coral       top-left   - long winding coral passage (residential district)
    ///   1 Lane_B_Research    top-centre - square turns through the research district
    ///   2 Lane_C_Neon        top-right  - the commerce district's neon boulevards
    ///   3 Lane_D_Industrial  left side  - trench loop through the submarine works
    ///   4 Lane_E_Abyssal     right side - past the glowing abyss rift (the final boss lane)
    /// Each district is the area nearest its lane (Voronoi), so a lane always walks through its own district.
    ///
    /// Gameplay data (ConfigureData): 1380 s (23:00) of continuous invasion in six phases with per-lane windows
    /// (pace, caps, types), three mini bosses (7:00 / 12:00 / 17:00), then the final boss on lane E with an escort
    /// (the boss fight fills the last ~2 minutes, so a run lasts ~25 min at x1). Mechanics (Dress): current surges,
    /// three pressure stations, the multi-lane defence alert. Dressing in Level05Recipe.Dress.cs.</summary>
    public sealed partial class Level05Recipe : CampaignLevelRecipe
    {
        public override int Level => 5;
        public override string DisplayName => "The Lost Atlantis";

        public const int LaneA = 0, LaneB = 1, LaneC = 2, LaneD = 3, LaneE = 4;
        private static readonly string[] LaneNames = { "Lane_A_Coral", "Lane_B_Research", "Lane_C_Neon", "Lane_D_Industrial", "Lane_E_Abyssal" };
        public static readonly string[] LaneLabels = { "Lane A - Coral Passage", "Lane B - Research Pipeline", "Lane C - Neon Highway",
            "Lane D - Industrial Trench", "Lane E - Abyssal Rift" };

        private static readonly Vector2 BasePoint = new Vector2(70f, 0f);
        private const float CornerRadius = 5f;

        private static List<Vector2> Corners(int lane)
        {
            switch (lane)
            {
                case LaneA:
                    return new List<Vector2> { new(-86, -50), new(-70, -58), new(-52, -50), new(-50, -30), new(-30, -24), new(-18, -40), new(0, -44),
                        new(8, -26), new(28, -24), new(44, -14), new(56, -8), BasePoint };
                case LaneB:
                    return new List<Vector2> { new(-86, -4), new(-60, -4), new(-60, 10), new(-35, 10), new(-35, -8), new(-10, -8), new(-10, 8),
                        new(15, 8), new(15, -4), new(40, -4), new(52, 0), BasePoint };
                case LaneC:
                    return new List<Vector2> { new(-86, 50), new(-64, 56), new(-58, 36), new(-38, 30), new(-28, 48), new(-6, 48), new(2, 30),
                        new(24, 26), new(40, 16), new(56, 8), BasePoint };
                case LaneD:
                    return new List<Vector2> { new(-24, -88), new(-4, -84), new(-8, -66), new(14, -62), new(20, -80), new(40, -82), new(50, -62),
                        new(48, -44), new(58, -32), new(60, -18), BasePoint };
                default:
                    return new List<Vector2> { new(-24, 88), new(-4, 84), new(-6, 64), new(16, 60), new(22, 78), new(44, 80), new(52, 60),
                        new(46, 44), new(58, 32), new(60, 18), BasePoint };
            }
        }

        private static Vector2[][] _routes;

        public override Vector2[][] Routes => _routes ??= Enumerable.Range(0, 5).Select(l => Level04Recipe.Fillet(Corners(l), CornerRadius)).ToArray();

        public override int BossRoute => LaneE;
        public override string RouteName(int route) => route >= 0 && route < LaneNames.Length ? LaneNames[route] : null;
        public override Vector2 BaseTarget => BasePoint;

        /// <summary>1024 (~0.22 m per texel): five lanes merge into one forecourt, and at 512 their stone edges stair-stepped.</summary>
        public override int AlphamapResolution => 1024;
        public override Vector2 PreviewFocus => new Vector2(0f, 0f);
        public override Rect PlayBounds => new Rect(-92f, -94f, 188f, 188f);
        public override Rect TerrainRect => new Rect(-114f, -114f, 228f, 228f);

        /// <summary>Flat sea floor in the play area; outside it rolling seabed ridges rise (up to ~13 m) so the camera
        /// never sees an edge.</summary>
        public override float Height(Vector2 p)
        {
            Rect b = PlayBounds;
            float dx = Mathf.Max(b.xMin - p.x, p.x - b.xMax, 0f), dz = Mathf.Max(b.yMin - p.y, p.y - b.yMax, 0f);
            float outside = Mathf.Sqrt(dx * dx + dz * dz);
            if (outside <= 0f)
            {
                return GroundY;
            }

            float ridge = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(outside / 14f));
            float noise = Mathf.PerlinNoise(p.x * 0.045f + 11f, p.y * 0.045f + 3f);
            return GroundY + ridge * (5f + 8f * noise);
        }

        // ------------------------------------------------------------------ districts

        public enum District
        {
            Coral,
            Research,
            Neon,
            Industrial,
            Abyssal,
        }

        private static List<List<Vector2>> _dense;

        private static List<List<Vector2>> DenseRoutes => _dense ??= _routesDense();

        private static List<List<Vector2>> _routesDense()
        {
            var list = new List<List<Vector2>>();
            for (int l = 0; l < 5; l++)
            {
                list.Add(CampaignLevelBuilder.Smooth(Level04Recipe.Fillet(Corners(l), CornerRadius), 1f));
            }

            return list;
        }

        /// <summary>The district of p = the lane whose centre line is nearest (each lane walks through its own district).</summary>
        public static District DistrictAt(Vector2 p, out float laneDistance)
        {
            int best = 0;
            laneDistance = float.MaxValue;
            for (int l = 0; l < 5; l++)
            {
                float d = CampaignLevelBuilder.DistanceToPolyline(p, DenseRoutes[l]);
                if (d < laneDistance)
                {
                    laneDistance = d;
                    best = l;
                }
            }

            return (District)best;
        }

        /// <summary>The abyss rift: a glowing fault running beside lane E's outer loop (east side of the map).</summary>
        private static readonly Vector2[] RiftLine = { new(-30f, 100f), new(-10f, 96f), new(14f, 92f), new(34f, 93f), new(58f, 90f), new(80f, 74f) };

        private static float RiftDistance(Vector2 p)
        {
            return CampaignLevelBuilder.DistanceToPolyline(p, new List<Vector2>(RiftLine));
        }

        // ------------------------------------------------------------------ build nodes

        private static Vector2[] _nodes;
        private static string[] _nodeNames;

        public override Vector2[] BuildNodes => _nodes ??= ComputeNodes(out _nodeNames);

        public override string BuildNodeName(int index)
        {
            if (_nodeNames == null)
            {
                _nodes = ComputeNodes(out _nodeNames);
            }

            return index >= 0 && index < _nodeNames.Length ? _nodeNames[index] : null;
        }

        private const float NodeOffset = 6.3f;   // from the lane centre: tower beside the road, never on it
        private const float NodeLaneClear = 5.6f;
        private const float NodeSpacing = 10.5f;

        /// <summary>Five or six nodes per lane, chosen from candidates 6.3 m off the centre line, preferring the inside
        /// of bends (a tower there covers the most road) and spots that also cover another lane; >= 5.6 m from EVERY
        /// lane, >= 10.5 m apart, >= 15 m from the base target, inside the play area. Plus two base-defence nodes on
        /// the forecourt flanks. Names: BuildNode_A1.. (lane letter + order along the lane), BuildNode_Base_L / _R.</summary>
        private static Vector2[] ComputeNodes(out string[] names)
        {
            var nodes = new List<Vector2>();
            var labels = new List<string>();
            var routes = DenseRoutes;
            Rect play = new Rect(-92f + 6f, -94f + 6f, 188f - 12f, 188f - 12f);
            int[] perLane = { 6, 6, 6, 5, 5 };
            string letters = "ABCDE";

            bool Valid(Vector2 c)
            {
                if (!play.Contains(c) || Vector2.Distance(c, BasePoint) < 15f)
                {
                    return false;
                }

                foreach (List<Vector2> line in routes)
                {
                    if (CampaignLevelBuilder.DistanceToPolyline(c, line) < NodeLaneClear)
                    {
                        return false;
                    }
                }

                foreach (Vector2 n in nodes)
                {
                    if (Vector2.Distance(n, c) < NodeSpacing)
                    {
                        return false;
                    }
                }

                return true;
            }

            for (int l = 0; l < 5; l++)
            {
                List<Vector2> line = routes[l];
                var cumulative = new float[line.Count];
                for (int i = 1; i < line.Count; i++)
                {
                    cumulative[i] = cumulative[i - 1] + Vector2.Distance(line[i - 1], line[i]);
                }

                float length = cumulative[line.Count - 1];
                var candidates = new List<(Vector2 p, float score, float s)>();
                for (int i = 2; i < line.Count - 2; i++)
                {
                    float s = cumulative[i];
                    if (s < 22f || s > length - 18f)
                    {
                        continue;
                    }

                    Vector2 tangent = (line[i + 1] - line[i - 1]).normalized;
                    Vector2 left = new Vector2(-tangent.y, tangent.x);
                    // signed curvature over +-6 m: positive = bending left
                    int a = Mathf.Max(0, i - 6), b = Mathf.Min(line.Count - 1, i + 6);
                    Vector2 ta = (line[i] - line[a]).normalized, tb = (line[b] - line[i]).normalized;
                    float bend = ta.x * tb.y - ta.y * tb.x;
                    foreach (float side in new[] { -1f, 1f })
                    {
                        Vector2 c = line[i] + left * side * NodeOffset;
                        float score = side * bend * 2.5f; // inside of the bend
                        // coverage: how much road (any lane) lies within 11 m (a typical tower range)
                        int covered = 0, other = 0;
                        for (int r = 0; r < routes.Count; r++)
                        {
                            foreach (Vector2 q in routes[r])
                            {
                                if ((q - c).sqrMagnitude < 121f)
                                {
                                    covered++;
                                    if (r != l)
                                    {
                                        other++;
                                    }
                                }
                            }
                        }

                        score += covered * 0.02f + Mathf.Min(other, 12) * 0.05f;
                        candidates.Add((c, score, s));
                    }
                }

                // spread along the lane: pick the best candidate in each of N equal arc segments, then fill
                int want = perLane[l];
                int placed = 0;
                float span = (length - 40f) / want;
                for (int k = 0; k < want; k++)
                {
                    float s0 = 22f + span * k, s1 = s0 + span;
                    foreach (var cand in candidates.Where(c => c.s >= s0 && c.s < s1).OrderByDescending(c => c.score))
                    {
                        if (Valid(cand.p))
                        {
                            nodes.Add(cand.p);
                            labels.Add("BuildNode_" + letters[l] + (placed + 1));
                            placed++;
                            break;
                        }
                    }
                }

                foreach (var cand in candidates.OrderByDescending(c => c.score))
                {
                    if (placed >= want)
                    {
                        break;
                    }

                    if (Valid(cand.p))
                    {
                        nodes.Add(cand.p);
                        labels.Add("BuildNode_" + letters[l] + (placed + 1));
                        placed++;
                    }
                }
            }

            // base defence: one node on each forecourt flank, 5.6-7.5 m from the nearest lane (inside tower range) and
            // covering as many of the converging lanes as possible
            foreach (float side in new[] { -1f, 1f })
            {
                Vector2 best = Vector2.zero;
                float bestScore = float.MinValue;
                for (float x = 38f; x <= 64f; x += 0.5f)
                {
                    for (float zAbs = 5f; zAbs <= 36f; zAbs += 0.5f)
                    {
                        var c = new Vector2(x, zAbs * side);
                        float nearest = routes.Min(line => CampaignLevelBuilder.DistanceToPolyline(c, line));
                        if (nearest > 7.5f || !Valid(c))
                        {
                            continue;
                        }

                        int lanesInRange = routes.Count(line => CampaignLevelBuilder.DistanceToPolyline(c, line) < 10f);
                        float score = lanesInRange * 10f - nearest - Mathf.Abs(Vector2.Distance(c, BasePoint) - 20f) * 0.3f;
                        if (score > bestScore)
                        {
                            bestScore = score;
                            best = c;
                        }
                    }
                }

                if (bestScore > float.MinValue)
                {
                    nodes.Add(best);
                    labels.Add(side < 0f ? "BuildNode_Base_L" : "BuildNode_Base_R");
                }
            }

            names = labels.ToArray();
            return nodes.ToArray();
        }

        // ------------------------------------------------------------------ ground

        public override GroundLayer[] Layers => new[]
        {
            // 2026-11-20 THE LOST ATLANTIS: the lanes are ancient stone pathways - weathered grey-green marble flagstones
            // inside a dark stone border (cool against the warm ivory sand, so the road reads from the high camera).
            new GroundLayer { Name = "TL_L05_AncientRoad", A = Hex(0xAFC1B8), B = Hex(0x8FA59B), Tile = 8f, Pattern = GroundPattern.Flagstone },
            new GroundLayer { Name = "TL_L05_RoadBorder", A = Hex(0x5A6C69), B = Hex(0x4A5A58), Tile = 3f, Pattern = GroundPattern.Tiles },
            new GroundLayer { Name = "TL_L05_IvorySand", A = Hex(0xDCCFAA), B = Hex(0xCABB92), Tile = 5f, Pattern = GroundPattern.Noise },
            new GroundLayer { Name = "TL_L05_SeaGrass", A = Hex(0x4C9468), B = Hex(0x3B7A55), Tile = 6f, Pattern = GroundPattern.Grass },
            new GroundLayer { Name = "TL_L05_CoralRubble", A = Hex(0xD99A8F), B = Hex(0xC2847C), Tile = 3f, Pattern = GroundPattern.Noise },
            new GroundLayer { Name = "TL_L05_MossRock", A = Hex(0x556863), B = Hex(0x3F4F4C), Tile = 4f, Pattern = GroundPattern.Rock },
            new GroundLayer { Name = "TL_L05_PaleGoldSand", A = Hex(0xE6D6A8), B = Hex(0xD3C08E), Tile = 6f, Pattern = GroundPattern.Noise },
            new GroundLayer { Name = "TL_L05_AncientPavers", A = Hex(0xD9C59A), B = Hex(0xC2AC7E), Tile = 3f, Pattern = GroundPattern.Pavers },
        };

        private static readonly float[] SplatMix = new float[8];

        // 0.5 m cache of the two nearest lanes over the terrain (the 1024 splat asks ~1M + AA samples; computing five
        // polyline distances per sample made the build crawl). Rebuilt once per editor session / domain reload.
        private const float DistrictCell = 0.5f;
        private static byte[,] _nearA, _nearB;
        private static float[,] _nearD1, _nearD2;

        private static void TwoNearestDistricts(Vector2 p, out District first, out float d1, out District second, out float d2)
        {
            Rect t = new Rect(-114f, -114f, 228f, 228f); // TerrainRect
            if (_nearA == null)
            {
                int n = Mathf.CeilToInt(t.width / DistrictCell) + 1;
                _nearA = new byte[n, n];
                _nearB = new byte[n, n];
                _nearD1 = new float[n, n];
                _nearD2 = new float[n, n];
                for (int iz = 0; iz < n; iz++)
                {
                    for (int ix = 0; ix < n; ix++)
                    {
                        ExactTwoNearest(new Vector2(t.xMin + ix * DistrictCell, t.yMin + iz * DistrictCell), out District fa, out float da, out District fb, out float db);
                        _nearA[iz, ix] = (byte)fa;
                        _nearB[iz, ix] = (byte)fb;
                        _nearD1[iz, ix] = da;
                        _nearD2[iz, ix] = db;
                    }
                }
            }

            int cx = Mathf.Clamp(Mathf.RoundToInt((p.x - t.xMin) / DistrictCell), 0, _nearA.GetLength(1) - 1);
            int cz = Mathf.Clamp(Mathf.RoundToInt((p.y - t.yMin) / DistrictCell), 0, _nearA.GetLength(0) - 1);
            first = (District)_nearA[cz, cx];
            second = (District)_nearB[cz, cx];
            d1 = _nearD1[cz, cx];
            d2 = _nearD2[cz, cx];
        }

        private static void ExactTwoNearest(Vector2 p, out District first, out float d1, out District second, out float d2)
        {
            int a = 0, b = 0;
            d1 = d2 = float.MaxValue;
            for (int l = 0; l < 5; l++)
            {
                float d = CampaignLevelBuilder.DistanceToPolyline(p, DenseRoutes[l]);
                if (d < d1)
                {
                    d2 = d1;
                    b = a;
                    d1 = d;
                    a = l;
                }
                else if (d < d2)
                {
                    d2 = d;
                    b = l;
                }
            }

            first = (District)a;
            second = (District)b;
        }

        /// <summary>Adds weight x the ground mix of one district at p (soft noise bands inside the district).</summary>
        private static void AddDistrictMix(District district, Vector2 p, float warp, float[] mix, float weight)
        {
            float Above(float threshold) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(threshold - 0.05f, threshold + 0.05f, warp));
            switch (district)
            {
                case District.Coral:
                {
                    float hi = Above(0.64f), lo = 1f - Above(0.36f);
                    mix[4] += hi * weight;
                    mix[3] += lo * weight;
                    mix[2] += Mathf.Max(0f, 1f - hi - lo) * weight;
                    break;
                }
                case District.Research:
                {
                    float t = Above(0.6f);
                    mix[6] += t * weight;
                    mix[7] += (1f - t) * weight; // Royal Atlantis: ancient pavers + pale gold sand
                    break;
                }
                case District.Neon:
                {
                    float t = Above(0.62f);
                    mix[2] += t * weight;
                    mix[3] += (1f - t) * weight; // Temple Gardens: sea grass + ivory sand
                    break;
                }
                case District.Industrial:
                {
                    float t = Above(0.5f);
                    mix[5] += t * weight;
                    mix[2] += (1f - t) * weight;
                    break;
                }
                default:
                {
                    float rift = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(20f + warp * 6f, 24f + warp * 6f, RiftDistance(p)));
                    float t = Above(0.55f);
                    mix[5] += (rift + (1f - rift) * (1f - t)) * weight;
                    mix[3] += (1f - rift) * t * weight; // Abyssal Sanctuary: moss rock, dark weed
                    break;
                }
            }
        }

        public override void Splat(Vector2 p, float roadDistance, float[] w)
        {
            for (int i = 0; i < w.Length; i++)
            {
                w[i] = 0f;
            }

            float edge = roadDistance - RoadWidth * 0.5f;
            float road = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, -0.12f, edge));
            float kerb = (1f - road) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.75f, 0.5f, edge));
            float rest = Mathf.Max(0f, 1f - road - kerb);
            w[0] = road;
            w[1] = kerb;
            if (rest <= 0f)
            {
                return;
            }

            float nodeDistance = float.MaxValue;
            foreach (Vector2 n in BuildNodes)
            {
                nodeDistance = Mathf.Min(nodeDistance, Vector2.Distance(p, n));
            }

            // soft bands (smoothstep over +-0.05 of the noise) instead of hard thresholds: no stair-stepped patch edges
            float warp = Mathf.PerlinNoise(p.x * 0.11f + 5f, p.y * 0.11f + 9f);
            float Above(float threshold) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(threshold - 0.05f, threshold + 0.05f, warp));
            float[] mix = SplatMix;
            System.Array.Clear(mix, 0, mix.Length);
            if (!PlayBounds.Contains(p))
            {
                float t = Above(0.62f); // the slopes fall away into the dark abyss
                mix[6] = t;
                mix[5] = 1f - t;
            }
            else
            {
                // the two nearest districts blend over a 3 m band round their (Voronoi) border: no hard seam
                TwoNearestDistricts(p, out District first, out float d1, out District second, out float d2);
                float own = 0.5f + 0.5f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((d2 - d1) / 3f));
                AddDistrictMix(first, p, warp, mix, own);
                if (own < 0.999f)
                {
                    AddDistrictMix(second, p, warp, mix, 1f - own);
                }
            }

            // sea-grass pads keep every node readable (soft rim 5.4 - 6.2 m)
            float pad = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5.4f, 6.2f, nodeDistance));
            for (int i = 0; i < w.Length; i++)
            {
                w[i] += rest * mix[i] * (1f - pad);
            }

            w[3] += rest * pad;
        }

        // ------------------------------------------------------------------ look (bright underwater, never murky)

        /// <summary>Underwater light: a warm-white sun (materials keep their own colours - no cyan wash), soft blue
        /// ambient, and DEPTH FOG tuned to the real gameplay camera (it sees the ground 19-36 m away): 4 % haze at the
        /// bottom of the screen, ~16 % at the top, the outer ridges and skyline fully dissolved into deep ocean blue.</summary>
        public override LevelSkySetup.Look Look => new LevelSkySetup.Look
        {
            Name = "Sky_Level05_Abyss",
            Source = "Assets/Fantasy Skybox FREE/Cubemaps/Classic/FS000_Night_01_Moonless.mat",
            Tint = new Color(0.12f, 0.36f, 0.52f, 0.5f),
            Exposure = 0.9f,
            Rotation = 0f,
            SunColor = new Color(1f, 0.95f, 0.86f),
            SunEuler = SunAngles,
            SunIntensity = 1.22f,
            AmbientSky = new Color(0.44f, 0.64f, 0.8f),
            AmbientEquator = new Color(0.34f, 0.5f, 0.62f),
            AmbientGround = new Color(0.2f, 0.24f, 0.34f),
            ReflectionIntensity = 0.4f,
            FogStart = 20f,
            FogEnd = 108f,
            FogTint = new Color(0.04f, 0.3f, 0.44f),
            FogTintAmount = 1f,
        };

        public static readonly Vector3 SunAngles = new Vector3(62f, 320f, 0f);

        /// <summary>Level 05's own colour grade (its own profile asset PP_Level05 - Levels 1-4 untouched): neutral
        /// colour filter (no cyan wash), a little contrast and saturation so coral / pearl / gold read, gentle aqua
        /// bloom on the bioluminescence and a deep-ocean vignette framing the view.</summary>
        public override void Post(VolumeProfile profile)
        {
            if (profile.TryGet(out Bloom bloom))
            {
                bloom.active = true;
                bloom.threshold.Override(0.95f);
                bloom.intensity.Override(0.9f);
                bloom.scatter.Override(0.65f);
                bloom.tint.Override(new Color(0.8f, 0.96f, 1f));
            }

            if (profile.TryGet(out ColorAdjustments color))
            {
                color.active = true;
                color.postExposure.Override(0f);
                color.contrast.Override(14f);
                color.saturation.Override(12f);
                color.colorFilter.Override(Color.white);
                color.hueShift.Override(0f);
            }

            if (profile.TryGet(out Vignette vignette))
            {
                vignette.active = true;
                vignette.color.Override(new Color(0.02f, 0.1f, 0.2f));
                vignette.intensity.Override(0.3f);
                vignette.smoothness.Override(0.5f);
                vignette.rounded.Override(false);
            }
        }

        // ------------------------------------------------------------------ gameplay data

        /// <summary>Invasion combat seconds before the final boss (23:00); the boss fight fills the last ~2 minutes.</summary>
        public const float InvasionSeconds = 1380f;
        public const int MaxAlive = 50;
        public const float MiniBoss1Time = 420f, MiniBoss2Time = 720f, MiniBoss3Time = 1020f;

        /// <summary>Current surges (combat seconds, lane): from phase 3 on, one lane at a time, never two in a row on the
        /// same lane.</summary>
        public static readonly (float time, int lane)[] Surges =
        {
            (560f, LaneB), (700f, LaneA), (860f, LaneC), (1000f, LaneD), (1160f, LaneE), (1260f, LaneB), (1340f, LaneC),
        };

        public override void ConfigureData(CampaignData d)
        {
            d.Definition.FindProperty("_enemyHealthMultiplier").floatValue = 1.2f;
            d.Definition.FindProperty("_maxAliveEnemies").intValue = MaxAlive;
            d.Definition.FindProperty("_baseMaxHealth").intValue = 100;

            Level05EnemySetup.EnsureAll(d.Report);
            EnemyDefinition drowned = Level05EnemySetup.Definition(Level05EnemySetup.Drowned);
            EnemyDefinition runner = Level05EnemySetup.Definition(Level05EnemySetup.Runner);
            EnemyDefinition coral = Level05EnemySetup.Definition(Level05EnemySetup.Coral);
            EnemyDefinition mutant = Level05EnemySetup.Definition(Level05EnemySetup.Mutant);
            EnemyDefinition tank = Level05EnemySetup.Definition(Level05EnemySetup.Tank);
            EnemyDefinition specter = Level05EnemySetup.Definition(Level05EnemySetup.Specter);

            SerializedObject inv = d.Invasion;
            inv.FindProperty("_bossCountdown").floatValue = InvasionSeconds;
            inv.FindProperty("_spawnIntervalStart").floatValue = 1.1f;
            inv.FindProperty("_spawnIntervalEnd").floatValue = 0.8f;
            inv.FindProperty("_packSizeMin").intValue = 2;
            inv.FindProperty("_packSizeMax").intValue = 3;
            inv.FindProperty("_packStagger").floatValue = 0.55f;
            inv.FindProperty("_maxAlivePerLane").intValue = 10;

            // Stream weights shape the mix INSIDE a window (each window lists the types it may field); unlocks keep
            // the tougher types out of the opening. Base damage on arrival: weak 1, armoured / shield 2, tank 3.
            SerializedProperty enemies = inv.FindProperty("_enemies");
            var stream = new (EnemyDefinition def, float start, float end, float unlock, int maxConsecutive, int damage)[]
            {
                (drowned, 30f, 20f, 0f, 3, 1), (runner, 18f, 16f, 0f, 3, 1), (coral, 10f, 16f, 240f, 2, 2),
                (mutant, 8f, 16f, 300f, 2, 2), (tank, 4f, 10f, 420f, 1, 3), (specter, 6f, 14f, 360f, 2, 1),
            };
            enemies.arraySize = stream.Length;
            for (int i = 0; i < stream.Length; i++)
            {
                SetEnemy(enemies.GetArrayElementAtIndex(i), stream[i].def, stream[i].start, stream[i].end, stream[i].unlock, stream[i].maxConsecutive, stream[i].damage);
            }

            EnemyDefinition[] weak = { drowned, runner };
            EnemyDefinition[] armour = { drowned, coral, mutant };
            EnemyDefinition[] swarm = { drowned, runner, specter };
            EnemyDefinition[] heavy = { drowned, coral, tank };
            EnemyDefinition[] deadly = { specter, mutant, tank, coral };
            EnemyDefinition[] all = { drowned, runner, coral, mutant, tank, specter };

            // Six phases. cap = enemies that lane may keep alive; interval = x the stream's pack interval (bigger =
            // quieter). Pressure moves between lanes (2 lanes hard, 1 armoured, 2 light) instead of all five at once,
            // except the climax. Sum of caps per phase: P1 6-15, P2 ~30, P3 ~32, P4 ~36, P5 ~45, P6 ~30 (+ minis/boss).
            var windows = new List<(string label, int lane, float start, float end, int cap, float interval, float mini, EnemyDefinition[] types)>
            {
                // PHASE 1 - THE AWAKENING (0:00-4:00): A from the start, B from 2:00, C at 4:00. Weak types, slow pace.
                ("P1 Awakening A", LaneA, 0f, 240f, 7, 2.2f, 1f, weak),
                ("P1 Awakening B", LaneB, 120f, 240f, 6, 2.6f, 1f, weak),
                // PHASE 2 - THE CITY BREACH (4:00-9:00): C at 4:00, D at 6:00, E at 8:00; first armour; mini boss 1 at 7:00.
                ("P2 Breach A", LaneA, 240f, 540f, 7, 1.8f, 1.6f, swarm),
                ("P2 Breach B", LaneB, 240f, 540f, 7, 1.9f, 1.6f, armour),
                ("P2 Breach C", LaneC, 240f, 540f, 7, 1.9f, 1.6f, swarm),
                ("P2 Breach D", LaneD, 360f, 540f, 6, 2.1f, 1.6f, heavy),
                ("P2 Breach E", LaneE, 480f, 540f, 5, 2.3f, 1.6f, deadly),
                // PHASE 3 - DEEP SEA INVASION (9:00-14:00): fast + armoured mixed; coordinated two-lane pushes that
                // swap halfway; mini boss 2 at 12:00 (lane B) with an armoured escort window.
                ("P3 Push A", LaneA, 540f, 690f, 10, 1.3f, 1.5f, swarm),
                ("P3 Push C", LaneC, 540f, 690f, 10, 1.3f, 1.5f, swarm),
                ("P3 Armour B", LaneB, 540f, 690f, 7, 1.8f, 1.5f, armour),
                ("P3 Light D", LaneD, 540f, 690f, 4, 2.6f, 1.5f, weak),
                ("P3 Light E", LaneE, 540f, 690f, 4, 2.6f, 1.5f, deadly),
                ("P3 Push B", LaneB, 690f, 840f, 9, 1.4f, 1.6f, armour),
                ("P3 Push D", LaneD, 690f, 840f, 9, 1.4f, 1.6f, heavy),
                ("P3 Push E", LaneE, 690f, 840f, 8, 1.5f, 1.6f, deadly),
                ("P3 Light A", LaneA, 690f, 840f, 4, 2.6f, 1.6f, weak),
                ("P3 Light C", LaneC, 690f, 840f, 4, 2.6f, 1.6f, swarm),
                // PHASE 4 - ABYSSAL EMERGENCY (14:00-19:00): surprise attacks from the industrial trench and the rift,
                // then the top three lanes; mini boss 3 at 17:00 (lane D).
                ("P4 Surprise D", LaneD, 840f, 990f, 11, 1.2f, 1.5f, heavy),
                ("P4 Surprise E", LaneE, 840f, 990f, 10, 1.25f, 1.5f, deadly),
                ("P4 Hold A", LaneA, 840f, 990f, 5, 2.0f, 1.5f, swarm),
                ("P4 Hold B", LaneB, 840f, 990f, 5, 2.0f, 1.5f, armour),
                ("P4 Hold C", LaneC, 840f, 990f, 5, 2.0f, 1.5f, swarm),
                ("P4 Storm A", LaneA, 990f, 1140f, 9, 1.3f, 1.7f, all),
                ("P4 Storm B", LaneB, 990f, 1140f, 9, 1.3f, 1.7f, armour),
                ("P4 Storm C", LaneC, 990f, 1140f, 9, 1.3f, 1.7f, swarm),
                ("P4 Hold D", LaneD, 990f, 1140f, 6, 1.9f, 1.7f, heavy),
                ("P4 Hold E", LaneE, 990f, 1140f, 5, 2.1f, 1.7f, deadly),
                // PHASE 5 - THE LAST DEFENSE (19:00-23:00): every lane at once, elite mixes - the climax (cap total 45).
                ("P5 Last Defense A", LaneA, 1140f, 1320f, 9, 1.1f, 1f, all),
                ("P5 Last Defense B", LaneB, 1140f, 1320f, 9, 1.1f, 1f, all),
                ("P5 Last Defense C", LaneC, 1140f, 1320f, 9, 1.1f, 1f, all),
                ("P5 Last Defense D", LaneD, 1140f, 1320f, 9, 1.15f, 1f, heavy),
                ("P5 Last Defense E", LaneE, 1140f, 1320f, 9, 1.15f, 1f, deadly),
                // PHASE 6 - FINAL ABYSSAL WAR (22:00-23:00 lead-in, then the boss): pressure eases so the boss entrance
                // reads; the boss + escort + minions carry the last two minutes.
                ("P6 Lead-in A", LaneA, 1320f, InvasionSeconds - 4f, 6, 1.6f, 1f, all),
                ("P6 Lead-in B", LaneB, 1320f, InvasionSeconds - 4f, 6, 1.6f, 1f, all),
                ("P6 Lead-in C", LaneC, 1320f, InvasionSeconds - 4f, 6, 1.6f, 1f, all),
                ("P6 Lead-in D", LaneD, 1320f, InvasionSeconds - 4f, 6, 1.6f, 1f, heavy),
                ("P6 Lead-in E", LaneE, 1320f, InvasionSeconds - 12f, 4, 2f, 1f, deadly),
            };

            SerializedProperty lanes = inv.FindProperty("_lanes");
            lanes.arraySize = windows.Count;
            for (int i = 0; i < windows.Count; i++)
            {
                var w = windows[i];
                SetLane(lanes.GetArrayElementAtIndex(i), w.label, w.lane, w.start, w.end, w.cap, w.interval, w.types);
                lanes.GetArrayElementAtIndex(i).FindPropertyRelative("MiniBossIntervalMultiplier").floatValue = w.mini;
            }

            // Mini bosses (HP = layers x a Normal zombie, shown as "xN"; none can be beamed; rank CC resistance):
            //  7:00 Coral Titan on lane A (the long coral passage, slow and tanky)
            // 12:00 Abyssal Research Mutant on lane B (balanced, with the P3 armour window as its escort)
            // 17:00 Deep Sea Guardian on lane D (the strongest before the boss)
            SerializedProperty minis = inv.FindProperty("_miniBosses");
            minis.arraySize = 3;
            SetMini(minis.GetArrayElementAtIndex(0), MiniBoss1Time, Level05EnemySetup.Definition(Level05EnemySetup.CoralTitan), LaneA, 8, Level05EnemySetup.MiniBoss1Speed, 3);
            SetMini(minis.GetArrayElementAtIndex(1), MiniBoss2Time, Level05EnemySetup.Definition(Level05EnemySetup.ResearchMutant), LaneB, 10, Level05EnemySetup.MiniBoss2Speed, 4);
            SetMini(minis.GetArrayElementAtIndex(2), MiniBoss3Time, Level05EnemySetup.Definition(Level05EnemySetup.Guardian), LaneD, 14, Level05EnemySetup.MiniBoss3Speed, 5);

            // Energy: Level 04's totals; 30 % in five zones beside the five lanes' middle stretches, the rest along
            // all five lanes (road share in proportion to their length) and open ground.
            SerializedObject scatter = d.EnergyScatter;
            scatter.FindProperty("_useAllEnemyPaths").boolValue = true;
            scatter.FindProperty("_zoneShare").floatValue = 0.3f;
            SerializedProperty zones = scatter.FindProperty("_zones");
            zones.arraySize = 5;
            for (int l = 0; l < 5; l++)
            {
                List<Vector2> line = DenseRoutes[l];
                Vector2 a = line[line.Count * 35 / 100], b = line[line.Count * 55 / 100];
                SetZone(zones.GetArrayElementAtIndex(l), LaneNames[l], a, b, 2.5f, 1f);
            }

            // Final boss: Abyssal Leviathan (placeholder art = the Level 3 shark warlord model, re-tinted) on lane E. It
            // steps out of the rift 40 % along the lane (so the fight starts close enough to fill ~2 minutes), with
            // two Pressure Tanks and three Bioluminescent Mutants, and summons Drowned Zombies (BossBehaviorDefinition_Level05).
            d.BossDefinition.FindProperty("_id").stringValue = "enemy_boss_level5";
            d.BossDefinition.FindProperty("_displayName").stringValue = "Abyssal Leviathan";
            d.BossDefinition.FindProperty("_prefab").objectReferenceValue = Level05EnemySetup.Prefab(Level05EnemySetup.Boss);
            d.BossDefinition.FindProperty("_maxHealth").floatValue = 1800f;
            float laneLength = 0f;
            List<Vector2> boss = DenseRoutes[LaneE];
            for (int i = 1; i < boss.Count; i++)
            {
                laneLength += Vector2.Distance(boss[i - 1], boss[i]);
            }

            float slot = laneLength * 0.4f;
            SerializedObject encounter = d.BossEncounter;
            encounter.FindProperty("_bossSlot").FindPropertyRelative("DistanceAlongPath").floatValue = slot;
            encounter.FindProperty("_bossSlot").FindPropertyRelative("LateralOffset").floatValue = 0f;
            encounter.FindProperty("_bossMinionsEnabled").boolValue = true;
            encounter.FindProperty("_delayAfterNormalWaves").floatValue = 0.75f;
            SerializedProperty escorts = encounter.FindProperty("_escorts");
            escorts.arraySize = 2;
            escorts.GetArrayElementAtIndex(0).FindPropertyRelative("_enemyDefinition").objectReferenceValue = tank;
            escorts.GetArrayElementAtIndex(0).FindPropertyRelative("_count").intValue = 2;
            escorts.GetArrayElementAtIndex(1).FindPropertyRelative("_enemyDefinition").objectReferenceValue = mutant;
            escorts.GetArrayElementAtIndex(1).FindPropertyRelative("_count").intValue = 3;
            var slots = new[] { (-4f, -1.4f), (-4f, 1.4f), (-7f, -1.6f), (-7f, 0f), (-7f, 1.6f) };
            SerializedProperty escortSlots = encounter.FindProperty("_escortSlots");
            escortSlots.arraySize = slots.Length;
            for (int i = 0; i < slots.Length; i++)
            {
                escortSlots.GetArrayElementAtIndex(i).FindPropertyRelative("DistanceAlongPath").floatValue = slot + slots[i].Item1;
                escortSlots.GetArrayElementAtIndex(i).FindPropertyRelative("LateralOffset").floatValue = slots[i].Item2;
            }

            d.Report.Add($"Data: Level_05 HP x1.2, base 100, {MaxAlive} alive max; invasion {InvasionSeconds:0} s ({InvasionSeconds / 60f:0.0} min) in {windows.Count} lane windows / 6 phases; "
                + $"mini bosses {MiniBoss1Time:0} s (A, 8 layers), {MiniBoss2Time:0} s (B, 10), {MiniBoss3Time:0} s (D, 14); final boss Abyssal Leviathan 1800 HP on lane E at "
                + $"{slot:0} m of {laneLength:0} m with 2 Pressure Tanks + 3 Mutants, minions on.");
            d.Report.Add("Timeline: " + string.Join("; ", windows.Select(w => $"{w.label} {w.start:0}-{w.end:0}s cap {w.cap} x{w.interval}")));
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

        private static void SetLane(SerializedProperty lane, string label, int path, float start, float end, int maxAlive, float interval, Object[] enemies)
        {
            lane.FindPropertyRelative("Label").stringValue = label;
            lane.FindPropertyRelative("PathIndex").intValue = path;
            lane.FindPropertyRelative("StartTime").floatValue = start;
            lane.FindPropertyRelative("EndTime").floatValue = end;
            lane.FindPropertyRelative("MaxAlive").intValue = maxAlive;
            lane.FindPropertyRelative("IntervalMultiplier").floatValue = interval;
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

        [MenuItem("AlienDefense/Campaign/Build Level 05 - Abyssal Nexus")]
        private static void BuildFromMenu()
        {
            _routes = null;
            _dense = null;
            _nodes = null;
            _nodeNames = null;
            CampaignLevelBuilder.Build(new Level05Recipe());
        }
    }
}
