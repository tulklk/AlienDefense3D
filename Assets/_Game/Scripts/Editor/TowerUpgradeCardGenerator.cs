using System.Collections.Generic;
using System.IO;
using System.Text;
using AlienDefense.Meta;
using AlienDefense.Towers;
using AlienDefense.UI.Defense;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools
{
    /// <summary>Gives every tower (and the UFO Base) its own upgrade card, drawn from its real 3D model, and links it
    /// end to end: TowerDefinition._upgradeCardItemId -> MetaItemDefinition (catalog) -> Icon, the one sprite the
    /// Defense tab's Upgrade Cards grid, the Level Up row, the inventory and rewards all show. Re-runnable.
    ///
    /// Per card: the model (TowerDefinition Preview Prefab / Phase 1 model; the Base's preview model) is rendered on a
    /// transparent background with the tower's own Card Preview angle (TowerDefinition > Card Preview: yaw etc.) ->
    /// Thumbnail_X.png; then composited into one shared, procedurally drawn blueprint frame (navy outline, cyan border,
    /// grid, radial glow, a small rarity accent in the corners; the Base gets the premium purple frame) ->
    /// UpgradeCard_X.png, 256 px. Quantities are never drawn in - the grid prints them as text.
    ///
    /// Card ids: a tower keeps the id it already owns alone (save data stays valid: card_turret = Blaster,
    /// card_ice_dagger = Frost, card_mortar, card_ufo = Base, and the existing card_tesla goes to Arc Tesla); a tower that
    /// was borrowing another tower's card gets "card_" + its own id. New cards start at 0 for every player. No cost is
    /// invented: level-up prices stay DefenseMetaConfig's.</summary>
    internal static class TowerUpgradeCardGenerator
    {
        private const string OutFolder = "Assets/_Game/Art/Sprite/MainMenu/Defense/UpgradeCards";
        private const string ItemFolder = "Assets/_Game/Data/Meta/Items";
        private const string CatalogPath = "Assets/_Game/Data/Meta/MetaItemCatalog.asset";
        private const string TowerDataFolder = "Assets/_Game/Data/Towers";
        private const string ConfigPath = "Assets/_Game/Data/Towers/DefenseMetaConfig.asset";
        private const string ReportPath = "Assets/_Game/EditorReports/UpgradeCards/UpgradeCardValidation.md";
        private const int Size = 256;
        private const int Canvas = Size * 2; // painted at 2x, box-filtered down

        /// <summary>Card items that existed before their tower did, reused so their owners keep their cards.</summary>
        private static readonly Dictionary<string, string> LegacyCardIds = new Dictionary<string, string>
        {
            { "tower_arc_tesla", "card_tesla" },
        };

        private sealed class Job
        {
            public string Stem;
            public string DisplayName;
            public string ItemId;
            public string DefinitionPath; // null = the Base
            public GameObject Model;
            public TowerCardPreviewSettings Settings;
            public TowerRarity Rarity;
            public bool Premium;
            public Color ElementGlow; // a = 0: no tint (the plain cyan glow)
            public Color32[] Thumb;
        }

        [MenuItem("AlienDefense/Setup/41. Generate Tower Upgrade Cards")]
        private static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[UpgradeCards] Leave Play mode first.");
                return;
            }

            var report = new StringBuilder("[UpgradeCards]\n");
            List<Job> jobs = CollectJobs(report);
            AssignIds(jobs, report);

            using (var renderer = new TowerCardPreviewRenderer())
            {
                foreach (Job job in jobs)
                {
                    if (job.Model == null)
                    {
                        continue;
                    }

                    Texture2D shot = renderer.Render(job.Model, job.Settings, Canvas, true);
                    if (shot != null)
                    {
                        job.Thumb = shot.GetPixels32();
                        Object.DestroyImmediate(shot);
                    }
                }
            }

            EnsureFolder(OutFolder);
            var catalog = AssetDatabase.LoadAssetAtPath<MetaItemCatalog>(CatalogPath);
            foreach (Job job in jobs)
            {
                if (job.Thumb == null)
                {
                    report.AppendLine($"{job.Stem}: no model to render - card art not generated (check its TowerDefinition model).");
                    continue;
                }

                string thumbPath = $"{OutFolder}/Thumbnail_{job.Stem}.png";
                string cardPath = $"{OutFolder}/UpgradeCard_{job.Stem}.png";
                WritePng(thumbPath, Downsample(job.Thumb, Canvas), Size);
                WritePng(cardPath, Downsample(Compose(job), Canvas), Size);
                Sprite icon = AssetDatabase.LoadAssetAtPath<Sprite>(cardPath);
                MetaItemDefinition item = EnsureItem(job, icon, catalog, report);
                LinkOwner(job, item);
                report.AppendLine($"{job.Stem}: {job.ItemId} -> {cardPath}");
            }

            AssetDatabase.SaveAssets();
            report.AppendLine(Validate(true));
            Debug.Log(report.ToString());
        }

        // ------------------------------------------------------------------------------------------------ jobs

        private static List<Job> CollectJobs(StringBuilder report)
        {
            var jobs = new List<Job>();
            var look = AssetDatabase.LoadAssetAtPath<TowerCardVisualConfig>(TowerCardBuilder.ConfigPath);
            foreach (string guid in AssetDatabase.FindAssets("t:TowerDefinition", new[] { TowerDataFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var tower = AssetDatabase.LoadAssetAtPath<TowerDefinition>(path);
                if (tower == null)
                {
                    continue;
                }

                TowerCardPreviewSettings preview = tower.CardPreview;
                jobs.Add(new Job
                {
                    Stem = tower.name.Replace("TowerDefinition_", "").Replace("Tower_", ""),
                    DisplayName = tower.DisplayName,
                    ItemId = tower.UpgradeCardItemId,
                    DefinitionPath = path,
                    Model = TowerChoiceCardBuilder.ModelSource(tower),
                    Settings = new TowerCardPreviewSettings
                    {
                        Yaw = preview.Yaw, Pitch = 20f, FieldOfView = preview.FieldOfView, Scale = 1f,
                        Offset = new Vector2(0f, 0.02f),
                        TurretPath = preview.TurretPath, TurretEuler = preview.TurretEuler,
                        GunPath = preview.GunPath, GunEuler = preview.GunEuler,
                    },
                    Rarity = tower.Rarity,
                    // Same element colour as the Tower Collection card: tells apart towers that share a mesh
                    // (Blaster / Frost / Mortar are one turret with different paint).
                    ElementGlow = look != null ? look.GetElement(tower.Element).Color : new Color(0f, 0f, 0f, 0f),
                });
            }

            var config = AssetDatabase.LoadAssetAtPath<DefenseMetaConfig>(ConfigPath);
            if (config != null && !string.IsNullOrEmpty(config.BaseCardItemId))
            {
                jobs.Add(new Job
                {
                    Stem = "UFOBase",
                    DisplayName = "UFO Base",
                    ItemId = config.BaseCardItemId,
                    Model = config.BasePreviewModel,
                    Settings = new TowerCardPreviewSettings { Yaw = 0f, Pitch = 28f, FieldOfView = 25f, Scale = 1.05f },
                    Rarity = config.BaseRarity,
                    Premium = true,
                });
            }
            else
            {
                report.AppendLine("UFO Base: DefenseMetaConfig has no Base card id - skipped.");
            }

            return jobs;
        }

        /// <summary>One card per owner. Ids already used by a single owner are kept; a shared id stays with the classic
        /// tower that had it first (the root Data/Towers folder) and the borrowers get their own.</summary>
        private static void AssignIds(List<Job> jobs, StringBuilder report)
        {
            var owners = new Dictionary<string, List<Job>>();
            foreach (Job job in jobs)
            {
                if (string.IsNullOrEmpty(job.ItemId))
                {
                    continue;
                }

                if (!owners.TryGetValue(job.ItemId, out List<Job> list))
                {
                    owners[job.ItemId] = list = new List<Job>();
                }

                list.Add(job);
            }

            foreach (Job job in jobs)
            {
                bool shared = !string.IsNullOrEmpty(job.ItemId) && owners[job.ItemId].Count > 1;
                bool isOriginalOwner = shared && job.DefinitionPath != null && !job.DefinitionPath.Contains("/Collection/");
                if (!string.IsNullOrEmpty(job.ItemId) && (!shared || isOriginalOwner))
                {
                    continue;
                }

                string towerId = job.DefinitionPath != null
                    ? AssetDatabase.LoadAssetAtPath<TowerDefinition>(job.DefinitionPath).Id
                    : "base";
                string previous = job.ItemId;
                job.ItemId = LegacyCardIds.TryGetValue(towerId, out string legacy)
                    ? legacy
                    : "card_" + (towerId.StartsWith("tower_") ? towerId.Substring(6) : towerId);
                report.AppendLine($"{job.Stem}: was using '{(string.IsNullOrEmpty(previous) ? "no card" : previous)}' (shared) -> own card '{job.ItemId}'");
            }
        }

        // ------------------------------------------------------------------------------------------------ art

        /// <summary>The shared frame with the tower on top. Deliberately few details: the card shows at ~60-90 px.</summary>
        private static Color32[] Compose(Job job)
        {
            const int n = Canvas;
            const float margin = 8f, radius = 74f;
            Color outline = new Color(0.04f, 0.08f, 0.18f);
            Color borderTop = job.Premium ? new Color(1f, 0.55f, 1f) : new Color(0.55f, 0.94f, 1f);
            Color borderBottom = job.Premium ? new Color(0.62f, 0.2f, 0.85f) : new Color(0.05f, 0.62f, 0.9f);
            Color heart = job.Premium ? new Color(0.78f, 0.45f, 1f) : new Color(0.38f, 0.86f, 1f);
            Color mid = job.Premium ? new Color(0.45f, 0.2f, 0.85f) : new Color(0.07f, 0.48f, 0.95f);
            Color edge = job.Premium ? new Color(0.2f, 0.06f, 0.42f) : new Color(0.02f, 0.18f, 0.5f);
            Color grid = job.Premium ? new Color(1f, 0.75f, 1f) : new Color(0.7f, 0.95f, 1f);
            Color accent = AccentOf(job.Rarity, job.Premium);
            if (!job.Premium && job.ElementGlow.a > 0f)
            {
                // Element glow behind the tower; the frame stays the shared cyan so the family still reads as one.
                // Only the heart takes the element colour; mid/edge stay blue (yellow x blue mixes to a muddy grey).
                heart = Color.Lerp(heart, job.ElementGlow, 0.9f);
            }

            var px = new Color32[n * n];

            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float d = RoundedBoxDistance(x + 0.5f, y + 0.5f, n, margin, radius); // < 0 inside
                    if (d > 1f)
                    {
                        px[y * n + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float depth = -d;
                    float v = y / (float)n; // 0 bottom, 1 top
                    Color c;
                    if (depth < 9f)
                    {
                        c = outline;
                    }
                    else if (depth < 27f)
                    {
                        c = Color.Lerp(borderBottom, borderTop, v);
                        c = Color.Lerp(c, Color.white, Mathf.Clamp01(1f - Mathf.Abs(depth - 13f) / 3f) * 0.35f); // bevel line
                    }
                    else if (depth < 32f)
                    {
                        c = outline;
                    }
                    else
                    {
                        float dx = (x - n * 0.5f) / (n * 0.5f);
                        float dy = (y - n * 0.47f) / (n * 0.5f);
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        bool tinted = job.ElementGlow.a > 0f && !job.Premium;
                        float core = tinted ? 0.8f : 0.55f; // element glow reaches past the tower's silhouette
                        float k = r / core;
                        c = r < core ? Color.Lerp(heart, mid, tinted ? k * k : Mathf.SmoothStep(0f, 1f, k))
                            : Color.Lerp(mid, edge, Mathf.SmoothStep(0f, 1f, (r - core) / 0.75f));

                        // Blueprint grid, softer toward the centre so the tower stays the subject.
                        float gx = Mathf.Abs(Mathf.Repeat(x - n * 0.5f + 32f, 64f) - 32f);
                        float gy = Mathf.Abs(Mathf.Repeat(y - n * 0.5f + 32f, 64f) - 32f);
                        float line = Mathf.Max(1f - Mathf.Clamp01(gx - 0.8f), 1f - Mathf.Clamp01(gy - 0.8f));
                        c = Color.Lerp(c, grid, line * 0.22f * Mathf.Clamp01(0.45f + r));

                        // Inner edge shadow.
                        c = Color.Lerp(c, outline, Mathf.Clamp01(1f - (depth - 32f) / 22f) * 0.45f);

                        // Rarity accent: small L-brackets in the four corners.
                        if (accent.a > 0f && depth < 44f && IsCornerBracket(x, y, n, margin))
                        {
                            c = Color.Lerp(c, accent, 0.9f);
                        }
                    }

                    c.a = Mathf.Clamp01(1f - d); // 1 px anti-aliased edge
                    px[y * n + x] = c;
                }
            }

            // Tower: the transparent render, inset so nothing touches the border (8-10% safe margin).
            const int inset = 44;
            int inner = n - inset * 2;
            for (int y = 0; y < inner; y++)
            {
                for (int x = 0; x < inner; x++)
                {
                    Color t = SampleBilinear(job.Thumb, n, (x + 0.5f) / inner, (y + 0.5f) / inner);
                    if (t.a <= 0.001f)
                    {
                        continue;
                    }

                    int i = (y + inset) * n + x + inset;
                    Color b = px[i];
                    float a = t.a + b.a * (1f - t.a);
                    Color o = (t * t.a + b * b.a * (1f - t.a)) / Mathf.Max(a, 1e-4f);
                    o.a = a;
                    px[i] = o;
                }
            }

            return px;
        }

        private static Color AccentOf(TowerRarity rarity, bool premium)
        {
            if (premium)
            {
                return new Color(1f, 0.85f, 0.3f, 1f);
            }

            switch (rarity)
            {
                case TowerRarity.Rare: return new Color(0.35f, 0.62f, 1f, 1f);
                case TowerRarity.Epic: return new Color(0.75f, 0.42f, 1f, 1f);
                case TowerRarity.Legendary: return new Color(1f, 0.8f, 0.25f, 1f);
                default: return new Color(0f, 0f, 0f, 0f); // Standard: the plain cyan family look
            }
        }

        private static bool IsCornerBracket(int x, int y, int n, float margin)
        {
            const float length = 60f, thick = 8f, start = 34f;
            float lx = Mathf.Min(x - margin, n - margin - x);
            float ly = Mathf.Min(y - margin, n - margin - y);
            bool inCornerX = lx >= start && lx < start + length;
            bool inCornerY = ly >= start && ly < start + length;
            return (inCornerX && ly >= start && ly < start + thick) || (inCornerY && lx >= start && lx < start + thick);
        }

        private static float RoundedBoxDistance(float x, float y, int n, float margin, float radius)
        {
            float half = n * 0.5f - margin;
            float qx = Mathf.Abs(x - n * 0.5f) - (half - radius);
            float qy = Mathf.Abs(y - n * 0.5f) - (half - radius);
            float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
        }

        private static Color SampleBilinear(Color32[] src, int n, float u, float v)
        {
            float fx = u * n - 0.5f, fy = v * n - 0.5f;
            int x0 = Mathf.Clamp(Mathf.FloorToInt(fx), 0, n - 1), y0 = Mathf.Clamp(Mathf.FloorToInt(fy), 0, n - 1);
            int x1 = Mathf.Min(x0 + 1, n - 1), y1 = Mathf.Min(y0 + 1, n - 1);
            float tx = Mathf.Clamp01(fx - x0), ty = Mathf.Clamp01(fy - y0);
            Color a = Premul(src[y0 * n + x0]), b = Premul(src[y0 * n + x1]);
            Color c = Premul(src[y1 * n + x0]), d = Premul(src[y1 * n + x1]);
            Color p = Color.Lerp(Color.Lerp(a, b, tx), Color.Lerp(c, d, tx), ty);
            if (p.a > 1e-4f)
            {
                p.r /= p.a; p.g /= p.a; p.b /= p.a;
            }

            return p;
        }

        private static Color Premul(Color32 c32)
        {
            Color c = c32;
            return new Color(c.r * c.a, c.g * c.a, c.b * c.a, c.a);
        }

        private static Color32[] Downsample(Color32[] src, int n)
        {
            int m = n / 2;
            var dst = new Color32[m * m];
            for (int y = 0; y < m; y++)
            {
                for (int x = 0; x < m; x++)
                {
                    Color s = Premul(src[(y * 2) * n + x * 2]) + Premul(src[(y * 2) * n + x * 2 + 1])
                        + Premul(src[(y * 2 + 1) * n + x * 2]) + Premul(src[(y * 2 + 1) * n + x * 2 + 1]);
                    s *= 0.25f;
                    if (s.a > 1e-4f)
                    {
                        s.r /= s.a; s.g /= s.a; s.b /= s.a;
                    }

                    dst[y * m + x] = s;
                }
            }

            return dst;
        }

        private static void WritePng(string path, Color32[] pixels, int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = size;
            TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.format = TextureImporterFormat.ASTC_5x5;
            android.maxTextureSize = size;
            android.compressionQuality = 100;
            importer.SetPlatformTextureSettings(android);
            importer.SaveAndReimport();
        }

        // ------------------------------------------------------------------------------------------------ data

        private static MetaItemDefinition EnsureItem(Job job, Sprite icon, MetaItemCatalog catalog, StringBuilder report)
        {
            MetaItemDefinition item = null;
            if (catalog != null)
            {
                catalog.TryGet(job.ItemId, out item);
            }

            string path = $"{ItemFolder}/MetaItem_{job.ItemId}.asset";
            if (item == null)
            {
                item = AssetDatabase.LoadAssetAtPath<MetaItemDefinition>(path);
            }

            bool created = item == null;
            if (created)
            {
                item = ScriptableObject.CreateInstance<MetaItemDefinition>();
                AssetDatabase.CreateAsset(item, path);
            }

            var so = new SerializedObject(item);
            so.FindProperty("_id").stringValue = job.ItemId;
            so.FindProperty("_displayName").stringValue = job.DisplayName + " upgrade card";
            so.FindProperty("_description").stringValue = "Upgrade part required for the " + job.DisplayName;
            so.FindProperty("_icon").objectReferenceValue = icon;
            if (created)
            {
                so.FindProperty("_rarity").enumValueIndex = (int)ItemRarity(job.Rarity);
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(item);

            if (catalog != null && !catalog.TryGet(job.ItemId, out _))
            {
                var cso = new SerializedObject(catalog);
                SerializedProperty items = cso.FindProperty("_items");
                items.arraySize++;
                items.GetArrayElementAtIndex(items.arraySize - 1).objectReferenceValue = item;
                cso.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(catalog);
                report.AppendLine($"{job.Stem}: new item {job.ItemId} added to the catalog (players start with 0).");
            }

            return item;
        }

        private static MetaItemRarity ItemRarity(TowerRarity rarity)
        {
            switch (rarity)
            {
                case TowerRarity.Rare: return MetaItemRarity.Rare;
                case TowerRarity.Epic: return MetaItemRarity.Epic;
                case TowerRarity.Legendary: return MetaItemRarity.Legendary;
                default: return MetaItemRarity.Common;
            }
        }

        private static void LinkOwner(Job job, MetaItemDefinition item)
        {
            if (job.DefinitionPath == null)
            {
                return; // the Base already points at its card id in DefenseMetaConfig
            }

            var tower = AssetDatabase.LoadAssetAtPath<TowerDefinition>(job.DefinitionPath);
            var so = new SerializedObject(tower);
            so.FindProperty("_upgradeCardItemId").stringValue = item.Id;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(tower);
        }

        // ------------------------------------------------------------------------------------------------ validation

        [MenuItem("AlienDefense/Towers/Validate Upgrade Cards")]
        private static void ValidateMenu()
        {
            Debug.Log(Validate(true));
        }

        /// <summary>Every tower and the Base: own card id, item in the catalog, icon assigned, icon not shared, level
        /// costs defined. Missing costs are reported, never invented.</summary>
        internal static string Validate(bool writeFile)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<MetaItemCatalog>(CatalogPath);
            var config = AssetDatabase.LoadAssetAtPath<DefenseMetaConfig>(ConfigPath);
            var rows = new List<(string name, string id)>();
            foreach (string guid in AssetDatabase.FindAssets("t:TowerDefinition", new[] { TowerDataFolder }))
            {
                var t = AssetDatabase.LoadAssetAtPath<TowerDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (t != null)
                {
                    rows.Add((t.DisplayName, t.UpgradeCardItemId));
                }
            }

            if (config != null)
            {
                rows.Add(("UFO Base", config.BaseCardItemId));
            }

            var idCount = new Dictionary<string, int>();
            var iconCount = new Dictionary<Sprite, int>();
            foreach (var row in rows)
            {
                if (string.IsNullOrEmpty(row.id))
                {
                    continue;
                }

                idCount[row.id] = idCount.TryGetValue(row.id, out int c) ? c + 1 : 1;
                if (catalog != null && catalog.TryGet(row.id, out MetaItemDefinition item) && item.Icon != null)
                {
                    iconCount[item.Icon] = iconCount.TryGetValue(item.Icon, out int k) ? k + 1 : 1;
                }
            }

            bool costs = config != null && config.TryGetTowerLevelCost(0, out _);
            var md = new StringBuilder("# Tower Upgrade Card Validation\n\n| Tower | Card id | Status |\n|---|---|---|\n");
            var log = new StringBuilder("Tower Upgrade Card Validation\n");
            foreach (var row in rows)
            {
                var problems = new List<string>();
                MetaItemDefinition item = null;
                if (string.IsNullOrEmpty(row.id))
                {
                    problems.Add("missing upgrade card id");
                }
                else
                {
                    if (idCount[row.id] > 1)
                    {
                        problems.Add("card shared with another tower");
                    }

                    if (catalog == null || !catalog.TryGet(row.id, out item))
                    {
                        problems.Add("item not in MetaItemCatalog");
                    }
                    else if (item.Icon == null)
                    {
                        problems.Add("missing card sprite");
                    }
                    else if (iconCount[item.Icon] > 1)
                    {
                        problems.Add("card sprite shared with another card");
                    }
                }

                if (!costs)
                {
                    problems.Add("no level costs in DefenseMetaConfig");
                }

                string status = problems.Count == 0 ? "✓" : "✕ " + string.Join("; ", problems);
                md.AppendLine($"| {row.name} | {row.id} | {status} |");
                log.AppendLine((problems.Count == 0 ? "✓ " : "✕ ") + row.name + " (" + row.id + ")" + (problems.Count == 0 ? "" : ": " + string.Join("; ", problems)));
            }

            if (writeFile)
            {
                EnsureFolder(Path.GetDirectoryName(ReportPath).Replace('\\', '/'));
                File.WriteAllText(ReportPath, md.ToString());
                AssetDatabase.ImportAsset(ReportPath);
                log.AppendLine("Written: " + ReportPath);
            }

            return log.ToString();
        }

        // ------------------------------------------------------------------------------------------------ debug

        /// <summary>Editor / Play Mode only: +100 of every tower's and the Base's upgrade card in the running profile.</summary>
        [MenuItem("AlienDefense/Debug/Give 100 Upgrade Cards Of Every Tower")]
        private static void GiveCards()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[UpgradeCards] Play Mode only (it edits the running profile).");
                return;
            }

            var root = Object.FindFirstObjectByType<AlienDefense.Core.ApplicationCompositionRoot>();
            var profile = root != null && root.Services != null ? root.Services.PlayerProfileService : null;
            if (profile == null)
            {
                Debug.LogWarning("[UpgradeCards] No running profile.");
                return;
            }

            var given = new HashSet<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:TowerDefinition", new[] { TowerDataFolder }))
            {
                var t = AssetDatabase.LoadAssetAtPath<TowerDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (t != null && !string.IsNullOrEmpty(t.UpgradeCardItemId) && given.Add(t.UpgradeCardItemId))
                {
                    profile.AddItem(t.UpgradeCardItemId, 100);
                }
            }

            var config = AssetDatabase.LoadAssetAtPath<DefenseMetaConfig>(ConfigPath);
            if (config != null && given.Add(config.BaseCardItemId))
            {
                profile.AddItem(config.BaseCardItemId, 100);
            }

            // The Defense tab re-reads the inventory when it opens and after Level Up; this debug change happens
            // while it may already be open, so redraw it now (editor tool - a one-off lookup is fine here).
            var defense = Object.FindFirstObjectByType<AlienDefense.UI.Defense.DefenseScreenPresenter>();
            if (defense != null)
            {
                defense.Refresh();
            }

            Debug.Log("[UpgradeCards] +100 of: " + string.Join(", ", given));
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
