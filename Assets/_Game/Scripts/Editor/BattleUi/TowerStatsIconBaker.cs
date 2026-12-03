using System.Collections.Generic;
using System.IO;
using AlienDefense.Towers;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.BattleUi
{
    /// <summary>Bakes the tower icons of the Damage Statistics popup and the Damage Leaders podium (2026-11-11 user
    /// request: one consistent set, every gun facing LEFT and aiming diagonally DOWN, like the reference icons).
    ///
    /// One shared framing template for every tower: the level-1 model is photographed by TowerCardPreviewRenderer
    /// (studio lights, transparent background, auto fit on the real silhouette) from a 3/4 camera looking down
    /// <see cref="CameraPitch"/> degrees. The yaw is NOT hand-tuned per tower: it is computed from the model's own
    /// TowerVisualAnchors (turret pivot rest pose x ForwardAxis) so the weapon's forward ends up pointing to the
    /// screen's left and <see cref="TowardCamera"/> degrees toward the viewer - with the camera above, that reads as
    /// "left and diagonally down". Every picture then gets the same polish pass (slight saturation / contrast lift,
    /// navy outline for the blue panels), so the whole set matches.
    ///
    /// Output: Art/Sprite/Play/WinPanel/Reward/Stats/TowerCards/TowerCard_{Name}.png (512, transparent), assigned to
    /// each TowerDefinition's Stats Icon; TowerCard_UFO.png for the UFO's own damage (its missiles included). A preview
    /// sheet on the panel blue goes to Logs/BattleUI/TowerCards_Sheet.png. Re-runnable.</summary>
    internal static class TowerStatsIconBaker
    {
        public const string OutputDir = "Assets/_Game/Art/Sprite/Play/WinPanel/Reward/Stats/TowerCards";
        public const string UfoIconPath = OutputDir + "/TowerCard_UFO.png";
        private const string TowerFolder = "Assets/_Game/Data/Towers";
        private const string UfoPrefabPath = "Assets/_Game/Prefabs/Player/UFO_Player.prefab";
        private const int Size = 512;

        /// <summary>Camera tilt looking down at the tower (3/4 view, still showing the gun's side).</summary>
        private const float CameraPitch = 24f;

        /// <summary>How far the gun turns from pure screen-left toward the camera.</summary>
        private const float TowardCamera = 38f;

        /// <summary>Guns that are modelled pointing up are tipped down for the picture only (the model is a clone;
        /// the prefab is untouched). Key = TowerDefinition asset name, value = (child path, local euler added).</summary>
        private static readonly Dictionary<string, (string Path, Vector3 Euler)> GunPoses = new Dictionary<string, (string, Vector3)>
        {
            // Omega: -X lowers the cannon (Debug/Battle UI/Tower Stats Icon Pose Test); a light dip so it reads "aiming down-left"
            { "TowerDefinition_OmegaAnnihilator", ("Rotator", new Vector3(-12f, 0f, 0f)) },
            // TD Sci-Fi turrets: barrels level at rest; a slight dip gives the "aiming down-left" read of the reference
            { "TowerDefinition_Tower_Blaster", ("turret_mount1/turret_head1", new Vector3(15f, 0f, 0f)) },
            { "TowerDefinition_Tower_Frost", ("turret_mount1/turret_head1", new Vector3(15f, 0f, 0f)) },
            { "TowerDefinition_Tower_Mortar", ("turret_mount1/turret_head1", new Vector3(15f, 0f, 0f)) },
        };

        private static readonly Color OutlineColor = new Color(0.04f, 0.07f, 0.18f, 1f);
        private const int OutlineWidth = 4;

        [MenuItem("AlienDefense/Setup/HUD/Battle UI/Bake Tower Stats Icons (all towers)")]
        private static void BakeFromMenu()
        {
            Debug.Log(BakeAll());
        }

        public static string BakeAll()
        {
            if (EditorApplication.isPlaying)
            {
                return "[TowerStatsIconBaker] Stop Play mode first.";
            }

            EnsureFolder(OutputDir);
            // Paths only: the renderer opens an empty studio scene, which unloads assets loaded before it.
            var towerPaths = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:TowerDefinition", new[] { TowerFolder }))
            {
                towerPaths.Add(AssetDatabase.GUIDToAssetPath(guid));
            }

            towerPaths.Sort((a, b) => string.CompareOrdinal(Path.GetFileName(a), Path.GetFileName(b)));
            var report = new List<string>();
            var pictures = new List<Color32[]>(); // kept as arrays: the renderer's scene swap destroys textures

            using (var renderer = new TowerCardPreviewRenderer())
            {
                foreach (string towerPath in towerPaths)
                {
                    var tower = AssetDatabase.LoadAssetAtPath<TowerDefinition>(towerPath);
                    if (tower == null)
                    {
                        continue;
                    }

                    GameObject model = tower.GetPhaseModel(1);
                    if (model == null)
                    {
                        report.Add(tower.name + ": no level-1 model, skipped");
                        continue;
                    }

                    float yaw = YawFacingLeftDown(model, out string how);
                    var settings = new TowerCardPreviewSettings { Yaw = yaw, Pitch = CameraPitch, FieldOfView = 24f, Scale = 0.94f };
                    if (GunPoses.TryGetValue(tower.name, out (string Path, Vector3 Euler) pose))
                    {
                        settings.GunPath = pose.Path;
                        settings.GunEuler = pose.Euler;
                        how += ", gun tipped down " + pose.Euler.x.ToString("F0");
                    }

                    Texture2D shot = renderer.Render(model, settings, Size, false);
                    if (shot == null)
                    {
                        report.Add(tower.name + ": nothing visible, skipped");
                        continue;
                    }

                    Color32[] px = Polish(shot.GetPixels32(), Size);
                    Object.DestroyImmediate(shot);
                    string fileName = "TowerCard_" + FileName(tower);
                    Sprite sprite = Save(fileName, px);
                    pictures.Add(px);

                    var so = new SerializedObject(tower);
                    so.FindProperty("_statsIcon").objectReferenceValue = sprite;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(tower);
                    report.Add(fileName + ".png  (" + tower.DisplayName + ", yaw " + yaw.ToString("F0") + ", " + how + ")");
                }

                // The UFO line (its beam hits and missiles): its own body, same camera, no beam / thruster effects.
                var ufoPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(UfoPrefabPath);
                Transform ufoBody = ufoPrefab != null ? ufoPrefab.transform.Find("ufo") : null;
                if (ufoBody != null)
                {
                    var settings = new TowerCardPreviewSettings { Yaw = 20f, Pitch = CameraPitch, FieldOfView = 24f, Scale = 0.9f };
                    Texture2D shot = renderer.Render(StripEffects(ufoBody.gameObject), settings, Size, false);
                    if (shot != null)
                    {
                        Color32[] px = Polish(shot.GetPixels32(), Size);
                        Object.DestroyImmediate(shot);
                        Save("TowerCard_UFO", px);
                        pictures.Add(px);
                        report.Add("TowerCard_UFO.png  (UFO body - beam and missile damage)");
                    }
                }

                CleanupTemp();
            }

            WriteSheet(pictures);
            AssetDatabase.SaveAssets();
            return "[TowerStatsIconBaker] " + pictures.Count + " icons -> " + OutputDir + "\n" + string.Join("\n", report);
        }

        /// <summary>Debug: the Omega shot with several pivot rotations side by side (Logs/BattleUI/PoseTest.png), to
        /// find which local axis lowers a raised gun.</summary>
        [MenuItem("AlienDefense/Debug/Battle UI/Tower Stats Icon Pose Test (Omega)")]
        private static void PoseTest()
        {
            const string path = "Assets/_Game/Data/Towers/Collection/TowerDefinition_OmegaAnnihilator.asset";
            Vector3[] eulers =
            {
                Vector3.zero, new Vector3(40f, 0f, 0f), new Vector3(-40f, 0f, 0f),
                new Vector3(0f, 0f, 40f), new Vector3(0f, 0f, -40f), new Vector3(0f, 90f, 0f),
            };
            var pictures = new List<Color32[]>();
            using (var renderer = new TowerCardPreviewRenderer())
            {
                var tower = AssetDatabase.LoadAssetAtPath<TowerDefinition>(path);
                GameObject model = tower.GetPhaseModel(1);
                float yaw = YawFacingLeftDown(model, out _);
                foreach (Vector3 euler in eulers)
                {
                    var settings = new TowerCardPreviewSettings
                    {
                        Yaw = yaw, Pitch = CameraPitch, FieldOfView = 24f, Scale = 0.94f, GunPath = "Rotator", GunEuler = euler,
                    };
                    Texture2D shot = renderer.Render(model, settings, Size, false);
                    pictures.Add(shot.GetPixels32());
                    Object.DestroyImmediate(shot);
                }
            }

            WriteSheet(pictures, "Logs/BattleUI/PoseTest.png");
            Debug.Log("[TowerStatsIconBaker] pose test: 0, +X, -X, +Z, -Z, +Y90 -> Logs/BattleUI/PoseTest.png");
        }

        // ------------------------------------------------------------------------------------------------ pose

        /// <summary>The model yaw that turns the weapon's forward to screen-left, <see cref="TowardCamera"/> degrees
        /// toward the viewer (the studio camera looks along +Z, so screen-left is -X and "toward" is -Z).</summary>
        private static float YawFacingLeftDown(GameObject model, out string how)
        {
            var anchors = model.GetComponentInChildren<TowerVisualAnchors>(true);
            Vector3 forward;
            if (anchors != null)
            {
                Transform space = anchors.TurretPivot != null ? anchors.TurretPivot : anchors.transform;
                // rest orientation of the pivot relative to the model root
                Quaternion relative = Quaternion.Inverse(model.transform.rotation) * space.rotation;
                forward = relative * anchors.ForwardAxis;
                how = anchors.TurretPivot != null ? "aimed by turret anchors" : "front from anchors (no turret: aura tower)";
            }
            else
            {
                forward = Vector3.forward;
                how = "no anchors: +Z assumed";
            }

            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-4f)
            {
                forward = Vector3.forward;
            }

            float t = TowardCamera * Mathf.Deg2Rad;
            var desired = new Vector3(-Mathf.Cos(t), 0f, -Mathf.Sin(t));
            return Vector3.SignedAngle(forward.normalized, desired, Vector3.up);
        }

        private static GameObject _temp;

        /// <summary>A hidden copy of the UFO body without its thruster particles / beam meshes.</summary>
        private static GameObject StripEffects(GameObject body)
        {
            CleanupTemp();
            _temp = Object.Instantiate(body);
            _temp.hideFlags = HideFlags.HideAndDontSave;
            _temp.SetActive(false);
            foreach (Transform t in _temp.GetComponentsInChildren<Transform>(true))
            {
                if (t != _temp.transform && (t.name.Contains("VFX") || t.name.Contains("Beam") || t.name.Contains("Thruster")))
                {
                    Object.DestroyImmediate(t.gameObject);
                    break;
                }
            }

            foreach (Transform t in _temp.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.Contains("VFX") || t.name.Contains("Thruster"))
                {
                    t.gameObject.SetActive(false);
                }
            }

            _temp.SetActive(true);
            return _temp;
        }

        private static void CleanupTemp()
        {
            if (_temp != null)
            {
                Object.DestroyImmediate(_temp);
                _temp = null;
            }
        }

        // ------------------------------------------------------------------------------------------------ polish

        /// <summary>Same treatment for every icon: +10% saturation, a touch of contrast (no hue change - tower identity
        /// colours stay), then a navy outline grown out of the silhouette so it reads on the blue panels.</summary>
        private static Color32[] Polish(Color32[] src, int size)
        {
            var px = new Color[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                Color c = src[i];
                if (c.a > 0f)
                {
                    // the render is premultiplied-looking at soft edges; un-premultiply is not needed (opaque models)
                    Color.RGBToHSV(c, out float h, out float s, out float v);
                    s = Mathf.Clamp01(s * 1.1f);
                    v = Mathf.Clamp01((v - 0.5f) * 1.06f + 0.52f);
                    Color graded = Color.HSVToRGB(h, s, v);
                    graded.a = c.a;
                    c = graded;
                }

                px[i] = c;
            }

            // outline: distance to the silhouette within OutlineWidth, soft 1 px edge
            var outline = new float[src.Length];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float best = 0f;
                    for (int dy = -OutlineWidth - 1; dy <= OutlineWidth + 1; dy++)
                    {
                        int yy = y + dy;
                        if (yy < 0 || yy >= size)
                        {
                            continue;
                        }

                        for (int dx = -OutlineWidth - 1; dx <= OutlineWidth + 1; dx++)
                        {
                            int xx = x + dx;
                            if (xx < 0 || xx >= size)
                            {
                                continue;
                            }

                            float a = px[yy * size + xx].a;
                            if (a <= 0.01f)
                            {
                                continue;
                            }

                            float d = Mathf.Sqrt(dx * dx + dy * dy);
                            float cover = Mathf.Clamp01(OutlineWidth + 0.5f - d) * a;
                            if (cover > best)
                            {
                                best = cover;
                            }
                        }
                    }

                    outline[y * size + x] = best;
                }
            }

            var result = new Color32[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                Color top = px[i];
                Color under = OutlineColor;
                under.a = outline[i];
                float a = top.a + under.a * (1f - top.a);
                Color c = a > 0f ? (top * top.a + under * under.a * (1f - top.a)) / a : Color.clear;
                c.a = a;
                result[i] = c;
            }

            return result;
        }

        // ------------------------------------------------------------------------------------------------ output

        private static string FileName(TowerDefinition tower)
        {
            string name = tower.name.Replace("TowerDefinition_", string.Empty).Replace("Tower_", string.Empty);
            return name.Replace(" ", string.Empty);
        }

        private static Sprite Save(string fileName, Color32[] px)
        {
            string path = OutputDir + "/" + fileName + ".png";
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            texture.SetPixels32(px);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 512;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>All icons on the panel blue, 5 per row, for a quick review (not shipped).</summary>
        private static void WriteSheet(List<Color32[]> pictures, string outPath = "Logs/BattleUI/TowerCards_Sheet.png")
        {
            if (pictures.Count == 0)
            {
                return;
            }

            const int cell = 256, gap = 16, columns = 5;
            int rows = (pictures.Count + columns - 1) / columns;
            int w = columns * cell + (columns + 1) * gap, h = rows * cell + (rows + 1) * gap;
            var sheet = new Color[w * h];
            var blue = new Color(0.11f, 0.3f, 0.62f, 1f);
            var tile = new Color(0.08f, 0.22f, 0.5f, 1f);
            for (int i = 0; i < sheet.Length; i++)
            {
                sheet[i] = blue;
            }

            for (int p = 0; p < pictures.Count; p++)
            {
                int col = p % columns, row = p / columns;
                int ox = gap + col * (cell + gap);
                int oy = h - (gap + (row + 1) * cell + row * gap); // top row first
                for (int y = 0; y < cell; y++)
                {
                    for (int x = 0; x < cell; x++)
                    {
                        Color c = pictures[p][(y * 2) * Size + x * 2];
                        Color under = tile;
                        sheet[(oy + y) * w + ox + x] = Color.Lerp(under, new Color(c.r, c.g, c.b, 1f), c.a);
                    }
                }
            }

            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false);
            texture.SetPixels(sheet);
            texture.Apply();
            Directory.CreateDirectory("Logs/BattleUI");
            File.WriteAllBytes(outPath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
