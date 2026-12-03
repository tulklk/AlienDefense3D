using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AlienDefense.Meta;
using AlienDefense.Shop;
using AlienDefense.Towers;
using AlienDefense.UI.Shop;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AlienDefense.EditorTools.Shop
{
    /// <summary>AlienDefense/Setup/62. Apply Special Offer Panel (reference). Rebuilds the Special Offers tab after the
    /// user's reference (2026-11-30) with the user's banner (Art/Shop/SpecialOffer/1.png):
    /// - banner header: title, "i" info panel, offer-cycle countdown chip, free daily gift box (20 Gems, top right),
    ///   "Tap to change the Tower in the Special Offer" bubble + small green change button (spins in place) and the picked
    ///   tower's name (no hologram over the banner: user request 2026-11-30); gift box art = Art/Shop/SpecialOffer/2.png;
    /// - "Get all at a discount!" bar with the calculated value starburst and the price button;
    /// - a "Weekly Limit: 1" panel holding the three tier rows (calculated "% Value" ribbon, reward tiles, price).
    /// User decisions: % Value is CALCULATED (ShopValueTable, never typed in), the countdown is the REAL offer cycle,
    /// gift = 20 Gems once per local day, tiers add 1 / 2 / 3 Tower Wrenches, the tower card follows the pick.
    /// Also writes the value table + catalog fields and the tower-card icons. Idempotent; refuses in Play mode.
    /// Run after 60 and 59 (menu 55 runs it last).</summary>
    public static class ShopSpecialOfferBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string DataDir = "Assets/_Game/Data/Shop";
        private const string PrefabDir = "Assets/_Game/Prefabs/UI/Shop";
        private const string GenDir = "Assets/_Game/Art/UI/ShopV2/Card";
        private const string KitDir = "Assets/_Game/Art/UI/Kit/";
        private const string BannerPath = "Assets/_Game/Art/Shop/SpecialOffer/1.png";
        public const string ValueTablePath = DataDir + "/ShopValueTable.asset";

        private const float Width = 1008f;
        private static readonly Color PanelNavy = new Color(0.13f, 0.2f, 0.52f);
        private static readonly Color RowNavy = new Color(0.07f, 0.12f, 0.36f);
        private static readonly Color HeaderBlue = new Color(0.22f, 0.4f, 0.86f);
        private static readonly Color Gold = new Color(1f, 0.84f, 0.29f);

        [MenuItem("AlienDefense/Setup/62. Apply Special Offer Panel (reference)")]
        private static void Menu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[SpecialOffer] exit Play mode first"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(Apply());
        }

        public static string Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "ABORT: exit Play mode first";
            var report = new List<string> { "[SpecialOffer]" };
            Directory.CreateDirectory(GenDir);

            var catalog = AssetDatabase.LoadAssetAtPath<ShopCatalog>(DataDir + "/ShopCatalog.asset");
            report.Add("  " + WriteValueTable(catalog));
            report.Add("  " + AddTowerCardIcons(catalog));

            var sprites = new Sprites
            {
                Gift = ImportGift(),
                Swap = Gen("T_SO_Swap", 256, 256, SwapPixel),
                Clock = Gen("T_SO_Clock", 128, 128, ClockPixel),
                Bubble = Gen("T_SO_Bubble", 512, 128, BubblePixel),
                RoundTop = Gen("T_SO_RoundTop", 128, 64, (u, v) => Rounded(u, v, true), new Vector4(36f, 0f, 36f, 36f)),
                RoundBottom = Gen("T_SO_RoundBottom", 128, 64, (u, v) => Rounded(u, v, false), new Vector4(36f, 36f, 36f, 0f)),
                Burst = AssetDatabase.LoadAssetAtPath<Sprite>(GenDir + "/T_Crystal_Starburst.png"),
                Shade = AssetDatabase.LoadAssetAtPath<Sprite>(GenDir + "/T_Card_TopShade.png"),
                Banner = AssetDatabase.LoadAssetAtPath<Sprite>(BannerPath),
                Capsule = Kit("Kit_Capsule"), BlueButton = Kit("Kit_Button_Blue"), Close = Kit("Kit_Close"),
                Glow = Kit("Kit_GlowGold"), Ribbon = Kit("Kit_Ribbon"), Badge = Kit("Kit_Badge"), Inset = Kit("Kit_PanelInsetDark"),
            };

            GameObject partsRoot = PrefabUtility.LoadPrefabContents(PrefabDir + "/ShopHorizontalPackCard.prefab");
            try
            {
                var parts = new Parts
                {
                    Background = partsRoot.transform.Find("Background"), Title = partsRoot.transform.Find("Title"),
                    Rewards = partsRoot.transform.Find("Rewards"), Buy = partsRoot.transform.Find("BuyButton"),
                };
                sprites.Panel = parts.Background.GetComponent<Image>().sprite;
                string limit = catalog.OfferCycleHours >= 168 ? "Weekly Limit: 1" : catalog.OfferCycleHours >= 24 ? "Daily Limit: 1" : "Limit: 1";

                ShopPackCardView tier = BuildTier(parts, sprites);
                ShopPackCardView bundle = BuildBundle(parts, sprites, limit);
                report.Add("  prefabs: ShopSpecialTierCard (value ribbon, 4 tiles, price), ShopSpecialBundleCard (starburst, panel top '" + limit + "')");

                if (EditorSceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                ShopScreenView view = Object.FindObjectsByType<ShopScreenView>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .OrderByDescending(v => v.CategoryButtons != null ? v.CategoryButtons.Count(x => x != null) : 0).FirstOrDefault();
                if (view == null) return "ABORT: MainMenu Shop not found";
                var vso = new SerializedObject(view);
                vso.FindProperty("_specialTierCardPrefab").objectReferenceValue = tier;
                vso.FindProperty("_specialBundleCardPrefab").objectReferenceValue = bundle;
                vso.ApplyModifiedPropertiesWithoutUndo();
                report.Add("  " + BuildHeader(view, parts, sprites));
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(partsRoot);
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            return string.Join("\n", report);
        }

        // ================================================================== data

        /// <summary>Gem-equivalents behind "% Value". Sources are stated per row; the PROPOSED rows have no in-game Gem
        /// price yet and are the numbers to review with the user.</summary>
        private static string WriteValueTable(ShopCatalog catalog)
        {
            var table = AssetDatabase.LoadAssetAtPath<ShopValueTable>(ValueTablePath);
            if (table == null)
            {
                table = ScriptableObject.CreateInstance<ShopValueTable>();
                AssetDatabase.CreateAsset(table, ValueTablePath);
            }

            var rates = new (string id, float gems, string source)[]
            {
                ("card_*", 3f, "PROPOSED 2026-11-30 - no in-game Gem price for tower / Base cards yet"),
                ("key_equipment", 30f, "PROPOSED 2026-11-30 - no in-game Gem price yet"),
                ("key_artifact_epic", 60f, "PROPOSED 2026-11-30 - 2x the Equipment key (Epic chest)"),
                ("tower_wrench", 40f, "PROPOSED 2026-11-30 - no in-game Gem price yet"),
                ("speedup_5m", 5f, "Base 'Finish now' price: 1 Gem per minute (BaseBuildingCatalog)"),
                ("speedup_1m", 1f, "Base 'Finish now' price: 1 Gem per minute (BaseBuildingCatalog)"),
            };

            var so = new SerializedObject(table);
            so.FindProperty("_gemsPerCoin").floatValue = 0.07f; // ShopExchangeTable: 70 Gems = 1,000 coins
            SerializedProperty list = so.FindProperty("_itemRates");
            list.arraySize = rates.Length;
            for (int i = 0; i < rates.Length; i++)
            {
                SerializedProperty e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("ItemId").stringValue = rates[i].id;
                e.FindPropertyRelative("GemsPerUnit").floatValue = rates[i].gems;
                e.FindPropertyRelative("Source").stringValue = rates[i].source;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(table);

            var cso = new SerializedObject(catalog);
            cso.FindProperty("_valueTable").objectReferenceValue = table;
            cso.FindProperty("_specialGiftGems").intValue = 20; // user decision 2026-11-30
            cso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(catalog);
            return "value table " + ValueTablePath + " (" + rates.Length + " item rates, coins 0.07) + gift 20 Gems/day";
        }

        /// <summary>Every tower card gets a catalog icon + name, so a picked tower's tile and popup show its own card.</summary>
        private static string AddTowerCardIcons(ShopCatalog catalog)
        {
            var items = AssetDatabase.LoadAssetAtPath<MetaItemCatalog>("Assets/_Game/Data/Meta/MetaItemCatalog.asset");
            var cso = new SerializedObject(catalog);
            SerializedProperty icons = cso.FindProperty("_itemIcons");
            int added = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:TowerDefinition", new[] { "Assets/_Game/Data/Towers" }))
            {
                var tower = AssetDatabase.LoadAssetAtPath<TowerDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                string id = tower != null ? tower.UpgradeCardItemId : null;
                if (string.IsNullOrEmpty(id)) continue;
                bool listed = false;
                for (int i = 0; i < icons.arraySize; i++) listed |= icons.GetArrayElementAtIndex(i).FindPropertyRelative("ItemId").stringValue == id;
                if (listed) continue;
                Sprite icon = items != null && items.TryGet(id, out MetaItemDefinition def) && def.Icon != null ? def.Icon : tower.StatsIcon;
                string name = items != null && items.TryGet(id, out MetaItemDefinition d2) ? d2.DisplayName : tower.DisplayName + " Card";
                icons.InsertArrayElementAtIndex(icons.arraySize);
                SerializedProperty e = icons.GetArrayElementAtIndex(icons.arraySize - 1);
                e.FindPropertyRelative("ItemId").stringValue = id;
                e.FindPropertyRelative("Icon").objectReferenceValue = icon;
                e.FindPropertyRelative("Name").stringValue = name;
                added++;
            }

            cso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(catalog);
            return "tower card icons: " + added + " added to ShopCatalog";
        }

        // ================================================================== prefabs

        private sealed class Parts
        {
            public Transform Background, Title, Rewards, Buy;
        }

        private sealed class Sprites
        {
            public Sprite RoundTop, RoundBottom, Gift, Swap, Clock, Bubble, Burst, Shade, Banner, Capsule, BlueButton, Close, Glow, Ribbon, Badge, Inset, Panel;
        }

        /// <summary>One row of the panel: navy panel slice, inner rounded box, value ribbon, tiles, price button.</summary>
        private static ShopPackCardView BuildTier(Parts parts, Sprites s)
        {
            const float h = 250f;
            GameObject root = NewCard("ShopSpecialTierCard", h);
            try
            {
                var rt = (RectTransform)root.transform;
                Image slice = Img(rt, "PanelSlice", null, PanelNavy, false);
                Stretch(slice.rectTransform, 0f, 0f, 0f, 0f);
                Image box = Img(rt, "RowBox", s.Panel, RowNavy, true);
                Place(box.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -26f), new Vector2(Width - 44f, 202f));

                Transform rewards = Copy(parts.Rewards, rt);
                Place(rewards, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(46f, -74f), new Vector2(600f, 130f));
                if (rewards.GetComponent<HorizontalLayoutGroup>() is HorizontalLayoutGroup hl)
                {
                    hl.spacing = 14f;
                    hl.childAlignment = TextAnchor.UpperLeft;
                }

                Transform buy = Copy(parts.Buy, rt);
                Place(buy, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-44f, -82f), new Vector2(300f, 108f));

                // calculated value ribbon on the box's top-left corner
                Image ribbon = Img(rt, "ValueRibbon", s.Panel, new Color(0.66f, 0.34f, 0.98f), true);
                Place(ribbon.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -6f), new Vector2(250f, 54f));
                Transform value = Copy(parts.Title, (RectTransform)ribbon.transform);
                value.name = "Value";
                Stretch((RectTransform)value, 10f, 2f, 10f, 2f);
                Font(value, 30f, Gold, TextAlignmentOptions.Center);

                var card = Wire(root, null, null, rewards, buy);
                var so = new SerializedObject(card);
                so.FindProperty("_valueRoot").objectReferenceValue = ribbon.gameObject;
                so.FindProperty("_valueText").objectReferenceValue = value.GetComponent<TMP_Text>();
                so.FindProperty("_valueFormat").stringValue = "{0}% Value";
                so.ApplyModifiedPropertiesWithoutUndo();
                return Save(root, "ShopSpecialTierCard");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>"Get all at a discount!" bar (starburst value, real saving line, price) + the panel's top with the
        /// purchase-limit header. The panel top reaches below the card so the tier slices join it seamlessly.</summary>
        private static ShopPackCardView BuildBundle(Parts parts, Sprites s, string limitText)
        {
            const float h = 290f;
            GameObject root = NewCard("ShopSpecialBundleCard", h);
            try
            {
                var rt = (RectTransform)root.transform;
                Image panelTop = Img(rt, "PanelTop", s.RoundTop, PanelNavy, true);
                Place(panelTop.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -186f), new Vector2(Width, 150f));
                Image limitBar = Img(rt, "LimitHeader", s.Panel, HeaderBlue, true);
                Place(limitBar.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -186f), new Vector2(Width, 84f));
                Transform limit = Copy(parts.Title, (RectTransform)limitBar.transform);
                limit.name = "Limit";
                Stretch((RectTransform)limit, 20f, 6f, 20f, 6f);
                Font(limit, 38f, Color.white, TextAlignmentOptions.Center);
                limit.GetComponent<TMP_Text>().text = limitText;

                Image bar = Img(rt, "Bar", s.Panel, new Color(0.6f, 0.22f, 0.86f), true);
                Place(bar.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(Width, 160f));

                Transform title = Copy(parts.Title, rt);
                Place(title, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(214f, -30f), new Vector2(440f, 66f));
                Font(title, 42f, Color.white, TextAlignmentOptions.Left);
                Transform subtitle = Copy(parts.Title, rt);
                subtitle.name = "Subtitle";
                Place(subtitle, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(216f, -98f), new Vector2(440f, 50f));
                Font(subtitle, 27f, new Color(1f, 0.88f, 0.55f), TextAlignmentOptions.Left);

                Transform buy = Copy(parts.Buy, rt);
                Place(buy, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -36f), new Vector2(300f, 108f));

                Image burst = Img(rt, "ValueBurst", s.Burst, new Color(1f, 0.86f, 0.3f), false);
                Place(burst.transform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(104f, -90f), new Vector2(196f, 196f));
                burst.transform.localEulerAngles = new Vector3(0f, 0f, 8f);
                Transform value = Copy(parts.Title, (RectTransform)burst.transform);
                value.name = "Value";
                Stretch((RectTransform)value, 18f, 18f, 18f, 18f);
                Font(value, 46f, Color.white, TextAlignmentOptions.Center);
                value.localEulerAngles = new Vector3(0f, 0f, -8f);

                var card = Wire(root, title, subtitle, null, buy);
                var so = new SerializedObject(card);
                so.FindProperty("_valueRoot").objectReferenceValue = burst.gameObject;
                so.FindProperty("_valueText").objectReferenceValue = value.GetComponent<TMP_Text>();
                so.FindProperty("_valueFormat").stringValue = "{0}%";
                so.ApplyModifiedPropertiesWithoutUndo();
                return Save(root, "ShopSpecialBundleCard");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static GameObject NewCard(string name, float h)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(LayoutElement));
            var rt = (RectTransform)root.transform;
            rt.sizeDelta = new Vector2(Width, h);
            var le = root.GetComponent<LayoutElement>();
            le.preferredWidth = Width;
            le.preferredHeight = le.minHeight = h;
            return root;
        }

        private static ShopPackCardView Wire(GameObject root, Transform title, Transform subtitle, Transform rewards, Transform buy)
        {
            var card = root.AddComponent<ShopPackCardView>();
            var so = new SerializedObject(card);
            so.FindProperty("_title").objectReferenceValue = title != null ? title.GetComponent<TMP_Text>() : null;
            so.FindProperty("_subtitle").objectReferenceValue = subtitle != null ? subtitle.GetComponent<TMP_Text>() : null;
            if (rewards != null)
            {
                so.FindProperty("_rewardRow").objectReferenceValue = rewards;
                so.FindProperty("_rewardTemplate").objectReferenceValue = rewards.GetComponentInChildren<ShopRewardIconView>(true);
            }

            so.FindProperty("_gemsInRow").boolValue = true;
            so.FindProperty("_hideDurationRewards").boolValue = true;
            so.FindProperty("_buyButton").objectReferenceValue = buy.GetComponent<Button>();
            so.FindProperty("_buyImage").objectReferenceValue = buy.GetComponent<Image>();
            so.FindProperty("_buyLabel").objectReferenceValue = buy.GetComponentInChildren<TMP_Text>(true);
            so.FindProperty("_limitText").objectReferenceValue = null; // the panel header states the limit
            so.ApplyModifiedPropertiesWithoutUndo();
            return card;
        }

        private static ShopPackCardView Save(GameObject root, string name)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + "/" + name + ".prefab");
            return prefab.GetComponent<ShopPackCardView>();
        }

        // ================================================================== banner header

        private static string BuildHeader(ShopScreenView view, Parts parts, Sprites s)
        {
            int index = (int)ShopCategory.SpecialOffers;
            RectTransform root = index < view.CategoryRoots.Length ? view.CategoryRoots[index] : null;
            if (root == null) return "ABORT header: Category_SpecialOffers missing (run menu 59 first)";
            for (int i = root.childCount - 1; i >= 0; i--) Object.DestroyImmediate(root.GetChild(i).gameObject);
            if (root.GetComponent<VerticalLayoutGroup>() is VerticalLayoutGroup vl)
            {
                vl.spacing = 0f; // the panel slices join edge to edge; gaps live inside the cards
            }

            const float artW = 980f, artH = 551f, headH = 600f; // banner 1672 x 941
            GameObject head = NewCard("SpecialOfferHeader", headH);
            var hr = (RectTransform)head.transform;
            hr.SetParent(root, false);

            Image frame = Img(hr, "Frame", s.Panel, new Color(0.24f, 0.4f, 0.92f), true);
            Place(frame.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(Width, artH + 28f));
            Image mask = Img(hr, "BannerMask", s.Panel, Color.white, true);
            Place(mask.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(artW, artH));
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var mr = mask.rectTransform;
            Image art = Img(mr, "BannerArt", s.Banner, Color.white, false);
            Stretch(art.rectTransform, 0f, 0f, 0f, 0f);
            if (s.Shade != null)
            {
                Image shade = Img(mr, "TopShade", s.Shade, new Color(0.04f, 0.06f, 0.2f, 0.75f), false);
                Place(shade.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(artW, 210f));
            }


            // title + info + countdown
            Transform title = Copy(parts.Title, hr);
            title.name = "Title";
            Place(title, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(44f, -30f), new Vector2(700f, 76f));
            Font(title, 60f, Color.white, TextAlignmentOptions.Left);
            title.GetComponent<TMP_Text>().text = "Base Special Pack";

            Button info = ButtonImg(hr, "InfoButton", s.BlueButton, Color.white, new Vector2(46f, -112f), new Vector2(70f, 70f));
            Transform infoGlyph = Copy(parts.Title, (RectTransform)info.transform);
            infoGlyph.name = "Glyph";
            Stretch((RectTransform)infoGlyph, 0f, 4f, 0f, 0f);
            Font(infoGlyph, 46f, Color.white, TextAlignmentOptions.Center);
            infoGlyph.GetComponent<TMP_Text>().text = "i";

            Image chip = Img(hr, "TimerChip", s.Capsule, new Color(0.03f, 0.06f, 0.18f, 0.82f), true);
            Place(chip.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(128f, -114f), new Vector2(290f, 66f));
            Image clock = Img(chip.rectTransform, "Clock", s.Clock, Color.white, false);
            Place(clock.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(44f, 44f));
            Transform timer = Copy(parts.Title, chip.rectTransform);
            timer.name = "Time";
            Place(timer, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(64f, 0f), new Vector2(214f, 56f));
            Font(timer, 34f, Color.white, TextAlignmentOptions.Left);

            // free daily gift box (top right)
            Button gift = ButtonImg(hr, "GiftButton", null, new Color(1f, 1f, 1f, 0f), new Vector2(Width - 196f, -22f), new Vector2(170f, 170f));
            Image giftGlow = Img((RectTransform)gift.transform, "Glow", s.Glow, new Color(1f, 0.85f, 0.4f, 0.8f), false);
            Place(giftGlow.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(230f, 230f));
            Image giftIcon = Img((RectTransform)gift.transform, "Box", s.Gift, Color.white, false);
            giftIcon.preserveAspect = true;
            Place(giftIcon.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150f, 150f));
            Image giftBadge = Img((RectTransform)gift.transform, "Badge", s.Badge, new Color(0.95f, 0.18f, 0.2f), false);
            Place(giftBadge.transform, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-14f, -14f), new Vector2(52f, 52f));
            Transform bang = Copy(parts.Title, giftBadge.rectTransform);
            bang.name = "Mark";
            Stretch((RectTransform)bang, 0f, 2f, 0f, 0f);
            Font(bang, 36f, Color.white, TextAlignmentOptions.Center);
            bang.GetComponent<TMP_Text>().text = "!";
            Image giftChip = Img(hr, "GiftLabelChip", s.Capsule, new Color(0.03f, 0.06f, 0.18f, 0.82f), true);
            Place(giftChip.transform, new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(-111f, -186f), new Vector2(190f, 48f));
            Transform giftLabel = Copy(parts.Title, giftChip.rectTransform);
            giftLabel.name = "Label";
            Stretch((RectTransform)giftLabel, 8f, 2f, 8f, 2f);
            Font(giftLabel, 28f, Gold, TextAlignmentOptions.Center);

            // "Tap to change the Tower" bubble + green change button + the picked tower's name
            float bottom = -(14f + artH);
            Image bubble = Img(hr, "Bubble", s.Bubble, Color.white, false);
            Place(bubble.transform, new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(30f, bottom + 34f), new Vector2(432f, 108f));
            Transform bubbleText = Copy(parts.Title, bubble.rectTransform);
            bubbleText.name = "Text";
            Stretch((RectTransform)bubbleText, 22f, 10f, 64f, 10f);
            Font(bubbleText, 26f, new Color(0.08f, 0.12f, 0.3f), TextAlignmentOptions.Center);
            var bt = bubbleText.GetComponent<TMP_Text>();
            bt.text = "Tap to change the Tower\nin the Special Offer";
            bt.fontSharedMaterial = bt.font != null ? bt.font.material : bt.fontSharedMaterial; // no outline on the white bubble

            // small round button, pivot in its centre so the spin stays in place
            Button change = ButtonImg(hr, "ChangeButton", s.Swap, Color.white, Vector2.zero, new Vector2(88f, 88f));
            var changeIcon = (RectTransform)change.transform;
            Place(changeIcon, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(514f, bottom + 86f), new Vector2(88f, 88f));
            Image nameChip = Img(hr, "TowerNameChip", s.Capsule, new Color(0.03f, 0.06f, 0.18f, 0.82f), true);
            Place(nameChip.transform, new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(600f, bottom + 34f), new Vector2(300f, 56f));
            Transform towerName = Copy(parts.Title, nameChip.rectTransform);
            towerName.name = "Name";
            Stretch((RectTransform)towerName, 10f, 2f, 10f, 2f);
            Font(towerName, 30f, new Color(0.55f, 1f, 0.95f), TextAlignmentOptions.Center);

            // info overlay (covers the banner; tap X to close)
            Image infoPanel = Img(hr, "InfoPanel", s.Panel, new Color(0.05f, 0.08f, 0.24f, 1f), true);
            infoPanel.raycastTarget = true;
            Place(infoPanel.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(artW, artH));
            Transform infoText = Copy(parts.Title, infoPanel.rectTransform);
            infoText.name = "Text";
            Stretch((RectTransform)infoText, 44f, 30f, 90f, 34f);
            Font(infoText, 31f, Color.white, TextAlignmentOptions.TopLeft);
            infoText.GetComponent<TMP_Text>().enableWordWrapping = true;
            Button close = ButtonImg(infoPanel.rectTransform, "Close", s.Close, Color.white, new Vector2(artW - 92f, -16f), new Vector2(76f, 76f));
            infoPanel.gameObject.SetActive(false);

            // the offer panel's rounded bottom edge (moved below the runtime tier cards)
            var footer = new GameObject("OfferPanelFooter", typeof(RectTransform), typeof(LayoutElement));
            var fr = (RectTransform)footer.transform;
            fr.SetParent(root, false);
            fr.sizeDelta = new Vector2(Width, 30f);
            var fle = footer.GetComponent<LayoutElement>();
            fle.preferredWidth = Width;
            fle.preferredHeight = fle.minHeight = 30f;
            Image foot = Img(fr, "Edge", s.RoundBottom, PanelNavy, true);
            Place(foot.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 2f), new Vector2(Width, 40f));

            var headerView = head.AddComponent<ShopSpecialOfferHeaderView>();
            var so = new SerializedObject(headerView);
            so.FindProperty("_timerText").objectReferenceValue = timer.GetComponent<TMP_Text>();
            so.FindProperty("_infoButton").objectReferenceValue = info;
            so.FindProperty("_infoPanel").objectReferenceValue = infoPanel.gameObject;
            so.FindProperty("_infoCloseButton").objectReferenceValue = close;
            so.FindProperty("_infoText").objectReferenceValue = infoText.GetComponent<TMP_Text>();
            so.FindProperty("_giftButton").objectReferenceValue = gift;
            so.FindProperty("_giftIcon").objectReferenceValue = giftIcon.rectTransform;
            so.FindProperty("_giftBadge").objectReferenceValue = giftBadge.gameObject;
            so.FindProperty("_giftLabel").objectReferenceValue = giftLabel.GetComponent<TMP_Text>();
            so.FindProperty("_changeButton").objectReferenceValue = change;
            so.FindProperty("_changeIcon").objectReferenceValue = changeIcon;
            so.FindProperty("_hologram").objectReferenceValue = null;
            so.FindProperty("_hologramIcon").objectReferenceValue = null;
            so.FindProperty("_towerName").objectReferenceValue = towerName.GetComponent<TMP_Text>();
            so.FindProperty("_panelFooter").objectReferenceValue = fr;
            so.ApplyModifiedPropertiesWithoutUndo();

            return "header: banner + countdown chip + i panel + gift box + change-tower bubble + 88 px spin button + tower name; footer; root spacing 0";
        }

        // ================================================================== generated sprites

        private static Sprite Kit(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(KitDir + name + ".png");

        /// <summary>The user's gift box (Art/Shop/SpecialOffer/2.png); only its import settings change (256 px ASTC on
        /// Android). Falls back to the procedural box if the file is missing.</summary>
        private static Sprite ImportGift()
        {
            const string path = "Assets/_Game/Art/Shop/SpecialOffer/2.png";
            if (!(AssetImporter.GetAtPath(path) is TextureImporter imp)) return Gen("T_SO_Gift", 256, 256, GiftPixel);
            bool dirty = imp.textureType != TextureImporterType.Sprite || imp.spriteImportMode != SpriteImportMode.Single || imp.mipmapEnabled;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");
            if (!android.overridden || android.maxTextureSize != 256 || android.format != TextureImporterFormat.ASTC_6x6)
            {
                android.overridden = true;
                android.maxTextureSize = 256;
                android.format = TextureImporterFormat.ASTC_6x6;
                imp.SetPlatformTextureSettings(android);
                dirty = true;
            }

            if (imp.maxTextureSize > 512)
            {
                imp.maxTextureSize = 512;
                dirty = true;
            }

            if (dirty) imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>White rounded-corner half-panel (top or bottom corners only), flat, for the offer panel edges.</summary>
        private static Color Rounded(float u, float v, bool top)
        {
            // 128 x 64: u in -2..2, v in -1..1; corner radius 1.1 units (~36 px)
            const float rad = 1.1f;
            float cy = top ? 1f - rad : -1f + rad;
            bool inCornerBand = top ? v > cy : v < cy;
            if (!inCornerBand || Mathf.Abs(u) < 2f - rad) return Color.white;
            float dx = Mathf.Abs(u) - (2f - rad), dy = v - cy;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            return new Color(1f, 1f, 1f, Mathf.Clamp01((rad - d) * 24f));
        }

        /// <summary>Red gift box, gold ribbon cross and bow, dark outline.</summary>
        private static Color GiftPixel(float u, float v)
        {
            Color outline = new Color(0.22f, 0.05f, 0.08f, 1f);
            bool InBody(float x, float y, float e) => Mathf.Abs(x) < 0.62f + e && y > -0.86f - e && y < 0.02f + e;
            bool InLid(float x, float y, float e) => Mathf.Abs(x) < 0.74f + e && y > 0.0f - e && y < 0.26f + e;
            bool InLoop(float x, float y, float e)
            {
                float l = new Vector2((x + 0.24f) / 1.25f, y - 0.46f).magnitude, r = new Vector2((x - 0.24f) / 1.25f, y - 0.46f).magnitude;
                return (l < 0.2f + e && l > 0.06f - e) || (r < 0.2f + e && r > 0.06f - e);
            }

            bool knot = new Vector2(u, v - 0.32f).magnitude < 0.1f;
            bool ribbonV = Mathf.Abs(u) < 0.12f && v < 0.3f && v > -0.86f;
            bool ribbonH = Mathf.Abs(v + 0.42f) < 0.1f && Mathf.Abs(u) < 0.62f;
            if (knot) return Color.Lerp(new Color(1f, 0.78f, 0.2f), Color.white, 0.25f);
            if (InLoop(u, v, 0f)) return Color.Lerp(new Color(0.95f, 0.62f, 0.1f), new Color(1f, 0.86f, 0.3f), (v - 0.3f) * 3f);
            if ((ribbonV || ribbonH) && (InBody(u, v, 0f) || InLid(u, v, 0f)))
                return Color.Lerp(new Color(0.95f, 0.66f, 0.12f), new Color(1f, 0.9f, 0.4f), (v + 1f) * 0.5f);
            if (InLid(u, v, 0f)) return Color.Lerp(new Color(0.86f, 0.12f, 0.2f), new Color(1f, 0.42f, 0.45f), (v - 0f) * 3f);
            if (InBody(u, v, 0f))
            {
                Color body = Color.Lerp(new Color(0.62f, 0.06f, 0.14f), new Color(0.92f, 0.18f, 0.24f), (v + 0.86f) / 0.9f);
                return Mathf.Abs(u) > 0.5f ? body * 0.85f + new Color(0f, 0f, 0f, 0.15f) : body;
            }

            if (InBody(u, v, 0.05f) || InLid(u, v, 0.05f) || InLoop(u, v, 0.05f)) return outline;
            return new Color(0f, 0f, 0f, 0f);
        }

        /// <summary>Green disc with two white circular arrows (the "change" button).</summary>
        private static Color SwapPixel(float u, float v)
        {
            float r = Mathf.Sqrt(u * u + v * v);
            if (r > 0.97f) return new Color(0f, 0f, 0f, 0f);
            if (r > 0.88f) return new Color(0.04f, 0.25f, 0.08f, 1f);
            Color disc = Color.Lerp(new Color(0.12f, 0.62f, 0.18f), new Color(0.45f, 0.92f, 0.36f), (v + 1f) * 0.5f);
            if (r > 0.8f) disc = Color.Lerp(disc, Color.white, 0.25f);
            float a = Mathf.Atan2(v, u) * Mathf.Rad2Deg; // -180..180
            bool ring = r > 0.4f && r < 0.56f;
            bool arcA = a > 20f && a < 150f, arcB = a > -160f && a < -30f;
            if (ring && (arcA || arcB)) return Color.white;
            // arrowheads at the end of each arc (150 deg and -30 deg), pointing along the turn
            if (Head(u, v, 150f) || Head(u, v, -30f)) return Color.white;
            return disc;
        }

        private static bool Head(float u, float v, float deg)
        {
            float rad = deg * Mathf.Deg2Rad;
            Vector2 c = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * 0.48f;
            Vector2 tangent = new Vector2(-Mathf.Sin(rad), Mathf.Cos(rad)); // counter-clockwise
            Vector2 p = new Vector2(u, v) - c;
            float along = Vector2.Dot(p, tangent), across = Vector2.Dot(p, new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)));
            return along > -0.02f && along < 0.2f && Mathf.Abs(across) < 0.2f - along;
        }

        /// <summary>White clock: ring, face, two hands.</summary>
        private static Color ClockPixel(float u, float v)
        {
            float r = Mathf.Sqrt(u * u + v * v);
            if (r > 0.92f) return new Color(0f, 0f, 0f, 0f);
            if (r > 0.74f) return Color.white;
            bool hourHand = Mathf.Abs(u) < 0.07f && v > -0.05f && v < 0.46f;
            bool minuteHand = Mathf.Abs(v) < 0.07f && u > -0.05f && u < 0.56f;
            if (hourHand || minuteHand || r < 0.1f) return Color.white;
            return new Color(0.2f, 0.5f, 0.95f, 0.85f);
        }

        /// <summary>White speech bubble (512 x 128: u in -4..4, v in -1..1) with a dark outline and a tail on the right
        /// pointing at the change button.</summary>
        private static Color BubblePixel(float u, float v)
        {
            bool Body(float x, float y, float e)
            {
                float hx = 3.55f + e, hy = 0.84f + e, rad = 0.5f;
                float qx = Mathf.Abs(x + 0.35f) - (hx - rad), qy = Mathf.Abs(y) - (hy - rad);
                return new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) < rad;
            }

            bool Tail(float x, float y, float e) => x > 3.0f - e && x < 3.92f + e && Mathf.Abs(y + 0.05f) < (3.92f - x) * 0.42f + e;
            if (Body(u, v, 0f) || Tail(u, v, 0f)) return Color.white;
            if (Body(u, v, 0.07f) || Tail(u, v, 0.07f)) return new Color(0.08f, 0.12f, 0.3f, 1f);
            return new Color(0f, 0f, 0f, 0f);
        }

        /// <summary>Rasterises a shape function (v in -1..1, u scaled by the same unit: -w/h..w/h) with 3x3
        /// supersampling into a sprite (ASTC 6x6 on Android, 256 px max).</summary>
        private static Sprite Gen(string name, int w, int h, Func<float, float, Color> shape, Vector4 border = default)
        {
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color acc = new Color(0f, 0f, 0f, 0f);
                for (int sy = 0; sy < 3; sy++)
                for (int sx = 0; sx < 3; sx++)
                {
                    float u = (x + (sx + 0.5f) / 3f - w * 0.5f) / (h * 0.5f), v = (y + (sy + 0.5f) / 3f - h * 0.5f) / (h * 0.5f);
                    Color c = shape(u, v);
                    acc += new Color(c.r * c.a, c.g * c.a, c.b * c.a, c.a) / 9f;
                }

                px[x + y * w] = acc.a > 0f ? new Color(acc.r / acc.a, acc.g / acc.a, acc.b / acc.a, acc.a) : acc;
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.Apply();
            string path = GenDir + "/" + name + ".png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = 256;
            imp.npotScale = TextureImporterNPOTScale.None;
            imp.spriteBorder = border;
            android.format = TextureImporterFormat.ASTC_6x6;
            imp.SetPlatformTextureSettings(android);
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // ================================================================== ui helpers

        private static Button ButtonImg(RectTransform parent, string name, Sprite sprite, Color color, Vector2 topLeft, Vector2 size)
        {
            Image img = Img(parent, name, sprite, color, true);
            img.raycastTarget = true;
            Place(img.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), topLeft, size);
            var button = img.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            return button;
        }

        private static Transform Copy(Transform source, RectTransform parent)
        {
            GameObject go = Object.Instantiate(source.gameObject, parent, false);
            go.name = source.name;
            return go.transform;
        }

        private static void Place(Transform t, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            if (!(t is RectTransform rt)) return;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static void Stretch(RectTransform rt, float l, float b, float r, float t)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b);
            rt.offsetMax = new Vector2(-r, -t);
        }

        private static void Font(Transform t, float size, Color color, TextAlignmentOptions align)
        {
            if (!(t.GetComponent<TMP_Text>() is TMP_Text text)) return;
            text.fontSize = size;
            text.enableAutoSizing = false;
            text.color = color;
            text.alignment = align;
            text.raycastTarget = false;
            text.text = string.Empty;
        }

        private static Image Img(RectTransform parent, string name, Sprite sprite, Color color, bool sliced)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.type = sliced && sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            img.raycastTarget = false;
            return img;
        }
    }
}
