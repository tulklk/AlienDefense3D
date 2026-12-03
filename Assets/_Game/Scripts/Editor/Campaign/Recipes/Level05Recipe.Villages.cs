using System.Collections.Generic;
using System.Linq;
using AlienDefense.EditorTools.TowerModels;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static AlienDefense.EditorTools.Campaign.CampaignAssets;

namespace AlienDefense.EditorTools.Campaign
{
    /// <summary>Level 05 "The Lost Atlantis" - five ancient villages INSIDE the playable area (2026-11-20).
    ///
    /// Why: the gameplay camera (TopDownCameraController offset (15, 17.9, 0), FOV 40) only sees the ground 19-36 m
    /// ahead of it and roughly +-8-12 m to the sides, so giants placed outside the play bounds were almost never on
    /// screen. Each village is therefore built in the widest gap between the lanes of its district - the UFO flies
    /// over it while defending.
    ///
    /// Layout of a village (radius R = the gap: nearest lane centre - 3.4 m, nearest BuildNode - 2.5 m, max 15 m):
    /// the landmark at the back (away from the nearest lane, scaled to fit R and at most ~10-12 m tall), a paved plaza
    /// in front of it facing the road with a centrepiece, a gate on the plaza's road side, a ring of houses facing the
    /// plaza (each with a paved footpath to it), lanterns / statues / steles on the plaza rim, coral gardens between
    /// the houses and the village's own fish swimming a loop above the roofs. The whole village footprint is reserved,
    /// so the district scatter never lands inside it. Everything is decoration without colliders.</summary>
    public sealed partial class Level05Recipe
    {
        private sealed class VillageSpec
        {
            public string Title;
            public District District;
            public string Landmark;
            public float LandmarkHeight;
            public bool LandmarkIsGate;
            public string Centrepiece;
            public string[] Houses;
            public string[] PlazaProps;
            public string[] Gardens;
            public string Fauna;
            public Color Pavers;
        }

        private static readonly VillageSpec[] VillageSpecs =
        {
            new VillageSpec
            {
                Title = "The Coral Gate Village", District = District.Coral, Landmark = "Anc_RoyalGate", LandmarkHeight = 7.5f, LandmarkIsGate = true,
                Centrepiece = "Anc_Fountain", Houses = new[] { "Anc_StoneHouse", "Anc_DomeHouse", "Anc_StoneHouse", "Anc_DomeHouse" },
                PlazaProps = new[] { "Anc_StoneLamp", "Anc_StoneLamp", "Anc_LowWall" }, Gardens = new[] { "Atl_SeaGarden", "CoralBranch_0", "CoralFan_0", "CoralBrain" },
                Fauna = "Clownfish", Pavers = Hex(0xE4D7B8),
            },
            new VillageSpec
            {
                Title = "The Pearl Harbor Village", District = District.Neon, Landmark = "Lm_GrandTemple", LandmarkHeight = 10.5f,
                Centrepiece = "Atl_ClamHouse", Houses = new[] { "Anc_StoneHouse", "Atl_ClamHouse", "Anc_DomeHouse", "Anc_StoneHouse" },
                PlazaProps = new[] { "Anc_StatueGoddess", "Anc_StoneLamp", "Anc_StoneLamp" }, Gardens = new[] { "Atl_SeaGarden", "CoralFan_1", "Anemone" },
                Fauna = "BlueTang", Pavers = Hex(0xD9C59A),
            },
            new VillageSpec
            {
                Title = "The Tidal Temple Village", District = District.Abyssal, Landmark = "Anc_Shrine", LandmarkHeight = 10f,
                Centrepiece = "Anc_StatueGoddess", Houses = new[] { "Anc_DomeHouse", "Anc_StoneHouse", "Anc_Shrine", "Anc_StoneHouse" },
                PlazaProps = new[] { "Anc_SanctuaryPillar", "Anc_StatueGuardian", "Anc_Stele" }, Gardens = new[] { "CoralBranch_1", "Anemone", "TreeKelp_1" },
                Fauna = "CrystalJelly", Pavers = Hex(0xC8D8CF),
            },
            new VillageSpec
            {
                Title = "The Sunken Scholars Village", District = District.Industrial, Landmark = "Anc_Library", LandmarkHeight = 9f,
                Centrepiece = "Anc_Stele", Houses = new[] { "Anc_StoneHouse", "Anc_WatchTower", "Anc_DomeHouse", "Anc_RuinWall" },
                PlazaProps = new[] { "Anc_Stele", "Anc_BrokenColumn", "Anc_StoneLamp" }, Gardens = new[] { "Anc_Rubble", "Anc_BrokenArch", "TreeKelp_0" },
                Fauna = "Lanternfish", Pavers = Hex(0xCFC6AE),
            },
            new VillageSpec
            {
                Title = "The Royal Atlantis Village", District = District.Research, Landmark = "Lm_RoyalPalace", LandmarkHeight = 11f,
                Centrepiece = "Lm_AlienKing", Houses = new[] { "Anc_StoneHouse", "Anc_DomeHouse", "Anc_WatchTower", "Anc_DomeHouse", "Anc_StoneHouse" },
                PlazaProps = new[] { "Anc_StatueGoddess", "Anc_StoneLamp", "Anc_StoneLamp" }, Gardens = new[] { "Atl_SeaGarden", "CoralFan_0", "Anemone" },
                Fauna = "SpiralFish", Pavers = Hex(0xE6D6A8),
            },
        };

        private readonly List<(Vector2 centre, float radius, string title)> _villages = new List<(Vector2, float, string)>();

        private void Villages(CampaignContext ctx)
        {
            _villages.Clear();
            var report = new List<string>();
            for (int i = 0; i < VillageSpecs.Length; i++)
            {
                VillageSpec spec = VillageSpecs[i];
                if (!FindVillageSite(ctx, spec, out Vector2 centre, out float radius))
                {
                    report.Add(spec.Title + ": NO SITE");
                    continue;
                }

                int houses = BuildVillage(ctx, spec, i, centre, radius);
                _villages.Add((centre, radius, spec.Title));
                report.Add(spec.Title + " at " + centre.ToString("F0") + " r " + radius.ToString("F1") + " m (" + houses + " houses)");
            }

            ctx.Report.Add("Villages (inside the play area): " + string.Join("; ", report) + ".");
        }

        /// <summary>The widest lane gap of the district: the centre whose distance to every lane (and BuildNode) gives
        /// the largest village radius, inside the play area, clear of the base and of the other villages.</summary>
        private bool FindVillageSite(CampaignContext ctx, VillageSpec spec, out Vector2 best, out float bestRadius)
        {
            best = Vector2.zero;
            bestRadius = 0f;
            float bestScore = float.MinValue;
            Rect play = PlayBounds;
            for (float x = play.xMin + 8f; x <= play.xMax - 8f; x += 1.5f)
            {
                for (float z = play.yMin + 8f; z <= play.yMax - 8f; z += 1.5f)
                {
                    var c = new Vector2(x, z);
                    if (DistrictAt(c, out float laneDistance) != spec.District)
                    {
                        continue;
                    }

                    float radius = Mathf.Min(laneDistance - 3.4f, ctx.NodeDistance(c) - 2.5f, 13f);
                    if (radius < 8f || Vector2.Distance(c, BaseTarget) < 30f + radius || !ctx.InsidePlay(c, Mathf.Min(radius, 6f)) || !ctx.IsFree(c, radius * 0.5f))
                    {
                        continue;
                    }

                    if (_villages.Any(v => Vector2.Distance(v.centre, c) < v.radius + radius + 6f))
                    {
                        continue;
                    }

                    // VISIBILITY FIRST (measured 2026-11-20: the gameplay frustum is only ~4-13 m wide and ~21 m deep, so the
                    // widest lane gaps were never on screen from the roads): count the lane samples whose gameplay camera
                    // frames this village's landmark (which stands at c - X * 0.3 r), then prefer room
                    var landmark = new Vector2(c.x - radius * 0.3f, c.y);
                    int seen = LaneViewsOf(landmark, spec.LandmarkHeight * 0.85f, radius * 0.45f);
                    float score = seen * 3f + radius;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = c;
                        bestRadius = radius;
                    }
                }
            }

            return bestRadius > 0f;
        }

        /// <summary>How many lane samples (every 2 m of every lane) would show a landmark at p (height h, radius r) in the
        /// gameplay camera: the rig sits 15 m behind (+X) and 17.9 m above the UFO, FOV 40 portrait, so it frames the
        /// ground from ~7 m behind the UFO to ~21 m ahead of it (-X), in a strip ~4 m wide near the UFO widening to
        /// ~13 m at the far edge. A tall object's top shows a little further ahead.</summary>
        private static int LaneViewsOf(Vector2 p, float h, float r)
        {
            int seen = 0;
            foreach (List<Vector2> line in DenseRoutes)
            {
                for (int i = 0; i < line.Count; i += 2)
                {
                    Vector2 ufo = line[i];
                    float ahead = ufo.x - p.x; // > 0: the landmark is towards the top of the screen
                    if (ahead < 3f || ahead > 20f + h * 0.6f)
                    {
                        continue;
                    }

                    // measured frustum: ~+-4 m wide at the UFO, ~+-7 m at the far edge; demand most of the landmark in frame
                    float half = 2.0f + ahead * 0.12f;
                    if (Mathf.Abs(ufo.y - p.y) <= half + r * 0.2f)
                    {
                        seen++;
                    }
                }
            }

            return seen;
        }

        private int BuildVillage(CampaignContext ctx, VillageSpec spec, int index, Vector2 c, float r)
        {
            string group = "Villages/" + spec.Title.Replace(" ", "");
            var marker = new GameObject("Village_" + spec.Title);
            marker.transform.SetParent(ctx.Group(group), false);
            marker.transform.position = new Vector3(c.x, ctx.Ground(c), c.y);

            // "front" = +X (screen bottom): the gameplay camera always looks towards -X, so the landmark stands at the back (-X)
            // of the village with its facade towards the player, the plaza and the entrance in front of it (measured 2026-11-20:
            // facing the nearest road instead left most landmarks behind the camera)
            Vector2 toLane = new Vector2(1f, 0f);
            Vector2 side = new Vector2(-toLane.y, toLane.x);
            Material pavers = Level05Atmosphere.Sea("A_VillagePavers_" + index, spec.Pavers, 0.2f);
            Material border = Level05Atmosphere.Sea("A_PlazaBorder", Hex(0x7E8C82), 0.15f);
            var ground = new ProcMesh();

            // --- plaza between the landmark and the road
            float plazaR = Mathf.Clamp(r * 0.32f, 2.8f, 5f);
            Vector2 plaza = c + toLane * (r * 0.28f);
            float gy = ctx.Ground(plaza);
            using (ground.At(new Vector3(plaza.x, gy + 0.02f, plaza.y)))
            {
                ground.Extrude(pavers, Disc(plazaR, 40), 0.06f);
            }

            ground.Strip(border, Ring(new Vector3(plaza.x, gy + 0.02f, plaza.y), plazaR + 0.15f, 40), 0.35f, 0f, 0.12f);

            // --- the landmark: at the back of the village facing the road (a gate stands at the plaza's road edge)
            GameObject landmark = S(spec.Landmark);
            if (landmark != null)
            {
                float lr = Footprint(landmark), lh = Mathf.Max(1f, HeightOf(landmark));
                Vector2 at = spec.LandmarkIsGate ? c - toLane * (r * 0.25f) : c - toLane * (r * 0.3f);
                float room = spec.LandmarkIsGate ? r : r * 0.5f; // leave the outer ring for the houses
                float scale = Mathf.Clamp(Mathf.Min(spec.LandmarkHeight / lh, room / lr), 0.35f, 1.4f);
                GameObject go = ctx.Place(landmark, at, CampaignContext.YawFacing(toLane), group, lr * scale * (spec.LandmarkIsGate ? 0.5f : 1f), 0f, scale);
                go.name = "Landmark_" + spec.Title;
            }

            // --- centrepiece in the middle of the plaza (or of the village for a gate village)
            GameObject centre = S(spec.Centrepiece);
            if (centre != null)
            {
                Vector2 at = plaza;
                float cr = Footprint(centre);
                float scale = Mathf.Clamp(plazaR * 0.55f / cr, 0.3f, 1.2f);
                ctx.Place(centre, at, CampaignContext.YawFacing(toLane), group, cr * scale, 0f, scale);
            }

            // --- gate on the road side of the plaza (gate villages already have one)
            if (!spec.LandmarkIsGate && S("Anc_RoyalGate") is GameObject gate)
            {
                Vector2 at = plaza + toLane * (plazaR + 0.6f);
                if (ctx.RoadDistance(at) > 3.4f)
                {
                    ctx.Place(gate, at, CampaignContext.YawFacing(toLane), group, 1.2f, 0f, 0.5f);
                }
            }

            // --- plaza rim: lanterns, statues, steles at the four diagonals
            for (int k = 0; k < 4; k++)
            {
                float a = (45f + k * 90f) * Mathf.Deg2Rad;
                Vector2 dir = toLane * Mathf.Cos(a) + side * Mathf.Sin(a);
                Vector2 at = plaza + dir * (plazaR + 0.7f);
                GameObject prop = S(spec.PlazaProps[k % spec.PlazaProps.Length]);
                if (prop != null && ctx.RoadDistance(at) > 3.2f && ctx.NodeDistance(at) > 2.2f && ctx.IsFree(at, 0.5f))
                {
                    float pr = Footprint(prop);
                    ctx.Place(prop, at, CampaignContext.YawFacing(plaza - at), group, Mathf.Min(pr, 1.2f), 0f, Mathf.Clamp(1.2f / pr, 0.45f, 1f));
                }
            }

            // --- houses: a ring facing the plaza, avoiding the road-side sector; paved footpaths to each door
            int placed = 0;
            float houseScale = r < 10f ? 0.65f : 0.8f;
            foreach (float ringFactor in new[] { 0.82f, 0.64f, 0.5f })
            {
                float ring = r * ringFactor;
                int slots = Mathf.Max(5, Mathf.FloorToInt(2f * Mathf.PI * ring / 5.0f));
                for (int k = 0; k < slots; k++)
                {
                    float a = k * 360f / slots + index * 17f;
                    float rel = Mathf.DeltaAngle(0f, a);
                    if (Mathf.Abs(rel) < 50f)
                    {
                        continue; // the road side stays open for the plaza and the gate
                    }

                    float rad = rel * Mathf.Deg2Rad;
                    Vector2 dir = toLane * Mathf.Cos(rad) + side * Mathf.Sin(rad);
                    Vector2 at = c + dir * ring;
                    GameObject house = S(spec.Houses[(k + placed) % spec.Houses.Length]);
                    if (house == null)
                    {
                        continue;
                    }

                    float hr = Footprint(house) * houseScale;
                    if (ctx.RoadDistance(at) < hr + 2.2f || ctx.NodeDistance(at) < hr + 1.8f || !ctx.IsFree(at, hr * 0.9f) || !ctx.InsidePlay(at, 1f))
                    {
                        continue;
                    }

                    ctx.Place(house, at, CampaignContext.YawFacing(plaza - at), group, hr, 0f, houseScale);
                    placed++;
                    // footpath from the plaza edge to the house door
                    Vector2 toHouse = (at - plaza).normalized;
                    Vector2 from = plaza + toHouse * plazaR, to = at - toHouse * (hr * 0.9f);
                    if (Vector2.Distance(from, to) > 0.8f)
                    {
                        var path = new List<Vector3>();
                        for (int s = 0; s <= 6; s++)
                        {
                            Vector2 q = Vector2.Lerp(from, to, s / 6f);
                            path.Add(new Vector3(q.x, ctx.Ground(q) + 0.03f, q.y));
                        }

                        ground.Strip(pavers, path, 1.1f, 0f, 0.04f);
                    }

                    // a coral garden beside the house
                    Vector2 gardenAt = at + new Vector2(-dir.y, dir.x) * (hr + 1.2f);
                    GameObject garden = S(spec.Gardens[placed % spec.Gardens.Length]);
                    if (garden != null && ctx.RoadDistance(gardenAt) > 3.2f && ctx.NodeDistance(gardenAt) > 2.2f && ctx.IsFree(gardenAt, 0.8f))
                    {
                        float gr = Footprint(garden);
                        ctx.Place(garden, gardenAt, ctx.Random.Range(0f, 360f), group, Mathf.Min(gr, 1.2f), 0f, Mathf.Clamp(1.4f / gr, 0.4f, 1f));
                    }
                }
            }

            // --- footpath from the plaza through the gate to the edge of the road
            {
                Vector2 lanePoint = NearestLanePoint(plaza);
                Vector2 toRoad = (lanePoint - plaza).normalized;
                Vector2 roadEdge = lanePoint - toRoad * 2.7f;
                Vector2 from = plaza + toRoad * plazaR;
                if (Vector2.Dot(roadEdge - from, toRoad) > 0.5f)
                {
                    var path = new List<Vector3>();
                    for (int s = 0; s <= 6; s++)
                    {
                        Vector2 q = Vector2.Lerp(from, roadEdge, s / 6f);
                        path.Add(new Vector3(q.x, ctx.Ground(q) + 0.03f, q.y));
                    }

                    ground.Strip(pavers, path, 1.6f, 0f, 0.04f);
                }
            }

            Mesh mesh = SaveMesh(SeaKit.Kit, "L05_Village_" + index, ground.ToMesh("SM_L05_Village_" + index));
            var groundGo = new GameObject("VillageGround");
            groundGo.transform.SetParent(ctx.Group(group), false);
            groundGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = groundGo.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = ground.Materials;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            GameObjectUtility.SetStaticEditorFlags(groundGo, StaticEditorFlags.BatchingStatic);

            // --- the village's own fish: a loop above the roofs round the village
            GameObject fish = Fauna(spec.Fauna);
            if (fish != null)
            {
                float y = ctx.Ground(c) + Mathf.Min(spec.LandmarkHeight + 1.5f, 11f);
                Vector3[] loop = Ellipse(c, r * 0.75f, r * 0.6f, y, 0.6f, Mathf.Atan2(toLane.y, toLane.x));
                bool school = spec.Fauna != "CrystalJelly";
                SwimGroup(ctx, group, "VillageLife_" + spec.Fauna, fish, school ? 10 : 4, loop, school ? 1.2f : r * 0.3f, school ? 0.5f : r * 0.9f,
                    school ? 1.8f : 0.4f, school ? 3f : 0.5f, 0.9f, school ? 0.3f : 0.2f, school ? 0.08f : 0.25f, school ? 1.5f : 1.3f, school ? 1.8f : 1.6f);
            }

            ctx.Reserve(c, r);
            return placed;
        }

        private static List<Vector3> Ring(Vector3 centre, float radius, int segments)
        {
            var points = new List<Vector3>();
            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                points.Add(centre + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }

            return points;
        }

        private static Vector2[] Disc(float radius, int segments)
        {
            var points = new Vector2[segments];
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                points[i] = new Vector2(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius);
            }

            return points;
        }
    }
}
