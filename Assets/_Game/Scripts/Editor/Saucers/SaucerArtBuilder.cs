using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AlienDefense.Meta;
using AlienDefense.Meta.Saucers;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AlienDefense.EditorTools.Saucers
{
    /// <summary>AlienDefense/Setup/53. Build Saucer Cards, Abilities + Artwork. Run after menu 51. Builds:
    /// - 15 card artworks (512) - each rendered from its own saucer model (UFO_ProfilePreview + SaucerVisual, posed pilot)
    ///   over its own themed procedural background (no text, no frame: UI overlays stay separate);
    /// - 45 ability icons (256) - each a different composition of lit 3D motifs (SaucerIconPainter) on a rounded frame;
    /// - 15 Saucer Card MetaItems (card_saucer_001..015, shared inventory) and the SaucerProgressionConfig (PROPOSED
    ///   card costs, both approval gates off), wired into the catalog and every SaucerDefinition.
    /// Idempotent (stable ids, assets rewritten in place); refuses in Play mode; never runs at runtime.</summary>
    public static class SaucerArtBuilder
    {
        public const string CardArtDir = SaucerKit.ArtRoot + "/Cards";
        public const string AbilityIconDir = SaucerKit.ArtRoot + "/Abilities";
        public const string CardItemDir = "Assets/_Game/Data/Meta/Items/SaucerCards";
        public const string ConfigPath = SaucerBuilder.DataDir + "/SaucerProgressionConfig.asset";
        private const string ItemCatalogPath = "Assets/_Game/Data/Meta/MetaItemCatalog.asset";

        [MenuItem("AlienDefense/Setup/53. Build Saucer Cards, Abilities + Artwork")]
        private static void Menu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[SaucerArt] exit Play mode first"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(Build());
        }

        public static string Build(bool icons = true, bool cards = true)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "ABORT: exit Play mode first";
            var catalog = AssetDatabase.LoadAssetAtPath<SaucerCatalog>(SaucerBuilder.CatalogPath);
            if (catalog == null || catalog.Count != 15) return "ABORT: run menu 51 first (15 saucers expected)";
            Directory.CreateDirectory(CardArtDir);
            Directory.CreateDirectory(AbilityIconDir);
            Directory.CreateDirectory(CardItemDir);
            var report = new List<string>();
            SaucerProgressionConfig config = BuildConfig();
            catalog.EditorSetProgression(config);
            EditorUtility.SetDirty(catalog);
            report.Add("progression config (PROPOSED costs, economy + abilities gates OFF)");

            var kit = new SaucerKit();
            Sprite[][] abilityIcons = icons ? RenderAbilityIcons(kit, report) : null;
            Sprite[] cardArt = cards ? RenderCardArt(catalog, report) : null;

            var items = new List<MetaItemDefinition>();
            for (int i = 0; i < catalog.Count; i++)
            {
                SaucerDefinition def = catalog.Saucers[i];
                Sprite art = cardArt != null ? cardArt[i] : def.CardArt;
                MetaItemDefinition item = CardItem(def, art);
                items.Add(item);
                SaucerAbility[] abilities = SaucerAbilityData.All[i].ToArray();
                for (int a = 0; a < abilities.Length; a++)
                {
                    Sprite icon = abilityIcons != null ? abilityIcons[i][a] : FindAbility(def, abilities[a].Id).Icon;
                    abilities[a].Icon = icon;
                }

                def.EditorSetProgression(item, art, abilities);
                EditorUtility.SetDirty(def);
            }

            report.Add(AddToItemCatalog(items));
            AssetDatabase.SaveAssets();
            return "[SaucerArt]\n  " + string.Join("\n  ", report);
        }

        private static SaucerAbility FindAbility(SaucerDefinition def, string id)
        {
            foreach (SaucerAbility a in def.Abilities) if (a.Id == id) return a;
            return default;
        }

        // ================================================================== config + items

        private static SaucerProgressionConfig BuildConfig()
        {
            var config = AssetDatabase.LoadAssetAtPath<SaucerProgressionConfig>(ConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<SaucerProgressionConfig>();
                AssetDatabase.CreateAsset(config, ConfigPath);
            }

            // PROPOSED (Docs/Saucers/SAUCER_CARD_ECONOMY.md): unlock + cards for 2/3/4/5 stars, per rarity.
            config.EditorSetup(new[]
            {
                new SaucerProgressionConfig.RarityCosts { Rarity = SaucerRarity.Common, UnlockCards = 20, StarCards = new[] { 10, 20, 30, 50 } },
                new SaucerProgressionConfig.RarityCosts { Rarity = SaucerRarity.Rare, UnlockCards = 30, StarCards = new[] { 15, 30, 45, 75 } },
                new SaucerProgressionConfig.RarityCosts { Rarity = SaucerRarity.Epic, UnlockCards = 40, StarCards = new[] { 20, 40, 60, 100 } },
                new SaucerProgressionConfig.RarityCosts { Rarity = SaucerRarity.Legendary, UnlockCards = 60, StarCards = new[] { 30, 60, 90, 150 } },
                new SaucerProgressionConfig.RarityCosts { Rarity = SaucerRarity.Mythic, UnlockCards = 80, StarCards = new[] { 40, 80, 120, 200 } },
            });
            EditorUtility.SetDirty(config);
            return config;
        }

        private static MetaItemRarity ItemRarity(SaucerRarity r)
        {
            switch (r)
            {
                case SaucerRarity.Rare: return MetaItemRarity.Rare;
                case SaucerRarity.Epic: return MetaItemRarity.Epic;
                case SaucerRarity.Legendary:
                case SaucerRarity.Mythic: return MetaItemRarity.Legendary; // the item ladder has no Mythic (not added)
                default: return MetaItemRarity.Common;
            }
        }

        private static MetaItemDefinition CardItem(SaucerDefinition def, Sprite art)
        {
            string id = "card_" + def.Id; // card_saucer_001
            string path = CardItemDir + "/MetaItem_" + id + ".asset";
            var item = AssetDatabase.LoadAssetAtPath<MetaItemDefinition>(path);
            if (item == null)
            {
                item = ScriptableObject.CreateInstance<MetaItemDefinition>();
                AssetDatabase.CreateAsset(item, path);
            }

            var so = new SerializedObject(item);
            so.FindProperty("_id").stringValue = id;
            so.FindProperty("_displayName").stringValue = def.DisplayName + " Card";
            so.FindProperty("_description").stringValue = "Collect " + def.DisplayName + " Cards to unlock this saucer and raise its stars.";
            so.FindProperty("_icon").objectReferenceValue = art;
            so.FindProperty("_rarity").enumValueIndex = (int)ItemRarity(def.Rarity);
            so.FindProperty("_kind").enumValueIndex = (int)MetaItemKind.Material;
            so.FindProperty("_headerColor").colorValue = SaucerDefinition.RarityColor(def.Rarity);
            so.ApplyModifiedPropertiesWithoutUndo();
            return item;
        }

        private static string AddToItemCatalog(List<MetaItemDefinition> items)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<MetaItemCatalog>(ItemCatalogPath);
            if (catalog == null) return "MetaItemCatalog NOT FOUND";
            var so = new SerializedObject(catalog);
            SerializedProperty list = so.FindProperty("_items");
            int added = 0;
            foreach (MetaItemDefinition item in items)
            {
                bool present = false;
                for (int i = 0; i < list.arraySize; i++) if (list.GetArrayElementAtIndex(i).objectReferenceValue == item) present = true;
                if (present) continue;
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = item;
                added++;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            return "15 Saucer Card items (card_saucer_001..015): " + added + " added to MetaItemCatalog";
        }

        // ================================================================== textures

        private static Sprite SaveSprite(Texture2D tex, string path, int maxSize, int androidSize)
        {
            File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.maxTextureSize = maxSize;
            TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = androidSize;
            android.format = TextureImporterFormat.ASTC_6x6;
            imp.SetPlatformTextureSettings(android);
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Color Over(Color dst, Color src) => new Color(
            Mathf.Lerp(dst.r, src.r, src.a), Mathf.Lerp(dst.g, src.g, src.a), Mathf.Lerp(dst.b, src.b, src.a), Mathf.Max(dst.a, src.a));

        // ================================================================== ability icons

        private static Sprite[][] RenderAbilityIcons(SaucerKit kit, List<string> report)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var result = new Sprite[15][];
            try
            {
                SaucerBuilder.Lights(scene);
                var fill = new GameObject("Fill");
                SceneManager.MoveGameObjectToScene(fill, scene);
                fill.transform.rotation = Quaternion.Euler(20f, -140f, 0f);
                var fl = fill.AddComponent<Light>();
                fl.type = LightType.Directional;
                fl.intensity = 0.55f;
                fl.color = new Color(0.75f, 0.85f, 1f);
                var painter = new SaucerIconPainter(kit, scene);
                for (int s = 0; s < 15; s++)
                {
                    result[s] = new Sprite[3];
                    for (int a = 0; a < 3; a++)
                    {
                        SaucerAbility ability = SaucerAbilityData.All[s][a];
                        IconRecipe recipe = SaucerIconRecipes.All[s * 3 + a];
                        painter.Clear();
                        recipe.Paint(painter);
                        Texture2D render = SaucerBuilder.Render(scene, Vector3.zero, Quaternion.Euler(8f, 0f, 0f), 11f, 20f, 256, 256, true);
                        Texture2D icon = FrameIcon(render, recipe.Top, recipe.Bottom);
                        result[s][a] = SaveSprite(icon, AbilityIconDir + "/Icon_" + ability.Id + ".png", 256, 128);
                        UnityEngine.Object.DestroyImmediate(render);
                        UnityEngine.Object.DestroyImmediate(icon);
                    }
                }

                painter.Clear();
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }

            report.Add("45 ability icons rendered (256 master, Android 128 ASTC) to " + AbilityIconDir);
            return result;
        }

        /// <summary>Rounded-square frame: vertical gradient, soft centre glow, sheen, light inner rim, drop shadow under
        /// the motif render, transparent corners.</summary>
        private static Texture2D FrameIcon(Texture2D motif, Color top, Color bottom)
        {
            const int n = 256;
            const float radius = 44f, rim = 5f;
            var px = new Color[n * n];
            Color[] m = motif.GetPixels();
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                float dx = Mathf.Max(Mathf.Abs(x + 0.5f - n * 0.5f) - (n * 0.5f - radius), 0f);
                float dy = Mathf.Max(Mathf.Abs(y + 0.5f - n * 0.5f) - (n * 0.5f - radius), 0f);
                float d = Mathf.Sqrt(dx * dx + dy * dy) - radius; // < 0 inside
                float inside = Mathf.Clamp01(-d);
                if (inside <= 0f) { px[x + y * n] = Color.clear; continue; }
                Color c = Color.Lerp(bottom, top, v);
                float glow = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.55f)) / 0.55f);
                c = Color.Lerp(c, Color.Lerp(top, Color.white, 0.35f), glow * glow * 0.45f);
                if (u + v > 1.15f && u + v < 1.32f) c = Color.Lerp(c, Color.white, 0.06f);
                if (-d < rim) c = Color.Lerp(c, Color.Lerp(top, Color.white, 0.55f), 0.7f * (1f - -d / rim));
                int sx = Mathf.Clamp(x - 5, 0, n - 1), sy = Mathf.Clamp(y + 6, 0, n - 1);
                float shadow = m[sx + sy * n].a * 0.35f;
                c = Color.Lerp(c, new Color(0f, 0f, 0f), shadow);
                c = Over(c, m[x + y * n]);
                c.a = inside;
                px[x + y * n] = c;
            }

            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        // ================================================================== card art

        public const string IllustrationDir = SaucerKit.ArtRoot + "/Illustrations";
        public const string LegacyBackupDir = "Backups/SaucerCardArt_v1_20261129";

        /// <summary>Premium cartoon card artwork v2 (SaucerCardArtRenderer): 1024 master per saucer + a transparent
        /// illustration (also used as the saucer icon). The v1 art is copied once to LegacyBackupDir (outside Assets)
        /// for comparison / rollback, then a before/after sheet is written.</summary>
        private static Sprite[] RenderCardArt(SaucerCatalog catalog, List<string> report)
        {
            Directory.CreateDirectory(IllustrationDir);
            if (!Directory.Exists(LegacyBackupDir))
            {
                Directory.CreateDirectory(LegacyBackupDir);
                foreach (string f in Directory.GetFiles(CardArtDir, "*.png")) File.Copy(f, Path.Combine(LegacyBackupDir, Path.GetFileName(f)));
                report.Add("v1 card art backed up to " + LegacyBackupDir);
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var result = new Sprite[catalog.Count];
            var sheet = new List<Texture2D>();
            var compare = new List<Texture2D>();
            var cache = new Dictionary<Material, Material>();
            var notes = new List<string>();
            try
            {
                SaucerBuilder.Lights(scene); // pearl / energy / glass still read the scene's main light
                SaucerBuilder.Pose pose = SaucerBuilder.SpawnShowcase(scene);
                for (int i = 0; i < catalog.Count; i++)
                {
                    SaucerDefinition def = catalog.Saucers[i];
                    SaucerCardArtRenderer.Result art = SaucerCardArtRenderer.Render(scene, pose, def, i, cache);
                    if (!string.IsNullOrEmpty(art.Note)) notes.Add(def.Id + " " + art.Note);
                    result[i] = SaveSprite(art.Card, CardArtDir + "/CardArt_" + def.name + ".png", 1024, 512);
                    Sprite illustration = SaveSprite(art.Illustration, IllustrationDir + "/Ufo_" + def.name + ".png", 1024, 256);
                    def.EditorSetIcon(illustration);
                    EditorUtility.SetDirty(def);
                    string legacy = Path.Combine(LegacyBackupDir, "CardArt_" + def.name + ".png");
                    if (File.Exists(legacy))
                    {
                        var old = new Texture2D(2, 2);
                        old.LoadImage(File.ReadAllBytes(legacy));
                        compare.Add(old);
                        compare.Add(art.Card);
                    }

                    sheet.Add(art.Card);
                    UnityEngine.Object.DestroyImmediate(art.Illustration);
                }

                SaucerBuilder.Sheet(sheet, 5, 256, SaucerBuilder.ReviewDir + "/Saucer_CardArt_15.png", new Color(0.05f, 0.06f, 0.1f));
                if (compare.Count > 0) SaucerBuilder.Sheet(compare, 6, 200, SaucerBuilder.ReviewDir + "/Saucer_CardArt_BeforeAfter.png", new Color(0.05f, 0.06f, 0.1f));
            }
            finally
            {
                SaucerCardArtRenderer.DestroyCache(cache);
                foreach (Texture2D t in sheet) UnityEngine.Object.DestroyImmediate(t);
                for (int i = 0; i < compare.Count; i += 2) UnityEngine.Object.DestroyImmediate(compare[i]);
                EditorSceneManager.CloseScene(scene, true);
            }

            report.Add("15 cartoon card artworks v2 (1024 master, Android 512 ASTC) + 15 transparent illustrations; sheets Saucer_CardArt_15 / Saucer_CardArt_BeforeAfter" +
                (notes.Count > 0 ? "; " + string.Join(", ", notes) : string.Empty));
            return result;
        }

        public static string RenderAbilitySheet()
        {
            var tiles = new List<Texture2D>();
            for (int s = 0; s < 15; s++)
            for (int a = 0; a < 3; a++)
            {
                string path = AbilityIconDir + "/Icon_" + SaucerAbilityData.All[s][a].Id + ".png";
                var t = new Texture2D(2, 2);
                t.LoadImage(File.ReadAllBytes(path));
                tiles.Add(t);
            }

            SaucerBuilder.Sheet(tiles, 9, 128, SaucerBuilder.ReviewDir + "/Saucer_AbilityIcons_45.png", new Color(0.08f, 0.1f, 0.16f));
            foreach (Texture2D t in tiles) UnityEngine.Object.DestroyImmediate(t);
            return SaucerBuilder.ReviewDir + "/Saucer_AbilityIcons_45.png";
        }
    }

    public struct IconRecipe
    {
        public Color Top, Bottom;
        public Action<SaucerIconPainter> Paint;
    }
}
