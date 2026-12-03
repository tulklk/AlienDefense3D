using System.Collections.Generic;
using System.IO;
using AlienDefense.EditorTools.TowerModels;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static AlienDefense.EditorTools.Campaign.CampaignAssets;

namespace AlienDefense.EditorTools.Campaign
{
    /// <summary>Level-select illustration in the same style as Map1-3 (a small isometric "island tile" diorama on a
    /// transparent background), built from the level's OWN kit models in a temporary scene and rendered to
    /// Art/Sprite/MainMenu/Level/Map{N}.png (+ a desaturated _Locked copy). Nothing in the project scenes changes;
    /// the previously open scene is reopened afterwards.</summary>
    public static partial class CampaignPreviewDiorama
    {
        private const string LevelArt = "Assets/_Game/Art/Sprite/MainMenu/Level";
        private const int Width = 1440, Height = 1080; // multiples of 4 (ASTC), 4:3 like Map3

        [MenuItem("AlienDefense/Campaign/Render Level 04 Preview (Diorama)")]
        public static void RenderLevel04FromMenu()
        {
            Debug.Log(RenderLevel04());
        }

        public static string RenderLevel04()
        {
            string previous = EditorSceneManager.GetActiveScene().path;
            if (EditorSceneManager.GetActiveScene().isDirty)
            {
                EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            }

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            try
            {
                BuildLevel04AlienDiorama();
                // bright alien noon with a lavender ambient and a magenta rim from behind; the level's own post profile
                SetupLighting(new Color(1f, 0.97f, 1f), 1.35f, new Color(0.66f, 0.62f, 0.95f), new Color(0.55f, 0.5f, 0.78f), new Color(0.3f, 0.26f, 0.45f));
                AddRim(new Color(1f, 0.45f, 0.85f), 0.6f, new Vector3(35f, 40f, 0f));
                AddPost("Assets/_Game/Settings/Volumes/PP_Level04.asset");
                return Render(4, new Vector3(0f, 2.2f, 0f), 31f, 19f);
            }
            finally
            {
                if (!string.IsNullOrEmpty(previous))
                {
                    EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
                }
            }
        }

        // ------------------------------------------------------------------ Level 04 diorama

        private static GameObject P(string name)
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabRoot + "/Urban/PF_Urban_" + name + ".prefab");
        }

        private static void Put(string prefab, float x, float z, float yaw, float y = 0f, float scale = 1f)
        {
            GameObject source = P(prefab);
            if (source == null)
            {
                Debug.LogWarning("[Diorama] missing prefab " + prefab);
                return;
            }

            var go = (GameObject)PrefabUtility.InstantiatePrefab(source);
            go.transform.SetPositionAndRotation(new Vector3(x, y, z), Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = Vector3.one * scale;
        }

        /// <summary>22 x 22 m tile: pavement top with a curved neon street, the Signal Tower at the back, a shop and a
        /// townhouse on the two back edges, a park corner in front; layered rock / asphalt sides with neon trim.</summary>
        private static void BuildLevel04Diorama()
        {
            const float half = 11f;
            Material pavement = Mat("Diorama", "Pavement", Hex(0xA6A0C4), 0.2f);
            Material asphalt = Mat("Diorama", "Asphalt", Hex(0x34364C), 0.15f);
            Material rockTop = Mat("Diorama", "RockTop", Hex(0x5E5478), 0.1f);
            Material rock = Mat("Diorama", "Rock", Hex(0x463E5E), 0.1f);
            Material grass = Mat("Diorama", "Grass", Hex(0x4C9A6E), 0.15f);
            Material kerb = Mat("Urban", "Kerb", Hex(0xD6D2E2), 0.25f);
            Material white = Mat("Urban", "LineWhite", Hex(0xF4F2FA), 0.3f, 0f, Hex(0xF4F2FA) * 0.15f);
            Material yellow = Mat("Urban", "LineYellow", Hex(0xFFC857), 0.3f, 0f, Hex(0xFFC857) * 0.35f);
            Material pink = Glow("Urban", "NeonPink", Hex(0xFF4FA3), 3.2f);
            Material cyan = Glow("Urban", "NeonCyan", Hex(0x3FE0FF), 2.8f);

            // --- the tile body: pavement slab, asphalt band, two stepped rock layers, a tapered underside
            var tile = new ProcMesh();
            using (tile.At(new Vector3(0f, -0.2f, 0f)))
            {
                tile.BevelBox(pavement, new Vector3(half * 2f, 0.4f, half * 2f), 0.08f);
            }

            using (tile.At(new Vector3(0f, -0.55f, 0f)))
            {
                tile.BevelBox(asphalt, new Vector3(half * 2f - 0.1f, 0.3f, half * 2f - 0.1f), 0.06f);
            }

            using (tile.At(new Vector3(0f, -1.5f, 0f)))
            {
                tile.BevelBox(rockTop, new Vector3(half * 2f - 0.3f, 1.6f, half * 2f - 0.3f), 0.25f);
            }

            using (tile.At(new Vector3(0f, -4.6f, 0f)))
            {
                tile.Extrude(rock, RoundedRectPoly(16f, 2.5f), 2.3f, -2.6f); // tapers toward the bottom
            }

            // neon trim along the two front edges (the ones the camera sees) + a cyan band under them
            foreach (float s in new[] { 0f, 1f })
            {
                using (tile.At(s == 0f ? new Vector3(half + 0.04f, -0.25f, 0f) : new Vector3(0f, -0.25f, half + 0.04f), new Vector3(0f, s == 0f ? 90f : 0f, 0f)))
                {
                    tile.Box(pink, new Vector3(half * 2f - 0.5f, 0.08f, 0.06f));
                    using (tile.At(new Vector3(0f, -0.62f, 0f)))
                    {
                        tile.Box(cyan, new Vector3(half * 2f - 0.6f, 0.05f, 0.05f));
                    }
                }
            }

            // paving seams every 1.6 m (the street and the lawn cover them where they are)
            Material seam = Mat("Diorama", "PavementSeam", Hex(0x857EA6), 0.2f);
            for (float c = -half + 1.6f; c < half - 0.5f; c += 1.6f)
            {
                using (tile.At(new Vector3(c, 0.002f, 0f)))
                {
                    tile.Box(seam, new Vector3(0.05f, 0.004f, half * 2f - 0.3f));
                }

                using (tile.At(new Vector3(0f, 0.002f, c)))
                {
                    tile.Box(seam, new Vector3(half * 2f - 0.3f, 0.004f, 0.05f));
                }
            }

            // front park corner (grass) and a little lawn by the tower
            using (tile.At(new Vector3(6.6f, 0.005f, 6.6f)))
            {
                tile.Extrude(grass, RoundedRectPoly(8f, 2.2f), 0.06f);
            }

            // --- curved street: asphalt, kerbs, white edge lines, dashed yellow centre line, crosswalk
            Vector3[] road = ProcMesh.Bezier(new Vector3(half + 0.4f, 0.01f, -1.6f), new Vector3(1.8f, 0.01f, -1.6f),
                new Vector3(-1.6f, 0.01f, 1.8f), new Vector3(-1.6f, 0.01f, half + 0.4f), 28);
            tile.Strip(asphalt, road, 4.4f, 0f, 0.02f);
            tile.Strip(kerb, road, 0.24f, 2.3f, 0.14f);
            tile.Strip(kerb, road, 0.24f, -2.3f, 0.14f);
            var raised = new List<Vector3>();
            foreach (Vector3 p in road)
            {
                raised.Add(p + Vector3.up * 0.022f);
            }

            tile.Strip(white, raised, 0.12f, 1.85f);
            tile.Strip(white, raised, 0.12f, -1.85f);
            tile.Strip(yellow, raised, 0.14f, 0f, 0f, 1.4f, 1.0f);
            for (int k = -3; k <= 3; k++)
            {
                using (tile.At(new Vector3(7.2f, 0.035f, -1.6f + k * 0.6f)))
                {
                    tile.Box(white, new Vector3(2.0f, 0.02f, 0.32f));
                }
            }

            Save(tile, "Tile");

            // --- buildings and the landmark
            Put("SignalTower", -5.2f, -5.2f, 45f);
            Put("Shopfront_0", 6.2f, -7.4f, 0f);
            Put("Townhouse_1", -7.6f, 6.4f, 90f);

            // --- street life
            Put("Taxi_0", 3.6f, -1.1f, 180f);
            Put("Taxi_1", -1.1f, 6.8f, 90f);
            Put("StreetLamp", 3.2f, 1.6f, 200f);
            Put("StreetLamp", 9.2f, -4.6f, 0f);
            Put("StringLights", 5.2f, -1.6f, 0f, 4.4f);
            Put("StringLights", -1.6f, 4.8f, 90f, 4.4f);
            Put("VendingMachine_0", 1.2f, -4.6f, 0f);
            Put("VendingMachine_1", 2.4f, -4.6f, 0f);
            Put("DrinkCrate", 3.4f, -4.4f, 15f);
            Put("ParasolTable", 7.2f, 6.2f, 0f);
            Put("CafeChair", 8.6f, 6.4f, -90f);
            Put("CafeChair", 5.9f, 6.0f, 90f);
            Put("CafeChair", 7.3f, 7.7f, 180f);
            Put("Bench", 9.6f, 2.8f, -90f);
            Put("PotPlant", 4.6f, 9.6f, 0f);
            Put("PotPlant", 9.8f, 9.5f, 0f);
            Put("Planter", 2.6f, 3.6f, 45f);
            Put("Hydrant", 4.6f, 2.2f, 0f);
            Put("TrafficCone", 9.4f, 0.8f, 0f);
            Put("TrafficCone", 8.6f, 0.9f, 0f);
            Put("Barrier", -3.8f, 2.6f, 45f);
            Put("Moped", -3.2f, 9.6f, 0f);
            Put("SandwichSign", 5.2f, -3.9f, 20f);
            Put("TrashBin", -4.2f, 0.6f, 0f);
            Put("Crate", -9.2f, 1.4f, 10f);
            Put("DeliveryBoxes", -9.4f, 2.6f, -15f);
        }

        // ------------------------------------------------------------------ Level 04 "Alien Metropolis" diorama (2026-11-19)

        private static void PutAlien(string prefab, float x, float z, float yaw, float scale = 1f)
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabRoot + "/Alien/PF_Alien_" + prefab + ".prefab");
            if (source == null)
            {
                Debug.LogWarning("[Diorama] missing prefab PF_Alien_" + prefab);
                return;
            }

            var go = (GameObject)PrefabUtility.InstantiatePrefab(source);
            go.transform.SetPositionAndRotation(new Vector3(x, 0f, z), Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = Vector3.one * scale;
        }

        private static List<Vector3> Circle(Vector3 centre, float radius, int segments, float y)
        {
            var points = new List<Vector3>();
            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                points.Add(centre + new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius));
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

        private static Vector2[] Star(float outer, float inner, int points)
        {
            var poly = new Vector2[points * 2];
            for (int i = 0; i < poly.Length; i++)
            {
                float a = i * Mathf.PI / points + Mathf.PI / 2f;
                float r = i % 2 == 0 ? outer : inner;
                poly[i] = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
            }

            return poly;
        }

        /// <summary>The Level 04 map as it is now (Alien Metropolis, user 2026-11-19): a 28 m island tile whose centre is
        /// the circus - the Signal Tower inside the orbiting Nexus rings on a silver plaza with the purple necro star and
        /// cyan glow rings, ringed by a dark road with yellow edge lines - and radial streets with crosswalks to the
        /// front edges. Front corner: a teal lawn with a dome house and purple bulb trees; right: a neon shop row; left:
        /// a capsule house. Hover cars / taxi pods on the roads, alien lamps, holo pillars, planters and bollards.
        /// Models are the level's own AlienKit / UrbanKit prefabs; tile and road meshes are generated here.</summary>
        private static void BuildLevel04AlienDiorama()
        {
            const float half = 14f;
            var c = new Vector3(-3f, 0f, -3f);    // circus centre (the tower) - back of the tile, the camera looks from +x +z
            const float plazaR = 7.0f, roadIn = 7.4f, roadOut = 10.6f;
            Material pavement = Mat("Diorama", "AlienPavement", Hex(0xC9D2E6), 0.25f);
            Material seam = Mat("Diorama", "AlienPavementSeam", Hex(0xA9B2CC), 0.2f);
            Material asphalt = Mat("Diorama", "AlienAsphalt", Hex(0x2B2F4A), 0.15f);
            Material side = Mat("Diorama", "AlienSide", Hex(0x34405E), 0.1f);
            Material underside = Mat("Diorama", "AlienUnderside", Hex(0x151C46), 0.1f);
            Material lawn = Mat("Diorama", "AlienLawn", Hex(0x2E9C86), 0.15f);
            Material plaza = Mat("Diorama", "AlienPlaza", Hex(0xE4E8F4), 0.3f);
            Material plazaBlue = Mat("Diorama", "AlienPlazaBlue", Hex(0x6E78B8), 0.25f);
            Material star = Mat("Diorama", "AlienStar", Hex(0x6536BC), 0.3f, 0f, Hex(0x6536BC) * 0.25f);
            Material kerb = Mat("Diorama", "AlienKerb", Hex(0xE8ECF6), 0.3f);
            Material white = Mat("Diorama", "AlienLineWhite", Hex(0xF4F2FA), 0.3f, 0f, Hex(0xF4F2FA) * 0.15f);
            Material yellow = Mat("Diorama", "AlienLineYellow", Hex(0xFFC46C), 0.3f, 0f, Hex(0xFFC46C) * 0.45f);
            Material cyan = Glow("Diorama", "AlienGlowCyan", Hex(0x36DCEC), 2.6f);
            Material magenta = Glow("Diorama", "AlienGlowMagenta", Hex(0xF64DB7), 3.0f);

            var tile = new ProcMesh();
            // --- island body: pavement slab, a midnight band with neon trim, a tapered underside
            using (tile.At(new Vector3(0f, -0.2f, 0f)))
            {
                tile.BevelBox(pavement, new Vector3(half * 2f, 0.4f, half * 2f), 0.1f);
            }

            using (tile.At(new Vector3(0f, -1.25f, 0f)))
            {
                tile.BevelBox(side, new Vector3(half * 2f - 0.3f, 1.7f, half * 2f - 0.3f), 0.25f);
            }

            using (tile.At(new Vector3(0f, -5.3f, 0f)))
            {
                tile.Extrude(underside, RoundedRectPoly(20f, 3f), 2.8f, -3f);
            }

            foreach (float s in new[] { 0f, 1f })
            {
                using (tile.At(s == 0f ? new Vector3(half + 0.04f, -0.28f, 0f) : new Vector3(0f, -0.28f, half + 0.04f), new Vector3(0f, s == 0f ? 90f : 0f, 0f)))
                {
                    tile.Box(magenta, new Vector3(half * 2f - 0.5f, 0.09f, 0.06f));
                    using (tile.At(new Vector3(0f, -0.75f, 0f)))
                    {
                        tile.Box(cyan, new Vector3(half * 2f - 0.6f, 0.06f, 0.05f));
                    }
                }
            }

            // paving seams (roads, lawns and the plaza cover them)
            for (float k = -half + 2f; k < half - 0.5f; k += 2f)
            {
                using (tile.At(new Vector3(k, 0.002f, 0f)))
                {
                    tile.Box(seam, new Vector3(0.05f, 0.004f, half * 2f - 0.3f));
                }

                using (tile.At(new Vector3(0f, 0.002f, k)))
                {
                    tile.Box(seam, new Vector3(half * 2f - 0.3f, 0.004f, 0.05f));
                }
            }

            // --- front lawn (teal, like the map's park blocks) and two side verges
            using (tile.At(new Vector3(9.4f, 0.006f, 9.4f)))
            {
                tile.Extrude(lawn, RoundedRectPoly(8.4f, 2.4f), 0.07f);
            }

            using (tile.At(new Vector3(10.4f, 0.006f, -11.4f)))
            {
                tile.Extrude(lawn, ProcMesh.RoundedRect(6.4f, 3.6f, 1.2f, 3), 0.07f);
            }

            using (tile.At(new Vector3(-11.4f, 0.006f, 10.4f)))
            {
                tile.Extrude(lawn, ProcMesh.RoundedRect(3.6f, 6.4f, 1.2f, 3), 0.07f);
            }

            // --- radial streets (under the ring so the ring's kerbs sit on top), crosswalks near the circus
            foreach (int axis in new[] { 0, 1, 2, 3 })
            {
                Vector3 dir = axis == 0 ? Vector3.right : axis == 1 ? Vector3.forward : axis == 2 ? Vector3.left : Vector3.back;
                // out to the tile edge (the back streets are short: the circus nearly fills the back corner)
                float from = roadIn + 0.5f;
                float to = axis == 0 ? half - 0.05f - c.x : axis == 1 ? half - 0.05f - c.z : axis == 2 ? half - 0.05f + c.x : half - 0.05f + c.z;
                var line = new List<Vector3> { c + dir * from + Vector3.up * 0.012f, c + dir * Mathf.Max(from + 0.5f, to) + Vector3.up * 0.012f };
                tile.Strip(asphalt, line, 3.6f, 0f, 0.012f);
                tile.Strip(kerb, line, 0.22f, 1.9f, 0.13f);
                tile.Strip(kerb, line, 0.22f, -1.9f, 0.13f);
                var paint = new List<Vector3> { line[0] + Vector3.up * 0.012f, line[1] + Vector3.up * 0.012f };
                tile.Strip(yellow, paint, 0.12f, 1.5f);
                tile.Strip(yellow, paint, 0.12f, -1.5f);
                tile.Strip(white, paint, 0.12f, 0f, 0f, 1.2f, 1.0f);
                if (axis < 2)
                {
                    Vector3 across = Vector3.Cross(Vector3.up, dir);
                    for (int s = -3; s <= 3; s++)
                    {
                        using (tile.At(c + dir * (roadOut + 1.6f) + across * (s * 0.48f) + Vector3.up * 0.03f, Quaternion.LookRotation(dir).eulerAngles))
                        {
                            tile.Box(white, new Vector3(0.26f, 0.02f, 1.6f));
                        }
                    }
                }
            }

            // --- the circus: ring road with kerbs and yellow edge lines, the plaza with the necro star and glow rings
            float roadR = (roadIn + roadOut) * 0.5f;
            tile.Strip(asphalt, Circle(c, roadR, 72, 0.02f), roadOut - roadIn, 0f, 0.02f);
            tile.Strip(kerb, Circle(c, roadOut + 0.1f, 72, 0f), 0.22f, 0f, 0.14f);
            tile.Strip(kerb, Circle(c, roadIn - 0.1f, 72, 0f), 0.22f, 0f, 0.14f);
            tile.Strip(yellow, Circle(c, roadOut - 0.35f, 72, 0.045f), 0.12f);
            tile.Strip(yellow, Circle(c, roadIn + 0.35f, 72, 0.045f), 0.12f);
            tile.Strip(white, Circle(c, roadR, 72, 0.045f), 0.12f, 0f, 0f, 1.2f, 1.0f);
            using (tile.At(c + Vector3.up * 0.02f))
            {
                tile.Extrude(plaza, Disc(plazaR, 72), 0.14f);
            }

            using (tile.At(c + Vector3.up * 0.16f))
            {
                tile.Extrude(plazaBlue, Disc(5.4f, 72), 0.02f);
            }

            using (tile.At(c + Vector3.up * 0.185f, new Vector3(0f, 22.5f, 0f)))
            {
                tile.Extrude(star, Star(5.2f, 2.6f, 8), 0.02f);
            }

            tile.Strip(cyan, Circle(c, plazaR - 0.25f, 72, 0.17f), 0.1f);
            tile.Strip(cyan, Circle(c, 5.55f, 72, 0.19f), 0.08f);
            Save(tile, "AlienTile");

            // --- landmark: the Signal Tower inside the orbiting Nexus rings
            GameObject tower = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabRoot + "/Urban/PF_Urban_SignalTower.prefab");
            if (tower != null)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(tower);
                go.transform.SetPositionAndRotation(c + Vector3.up * 0.2f, Quaternion.Euler(0f, 45f, 0f));
                go.transform.localScale = Vector3.one * 0.62f;
            }

            PutAlien("NexusRings", c.x, c.z, 20f, 0.82f);

            // purple bulb trees round the plaza rim (front half), holo pillars at the plaza mouths
            foreach (float deg in new[] { 15f, 40f, 75f, 100f, -20f, 125f })
            {
                float a = deg * Mathf.Deg2Rad;
                Vector3 p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (plazaR - 0.9f);
                PutAlien(deg % 2f == 0f ? "TreeBulb" : "TreeStar", p.x, p.z, deg * 3f, 0.62f);
            }

            PutAlien("HoloPillar_0", c.x + plazaR - 0.6f, c.z - 2.4f, 0f, 0.6f);
            PutAlien("HoloPillar_0", c.x - 2.4f, c.z + plazaR - 0.6f, 90f, 0.6f);

            // --- front lawn: dome house, trees, a planter and a bench
            PutAlien("House_Dome", 10.2f, 10.0f, 225f, 0.78f);
            PutAlien("TreeBulb", 5.8f, 12.4f, 30f, 0.8f);
            PutAlien("TreeBulb", 12.4f, 5.8f, 75f, 0.8f);
            PutAlien("TreeSpiral", 6.6f, 6.9f, 10f, 0.75f);
            PutAlien("AlienPlanter", 13.0f, 13.0f, 0f, 0.8f);
            PutAlien("TechBench", 8.2f, 5.6f, 180f, 0.7f);

            // --- right: a neon shop with a holo ad, vending pod and balloon orbs; a lawn strip with trees
            PutAlien("Shop_2", 9.6f, -7.6f, 0f, 0.82f);
            PutAlien("HoloAd_0", 5.4f, -5.9f, 0f, 0.65f);
            PutAlien("VendingPod", 13.0f, -5.6f, 0f, 0.8f);
            PutAlien("BalloonOrbs", 6.4f, -5.4f, 0f, 0.8f);
            PutAlien("TreeCrystal", 8.0f, -11.6f, 0f, 0.9f);
            PutAlien("TreeBulb", 12.6f, -11.5f, 40f, 0.7f);

            // --- left: capsule house facing the street, trees on its verge
            PutAlien("House_Capsule", -8.6f, 9.8f, 90f, 0.82f);
            PutAlien("TreeStar", -11.5f, 6.0f, 0f, 0.7f);
            PutAlien("TreeBulb", -11.6f, 13.0f, 20f, 0.7f);
            PutAlien("HydroTower", -5.8f, 13.0f, 0f, 0.7f);

            // --- street life: hover traffic on the circus and the radial streets, lamps and bollards at the corners
            float carR = roadR + 0.75f;
            foreach (var car in new[] { ("HoverCar_0", 28f), ("TaxiPod", 62f), ("HoverCar_1", -8f) })
            {
                float a = car.Item2 * Mathf.Deg2Rad;
                Vector3 p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * carR;
                PutAlien(car.Item1, p.x, p.z, -car.Item2, 0.85f); // counter-clockwise, tangent to the ring
            }

            PutAlien("TaxiPod", 11.8f, c.z + 0.9f, 270f, 0.85f);
            PutAlien("HoverCar_1", c.x - 0.9f, 12.0f, 180f, 0.85f);
            foreach (var lamp in new[] { new Vector3(4.6f, 0f, 1.6f), new Vector3(1.6f, 0f, 4.6f), new Vector3(12.8f, 0f, -0.6f), new Vector3(-0.6f, 0f, 12.8f), new Vector3(5.0f, 0f, -9.6f) })
            {
                PutAlien("StreetLampAlien", lamp.x, lamp.z, Mathf.Atan2(c.x - lamp.x, c.z - lamp.z) * Mathf.Rad2Deg, 0.75f);
            }

            foreach (var b in new[] { new Vector3(3.2f, 0f, 2.2f), new Vector3(2.2f, 0f, 3.2f), new Vector3(9.0f, 0f, 1.2f), new Vector3(1.2f, 0f, 9.0f) })
            {
                PutAlien("NeonBollard", b.x, b.z, 0f, 0.9f);
            }

            PutAlien("ShrubNeon", 3.8f, 6.2f, 0f, 1.2f);
            PutAlien("ShrubNeon", 6.2f, 3.8f, 0f, 1.2f);
        }

        private static Vector2[] RoundedRectPoly(float size, float radius)
        {
            return ProcMesh.RoundedRect(size, size, radius, 3);
        }

        private static void Save(ProcMesh pm, string name)
        {
            Mesh mesh = SaveMesh("Diorama", "Level04_" + name, pm.ToMesh("SM_Diorama_Level04_" + name));
            var go = new GameObject("Diorama_" + name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = pm.Materials;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ------------------------------------------------------------------ lighting + render

        private static void SetupLighting(Color sun, float intensity, Color sky, Color equator, Color ground)
        {
            var go = new GameObject("Key");
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = sun;
            light.intensity = intensity;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.55f;
            go.transform.rotation = Quaternion.Euler(52f, 205f, 0f);
            RenderSettings.sun = light;
            RenderSettings.skybox = null;
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = equator;
            RenderSettings.ambientGroundColor = ground;
        }

        /// <summary>Illustration grade (the painted Map1-3 are much more saturated than a lit render): +45%
        /// saturation, +12% contrast around mid grey, a touch brighter. Alpha untouched.</summary>
        private static Color Grade(Color c)
        {
            float grey = c.grayscale;
            Color s = Color.LerpUnclamped(new Color(grey, grey, grey, c.a), c, 1.45f);
            s.r = Mathf.Clamp01((s.r - 0.5f) * 1.12f + 0.5f + 0.03f);
            s.g = Mathf.Clamp01((s.g - 0.5f) * 1.12f + 0.5f + 0.03f);
            s.b = Mathf.Clamp01((s.b - 0.5f) * 1.12f + 0.5f + 0.03f);
            s.a = c.a;
            return s;
        }

        private static void AddRim(Color color, float intensity, Vector3 euler)
        {
            var go = new GameObject("Rim");
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            go.transform.rotation = Quaternion.Euler(euler);
        }

        private static void AddPost(string profilePath)
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (profile == null)
            {
                return;
            }

            var go = new GameObject("DioramaVolume");
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        private static Texture2D Shot(Vector3 target, float pitch, float fov, int rw, int rh, bool post)
        {
            var go = new GameObject("DioramaCamera");
            var camera = go.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            camera.allowHDR = post;
            camera.allowMSAA = true;
            camera.fieldOfView = fov;
            camera.nearClipPlane = 1f;
            camera.farClipPlane = 500f;
            camera.aspect = rw / (float)rh;
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = post;
            data.antialiasing = AntialiasingMode.None;
            data.renderShadows = true;
            Vector3 dir = Quaternion.Euler(pitch, 225f, 0f) * Vector3.forward;
            go.transform.position = target - dir * 115f;
            go.transform.rotation = Quaternion.LookRotation(dir);
            var rt = new RenderTexture(rw, rh, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            camera.targetTexture = rt;
            camera.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rw, rh, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, rw, rh), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            camera.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(go);
            return tex;
        }

        /// <summary>Renders from the front corner (yaw 45) twice - with the level's post (bloom, grading) for colour and
        /// without it for a clean alpha mask - merges them (colour un-premultiplied over the black clear), crops to the
        /// content and fits it into the 1440 x 1080 canvas with a small margin.</summary>
        private static string Render(int level, Vector3 target, float pitch, float fov)
        {
            const int rw = 2400, rh = 1800;
            Texture2D mask = Shot(target, pitch, fov, rw, rh, false);
            Texture2D color = Shot(target, pitch, fov, rw, rh, true);
            Color32[] alpha = mask.GetPixels32();
            Color32[] rgb = color.GetPixels32();
            var merged = new Color32[alpha.Length];
            for (int i = 0; i < merged.Length; i++)
            {
                byte a = alpha[i].a;
                if (a == 0)
                {
                    merged[i] = new Color32(0, 0, 0, 0);
                    continue;
                }

                float inv = 255f / a;
                merged[i] = new Color32((byte)Mathf.Min(255f, rgb[i].r * (a < 250 ? inv : 1f)), (byte)Mathf.Min(255f, rgb[i].g * (a < 250 ? inv : 1f)),
                    (byte)Mathf.Min(255f, rgb[i].b * (a < 250 ? inv : 1f)), a);
            }

            Object.DestroyImmediate(mask);
            var raw = color;
            raw.SetPixels32(merged);
            raw.Apply();

            Color32[] px = merged;
            int minX = rw, minY = rh, maxX = 0, maxY = 0;
            for (int y = 0; y < rh; y++)
            {
                for (int x = 0; x < rw; x++)
                {
                    if (px[y * rw + x].a > 8)
                    {
                        minX = Mathf.Min(minX, x);
                        maxX = Mathf.Max(maxX, x);
                        minY = Mathf.Min(minY, y);
                        maxY = Mathf.Max(maxY, y);
                    }
                }
            }

            if (maxX <= minX || maxY <= minY)
            {
                Object.DestroyImmediate(raw);
                return "[Diorama] nothing rendered (alpha empty) - check the camera.";
            }

            // fit the content box into the canvas with a 3% margin, keep the aspect
            float cw = maxX - minX + 1, ch = maxY - minY + 1;
            float scale = Mathf.Min(Width * 0.985f / cw, Height * 0.985f / ch); // fill the frame like the painted Map1-3
            float ox = (Width - cw * scale) * 0.5f, oy = (Height - ch * scale) * 0.5f;
            var output = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            var outPx = new Color[Width * Height];
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    float sx = (x - ox) / scale + minX, sy = (y - oy) / scale + minY;
                    if (sx < minX - 1 || sy < minY - 1 || sx > maxX + 1 || sy > maxY + 1)
                    {
                        outPx[y * Width + x] = new Color(0f, 0f, 0f, 0f);
                        continue;
                    }

                    outPx[y * Width + x] = Grade(raw.GetPixelBilinear(sx / rw, sy / rh));
                }
            }

            Object.DestroyImmediate(raw);
            output.SetPixels(outPx);
            output.Apply();
            string path = LevelArt + "/Map" + level + ".png";
            string locked = LevelArt + "/Map" + level + "_Locked.png";
            File.WriteAllBytes(path, output.EncodeToPNG());
            for (int i = 0; i < outPx.Length; i++)
            {
                float g = outPx[i].grayscale * 0.75f;
                outPx[i] = new Color(g, g, g, outPx[i].a);
            }

            output.SetPixels(outPx);
            File.WriteAllBytes(locked, output.EncodeToPNG());
            Object.DestroyImmediate(output);
            AssetDatabase.ImportAsset(path);
            AssetDatabase.ImportAsset(locked);
            CampaignLevelBuilder.EnsureSprite(path);
            CampaignLevelBuilder.EnsureSprite(locked);
            return "[Diorama] " + path + " + " + locked + " (" + Width + "x" + Height + ", content " + cw + "x" + ch + " px before fit).";
        }
    }
}
