using System.Collections.Generic;
using AlienDefense.Core;
using AlienDefense.EditorTools.TowerModels;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static AlienDefense.EditorTools.Campaign.CampaignAssets;

namespace AlienDefense.EditorTools.Campaign
{
    /// <summary>Level 05 "Abyssal Nexus" level-select illustration (2026-11-20), same pipeline as Level 04: a 28 m
    /// sea-floor island tile built from the level's own SeaKit models (SeaLit materials, so the caustics web shows)
    /// in a temporary scene, rendered to Map5.png + Map5_Locked.png and assigned to the LevelCatalog entry.
    /// Back corner: the Grand Pearl Palace on a pearl plaza; an S-shaped teal transit corridor (aqua edge light,
    /// violet dashes, lane posts, a transit gate) crossing to the front; coral homes in the front corner, the
    /// research labs on the right, the neon shell towers on the left; reef, kelp and anemones on the rims; a manta,
    /// a turtle, fish schools, crystal jellyfish, a giant jelly and a passenger submarine swimming above.</summary>
    public static partial class CampaignPreviewDiorama
    {
        private const string CatalogPath = "Assets/_Game/Data/Levels/LevelCatalog.asset";

        [MenuItem("AlienDefense/Campaign/Render Level 05 Preview (Diorama)")]
        public static void RenderLevel05FromMenu()
        {
            Debug.Log(RenderLevel05());
        }

        public static string RenderLevel05()
        {
            string previous = EditorSceneManager.GetActiveScene().path;
            if (EditorSceneManager.GetActiveScene().isDirty)
            {
                EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            }

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            try
            {
                Shader.SetGlobalFloat("_L05CausticsOff", 0f);
                BuildLevel05OceanDiorama();
                // underwater daylight: a cool white key, sea-blue trilight ambient, aqua + magenta rims
                SetupLighting(new Color(0.95f, 1f, 1f), 1.25f, new Color(0.46f, 0.7f, 0.86f), new Color(0.32f, 0.5f, 0.64f), new Color(0.16f, 0.2f, 0.33f));
                AddRim(new Color(0.35f, 1f, 0.9f), 0.5f, new Vector3(35f, 40f, 0f));
                AddRim(new Color(0.9f, 0.4f, 1f), 0.3f, new Vector3(30f, 130f, 0f));
                AddPost("Assets/_Game/Settings/Volumes/PP_Level05.asset");
                string result = Render(5, new Vector3(0f, 3.2f, 0f), 31f, 21f);
                return result + " " + AssignCatalogPreview(5);
            }
            finally
            {
                if (!string.IsNullOrEmpty(previous))
                {
                    EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
                }
            }
        }

        /// <summary>Points the catalog entry of level_0N at Map{N}.png / Map{N}_Locked.png.</summary>
        private static string AssignCatalogPreview(int level)
        {
            string id = "level_" + level.ToString("00");
            var catalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>(CatalogPath);
            int index = catalog != null ? catalog.IndexOf(id) : -1;
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(LevelArt + "/Map" + level + ".png");
            var locked = AssetDatabase.LoadAssetAtPath<Sprite>(LevelArt + "/Map" + level + "_Locked.png");
            if (index < 0 || sprite == null)
            {
                return "WARNING: catalog entry " + id + " or sprite missing - preview not assigned.";
            }

            var so = new SerializedObject(catalog);
            SerializedProperty entry = so.FindProperty("_entries").GetArrayElementAtIndex(index);
            entry.FindPropertyRelative("_menuPreviewSprite").objectReferenceValue = sprite;
            entry.FindPropertyRelative("_menuPreviewSpriteLocked").objectReferenceValue = locked != null ? locked : sprite;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            return "Catalog " + id + " (entry " + index + ") now uses Map" + level + ".png / Map" + level + "_Locked.png.";
        }

        // ------------------------------------------------------------------ Level 05 diorama

        private static GameObject PutSea(string prefab, Vector3 position, float yaw, float scale = 1f, float pitch = 0f, float roll = 0f)
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabRoot + "/Sea/PF_Sea_" + prefab + ".prefab");
            if (source == null)
            {
                Debug.LogWarning("[Diorama] missing prefab PF_Sea_" + prefab);
                return null;
            }

            var go = (GameObject)PrefabUtility.InstantiatePrefab(source);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(pitch, yaw, roll));
            go.transform.localScale = Vector3.one * scale;
            return go;
        }

        private static void SaveSea(ProcMesh pm, string name)
        {
            Mesh mesh = SaveMesh("Diorama", "Level05_" + name, pm.ToMesh("SM_Diorama_Level05_" + name));
            var go = new GameObject("Diorama_" + name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = pm.Materials;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static Vector2[] Blob(float radius, int segments, int seed)
        {
            var points = new Vector2[segments];
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                float r = radius * (1f + 0.16f * Mathf.Sin(a * 3f + seed) + 0.08f * Mathf.Sin(a * 5f + seed * 2.3f));
                points[i] = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
            }

            return points;
        }

        private static void Corridor(ProcMesh tile, List<Vector3> path, Material kerb, Material road, Material edge, Material violet, Material centre)
        {
            tile.Strip(kerb, path, 4.3f, 0f, 0.035f);
            var raised = new List<Vector3>();
            foreach (Vector3 p in path)
            {
                raised.Add(p + Vector3.up * 0.035f);
            }

            tile.Strip(road, raised, 3.4f, 0f, 0.03f);
            tile.Strip(kerb, raised, 0.35f, 1.6f, 0.14f);
            tile.Strip(kerb, raised, 0.35f, -1.6f, 0.14f);
        }

        private static void BuildLevel05OceanDiorama()
        {
            const float half = 14f;
            var palace = new Vector3(-6.2f, 0f, -6.2f); // back corner (the camera looks from +x +z)
            Material sand = Level05Atmosphere.Sea("Dio_Sand", Hex(0xD3C59E), 0.15f);
            Material grass = Level05Atmosphere.Sea("Dio_SeaGrass", Hex(0x4FB487), 0.2f);
            Material rubble = Level05Atmosphere.Sea("Dio_CoralRubble", Hex(0xEE8FA6), 0.2f);
            Material turquoise = Level05Atmosphere.Sea("Dio_MossRock", Hex(0x556863), 0.15f);
            Material navy = Level05Atmosphere.Sea("Dio_Navy", Hex(0x0B2C52), 0.3f);
            Material abyss = Level05Atmosphere.Sea("Dio_Abyss", Hex(0x241C48), 0.15f);
            Material kerb = Level05Atmosphere.Sea("Dio_Kerb", Hex(0x55686A), 0.15f);
            Material road = Level05Atmosphere.Sea("Dio_Road", Hex(0xA9BBB2), 0.3f);
            Material pearl = Level05Atmosphere.Sea("Dio_Pavers", Hex(0xD9C59A), 0.2f);
            Material edge = Level05Atmosphere.SeaGlow("Dio_GlowAqua", Hex(0x45F4D3), 2.4f);
            Material violet = Level05Atmosphere.SeaGlow("Dio_GlowMagenta", Hex(0xE15FFF), 2.4f);
            Material centre = Level05Atmosphere.SeaGlow("Dio_GlowJelly", Hex(0x85CFFF), 1.8f);
            Material bubble = Level05Atmosphere.SeaGlow("Dio_Bubble", Hex(0xDDF8FF), 0.9f);

            var tile = new ProcMesh();
            // --- island body: sand top, a deep-navy band with aqua / magenta light trim, a dark abyss underside
            using (tile.At(new Vector3(0f, -0.2f, 0f)))
            {
                tile.BevelBox(sand, new Vector3(half * 2f, 0.4f, half * 2f), 0.12f);
            }

            using (tile.At(new Vector3(0f, -1.25f, 0f)))
            {
                tile.BevelBox(navy, new Vector3(half * 2f - 0.3f, 1.7f, half * 2f - 0.3f), 0.25f);
            }

            using (tile.At(new Vector3(0f, -5.3f, 0f)))
            {
                tile.Extrude(abyss, RoundedRectPoly(20f, 3f), 2.8f, -3f);
            }

            foreach (float s in new[] { 0f, 1f })
            {
                using (tile.At(s == 0f ? new Vector3(half + 0.04f, -0.28f, 0f) : new Vector3(0f, -0.28f, half + 0.04f), new Vector3(0f, s == 0f ? 90f : 0f, 0f)))
                {
                    tile.Box(edge, new Vector3(half * 2f - 0.5f, 0.09f, 0.06f));
                    using (tile.At(new Vector3(0f, -0.75f, 0f)))
                    {
                        tile.Box(violet, new Vector3(half * 2f - 0.6f, 0.06f, 0.05f));
                    }
                }
            }

            // --- sea-floor patches: sea grass, coral rubble, deep turquoise (the district colours of the map)
            var patches = new (Vector3 p, float r, Material m)[]
            {
                (new Vector3(9.6f, 0f, 9.4f), 4.4f, grass), (new Vector3(12.0f, 0f, 3.6f), 1.8f, rubble), (new Vector3(4.8f, 0f, 12.2f), 1.7f, rubble),
                (new Vector3(9.2f, 0f, -8.8f), 4.0f, turquoise), (new Vector3(-9.4f, 0f, 8.6f), 3.6f, turquoise), (new Vector3(-11.2f, 0f, -0.5f), 2.2f, grass),
                (new Vector3(0.5f, 0f, -11.6f), 2.0f, grass), (new Vector3(-1.8f, 0f, 6.8f), 1.6f, rubble),
            };
            for (int i = 0; i < patches.Length; i++)
            {
                using (tile.At(patches[i].p + Vector3.up * 0.004f))
                {
                    tile.Extrude(patches[i].m, Blob(patches[i].r, 28, i * 7 + 3), 0.03f);
                }
            }

            // --- the pearl plaza under the palace with an aqua light ring
            using (tile.At(palace + Vector3.up * 0.01f))
            {
                tile.Extrude(pearl, Disc(5.6f, 72), 0.12f);
            }

            tile.Strip(kerb, Circle(palace, 5.45f, 72, 0.12f), 0.3f, 0f, 0.1f);

            // --- the transit corridors: one S-curve across the tile, a branch from the palace plaza
            Vector3[] main = ProcMesh.Bezier(new Vector3(13.95f, 0.01f, -6.5f), new Vector3(3f, 0.01f, -7.5f), new Vector3(1.5f, 0.01f, 7.5f), new Vector3(-6.5f, 0.01f, 13.95f), 48);
            Vector3[] branch = ProcMesh.Bezier(new Vector3(-2.3f, 0.01f, -2.3f), new Vector3(-0.6f, 0.01f, -0.6f), new Vector3(0.9f, 0.01f, 0.2f), new Vector3(2.4f, 0.01f, 0.9f), 16);
            Corridor(tile, new List<Vector3>(branch), kerb, road, edge, violet, centre);
            Corridor(tile, new List<Vector3>(main), kerb, road, edge, violet, centre);

            // bubble columns (static glowing pearls) over the oxygen station, the garden and a vent
            foreach (Vector3 basePoint in new[] { new Vector3(1.4f, 3.0f, -11.8f), new Vector3(11.5f, 1.0f, 11.5f), new Vector3(-11.6f, 0.6f, -5.6f) })
            {
                for (int k = 0; k < 7; k++)
                {
                    using (tile.At(basePoint + new Vector3(Mathf.Sin(k * 1.7f) * 0.35f, k * 0.75f, Mathf.Cos(k * 2.3f) * 0.3f)))
                    {
                        tile.Sphere(bubble, 0.1f + 0.035f * (k % 3), 8, 6);
                    }
                }
            }

            SaveSea(tile, "OceanTile");

            // --- landmark: the Grand Pearl Palace facing the front corner
            PutSea("Lm_GrandTemple", palace + Vector3.up * 0.12f, 45f, 0.5f);

            // --- transit gate over the corridor, lane posts along it
            {
                int g = 13;
                Vector3 d = main[g + 1] - main[g - 1];
                PutSea("Anc_RoadArch", main[g], Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0.62f);
                for (int i = 4; i < main.Length - 3; i += 5)
                {
                    if (Mathf.Abs(i - g) < 3)
                    {
                        continue;
                    }

                    Vector3 t = (main[i + 1] - main[i - 1]).normalized;
                    Vector3 left = Vector3.Cross(Vector3.up, t);
                    PutSea("Anc_Bollard", main[i] + left * ((i / 5) % 2 == 0 ? 2.45f : -2.45f), 0f, 0.9f);
                }
            }

            // --- front corner: the coral homes
            PutSea("Anc_DomeHouse", new Vector3(10.6f, 0f, 6.4f), 225f, 0.72f);
            PutSea("Anc_StoneHouse", new Vector3(5.6f, 0f, 11.2f), 200f, 0.72f);
            PutSea("Atl_SeaGarden", new Vector3(11.5f, 0f, 11.5f), 0f, 0.62f);
            PutSea("CoralBranch_0", new Vector3(8.0f, 0f, 8.6f), 30f, 0.9f);
            PutSea("CoralFan_0", new Vector3(13.0f, 0f, 8.8f), 210f, 0.9f);
            PutSea("Anemone", new Vector3(9.0f, 0f, 13.2f), 0f, 1.1f);
            PutSea("CoralBrain", new Vector3(13.2f, 0f, 13.2f), 0f, 0.9f);
            PutSea("CoralBranch_2", new Vector3(3.4f, 0f, 9.0f), 80f, 0.8f);

            // --- right: the research labs
            PutSea("Anc_Library", new Vector3(10.0f, 0f, -9.6f), 225f, 0.72f);
            PutSea("Anc_Lighthouse", new Vector3(5.2f, 0f, -11.6f), 0f, 0.62f);
            PutSea("Anc_Stele", new Vector3(12.4f, 0f, -2.8f), 90f, 0.6f);
            PutSea("CoralTubes", new Vector3(7.4f, 0f, -3.6f), 0f, 0.9f);
            PutSea("Anemone", new Vector3(13.0f, 0f, -12.8f), 0f, 0.9f);

            // --- left: the neon shell towers
            PutSea("Anc_WatchTower", new Vector3(-10.4f, 0f, 9.8f), 135f, 0.7f);
            PutSea("Anc_Colonnade", new Vector3(-11.4f, 0f, 3.6f), 90f, 0.62f);
            PutSea("Anc_StatueGoddess", new Vector3(-4.4f, 0f, 11.4f), 180f, 0.66f);
            PutSea("CoralFan_1", new Vector3(-7.4f, 0f, 13.0f), 180f, 0.9f);

            // --- back rims: kelp, coral spire, oxygen station, rocks and a glowing fissure
            PutSea("Anc_Fountain", new Vector3(1.4f, 0f, -11.8f), 0f, 0.62f);
            PutSea("TreeKelp_1", new Vector3(-12.6f, 0f, -1.4f), 0f, 1.0f);
            PutSea("TreeKelp_0", new Vector3(-1.6f, 0f, -12.8f), 60f, 1.0f);
            PutSea("TreeKelp_0", new Vector3(-12.8f, 0f, 12.6f), 20f, 0.9f);
            PutSea("Atl_CrystalCluster", new Vector3(-12.2f, 0f, -12.2f), 0f, 0.75f);
            PutSea("SeaRock_1", new Vector3(-11.6f, 0f, -5.6f), 40f, 0.8f);
            PutSea("CoralBranch_1", new Vector3(2.0f, 0f, -8.4f), 0f, 0.8f);

            // --- life: manta, turtle, schools, jellies, a seahorse, a crab, a stingray and a passenger submarine
            PutSea("Fauna_Manta", new Vector3(2.8f, 7.6f, -1.6f), 135f, 1.1f, 0f, -12f);
            PutSea("Fauna_SeaTurtle", new Vector3(7.4f, 4.4f, 2.4f), 200f, 1.25f, -8f);
            for (int i = 0; i < 7; i++)
            {
                PutSea("Fauna_Clownfish", new Vector3(9.4f + Mathf.Sin(i * 2.1f) * 1.3f, 3.0f + (i % 3) * 0.35f, 9.0f + Mathf.Cos(i * 1.7f) * 1.2f), 250f + i * 6f, 1.5f);
            }

            for (int i = 0; i < 5; i++)
            {
                PutSea("Fauna_SpiralFish", new Vector3(-6.2f + Mathf.Sin(i * 1.9f) * 1.2f, 4.6f + (i % 2) * 0.4f, 5.8f + Mathf.Cos(i * 2.4f) * 1.1f), 300f + i * 5f, 1.5f);
            }

            PutSea("Fauna_CrystalJelly", new Vector3(8.8f, 5.6f, -6.8f), 0f, 1.3f);
            PutSea("Fauna_CrystalJelly", new Vector3(11.4f, 4.6f, -10.6f), 40f, 1.1f);
            PutSea("Fauna_CrystalJelly", new Vector3(6.6f, 6.6f, -11.0f), 80f, 1.2f);
            PutSea("Fauna_GiantJelly", new Vector3(-9.6f, 8.2f, -2.4f), 0f, 0.9f);
            PutSea("Fauna_Seahorse", new Vector3(12.6f, 1.9f, 5.2f), 230f, 1.7f);
            PutSea("Fauna_Crab", new Vector3(6.0f, 0.02f, 7.6f), 30f, 1.4f);
            PutSea("Fauna_Stingray", new Vector3(-1.6f, 0.55f, 9.6f), 160f, 1.4f);
        }
    }
}
