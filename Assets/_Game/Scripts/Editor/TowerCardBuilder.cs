using System;
using System.IO;
using AlienDefense.Towers;
using AlienDefense.UI.Defense;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AlienDefense.EditorTools
{
    /// <summary>Tower Collection card redesign ("Alien Tech Display Case"). Re-runnable:
    /// paints the card art (TowerCardSpritePainter), creates / fills TowerCardVisualConfig, gives the real towers a
    /// rarity + element when they still have the defaults, fills the new fields of the announced cards in
    /// DefenseMetaConfig when empty, (re)builds Prefabs/UI/Defense/TowerCard.prefab and the HOW TO UNLOCK tooltip,
    /// and wires everything into MainMenu (grid template, responsive grid, presenter references). Existing values the
    /// user edited (config colours, rarities, card texts) are never overwritten.</summary>
    public static class TowerCardBuilder
    {
        public const string PrefabPath = "Assets/_Game/Prefabs/UI/Defense/TowerCard.prefab";
        public const string ConfigPath = "Assets/_Game/Data/UI/TowerCardVisualConfig.asset";
        private const string MainMenuPath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string FontPath = "Assets/_Game/Font/Fredoka-Bold SDF.asset";
        private const string SubtitleMaterial = "Assets/_Game/Font/Materials/Fredoka_Subtitle.mat";
        private const string TitleMaterial = "Assets/_Game/Font/Materials/Fredoka_Title.mat";
        private const string HudMaterial = "Assets/_Game/Font/Materials/Fredoka_HUD.mat";
        private const string Art = "Assets/_Game/Art/Sprite/";

        private static readonly Vector2 Design = TowerCardView.DesignSize;

        [MenuItem("AlienDefense/Setup/36. Build Tower Cards")]
        public static void Run()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[TowerCardBuilder] Exit Play mode first.");
                return;
            }

            string report = "[TowerCardBuilder]\n";
            TowerCardSpritePainter.PaintAll();
            TowerCardVisualConfig config = EnsureConfig();
            report += "Config: " + ConfigPath + "\n";
            report += "Towers: " + AssignTowerLooks() + "\n";
            report += "Announced cards: " + UpgradeAnnouncedCards(config) + "\n";
            TowerCardView prefab = BuildPrefab(config);
            report += "Prefab: " + PrefabPath + "\n";
            report += "MainMenu: " + WireMainMenu(prefab, config) + "\n";
            AssetDatabase.SaveAssets();
            Debug.Log(report);
        }

        // ------------------------------------------------------------------ data

        private static TowerCardVisualConfig EnsureConfig()
        {
            EnsureFolder(Path.GetDirectoryName(ConfigPath).Replace('\\', '/'));
            var config = AssetDatabase.LoadAssetAtPath<TowerCardVisualConfig>(ConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<TowerCardVisualConfig>();
                AssetDatabase.CreateAsset(config, ConfigPath);
            }

            if (config.Elements == null || config.Elements.Length == 0)
            {
                config.Elements = new[]
                {
                    Element(TowerElement.Physical, 0xD6DEE8, Art + "Play/HUD/icon_damage_fist.png"),
                    Element(TowerElement.Fire, 0xFF7A2E, Art + "Play/HUD/icon_damage_fire.png"),
                    Element(TowerElement.Ice, 0x5FE3FF, Art + "Play/HUD/icon_damage_frost.png"),
                    Element(TowerElement.Electric, 0xFFE046, Art + "MainMenu/Avatar/lightningicon.png"),
                    Element(TowerElement.Void, 0xA35BFF, TowerCardSpritePainter.Folder + "/icon_void.png"),
                    Element(TowerElement.Plasma, 0x8F7BFF, TowerCardSpritePainter.Folder + "/icon_plasma.png"),
                    Element(TowerElement.Poison, 0x7CFF4E, TowerCardSpritePainter.Folder + "/icon_poison.png"),
                };
            }

            if (config.UnlockSources == null || config.UnlockSources.Length == 0)
            {
                config.UnlockSources = new[]
                {
                    Source(TowerUnlockSource.Coins, Art + "MainMenu/Avatar/coinicon.png", "Unlock for {1} Coins"),
                    Source(TowerUnlockSource.EngineerHouse, TowerCardSpritePainter.Folder + "/icon_engineer.png", "{0} {1}"),
                    Source(TowerUnlockSource.Campaign, TowerCardSpritePainter.Folder + "/icon_campaign.png", "{0} {1}"),
                    Source(TowerUnlockSource.Event, TowerCardSpritePainter.Folder + "/icon_calendar.png", "Available during {0}"),
                    Source(TowerUnlockSource.Boss, "Assets/_Game/Art/UI/MetaResources/Icon_boss_core.png", "{0} {1}"),
                    Source(TowerUnlockSource.Research, "Assets/_Game/Art/UI/MetaResources/Icon_research_damage.png", "{0}: {1}"),
                };
            }

            EditorUtility.SetDirty(config);
            return config;
        }

        private static TowerCardVisualConfig.ElementLook Element(TowerElement element, int rgb, string iconPath)
        {
            return new TowerCardVisualConfig.ElementLook { Element = element, Color = Hex(rgb), Icon = AssetDatabase.LoadAssetAtPath<Sprite>(iconPath) };
        }

        private static TowerCardVisualConfig.UnlockSourceLook Source(TowerUnlockSource source, string iconPath, string howTo)
        {
            return new TowerCardVisualConfig.UnlockSourceLook { Source = source, Icon = AssetDatabase.LoadAssetAtPath<Sprite>(iconPath), HowTo = howTo };
        }

        /// <summary>Card look of the three real towers (only while they still have the Common / Physical defaults).</summary>
        private static string AssignTowerLooks()
        {
            string result = "";
            result += Look("Assets/_Game/Data/Towers/TowerDefinition_Tower_Blaster.asset", TowerRarity.Common, TowerElement.Electric);
            result += Look("Assets/_Game/Data/Towers/TowerDefinition_Tower_Frost.asset", TowerRarity.Rare, TowerElement.Ice);
            result += Look("Assets/_Game/Data/Towers/TowerDefinition_Tower_Mortar.asset", TowerRarity.Epic, TowerElement.Fire);
            return result;
        }

        private static string Look(string path, TowerRarity rarity, TowerElement element)
        {
            var tower = AssetDatabase.LoadAssetAtPath<TowerDefinition>(path);
            if (tower == null)
            {
                return Path.GetFileNameWithoutExtension(path) + " missing; ";
            }

            if (tower.Rarity != TowerRarity.Common || tower.Element != TowerElement.Physical)
            {
                return tower.Id + " kept; ";
            }

            var so = new SerializedObject(tower);
            so.FindProperty("_rarity").intValue = (int)rarity;
            so.FindProperty("_element").intValue = (int)element;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(tower);
            return $"{tower.Id} {rarity}/{element}; ";
        }

        private struct Announced
        {
            public string Name, Title, Value;
            public TowerRarity Rarity;
            public TowerElement Element;
            public TowerUnlockSource Source;
            public TowerEventState EventState;
        }

        /// <summary>Display-only announced towers (placeholders - names, events and requirements are editable in
        /// DefenseMetaConfig). Index order matches the existing 6 event + 4 Engineer's House cards.</summary>
        private static readonly Announced[] AnnouncedLooks =
        {
            new Announced { Name = "Void Pulse", Title = "HALLOWEEN", Rarity = TowerRarity.Epic, Element = TowerElement.Void, Source = TowerUnlockSource.Event, EventState = TowerEventState.Active },
            new Announced { Name = "Plasma Lance", Title = "HALLOWEEN", Rarity = TowerRarity.Legendary, Element = TowerElement.Plasma, Source = TowerUnlockSource.Event, EventState = TowerEventState.Active },
            new Announced { Name = "Toxic Spore", Title = "SPRING FEST", Rarity = TowerRarity.Epic, Element = TowerElement.Poison, Source = TowerUnlockSource.Event, EventState = TowerEventState.ComingSoon },
            new Announced { Name = "Storm Coil", Title = "WINTER", Rarity = TowerRarity.Rare, Element = TowerElement.Electric, Source = TowerUnlockSource.Event, EventState = TowerEventState.ComingSoon },
            new Announced { Name = "Frost Nova", Title = "WINTER", Rarity = TowerRarity.Epic, Element = TowerElement.Ice, Source = TowerUnlockSource.Event, EventState = TowerEventState.Ended },
            new Announced { Name = "Nebula Ray", Title = "GALAXY", Rarity = TowerRarity.Legendary, Element = TowerElement.Void, Source = TowerUnlockSource.Event, EventState = TowerEventState.Active },
            new Announced { Name = "Ice Dagger", Title = "ENGINEER HOUSE", Value = "LV. 3", Rarity = TowerRarity.Rare, Element = TowerElement.Ice, Source = TowerUnlockSource.EngineerHouse },
            new Announced { Name = "Void Rift", Title = "RESEARCH", Value = "PLASMA TECH", Rarity = TowerRarity.Epic, Element = TowerElement.Void, Source = TowerUnlockSource.Research },
            new Announced { Name = "Iron Fist", Title = "CLEAR", Value = "LEVEL 8", Rarity = TowerRarity.Common, Element = TowerElement.Physical, Source = TowerUnlockSource.Campaign },
            new Announced { Name = "Mega Laser", Title = "DEFEAT", Value = "FINAL BOSS", Rarity = TowerRarity.Legendary, Element = TowerElement.Electric, Source = TowerUnlockSource.Boss },
        };

        private static string UpgradeAnnouncedCards(TowerCardVisualConfig config)
        {
            var meta = AssetDatabase.LoadAssetAtPath<DefenseMetaConfig>("Assets/_Game/Data/Towers/DefenseMetaConfig.asset");
            if (meta == null)
            {
                return "DefenseMetaConfig missing";
            }

            var so = new SerializedObject(meta);
            SerializedProperty cards = so.FindProperty("_comingSoonCards");
            int filled = 0;
            for (int i = 0; i < cards.arraySize && i < AnnouncedLooks.Length; i++)
            {
                SerializedProperty card = cards.GetArrayElementAtIndex(i);
                if (!string.IsNullOrEmpty(card.FindPropertyRelative("DisplayName").stringValue))
                {
                    continue; // already set up (or edited by hand)
                }

                Announced look = AnnouncedLooks[i];
                card.FindPropertyRelative("DisplayName").stringValue = look.Name;
                card.FindPropertyRelative("Rarity").intValue = (int)look.Rarity;
                card.FindPropertyRelative("Element").intValue = (int)look.Element;
                card.FindPropertyRelative("UnlockSource").intValue = (int)look.Source;
                card.FindPropertyRelative("RequirementTitle").stringValue = look.Title;
                card.FindPropertyRelative("RequirementValue").stringValue = look.Value ?? string.Empty;
                card.FindPropertyRelative("EventState").intValue = (int)look.EventState;
                card.FindPropertyRelative("IsEvent").boolValue = look.Source == TowerUnlockSource.Event;
                Sprite elementIcon = config.GetElement(look.Element).Icon;
                if (elementIcon != null)
                {
                    card.FindPropertyRelative("TypeIcon").objectReferenceValue = elementIcon;
                }

                filled++;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(meta);
            return filled + " filled (" + cards.arraySize + " total)";
        }

        // ------------------------------------------------------------------ prefab

        private static TowerCardView BuildPrefab(TowerCardVisualConfig config)
        {
            EnsureFolder(Path.GetDirectoryName(PrefabPath).Replace('\\', '/'));
            var root = new GameObject("TowerCard", typeof(RectTransform));
            root.layer = 5;
            try
            {
                var rootRect = (RectTransform)root.transform;
                rootRect.sizeDelta = Design;
                Image hit = root.AddComponent<Image>();
                hit.color = new Color(0f, 0f, 0f, 0f); // tap area

                RectTransform fit = Rect("Fit", rootRect, Vector2.one * 0.5f, Vector2.one * 0.5f, Design, Vector2.zero);
                RectTransform content = Rect("Content", fit, Vector2.one * 0.5f, Vector2.one * 0.5f, Design, Vector2.zero);

                // Order = draw order.
                Image selectedGlow = Stretched("SelectedGlow", content, S("card_outer_glow"), -20f);
                selectedGlow.type = Image.Type.Sliced;
                selectedGlow.gameObject.SetActive(false);

                RectTransform background = Group("Background", content);
                Image basePanel = Stretched("BasePanel", background, S("card_panel"), 6f);
                basePanel.type = Image.Type.Sliced;

                RectTransform display = Rect("DisplayArea", background, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                display.offsetMin = new Vector2(15f, 70f);
                display.offsetMax = new Vector2(-15f, -15f);
                display.gameObject.AddComponent<RectMask2D>();
                Image grid = Stretched("BlueprintGrid", display, S("blueprint_grid"), 0f);
                grid.type = Image.Type.Tiled;
                grid.pixelsPerUnitMultiplier = 1.4f;
                Image hex = Centered("HexPattern", display, S("hex_field"), new Vector2(0f, -8f), new Vector2(230f, 230f));
                Image eventPattern = Stretched("EventOverlay", display, S("event_pattern"), 0f);
                Image radial = Centered("RadialGlow", display, S("radial_glow"), new Vector2(0f, -14f), new Vector2(220f, 220f));

                Image rarityGlow = Stretched("RarityGlow", background, S("card_inner_glow"), 6f);
                rarityGlow.type = Image.Type.Sliced;
                Image circuitL = Centered("CircuitL", background, S("circuit_line"), new Vector2(-98f, 40f), new Vector2(26f, 104f));
                Image circuitR = Centered("CircuitR", background, S("circuit_line"), new Vector2(98f, 40f), new Vector2(26f, 104f));
                circuitR.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
                Image ufoMark = Centered("UfoMark", background, S("icon_campaign"), new Vector2(84f, 128f), new Vector2(12f, 12f));
                ufoMark.gameObject.SetActive(false); // reserved slot for a tiny alien mark

                RectTransform towerArea = Group("TowerArea", content);
                RectTransform platform = Rect("HologramPlatform", towerArea, Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(172f, 172f), new Vector2(0f, -66f));
                platform.localScale = new Vector3(1f, 0.3f, 1f);
                Image disc = Stretched("Disc", platform, S("radial_glow"), 0f);
                Image ring = Stretched("Ring", platform, S("holo_ring"), 0f);
                Image shadow = Centered("TowerShadow", towerArea, S("radial_glow"), new Vector2(0f, -64f), new Vector2(124f, 30f));
                Image tower = Centered("TowerPreview", towerArea, null, new Vector2(0f, 14f), new Vector2(204f, 204f));
                tower.preserveAspect = true;

                RectTransform scanArea = Rect("ScanArea", content, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                scanArea.offsetMin = new Vector2(15f, 70f);
                scanArea.offsetMax = new Vector2(-15f, -15f);
                scanArea.gameObject.AddComponent<RectMask2D>();
                Image scan = Centered("ScanLine", scanArea, S("scan_line"), Vector2.zero, new Vector2(210f, 30f));

                RectTransform locked = Group("LockedOverlay", content);
                Image lockDark = Stretched("LockDarkOverlay", locked, S("card_panel"), 6f);
                lockDark.type = Image.Type.Sliced;
                // Under the tower (on its base), small, on a dark chip: the tower itself stays readable.
                Image lockedBack = Centered("LockedLabelBack", locked, S("pill_badge"), new Vector2(0f, -58f), new Vector2(178f, 34f));
                lockedBack.type = Image.Type.Sliced;
                TMP_Text lockedLabel = Text("LockedLabel", locked, "LOCKED", 20f, SubtitleMaterial, Color.white, new Vector2(0f, -58f), new Vector2(168f, 32f));
                lockedLabel.characterSpacing = 5f;
                lockedLabel.enableAutoSizing = true;
                lockedLabel.fontSizeMin = 12f;
                lockedLabel.fontSizeMax = 20f;

                Image strip = Img("InfoStrip", content, S("card_strip"));
                strip.type = Image.Type.Sliced;
                RectTransform stripRect = strip.rectTransform;
                stripRect.anchorMin = new Vector2(0f, 0f);
                stripRect.anchorMax = new Vector2(1f, 0f);
                stripRect.pivot = new Vector2(0.5f, 0f);
                stripRect.offsetMin = new Vector2(9f, 9f);
                stripRect.offsetMax = new Vector2(-9f, 66f);

                RectTransform frame = Group("Frame", content);
                Image frameBase = Stretched("FrameBase", frame, S("card_frame"), 0f);
                frameBase.type = Image.Type.Sliced;
                Image frameLight = Stretched("FrameLight", frame, S("card_frame_light"), 0f);
                frameLight.type = Image.Type.Sliced;
                RectTransform cornersRoot = Group("CornerDecorations", frame);
                var corners = new Image[4];
                Vector2[] cornerPos = { new Vector2(-96f, 140f), new Vector2(96f, 140f), new Vector2(96f, -140f), new Vector2(-96f, -140f) };
                float[] cornerRot = { 0f, -90f, 180f, 90f };
                for (int i = 0; i < 4; i++)
                {
                    corners[i] = Centered("Corner" + i, cornersRoot, S("corner_bracket"), cornerPos[i], new Vector2(26f, 26f));
                    corners[i].rectTransform.localEulerAngles = new Vector3(0f, 0f, cornerRot[i]);
                }

                RectTransform bottom = Group("BottomArea", content);
                RectTransform elementBadge = Rect("ElementBadge", bottom, Vector2.zero, Vector2.zero, new Vector2(54f, 54f), new Vector2(38f, 38f));
                Image elementBack = Stretched("Back", elementBadge, S("circle_badge"), 0f);
                Image elementRing = Stretched("Glow", elementBadge, S("circle_glow"), 0f);
                Image elementIcon = Stretched("Icon", elementBadge, null, 9f);
                elementIcon.preserveAspect = true;

                TMP_Text towerName = Text("TowerName", bottom, "BLASTER", 22f, SubtitleMaterial, Color.white, Vector2.zero, Vector2.zero);
                RectTransform nameRect = towerName.rectTransform;
                nameRect.anchorMin = new Vector2(0f, 0f);
                nameRect.anchorMax = new Vector2(1f, 0f);
                nameRect.pivot = new Vector2(0.5f, 0f);
                nameRect.offsetMin = new Vector2(68f, 14f);
                nameRect.offsetMax = new Vector2(-14f, 60f);
                towerName.alignment = TextAlignmentOptions.MidlineLeft;
                towerName.enableAutoSizing = true;
                towerName.fontSizeMin = 13f;
                towerName.fontSizeMax = 22f;

                RectTransform requirement = Rect("RequirementGroup", bottom, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, Vector2.zero);
                requirement.pivot = new Vector2(0.5f, 0f);
                requirement.offsetMin = new Vector2(68f, 12f);
                requirement.offsetMax = new Vector2(-12f, 62f);
                Image sourceIcon = Img("UnlockSourceIcon", requirement, null);
                sourceIcon.preserveAspect = true;
                RectTransform sourceRect = sourceIcon.rectTransform;
                sourceRect.anchorMin = sourceRect.anchorMax = new Vector2(1f, 0.5f);
                sourceRect.pivot = new Vector2(1f, 0.5f);
                sourceRect.sizeDelta = new Vector2(30f, 30f);
                sourceRect.anchoredPosition = Vector2.zero;
                TMP_Text unlockTitle = Text("UnlockTitle", requirement, "ENGINEER HOUSE", 14f, SubtitleMaterial, new Color(0.78f, 0.86f, 0.96f), Vector2.zero, Vector2.zero);
                Anchor(unlockTitle.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(-34f, 0f));
                unlockTitle.alignment = TextAlignmentOptions.BottomLeft;
                unlockTitle.enableAutoSizing = true;
                unlockTitle.fontSizeMin = 9f;
                unlockTitle.fontSizeMax = 15f;
                TMP_Text unlockValue = Text("UnlockRequirement", requirement, "LV. 3", 20f, SubtitleMaterial, new Color(0.45f, 0.9f, 1f), Vector2.zero, Vector2.zero);
                Anchor(unlockValue.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.5f), new Vector2(0f, 0f), new Vector2(-34f, 0f));
                unlockValue.alignment = TextAlignmentOptions.TopLeft;
                unlockValue.enableAutoSizing = true;
                unlockValue.fontSizeMin = 11f;
                unlockValue.fontSizeMax = 20f;

                RectTransform top = Group("TopArea", content);
                RectTransform levelBadge = Rect("LevelBadge", top, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(112f, 36f), new Vector2(0f, 2f));
                Image levelImage = Stretched("Back", levelBadge, S("level_badge"), 0f);
                levelImage.type = Image.Type.Sliced;
                TMP_Text levelText = Text("Text", levelBadge, "LV. 1", 21f, SubtitleMaterial, Color.white, Vector2.zero, Vector2.zero);
                Stretch(levelText.rectTransform, 2f);

                RectTransform eventBadge = Rect("EventBadge", top, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(92f, 30f), new Vector2(56f, -24f));
                Image eventBack = Stretched("Back", eventBadge, S("pill_badge"), 0f);
                eventBack.type = Image.Type.Sliced;
                eventBack.color = Hex(0xE0368E);
                TMP_Text eventText = Text("Text", eventBadge, "EVENT", 16f, SubtitleMaterial, Color.white, Vector2.zero, Vector2.zero);
                Stretch(eventText.rectTransform, 2f);
                eventText.characterSpacing = 4f;

                RectTransform newBadge = Rect("NewBadge", top, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(70f, 30f), new Vector2(44f, -26f));
                Image newBack = Stretched("Back", newBadge, S("pill_badge"), 0f);
                newBack.type = Image.Type.Sliced;
                newBack.color = Hex(0xFF5A2E);
                TMP_Text newText = Text("Text", newBadge, "NEW", 17f, SubtitleMaterial, Color.white, Vector2.zero, Vector2.zero);
                Stretch(newText.rectTransform, 2f);

                RectTransform upgradeBadge = Rect("UpgradeBadge", top, Vector2.one, Vector2.one, new Vector2(46f, 46f), new Vector2(-30f, -32f));
                Stretched("Back", upgradeBadge, S("circle_badge"), 0f);
                Image upgradeGlow = Stretched("Glow", upgradeBadge, S("circle_glow"), 0f);
                upgradeGlow.color = new Color(0.35f, 1f, 0.45f, 0.8f);
                Image upgradeArrow = Stretched("Arrow", upgradeBadge, AssetDatabase.LoadAssetAtPath<Sprite>(Art + "Play/HUD/icon-arrow-up-green.png"), 8f);
                upgradeArrow.preserveAspect = true;

                RectTransform lockBadge = Rect("LockBadge", top, Vector2.one, Vector2.one, new Vector2(46f, 46f), new Vector2(-30f, -32f));
                Stretched("Back", lockBadge, S("hex_badge"), 0f);
                Image lockGlyph = Stretched("Glyph", lockBadge, S("icon_lock"), 11f);
                lockGlyph.preserveAspect = true;

                RectTransform sparkles = Group("Sparkles", content);
                Vector2[] sparklePos = { new Vector2(-72f, 96f), new Vector2(80f, 44f), new Vector2(-58f, -14f) };
                var sparkleImages = new Image[sparklePos.Length];
                for (int i = 0; i < sparklePos.Length; i++)
                {
                    sparkleImages[i] = Centered("Sparkle" + i, sparkles, S("sparkle"), sparklePos[i], new Vector2(i == 0 ? 26f : 20f, i == 0 ? 26f : 20f));
                }

                // Text never blocks the tap; only the root image receives it.
                foreach (Graphic g in root.GetComponentsInChildren<Graphic>(true))
                {
                    g.raycastTarget = g == hit;
                }

                var view = root.AddComponent<TowerCardView>();
                var so = new SerializedObject(view);
                so.FindProperty("_config").objectReferenceValue = config;
                so.FindProperty("_fit").objectReferenceValue = fit;
                so.FindProperty("_content").objectReferenceValue = content;
                so.FindProperty("_basePanel").objectReferenceValue = basePanel;
                so.FindProperty("_blueprintGrid").objectReferenceValue = grid;
                so.FindProperty("_hexPattern").objectReferenceValue = hex;
                so.FindProperty("_rarityGlow").objectReferenceValue = rarityGlow;
                so.FindProperty("_radialGlow").objectReferenceValue = radial;
                SetArray(so.FindProperty("_circuitDecor"), new Object[] { circuitL, circuitR });
                so.FindProperty("_frameBase").objectReferenceValue = frameBase;
                so.FindProperty("_frameLight").objectReferenceValue = frameLight;
                SetArray(so.FindProperty("_corners"), corners);
                so.FindProperty("_platform").objectReferenceValue = platform;
                so.FindProperty("_platformRing").objectReferenceValue = ring;
                so.FindProperty("_platformDisc").objectReferenceValue = disc;
                so.FindProperty("_towerShadow").objectReferenceValue = shadow;
                so.FindProperty("_towerPreview").objectReferenceValue = tower;
                so.FindProperty("_scanLine").objectReferenceValue = scan.rectTransform;
                so.FindProperty("_scanLineImage").objectReferenceValue = scan;
                so.FindProperty("_levelBadge").objectReferenceValue = levelBadge.gameObject;
                so.FindProperty("_levelBadgeImage").objectReferenceValue = levelImage;
                so.FindProperty("_levelText").objectReferenceValue = levelText;
                so.FindProperty("_newBadge").objectReferenceValue = newBadge.gameObject;
                so.FindProperty("_lockBadge").objectReferenceValue = lockBadge.gameObject;
                so.FindProperty("_lockGlyph").objectReferenceValue = lockGlyph;
                so.FindProperty("_upgradeBadge").objectReferenceValue = upgradeBadge.gameObject;
                so.FindProperty("_eventBadge").objectReferenceValue = eventBadge.gameObject;
                so.FindProperty("_eventBadgeText").objectReferenceValue = eventText;
                so.FindProperty("_infoStrip").objectReferenceValue = strip;
                so.FindProperty("_elementBadge").objectReferenceValue = elementBadge.gameObject;
                so.FindProperty("_elementRing").objectReferenceValue = elementRing;
                so.FindProperty("_elementIcon").objectReferenceValue = elementIcon;
                so.FindProperty("_towerName").objectReferenceValue = towerName;
                so.FindProperty("_lockedOverlay").objectReferenceValue = locked.gameObject;
                so.FindProperty("_lockDarkOverlay").objectReferenceValue = lockDark;
                so.FindProperty("_lockedLabel").objectReferenceValue = lockedLabel;
                so.FindProperty("_lockedLabelBack").objectReferenceValue = lockedBack;
                so.FindProperty("_requirementGroup").objectReferenceValue = requirement.gameObject;
                so.FindProperty("_unlockSourceIcon").objectReferenceValue = sourceIcon;
                so.FindProperty("_unlockTitle").objectReferenceValue = unlockTitle;
                so.FindProperty("_unlockRequirement").objectReferenceValue = unlockValue;
                so.FindProperty("_eventOverlay").objectReferenceValue = eventPattern.gameObject;
                so.FindProperty("_eventPattern").objectReferenceValue = eventPattern;
                so.FindProperty("_selectedGlow").objectReferenceValue = selectedGlow;
                SetArray(so.FindProperty("_sparkles"), sparkleImages);
                so.FindProperty("_lockSprite").objectReferenceValue = S("icon_lock");
                so.FindProperty("_calendarSprite").objectReferenceValue = S("icon_calendar");
                so.FindProperty("_coinSprite").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(Art + "MainMenu/Avatar/coinicon.png");
                so.ApplyModifiedPropertiesWithoutUndo();

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                return saved.GetComponent<TowerCardView>();
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // ------------------------------------------------------------------ scene

        private static string WireMainMenu(TowerCardView prefab, TowerCardVisualConfig config)
        {
            Scene scene = SceneManager.GetSceneByPath(MainMenuPath);
            bool openedHere = !scene.isLoaded;
            if (openedHere)
            {
                scene = EditorSceneManager.OpenScene(MainMenuPath, OpenSceneMode.Additive);
            }

            try
            {
                DefenseScreenView view = null;
                DefenseScreenPresenter presenter = null;
                Transform safeArea = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    view = view != null ? view : root.GetComponentInChildren<DefenseScreenView>(true);
                    presenter = presenter != null ? presenter : root.GetComponentInChildren<DefenseScreenPresenter>(true);
                    if (safeArea == null && root.name == "Canvas")
                    {
                        safeArea = root.transform.Find("SafeArea");
                    }
                }

                if (view == null || presenter == null || safeArea == null)
                {
                    return "DefenseScreenView / DefenseScreenPresenter / SafeArea not found";
                }

                var viewSo = new SerializedObject(view);
                var grid = viewSo.FindProperty("_towerGrid").objectReferenceValue as Transform;
                if (grid == null)
                {
                    return "TowerGrid not set on DefenseScreenView";
                }

                // Template: replace the old card template (wherever it lives) by a prefab instance.
                Transform templateParent = view.transform.Find("Templates");
                Transform oldTemplate;
                while ((oldTemplate = FindDeep(view.transform, "TowerCardTemplate")) != null)
                {
                    if (templateParent == null && oldTemplate.parent != grid.parent)
                    {
                        templateParent = oldTemplate.parent;
                    }

                    Object.DestroyImmediate(oldTemplate.gameObject);
                }

                if (templateParent == null)
                {
                    templateParent = grid.parent;
                }

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject, templateParent);
                instance.name = "TowerCardTemplate";
                ((RectTransform)instance.transform).sizeDelta = Design;
                instance.SetActive(false);
                viewSo.FindProperty("_towerCardTemplate").objectReferenceValue = instance.GetComponent<TowerCardView>();
                viewSo.ApplyModifiedPropertiesWithoutUndo();

                // Clean leftovers in the grid (built copies of the old card) - the pool fills it at runtime.
                for (int i = grid.childCount - 1; i >= 0; i--)
                {
                    Object.DestroyImmediate(grid.GetChild(i).gameObject);
                }

                // Responsive grid: 4 columns (3 on narrow screens), room above each card for the level badge.
                var layout = grid.GetComponent<GridLayoutGroup>();
                layout.spacing = new Vector2(16f, 30f);
                layout.padding = new RectOffset(0, 0, 26, 8);
                layout.childAlignment = TextAnchor.UpperCenter;
                if (grid.GetComponent<ResponsiveCardGrid>() == null)
                {
                    grid.gameObject.AddComponent<ResponsiveCardGrid>();
                }

                // Without this the grid reports 4 x cell as its minimum width and the page layout can never shrink it on a
                // narrower phone (the 4th column was cut off); the grid then takes exactly the width the page gives it.
                LayoutElement fill = grid.GetComponent<LayoutElement>();
                if (fill == null)
                {
                    fill = grid.gameObject.AddComponent<LayoutElement>();
                }

                fill.minWidth = 0f;
                fill.preferredWidth = 0f;
                fill.flexibleWidth = 1f;

                // Make sure nothing at the bottom of the page sits under the popped nav tile.
                ScrollRect scroll = grid.GetComponentInParent<ScrollRect>(true);
                if (scroll != null && scroll.content != null)
                {
                    var vertical = scroll.content.GetComponent<VerticalLayoutGroup>();
                    if (vertical != null && vertical.padding.bottom < 70)
                    {
                        vertical.padding = new RectOffset(vertical.padding.left, vertical.padding.right, vertical.padding.top, 70);
                    }
                }

                TowerUnlockTooltipView tooltip = BuildTooltip(safeArea);
                var presenterSo = new SerializedObject(presenter);
                presenterSo.FindProperty("_unlockTooltip").objectReferenceValue = tooltip;
                presenterSo.FindProperty("_cardConfig").objectReferenceValue = config;
                presenterSo.ApplyModifiedPropertiesWithoutUndo();

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                return "template = prefab instance under " + templateParent.name + ", responsive grid, tooltip under SafeArea, presenter wired";
            }
            finally
            {
                if (openedHere)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private static TowerUnlockTooltipView BuildTooltip(Transform safeArea)
        {
            Transform old = safeArea.Find("TowerUnlockTooltip");
            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
            }

            RectTransform host = Rect("TowerUnlockTooltip", safeArea, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            host.SetAsLastSibling();
            var view = host.gameObject.AddComponent<TowerUnlockTooltipView>();
            RectTransform root = Rect("Root", host, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            Image dim = Img("Dim", root, null);
            Stretch(dim.rectTransform, 0f);
            dim.color = new Color(0f, 0.02f, 0.06f, 0.6f);
            dim.raycastTarget = true;
            var dimButton = dim.gameObject.AddComponent<Button>();
            dimButton.transition = Selectable.Transition.None;

            RectTransform panel = Rect("Panel", root, Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(760f, 470f), new Vector2(0f, 40f));
            Image panelBack = Stretched("Back", panel, S("card_panel"), 4f);
            panelBack.type = Image.Type.Sliced;
            panelBack.color = Hex(0x0B2547);
            panelBack.raycastTarget = true; // taps on the panel do not close it
            Image grid = Stretched("Grid", panel, S("blueprint_grid"), 18f);
            grid.type = Image.Type.Tiled;
            grid.color = new Color(0.4f, 0.85f, 1f, 0.07f);
            Image frame = Stretched("Frame", panel, S("card_frame"), 0f);
            frame.type = Image.Type.Sliced;
            frame.color = new Color(0.45f, 0.9f, 1f, 1f);
            Image light = Stretched("Light", panel, S("card_frame_light"), 0f);
            light.type = Image.Type.Sliced;
            light.color = new Color(0.6f, 0.95f, 1f, 0.8f);

            TMP_Text title = Text("Title", panel, "HOW TO UNLOCK", 40f, TitleMaterial, Color.white, new Vector2(0f, 168f), new Vector2(640f, 64f));
            title.characterSpacing = 4f;
            Image iconBack = Centered("IconBack", panel, S("hex_badge"), new Vector2(-250f, 30f), new Vector2(150f, 150f));
            Image icon = Centered("Icon", panel, null, new Vector2(-250f, 30f), new Vector2(86f, 86f));
            icon.preserveAspect = true;
            TMP_Text towerName = Text("TowerName", panel, "TOWER", 30f, SubtitleMaterial, new Color(0.8f, 0.88f, 1f), new Vector2(80f, 84f), new Vector2(480f, 46f));
            towerName.alignment = TextAlignmentOptions.MidlineLeft;
            TMP_Text requirement = Text("Requirement", panel, "Engineer House Lv. 3", 36f, HudMaterial, new Color(0.45f, 0.9f, 1f), new Vector2(80f, 28f), new Vector2(480f, 70f));
            requirement.alignment = TextAlignmentOptions.MidlineLeft;
            requirement.enableAutoSizing = true;
            requirement.fontSizeMin = 22f;
            requirement.fontSizeMax = 36f;
            TMP_Text detail = Text("Detail", panel, "", 24f, SubtitleMaterial, new Color(0.75f, 0.82f, 0.92f), new Vector2(80f, -34f), new Vector2(480f, 60f));
            detail.alignment = TextAlignmentOptions.TopLeft;
            detail.textWrappingMode = TextWrappingModes.Normal;

            Button close = MakeButton("CloseButton", panel, Art + "MainMenu/Defense/tab_blue.png", "CLOSE", new Vector2(-170f, -160f));
            Button go = MakeButton("GoButton", panel, Art + "MainMenu/Defense/btn_green.png", "GO", new Vector2(170f, -160f));

            var so = new SerializedObject(view);
            so.FindProperty("_root").objectReferenceValue = root.gameObject;
            so.FindProperty("_panel").objectReferenceValue = panel;
            so.FindProperty("_frame").objectReferenceValue = frame;
            so.FindProperty("_title").objectReferenceValue = title;
            so.FindProperty("_icon").objectReferenceValue = icon;
            so.FindProperty("_towerName").objectReferenceValue = towerName;
            so.FindProperty("_requirement").objectReferenceValue = requirement;
            so.FindProperty("_detail").objectReferenceValue = detail;
            so.FindProperty("_goButton").objectReferenceValue = go;
            so.FindProperty("_closeButton").objectReferenceValue = close;
            so.FindProperty("_dimButton").objectReferenceValue = dimButton;
            so.ApplyModifiedPropertiesWithoutUndo();
            root.gameObject.SetActive(false);
            iconBack.raycastTarget = false;
            return view;
        }

        private static Button MakeButton(string name, Transform parent, string spritePath, string label, Vector2 position)
        {
            Image image = Centered(name, parent, AssetDatabase.LoadAssetAtPath<Sprite>(spritePath), position, new Vector2(260f, 96f));
            image.type = Image.Type.Sliced;
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            TMP_Text text = Text("Label", image.transform, label, 38f, TitleMaterial, Color.white, Vector2.zero, Vector2.zero);
            Stretch(text.rectTransform, 4f);
            return button;
        }

        // ------------------------------------------------------------------ helpers

        private static Sprite S(string name)
        {
            return TowerCardSpritePainter.Load(name);
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 size, Vector2 position)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return rect;
        }

        private static RectTransform Group(string name, Transform parent)
        {
            RectTransform rect = Rect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            return rect;
        }

        private static Image Img(string name, Transform parent, Sprite sprite)
        {
            RectTransform rect = Rect(name, parent, Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(100f, 100f), Vector2.zero);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        private static Image Stretched(string name, Transform parent, Sprite sprite, float inset)
        {
            Image image = Img(name, parent, sprite);
            Stretch(image.rectTransform, inset);
            return image;
        }

        private static Image Centered(string name, Transform parent, Sprite sprite, Vector2 position, Vector2 size)
        {
            Image image = Img(name, parent, sprite);
            image.rectTransform.sizeDelta = size;
            image.rectTransform.anchoredPosition = position;
            return image;
        }

        private static void Stretch(RectTransform rect, float inset)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }

        private static void Anchor(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        private static TMP_Text Text(string name, Transform parent, string content, float size, string materialPath, Color color, Vector2 position, Vector2 rectSize)
        {
            RectTransform rect = Rect(name, parent, Vector2.one * 0.5f, Vector2.one * 0.5f, rectSize, position);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material != null)
            {
                text.fontSharedMaterial = material;
            }

            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            return text;
        }

        private static void SetArray(SerializedProperty property, Object[] values)
        {
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
        }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name)
                {
                    return t;
                }
            }

            return null;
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

        private static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        }
    }
}
