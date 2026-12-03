using AlienDefense.UI;
using AlienDefense.UI.Kit;
using AlienDefense.UI.MainMenu;
using AlienDefense.UI.Shop;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static AlienDefense.EditorTools.MenuUi.MenuUiFactory;

namespace AlienDefense.EditorTools.MenuUi
{
    /// <summary>Builds the main-menu Deals hub popup (6 tiles in DealsHubPresenter.Tile order) on the shared UI kit,
    /// adds DealsHubPresenter next to MainMenuPresenter (wired to the rewards presenter, menu shell and Shop
    /// presenter) and lets the right-rail "deals" button open it. Idempotent.</summary>
    public static class DealsHubBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string PanelName = "DealsHubPanel";
        private const string ClockArt = "Assets/_Game/Art/UI/Shop/T_Shop_Clock.png";
        private const string LockArt = "Assets/_Game/Art/Sprite/MainMenu/Level/LockIcon.png";

        private struct TileSpec
        {
            public string Name, Art, Frame, Glow, Button;
        }

        private static readonly TileSpec[] Tiles =
        {
            new TileSpec { Name = "DailyCheckIn", Art = "Assets/_Game/Art/Sprite/MainMenu/Event/daily.png", Frame = "Kit_Card_Uncommon", Glow = "Kit_Glow", Button = "Kit_Button_Green" },
            new TileSpec { Name = "VipTiers", Art = "Assets/_Game/Art/Sprite/MainMenu/Event/vip.png", Frame = "Kit_Card_Epic", Glow = "Kit_GlowGold", Button = "Kit_Button_Purple" },
            new TileSpec { Name = "LimitedOffers", Art = "Assets/_Game/Art/Sprite/MainMenu/Event/uudai.png", Frame = "Kit_Card_Legendary", Glow = "Kit_GlowGold", Button = "Kit_Button_Gold" },
            new TileSpec { Name = "CampaignPacks", Art = "Assets/_Game/Art/Sprite/MainMenu/Event/rocket.png", Frame = "Kit_Card_Rare", Glow = "Kit_Glow", Button = "Kit_Button_Blue" },
            new TileSpec { Name = "PremiumPass", Art = "Assets/_Game/Art/UI/Shop/T_Shop_Gems_Chest.png", Frame = "Kit_Card_Epic", Glow = "Kit_Glow", Button = "Kit_Button_Purple" },
            new TileSpec { Name = "Gachapon", Art = "Assets/_Game/Art/Sprite/MainMenu/Reward/mysteryitem.png", Frame = "Kit_Card_Locked", Glow = "Kit_Glow", Button = "Kit_Button_Gray" },
        };

        private static readonly Vector2 TileSize = new Vector2(452f, 468f);

        [MenuItem("AlienDefense/UI Kit/Build Deals Hub")]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(Build(true));
        }

        public static string Build(bool save)
        {
            if (EditorSceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var menuPresenter = Object.FindFirstObjectByType<MainMenuPresenter>(FindObjectsInactive.Include);
            var rewards = Object.FindFirstObjectByType<MainMenuRewardsPresenter>(FindObjectsInactive.Include);
            var shell = Object.FindFirstObjectByType<MenuShellPresenter>(FindObjectsInactive.Include);
            var shop = Object.FindFirstObjectByType<ShopScreenPresenter>(FindObjectsInactive.Include);
            GameObject canvasGo = GameObject.Find("Canvas");
            if (menuPresenter == null || canvasGo == null) return "[DealsHub] MainMenuPresenter / Canvas not found";
            Transform canvas = canvasGo.transform;
            MenuModalQueue queue = canvas.GetComponent<MenuModalQueue>();
            if (queue == null) queue = canvas.gameObject.AddComponent<MenuModalQueue>();

            foreach (DealsHubPanelView old in Object.FindObjectsByType<DealsHubPanelView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Object.DestroyImmediate(old.gameObject);
            }

            DealsHubPanelView view = BuildPanel(canvas, queue);

            DealsHubPresenter presenter = menuPresenter.GetComponent<DealsHubPresenter>();
            if (presenter == null) presenter = menuPresenter.gameObject.AddComponent<DealsHubPresenter>();
            var so = new SerializedObject(presenter);
            so.FindProperty("_view").objectReferenceValue = view;
            so.FindProperty("_rewardsPresenter").objectReferenceValue = rewards;
            so.FindProperty("_menuShell").objectReferenceValue = shell;
            so.FindProperty("_shopPresenter").objectReferenceValue = shop;
            so.ApplyModifiedPropertiesWithoutUndo();
            SetSerialized(menuPresenter, "_dealsHubPresenter", presenter);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            if (save) EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            return "[DealsHub] built " + PanelName + " (rewards=" + (rewards != null) + ", shell=" + (shell != null) + ", shop=" + (shop != null) + ")";
        }

        private static DealsHubPanelView BuildPanel(Transform canvas, MenuModalQueue queue)
        {
            Popup p = BuildPopup(canvas, PanelName, "DEALS & EVENTS", new Vector2(1010f, 1780f), "Kit_Panel", "Kit_Header_Purple", queue, -10f);
            RectTransform w = p.Window;

            TextMeshProUGUI hint = Text(w, "Hint", "Everything that is running right now, in one place.", 32f, TextSoft, TextAlignmentOptions.Center, "Fredoka_Subtitle");
            Place(hint.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(900f, 52f));

            Image well = Image(w, "TileWell", Kit("Kit_PanelInsetDark"));
            Stretch(well.rectTransform, 28f, 34f, 28f, 220f);

            var tiles = new DealTileView[Tiles.Length];
            for (int i = 0; i < Tiles.Length; i++)
            {
                int col = i % 2;
                int row = i / 2;
                Vector2 pos = new Vector2(col == 0 ? -232f : 232f, 492f - row * (TileSize.y + 18f));
                tiles[i] = BuildTile(well.rectTransform, Tiles[i], pos);
            }

            var view = p.Root.gameObject.AddComponent<DealsHubPanelView>();
            var so = new SerializedObject(view);
            so.FindProperty("_modal").objectReferenceValue = p.Modal;
            so.FindProperty("_closeButton").objectReferenceValue = p.Close;
            SerializedProperty arr = so.FindProperty("_tiles");
            arr.arraySize = tiles.Length;
            for (int i = 0; i < tiles.Length; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = tiles[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        private static DealTileView BuildTile(RectTransform parent, TileSpec spec, Vector2 position)
        {
            Image frame = Image(parent, "Tile_" + spec.Name, Kit(spec.Frame));
            Center(frame.rectTransform, position, TileSize);

            RectTransform art = Stretch(Node(frame.transform, "Art"));
            var artGroup = art.gameObject.AddComponent<CanvasGroup>();
            artGroup.blocksRaycasts = false;
            Glow(art, "Glow", spec.Glow, new Vector2(0f, 78f), 300f, false);
            Image icon = Image(art, "Icon", Art(spec.Art), null, false);
            Center(icon.rectTransform, new Vector2(0f, 78f), new Vector2(220f, 220f));

            TextMeshProUGUI title = Text(frame.transform, "Title", spec.Name, 40f, White, TextAlignmentOptions.Center, "Fredoka_Title");
            Center(title.rectTransform, new Vector2(0f, -62f), new Vector2(400f, 54f));
            TextMeshProUGUI info = Text(frame.transform, "Info", "-", 26f, TextSoft, TextAlignmentOptions.Center, "Fredoka_SmallLabel");
            Center(info.rectTransform, new Vector2(0f, -118f), new Vector2(400f, 64f));

            Image timerPill = Image(frame.transform, "Timer", Kit("Kit_Capsule"));
            Center(timerPill.rectTransform, new Vector2(0f, 196f), new Vector2(250f, 56f));
            Image clock = Image(timerPill.transform, "Clock", Art(ClockArt), null, false);
            Place(clock.rectTransform, new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(44f, 44f));
            TextMeshProUGUI timer = Text(timerPill.transform, "Time", "00:00:00", 28f, GoldText, TextAlignmentOptions.Center, "Fredoka_Timer");
            Stretch(timer.rectTransform, 54f, 4f, 14f, 4f);

            Image dot = Image(frame.transform, "Dot", Kit("Kit_Dot"), new Color(1f, 0.22f, 0.2f, 1f), false);
            Center(dot.rectTransform, new Vector2(TileSize.x * 0.5f - 34f, TileSize.y * 0.5f - 34f), new Vector2(44f, 44f));

            Button button = Button(frame.transform, "GoButton", spec.Button, "OPEN", 38f, new Vector2(250f, 84f), out TextMeshProUGUI label);
            Center((RectTransform)button.transform, new Vector2(0f, -188f), new Vector2(250f, 84f));

            // locked "Coming soon": lock + capsule, no button / timer / price
            RectTransform locked = Stretch(Node(frame.transform, "Locked"));
            Image lockIcon = Image(locked, "Lock", Art(LockArt), null, false);
            Center(lockIcon.rectTransform, new Vector2(0f, 78f), new Vector2(110f, 110f));
            Image soon = Image(locked, "Soon", Kit("Kit_Capsule"));
            Center(soon.rectTransform, new Vector2(0f, -188f), new Vector2(270f, 70f));
            TextMeshProUGUI soonText = Text(soon.transform, "Label", "COMING SOON", 32f, GoldText, TextAlignmentOptions.Center, "Fredoka_Button");
            Stretch(soonText.rectTransform, 12f, 6f, 12f, 6f);
            locked.gameObject.SetActive(false);

            var tile = frame.gameObject.AddComponent<DealTileView>();
            var so = new SerializedObject(tile);
            so.FindProperty("_button").objectReferenceValue = button;
            so.FindProperty("_buttonLabel").objectReferenceValue = label;
            so.FindProperty("_title").objectReferenceValue = title;
            so.FindProperty("_info").objectReferenceValue = info;
            so.FindProperty("_timerGroup").objectReferenceValue = timerPill.gameObject;
            so.FindProperty("_timerText").objectReferenceValue = timer;
            so.FindProperty("_dot").objectReferenceValue = dot.gameObject;
            so.FindProperty("_lockedOverlay").objectReferenceValue = locked.gameObject;
            so.FindProperty("_artGroup").objectReferenceValue = artGroup;
            so.ApplyModifiedPropertiesWithoutUndo();
            return tile;
        }
    }
}
