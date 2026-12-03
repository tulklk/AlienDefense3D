using System.Collections.Generic;
using System.IO;
using System.Text;
using AlienDefense.Towers;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools
{
    /// <summary>Card pictures: every TowerDefinition's model is photographed with its own TowerCardPreviewSettings
    /// into Art/Sprite/Play/TowerChoice/Previews/CardPreview_*.png (512 px, transparent, soft contact shadow) and
    /// assigned to its Card Preview Sprite. Re-run after changing a tower's Card Preview values in the Inspector.</summary>
    internal static partial class TowerChoiceCardBuilder
    {
        private const string PreviewFolder = SpriteFolder + "/Previews";
        private const int PreviewSize = 512;
        private const string AngleSheetPath = "Temp/TowerCardPreviewAngles.png";

        /// <summary>Front 3/4 angles picked by eye from the angle sheet (main weapon toward the camera / camera-left,
        /// never the back). Applied once by "Apply Recommended Card Preview Angles"; after that the Inspector values
        /// are the truth and rendering never changes them.</summary>
        private static readonly Dictionary<string, float> RecommendedYaw = new Dictionary<string, float>
        {
            // The TD Sci-Fi turrets point their barrels along +Z: 180 faces them to the camera, +35 more turns the
            // barrels to the camera's left like the painted Mortar card.
            { "tower_blaster", 215f },
            { "tower_frost", 215f },
            { "tower_mortar", 215f },

            // The showcase models face -Z: positive yaw swings the front to the camera's left.
            { "tower_pumpkin", 30f },
            { "tower_gatling", 35f },
            { "tower_bloom", 25f },
            { "tower_storm_coil", 25f },
            { "tower_cryo", 25f },
            { "tower_singularity", 25f },
            { "tower_arc_tesla", 30f },
            { "tower_plasma_reactor", 25f },
            { "tower_quantum_missile", 25f },
            { "tower_omega", 35f },
        };

        [MenuItem("AlienDefense/Setup/HUD/Render Tower Card Previews")]
        private static void RenderPreviewsMenu()
        {
            var report = new StringBuilder("[TowerChoiceCardBuilder] Card previews\n");
            RenderPreviews(AllTowerPaths(), report);
            Debug.Log(report.ToString());
        }

        [MenuItem("CONTEXT/TowerDefinition/Render Choose Tower Card Preview")]
        private static void RenderOne(MenuCommand command)
        {
            var report = new StringBuilder("[TowerChoiceCardBuilder] Card preview\n");
            RenderPreviews(new List<string> { AssetDatabase.GetAssetPath(command.context) }, report);
            Debug.Log(report.ToString());
        }

        [MenuItem("AlienDefense/Setup/HUD/Apply Recommended Card Preview Angles")]
        private static void ApplyRecommendedAngles()
        {
            int changed = 0;
            foreach (string path in AllTowerPaths())
            {
                var tower = AssetDatabase.LoadAssetAtPath<TowerDefinition>(path);
                if (tower == null || !RecommendedYaw.TryGetValue(tower.Id, out float yaw))
                {
                    continue;
                }

                var so = new SerializedObject(tower);
                so.FindProperty("_cardPreview.Yaw").floatValue = yaw;
                so.ApplyModifiedPropertiesWithoutUndo();
                changed++;
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[TowerChoiceCardBuilder] Recommended card angles applied to " + changed + " towers.");
        }

        /// <summary>Debug sheet: one row per tower, columns = yaw 0, 45 ... 315. Written to the project's Temp folder.</summary>
        [MenuItem("AlienDefense/Debug/Tower Card Preview Angle Sheet")]
        private static void RenderAngleSheet()
        {
            const int cell = 160;
            List<string> paths = AllTowerPaths();
            // A plain array, not a Texture2D: the studio's scene swap unloads textures nothing holds.
            int sheetW = cell * 8, sheetH = cell * paths.Count;
            var sheet = new Color32[sheetW * sheetH];
            for (int i = 0; i < sheet.Length; i++)
            {
                sheet[i] = new Color32(20, 60, 140, 255);
            }

            var names = new StringBuilder("[TowerChoiceCardBuilder] Angle sheet rows (top to bottom), columns yaw 0..315 step 45:\n");
            var models = new List<(string id, GameObject model, TowerCardPreviewSettings settings)>();
            foreach (string path in paths)
            {
                var tower = AssetDatabase.LoadAssetAtPath<TowerDefinition>(path);
                models.Add((tower.Id, ModelSource(tower), tower.CardPreview));
                names.AppendLine(tower.Id);
            }

            using (var renderer = new TowerCardPreviewRenderer())
            {
                for (int row = 0; row < models.Count; row++)
                {
                    if (models[row].model == null)
                    {
                        continue;
                    }

                    for (int col = 0; col < 8; col++)
                    {
                        var settings = new TowerCardPreviewSettings
                        {
                            Yaw = col * 45f,
                            Pitch = models[row].settings.Pitch,
                            FieldOfView = models[row].settings.FieldOfView,
                        };
                        Texture2D shot = renderer.Render(models[row].model, settings, cell, false);
                        if (shot == null)
                        {
                            continue;
                        }

                        Color32[] src = shot.GetPixels32();
                        int oy = (models.Count - 1 - row) * cell;
                        for (int y = 0; y < cell; y++)
                        {
                            for (int x = 0; x < cell; x++)
                            {
                                Color32 s = src[y * cell + x];
                                int i = (oy + y) * sheetW + col * cell + x;
                                sheet[i] = Color32.Lerp(sheet[i], s, s.a / 255f);
                            }
                        }

                        Object.DestroyImmediate(shot);
                    }
                }
            }

            var texture = new Texture2D(sheetW, sheetH, TextureFormat.RGBA32, false);
            texture.SetPixels32(sheet);
            texture.Apply();
            File.WriteAllBytes(AngleSheetPath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            Debug.Log(names + "Written: " + Path.GetFullPath(AngleSheetPath));
        }

        /// <summary>Debug sheet of the in-level visual phases: one row per tower, columns P1 P2 P3 (card angle) then the
        /// same three as black silhouettes (they must read apart even without colour). Written to the project's Temp.</summary>
        [MenuItem("AlienDefense/Debug/Towers/Render Visual Phase Sheet")]
        private static void RenderPhaseSheet()
        {
            const int cell = 200;
            List<string> paths = AllTowerPaths();
            int w = cell * 6, h = cell * paths.Count;
            var sheet = new Color32[w * h];
            for (int i = 0; i < sheet.Length; i++)
            {
                sheet[i] = (i % w) < cell * 3 ? new Color32(20, 70, 160, 255) : new Color32(235, 235, 235, 255);
            }

            var jobs = new List<(GameObject model, TowerCardPreviewSettings settings, float scale)>();
            foreach (string path in paths)
            {
                var tower = AssetDatabase.LoadAssetAtPath<TowerDefinition>(path);
                for (int p = 1; p <= 3; p++)
                {
                    // Same framing for all three: P3 fills the cell, P1/P2 show their real size relative to it.
                    float relative = tower.GetPhaseVisual(p).Scale / Mathf.Max(0.001f, tower.GetPhaseVisual(3).Scale);
                    jobs.Add((tower.GetPhaseModel(p), tower.CardPreview, relative));
                }
            }

            using (var renderer = new TowerCardPreviewRenderer())
            {
                for (int j = 0; j < jobs.Count; j++)
                {
                    if (jobs[j].model == null)
                    {
                        continue;
                    }

                    var settings = new TowerCardPreviewSettings
                    {
                        Yaw = jobs[j].settings.Yaw,
                        Pitch = 20f,
                        FieldOfView = jobs[j].settings.FieldOfView,
                        Scale = jobs[j].scale,
                    };
                    Texture2D shot = renderer.Render(jobs[j].model, settings, cell, false);
                    if (shot == null)
                    {
                        continue;
                    }

                    Color32[] src = shot.GetPixels32();
                    Object.DestroyImmediate(shot);
                    int row = j / 3, col = j % 3;
                    int oy = (paths.Count - 1 - row) * cell;
                    for (int y = 0; y < cell; y++)
                    {
                        for (int x = 0; x < cell; x++)
                        {
                            Color32 s = src[y * cell + x];
                            int i = (oy + y) * w + col * cell + x;
                            sheet[i] = Color32.Lerp(sheet[i], s, s.a / 255f);
                            int k = (oy + y) * w + (col + 3) * cell + x;
                            sheet[k] = Color32.Lerp(sheet[k], new Color32(10, 10, 14, 255), s.a / 255f);
                        }
                    }
                }
            }

            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false);
            texture.SetPixels32(sheet);
            texture.Apply();
            File.WriteAllBytes("Temp/TowerVisualPhases.png", texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            var names = new StringBuilder("[TowerChoiceCardBuilder] Phase sheet rows: ");
            foreach (string path in paths)
            {
                names.Append(Path.GetFileNameWithoutExtension(path).Replace("TowerDefinition_", "")).Append(", ");
            }

            Debug.Log(names + "\nWritten: " + Path.GetFullPath("Temp/TowerVisualPhases.png"));
        }

        /// <summary>Renders each tower with its own settings and assigns the sprite. Rendering swaps scenes (which can
        /// unload assets nothing holds), so all shots are taken first and the definitions are reloaded afterwards.</summary>
        private static void RenderPreviews(List<string> towerPaths, StringBuilder report)
        {
            EnsureFolder(PreviewFolder);
            var written = new Dictionary<string, string>();
            var jobs = new List<(string path, string id, string file, GameObject model, TowerCardPreviewSettings settings)>();
            foreach (string path in towerPaths)
            {
                var tower = AssetDatabase.LoadAssetAtPath<TowerDefinition>(path);
                if (tower == null)
                {
                    continue;
                }

                GameObject model = ModelSource(tower);
                if (model == null)
                {
                    report.AppendLine(tower.Id + ": no model - the card shows its placeholder.");
                    continue;
                }

                string file = PreviewFolder + "/CardPreview_" + tower.name.Replace("TowerDefinition_", "") + ".png";
                jobs.Add((path, tower.Id, file, model, tower.CardPreview));
            }

            using (var renderer = new TowerCardPreviewRenderer())
            {
                foreach (var job in jobs)
                {
                    Texture2D shot = renderer.Render(job.model, job.settings, PreviewSize, true);
                    if (shot == null)
                    {
                        report.AppendLine(job.id + ": model has no visible mesh.");
                        continue;
                    }

                    File.WriteAllBytes(job.file, shot.EncodeToPNG());
                    Object.DestroyImmediate(shot);
                    written[job.path] = job.file;
                }
            }

            foreach (KeyValuePair<string, string> pair in written)
            {
                ImportSprite(pair.Value, PreviewSize);
                var tower = AssetDatabase.LoadAssetAtPath<TowerDefinition>(pair.Key);
                var so = new SerializedObject(tower);
                so.FindProperty("_cardPreviewSprite").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(pair.Value);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(tower);
                report.AppendLine(tower.Id + ": " + pair.Value + " (yaw " + tower.CardPreview.Yaw + ")");
            }

            AssetDatabase.SaveAssets();
        }

        private static List<string> AllTowerPaths()
        {
            var paths = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:TowerDefinition", new[] { TowerDataFolder }))
            {
                paths.Add(AssetDatabase.GUIDToAssetPath(guid));
            }

            paths.Sort((a, b) => Order(a).CompareTo(Order(b)));
            return paths;
        }

        /// <summary>Classic towers first, then the collection, so sheets read in a stable order.</summary>
        private static string Order(string path)
        {
            return (path.Contains("/Collection/") ? "1" : "0") + Path.GetFileName(path);
        }
    }
}
