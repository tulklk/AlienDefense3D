using System.Collections.Generic;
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
    /// <summary>Rebuilds the main-menu Daily Check-in and VIP popups on the shared Alien Sci-Fi kit (replaces the small
    /// grey placeholder popups made by MainMenuSceneScaffolder). Same view components and presenter wiring
    /// (MainMenuRewardsPresenter._dailyRewardPanel / _vipPanel), so all data still comes from DailyRewardCalculator,
    /// the profile and VipService. Adds the MenuModalQueue on the menu Canvas: one popup at a time.
    /// Idempotent: the old panels are removed and rebuilt at the same place. Rerun after the scaffolder.</summary>
    public static class MenuPopupsBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string CoinIcon = "Assets/_Game/Art/Sprite/MainMenu/Avatar/coinicon.png";
        private const string GemIcon = "Assets/_Game/Art/Sprite/MainMenu/Avatar/diamondicon.png";
        private const string DailyArt = "Assets/_Game/Art/Sprite/MainMenu/Event/daily.png";
        private const string VipArt = "Assets/_Game/Art/Sprite/MainMenu/Event/vip.png";
        private const string ChestArt = "Assets/_Game/Art/Sprite/MainMenu/Reward/chest.png";
        private const string TickArt = "Assets/_Game/Art/Sprite/MainMenu/Reward/tick-icon.png";

        [MenuItem("AlienDefense/UI Kit/Build Menu Popups (Daily Check-in, VIP)")]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(Build(true));
        }

        public static string Build(bool save)
        {
            if (EditorSceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var presenter = Object.FindFirstObjectByType<MainMenuRewardsPresenter>(FindObjectsInactive.Include);
            GameObject canvasGo = GameObject.Find("Canvas");
            if (presenter == null || canvasGo == null) return "[MenuPopups] MainMenuRewardsPresenter or Canvas not found";
            Transform canvas = canvasGo.transform;
            MenuModalQueue queue = canvas.GetComponent<MenuModalQueue>();
            if (queue == null) queue = canvas.gameObject.AddComponent<MenuModalQueue>();

            int dailySibling = Remove<DailyRewardPanelView>(canvas.childCount - 1);
            int vipSibling = Remove<VipPanelView>(dailySibling + 1);

            DailyRewardPanelView daily = BuildDaily(canvas, queue);
            daily.transform.SetSiblingIndex(Mathf.Min(dailySibling, canvas.childCount - 1));
            VipPanelView vip = BuildVip(canvas, queue);
            vip.transform.SetSiblingIndex(Mathf.Min(vipSibling, canvas.childCount - 1));

            SetSerialized(presenter, "_dailyRewardPanel", daily);
            SetSerialized(presenter, "_vipPanel", vip);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            if (save) EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            return "[MenuPopups] rebuilt DailyRewardPanel + VipPanel on the UI kit, modal queue on Canvas";
        }

        private static int Remove<T>(int fallback) where T : Component
        {
            int sibling = fallback;
            foreach (T v in Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                sibling = v.transform.GetSiblingIndex();
                Object.DestroyImmediate(v.gameObject);
            }

            return sibling;
        }

        // ------------------------------------------------------------------ Daily Check-in

        private static DailyRewardPanelView BuildDaily(Transform canvas, MenuModalQueue queue)
        {
            Popup p = BuildPopup(canvas, "DailyRewardPanel", "DAILY CHECK-IN", new Vector2(920f, 1320f), "Kit_Panel", "Kit_Header_Orange", queue);
            Transform w = p.Window;

            Glow(w, "GiftGlow", "Kit_GlowGold", new Vector2(-330f, 470f), 300f, false);
            Image gift = Image(w, "Gift", Art(DailyArt), null, false);
            Center(gift.rectTransform, new Vector2(-330f, 470f), new Vector2(210f, 210f));

            TextMeshProUGUI subtitle = Text(w, "Subtitle", "Sign in every day - the reward grows until Day 7!", 34f, TextSoft, TextAlignmentOptions.Left, "Fredoka_Subtitle");
            Center(subtitle.rectTransform, new Vector2(90f, 490f), new Vector2(560f, 110f));
            Image streakPill = Image(w, "StreakPill", Kit("Kit_Capsule"));
            Center(streakPill.rectTransform, new Vector2(90f, 405f), new Vector2(300f, 76f));
            TextMeshProUGUI streak = Text(streakPill.transform, "StreakDay", "Day 1/7", 36f, GoldText, TextAlignmentOptions.Center, "Fredoka_HUD");
            Stretch(streak.rectTransform, 12f, 6f, 12f, 6f);

            Image well = Image(w, "DaysWell", Kit("Kit_PanelInsetDark"));
            Center(well.rectTransform, new Vector2(0f, 20f), new Vector2(840f, 690f));

            var cells = new List<DailyRewardPanelView.DayCell>();
            Vector2[] pos =
            {
                new Vector2(-306f, 170f), new Vector2(-102f, 170f), new Vector2(102f, 170f), new Vector2(306f, 170f),
                new Vector2(-306f, -155f), new Vector2(-102f, -155f), new Vector2(204f, -155f),
            };
            for (int i = 0; i < 7; i++)
            {
                bool big = i == 6;
                cells.Add(DayCell(well.transform, i + 1, pos[i], big ? new Vector2(388f, 290f) : new Vector2(188f, 290f), big));
            }

            TextMeshProUGUI preview = Text(w, "RewardPreview", "+20 Coin", 34f, White, TextAlignmentOptions.Center, "Fredoka_Subtitle");
            Center(preview.rectTransform, new Vector2(0f, -385f), new Vector2(760f, 60f));
            Button claim = Button(w, "ClaimButton", "Kit_Button_Green", "CLAIM", 56f, new Vector2(540f, 150f), out TextMeshProUGUI claimLabel);
            Center((RectTransform)claim.transform, new Vector2(0f, -510f), new Vector2(540f, 150f));

            var view = p.Root.gameObject.AddComponent<DailyRewardPanelView>();
            var so = new SerializedObject(view);
            so.FindProperty("_streakDayText").objectReferenceValue = streak;
            so.FindProperty("_rewardPreviewText").objectReferenceValue = preview;
            so.FindProperty("_claimButton").objectReferenceValue = claim;
            so.FindProperty("_claimButtonLabel").objectReferenceValue = claimLabel;
            so.FindProperty("_closeButton").objectReferenceValue = p.Close;
            so.FindProperty("_frameUpcoming").objectReferenceValue = Kit("Kit_Card_Rare");
            so.FindProperty("_frameToday").objectReferenceValue = Kit("Kit_Card_Legendary");
            so.FindProperty("_frameClaimed").objectReferenceValue = Kit("Kit_Card_Uncommon");
            so.FindProperty("_claimButtonImage").objectReferenceValue = claim.GetComponent<Image>();
            so.FindProperty("_claimSprite").objectReferenceValue = Kit("Kit_Button_Green");
            so.FindProperty("_claimedSprite").objectReferenceValue = Kit("Kit_Button_Gray");
            so.FindProperty("_modal").objectReferenceValue = p.Modal;
            SerializedProperty days = so.FindProperty("_days");
            days.arraySize = cells.Count;
            for (int i = 0; i < cells.Count; i++)
            {
                SerializedProperty d = days.GetArrayElementAtIndex(i);
                d.FindPropertyRelative("Frame").objectReferenceValue = cells[i].Frame;
                d.FindPropertyRelative("DayLabel").objectReferenceValue = cells[i].DayLabel;
                d.FindPropertyRelative("CoinText").objectReferenceValue = cells[i].CoinText;
                d.FindPropertyRelative("GemGroup").objectReferenceValue = cells[i].GemGroup;
                d.FindPropertyRelative("GemText").objectReferenceValue = cells[i].GemText;
                d.FindPropertyRelative("Check").objectReferenceValue = cells[i].Check;
                d.FindPropertyRelative("TodayGlow").objectReferenceValue = cells[i].TodayGlow;
                d.FindPropertyRelative("Group").objectReferenceValue = cells[i].Group;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        private static DailyRewardPanelView.DayCell DayCell(Transform parent, int day, Vector2 position, Vector2 size, bool big)
        {
            RectTransform root = Center(Node(parent, "Day" + day), position, size);
            var group = root.gameObject.AddComponent<CanvasGroup>();
            Image glow = Glow(root, "TodayGlow", "Kit_GlowGold", Vector2.zero, size.x * 1.35f, true);
            glow.rectTransform.sizeDelta = new Vector2(size.x * 1.35f, size.y * 1.25f);
            Image frame = Image(root, "Frame", Kit("Kit_Card_Rare"));
            Stretch(frame.rectTransform);
            TextMeshProUGUI label = Text(root, "DayLabel", "Day " + day, 32f, White, TextAlignmentOptions.Center, "Fredoka_Button");
            Place(label.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(size.x - 20f, 50f));
            Image icon = Image(root, "Icon", Art(big ? ChestArt : CoinIcon), null, false);
            Center(icon.rectTransform, new Vector2(0f, 6f), big ? new Vector2(170f, 150f) : new Vector2(104f, 104f));
            TextMeshProUGUI coins = Text(root, "Coins", "20", 38f, GoldText, TextAlignmentOptions.Center, "Fredoka_HUD");
            Place(coins.rectTransform, new Vector2(0.5f, 0f), new Vector2(big ? -40f : 0f, 40f), new Vector2(big ? 180f : size.x - 16f, 52f));
            RectTransform gem = Place(Node(root, "GemGroup"), new Vector2(0.5f, 0f), new Vector2(big ? 110f : 0f, big ? 40f : 92f), new Vector2(150f, 48f));
            Image gemIcon = Image(gem, "GemIcon", Art(GemIcon), null, false);
            Center(gemIcon.rectTransform, new Vector2(-38f, 0f), new Vector2(46f, 46f));
            TextMeshProUGUI gemText = Text(gem, "GemText", "+5", 32f, new Color(0.95f, 0.7f, 1f, 1f), TextAlignmentOptions.Left, "Fredoka_HUD");
            Center(gemText.rectTransform, new Vector2(28f, 0f), new Vector2(90f, 46f));
            Image check = Image(root, "Check", Art(TickArt), null, false);
            Center(check.rectTransform, new Vector2(size.x * 0.28f, size.y * 0.3f), new Vector2(80f, 64f));
            return new DailyRewardPanelView.DayCell
            {
                Frame = frame, DayLabel = label, CoinText = coins, GemGroup = gem.gameObject, GemText = gemText,
                Check = check.gameObject, TodayGlow = glow.gameObject, Group = group,
            };
        }

        // ------------------------------------------------------------------ VIP

        private static VipPanelView BuildVip(Transform canvas, MenuModalQueue queue)
        {
            Popup p = BuildPopup(canvas, "VipPanel", "VIP PRIVILEGES", new Vector2(920f, 1400f), "Kit_PanelPurple", "Kit_Header_Orange", queue);
            Transform w = p.Window;
            Glow(w, "BadgeGlow", "Kit_GlowGold", new Vector2(0f, 455f), 420f, true);
            Image badge = Image(w, "VipBadge", Art(VipArt), null, false);
            Center(badge.rectTransform, new Vector2(0f, 455f), new Vector2(240f, 240f));
            Image tierPill = Image(w, "CurrentTierPill", Kit("Kit_Capsule"));
            Center(tierPill.rectTransform, new Vector2(0f, 300f), new Vector2(420f, 80f));
            TextMeshProUGUI current = Text(tierPill.transform, "CurrentTier", "No VIP", 38f, GoldText, TextAlignmentOptions.Center, "Fredoka_HUD");
            Stretch(current.rectTransform, 16f, 6f, 16f, 6f);
            TextMeshProUGUI subtitle = Text(w, "Subtitle", "One-time Gem purchase. Every victory pays more coins - forever.", 32f, TextSoft, TextAlignmentOptions.Center, "Fredoka_Subtitle");
            Center(subtitle.rectTransform, new Vector2(0f, 215f), new Vector2(780f, 80f));

            var view = p.Root.gameObject.AddComponent<VipPanelView>();
            var so = new SerializedObject(view);
            so.FindProperty("_currentTierText").objectReferenceValue = current;
            so.FindProperty("_closeButton").objectReferenceValue = p.Close;
            so.FindProperty("_modal").objectReferenceValue = p.Modal;
            SerializedProperty rows = so.FindProperty("_tierRows");
            rows.arraySize = 3;
            for (int i = 0; i < 3; i++)
            {
                float y = 60f - i * 225f;
                Image row = Image(w, "TierRow" + (i + 1), Kit("Kit_PanelInset"));
                Center(row.rectTransform, new Vector2(0f, y), new Vector2(820f, 200f));
                Image tierBadge = Image(row.transform, "TierBadge", Kit(i == 2 ? "Kit_Header_Orange" : "Kit_Header_Purple"));
                Place(tierBadge.rectTransform, new Vector2(0f, 0.5f), new Vector2(118f, 0f), new Vector2(190f, 104f));
                TextMeshProUGUI tierLabel = Text(tierBadge.transform, "Label", "VIP " + (i + 1), 44f, White, TextAlignmentOptions.Center, "Fredoka_Title");
                Stretch(tierLabel.rectTransform, 10f, 12f, 10f, 6f);
                TextMeshProUGUI bonus = Text(row.transform, "Bonus", "+10% coins from every victory", 34f, White, TextAlignmentOptions.Left, "Fredoka_Subtitle");
                Place(bonus.rectTransform, new Vector2(0f, 0.5f), new Vector2(370f, 0f), new Vector2(300f, 150f));
                Button buy = Button(row.transform, "BuyButton", "Kit_Button_Gold", "", 40f, new Vector2(230f, 124f), out TextMeshProUGUI buyLabel);
                Place((RectTransform)buy.transform, new Vector2(1f, 0.5f), new Vector2(-135f, 0f), new Vector2(230f, 124f));
                Object.DestroyImmediate(buyLabel.gameObject);
                Image gem = Image(buy.transform, "GemIcon", Art(GemIcon), null, false);
                Center(gem.rectTransform, new Vector2(-62f, 8f), new Vector2(58f, 58f));
                TextMeshProUGUI cost = Text(buy.transform, "Cost", "100", 44f, White, TextAlignmentOptions.Left, "Fredoka_Button");
                Center(cost.rectTransform, new Vector2(30f, 8f), new Vector2(120f, 70f));
                RectTransform owned = Place(Node(row.transform, "Owned"), new Vector2(1f, 0.5f), new Vector2(-135f, 0f), new Vector2(230f, 110f));
                Image ownedBg = Image(owned, "Bg", Kit("Kit_Tab_Active"));
                Stretch(ownedBg.rectTransform);
                TextMeshProUGUI ownedText = Text(owned, "Label", "OWNED", 38f, White, TextAlignmentOptions.Center, "Fredoka_Button");
                Stretch(ownedText.rectTransform, 50f, 8f, 10f, 6f);
                Image tick = Image(owned, "Tick", Art(TickArt), null, false);
                Center(tick.rectTransform, new Vector2(-78f, 6f), new Vector2(56f, 46f));
                owned.gameObject.SetActive(false);
                SerializedProperty r = rows.GetArrayElementAtIndex(i);
                r.FindPropertyRelative("CostText").objectReferenceValue = cost;
                r.FindPropertyRelative("BonusText").objectReferenceValue = bonus;
                r.FindPropertyRelative("BuyButton").objectReferenceValue = buy;
                r.FindPropertyRelative("OwnedLabel").objectReferenceValue = owned.gameObject;
            }

            TextMeshProUGUI note = Text(w, "Note", "Higher tiers replace lower ones. Paid with Gems earned in game.", 28f, TextSoft, TextAlignmentOptions.Center, "Fredoka_SmallLabel");
            Center(note.rectTransform, new Vector2(0f, -560f), new Vector2(780f, 60f));
            so.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }
    }
}
