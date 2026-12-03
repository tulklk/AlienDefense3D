using System.Collections.Generic;
using System.IO;
using System.Text;
using AlienDefense.Core;
using AlienDefense.Enemies;
using AlienDefense.Meta;
using AlienDefense.Meta.Loot;
using AlienDefense.Progression;
using AlienDefense.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AlienDefense.EditorTools.MetaSetup
{
    /// <summary>Phase 1 of the meta roadmap (battle loot): creates and wires everything the DNA / resource system
    /// needs, so nothing has to be dragged by hand. Safe to re-run: existing assets are updated in place (same GUIDs),
    /// list entries are added only when missing.
    ///
    /// Creates: 6 resource icons, 6 MetaItemDefinitions (added to MetaItemCatalog -> they show in Inventory >
    /// Materials), 6 VictoryRewardCatalog entries (victory panel + menu reward fly), BattleLootTable (default drops),
    /// MetaContentCatalog, the Bootstrap reference and the XP popup's badge references.</summary>
    public static class MetaPhase1Setup
    {
        private const string IconFolder = "Assets/_Game/Art/UI/MetaResources";
        private const string ItemFolder = "Assets/_Game/Data/Meta/Items";
        private const string MetaFolder = "Assets/_Game/Data/Meta";
        private const string LootFolder = "Assets/_Game/Data/Meta/Loot";
        private const string MetaItemCatalogPath = "Assets/_Game/Data/Meta/MetaItemCatalog.asset";
        private const string RewardCatalogPath = "Assets/_Game/Data/UI/VictoryRewardCatalog.asset";
        private const string LootTablePath = LootFolder + "/BattleLootTable.asset";
        public const string MetaContentPath = MetaFolder + "/MetaContentCatalog.asset";
        private const string BootstrapScenePath = "Assets/_Game/Scenes/Bootstrap/Bootstrap.unity";
        private const string XpPopupPrefabPath = "Assets/_Game/Prefabs/UI/Prefab_XpPopup.prefab";

        private sealed class ResourceSpec
        {
            public VictoryRewardType Type;
            public string Id;
            public string Name;
            public string Description;
            public MetaItemRarity Rarity;
            public Color Main;
            public Color Dark;
            public int Symbol; // 0 helix, 1 core, 2 tube, 3 chip, 4 gear
        }

        private static readonly ResourceSpec[] Specs =
        {
            new ResourceSpec { Type = VictoryRewardType.ZombieDna, Id = MetaItemIds.ZombieDna, Name = "Zombie DNA",
                Description = "Genetic material from abducted zombies. The main research resource.",
                Rarity = MetaItemRarity.Common, Main = Hex("57D96B"), Dark = Hex("1E6B33"), Symbol = 0 },
            new ResourceSpec { Type = VictoryRewardType.MutantDna, Id = MetaItemIds.MutantDna, Name = "Mutant DNA",
                Description = "Unstable DNA from mini bosses. Needed for advanced research and evolutions.",
                Rarity = MetaItemRarity.Rare, Main = Hex("B467FF"), Dark = Hex("4B1F82"), Symbol = 0 },
            new ResourceSpec { Type = VictoryRewardType.BossCore, Id = MetaItemIds.BossCore, Name = "Boss Core",
                Description = "The power core of a defeated boss. A rare evolution material.",
                Rarity = MetaItemRarity.Epic, Main = Hex("FF6A3D"), Dark = Hex("7A1A12"), Symbol = 1 },
            new ResourceSpec { Type = VictoryRewardType.BioSample, Id = MetaItemIds.BioSample, Name = "Bio Sample",
                Description = "Samples taken from abducted animals. Used for biology research.",
                Rarity = MetaItemRarity.Uncommon, Main = Hex("33D6C8"), Dark = Hex("0F6660"), Symbol = 2 },
            new ResourceSpec { Type = VictoryRewardType.AlienTech, Id = MetaItemIds.AlienTech, Name = "Alien Tech",
                Description = "Rare alien technology carried by special enemies.",
                Rarity = MetaItemRarity.Epic, Main = Hex("43B4FF"), Dark = Hex("14457A"), Symbol = 3 },
            new ResourceSpec { Type = VictoryRewardType.Scrap, Id = MetaItemIds.Scrap, Name = "Scrap",
                Description = "Metal salvaged from vehicles and machines. Used for construction and UFO upgrades.",
                Rarity = MetaItemRarity.Common, Main = Hex("B4BDC8"), Dark = Hex("454E5A"), Symbol = 4 },
        };

        [MenuItem("AlienDefense/Meta/1. Setup Battle Loot (Phase 1)")]
        public static void Run()
        {
            var report = new StringBuilder("[MetaPhase1Setup]\n");
            EnsureFolder(IconFolder);
            EnsureFolder(LootFolder);

            var items = new Dictionary<VictoryRewardType, MetaItemDefinition>();
            var icons = new Dictionary<VictoryRewardType, Sprite>();
            foreach (ResourceSpec spec in Specs)
            {
                Sprite icon = PaintIcon(spec);
                icons[spec.Type] = icon;
                items[spec.Type] = CreateOrUpdateItem(spec, icon);
            }

            report.AppendLine("Items: " + AddItemsToCatalog(items.Values));
            report.AppendLine("Victory reward catalog: " + AddRewardEntries(icons));
            BattleLootTable table = CreateOrUpdateLootTable();
            MetaContentCatalog content = CreateOrUpdateContentCatalog(table);
            report.AppendLine("Bootstrap: " + WireBootstrap(content));
            report.AppendLine("XP popup badge: " + WireXpPopup());
            AssetDatabase.SaveAssets();

            report.AppendLine(Validate(false));
            Debug.Log(report.ToString());
        }

        [MenuItem("AlienDefense/Meta/Validate Meta Data")]
        public static void ValidateMenu()
        {
            Debug.Log(Validate(true));
        }

        // ------------------------------------------------------------------ items

        private static MetaItemDefinition CreateOrUpdateItem(ResourceSpec spec, Sprite icon)
        {
            string path = $"{ItemFolder}/MetaItem_{spec.Id}.asset";
            var item = AssetDatabase.LoadAssetAtPath<MetaItemDefinition>(path);
            if (item == null)
            {
                item = ScriptableObject.CreateInstance<MetaItemDefinition>();
                AssetDatabase.CreateAsset(item, path);
            }

            var so = new SerializedObject(item);
            so.FindProperty("_id").stringValue = spec.Id;
            so.FindProperty("_displayName").stringValue = spec.Name;
            so.FindProperty("_description").stringValue = spec.Description;
            so.FindProperty("_icon").objectReferenceValue = icon;
            so.FindProperty("_rarity").intValue = (int)spec.Rarity;
            so.FindProperty("_kind").intValue = (int)MetaItemKind.Material;
            so.FindProperty("_headerColor").colorValue = Color.Lerp(spec.Main, spec.Dark, 0.35f);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(item);
            return item;
        }

        private static string AddItemsToCatalog(IEnumerable<MetaItemDefinition> items)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<MetaItemCatalog>(MetaItemCatalogPath);
            if (catalog == null)
            {
                return "MISSING " + MetaItemCatalogPath;
            }

            var so = new SerializedObject(catalog);
            SerializedProperty list = so.FindProperty("_items");
            int added = 0;
            foreach (MetaItemDefinition item in items)
            {
                if (!Contains(list, item))
                {
                    list.arraySize++;
                    list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = item;
                    added++;
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(catalog);
            return $"{added} added to MetaItemCatalog";
        }

        private static string AddRewardEntries(Dictionary<VictoryRewardType, Sprite> icons)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<VictoryRewardCatalog>(RewardCatalogPath);
            if (catalog == null)
            {
                return "MISSING " + RewardCatalogPath;
            }

            var so = new SerializedObject(catalog);
            SerializedProperty entries = so.FindProperty("_entries");
            int added = 0, updated = 0;
            foreach (ResourceSpec spec in Specs)
            {
                SerializedProperty entry = null;
                for (int i = 0; i < entries.arraySize; i++)
                {
                    SerializedProperty candidate = entries.GetArrayElementAtIndex(i);
                    if (candidate.FindPropertyRelative("Type").intValue == (int)spec.Type)
                    {
                        entry = candidate;
                        break;
                    }
                }

                if (entry == null)
                {
                    entries.arraySize++;
                    entry = entries.GetArrayElementAtIndex(entries.arraySize - 1);
                    added++;
                }
                else
                {
                    updated++;
                }

                entry.FindPropertyRelative("Type").intValue = (int)spec.Type;
                entry.FindPropertyRelative("DisplayName").stringValue = spec.Name;
                entry.FindPropertyRelative("Description").stringValue = spec.Description;
                entry.FindPropertyRelative("Icon").objectReferenceValue = icons[spec.Type];
                entry.FindPropertyRelative("HeaderColor").colorValue = Color.Lerp(spec.Main, spec.Dark, 0.35f);
                entry.FindPropertyRelative("IconHasOwnFrame").boolValue = false;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(catalog);
            return $"{added} added, {updated} updated";
        }

        // ------------------------------------------------------------------ loot table

        private static LootDrop Drop(VictoryRewardType type, int min, int max, float chance, LootTrigger trigger)
        {
            return new LootDrop { Resource = type, MinAmount = min, MaxAmount = max, Chance = chance, Trigger = trigger };
        }

        /// <summary>Starting numbers (placeholders for the economy pass, tuned so one run gives roughly 60-150
        /// Zombie DNA, the scale research costs are planned around). Re-running the setup rewrites them.</summary>
        private static BattleLootTable CreateOrUpdateLootTable()
        {
            var table = AssetDatabase.LoadAssetAtPath<BattleLootTable>(LootTablePath);
            if (table == null)
            {
                table = ScriptableObject.CreateInstance<BattleLootTable>();
                AssetDatabase.CreateAsset(table, LootTablePath);
            }

            const LootTrigger C = LootTrigger.Captured;
            const LootTrigger D = LootTrigger.Defeated;
            const VictoryRewardType Z = VictoryRewardType.ZombieDna;

            var so = new SerializedObject(table);
            SetDrops(so.FindProperty("_defaultEnemyDrops"), Drop(Z, 2, 4, 1f, C), Drop(Z, 1, 1, 0.35f, D));

            var overrides = new List<(string id, LootDrop[] drops)>
            {
                ("enemy_runner", new[] { Drop(Z, 1, 3, 1f, C), Drop(Z, 1, 1, 0.25f, D) }),
                ("enemy_shield", new[] { Drop(Z, 4, 6, 1f, C), Drop(Z, 1, 2, 0.5f, D) }),
                ("enemy_armored", new[] { Drop(Z, 2, 3, 0.6f, D), Drop(VictoryRewardType.Scrap, 1, 1, 0.25f, D) }),
                ("enemy_tank", new[] { Drop(Z, 2, 4, 0.8f, D), Drop(VictoryRewardType.Scrap, 1, 2, 0.3f, D) }),
                ("enemy_zombie2", new[] { Drop(Z, 2, 4, 1f, C), Drop(Z, 1, 1, 0.35f, D), Drop(VictoryRewardType.AlienTech, 1, 1, 0.03f, C) }),
                ("enemy_boss", new[] { Drop(Z, 10, 15, 1f, D) }),
                ("enemy_boss_level2", new[] { Drop(Z, 12, 18, 1f, D) }),
                ("enemy_boss_level3", new[] { Drop(Z, 15, 20, 1f, D) }),
            };

            SerializedProperty overrideList = so.FindProperty("_enemyOverrides");
            overrideList.arraySize = overrides.Count;
            for (int i = 0; i < overrides.Count; i++)
            {
                SerializedProperty entry = overrideList.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("EnemyId").stringValue = overrides[i].id;
                SetDrops(entry.FindPropertyRelative("Drops"), overrides[i].drops);
            }

            SetDrops(so.FindProperty("_miniBossDrops"), Drop(VictoryRewardType.MutantDna, 2, 3, 1f, D), Drop(Z, 3, 5, 1f, D));
            SetDrops(so.FindProperty("_finalBossDrops"), Drop(VictoryRewardType.BossCore, 1, 1, 1f, D),
                Drop(VictoryRewardType.MutantDna, 4, 6, 1f, D));

            var rules = new List<(string label, string[] words, LootDrop drop)>
            {
                ("Animals", new[] { "cow", "sheep", "horse", "pig", "goat", "chicken", "duck", "rabbit" },
                    Drop(VictoryRewardType.BioSample, 1, 2, 1f, C)),
                ("Mushrooms", new[] { "mushroom" }, Drop(VictoryRewardType.BioSample, 1, 1, 0.15f, C)),
                ("Vehicles", new[] { "boat", "truck", "sedan", "vehicle", "van", "scooter", "container", "tractor" },
                    Drop(VictoryRewardType.Scrap, 2, 4, 1f, C)),
                ("Small metal", new[] { "metal", "wheelbarrow", "harrow", "tool", "trashbin", "mailbox", "wateringcan", "watercan" },
                    Drop(VictoryRewardType.Scrap, 1, 1, 0.25f, C)),
            };

            SerializedProperty ruleList = so.FindProperty("_propRules");
            ruleList.arraySize = rules.Count;
            for (int i = 0; i < rules.Count; i++)
            {
                SerializedProperty rule = ruleList.GetArrayElementAtIndex(i);
                rule.FindPropertyRelative("Label").stringValue = rules[i].label;
                SerializedProperty words = rule.FindPropertyRelative("Keywords");
                words.arraySize = rules[i].words.Length;
                for (int w = 0; w < rules[i].words.Length; w++)
                {
                    words.GetArrayElementAtIndex(w).stringValue = rules[i].words[w];
                }

                SetDrop(rule.FindPropertyRelative("Drop"), rules[i].drop);
            }

            so.FindProperty("_battleRewardMultiplier").floatValue = 1f;
            so.FindProperty("_rewardCatalog").objectReferenceValue = AssetDatabase.LoadAssetAtPath<VictoryRewardCatalog>(RewardCatalogPath);
            so.FindProperty("_popupOnNormalKills").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(table);
            return table;
        }

        private static void SetDrops(SerializedProperty array, params LootDrop[] drops)
        {
            array.arraySize = drops.Length;
            for (int i = 0; i < drops.Length; i++)
            {
                SetDrop(array.GetArrayElementAtIndex(i), drops[i]);
            }
        }

        private static void SetDrop(SerializedProperty p, LootDrop drop)
        {
            p.FindPropertyRelative("Resource").intValue = (int)drop.Resource;
            p.FindPropertyRelative("MinAmount").intValue = drop.MinAmount;
            p.FindPropertyRelative("MaxAmount").intValue = drop.MaxAmount;
            p.FindPropertyRelative("Chance").floatValue = drop.Chance;
            p.FindPropertyRelative("Trigger").intValue = (int)drop.Trigger;
        }

        private static MetaContentCatalog CreateOrUpdateContentCatalog(BattleLootTable table)
        {
            var content = AssetDatabase.LoadAssetAtPath<MetaContentCatalog>(MetaContentPath);
            if (content == null)
            {
                content = ScriptableObject.CreateInstance<MetaContentCatalog>();
                AssetDatabase.CreateAsset(content, MetaContentPath);
            }

            var so = new SerializedObject(content);
            so.FindProperty("_battleLoot").objectReferenceValue = table;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(content);
            return content;
        }

        // ------------------------------------------------------------------ scene / prefab wiring

        private static string WireBootstrap(MetaContentCatalog content)
        {
            Scene scene = SceneManager.GetSceneByPath(BootstrapScenePath);
            bool openedHere = !scene.isLoaded;
            if (openedHere)
            {
                scene = EditorSceneManager.OpenScene(BootstrapScenePath, OpenSceneMode.Additive);
            }

            try
            {
                BootstrapLoadingController controller = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    controller = root.GetComponentInChildren<BootstrapLoadingController>(true);
                    if (controller != null)
                    {
                        break;
                    }
                }

                if (controller == null)
                {
                    return "BootstrapLoadingController not found";
                }

                var so = new SerializedObject(controller);
                SerializedProperty field = so.FindProperty("_metaContent");
                if (field.objectReferenceValue == content)
                {
                    return "already wired";
                }

                field.objectReferenceValue = content;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                return "wired + saved";
            }
            finally
            {
                if (openedHere)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private static string WireXpPopup()
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(XpPopupPrefabPath);
            try
            {
                var view = contents.GetComponent<XpPopupView>();
                Transform badge = contents.transform.Find("Content/XpBadge");
                Transform label = contents.transform.Find("Content/XpBadge/XpLabel");
                if (view == null || badge == null)
                {
                    return "XpPopupView or Content/XpBadge missing";
                }

                var so = new SerializedObject(view);
                so.FindProperty("_badge").objectReferenceValue = badge.GetComponent<UnityEngine.UI.Image>();
                so.FindProperty("_badgeLabel").objectReferenceValue = label != null ? label.GetComponent<TMPro.TextMeshProUGUI>() : null;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(contents, XpPopupPrefabPath);
                return "wired";
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        // ------------------------------------------------------------------ validation

        /// <summary>Checks the loot data for the mistakes that would silently break it. Returns a readable report.</summary>
        public static string Validate(bool verbose)
        {
            var errors = new List<string>();
            var warnings = new List<string>();

            var content = AssetDatabase.LoadAssetAtPath<MetaContentCatalog>(MetaContentPath);
            if (content == null)
            {
                errors.Add("MetaContentCatalog missing - run AlienDefense/Meta/1. Setup Battle Loot (Phase 1).");
            }

            BattleLootTable table = content != null ? content.BattleLoot : null;
            if (content != null && table == null)
            {
                errors.Add("MetaContentCatalog has no BattleLootTable.");
            }

            var itemCatalog = AssetDatabase.LoadAssetAtPath<MetaItemCatalog>(MetaItemCatalogPath);
            var enemyIds = new HashSet<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:EnemyDefinition"))
            {
                var definition = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (definition != null && !string.IsNullOrEmpty(definition.Id))
                {
                    enemyIds.Add(definition.Id);
                }
            }

            if (table != null)
            {
                var used = new HashSet<VictoryRewardType>();
                CheckDrops("Default enemy drops", table.DefaultEnemyDrops, used, errors);
                CheckDrops("Mini boss drops", table.MiniBossDrops, used, errors);
                CheckDrops("Final boss drops", table.FinalBossDrops, used, errors);

                var seen = new HashSet<string>();
                foreach (EnemyLootEntry entry in table.EnemyOverrides)
                {
                    if (entry == null || string.IsNullOrEmpty(entry.EnemyId))
                    {
                        errors.Add("Enemy override with an empty id.");
                        continue;
                    }

                    if (!seen.Add(entry.EnemyId))
                    {
                        errors.Add($"Duplicate enemy override '{entry.EnemyId}'.");
                    }

                    if (!enemyIds.Contains(entry.EnemyId))
                    {
                        warnings.Add($"Enemy override '{entry.EnemyId}' matches no EnemyDefinition.");
                    }

                    CheckDrops($"Enemy '{entry.EnemyId}'", entry.Drops, used, errors);
                }

                foreach (PropLootRule rule in table.PropRules)
                {
                    if (rule == null || rule.Keywords == null || rule.Keywords.Length == 0)
                    {
                        errors.Add("Prop rule without keywords.");
                        continue;
                    }

                    foreach (string keyword in rule.Keywords)
                    {
                        if (string.IsNullOrWhiteSpace(keyword) || keyword != keyword.ToLowerInvariant())
                        {
                            errors.Add($"Prop rule '{rule.Label}': keyword '{keyword}' must be non-empty lower-case.");
                        }
                    }

                    CheckDrops($"Prop rule '{rule.Label}'", new[] { rule.Drop }, used, errors);
                }

                if (table.RewardCatalog == null)
                {
                    errors.Add("BattleLootTable has no VictoryRewardCatalog (popups would have no icons).");
                }

                foreach (VictoryRewardType type in used)
                {
                    string itemId = LevelRewardService.GetItemId(type);
                    bool currency = type == VictoryRewardType.Coins || type == VictoryRewardType.Gems || type == VictoryRewardType.Experience;
                    if (!currency && string.IsNullOrEmpty(itemId))
                    {
                        errors.Add($"Resource {type} has no inventory item id (LevelRewardService.GetItemId).");
                    }
                    else if (!currency && itemCatalog != null && !itemCatalog.TryGet(itemId, out _))
                    {
                        errors.Add($"Item '{itemId}' ({type}) is not in MetaItemCatalog.");
                    }

                    if (table.RewardCatalog != null && (!table.RewardCatalog.TryGet(type, out VictoryRewardCatalog.Entry entry) || entry.Icon == null))
                    {
                        errors.Add($"VictoryRewardCatalog has no icon for {type}.");
                    }
                }
            }

            var report = new StringBuilder("[Meta Validate] ");
            report.Append(errors.Count == 0 ? "OK" : errors.Count + " error(s)");
            report.Append(warnings.Count > 0 ? $", {warnings.Count} warning(s)" : string.Empty).Append('\n');
            foreach (string e in errors)
            {
                report.Append("  ERROR ").Append(e).Append('\n');
            }

            foreach (string w in warnings)
            {
                report.Append("  WARN  ").Append(w).Append('\n');
            }

            if (verbose && table != null)
            {
                report.Append($"  {table.EnemyOverrides.Length} enemy overrides, {table.PropRules.Length} prop rules, multiplier {table.BattleRewardMultiplier}\n");
            }

            return report.ToString();
        }

        private static void CheckDrops(string owner, LootDrop[] drops, HashSet<VictoryRewardType> used, List<string> errors)
        {
            if (drops == null)
            {
                return;
            }

            for (int i = 0; i < drops.Length; i++)
            {
                LootDrop drop = drops[i];
                if (drop.MaxAmount < drop.MinAmount || drop.MaxAmount <= 0)
                {
                    errors.Add($"{owner} #{i}: amount range {drop.MinAmount}-{drop.MaxAmount} is invalid.");
                }

                if (drop.Chance <= 0f)
                {
                    errors.Add($"{owner} #{i}: chance is 0 (the line can never drop).");
                }

                if (drop.Trigger == 0)
                {
                    errors.Add($"{owner} #{i}: no trigger (Captured / Defeated).");
                }

                used.Add(drop.Resource);
            }
        }

        // ------------------------------------------------------------------ debug

        [MenuItem("AlienDefense/Debug/Meta/Add 100 Of Each Battle Resource")]
        private static void DebugAddResources()
        {
            ApplicationCompositionRoot root = Object.FindFirstObjectByType<ApplicationCompositionRoot>();
            var profile = root != null && root.Services != null ? root.Services.PlayerProfileService : null;
            if (!Application.isPlaying || profile == null)
            {
                Debug.LogWarning("[MetaPhase1Setup] Enter Play mode from the Bootstrap scene first (needs the live profile).");
                return;
            }

            profile.BeginBatch();
            try
            {
                foreach (ResourceSpec spec in Specs)
                {
                    profile.AddItem(spec.Id, 100);
                }
            }
            finally
            {
                profile.EndBatch();
            }

            root.Services.Inventory?.NotifyChanged();
            Debug.Log("[MetaPhase1Setup] Added 100 of each battle resource and saved.");
        }

        // ------------------------------------------------------------------ icons

        private static Sprite PaintIcon(ResourceSpec spec)
        {
            const int size = 256;
            var pixels = new Color[size * size];
            for (int py = 0; py < size; py++)
            {
                for (int px = 0; px < size; px++)
                {
                    float x = (px + 0.5f) / size * 2f - 1f;
                    float y = (py + 0.5f) / size * 2f - 1f;
                    pixels[py * size + px] = Shade(spec, x, y, 2f / size);
                }
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.SetPixels(pixels);
            texture.Apply();
            string path = $"{IconFolder}/Icon_{spec.Id}.png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = 256;
            var android = importer.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.format = TextureImporterFormat.ASTC_4x4;
            android.maxTextureSize = 256;
            android.compressionQuality = 100;
            importer.SetPlatformTextureSettings(android);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>Round badge (radial gradient, dark rim, soft top gloss) with a white, dark-outlined symbol.</summary>
        private static Color Shade(ResourceSpec spec, float x, float y, float pixel)
        {
            float badge = Circle(x, y, 0.9f);
            if (badge > pixel)
            {
                return Color.clear;
            }

            float r = Mathf.Sqrt(x * x + y * y);
            Color c = Color.Lerp(spec.Main, spec.Dark, Mathf.SmoothStep(0.15f, 0.95f, r + y * 0.25f));
            float rim = Mathf.Abs(badge + 0.04f) - 0.04f;
            c = Color.Lerp(c, spec.Dark * 0.6f, Coverage(rim, pixel));

            float gloss = Ellipse(x, y - 0.45f, 0.62f, 0.32f);
            c = Color.Lerp(c, Color.white, Coverage(gloss, pixel * 6f) * 0.22f);

            float symbol = Symbol(spec.Symbol, x, y);
            c = Color.Lerp(c, spec.Dark * 0.45f, Coverage(symbol - 0.075f, pixel));
            Color fill = Color.Lerp(Color.white, spec.Main, 0.25f + 0.25f * Mathf.Clamp01(-y));
            c = Color.Lerp(c, fill, Coverage(symbol, pixel));

            c.a = Coverage(badge, pixel);
            return c;
        }

        private static float Symbol(int kind, float x, float y)
        {
            switch (kind)
            {
                case 0: return Helix(x, y);
                case 1: return Mathf.Min(Mathf.Abs(Ellipse(x, y, 0.62f, 0.2f)) - 0.05f, Circle(x, y, 0.33f));
                case 2: return TestTube(x, y);
                case 3: return Chip(x, y);
                default: return Gear(x, y);
            }
        }

        private static float Helix(float x, float y)
        {
            if (Mathf.Abs(y) > 0.66f)
            {
                return 1f;
            }

            float phase = y * Mathf.PI * 1.5f;
            float a = Mathf.Abs(x - 0.3f * Mathf.Sin(phase)) - 0.075f;
            float b = Mathf.Abs(x + 0.3f * Mathf.Sin(phase)) - 0.075f;
            float d = Mathf.Min(a, b);
            float rungY = Mathf.Abs(Mathf.Repeat(y + 0.11f, 0.22f) - 0.11f) - 0.03f;
            float rungX = Mathf.Abs(x) - Mathf.Abs(0.3f * Mathf.Sin(phase));
            return Mathf.Min(d, Mathf.Max(rungY, rungX));
        }

        private static float TestTube(float x, float y)
        {
            float rx = x * 0.866f + y * 0.5f, ry = -x * 0.5f + y * 0.866f; // rotate 30 degrees
            float body = Box(rx, ry + 0.05f, 0.17f, 0.55f, 0.17f);
            float lip = Box(rx, ry - 0.55f, 0.24f, 0.05f, 0.03f);
            return Mathf.Min(body, lip);
        }

        private static float Chip(float x, float y)
        {
            float body = Box(x, y, 0.4f, 0.4f, 0.08f);
            float core = -(Box(x, y, 0.18f, 0.18f, 0.03f));
            float pins = 1f;
            for (int i = -1; i <= 1; i++)
            {
                float o = i * 0.22f;
                pins = Mathf.Min(pins, Box(x - o, y, 0.05f, 0.62f, 0.02f));
                pins = Mathf.Min(pins, Box(x, y - o, 0.62f, 0.05f, 0.02f));
            }

            return Mathf.Max(Mathf.Min(body, pins), core);
        }

        private static float Gear(float x, float y)
        {
            float r = Mathf.Sqrt(x * x + y * y);
            float angle = Mathf.Atan2(y, x);
            float tooth = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Mathf.Cos(angle * 8f) + 0.15f) / 0.5f));
            float outer = (r - (0.47f + 0.15f * tooth)) * 0.8f;
            float hole = 0.2f - r;
            return Mathf.Max(outer, hole);
        }

        private static float Coverage(float distance, float pixel) => Mathf.Clamp01(0.5f - distance / pixel);
        private static float Circle(float x, float y, float r) => Mathf.Sqrt(x * x + y * y) - r;

        private static float Ellipse(float x, float y, float rx, float ry) =>
            (Mathf.Sqrt(x * x / (rx * rx) + y * y / (ry * ry)) - 1f) * Mathf.Min(rx, ry);

        private static float Box(float x, float y, float hw, float hh, float r)
        {
            float qx = Mathf.Abs(x) - hw + r, qy = Mathf.Abs(y) - hh + r;
            return Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f))
                + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        // ------------------------------------------------------------------ helpers

        private static bool Contains(SerializedProperty list, Object item)
        {
            for (int i = 0; i < list.arraySize; i++)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == item)
                {
                    return true;
                }
            }

            return false;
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

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out Color c);
            return c;
        }
    }
}
