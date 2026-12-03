using AlienDefense.Meta;
using AlienDefense.UI;
using AlienDefense.UI.Kit;
using AlienDefense.UI.MainMenu;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static AlienDefense.EditorTools.MenuUi.MenuUiFactory;

namespace AlienDefense.EditorTools.MenuUi
{
    /// <summary>Builds the main-menu Completion Rewards popup (scrollable list of every campaign level with its Clear /
    /// 50%+ HP / Perfect chests) on the shared UI kit, adds CompletionRewardsPresenter next to MainMenuPresenter and
    /// points left-rail slot 2 at it (chest icon). Data + claiming come from the existing ObjectiveRewardService via
    /// MainMenuLevelSelectionPresenter. Lifts the reward reveal overlay above the popup. Idempotent.</summary>
    public static class CompletionRewardsBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string ChestArt = "Assets/_Game/Art/Sprite/MainMenu/Reward/chest.png";
        private const string ChestOpenArt = "Assets/_Game/Art/Sprite/MainMenu/Reward/openchest.png";
        private const string TickArt = "Assets/_Game/Art/Sprite/MainMenu/Reward/tick-icon.png";
        private const string MysteryArt = "Assets/_Game/Art/Sprite/MainMenu/Reward/mysteryitem.png";
        private const string LockArt = "Assets/_Game/Art/Sprite/MainMenu/Level/LockIcon.png";
        private const string CoinIcon = "Assets/_Game/Art/Sprite/MainMenu/Avatar/coinicon.png";
        private const string GemIcon = "Assets/_Game/Art/Sprite/MainMenu/Avatar/diamondicon.png";
        private const string PanelName = "CompletionRewardsPanel";
        private const int OverlaySortingOrder = 450; // reward reveal above every popup

        private static readonly Vector2 RowSize = new Vector2(900f, 340f);
        private static readonly Vector2 CellSize = new Vector2(206f, 312f);
        private static readonly string[] ChestLabels = { "Clear", "50%+ HP", "Perfect" };

        [MenuItem("AlienDefense/UI Kit/Build Completion Rewards Screen")]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(Build(true));
        }

        public static string Build(bool save)
        {
            if (EditorSceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var menuPresenter = Object.FindFirstObjectByType<MainMenuPresenter>(FindObjectsInactive.Include);
            var levelSelection = Object.FindFirstObjectByType<MainMenuLevelSelectionPresenter>(FindObjectsInactive.Include);
            GameObject canvasGo = GameObject.Find("Canvas");
            if (menuPresenter == null || levelSelection == null || canvasGo == null) return "[CompletionRewards] MainMenuPresenter / level selection / Canvas not found";
            Transform canvas = canvasGo.transform;
            MenuModalQueue queue = canvas.GetComponent<MenuModalQueue>();
            if (queue == null) queue = canvas.gameObject.AddComponent<MenuModalQueue>();

            foreach (CompletionRewardsPanelView old in Object.FindObjectsByType<CompletionRewardsPanelView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Object.DestroyImmediate(old.gameObject);
            }

            CompletionRewardsPanelView view = BuildPanel(canvas, queue);

            CompletionRewardsPresenter presenter = menuPresenter.GetComponent<CompletionRewardsPresenter>();
            if (presenter == null) presenter = menuPresenter.gameObject.AddComponent<CompletionRewardsPresenter>();
            var catalog = new SerializedObject(levelSelection).FindProperty("_metaItemCatalog").objectReferenceValue as MetaItemCatalog;
            var pso = new SerializedObject(presenter);
            pso.FindProperty("_view").objectReferenceValue = view;
            pso.FindProperty("_itemCatalog").objectReferenceValue = catalog;
            pso.FindProperty("_mysteryIcon").objectReferenceValue = Art(MysteryArt);
            pso.FindProperty("_coinsIcon").objectReferenceValue = Art(CoinIcon);
            pso.FindProperty("_gemsIcon").objectReferenceValue = Art(GemIcon);
            pso.ApplyModifiedPropertiesWithoutUndo();
            SetSerialized(menuPresenter, "_completionRewardsPresenter", presenter);

            string rail = PointRailButton(menuPresenter);
            string overlay = LiftRewardOverlay();

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            if (save) EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            return "[CompletionRewards] built " + PanelName + ", presenter wired, " + rail + ", " + overlay +
                   (catalog == null ? " (WARNING: no MetaItemCatalog on the level selection presenter)" : "");
        }

        // ------------------------------------------------------------------ panel

        private static CompletionRewardsPanelView BuildPanel(Transform canvas, MenuModalQueue queue)
        {
            Popup p = BuildPopup(canvas, PanelName, "COMPLETION REWARDS", new Vector2(1010f, 1960f), "Kit_Panel", "Kit_Header_Orange", queue, -10f);
            RectTransform w = p.Window;
            // the header text is long: widen the header a bit
            RectTransform header = (RectTransform)p.Title.transform.parent;
            header.sizeDelta = new Vector2(780f, header.sizeDelta.y);
            p.Title.fontSizeMax = 54f;

            TextMeshProUGUI hint = Text(w, "Hint", "Win levels to fill their chests. Each chest can be claimed once.", 32f, TextSoft, TextAlignmentOptions.Center, "Fredoka_Subtitle");
            Place(hint.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(900f, 52f));

            Image summaryPill = Image(w, "SummaryPill", Kit("Kit_Capsule"));
            Place(summaryPill.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -238f), new Vector2(760f, 70f));
            TextMeshProUGUI summary = Text(summaryPill.transform, "Summary", "Chests claimed 0/0", 34f, White, TextAlignmentOptions.Center, "Fredoka_HUD");
            Stretch(summary.rectTransform, 24f, 6f, 24f, 6f);

            // scroll area
            Image well = Image(w, "ListWell", Kit("Kit_PanelInsetDark"));
            Stretch(well.rectTransform, 28f, 34f, 28f, 290f);
            RectTransform viewport = Stretch(Node(well.transform, "Viewport"), 12f, 14f, 12f, 14f);
            viewport.gameObject.AddComponent<RectMask2D>();
            Image hit = viewport.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f); // raycast target for drag-scrolling between rows
            RectTransform content = Node(viewport, "Content");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, 400f);
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            layout.spacing = 18f;
            layout.padding = new RectOffset(0, 0, 14, 24);
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = well.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 40f;
            scroll.decelerationRate = 0.12f;

            CompletionRewardRowView template = BuildRow(content);
            template.gameObject.SetActive(false);

            var view = p.Root.gameObject.AddComponent<CompletionRewardsPanelView>();
            var so = new SerializedObject(view);
            so.FindProperty("_modal").objectReferenceValue = p.Modal;
            so.FindProperty("_closeButton").objectReferenceValue = p.Close;
            so.FindProperty("_scroll").objectReferenceValue = scroll;
            so.FindProperty("_content").objectReferenceValue = content;
            so.FindProperty("_rowTemplate").objectReferenceValue = template;
            so.FindProperty("_summaryText").objectReferenceValue = summary;
            so.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        private static CompletionRewardRowView BuildRow(RectTransform content)
        {
            Image bg = Image(content, "RowTemplate", Kit("Kit_PanelInset"));
            RectTransform row = bg.rectTransform;
            row.anchorMin = row.anchorMax = new Vector2(0.5f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.sizeDelta = RowSize;

            // --- left: level thumbnail + title + status
            Image frame = Image(row, "PreviewFrame", Kit("Kit_Card_Rare"), null, true, true);
            Center(frame.rectTransform, new Vector2(-322f, 46f), new Vector2(236f, 184f));
            var previewButton = frame.gameObject.AddComponent<Button>();
            previewButton.targetGraphic = frame;
            frame.gameObject.AddComponent<AlienDefense.UI.Kit.UiPressScale>();
            RectTransform mask = Stretch(Node(frame.transform, "Mask"), 12f, 16f, 12f, 12f);
            mask.gameObject.AddComponent<RectMask2D>();
            Image preview = Image(mask, "Preview", null, null, false);
            Stretch(preview.rectTransform);
            preview.preserveAspect = false;
            TextMeshProUGUI fallback = Text(mask, "Number", "2", 90f, new Color(1f, 1f, 1f, 0.85f), TextAlignmentOptions.Center, "Fredoka_Title");
            Stretch(fallback.rectTransform);
            Image lockIcon = Image(frame.transform, "Lock", Art(LockArt), null, false);
            Center(lockIcon.rectTransform, new Vector2(0f, 4f), new Vector2(84f, 84f));

            TextMeshProUGUI title = Text(row, "Title", "Level 2", 44f, White, TextAlignmentOptions.Center, "Fredoka_Title");
            Center(title.rectTransform, new Vector2(-322f, -88f), new Vector2(250f, 56f));
            TextMeshProUGUI status = Text(row, "Status", "Not completed", 26f, TextSoft, TextAlignmentOptions.Center, "Fredoka_SmallLabel");
            Center(status.rectTransform, new Vector2(-322f, -136f), new Vector2(256f, 50f));

            Image badge = Image(row, "CurrentBadge", Kit("Kit_Ribbon"));
            Center(badge.rectTransform, new Vector2(-322f, 150f), new Vector2(200f, 56f));
            TextMeshProUGUI badgeText = Text(badge.transform, "Label", "CURRENT", 28f, White, TextAlignmentOptions.Center, "Fredoka_Button");
            Stretch(badgeText.rectTransform, 16f, 8f, 16f, 4f);

            // --- right: three chests
            var cells = new CompletionRewardRowView.ChestCell[3];
            for (int i = 0; i < 3; i++)
            {
                cells[i] = BuildChestCell(row, i, new Vector2(-84f + i * (CellSize.x + 9f), 0f));
            }

            var view = bg.gameObject.AddComponent<CompletionRewardRowView>();
            var so = new SerializedObject(view);
            so.FindProperty("_background").objectReferenceValue = bg;
            so.FindProperty("_preview").objectReferenceValue = preview;
            so.FindProperty("_previewFallbackText").objectReferenceValue = fallback;
            so.FindProperty("_previewLock").objectReferenceValue = lockIcon.gameObject;
            so.FindProperty("_previewButton").objectReferenceValue = previewButton;
            so.FindProperty("_title").objectReferenceValue = title;
            so.FindProperty("_status").objectReferenceValue = status;
            so.FindProperty("_currentBadge").objectReferenceValue = badge.gameObject;
            so.FindProperty("_chestClosed").objectReferenceValue = Art(ChestArt);
            so.FindProperty("_chestOpen").objectReferenceValue = Art(ChestOpenArt);
            so.FindProperty("_frameIdle").objectReferenceValue = Kit("Kit_Card_Common");
            so.FindProperty("_frameClaimable").objectReferenceValue = Kit("Kit_Card_Legendary");
            so.FindProperty("_frameLocked").objectReferenceValue = Kit("Kit_Card_Locked");
            so.FindProperty("_rowNormal").objectReferenceValue = Kit("Kit_PanelInset");
            so.FindProperty("_rowCurrent").objectReferenceValue = Kit("Kit_Card_Selected");
            SerializedProperty arr = so.FindProperty("_chests");
            arr.arraySize = 3;
            for (int i = 0; i < 3; i++)
            {
                SerializedProperty c = arr.GetArrayElementAtIndex(i);
                c.FindPropertyRelative("Group").objectReferenceValue = cells[i].Group;
                c.FindPropertyRelative("Frame").objectReferenceValue = cells[i].Frame;
                c.FindPropertyRelative("Chest").objectReferenceValue = cells[i].Chest;
                c.FindPropertyRelative("Glow").objectReferenceValue = cells[i].Glow;
                c.FindPropertyRelative("LockIcon").objectReferenceValue = cells[i].LockIcon;
                c.FindPropertyRelative("Check").objectReferenceValue = cells[i].Check;
                c.FindPropertyRelative("ClaimButton").objectReferenceValue = cells[i].ClaimButton;
                c.FindPropertyRelative("StateText").objectReferenceValue = cells[i].StateText;
                SerializedProperty icons = c.FindPropertyRelative("RewardIcons");
                SerializedProperty amounts = c.FindPropertyRelative("RewardAmounts");
                icons.arraySize = cells[i].RewardIcons.Length;
                amounts.arraySize = cells[i].RewardAmounts.Length;
                for (int r = 0; r < cells[i].RewardIcons.Length; r++)
                {
                    icons.GetArrayElementAtIndex(r).objectReferenceValue = cells[i].RewardIcons[r];
                    amounts.GetArrayElementAtIndex(r).objectReferenceValue = cells[i].RewardAmounts[r];
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        private static CompletionRewardRowView.ChestCell BuildChestCell(RectTransform row, int index, Vector2 position)
        {
            Image frame = Image(row, "Chest_" + ChestLabels[index].Replace("%+ ", "").Replace(" ", ""), Kit("Kit_Card_Common"));
            Center(frame.rectTransform, position, CellSize);
            var group = frame.gameObject.AddComponent<CanvasGroup>();

            TextMeshProUGUI label = Text(frame.transform, "Label", ChestLabels[index], 30f, White, TextAlignmentOptions.Center, "Fredoka_Subtitle");
            Center(label.rectTransform, new Vector2(0f, 122f), new Vector2(180f, 44f));

            Image glow = Glow(frame.transform, "Glow", "Kit_GlowGold", new Vector2(0f, 48f), 210f, true);
            Image chest = Image(frame.transform, "Chest", Art(ChestArt), null, false);
            Center(chest.rectTransform, new Vector2(0f, 48f), new Vector2(128f, 112f));
            Image lockIcon = Image(frame.transform, "Lock", Art(LockArt), null, false);
            Center(lockIcon.rectTransform, new Vector2(0f, 40f), new Vector2(64f, 64f));
            Image check = Image(frame.transform, "Check", Art(TickArt), null, false);
            Center(check.rectTransform, new Vector2(58f, 12f), new Vector2(58f, 58f));

            RectTransform rewards = Center(Node(frame.transform, "Rewards"), new Vector2(0f, -38f), new Vector2(190f, 76f));
            var h = rewards.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = h.childControlHeight = false;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            h.spacing = 4f;
            var icons = new Image[3];
            var amounts = new TMP_Text[3];
            for (int r = 0; r < 3; r++)
            {
                RectTransform slot = Node(rewards, "Reward_" + r);
                slot.sizeDelta = new Vector2(58f, 76f);
                icons[r] = Image(slot, "Icon", null, null, false);
                Center(icons[r].rectTransform, new Vector2(0f, 10f), new Vector2(52f, 52f));
                TextMeshProUGUI amount = Text(slot, "Amount", "x1", 22f, White, TextAlignmentOptions.Center, "Fredoka_SmallLabel");
                Center(amount.rectTransform, new Vector2(0f, -26f), new Vector2(66f, 28f));
                amounts[r] = amount;
            }

            Button claim = Button(frame.transform, "ClaimButton", "Kit_Button_Green", "CLAIM", 34f, new Vector2(176f, 76f), out _);
            Center((RectTransform)claim.transform, new Vector2(0f, -114f), new Vector2(176f, 76f));
            TextMeshProUGUI state = Text(frame.transform, "State", "Not achieved", 26f, TextSoft, TextAlignmentOptions.Center, "Fredoka_SmallLabel");
            Center(state.rectTransform, new Vector2(0f, -112f), new Vector2(186f, 48f));

            return new CompletionRewardRowView.ChestCell
            {
                Group = group,
                Frame = frame,
                Chest = chest,
                Glow = glow.gameObject,
                LockIcon = lockIcon.gameObject,
                Check = check.gameObject,
                RewardIcons = icons,
                RewardAmounts = amounts,
                ClaimButton = claim,
                StateText = state,
            };
        }

        // ------------------------------------------------------------------ rail + overlay

        private static string PointRailButton(MainMenuPresenter menuPresenter)
        {
            var viewProp = new SerializedObject(menuPresenter).FindProperty("_view").objectReferenceValue as MainMenuView;
            if (viewProp == null || viewProp.LeftFeatureButtons.Length < 2 || viewProp.LeftFeatureButtons[1] == null) return "rail slot 2 not found";
            FeatureButtonView button = viewProp.LeftFeatureButtons[1];
            Transform icon = button.transform.Find("Icon");
            if (icon != null && icon.TryGetComponent(out Image img))
            {
                img.sprite = Art(ChestArt);
                img.preserveAspect = true;
            }

            return "rail slot 2 = chest icon";
        }

        private static string LiftRewardOverlay()
        {
            var overlay = Object.FindFirstObjectByType<ObjectiveRewardOverlayView>(FindObjectsInactive.Include);
            if (overlay == null) return "no reward overlay";
            MakeOverlayCanvas(overlay.gameObject, OverlaySortingOrder);
            return "reward overlay sorting " + OverlaySortingOrder;
        }
    }
}
