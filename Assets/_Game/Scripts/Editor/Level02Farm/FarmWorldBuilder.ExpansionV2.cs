using System.Collections.Generic;
using AlienDefense.EditorTools.TowerModels;
using AlienDefense.Environment;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static AlienDefense.EditorTools.Level02Farm.FarmKit;

namespace AlienDefense.EditorTools.Level02Farm
{
    /// <summary>Farm Expansion V2 content INSIDE the play area (the ring farm stays in FarmLife): the Livestock
    /// District (pig farm, cattle ranch, feed storage, Grand Barn, district gate, delivery loop), the chicken run and
    /// sheep meadow between the long runs, and the Fish Farming Lake. Called by Level02Builder's in-place
    /// "Apply Farm Expansion V2" after the new road, BuildNodes and terrain paint are in. Owns Level_02/FarmExpansion,
    /// rebuilt from scratch every run; scenery under the new zones / road / node pads is switched off and recorded.</summary>
    public static partial class FarmWorldBuilder
    {
        private const string ExpansionRootName = "FarmExpansion";

        /// <summary>Market vendor between the two stalls (moved north of the square UFO base, 2026-11-18).</summary>
        public static readonly Vector2 MarketVendorSpot = new Vector2(24.2f, 13.0f);
        public const float MarketVendorYaw = 20f;

        public static readonly Vector2 PondCentre = new Vector2(30f, -19f);
        public static readonly Vector2 PondRadii = new Vector2(5.5f, 6.5f);
        public const float PondBowlDepth = 0.95f;
        public const float PondWaterBelowRim = 0.15f;

        /// <summary>Bowl depth under the lake at a world point (0 outside). Shared with the terrain carving.</summary>
        public static float PondBowl(Vector2 p)
        {
            float dx = (p.x - PondCentre.x) / PondRadii.x, dz = (p.y - PondCentre.y) / PondRadii.y;
            float e = Mathf.Sqrt(dx * dx + dz * dz);
            return PondBowlDepth * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, e)));
        }

        public static float PondEllipse(Vector2 p)
        {
            float dx = (p.x - PondCentre.x) / PondRadii.x, dz = (p.y - PondCentre.y) / PondRadii.y;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        // delivery loop (same polyline as Level02Layout SideRoads[0], with rounded ends)
        private static readonly Vector2[] DeliveryLoop =
        {
            new Vector2(15f, 13.8f), new Vector2(28f, 13.8f), new Vector2(29.2f, 14.05f), new Vector2(29.8f, 15.1f), new Vector2(29.2f, 16.15f),
            new Vector2(28f, 16.4f), new Vector2(15f, 16.4f), new Vector2(13.8f, 16.15f), new Vector2(13.2f, 15.1f), new Vector2(13.8f, 14.05f),
        };

        private sealed class Footprint
        {
            public readonly List<Rect> Rects = new List<Rect>();
            public readonly List<Vector3> Circles = new List<Vector3>(); // x, z, r
            public IList<Vector2> Road;
            public float RoadClear;

            public bool Contains(Vector2 p)
            {
                foreach (Rect r in Rects) if (r.Contains(p)) return true;
                return ContainsHard(p);
            }

            /// <summary>Road corridor, node pads and the lake: nothing may stay there, not even a grass tuft.</summary>
            public bool ContainsHard(Vector2 p)
            {
                foreach (Vector3 c in Circles) if ((p - new Vector2(c.x, c.y)).sqrMagnitude < c.z * c.z) return true;
                if (PondEllipse(p) < 1.22f) return true;
                if (Road != null)
                {
                    float clear2 = RoadClear * RoadClear;
                    for (int i = 0; i < Road.Count; i++) if ((Road[i] - p).sqrMagnitude < clear2) return true;
                }

                return false;
            }
        }

        public static string BuildExpansionContent(Transform level, Terrain terrain, IList<Vector2> roadSamples, IList<Vector2> nodes, float roadWidth)
        {
            RemoveExpansion(level);
            FarmModels.ClearCaches();
            FarmAnimals.ClearCaches();
            FarmWorkers.Report.Clear();
            var root = new GameObject(ExpansionRootName);
            root.transform.SetParent(level, false);
            var record = root.AddComponent<FarmWorldRecord>();
            var c = new Ctx { Terrain = terrain, Farm = root.transform };

            var fp = new Footprint { Road = roadSamples, RoadClear = roadWidth * 0.5f + 0.9f };
            foreach (Vector2 n in nodes) fp.Circles.Add(new Vector3(n.x, n.y, 3.6f));

            BuildLivestockDistrict(c, fp);
            BuildChickenRun(c, fp);
            BuildSheepMeadow(c, fp);
            BuildFishLake(c, fp);

            record.HiddenScenery = HideSceneryV2(level, fp, c);
            RestoreXpBorders(level, root.transform, record.HiddenScenery, fp, roadSamples, roadWidth, nodes, c);
            ValidateExpansion(root.transform, roadSamples, roadWidth, nodes, c);
            foreach (string r in FarmWorkers.Report) c.Log.AppendLine("  " + r);
            return "[FarmExpansionV2] content: moving vehicles " + c.Moving + ", parked " + c.Parked + ", workers " + c.Workers + ", animals " + c.Animals + "\n" + c.Log;
        }

        public static void RemoveExpansion(Transform level)
        {
            Transform old = level.Find(ExpansionRootName);
            if (old == null) return;
            var rec = old.GetComponent<FarmWorldRecord>();
            if (rec != null)
            {
                foreach (GameObject g in rec.HiddenScenery)
                {
                    if (g != null) g.SetActive(true);
                }
            }

            Object.DestroyImmediate(old.gameObject);
        }

        // ------------------------------------------------------------------ Livestock District (base side)

        private static void BuildLivestockDistrict(Ctx c, Footprint fp)
        {
            Transform z = Zone(c, "LivestockDistrict");
            fp.Rects.Add(R(12.2f, 12.1f, 38.5f, 30.5f));

            // district gate over the service loop + Grand Barn sign on the barn's camera-facing wall
            Put(c, z, "DistrictGate", FarmModels.Gate(5.8f, false), 14.3f, 15.1f, 90f);
            Put(c, z, "GrandBarnSign", FarmModels.SignBoard("GrandBarn", BarnRed, 2), 37.5f, 24.8f, 90f);
            Put(c, z, "LivestockSign", FarmModels.SignBoard("Livestock", TractorGreen, 0), 12.9f, 20.8f, 90f);

            // ---- pig farm
            Transform pigs = Group(z, "PigFarm");
            Fence(c, pigs, "PigFenceA", new[] { V(15.8f, 19.2f), V(12.8f, 19.2f), V(12.8f, 29.6f), V(20.6f, 29.6f) });
            Fence(c, pigs, "PigFenceB", new[] { V(20.6f, 29.6f), V(20.6f, 19.2f), V(17.6f, 19.2f) });
            Put(c, pigs, "PigShed", FarmModels.PigShed(6f, 2.6f), 16.7f, 28.2f, 180f);
            Put(c, pigs, "PigTrough", FarmModels.Trough(1.8f, Pumpkin), 13.8f, 22.2f, 90f);
            Put(c, pigs, "PigWater", FarmModels.WaterTub(0.5f), 19.6f, 21.2f, 0f);
            Put(c, pigs, "PigFeedBin", FarmModels.FeedBin(BarnRed), 19.6f, 26.4f, 0f);
            for (int i = 0; i < 5; i++)
            {
                FarmModels.CritterRig pig = FarmModels.Pig(pigs, "Pig_" + i, i);
                pig.Root.transform.SetPositionAndRotation(c.P(14.6f + (i % 3) * 2f, 21.6f + (i / 3) * 3.2f + (i % 2) * 0.8f), Quaternion.Euler(0f, 40f + i * 70f, 0f));
                var critter = pig.Root.AddComponent<FarmCritter>();
                critter.Configure(pig.Body, null, pig.Visibility, c.P(16.7f, 23.6f), new Vector2(2.7f, 3.0f), 0.45f, 16f, 0.025f, 301 + i);
                critter.ConfigureRest(0.25f, 80f, new Vector3(0f, 0.26f, 0f));
                c.Animals++;
            }

            AddWorker(c, pigs, "Zombie_PigInspector", FarmWorkers.MechanicPrefab, FarmWorkers.Activity.Inspect, 16.7f, 20.2f, 0f);

            // ---- cattle ranch
            Transform cattle = Group(z, "CattleRanch");
            Fence(c, cattle, "CattleFenceA", new[] { V(27f, 19.2f), V(21.2f, 19.2f), V(21.2f, 29.6f), V(29.4f, 29.6f) });
            Fence(c, cattle, "CattleFenceB", new[] { V(29.4f, 29.6f), V(29.4f, 19.2f), V(28.6f, 19.2f) });
            Put(c, cattle, "CattleShed", FarmModels.CattleShed(7.4f, 3.2f), 25.3f, 27.8f, 180f);
            Put(c, cattle, "FeedTrough", FarmModels.Trough(2.4f, Straw), 24.6f, 19.9f, 0f);
            Put(c, cattle, "WaterTrough", FarmModels.Trough(1.8f, Water), 28.6f, 23.5f, 90f);
            Put(c, cattle, "HayStore", Cluster("CattleHay", pm =>
            {
                FarmModels.RoundBale(pm, Vector3.zero, 0f);
                FarmModels.RoundBale(pm, new Vector3(0f, 0f, 1.4f), 8f);
            }), 22.4f, 24.6f, 90f);
            AddWorker(c, cattle, "Zombie_CattleFeeder", FarmWorkers.FarmerPrefab, FarmWorkers.Activity.Feed, 24.6f, 18.5f, 0f);
            var cows = new[] { V(23.4f, 22.6f), V(27f, 22.2f), V(23.8f, 25.4f), V(27.4f, 25.6f) };
            for (int i = 0; i < cows.Length; i++)
            {
                if (FarmAnimals.Spawn(cattle, FarmAnimals.CowPrefab, "Cow_" + i, c.P(cows[i].x, cows[i].y), 30f + i * 80f, 0.95f + 0.04f * (i % 3), 1.5f, 0.6f) != null) c.Animals++;
            }

            if (FarmAnimals.Spawn(cattle, FarmAnimals.CowPrefab, "Cow_AtTrough", c.P(24.6f, 21.3f), 180f, 1f, 0.3f, 0.4f) != null) c.Animals++;

            // ---- feed storage (beside the Grand Barn)
            Transform feed = Group(z, "FeedStorage");
            Put(c, feed, "FeedSilo", FarmModels.Silo(1.2f, 6f, BarnRed), 37.1f, 12.9f, 0f);
            Put(c, feed, "FeedShed", FarmModels.LeanTo(4.2f, 2.6f, BarnRed), 34.6f, 16.4f, 180f);
            Put(c, feed, "FeedSacks", Cluster("FeedSacks", pm =>
            {
                for (int i = 0; i < 4; i++) FarmModels.Sack(pm, new Vector3((i % 2) * 0.7f, 0f, (i / 2) * 0.6f), i * 40f);
                FarmModels.Sack(pm, new Vector3(0.35f, 0.42f, 0.3f), 15f);
            }), 31.0f, 18.4f, 0f);
            Put(c, feed, "FeedBarrow", FarmModels.Wheelbarrow(Straw), 30.6f, 12.6f, 60f);
            Park(c, FarmModels.HayTrailer(feed, "HayCart"), 32.6f, 13.2f, 90f);

            // ---- market stalls' vendor + the Farm Fresh delivery truck on the service loop
            AddWorker(c, z, "Zombie_MarketVendor", FarmWorkers.DenimPrefab, FarmWorkers.Activity.Inspect, MarketVendorSpot.x, MarketVendorSpot.y, MarketVendorYaw);
            BuildDeliveryTruck(c, z);
        }

        /// <summary>Farm Fresh truck on its service lane (route, 3-point turns, scale: FarmVehicleRoutes - the old 2.6 m
        /// wide racetrack loop, <see cref="DeliveryLoop"/>, was too tight for the truck; it only shapes the painted road now).</summary>
        private static void BuildDeliveryTruck(Ctx c, Transform parent)
        {
            FarmModels.VehicleRig truck = FarmModels.DeliveryTruck(parent, "FarmFreshDeliveryTruck");
            FarmMachineRoute route = Drive(c, truck, new List<Vector3> { c.P(20f, 15f), c.P(22f, 15f) }, FarmVehicleRoutes.DeliverySpeed, 0f);
            FarmVehicleRoutes.ConfigureDelivery(route, c.P);
            c.Log.AppendLine("  delivery lane " + route.RouteLength.ToString("0") + " m with two 3-point turns, stops at the market and the feed storage");
        }

        // ------------------------------------------------------------------ chicken run + sheep meadow (between the runs)

        private static void BuildChickenRun(Ctx c, Footprint fp)
        {
            Transform z = Zone(c, "ChickenRun");
            fp.Rects.Add(R(-11.8f, -11.2f, -5f, -5.2f));
            Fence(c, z, "ChickenFenceA", new[] { V(-5.2f, -7.5f), V(-5.2f, -5.4f), V(-11.6f, -5.4f), V(-11.6f, -11f), V(-5.2f, -11f), V(-5.2f, -8.9f) });
            Put(c, z, "Coop", FarmModels.ChickenCoop(), -10.4f, -9.6f, 90f);
            Put(c, z, "EggNests", FarmModels.EggNests(), -6.4f, -10.2f, 0f);
            Put(c, z, "Drinker", FarmModels.WaterTub(0.3f), -6.4f, -6.3f, 0f);
            Put(c, z, "FeedBin", FarmModels.FeedBin(Sunflower), -11f, -6.1f, 0f);
            for (int i = 0; i < 9; i++)
            {
                FarmModels.CritterRig hen = FarmModels.Chicken(z, "Chicken_" + i, i);
                hen.Root.transform.SetPositionAndRotation(c.P(-9.4f + (i % 3) * 1.1f, -9.6f + (i / 3) * 1.4f), Quaternion.Euler(0f, i * 53f, 0f));
                var critter = hen.Root.AddComponent<FarmCritter>();
                critter.Configure(hen.Body, hen.Wings, hen.Visibility, c.P(-8.1f, -8.2f), new Vector2(2.1f, 2.0f), 0.55f, 38f, 0.035f, 401 + i);
                c.Animals++;
            }

            AddWorker(c, z, "Zombie_ChickenFeeder", FarmWorkers.DenimPrefab, FarmWorkers.Activity.Scatter, -7.6f, -6.4f, 200f);
        }

        private static void BuildSheepMeadow(Ctx c, Footprint fp)
        {
            Transform z = Zone(c, "SheepMeadow");
            fp.Rects.Add(R(-11.0f, 2.0f, -5.5f, 10.2f)); // inside the existing pasture fence (fence kept)
            Put(c, z, "SheepShelter", FarmModels.LeanTo(3.2f, 2.2f, WoodDark), -10.3f, 8.8f, 90f);
            Put(c, z, "SheepHay", Cluster("SheepHay", pm =>
            {
                FarmModels.HayBale(pm, new Vector3(0f, 0.25f, 0f), 10f);
                FarmModels.HayBale(pm, new Vector3(0.9f, 0.25f, 0.2f), -5f);
                FarmModels.HayBale(pm, new Vector3(0.45f, 0.75f, 0.1f), 3f);
            }), -10.2f, 3.4f, 0f);
            Put(c, z, "SheepWater", FarmModels.Trough(1.6f, Water), -6.1f, 2.8f, 0f);
            var spots = new[] { V(-9.2f, 4.6f), V(-7.6f, 5.8f), V(-9.4f, 7.0f), V(-7.4f, 8.4f), V(-8.2f, 3.4f) };
            for (int i = 0; i < spots.Length; i++)
            {
                if (FarmAnimals.Spawn(z, FarmAnimals.SheepPrefab, "Sheep_" + i, c.P(spots[i].x, spots[i].y), 60f + i * 70f, 0.95f + 0.03f * i, 1.1f, 0.35f) != null) c.Animals++;
            }

            AddWorker(c, z, "Zombie_SheepWatcher", FarmWorkers.FarmerPrefab, FarmWorkers.Activity.Inspect, -5.9f, 9.5f, 270f);
        }

        // ------------------------------------------------------------------ Fish Farming Lake

        private static void BuildFishLake(Ctx c, Footprint fp)
        {
            Transform z = Zone(c, "FishLake");
            fp.Rects.Add(R(22.6f, -30f, 38.5f, -12.2f));
            Vector2 centre = PondCentre, radii = PondRadii;
            float rimY = c.H(centre.x + radii.x * 1.15f, centre.y);
            float waterY = rimY - PondWaterBelowRim;

            // water surface (one transparent draw)
            var water = new GameObject("LakeWater", typeof(MeshFilter), typeof(MeshRenderer));
            water.transform.SetParent(z, false);
            water.transform.position = new Vector3(centre.x, waterY, centre.y);
            water.GetComponent<MeshFilter>().sharedMesh = FarmModels.PondSurface(radii * 0.99f);
            var wr = water.GetComponent<MeshRenderer>();
            wr.sharedMaterial = PondMaterial();
            wr.shadowCastingMode = ShadowCastingMode.Off;
            wr.receiveShadows = false;
            wr.lightProbeUsage = LightProbeUsage.BlendProbes;

            // energy never lands on the water: a raycast-only blocker (Ignore Raycast layer; the UFO collides with
            // no level layer, enemies never come here)
            var blocker = new GameObject("EnergyBlocker_Lake");
            blocker.transform.SetParent(z, false);
            blocker.transform.position = new Vector3(centre.x, waterY + 0.9f, centre.y);
            blocker.layer = 2;
            var box = blocker.AddComponent<BoxCollider>();
            box.size = new Vector3(radii.x * 1.8f, 0.2f, radii.y * 1.8f);

            // pier with feeding platform from the west shore, the feeder zombie on it
            float pierLength = 3.2f;
            GameObject pier = Part("Pier", z, FarmModels.Pier(pierLength, 0.38f), new Vector3(24.1f, waterY, -19f), Quaternion.Euler(0f, 90f, 0f));
            MarkStatic(pier);
            FarmWorkers.Worker feeder = FarmWorkers.Create(z, "Zombie_FishFeeder", FarmWorkers.FarmerPrefab, FarmWorkers.Activity.FeedFish);
            if (feeder != null)
            {
                feeder.Root.transform.SetPositionAndRotation(new Vector3(24.1f + pierLength + 0.7f, waterY + 0.38f, -19.4f), Quaternion.Euler(0f, 90f, 0f));
                c.Workers++;
            }

            Put(c, z, "FishHut", FarmModels.FishHut(), 27.6f, -27.6f, 90f);
            Put(c, z, "FishFarmSign", FarmModels.SignBoard("FishFarm", Water, 1), 23.4f, -13.6f, 90f);
            Put(c, z, "ShorePump", FarmModels.WaterPumpJack(), 36.4f, -19.5f, 270f);
            GameObject pumpWheel = Put(c, z, "ShorePumpWheel", FarmModels.PumpWheel(), 36.4f, -19.5f, 270f, false);
            pumpWheel.transform.position += new Vector3(0f, 1.0f, 0f) + pumpWheel.transform.right * -0.85f;
            Spin(pumpWheel.transform, Vector3.right, 70f, pumpWheel.GetComponent<Renderer>());
            Put(c, z, "FishCrates", Cluster("FishCrates", pm =>
            {
                FarmModels.Crate(pm, Vector3.zero, 5f, Metal);
                FarmModels.Crate(pm, new Vector3(0.8f, 0f, 0.1f), -8f, Orange);
                FarmModels.Crate(pm, new Vector3(0.4f, 0.44f, 0.05f), 3f, Metal);
                using (pm.At(new Vector3(-0.8f, 0f, 0.5f))) pm.Cylinder(C(Wood), 0.26f, 0.3f, 0.34f, 10, true, true, false);
                using (pm.At(new Vector3(-0.8f, 0.33f, 0.5f), Vector3.zero, new Vector3(1f, 0.4f, 1f))) pm.Sphere(C(Metal), 0.22f, 6, 4);
            }), 23.3f, -21.6f, 90f);

            // aerator floating off the pier, paddle wheel spinning
            GameObject aer = Part("Aerator", z, FarmModels.Aerator(), new Vector3(31.8f, waterY, -15.6f), Quaternion.Euler(0f, 20f, 0f));
            GameObject wheel = Part("PaddleWheel", aer.transform, FarmModels.PaddleWheel(), new Vector3(0f, 0.25f, 0f), Quaternion.identity);
            Spin(wheel.transform, Vector3.right, 160f, wheel.GetComponent<Renderer>());

            // shore: reeds and stones round the rim, away from the pier
            var shore = Group(z, "Shore");
            float[] reedAngles = { 20f, 55f, 95f, 130f, 225f, 255f, 300f, 335f };
            for (int i = 0; i < reedAngles.Length; i++)
            {
                float a = reedAngles[i] * Mathf.Deg2Rad;
                Vector2 p = centre + new Vector2(Mathf.Cos(a) * radii.x * 0.93f, Mathf.Sin(a) * radii.y * 0.93f);
                GameObject reeds = Part("Reeds_" + i, shore, FarmModels.Reeds(i % 3), new Vector3(p.x, waterY - 0.2f, p.y), Quaternion.Euler(0f, i * 47f, 0f), WindMaterial);
                MarkStatic(reeds);
            }

            for (int i = 0; i < 10; i++)
            {
                float a = (i * 36f + 12f) * Mathf.Deg2Rad;
                if (Mathf.Abs(Mathf.DeltaAngle(i * 36f + 12f, 180f)) < 22f) continue; // keep the pier landing clear
                Vector2 p = centre + new Vector2(Mathf.Cos(a) * radii.x * 1.04f, Mathf.Sin(a) * radii.y * 1.04f);
                Put(c, shore, "Rocks_" + i, FarmModels.ShoreRocks(i % 4), p.x, p.y, i * 61f);
            }

            // fish + ripples, one controller
            var fish = new List<Transform>();
            var tails = new List<Transform>();
            int[] kinds = { 0, 0, 0, 1, 1, 2, 3, 3, 0, 1, 3 };
            for (int i = 0; i < kinds.Length; i++)
            {
                var f = new GameObject("Fish_" + i);
                f.transform.SetParent(z, false);
                f.transform.position = new Vector3(centre.x + Mathf.Cos(i) * 2f, waterY - 0.35f, centre.y + Mathf.Sin(i) * 2.5f);
                Part("Body", f.transform, FarmModels.FishBody(kinds[i]), Vector3.zero, Quaternion.identity);
                float len = kinds[i] == 2 ? 0.55f : kinds[i] == 3 ? 0.22f : 0.42f;
                GameObject tail = Part("Tail", f.transform, FarmModels.FishTail(kinds[i]), new Vector3(0f, 0f, -len * 0.42f), Quaternion.identity);
                fish.Add(f.transform);
                tails.Add(tail.transform);
            }

            var ripples = new List<Transform>();
            for (int i = 0; i < 6; i++)
            {
                GameObject r = Part("Ripple_" + i, z, FarmModels.RippleRing(), new Vector3(centre.x, waterY, centre.y), Quaternion.identity);
                r.SetActive(false);
                ripples.Add(r.transform);
            }

            var school = z.gameObject.AddComponent<FarmFishSchool>();
            school.Configure(fish.ToArray(), tails.ToArray(), ripples.ToArray(), wr, new Vector3(centre.x, waterY, centre.y), radii * 0.85f, waterY, 0.42f,
                new Vector3(24.1f + pierLength + 2.4f, waterY, -19.2f), 2.4f, 0.55f, 4);
            c.Animals += fish.Count;
            c.Log.AppendLine("  fish lake: water y " + waterY.ToString("0.00") + ", " + fish.Count + " fish, " + ripples.Count + " ripple rings, pier " + pierLength + " m + platform");
        }

        private static Material _pondMaterial;

        private static Material PondMaterial()
        {
            if (_pondMaterial != null) return _pondMaterial;
            const string path = ArtRoot + "/MAT_Level02_PondWater.mat";
            _pondMaterial = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (_pondMaterial == null)
            {
                _pondMaterial = new Material(Shader.Find("AlienDefense/Level02/PondWater")) { name = "MAT_Level02_PondWater" };
                AssetDatabase.CreateAsset(_pondMaterial, path);
            }

            return _pondMaterial;
        }

        // ------------------------------------------------------------------ scenery + validation

        private static readonly string[] RetiredNames = { "FarmHouse_Fields", "PF_ChickenCoop", "PF_Vehicle_PickupBlue", "PF_Vehicle_TowTruck", "PF_FireTruck" };

        private static GameObject[] HideSceneryV2(Transform level, Footprint fp, Ctx c)
        {
            var hidden = new List<GameObject>();
            int xp = 0;
            void Hide(GameObject g)
            {
                if (!g.activeSelf) return;
                foreach (TractorAbsorbableProp a in g.GetComponentsInChildren<TractorAbsorbableProp>(true)) xp++;
                g.SetActive(false);
                hidden.Add(g);
            }

            var groups = new List<Transform>();
            foreach (string path in new[] { "Vegetation", "FarmProps" })
            {
                Transform t = level.Find(path);
                if (t != null) foreach (Transform g in t) groups.Add(g);
            }

            Transform rocks = level.Find("Environment/Rocks");
            if (rocks != null) groups.Add(rocks);
            foreach (Transform g in groups)
            {
                foreach (Transform item in g)
                {
                    var xz = new Vector2(item.position.x, item.position.z);
                    // small grass / flower tufts (absorbable XP props) stay inside the pens; only the road, node pads and lake clear them
                    bool tuft = g.name == "Flowers" || g.name == "GrassProps";
                    if (tuft ? fp.ContainsHard(xz) : fp.Contains(xz)) Hide(item.gameObject);
                }
            }

            // the old animals move into the new pens (new instances with the graze controllers)
            Transform animals = level.Find("Animals");
            if (animals != null) foreach (Transform g in animals) foreach (Transform a in g) Hide(a.gameObject);

            foreach (string group in new[] { "Buildings", "Vehicles" })
            {
                Transform t = level.Find(group);
                if (t == null) continue;
                foreach (Transform item in t.GetComponentsInChildren<Transform>(true))
                {
                    foreach (string n in RetiredNames)
                    {
                        if (item.name == n && item.gameObject.activeSelf) Hide(item.gameObject);
                    }
                }
            }

            c.Log.AppendLine("  scenery hidden under the V2 zones / road / node pads: " + hidden.Count + " objects (" + xp + " absorbable XP props among them)");
            return hidden.ToArray();
        }

        /// <summary>The new road, node pads and lake swallow grass / flower tufts that are absorbable XP props (1 XP
        /// each). Same count goes back, laid out the way the level was dressed before (no random scatter): a border
        /// along both road edges, a ring round every BuildNode and a ring on the lake shore. The copies are clones of
        /// the hidden tufts (same prefab art, same TractorAbsorbableProp values), owned by FarmExpansion/XpBorders.</summary>
        private static void RestoreXpBorders(Transform level, Transform root, GameObject[] hidden, Footprint fp, IList<Vector2> road, float roadWidth, IList<Vector2> nodes, Ctx c)
        {
            var templates = new List<GameObject>();
            foreach (GameObject g in hidden)
            {
                if (g != null && g.GetComponentInChildren<TractorAbsorbableProp>(true) != null && g.transform.parent != null
                    && (g.transform.parent.name == "Flowers" || g.transform.parent.name == "GrassProps"))
                {
                    templates.Add(g);
                }
            }

            int budget = 0; // every hidden absorbable prop (tufts, crates, barrels...) is paid back with a tuft
            foreach (GameObject g in hidden)
            {
                if (g != null) budget += g.GetComponentsInChildren<TractorAbsorbableProp>(true).Length;
            }

            if (budget == 0 || templates.Count == 0) return;

            // occupied ground: buildings, vehicles, fences/props, the new zones' renderers, BuildNodes
            var blocked = new List<Bounds>();
            foreach (string path in new[] { "Buildings", "Vehicles", "FarmProps" })
            {
                Transform t = level.Find(path);
                if (t == null) continue;
                foreach (Renderer r in t.GetComponentsInChildren<Renderer>()) blocked.Add(r.bounds);
            }

            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                // a fence line is one mesh whose bounds cover the whole pen: thin, so never a blocker
                if (!(r is ParticleSystemRenderer) && !r.name.Contains("Fence")) blocked.Add(r.bounds);
            }

            Rect lanes = R(12.4f, 12.6f, 30.4f, 17.8f);
            bool Free(Vector2 p)
            {
                if (fp.ContainsHard(p) || lanes.Contains(p)) return false;
                if (p.x < -35.5f || p.x > 37.5f || p.y < -29.5f || p.y > 29.5f) return false;
                foreach (Bounds b in blocked)
                {
                    if (p.x > b.min.x - 0.25f && p.x < b.max.x + 0.25f && p.y > b.min.z - 0.25f && p.y < b.max.z + 0.25f) return false;
                }

                return true;
            }

            var spots = new List<Vector2>();
            // 1) road borders, both sides, every 1.5 m
            float[] offsets = { roadWidth * 0.5f + 1.25f, roadWidth * 0.5f + 2.35f };
            float walked = 0f;
            for (int i = 1; i < road.Count; i++)
            {
                walked += Vector2.Distance(road[i - 1], road[i]);
                if (walked < 1.5f) continue;
                walked = 0f;
                Vector2 dir = (road[i] - road[i - 1]).normalized;
                var side = new Vector2(-dir.y, dir.x);
                foreach (float offset in offsets)
                {
                    spots.Add(road[i] + side * offset);
                    spots.Add(road[i] - side * offset);
                }
            }

            // 2) a ring round each BuildNode, 3) a ring on the lake shore
            foreach (Vector2 n in nodes)
            {
                for (int k = 0; k < 12; k++)
                {
                    float a = k * Mathf.PI * 2f / 12f;
                    spots.Add(n + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 3.95f);
                }

                for (int k = 0; k < 16; k++)
                {
                    float a = (k + 0.5f) * Mathf.PI * 2f / 16f;
                    spots.Add(n + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 4.9f);
                }
            }

            for (int k = 0; k < 40; k++)
            {
                float a = k * Mathf.PI * 2f / 40f;
                spots.Add(PondCentre + new Vector2(Mathf.Cos(a) * PondRadii.x, Mathf.Sin(a) * PondRadii.y) * 1.32f);
            }

            // 4) grass in the pastures and yards (animals graze among it)
            // + the two lawn strips between parallel runs (lower run / run D, run D / run E)
            foreach (Rect pen in new[] { R(-10.6f, 2.4f, -6f, 9.8f), R(21.8f, 20.2f, 28.8f, 26.4f), R(13.4f, 20.2f, 20f, 26.4f), R(-11f, -10.4f, -5.8f, -6f),
                         R(1.7f, -17f, 6.1f, 18f), R(11.9f, -14f, 16.1f, 2f) })
            {
                for (float x = pen.xMin; x <= pen.xMax; x += 1.1f)
                {
                    for (float zz = pen.yMin; zz <= pen.yMax; zz += 1.1f) spots.Add(new Vector2(x, zz));
                }
            }

            Transform holder = Group(root, "XpBorders");
            var rnd = new System.Random(4242);
            int placed = 0;
            foreach (Vector2 p in spots)
            {
                if (placed >= budget) break;
                if (!Free(p)) continue;
                GameObject template = templates[placed % templates.Count];
                GameObject copy = Object.Instantiate(template, holder);
                copy.name = template.name;
                copy.SetActive(true);
                copy.transform.SetPositionAndRotation(c.P(p.x + ((float)rnd.NextDouble() - 0.5f) * 0.3f, p.y + ((float)rnd.NextDouble() - 0.5f) * 0.3f),
                    Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f));
                blocked.Add(new Bounds(new Vector3(p.x, 0f, p.y), new Vector3(0.7f, 1f, 0.7f)));
                placed++;
            }

            c.Log.AppendLine("  XP borders: " + placed + " / " + budget + " tufts re-laid along the road edges, node rings and lake shore (" + spots.Count + " candidate spots)");
        }

        private static void ValidateExpansion(Transform root, IList<Vector2> road, float roadWidth, IList<Vector2> nodes, Ctx c)
        {
            float minRoad = float.MaxValue, minNode = float.MaxValue;
            string roadName = "", nodeName = "";
            int renderers = 0, tris = 0;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                renderers++;
                Mesh m = r is SkinnedMeshRenderer smr ? smr.sharedMesh : r.TryGetComponent(out MeshFilter mf) ? mf.sharedMesh : null;
                if (m != null) tris += m.triangles.Length / 3;
                Bounds b = r.bounds;
                foreach (Vector2 p in road)
                {
                    float g = GapXZ(b, new Vector3(p.x, 0f, p.y)) - roadWidth * 0.5f;
                    if (g < minRoad)
                    {
                        minRoad = g;
                        roadName = r.transform.parent.name + "/" + r.name;
                    }
                }

                foreach (Vector2 n in nodes)
                {
                    float g = GapXZ(b, new Vector3(n.x, 0f, n.y)) - 1.7f;
                    if (g < minNode)
                    {
                        minNode = g;
                        nodeName = r.transform.parent.name + "/" + r.name;
                    }
                }
            }

            c.Log.AppendLine("  V2 renderers " + renderers + ", triangles " + tris);
            c.Log.AppendLine("  closest V2 object to the road edge: " + minRoad.ToString("0.0") + " m (" + roadName + "), to a BuildNode ring: " + minNode.ToString("0.0") + " m (" + nodeName + ")");
        }
    }
}
