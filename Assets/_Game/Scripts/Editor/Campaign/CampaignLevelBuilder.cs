using System.Collections.Generic;
using System.IO;
using AlienDefense.Building;
using AlienDefense.Common;
using AlienDefense.Core;
using AlienDefense.Enemies;
using AlienDefense.Pickups;
using AlienDefense.UI.Minimap;
using AlienDefense.Waves;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace AlienDefense.EditorTools.Campaign
{
    /// <summary>Shared builder for the campaign levels 04-20 (approved blueprint, option A). A level is a recipe
    /// (CampaignLevelRecipe); this class does the common work:
    /// 1. scene: first run copies Level_03.unity (all gameplay systems already wired) - Level_03 itself is never
    ///    modified; Level 3 scenery is stripped, the terrain gets its OWN TerrainData before anything is written;
    /// 2. terrain heights + generated ground layers; 3. enemy routes -> EnemyPath3D waypoints; 4. BuildNodes;
    /// 5. wiring (WaveController, minimap, node controllers, LevelBounds, dev definition, energy scatter);
    /// 6. sky / lighting / post; 7. the recipe's dressing; 8. occlusion markers; 9. data assets, LevelCatalog entry,
    /// Build Settings; 10. validation report. Safe to run again: generated groups are rebuilt, gameplay objects are
    /// re-placed, data assets are updated in place (assets labelled CampaignLocked are left alone).
    /// Level 1-3 builders are untouched.</summary>
    public static class CampaignLevelBuilder
    {
        private const string SourceScene = "Assets/_Game/Scenes/Levels/Level_03.unity";
        private const string LevelsFolder = "Assets/_Game/Scenes/Levels";
        private const string CatalogPath = "Assets/_Game/Data/Levels/LevelCatalog.asset";
        private const string GeneratedGroup = "Generated";

        public static readonly string[] Level3Only =
        {
            "Zones", "Buildings", "Environment/Water", "Environment/RoadMarkings", "Environment/Terrain/Seabed_North",
            "Environment/Terrain/Seabed_South",
        };

        private static List<string> _report;
        private static float[,] _roadField;
        private static Rect _fieldRect;
        private static List<List<Vector2>> _routes;

        // ------------------------------------------------------------------ entry

        public static string Build(CampaignLevelRecipe recipe)
        {
            _report = new List<string>();
            if (EditorApplication.isPlaying)
            {
                return "[Campaign] Stop Play mode first.";
            }

            CampaignAssets.ResetStats();
            var watch = System.Diagnostics.Stopwatch.StartNew();

            _routes = new List<List<Vector2>>();
            foreach (Vector2[] route in recipe.Routes)
            {
                _routes.Add(Smooth(route, 0.75f));
            }

            BuildRoadField(recipe);

            Scene scene = OpenOrCreateScene(recipe);
            Transform root = PrepareHierarchy(scene, recipe);
            Terrain terrain = BuildTerrain(root, recipe);

            EnemyPath3D[] paths = PlacePaths(scene, root, recipe, terrain, out LevelBounds bounds);
            BuildNode[] nodes = PlaceBuildNodes(root, recipe);
            Wire(recipe, paths, nodes, bounds);
            ApplyLook(recipe);

            var ctx = new CampaignContext
            {
                Recipe = recipe,
                Root = Group(root, GeneratedGroup),
                Terrain = terrain,
                Random = new CampaignRandom(recipe.Seed),
                RouteSamples = _routes,
                Report = _report,
                RoadDistance = RoadDistance,
            };

            recipe.Dress(ctx);
            _report.Add("Dressing: " + ctx.AbsorbableCount + " absorbable props = " + ctx.AbsorbableXp + " XP (5250 XP maxes every skill); "
                + CampaignAssets.PrefabsWritten + " prefabs / " + CampaignAssets.MeshesWritten + " meshes written, " + CampaignAssets.LockedSkipped + " locked assets kept.");

            if (AssetDatabase.LoadAssetAtPath<GameObject>(BaseHeadquarters.BaseHeadquartersBuilder.MasterPrefabPath) != null)
            {
                // UFO Base headquarters (menu 46/47) after the dressing, so the military complex is fitted around the
                // finished map (roads, nodes, props) and can clear its own forecourt dressing.
                _report.Add(BaseHeadquarters.BaseHeadquartersLevelIntegrator.ApplyToScene(scene,
                    BaseHeadquarters.BaseHeadquartersLevelIntegrator.ThemeFor(scene.name)));
            }

            recipe.PostBase(ctx);
            _report.Add(OcclusionSetup.SetupScene(scene));
            BuildData(recipe);
            Validate(recipe, ctx, root);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            RenderPreviewPlaceholder(recipe);
            Register(recipe);
            AssetDatabase.SaveAssets();
            _report.Add("Build time " + (watch.ElapsedMilliseconds / 1000f).ToString("F1") + " s.");

            string summary = "[Campaign] " + recipe.SceneName + " (" + recipe.DisplayName + ") built.\n" + string.Join("\n", _report);
            Debug.Log(summary);
            return summary;
        }

        // ------------------------------------------------------------------ scene

        private static Scene OpenOrCreateScene(CampaignLevelRecipe recipe)
        {
            string path = LevelsFolder + "/" + recipe.SceneName + ".unity";
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
            {
                Scene active = SceneManager.GetActiveScene();
                if (active.isDirty && !string.IsNullOrEmpty(active.path))
                {
                    EditorSceneManager.SaveScene(active);
                }

                if (!AssetDatabase.CopyAsset(SourceScene, path))
                {
                    throw new System.InvalidOperationException("Could not copy " + SourceScene + " to " + path);
                }

                _report.Add("Created " + path + " from Level_03 (Level_03 itself unchanged).");
            }

            return EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        }

        private static Transform PrepareHierarchy(Scene scene, CampaignLevelRecipe recipe)
        {
            GameObject root = FindRoot(scene, recipe.SceneName) ?? FindRoot(scene, "Level_03");
            if (root == null)
            {
                throw new System.InvalidOperationException(recipe.SceneName + " has no level root.");
            }

            root.name = recipe.SceneName;
            foreach (string path in Level3Only)
            {
                Remove(root.transform.Find(path));
            }

            Remove(root.transform.Find(GeneratedGroup));
            Transform gameplay = Group(root.transform, "Gameplay");
            Remove(gameplay.Find("SpawnAreas"));
            return root.transform;
        }

        // ------------------------------------------------------------------ terrain

        private static Terrain BuildTerrain(Transform root, CampaignLevelRecipe recipe)
        {
            Transform holder = Group(Group(root, "Environment"), "Terrain");
            Terrain terrain = holder.GetComponentInChildren<Terrain>(true);
            if (terrain == null)
            {
                throw new System.InvalidOperationException("No Terrain under Environment/Terrain.");
            }

            string folder = "Assets/_Game/Data/Terrain/" + recipe.Folder;
            CampaignAssets.EnsureFolder(folder);
            string dataPath = folder + "/TD_" + recipe.Folder + ".asset";
            var data = AssetDatabase.LoadAssetAtPath<TerrainData>(dataPath);
            if (data == null)
            {
                data = new TerrainData();
                AssetDatabase.CreateAsset(data, dataPath);
            }

            // Own data FIRST: the copied scene still points at Level 3's TerrainData.
            terrain.terrainData = data;
            var collider = terrain.GetComponent<TerrainCollider>();
            if (collider != null)
            {
                collider.terrainData = data;
            }

            terrain.name = "Terrain_" + recipe.Folder;
            Rect r = recipe.TerrainRect;
            terrain.transform.position = new Vector3(r.xMin, 0f, r.yMin);
            terrain.drawInstanced = true;

            const int heightRes = 257;
            int alphaRes = recipe.AlphamapResolution; // 512 for every level unless a recipe asks for a sharper splat
            data.heightmapResolution = heightRes;
            data.size = new Vector3(r.width, recipe.TerrainHeightRange, r.height);
            data.alphamapResolution = alphaRes;
            data.baseMapResolution = 512;

            var heights = new float[heightRes, heightRes];
            for (int iz = 0; iz < heightRes; iz++)
            {
                for (int ix = 0; ix < heightRes; ix++)
                {
                    heights[iz, ix] = Mathf.Clamp01(recipe.Height(WorldAt(r, ix, iz, heightRes)) / recipe.TerrainHeightRange);
                }
            }

            data.SetHeights(0, 0, heights);

            CampaignLevelRecipe.GroundLayer[] layers = recipe.Layers;
            var terrainLayers = new TerrainLayer[layers.Length];
            for (int i = 0; i < layers.Length; i++)
            {
                terrainLayers[i] = GroundLayerAsset(recipe, layers[i]);
            }

            data.terrainLayers = terrainLayers;
            var alpha = new float[alphaRes, alphaRes, layers.Length];
            var weights = new float[layers.Length];
            for (int iz = 0; iz < alphaRes; iz++)
            {
                for (int ix = 0; ix < alphaRes; ix++)
                {
                    Vector2 p = WorldAt(r, ix, iz, alphaRes);
                    System.Array.Clear(weights, 0, weights.Length);
                    recipe.Splat(p, RoadDistance(p), weights);
                    float sum = 0f;
                    for (int k = 0; k < weights.Length; k++)
                    {
                        sum += Mathf.Max(0f, weights[k]);
                    }

                    for (int k = 0; k < weights.Length; k++)
                    {
                        alpha[iz, ix, k] = sum > 1e-5f ? Mathf.Max(0f, weights[k]) / sum : (k == 0 ? 1f : 0f);
                    }
                }
            }

            // Anti-aliasing (fixes the stair-stepped grass / soil / paving borders): the recipe's Splat answers one
            // layer per point, so every texel on a border was 100 % one layer and the border followed the texel grid
            // (0.3-0.4 m squares). Texels whose weights differ from a neighbour are re-sampled 4 x 4 inside their own
            // footprint and averaged - a true coverage value, i.e. a one-texel soft edge that follows the real shape.
            int aaTexels = 0;
            var refined = new float[layers.Length];
            float texel = r.width / (alphaRes - 1f);
            var border = new bool[alphaRes, alphaRes];
            for (int iz = 0; iz < alphaRes; iz++)
            {
                for (int ix = 0; ix < alphaRes; ix++)
                {
                    for (int k = 0; k < layers.Length && !border[iz, ix]; k++)
                    {
                        float a = alpha[iz, ix, k];
                        if ((ix > 0 && Mathf.Abs(a - alpha[iz, ix - 1, k]) > 0.02f) || (ix < alphaRes - 1 && Mathf.Abs(a - alpha[iz, ix + 1, k]) > 0.02f)
                            || (iz > 0 && Mathf.Abs(a - alpha[iz - 1, ix, k]) > 0.02f) || (iz < alphaRes - 1 && Mathf.Abs(a - alpha[iz + 1, ix, k]) > 0.02f))
                        {
                            border[iz, ix] = true;
                        }
                    }
                }
            }

            for (int iz = 0; iz < alphaRes; iz++)
            {
                for (int ix = 0; ix < alphaRes; ix++)
                {
                    if (!border[iz, ix])
                    {
                        continue;
                    }

                    System.Array.Clear(refined, 0, refined.Length);
                    Vector2 centre = WorldAt(r, ix, iz, alphaRes);
                    for (int sz = 0; sz < 4; sz++)
                    {
                        for (int sx = 0; sx < 4; sx++)
                        {
                            Vector2 p = centre + new Vector2((sx - 1.5f) / 4f, (sz - 1.5f) / 4f) * texel;
                            System.Array.Clear(weights, 0, weights.Length);
                            recipe.Splat(p, RoadDistance(p), weights);
                            float sum = 0f;
                            for (int k = 0; k < weights.Length; k++)
                            {
                                sum += Mathf.Max(0f, weights[k]);
                            }

                            for (int k = 0; k < weights.Length; k++)
                            {
                                refined[k] += (sum > 1e-5f ? Mathf.Max(0f, weights[k]) / sum : (k == 0 ? 1f : 0f)) / 16f;
                            }
                        }
                    }

                    for (int k = 0; k < layers.Length; k++)
                    {
                        alpha[iz, ix, k] = refined[k];
                    }

                    aaTexels++;
                }
            }

            data.SetAlphamaps(0, 0, alpha);
            EditorUtility.SetDirty(data);
            _report.Add("Terrain splat: " + alphaRes + " x " + alphaRes + " (" + texel.ToString("F2") + " m per texel), " + aaTexels + " border texels anti-aliased (4 x 4 coverage).");
            _report.Add("Terrain: own TerrainData " + dataPath + " (" + r.width + " x " + r.height + " m at " + r.position + "), " + layers.Length + " generated ground layers.");
            return terrain;
        }

        private static Vector2 WorldAt(Rect r, int ix, int iz, int resolution)
        {
            return new Vector2(r.xMin + r.width * ix / (resolution - 1f), r.yMin + r.height * iz / (resolution - 1f));
        }

        /// <summary>Terrain layer with a generated 512 px tileable texture (written once; delete the PNG to regenerate).</summary>
        private static TerrainLayer GroundLayerAsset(CampaignLevelRecipe recipe, CampaignLevelRecipe.GroundLayer layer)
        {
            string dataFolder = "Assets/_Game/Data/Terrain/" + recipe.Folder;
            string artFolder = CampaignAssets.ArtRoot + "/Ground/" + recipe.Folder;
            CampaignAssets.EnsureFolder(artFolder);
            string texturePath = artFolder + "/T_" + layer.Name + "_512.png";
            // A texture generated by this builder carries a signature of its recipe values; when the recipe changes
            // them it is regenerated. Older unsigned textures are kept as they are (other levels stay byte-identical).
            string signature = "ground " + layer.Pattern + " " + ColorUtility.ToHtmlStringRGB(layer.A) + " " + ColorUtility.ToHtmlStringRGB(layer.B);
            var existingImporter = File.Exists(texturePath) ? AssetImporter.GetAtPath(texturePath) as TextureImporter : null;
            bool stale = existingImporter != null && !string.IsNullOrEmpty(existingImporter.userData) && existingImporter.userData != signature;
            if (!File.Exists(texturePath) || stale)
            {
                const int size = 512;
                var pixels = new Color[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        pixels[y * size + x] = GroundPixel(layer, x, y, size);
                    }
                }

                var texture = new Texture2D(size, size, TextureFormat.RGB24, false);
                texture.SetPixels(pixels);
                texture.Apply();
                File.WriteAllBytes(texturePath, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(texturePath);
                var importer = (TextureImporter)AssetImporter.GetAtPath(texturePath);
                importer.mipmapEnabled = true;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 4;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.maxTextureSize = 512;
                var android = importer.GetPlatformTextureSettings("Android");
                android.overridden = true;
                android.format = TextureImporterFormat.ASTC_6x6;
                android.maxTextureSize = 512;
                importer.SetPlatformTextureSettings(android);
                importer.userData = signature;
                importer.SaveAndReimport();
            }

            string layerPath = dataFolder + "/" + layer.Name + ".terrainlayer";
            var asset = AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerPath);
            if (asset == null)
            {
                asset = new TerrainLayer();
                AssetDatabase.CreateAsset(asset, layerPath);
            }

            asset.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            asset.tileSize = new Vector2(layer.Tile, layer.Tile);
            asset.smoothness = 0f;
            asset.metallic = 0f;
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static Color GroundPixel(CampaignLevelRecipe.GroundLayer layer, int x, int y, int size)
        {
            float u = x / (float)size, v = y / (float)size;
            float tu = u * Mathf.PI * 2f, tv = v * Mathf.PI * 2f;
            float grain = Hash(x, y), fine = Hash(x / 2, y / 2);
            float blotch = 0.5f + 0.25f * Mathf.Sin(tu * 2f + Mathf.Sin(tv * 3f)) + 0.25f * Mathf.Cos(tv * 2f + Mathf.Sin(tu * 4f));
            float t, dark = 0f;
            switch (layer.Pattern)
            {
                case CampaignLevelRecipe.GroundPattern.Asphalt:
                    t = blotch * 0.45f + grain * 0.35f + fine * 0.2f;
                    float crack = Mathf.Abs(Mathf.Sin(tu * 3f + Mathf.Sin(tv * 5f) * 1.3f));
                    dark = Mathf.SmoothStep(0.03f, 0f, crack) * 0.35f;
                    break;
                case CampaignLevelRecipe.GroundPattern.Tiles:
                {
                    // 8 x 8 square tiles with grout lines and a slight per-tile shade
                    float gx = u * 8f, gy = v * 8f;
                    float fx = gx - Mathf.Floor(gx), fy = gy - Mathf.Floor(gy);
                    float grout = Mathf.Min(Mathf.Min(fx, 1f - fx), Mathf.Min(fy, 1f - fy));
                    t = Hash((int)gx * 7 + 3, (int)gy * 13 + 5) * 0.45f + grain * 0.25f + blotch * 0.3f;
                    dark = Mathf.SmoothStep(0.05f, 0.015f, grout) * 0.38f;
                    break;
                }
                case CampaignLevelRecipe.GroundPattern.Pavers:
                {
                    // running-bond bricks (16 rows), offset every other row
                    float gy = v * 16f;
                    int row = (int)gy;
                    float gx = u * 8f + (row % 2) * 0.5f;
                    float fx = gx - Mathf.Floor(gx), fy = gy - row;
                    float grout = Mathf.Min(Mathf.Min(fx, 1f - fx) * 0.5f, Mathf.Min(fy, 1f - fy));
                    t = Hash((int)gx * 11 + row, row * 5 + 1) * 0.5f + grain * 0.2f + blotch * 0.3f;
                    dark = Mathf.SmoothStep(0.06f, 0.02f, grout) * 0.4f;
                    break;
                }
                case CampaignLevelRecipe.GroundPattern.Grass:
                    t = blotch * 0.5f + Hash(x, y / 6) * 0.3f + grain * 0.2f;
                    break;
                case CampaignLevelRecipe.GroundPattern.Rock:
                    float strata = 0.5f + 0.5f * Mathf.Sin(tv * 9f + Mathf.Sin(tu * 2f) * 1.4f + fine * 0.8f);
                    t = strata * 0.55f + blotch * 0.25f + grain * 0.2f;
                    dark = Mathf.SmoothStep(0.08f, 0f, Mathf.Abs(strata - 0.5f)) * 0.12f;
                    break;
                case CampaignLevelRecipe.GroundPattern.Flagstone:
                {
                    // 5 rows of slabs; each row cut at its own random points (wrapping, so the texture tiles), dark
                    // joints, worn darker edges, a per-slab shade and the odd hairline crack
                    const int rows = 5;
                    float gy = v * rows;
                    int row = Mathf.FloorToInt(gy);
                    float fy = gy - row;
                    int cuts = 3 + (int)(Hash(row * 13 + 7, 3) * 2.99f);
                    float shift = Hash(row * 5 + 1, 11);
                    float uu = u + shift - Mathf.Floor(u + shift);
                    float prev = 0f, next = 1f;
                    int slab = 0;
                    float acc = 0f;
                    for (int k = 0; k < cuts; k++)
                    {
                        float width = (0.7f + Hash(row * 31 + k * 7, 17) * 0.6f) / cuts;
                        float end = k == cuts - 1 ? 1f : acc + width;
                        if (uu >= acc && uu < end)
                        {
                            prev = acc;
                            next = end;
                            slab = k;
                            break;
                        }

                        acc = end;
                    }

                    float fx = Mathf.Min(uu - prev, next - uu) * 8f; // distance to the side joints in slab-ish units
                    float edge = Mathf.Min(fx, Mathf.Min(fy, 1f - fy) * rows * 0.8f / rows * 1.6f);
                    float joint = Mathf.SmoothStep(0.05f, 0.015f, edge);
                    float wear = Mathf.SmoothStep(0.22f, 0.05f, edge) * 0.25f;
                    float hairline = Hash(row * 3 + slab, 29) > 0.7f ? Mathf.SmoothStep(0.012f, 0f, Mathf.Abs(Mathf.Sin(tu * 9f + row) * 0.3f - (fy - 0.5f) * 0.6f)) : 0f;
                    t = Hash(row * 17 + slab * 5, 23) * 0.5f + grain * 0.25f + blotch * 0.25f;
                    dark = Mathf.Max(joint * 0.6f, Mathf.Max(wear, hairline * 0.35f));
                    break;
                }
                case CampaignLevelRecipe.GroundPattern.Hex:
                {
                    // staggered hex-like plates (wrapped Voronoi on an 8 x 10 offset lattice): seams + a pearly sheen
                    // that brightens towards each plate's centre
                    const int cols = 8, rows = 10;
                    float px = u * cols, py = v * rows;
                    float f1 = float.MaxValue, f2 = float.MaxValue;
                    int cell = 0;
                    int cy0 = Mathf.FloorToInt(py);
                    for (int oy = -1; oy <= 1; oy++)
                    {
                        int ry = cy0 + oy;
                        float shift = (((ry % rows) + rows) % rows) % 2 == 0 ? 0.5f : 0f;
                        int cx0 = Mathf.FloorToInt(px - shift);
                        for (int ox = -1; ox <= 1; ox++)
                        {
                            float d = Vector2.Distance(new Vector2(px, py), new Vector2(cx0 + ox + shift + 0.5f, ry + 0.5f));
                            if (d < f1)
                            {
                                f2 = f1;
                                f1 = d;
                                cell = (((cx0 + ox) % cols + cols) % cols) * 31 + ((ry % rows) + rows) % rows;
                            }
                            else if (d < f2)
                            {
                                f2 = d;
                            }
                        }
                    }

                    t = Hash(cell * 7 + 1, cell * 3 + 5) * 0.35f + (1f - Mathf.Clamp01(f1 * 1.4f)) * 0.45f + grain * 0.2f;
                    dark = Mathf.SmoothStep(0.09f, 0.03f, f2 - f1) * 0.55f;
                    break;
                }
                default:
                    t = blotch * 0.55f + grain * 0.25f + fine * 0.2f;
                    break;
            }

            Color c = Color.Lerp(layer.A, layer.B, Mathf.Clamp01(t));
            return Color.Lerp(c, c * 0.45f, dark);
        }

        private static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            }
        }

        // ------------------------------------------------------------------ routes

        private static void BuildRoadField(CampaignLevelRecipe recipe)
        {
            _fieldRect = recipe.TerrainRect;
            int nx = Mathf.CeilToInt(_fieldRect.width / 0.5f) + 1;
            int nz = Mathf.CeilToInt(_fieldRect.height / 0.5f) + 1;
            var field = new float[nx, nz];
            for (int ix = 0; ix < nx; ix++)
            {
                for (int iz = 0; iz < nz; iz++)
                {
                    field[ix, iz] = ExactRoadDistance(new Vector2(_fieldRect.xMin + ix * 0.5f, _fieldRect.yMin + iz * 0.5f));
                }
            }

            _roadField = field;
        }

        public static float RoadDistance(Vector2 p)
        {
            if (_roadField == null)
            {
                return ExactRoadDistance(p);
            }

            float fx = (p.x - _fieldRect.xMin) / 0.5f, fz = (p.y - _fieldRect.yMin) / 0.5f;
            int nx = _roadField.GetLength(0), nz = _roadField.GetLength(1);
            if (fx < 0f || fz < 0f || fx >= nx - 1 || fz >= nz - 1)
            {
                return ExactRoadDistance(p);
            }

            int ix = (int)fx, iz = (int)fz;
            float tx = fx - ix, tz = fz - iz;
            float a = Mathf.Lerp(_roadField[ix, iz], _roadField[ix + 1, iz], tx);
            float b = Mathf.Lerp(_roadField[ix, iz + 1], _roadField[ix + 1, iz + 1], tx);
            return Mathf.Lerp(a, b, tz);
        }

        private static float ExactRoadDistance(Vector2 p)
        {
            float best = float.MaxValue;
            foreach (List<Vector2> line in _routes)
            {
                best = Mathf.Min(best, DistanceToPolyline(p, line));
            }

            return best;
        }

        private static EnemyPath3D[] PlacePaths(Scene scene, Transform root, CampaignLevelRecipe recipe, Terrain terrain, out LevelBounds bounds)
        {
            Transform gameplay = Group(root, "Gameplay");
            Transform objectives = gameplay.Find("Objectives");
            Transform spawners = gameplay.Find("EnemySpawners");
            if (objectives == null || spawners == null)
            {
                throw new System.InvalidOperationException("Gameplay/Objectives or Gameplay/EnemySpawners missing.");
            }

            Transform boundsTransform = gameplay.Find("LevelBounds");
            bounds = boundsTransform != null ? boundsTransform.GetComponent<LevelBounds>() : null;
            if (bounds != null)
            {
                Rect b = recipe.PlayBounds;
                var so = new SerializedObject(bounds);
                so.FindProperty("_center").vector2Value = b.center;
                so.FindProperty("_extents").vector2Value = b.size * 0.5f;
                so.ApplyModifiedPropertiesWithoutUndo();
                boundsTransform.position = new Vector3(0f, recipe.GroundY, 0f);
            }

            // Base block (base, landing pad, player start, player, camera) moved as one onto the base target.
            Transform baseTarget = objectives.Find("BaseTarget");
            if (baseTarget != null)
            {
                Vector3 delta = new Vector3(recipe.BaseTarget.x - baseTarget.position.x, 0f, recipe.BaseTarget.y - baseTarget.position.z);
                if (delta.sqrMagnitude > 1e-4f)
                {
                    foreach (Transform child in objectives)
                    {
                        child.position += delta;
                    }

                    foreach (Transform child in gameplay)
                    {
                        if (child.name.StartsWith("PlayerSpawn"))
                        {
                            child.position += delta;
                        }
                    }

                    foreach (string rootName in new[] { "Player", "CameraRig" })
                    {
                        GameObject go = FindRoot(scene, rootName);
                        if (go != null)
                        {
                            go.transform.position += delta;
                        }
                    }

                    _report.Add("Base block moved by " + delta + ".");
                }
            }

            foreach (Transform child in gameplay)
            {
                if (child.name.StartsWith("PlayerSpawn"))
                {
                    child.name = "PlayerSpawn_" + recipe.Folder;
                }
            }

            // One EnemyPath3D per route (cloned from the first when more are needed, extras removed).
            var existing = new List<Transform>();
            foreach (Transform child in spawners)
            {
                if (child.GetComponent<EnemyPath3D>() != null)
                {
                    existing.Add(child);
                }
            }

            if (existing.Count == 0)
            {
                throw new System.InvalidOperationException("No EnemyPath3D under Gameplay/EnemySpawners.");
            }

            while (existing.Count < _routes.Count)
            {
                existing.Add(Object.Instantiate(existing[0].gameObject, spawners).transform);
            }

            for (int i = existing.Count - 1; i >= _routes.Count; i--)
            {
                Object.DestroyImmediate(existing[i].gameObject);
                existing.RemoveAt(i);
            }

            var paths = new EnemyPath3D[_routes.Count];
            Transform spawnAreas = Group(gameplay, "SpawnAreas");
            for (int i = 0; i < _routes.Count; i++)
            {
                existing[i].name = "EnemyPath_" + (recipe.RouteName(i) ?? RouteLabel(i, _routes.Count));
                paths[i] = RebuildPath(existing[i], _routes[i], terrain, recipe, existing[i].name);
                var marker = new GameObject("EnemySpawn_" + (recipe.RouteName(i) ?? RouteLabel(i, _routes.Count)) + (i == recipe.BossRoute ? "_BossRoute" : ""));
                marker.transform.SetParent(spawnAreas, false);
                Vector2 s = recipe.Routes[i][0];
                marker.transform.position = new Vector3(s.x, Ground(terrain, s), s.y);
            }

            return paths;
        }

        private static string RouteLabel(int i, int count)
        {
            if (count == 1)
            {
                return "Main";
            }

            if (count == 2)
            {
                return i == 0 ? "Left" : "Right";
            }

            return i == 0 ? "Left" : i == 1 ? "Right" : "Centre" + (i > 2 ? i.ToString() : "");
        }

        private static EnemyPath3D RebuildPath(Transform path, List<Vector2> dense, Terrain terrain, CampaignLevelRecipe recipe, string label)
        {
            path.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            for (int i = path.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(path.GetChild(i).gameObject);
            }

            // Waypoint every 4 m, or when the heading turned 20 degrees (enemies walk straight between waypoints).
            var points = new List<Vector2> { dense[0] };
            float accumulated = 0f;
            Vector2 lastHeading = (dense[1] - dense[0]).normalized;
            for (int i = 1; i < dense.Count; i++)
            {
                accumulated += Vector2.Distance(dense[i - 1], dense[i]);
                Vector2 heading = i + 1 < dense.Count ? (dense[i + 1] - dense[i]).normalized : lastHeading;
                bool turned = Vector2.Angle(lastHeading, heading) >= 20f && accumulated >= 1.5f;
                if (accumulated >= 4f || turned || i == dense.Count - 1)
                {
                    points.Add(dense[i]);
                    accumulated = 0f;
                    lastHeading = heading;
                }
            }

            var waypoints = new Transform[points.Count];
            float length = 0f;
            for (int i = 0; i < points.Count; i++)
            {
                string suffix = i == 0 ? "_EnemySpawn" : i == points.Count - 1 ? "_Base" : "";
                var w = new GameObject("WP_" + i.ToString("00") + suffix).transform;
                w.SetParent(path, false);
                w.position = new Vector3(points[i].x, Ground(terrain, points[i]), points[i].y);
                waypoints[i] = w;
                if (i > 0)
                {
                    length += Vector2.Distance(points[i - 1], points[i]);
                }
            }

            var component = path.GetComponent<EnemyPath3D>();
            var so = new SerializedObject(component);
            SerializedProperty array = so.FindProperty("_waypoints");
            array.arraySize = waypoints.Length;
            for (int i = 0; i < waypoints.Length; i++)
            {
                array.GetArrayElementAtIndex(i).objectReferenceValue = waypoints[i];
            }

            so.FindProperty("_laneHalfWidth").floatValue = recipe.LaneHalfWidth;
            so.ApplyModifiedPropertiesWithoutUndo();
            _report.Add(label + ": " + waypoints.Length + " waypoints, " + length.ToString("F0") + " m.");
            return component;
        }

        private static BuildNode[] PlaceBuildNodes(Transform root, CampaignLevelRecipe recipe)
        {
            Transform nodes = Group(root, "Gameplay").Find("BuildNodes");
            var list = new List<BuildNode>();
            foreach (Transform child in nodes)
            {
                var node = child.GetComponent<BuildNode>();
                if (node != null)
                {
                    list.Add(node);
                }
            }

            if (list.Count == 0)
            {
                throw new System.InvalidOperationException("No BuildNode instance to duplicate.");
            }

            Vector2[] targets = recipe.BuildNodes;
            while (list.Count < targets.Length)
            {
                // Ctrl+D keeps the prefab link, the scene-added ChannelUI child and its overrides.
                Selection.activeGameObject = list[list.Count - 1].gameObject;
                Unsupported.DuplicateGameObjectsUsingPasteboard();
                GameObject copy = Selection.activeGameObject;
                copy.transform.SetParent(nodes, true);
                list.Add(copy.GetComponent<BuildNode>());
            }

            Selection.activeGameObject = null;
            for (int i = targets.Length; i < list.Count; i++)
            {
                list[i].gameObject.SetActive(false);
            }

            float lift = list[0].transform.position.y - recipe.GroundY; // keep the prefab's own height above the ground
            var placed = new BuildNode[targets.Length];
            for (int i = 0; i < targets.Length; i++)
            {
                Transform node = list[i].transform;
                node.name = recipe.BuildNodeName(i) ?? "BuildNode_" + (i + 1).ToString("00");
                node.SetSiblingIndex(i);
                node.gameObject.SetActive(true);
                node.position = new Vector3(targets[i].x, recipe.Height(targets[i]) + lift, targets[i].y);
                placed[i] = list[i];
            }

            _report.Add("BuildNodes: " + placed.Length + ".");
            return placed;
        }

        private static void Wire(CampaignLevelRecipe recipe, EnemyPath3D[] paths, BuildNode[] nodes, LevelBounds bounds)
        {
            foreach (var c in Object.FindObjectsByType<PlayerBuildNodeProximityController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                AssignArray(c, "_nodes", nodes);
            }

            foreach (var c in Object.FindObjectsByType<BuildNodeVisualCoordinator>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                AssignArray(c, "_nodes", nodes);
            }

            var extra = new Object[paths.Length - 1];
            for (int i = 1; i < paths.Length; i++)
            {
                extra[i - 1] = paths[i];
            }

            var waves = Object.FindFirstObjectByType<WaveController>(FindObjectsInactive.Include);
            if (waves != null)
            {
                var so = new SerializedObject(waves);
                so.FindProperty("_path").objectReferenceValue = paths[0];
                so.FindProperty("_bossPath").objectReferenceValue = paths[Mathf.Clamp(recipe.BossRoute, 0, paths.Length - 1)];
                so.ApplyModifiedPropertiesWithoutUndo();
                AssignArray(waves, "_additionalPaths", extra);
            }

            var presenter = Object.FindFirstObjectByType<MinimapPresenter>(FindObjectsInactive.Include);
            var controller = Object.FindFirstObjectByType<MinimapController>(FindObjectsInactive.Include);
            if (presenter != null && controller != null)
            {
                var ps = new SerializedObject(presenter);
                ps.FindProperty("_enemyPath").objectReferenceValue = paths[0];
                ps.FindProperty("_mapBounds").objectReferenceValue = bounds;
                ps.ApplyModifiedPropertiesWithoutUndo();
                AssignArray(presenter, "_additionalEnemyPaths", extra);
                AssignArray(presenter, "_buildNodes", nodes);

                var cs = new SerializedObject(controller);
                var pathGraphic = cs.FindProperty("_pathGraphic").objectReferenceValue as MinimapPathGraphic;
                var spawnMarker = cs.FindProperty("_spawnMarker").objectReferenceValue as RectTransform;
                if (pathGraphic != null)
                {
                    Object[] lines = Clones(pathGraphic.gameObject, "PathGraphic_Extra", extra.Length, g => g.GetComponent<MinimapPathGraphic>());
                    AssignArray(controller, "_extraPathGraphics", lines);
                    Transform topUntinted = pathGraphic.transform;
                    for (int i = 0; i < lines.Length; i++)
                    {
                        if (lines[i] is MinimapPathGraphic plain && !recipe.MinimapRouteColor(i + 1).HasValue
                            && plain.transform.GetSiblingIndex() > topUntinted.GetSiblingIndex())
                        {
                            topUntinted = plain.transform;
                        }
                    }

                    for (int i = 0; i < lines.Length; i++)
                    {
                        var line = lines[i] as MinimapPathGraphic;
                        if (line == null)
                        {
                            continue;
                        }

                        // the recipe may tint a route (e.g. a centre lane drawn over the merge); default = route 0's colour
                        Color? tint = recipe.MinimapRouteColor(i + 1);
                        line.color = tint ?? pathGraphic.color;
                        if (tint.HasValue)
                        {
                            // drawn over the other lines where they meet, but still UNDER the markers (BuildNode /
                            // spawn / enemy dots) that follow the lines in the hierarchy
                            int anchor = topUntinted.GetSiblingIndex();
                            line.transform.SetSiblingIndex(line.transform.GetSiblingIndex() < anchor ? anchor : anchor + 1);
                        }

                        EditorUtility.SetDirty(line);
                    }
                }

                if (spawnMarker != null)
                {
                    AssignArray(controller, "_extraSpawnMarkers", Clones(spawnMarker.gameObject, "SpawnMarker_Extra", extra.Length, g => g.transform));
                }
            }

            var compositionRoot = Object.FindFirstObjectByType<LevelCompositionRoot>(FindObjectsInactive.Include);
            if (compositionRoot != null)
            {
                var so = new SerializedObject(compositionRoot);
                SerializedProperty dev = so.FindProperty("_developmentLevelDefinition");
                if (dev != null)
                {
                    dev.objectReferenceValue = AssetDatabase.LoadAssetAtPath<Object>(DefinitionPath(recipe));
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            var scatter = Object.FindFirstObjectByType<EnergyScatterSpawner>(FindObjectsInactive.Include);
            if (scatter != null)
            {
                var so = new SerializedObject(scatter);
                so.FindProperty("_definition").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Object>(ScatterPath(recipe));
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            _report.Add("Wired: WaveController (" + paths.Length + " routes, boss route " + recipe.BossRoute + "), minimap, node controllers, LevelBounds, dev definition, energy scatter.");
        }

        /// <summary>Keeps exactly `count` clones of a minimap element (named prefix_i) next to the original.</summary>
        private static Object[] Clones(GameObject original, string prefix, int count, System.Func<GameObject, Object> pick)
        {
            Transform parent = original.transform.parent;
            var result = new Object[count];
            var keep = new HashSet<Transform>();
            for (int i = 0; i < count; i++)
            {
                string name = prefix + "_" + (i + 1);
                Transform t = parent.Find(name);
                if (t == null)
                {
                    t = Object.Instantiate(original, parent).transform;
                    t.name = name;
                    t.SetSiblingIndex(original.transform.GetSiblingIndex() + 1 + i);
                }

                keep.Add(t);
                result[i] = pick(t.gameObject);
            }

            // Remove stale clones: extra numbered ones and Level 3's own "<Kind>_Right" copy.
            string legacy = prefix.Replace("_Extra", "_Right");
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Transform child = parent.GetChild(i);
                if (child != original.transform && !keep.Contains(child) && (child.name.StartsWith(prefix) || child.name == legacy))
                {
                    Object.DestroyImmediate(child.gameObject);
                }
            }

            return result;
        }

        private static void AssignArray(Object target, string property, Object[] values)
        {
            var so = new SerializedObject(target);
            SerializedProperty array = so.FindProperty(property);
            if (array == null)
            {
                _report.Add("WARNING: " + target.GetType().Name + " has no " + property);
                return;
            }

            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------ look

        private static void ApplyLook(CampaignLevelRecipe recipe)
        {
            LevelSkySetup.Look look = recipe.Look;
            string folder = "Assets/_Game/Art/Sky/" + recipe.Folder;
            CampaignAssets.EnsureFolder(folder);
            Light sun = null;
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (l.type == LightType.Directional)
                {
                    sun = l;
                    break;
                }
            }

            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(look.SunEuler);
                sun.shadows = LightShadows.None;
            }

            Material preview = LevelSkySetup.BuildMaterial(look, sun);
            string materialPath = folder + "/" + look.Name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null || material.shader != preview.shader)
            {
                if (material != null)
                {
                    AssetDatabase.DeleteAsset(materialPath);
                }

                material = new Material(preview);
                AssetDatabase.CreateAsset(material, materialPath);
            }
            else
            {
                material.CopyPropertiesFromMaterial(preview);
                EditorUtility.SetDirty(material);
            }

            Object.DestroyImmediate(preview);
            string reflectionPath = folder + "/" + look.Name + "_Reflection.cubemap";
            Cubemap reflection = LevelSkySetup.BakeReflection(material, 128);
            AssetDatabase.DeleteAsset(reflectionPath);
            AssetDatabase.CreateAsset(reflection, reflectionPath);
            LevelSkySetup.ApplyEnvironment(look, material, reflection, sun);

            string profilePath = "Assets/_Game/Settings/Volumes/PP_" + recipe.Folder + ".asset";
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath) == null)
            {
                AssetDatabase.CopyAsset("Assets/_Game/Settings/Volumes/PP_Level03.asset", profilePath);
            }

            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (profile != null && !CampaignAssets.IsLocked(profile))
            {
                recipe.Post(profile);
                EditorUtility.SetDirty(profile);
            }

            Volume volume = Object.FindFirstObjectByType<Volume>(FindObjectsInactive.Include);
            if (volume != null && profile != null)
            {
                volume.sharedProfile = profile;
                volume.name = "GlobalVolume_" + recipe.Folder;
            }

            _report.Add("Look: sky " + materialPath + ", reflection " + reflectionPath + ", post " + profilePath + ", sun " + look.SunColor + " x" + look.SunIntensity + " (no shadows).");
        }

        // ------------------------------------------------------------------ data

        private static string DataFolder(CampaignLevelRecipe r) => "Assets/_Game/Data/Waves/" + r.Folder;
        public static string DefinitionPath(CampaignLevelRecipe r) => "Assets/_Game/Data/Levels/" + r.SceneName + "_Definition.asset";
        private static string InvasionPath(CampaignLevelRecipe r) => DataFolder(r) + "/" + r.Folder + "_Invasion.asset";
        private static string BossEncounterPath(CampaignLevelRecipe r) => DataFolder(r) + "/" + r.Folder + "_BossEncounter.asset";
        private static string BossDefinitionPath(CampaignLevelRecipe r) => "Assets/_Game/Data/Enemies/EnemyDefinition_Enemy_Boss_" + r.Folder + ".asset";
        private static string ScatterPath(CampaignLevelRecipe r) => "Assets/_Game/Data/Pickups/EnergyScatter_" + r.SceneName + ".asset";

        private static void EnsureDataAssets(CampaignLevelRecipe recipe)
        {
            CampaignAssets.EnsureFolder(DataFolder(recipe));
            Copy("Assets/_Game/Data/Levels/Level_03_Definition.asset", DefinitionPath(recipe));
            Copy("Assets/_Game/Data/Waves/Level03/Level03_Invasion.asset", InvasionPath(recipe));
            Copy("Assets/_Game/Data/Waves/Level03/Level03_BossEncounter.asset", BossEncounterPath(recipe));
            Copy("Assets/_Game/Data/Enemies/EnemyDefinition_Enemy_Boss_Level2.asset", BossDefinitionPath(recipe));
            Copy("Assets/_Game/Data/Pickups/EnergyScatter_Level_03.asset", ScatterPath(recipe));
        }

        private static void Copy(string from, string to)
        {
            if (AssetDatabase.LoadAssetAtPath<Object>(to) == null)
            {
                AssetDatabase.CopyAsset(from, to);
                _report.Add("Data: created " + to + " (copy of " + Path.GetFileName(from) + ").");
            }
        }

        private static void BuildData(CampaignLevelRecipe recipe)
        {
            EnsureDataAssets(recipe);
            Object definition = AssetDatabase.LoadAssetAtPath<Object>(DefinitionPath(recipe));
            Object invasion = AssetDatabase.LoadAssetAtPath<Object>(InvasionPath(recipe));
            Object encounter = AssetDatabase.LoadAssetAtPath<Object>(BossEncounterPath(recipe));
            Object boss = AssetDatabase.LoadAssetAtPath<Object>(BossDefinitionPath(recipe));
            Object scatter = AssetDatabase.LoadAssetAtPath<Object>(ScatterPath(recipe));
            var data = new CampaignData
            {
                Definition = new SerializedObject(definition),
                Invasion = new SerializedObject(invasion),
                BossEncounter = new SerializedObject(encounter),
                BossDefinition = new SerializedObject(boss),
                EnergyScatter = new SerializedObject(scatter),
                Report = _report,
            };

            // Links the recipe should never have to think about.
            data.Definition.FindProperty("_levelId").stringValue = recipe.LevelId;
            data.Definition.FindProperty("_continuousInvasion").objectReferenceValue = invasion;
            data.Definition.FindProperty("_bossEncounter").objectReferenceValue = encounter;
            data.BossEncounter.FindProperty("_bossDefinition").objectReferenceValue = boss;

            if (!CampaignAssets.IsLocked(definition) && !CampaignAssets.IsLocked(invasion) && !CampaignAssets.IsLocked(encounter) && !CampaignAssets.IsLocked(boss))
            {
                recipe.ConfigureData(data);
            }
            else
            {
                _report.Add("Data: a data asset is locked - recipe values not applied.");
            }

            foreach (SerializedObject so in new[] { data.Definition, data.Invasion, data.BossEncounter, data.BossDefinition, data.EnergyScatter })
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(so.targetObject);
            }
        }

        private static void Register(CampaignLevelRecipe recipe)
        {
            string scenePath = LevelsFolder + "/" + recipe.SceneName + ".unity";
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!scenes.Exists(s => s.path == scenePath))
            {
                int after = -1;
                for (int i = 0; i < scenes.Count; i++)
                {
                    if (scenes[i].path.StartsWith(LevelsFolder + "/Level_"))
                    {
                        after = i;
                    }
                }

                scenes.Insert(after >= 0 ? after + 1 : scenes.Count, new EditorBuildSettingsScene(scenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
                _report.Add("Build Settings: added " + scenePath + ".");
            }

            var catalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>(CatalogPath);
            Object definition = AssetDatabase.LoadAssetAtPath<Object>(DefinitionPath(recipe));
            var so = new SerializedObject(catalog);
            SerializedProperty entries = so.FindProperty("_entries");
            int index = -1;
            for (int i = 0; i < entries.arraySize; i++)
            {
                if (entries.GetArrayElementAtIndex(i).FindPropertyRelative("_levelDefinition").objectReferenceValue == definition)
                {
                    index = i;
                }
            }

            if (index < 0)
            {
                // Duplicate the last entry (its objective reward bundles are the approved development placeholder).
                entries.InsertArrayElementAtIndex(entries.arraySize - 1);
                index = entries.arraySize - 1;
                SerializedProperty entry = entries.GetArrayElementAtIndex(index);
                entry.FindPropertyRelative("_levelDefinition").objectReferenceValue = definition;
                _report.Add("LevelCatalog: new entry " + index + " for " + recipe.LevelId + " (objective rewards copied from the previous level - placeholder).");
            }

            SerializedProperty e = entries.GetArrayElementAtIndex(index);
            e.FindPropertyRelative("_sceneName").stringValue = recipe.SceneName;
            // The level's own illustration Map{N}.png wins; the generated placeholder is only a fallback.
            string folder = "Assets/_Game/Art/Sprite/MainMenu/Level/Map" + recipe.Level;
            string preview = File.Exists(folder + ".png") ? folder + ".png" : folder + "_Placeholder.png";
            string lockedPreview = preview.Replace(".png", "_Locked.png");
            EnsureSprite(preview);
            EnsureSprite(lockedPreview);
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(preview);
            if (sprite != null)
            {
                e.FindPropertyRelative("_menuPreviewSprite").objectReferenceValue = sprite;
                e.FindPropertyRelative("_menuPreviewSpriteLocked").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(lockedPreview) ?? sprite;
                _report.Add("LevelCatalog preview: " + preview);
            }
            else
            {
                _report.Add("WARNING: no level-select preview sprite at " + preview);
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(catalog);
        }

        /// <summary>Level-select placeholder until the 2D illustration exists: a 3/4 render of the level itself
        /// (1024 x 768, multiple of 4 for ASTC) plus a desaturated locked copy. Written only when missing, so a real
        /// illustration saved under the same name is never overwritten.</summary>
        private static void RenderPreviewPlaceholder(CampaignLevelRecipe recipe)
        {
            string folder = "Assets/_Game/Art/Sprite/MainMenu/Level";
            string path = folder + "/Map" + recipe.Level + "_Placeholder.png";
            string locked = folder + "/Map" + recipe.Level + "_Placeholder_Locked.png";
            if (File.Exists(path))
            {
                return;
            }

            const int width = 1024, height = 768;
            var go = new GameObject("PreviewCamera") { hideFlags = HideFlags.HideAndDontSave };
            var camera = go.AddComponent<Camera>();
            if (Camera.main != null)
            {
                camera.CopyFrom(Camera.main);
            }

            var data = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            camera.fieldOfView = 38f;
            camera.aspect = width / (float)height;
            Vector3 focus = new Vector3(recipe.PreviewFocus.x, recipe.GroundY, recipe.PreviewFocus.y);
            go.transform.position = focus + new Vector3(34f, 30f, 22f);
            go.transform.rotation = Quaternion.LookRotation(focus - go.transform.position);
            var rt = new RenderTexture(width, height, 24) { antiAliasing = 4 };
            camera.targetTexture = rt;
            camera.Render();
            RenderTexture.active = rt;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            texture.Apply();
            RenderTexture.active = null;
            camera.targetTexture = null;
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Color[] pixels = texture.GetPixels();
            for (int i = 0; i < pixels.Length; i++)
            {
                float g = pixels[i].grayscale * 0.7f;
                pixels[i] = new Color(g, g, g, 1f);
            }

            texture.SetPixels(pixels);
            File.WriteAllBytes(locked, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(go);
            foreach (string p in new[] { path, locked })
            {
                AssetDatabase.ImportAsset(p);
                var importer = (TextureImporter)AssetImporter.GetAtPath(p);
                importer.textureType = TextureImporterType.Sprite;
                importer.mipmapEnabled = false;
                var android = importer.GetPlatformTextureSettings("Android");
                android.overridden = true;
                android.format = TextureImporterFormat.ASTC_6x6;
                android.maxTextureSize = 1024;
                importer.SetPlatformTextureSettings(android);
                importer.SaveAndReimport();
            }

            _report.Add("Level-select preview: PLACEHOLDER render " + path + " (+ locked copy) - replace with the 2D illustration.");
        }

        /// <summary>Same import as Map1-3: single Sprite, alpha is transparency, ASTC on Android.</summary>
        public static void EnsureSprite(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                return;
            }

            bool changed = importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single || !importer.alphaIsTransparency;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            var android = importer.GetPlatformTextureSettings("Android");
            if (!android.overridden)
            {
                android.overridden = true;
                android.format = TextureImporterFormat.ASTC_6x6;
                android.maxTextureSize = 2048;
                importer.SetPlatformTextureSettings(android);
                changed = true;
            }

            if (changed)
            {
                importer.SaveAndReimport();
            }
        }

        // ------------------------------------------------------------------ validation

        private static void Validate(CampaignLevelRecipe recipe, CampaignContext ctx, Transform root)
        {
            float roadHalf = recipe.RoadWidth * 0.5f;
            Vector2[] nodes = recipe.BuildNodes;
            for (int i = 0; i < nodes.Length; i++)
            {
                float distance = RoadDistance(nodes[i]);
                float gap = distance - roadHalf - 1.7f;
                float nearest = float.MaxValue;
                for (int j = 0; j < nodes.Length; j++)
                {
                    if (j != i)
                    {
                        nearest = Mathf.Min(nearest, Vector2.Distance(nodes[i], nodes[j]));
                    }
                }

                bool inside = ctx.InsidePlay(nodes[i], 1f);
                if (gap < 0.4f || distance > 7.6f || nearest < 7.5f || !inside)
                {
                    _report.Add("WARNING: BuildNode " + (i + 1).ToString("00") + " " + nodes[i] + " road distance " + distance.ToString("F1")
                        + " (ring gap " + gap.ToString("F1") + ", tower range 8 must reach the lane), nearest node " + nearest.ToString("F1") + ", inside " + inside);
                }
            }

            for (int r = 0; r < _routes.Count; r++)
            {
                foreach (Vector2 p in _routes[r])
                {
                    if (!ctx.InsidePlay(p, -2f))
                    {
                        _report.Add("WARNING: route " + r + " leaves the play area at " + p);
                        break;
                    }
                }
            }

            int renderers = 0, triangles = 0, materials = 0;
            var unique = new HashSet<Material>();
            foreach (MeshRenderer renderer in ctx.Root.GetComponentsInChildren<MeshRenderer>(true))
            {
                renderers++;
                var filter = renderer.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null)
                {
                    triangles += filter.sharedMesh.triangles.Length / 3;
                }

                foreach (Material m in renderer.sharedMaterials)
                {
                    unique.Add(m);
                }
            }

            materials = unique.Count;
            _report.Add("Generated content: " + renderers + " renderers, " + (triangles / 1000f).ToString("F0") + "k triangles in the whole map, "
                + materials + " materials (editor count, not a device measurement).");
            foreach (var pair in ctx.Counts)
            {
                if (pair.Value > 0)
                {
                    _report.Add("  " + pair.Key + " x" + pair.Value);
                }
            }
        }

        // ------------------------------------------------------------------ helpers

        public static Transform Group(Transform parent, string name)
        {
            Transform t = parent.Find(name);
            if (t == null)
            {
                t = new GameObject(name).transform;
                t.SetParent(parent, false);
            }

            return t;
        }

        private static void Remove(Transform t)
        {
            if (t != null)
            {
                Object.DestroyImmediate(t.gameObject);
            }
        }

        private static GameObject FindRoot(Scene scene, string name)
        {
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                if (go.name == name)
                {
                    return go;
                }
            }

            return null;
        }

        private static float Ground(Terrain terrain, Vector2 p)
        {
            return terrain.transform.position.y + terrain.SampleHeight(new Vector3(p.x, 0f, p.y));
        }

        public static List<Vector2> Smooth(Vector2[] points, float spacing)
        {
            var result = new List<Vector2>();
            for (int i = 0; i < points.Length - 1; i++)
            {
                Vector2 p0 = points[Mathf.Max(0, i - 1)], p1 = points[i], p2 = points[i + 1], p3 = points[Mathf.Min(points.Length - 1, i + 2)];
                int steps = Mathf.Max(2, Mathf.CeilToInt(Vector2.Distance(p1, p2) / spacing));
                for (int s = 0; s < steps; s++)
                {
                    float t = s / (float)steps, t2 = t * t, t3 = t2 * t;
                    result.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3));
                }
            }

            result.Add(points[points.Length - 1]);
            return result;
        }

        public static float DistanceToPolyline(Vector2 p, List<Vector2> line)
        {
            float best = float.MaxValue;
            for (int i = 0; i < line.Count - 1; i++)
            {
                Vector2 a = line[i], ab = line[i + 1] - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }

            return best;
        }
    }
}
