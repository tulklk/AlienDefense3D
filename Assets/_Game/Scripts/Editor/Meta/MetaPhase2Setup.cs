using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using AlienDefense.Base;
using AlienDefense.Core;
using AlienDefense.Meta;
using AlienDefense.Meta.Modifiers;
using AlienDefense.Meta.Research;
using AlienDefense.UI.BaseBuilding;
using AlienDefense.UI.Research;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AlienDefense.EditorTools.MetaSetup
{
    /// <summary>Phase 2 of the meta roadmap (Research Center). Re-runnable: assets are updated in place (same GUIDs),
    /// the Research panel in MainMenu is rebuilt.
    ///
    /// Creates: node icons, 7 ResearchNodeData (Biology / UFO / Defense / Resource), ResearchCatalog, stat caps on
    /// MetaContentCatalog, the ResearchPanel under MainMenu's BaseWorldUI (same look as the building popup) and the
    /// BaseWorldPresenter reference.</summary>
    public static class MetaPhase2Setup
    {
        private const string ResearchFolder = "Assets/_Game/Data/Meta/Research";
        private const string IconFolder = "Assets/_Game/Art/UI/MetaResources";
        private const string CatalogPath = ResearchFolder + "/ResearchCatalog.asset";
        private const string MainMenuPath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string FontPath = "Assets/_Game/Font/Fredoka-Bold SDF.asset";
        private const string PanelSpritePath = "Assets/_Game/Art/Sprite/Minimap/T_MinimapPanel.png";
        private const string CloseSpritePath = "Assets/_Game/Art/Sprite/Play/PausePanel/closebtn.png";
        private const string CoinSpritePath = "Assets/_Game/Art/Sprite/MainMenu/Avatar/coinicon.png";

        private static readonly Color PanelWhite = Hex("F2F6FC");
        private static readonly Color HeaderBlue = Hex("2F6FD6");
        private static readonly Color SectionBlue = Hex("DCE8FA");
        private static readonly Color TextDark = Hex("24324A");
        private static readonly Color ButtonBlue = Hex("3B82F6");

        private struct NodeSpec
        {
            public string Id, Name, Description, Icon;
            public ResearchCategory Category;
            public int MaxLevel, CoinsPerLevel, CenterLevel;
            public ResearchCost[] Costs;
            public (string node, int level)[] Requires;
            public ResearchEffect[] Effects;
        }

        private static ResearchCost Cost(string item, int baseAmount, float exponent, int fromLevel = 1) =>
            new ResearchCost { ItemId = item, BaseAmount = baseAmount, Exponent = exponent, FromLevel = fromLevel };

        private static ResearchEffect Effect(MetaStat stat, float perLevel) =>
            new ResearchEffect { Stat = stat, Op = ModifierOp.PercentAdd, ValuePerLevel = perLevel };

        /// <summary>Starting numbers, planned around the Phase 1 loot (a Level 1-3 win gives roughly 60-150 Zombie
        /// DNA): the first levels cost 30-40 DNA, level 10 about 450-550, level 20 about 1,000-1,250.</summary>
        private static NodeSpec[] Specs()
        {
            return new[]
            {
                new NodeSpec { Id = "capture_efficiency", Name = "Capture Efficiency", Icon = "research_capture",
                    Description = "Stronger tractor fields pull enemies and loot in faster.",
                    Category = ResearchCategory.Biology, MaxLevel = 20, CoinsPerLevel = 150, CenterLevel = 1,
                    Costs = new[] { Cost("zombie_dna", 30, 1.2f), Cost("mutant_dna", 1, 0.6f, 5), Cost("boss_core", 1, 0f, 15) },
                    Effects = new[] { Effect(MetaStat.CaptureSpeed, 0.02f) } },
                new NodeSpec { Id = "dna_yield", Name = "DNA Yield", Icon = "zombie_dna",
                    Description = "Better extraction: more DNA from every abduction and kill.",
                    Category = ResearchCategory.Biology, MaxLevel = 20, CoinsPerLevel = 150, CenterLevel = 1,
                    Costs = new[] { Cost("zombie_dna", 32, 1.2f), Cost("mutant_dna", 1, 0.6f, 5), Cost("boss_core", 1, 0f, 15) },
                    Requires = new[] { ("capture_efficiency", 2) },
                    Effects = new[] { Effect(MetaStat.DnaYield, 0.02f) } },
                new NodeSpec { Id = "rare_sample", Name = "Rare Sample", Icon = "bio_sample",
                    Description = "Careful handling keeps more samples from abducted animals.",
                    Category = ResearchCategory.Biology, MaxLevel = 10, CoinsPerLevel = 200, CenterLevel = 1,
                    Costs = new[] { Cost("zombie_dna", 20, 1.1f), Cost("bio_sample", 4, 1.1f) },
                    Requires = new[] { ("dna_yield", 3) },
                    Effects = new[] { Effect(MetaStat.BioSampleYield, 0.05f) } },
                new NodeSpec { Id = "beam_radius", Name = "Beam Radius", Icon = "research_radius",
                    Description = "Widens the tractor beam's capture area.",
                    Category = ResearchCategory.UfoTechnology, MaxLevel = 20, CoinsPerLevel = 200, CenterLevel = 1,
                    Costs = new[] { Cost("zombie_dna", 35, 1.2f), Cost("scrap", 3, 1f, 3), Cost("mutant_dna", 1, 0.6f, 8) },
                    Requires = new[] { ("capture_efficiency", 3) },
                    Effects = new[] { Effect(MetaStat.BeamRadius, 0.015f) } },
                new NodeSpec { Id = "tower_damage", Name = "Global Tower Damage", Icon = "research_damage",
                    Description = "Alien alloys for every tower barrel: more damage from all towers.",
                    Category = ResearchCategory.DefenseTechnology, MaxLevel = 20, CoinsPerLevel = 250, CenterLevel = 1,
                    Costs = new[] { Cost("zombie_dna", 40, 1.22f), Cost("mutant_dna", 1, 0.6f, 5), Cost("boss_core", 1, 0f, 12) },
                    Effects = new[] { Effect(MetaStat.TowerDamage, 0.02f) } },
                new NodeSpec { Id = "coin_bonus", Name = "Coin Bonus", Icon = "coin",
                    Description = "Salvage contracts pay more coins for every victory.",
                    Category = ResearchCategory.ResourceTechnology, MaxLevel = 20, CoinsPerLevel = 300, CenterLevel = 1,
                    Costs = new[] { Cost("zombie_dna", 25, 1.2f) },
                    Effects = new[] { Effect(MetaStat.CoinBonus, 0.03f) } },
                new NodeSpec { Id = "scrap_salvage", Name = "Scrap Salvage", Icon = "scrap",
                    Description = "Strips more scrap from vehicles, machines and armored enemies.",
                    Category = ResearchCategory.ResourceTechnology, MaxLevel = 10, CoinsPerLevel = 200, CenterLevel = 1,
                    Costs = new[] { Cost("zombie_dna", 20, 1.1f), Cost("scrap", 6, 1.1f) },
                    Requires = new[] { ("coin_bonus", 2) },
                    Effects = new[] { Effect(MetaStat.ScrapYield, 0.05f) } },
            };
        }

        private static readonly (MetaStat stat, string label, float cap)[] Stats =
        {
            (MetaStat.CaptureSpeed, "Capture Speed", 0.6f),
            (MetaStat.BeamRadius, "Beam Radius", 0.4f),
            (MetaStat.DnaYield, "DNA Yield", 0.6f),
            (MetaStat.BioSampleYield, "Bio Sample Yield", 0.8f),
            (MetaStat.ScrapYield, "Scrap Yield", 0.8f),
            (MetaStat.TowerDamage, "Tower Damage", 0.6f),
            (MetaStat.CoinBonus, "Coin Bonus", 0.8f),
        };

        [MenuItem("AlienDefense/Meta/2. Setup Research Center (Phase 2)")]
        public static void Run()
        {
            var report = new StringBuilder("[MetaPhase2Setup]\n");
            EnsureFolder(ResearchFolder);

            var icons = new Dictionary<string, Sprite>
            {
                ["research_capture"] = MetaIconPainter.Paint(IconFolder + "/Icon_research_capture.png", Hex("43B4FF"), Hex("14457A"), MetaIconPainter.Beam),
                ["research_radius"] = MetaIconPainter.Paint(IconFolder + "/Icon_research_radius.png", Hex("5C7CFF"), Hex("20307A"), MetaIconPainter.Rings),
                ["research_damage"] = MetaIconPainter.Paint(IconFolder + "/Icon_research_damage.png", Hex("FF8A3D"), Hex("7A2E12"), MetaIconPainter.Crosshair),
                ["zombie_dna"] = AssetDatabase.LoadAssetAtPath<Sprite>(IconFolder + "/Icon_zombie_dna.png"),
                ["bio_sample"] = AssetDatabase.LoadAssetAtPath<Sprite>(IconFolder + "/Icon_bio_sample.png"),
                ["scrap"] = AssetDatabase.LoadAssetAtPath<Sprite>(IconFolder + "/Icon_scrap.png"),
                ["coin"] = AssetDatabase.LoadAssetAtPath<Sprite>(CoinSpritePath),
            };

            NodeSpec[] specs = Specs();
            var nodes = new Dictionary<string, ResearchNodeData>();
            foreach (NodeSpec spec in specs)
            {
                nodes[spec.Id] = LoadOrCreate<ResearchNodeData>($"{ResearchFolder}/Research_{spec.Id}.asset");
            }

            foreach (NodeSpec spec in specs)
            {
                WriteNode(nodes[spec.Id], spec, icons.TryGetValue(spec.Icon, out Sprite icon) ? icon : null, nodes);
            }

            ResearchCatalog catalog = WriteCatalog(specs, nodes);
            report.AppendLine("Catalog: " + catalog.Nodes.Length + " nodes");
            report.AppendLine("Meta content: " + WireMetaContent(catalog));
            report.AppendLine("MainMenu panel: " + BuildPanel());
            AssetDatabase.SaveAssets();
            report.AppendLine(Validate());
            Debug.Log(report.ToString());
        }

        // ------------------------------------------------------------------ data

        private static void WriteNode(ResearchNodeData node, NodeSpec spec, Sprite icon, Dictionary<string, ResearchNodeData> nodes)
        {
            var so = new SerializedObject(node);
            so.FindProperty("_id").stringValue = spec.Id;
            so.FindProperty("_displayName").stringValue = spec.Name;
            so.FindProperty("_description").stringValue = spec.Description;
            so.FindProperty("_icon").objectReferenceValue = icon;
            so.FindProperty("_category").intValue = (int)spec.Category;
            so.FindProperty("_maxLevel").intValue = spec.MaxLevel;
            so.FindProperty("_coinCostPerLevel").intValue = spec.CoinsPerLevel;
            so.FindProperty("_requiredCenterLevel").intValue = spec.CenterLevel;

            SerializedProperty costs = so.FindProperty("_costs");
            costs.arraySize = spec.Costs.Length;
            for (int i = 0; i < spec.Costs.Length; i++)
            {
                SerializedProperty c = costs.GetArrayElementAtIndex(i);
                c.FindPropertyRelative("ItemId").stringValue = spec.Costs[i].ItemId;
                c.FindPropertyRelative("BaseAmount").intValue = spec.Costs[i].BaseAmount;
                c.FindPropertyRelative("Exponent").floatValue = spec.Costs[i].Exponent;
                c.FindPropertyRelative("FromLevel").intValue = spec.Costs[i].FromLevel;
            }

            (string node, int level)[] requires = spec.Requires ?? Array.Empty<(string, int)>();
            SerializedProperty reqs = so.FindProperty("_requirements");
            reqs.arraySize = requires.Length;
            for (int i = 0; i < requires.Length; i++)
            {
                SerializedProperty r = reqs.GetArrayElementAtIndex(i);
                r.FindPropertyRelative("Node").objectReferenceValue = nodes[requires[i].node];
                r.FindPropertyRelative("Level").intValue = requires[i].level;
            }

            SerializedProperty effects = so.FindProperty("_effects");
            effects.arraySize = spec.Effects.Length;
            for (int i = 0; i < spec.Effects.Length; i++)
            {
                SerializedProperty e = effects.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("Stat").intValue = (int)spec.Effects[i].Stat;
                e.FindPropertyRelative("Op").intValue = (int)spec.Effects[i].Op;
                e.FindPropertyRelative("ValuePerLevel").floatValue = spec.Effects[i].ValuePerLevel;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(node);
        }

        private static ResearchCatalog WriteCatalog(NodeSpec[] specs, Dictionary<string, ResearchNodeData> nodes)
        {
            ResearchCatalog catalog = LoadOrCreate<ResearchCatalog>(CatalogPath);
            var so = new SerializedObject(catalog);
            SerializedProperty list = so.FindProperty("_nodes");
            list.arraySize = specs.Length;
            for (int i = 0; i < specs.Length; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = nodes[specs[i].Id];
            }

            so.FindProperty("_centerBuildingId").stringValue = "research_center";
            so.FindProperty("_levelsPerCenterLevel").intValue = 7;
            SerializedProperty labels = so.FindProperty("_statLabels");
            labels.arraySize = Stats.Length;
            for (int i = 0; i < Stats.Length; i++)
            {
                labels.GetArrayElementAtIndex(i).FindPropertyRelative("Stat").intValue = (int)Stats[i].stat;
                labels.GetArrayElementAtIndex(i).FindPropertyRelative("DisplayName").stringValue = Stats[i].label;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(catalog);
            return catalog;
        }

        private static string WireMetaContent(ResearchCatalog catalog)
        {
            var content = AssetDatabase.LoadAssetAtPath<MetaContentCatalog>(MetaPhase1Setup.MetaContentPath);
            if (content == null)
            {
                return "MISSING MetaContentCatalog - run 1. Setup Battle Loot first";
            }

            var so = new SerializedObject(content);
            so.FindProperty("_research").objectReferenceValue = catalog;
            SerializedProperty caps = so.FindProperty("_statCaps");
            caps.arraySize = Stats.Length;
            for (int i = 0; i < Stats.Length; i++)
            {
                caps.GetArrayElementAtIndex(i).FindPropertyRelative("Stat").intValue = (int)Stats[i].stat;
                caps.GetArrayElementAtIndex(i).FindPropertyRelative("MaxPercentBonus").floatValue = Stats[i].cap;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(content);
            return "research + " + Stats.Length + " stat caps";
        }

        // ------------------------------------------------------------------ UI

        private static string BuildPanel()
        {
            Scene scene = SceneManager.GetSceneByPath(MainMenuPath);
            bool openedHere = !scene.isLoaded;
            if (openedHere)
            {
                scene = EditorSceneManager.OpenScene(MainMenuPath, OpenSceneMode.Additive);
            }

            try
            {
                BaseWorldPresenter presenter = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    presenter = root.GetComponentInChildren<BaseWorldPresenter>(true);
                    if (presenter != null)
                    {
                        break;
                    }
                }

                if (presenter == null)
                {
                    return "BaseWorldPresenter not found in MainMenu";
                }

                Transform parent = presenter.transform;
                Transform old = parent.Find("ResearchPanel");
                if (old != null)
                {
                    Object.DestroyImmediate(old.gameObject);
                }

                ResearchPanelPresenter panel = BuildPanelObject(parent);
                var so = new SerializedObject(presenter);
                so.FindProperty("_researchPanel").objectReferenceValue = panel;
                so.ApplyModifiedPropertiesWithoutUndo();

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                return "built under " + parent.name + " + wired";
            }
            finally
            {
                if (openedHere)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private static ResearchPanelPresenter BuildPanelObject(Transform parent)
        {
            Sprite panelSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PanelSpritePath);
            Sprite white = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            Sprite knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

            RectTransform host = Rect("ResearchPanel", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            host.SetAsLastSibling();
            var view = host.gameObject.AddComponent<ResearchPanelView>();
            var presenter = host.gameObject.AddComponent<ResearchPanelPresenter>();
            RectTransform root = Rect("Root", host, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            RectTransform dim = Rect("Dim", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Image dimImage = dim.gameObject.AddComponent<Image>();
            dimImage.color = new Color(0f, 0f, 0f, 0.55f);
            var dimGroup = dim.gameObject.AddComponent<CanvasGroup>();
            var dimButton = dim.gameObject.AddComponent<Button>();
            dimButton.targetGraphic = dimImage;
            dimButton.transition = Selectable.Transition.None;

            RectTransform panel = Rect("Panel", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            panel.anchoredPosition = new Vector2(0f, -40f);
            panel.sizeDelta = new Vector2(980f, 1560f);
            Sliced(panel, panelSprite, PanelWhite, true);

            RectTransform header = Rect("Header", panel, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -124f), Vector2.zero);
            Sliced(header, panelSprite, HeaderBlue, false);
            TMP_Text title = Text("Title", header, "RESEARCH LAB", 54f, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700f, 100f), Color.white, true);

            Button close = ImageButton("CloseButton", panel, AssetDatabase.LoadAssetAtPath<Sprite>(CloseSpritePath),
                Vector2.one, new Vector2(-62f, -62f), new Vector2(100f, 100f));

            TMP_Text subtitle = Text("Subtitle", panel, "Research Center Lv 1", 30f, new Vector2(0.5f, 1f), new Vector2(0f, -160f),
                new Vector2(900f, 50f), TextDark, false);

            // Resource strip.
            RectTransform strip = Rect("Resources", panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            strip.anchoredPosition = new Vector2(0f, -232f);
            strip.sizeDelta = new Vector2(920f, 84f);
            Sliced(strip, panelSprite, SectionBlue, false);
            var stripLayout = strip.gameObject.AddComponent<HorizontalLayoutGroup>();
            stripLayout.padding = new RectOffset(14, 14, 8, 8);
            stripLayout.spacing = 6f;
            stripLayout.childControlWidth = true;
            stripLayout.childControlHeight = true;
            stripLayout.childForceExpandWidth = true;
            stripLayout.childForceExpandHeight = true;
            var resourceIcons = new Image[6];
            var resourceLabels = new TMP_Text[6];
            for (int i = 0; i < 6; i++)
            {
                RectTransform chip = Rect("Res" + i, strip, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                resourceIcons[i] = Img("Icon", chip, null, new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(56f, 56f), Color.white);
                resourceIcons[i].preserveAspect = true;
                resourceLabels[i] = Text("Amount", chip, "0", 28f, new Vector2(0f, 0.5f), new Vector2(98f, 0f), new Vector2(84f, 50f), TextDark, false);
                resourceLabels[i].alignment = TextAlignmentOptions.MidlineLeft;
            }

            // Tabs.
            var tabs = new Button[4];
            var tabImages = new Image[4];
            var tabLabels = new TMP_Text[4];
            var tabDots = new GameObject[4];
            for (int i = 0; i < 4; i++)
            {
                RectTransform tab = Rect("Tab" + i, panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
                tab.anchoredPosition = new Vector2(-345f + i * 230f, -330f);
                tab.sizeDelta = new Vector2(220f, 86f);
                tabImages[i] = Sliced(tab, panelSprite, SectionBlue, true);
                tabs[i] = tab.gameObject.AddComponent<Button>();
                tabs[i].targetGraphic = tabImages[i];
                tabLabels[i] = Text("Label", tab, "TAB", 30f, new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(206f, 70f), TextDark, false);
                Image dot = Img("Dot", tab, knob, Vector2.one, new Vector2(-14f, -14f), new Vector2(30f, 30f), new Color(0.93f, 0.2f, 0.2f));
                dot.raycastTarget = false;
                tabDots[i] = dot.gameObject;
                dot.gameObject.SetActive(false);
            }

            // Scroll list.
            RectTransform scrollRect = Rect("Scroll", panel, Vector2.zero, Vector2.one, new Vector2(30f, 200f), new Vector2(-30f, -385f));
            var scroll = scrollRect.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 30f;
            RectTransform viewport = Rect("Viewport", scrollRect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            viewport.gameObject.AddComponent<RectMask2D>();
            Image viewportHit = viewport.gameObject.AddComponent<Image>();
            viewportHit.color = new Color(1f, 1f, 1f, 0f);
            RectTransform content = Rect("Content", viewport, new Vector2(0f, 1f), Vector2.one, Vector2.zero, Vector2.zero);
            content.pivot = new Vector2(0.5f, 1f);
            var listLayout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            listLayout.padding = new RectOffset(0, 0, 6, 12);
            listLayout.spacing = 16f;
            listLayout.childControlWidth = true;
            listLayout.childControlHeight = true;
            listLayout.childForceExpandWidth = true;
            listLayout.childForceExpandHeight = false;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = content;

            ResearchNodeCardView card = BuildCard(content, panelSprite, white);

            // Footer: the building's own popup (upgrade the Research Center).
            Button building = ImageButton("BuildingButton", panel, panelSprite, new Vector2(0.5f, 0f), new Vector2(0f, 100f), new Vector2(520f, 120f));
            building.GetComponent<Image>().type = Image.Type.Sliced;
            building.GetComponent<Image>().color = ButtonBlue;
            Text("Label", building.transform, "RESEARCH CENTER", 40f, new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(480f, 100f), Color.white, true);

            var vso = new SerializedObject(view);
            vso.FindProperty("_root").objectReferenceValue = root.gameObject;
            vso.FindProperty("_dim").objectReferenceValue = dimGroup;
            vso.FindProperty("_panel").objectReferenceValue = panel;
            vso.FindProperty("_title").objectReferenceValue = title;
            vso.FindProperty("_subtitle").objectReferenceValue = subtitle;
            vso.FindProperty("_closeButton").objectReferenceValue = close;
            vso.FindProperty("_dimButton").objectReferenceValue = dimButton;
            vso.FindProperty("_buildingButton").objectReferenceValue = building;
            SetArray(vso.FindProperty("_tabs"), tabs);
            SetArray(vso.FindProperty("_tabImages"), tabImages);
            SetArray(vso.FindProperty("_tabLabels"), tabLabels);
            SetArray(vso.FindProperty("_tabDots"), tabDots);
            SetArray(vso.FindProperty("_resourceIcons"), resourceIcons);
            SetArray(vso.FindProperty("_resourceLabels"), resourceLabels);
            vso.FindProperty("_listContent").objectReferenceValue = content;
            vso.FindProperty("_scroll").objectReferenceValue = scroll;
            vso.FindProperty("_cardTemplate").objectReferenceValue = card;
            vso.ApplyModifiedPropertiesWithoutUndo();

            var pso = new SerializedObject(presenter);
            pso.FindProperty("_view").objectReferenceValue = view;
            pso.FindProperty("_coinIcon").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(CoinSpritePath);
            pso.ApplyModifiedPropertiesWithoutUndo();

            card.gameObject.SetActive(false);
            root.gameObject.SetActive(false);
            return presenter;
        }

        private static ResearchNodeCardView BuildCard(RectTransform parent, Sprite panelSprite, Sprite white)
        {
            RectTransform card = Rect("ResearchCard", parent, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            card.sizeDelta = new Vector2(920f, 270f);
            Sliced(card, panelSprite, SectionBlue, false);
            card.gameObject.AddComponent<LayoutElement>().preferredHeight = 270f;
            var view = card.gameObject.AddComponent<ResearchNodeCardView>();

            Image icon = Img("Icon", card, null, new Vector2(0f, 1f), new Vector2(100f, -100f), new Vector2(150f, 150f), Color.white);
            icon.preserveAspect = true;

            TMP_Text name = Text("Name", card, "Research", 38f, new Vector2(0f, 1f), new Vector2(430f, -40f), new Vector2(460f, 56f), TextDark, false);
            name.alignment = TextAlignmentOptions.MidlineLeft;
            TMP_Text level = Text("Level", card, "Lv 0/20", 30f, new Vector2(1f, 1f), new Vector2(-110f, -40f), new Vector2(190f, 50f), HeaderBlue, false);
            level.alignment = TextAlignmentOptions.MidlineRight;

            Image barBack = Img("LevelBar", card, white, new Vector2(0f, 1f), new Vector2(425f, -82f), new Vector2(450f, 18f), new Color(0.72f, 0.79f, 0.9f));
            barBack.type = Image.Type.Sliced;
            Image fill = Img("Fill", barBack.transform, white, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(450f, 18f), new Color(0.3f, 0.78f, 0.27f));
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = 0.3f;

            TMP_Text effect = Text("Effect", card, "Stat +0%", 28f, new Vector2(0f, 1f), new Vector2(430f, -135f), new Vector2(460f, 76f), TextDark, false);
            effect.alignment = TextAlignmentOptions.TopLeft;
            effect.textWrappingMode = TextWrappingModes.Normal;
            effect.richText = true;

            var costSlots = new GameObject[4];
            var costIcons = new Image[4];
            var costLabels = new TMP_Text[4];
            for (int i = 0; i < 4; i++)
            {
                RectTransform slot = Rect("Cost" + i, card, new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, Vector2.zero);
                slot.anchoredPosition = new Vector2(232f + i * 128f, 42f);
                slot.sizeDelta = new Vector2(124f, 52f);
                costIcons[i] = Img("Icon", slot, null, new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(46f, 46f), Color.white);
                costIcons[i].preserveAspect = true;
                costLabels[i] = Text("Amount", slot, "0", 28f, new Vector2(0f, 0.5f), new Vector2(86f, 0f), new Vector2(76f, 46f), TextDark, false);
                costLabels[i].alignment = TextAlignmentOptions.MidlineLeft;
                costSlots[i] = slot.gameObject;
            }

            RectTransform buttonRect = Rect("ResearchButton", card, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, Vector2.zero);
            buttonRect.anchoredPosition = new Vector2(-140f, -30f);
            buttonRect.sizeDelta = new Vector2(240f, 104f);
            Image buttonImage = Sliced(buttonRect, panelSprite, new Color(0.3f, 0.78f, 0.27f), true);
            var button = buttonRect.gameObject.AddComponent<Button>();
            button.targetGraphic = buttonImage;
            ColorBlock colors = button.colors;
            colors.disabledColor = Color.white; // the view tints the image itself
            button.colors = colors;
            TMP_Text buttonLabel = Text("Label", buttonRect, "RESEARCH", 32f, new Vector2(0.5f, 0.5f), new Vector2(0f, 3f), new Vector2(226f, 90f), Color.white, true);

            TMP_Text lockLabel = Text("Lock", card, "Needs ...", 22f, new Vector2(1f, 0.5f), new Vector2(-140f, 56f), new Vector2(280f, 64f), new Color(0.75f, 0.2f, 0.2f), false);
            lockLabel.enableAutoSizing = true;
            lockLabel.fontSizeMin = 16f;
            lockLabel.fontSizeMax = 22f;
            lockLabel.overflowMode = TextOverflowModes.Overflow;
            lockLabel.textWrappingMode = TextWrappingModes.Normal;

            var so = new SerializedObject(view);
            so.FindProperty("_icon").objectReferenceValue = icon;
            so.FindProperty("_name").objectReferenceValue = name;
            so.FindProperty("_level").objectReferenceValue = level;
            so.FindProperty("_levelFill").objectReferenceValue = fill;
            so.FindProperty("_effect").objectReferenceValue = effect;
            SetArray(so.FindProperty("_costSlots"), costSlots);
            SetArray(so.FindProperty("_costIcons"), costIcons);
            SetArray(so.FindProperty("_costLabels"), costLabels);
            so.FindProperty("_button").objectReferenceValue = button;
            so.FindProperty("_buttonImage").objectReferenceValue = buttonImage;
            so.FindProperty("_buttonLabel").objectReferenceValue = buttonLabel;
            so.FindProperty("_lockLabel").objectReferenceValue = lockLabel;
            so.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        // ------------------------------------------------------------------ validation

        public static string Validate()
        {
            var errors = new List<string>();
            var content = AssetDatabase.LoadAssetAtPath<MetaContentCatalog>(MetaPhase1Setup.MetaContentPath);
            ResearchCatalog catalog = content != null ? content.Research : null;
            if (catalog == null)
            {
                return "[Research Validate] ERROR no ResearchCatalog on MetaContentCatalog.";
            }

            var items = AssetDatabase.LoadAssetAtPath<MetaItemCatalog>("Assets/_Game/Data/Meta/MetaItemCatalog.asset");
            var ids = new HashSet<string>();
            foreach (ResearchNodeData node in catalog.Nodes)
            {
                if (node == null)
                {
                    errors.Add("Null node in catalog.");
                    continue;
                }

                if (string.IsNullOrEmpty(node.Id) || !ids.Add(node.Id))
                {
                    errors.Add($"Empty or duplicate research id '{node.Id}'.");
                }

                if (node.Icon == null)
                {
                    errors.Add($"{node.Id}: missing icon.");
                }

                if (node.Effects.Length == 0)
                {
                    errors.Add($"{node.Id}: no effects (it would do nothing).");
                }

                if (node.Costs.Length == 0 && node.CoinCostPerLevel == 0)
                {
                    errors.Add($"{node.Id}: free research (no cost).");
                }

                foreach (ResearchCost cost in node.Costs)
                {
                    if (items != null && !items.TryGet(cost.ItemId, out _))
                    {
                        errors.Add($"{node.Id}: cost item '{cost.ItemId}' is not in MetaItemCatalog.");
                    }
                }

                foreach (ResearchRequirement requirement in node.Requirements)
                {
                    if (requirement.Node == null)
                    {
                        errors.Add($"{node.Id}: empty requirement.");
                    }
                    else if (requirement.Level > requirement.Node.MaxLevel)
                    {
                        errors.Add($"{node.Id}: requires {requirement.Node.Id} Lv {requirement.Level} above its max.");
                    }
                }

                if (HasCycle(node, new HashSet<ResearchNodeData>()))
                {
                    errors.Add($"{node.Id}: circular research requirement.");
                }
            }

            var report = new StringBuilder("[Research Validate] ").Append(errors.Count == 0 ? "OK" : errors.Count + " error(s)");
            report.Append($" - {catalog.Nodes.Length} nodes\n");
            foreach (string e in errors)
            {
                report.Append("  ERROR ").Append(e).Append('\n');
            }

            return report.ToString();
        }

        private static bool HasCycle(ResearchNodeData node, HashSet<ResearchNodeData> path)
        {
            if (node == null)
            {
                return false;
            }

            if (!path.Add(node))
            {
                return true;
            }

            foreach (ResearchRequirement requirement in node.Requirements)
            {
                if (HasCycle(requirement.Node, path))
                {
                    return true;
                }
            }

            path.Remove(node);
            return false;
        }

        [MenuItem("AlienDefense/Meta/Validate Research Data")]
        private static void ValidateMenu()
        {
            Debug.Log(Validate());
        }

        // ------------------------------------------------------------------ debug

        [MenuItem("AlienDefense/Debug/Meta/Build Research Center Lv 1")]
        public static void DebugBuildResearchCenter()
        {
            var root = Object.FindFirstObjectByType<ApplicationCompositionRoot>();
            var profile = root != null && root.Services != null ? root.Services.PlayerProfileService : null;
            if (!Application.isPlaying || profile == null)
            {
                Debug.LogWarning("[MetaPhase2Setup] Enter Play mode from Bootstrap first.");
                return;
            }

            if (profile.GetBaseBuilding("research_center").Level < 1)
            {
                profile.SetBaseBuilding("research_center", 1, BaseBuildingState.Built, 0L, 0L, 0L);
            }

            Debug.Log("[MetaPhase2Setup] Research Center is level " + profile.GetBaseBuilding("research_center").Level);
        }

        // ------------------------------------------------------------------ helpers

        internal static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }

            return asset;
        }

        internal static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            return rect;
        }

        internal static Image Sliced(RectTransform rect, Sprite sprite, Color color, bool raycast)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        internal static Image Img(string name, Transform parent, Sprite sprite, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            RectTransform rect = Rect(name, parent, anchor, anchor, Vector2.zero, Vector2.zero);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        internal static TMP_Text Text(string name, Transform parent, string content, float size, Vector2 anchor, Vector2 position,
            Vector2 rectSize, Color color, bool shadow)
        {
            RectTransform rect = Rect(name, parent, anchor, anchor, Vector2.zero, Vector2.zero);
            rect.anchoredPosition = position;
            rect.sizeDelta = rectSize;
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            if (shadow)
            {
                var s = rect.gameObject.AddComponent<Shadow>();
                s.effectColor = new Color(0f, 0f, 0f, 0.6f);
                s.effectDistance = new Vector2(2f, -3f);
            }

            return text;
        }

        internal static Button ImageButton(string name, Transform parent, Sprite sprite, Vector2 anchor, Vector2 position, Vector2 size)
        {
            RectTransform rect = Rect(name, parent, anchor, anchor, Vector2.zero, Vector2.zero);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            return button;
        }

        internal static void SetArray<T>(SerializedProperty property, T[] values) where T : Object
        {
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
        }

        internal static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        internal static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out Color c);
            return c;
        }
    }

    /// <summary>Small SDF painter for round badge icons (same look as the Phase 1 resource icons).</summary>
    public static class MetaIconPainter
    {
        public static Sprite Paint(string path, Color main, Color dark, Func<float, float, float> symbol)
        {
            const int size = 256;
            var pixels = new Color[size * size];
            float pixel = 2f / size;
            for (int py = 0; py < size; py++)
            {
                for (int px = 0; px < size; px++)
                {
                    float x = (px + 0.5f) / size * 2f - 1f;
                    float y = (py + 0.5f) / size * 2f - 1f;
                    float badge = Mathf.Sqrt(x * x + y * y) - 0.9f;
                    if (badge > pixel)
                    {
                        pixels[py * size + px] = Color.clear;
                        continue;
                    }

                    float r = Mathf.Sqrt(x * x + y * y);
                    Color c = Color.Lerp(main, dark, Mathf.SmoothStep(0.15f, 0.95f, r + y * 0.25f));
                    c = Color.Lerp(c, dark * 0.6f, Coverage(Mathf.Abs(badge + 0.04f) - 0.04f, pixel));
                    float gloss = (Mathf.Sqrt(x * x / (0.62f * 0.62f) + (y - 0.45f) * (y - 0.45f) / (0.32f * 0.32f)) - 1f) * 0.32f;
                    c = Color.Lerp(c, Color.white, Coverage(gloss, pixel * 6f) * 0.22f);
                    float s = symbol(x, y);
                    c = Color.Lerp(c, dark * 0.45f, Coverage(s - 0.075f, pixel));
                    c = Color.Lerp(c, Color.Lerp(Color.white, main, 0.25f + 0.25f * Mathf.Clamp01(-y)), Coverage(s, pixel));
                    c.a = Coverage(badge, pixel);
                    pixels[py * size + px] = c;
                }
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.SetPixels(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = 256;
            TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.format = TextureImporterFormat.ASTC_4x4;
            android.maxTextureSize = 256;
            android.compressionQuality = 100;
            importer.SetPlatformTextureSettings(android);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>UFO dish with a downward beam.</summary>
        public static float Beam(float x, float y)
        {
            float dish = (Mathf.Sqrt(x * x / (0.5f * 0.5f) + (y - 0.32f) * (y - 0.32f) / (0.16f * 0.16f)) - 1f) * 0.16f;
            float dome = Mathf.Max(Mathf.Sqrt(x * x + (y - 0.42f) * (y - 0.42f)) - 0.2f, 0.36f - y);
            float beamHalf = Mathf.Lerp(0.12f, 0.42f, Mathf.InverseLerp(0.2f, -0.62f, y));
            float beam = Mathf.Max(Mathf.Abs(x) - beamHalf, Mathf.Max(y - 0.18f, -0.62f - y));
            return Mathf.Min(Mathf.Min(dish, dome), beam + 0.04f);
        }

        /// <summary>Three concentric rings.</summary>
        public static float Rings(float x, float y)
        {
            float r = Mathf.Sqrt(x * x + y * y);
            float d = Mathf.Abs(r - 0.6f) - 0.06f;
            d = Mathf.Min(d, Mathf.Abs(r - 0.38f) - 0.06f);
            return Mathf.Min(d, r - 0.14f);
        }

        /// <summary>Crosshair.</summary>
        public static float Crosshair(float x, float y)
        {
            float r = Mathf.Sqrt(x * x + y * y);
            float ring = Mathf.Abs(r - 0.42f) - 0.07f;
            float barH = Mathf.Max(Mathf.Abs(y) - 0.05f, Mathf.Abs(x) - 0.66f);
            float barV = Mathf.Max(Mathf.Abs(x) - 0.05f, Mathf.Abs(y) - 0.66f);
            float gap = 0.16f - r;
            return Mathf.Min(ring, Mathf.Max(Mathf.Min(barH, barV), gap));
        }

        private static float Coverage(float distance, float pixel) => Mathf.Clamp01(0.5f - distance / pixel);
    }
}
