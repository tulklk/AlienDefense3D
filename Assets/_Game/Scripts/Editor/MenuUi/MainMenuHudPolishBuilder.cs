using AlienDefense.UI;
using AlienDefense.UI.MainMenu;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static AlienDefense.EditorTools.MenuUi.MenuUiFactory;

namespace AlienDefense.EditorTools.MenuUi
{
    /// <summary>Restyles the main-menu HUD pieces that were still scaffolder placeholders (flat black/grey boxes) onto
    /// the UI kit: resource capsules (energy / gems / coins), XP bar, profile edit button, daily-quest banner (coin
    /// icon instead of the orange square), feature-rail backplates and short labels under each rail button. Pure
    /// visuals: no view/presenter wiring changes. Idempotent; rerun after MainMenuSceneScaffolder.</summary>
    public static class MainMenuHudPolishBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string CoinIcon = "Assets/_Game/Art/Sprite/MainMenu/Avatar/coinicon.png";
        private const string EditButton = "Assets/_Game/Art/Sprite/MainMenu/Btn/editbtn.png";

        [MenuItem("AlienDefense/UI Kit/Polish Main Menu HUD")]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(Build(true));
        }

        public static string Build(bool save)
        {
            if (EditorSceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            int changed = 0;

            foreach (ResourceWidgetView widget in Object.FindObjectsByType<ResourceWidgetView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Transform bg = widget.transform.Find("BG");
                if (bg != null && bg.TryGetComponent(out UnityEngine.UI.Image img))
                {
                    Skin(img, Kit("Kit_Capsule"), Color.white);
                    ((RectTransform)bg).sizeDelta = new Vector2(156f, 54f);
                    changed++;
                }
            }

            PlayerProfileWidgetView profile = Object.FindFirstObjectByType<PlayerProfileWidgetView>(FindObjectsInactive.Include);
            if (profile != null)
            {
                Transform xp = profile.transform.Find("XPProgress");
                if (xp != null && xp.TryGetComponent(out UnityEngine.UI.Image xpBg))
                {
                    Skin(xpBg, Kit("Kit_Capsule"), Color.white);
                    changed++;
                }

                Transform extra = profile.transform.Find("ProfileExtraButton");
                if (extra != null && extra.TryGetComponent(out UnityEngine.UI.Image extraImg))
                {
                    extraImg.sprite = Art(EditButton);
                    extraImg.type = UnityEngine.UI.Image.Type.Simple;
                    extraImg.preserveAspect = true;
                    extraImg.color = Color.white;
                    ((RectTransform)extra).sizeDelta = new Vector2(48f, 48f);
                    changed++;
                }
            }

            QuestBannerView quest = Object.FindFirstObjectByType<QuestBannerView>(FindObjectsInactive.Include);
            if (quest != null)
            {
                if (quest.TryGetComponent(out UnityEngine.UI.Image questBg))
                {
                    Skin(questBg, Kit("Kit_PanelInset"), Color.white);
                    changed++;
                }

                Transform icon = quest.transform.Find("QuestIcon");
                if (icon != null && icon.TryGetComponent(out UnityEngine.UI.Image iconImg))
                {
                    iconImg.sprite = Art(CoinIcon); // the daily quest pays coins (DailyQuestRewardTable)
                    iconImg.type = UnityEngine.UI.Image.Type.Simple;
                    iconImg.preserveAspect = true;
                    iconImg.color = Color.white;
                    ((RectTransform)icon).sizeDelta = new Vector2(58f, 58f);
                    changed++;
                }
            }

            MainMenuView view = Object.FindFirstObjectByType<MainMenuView>(FindObjectsInactive.Include);
            if (view != null)
            {
                string[] left = { "VIP", "Rewards", "Missions" }; // slot 3 = Missions (GalacticMenuBuilder)
                for (int i = 0; i < view.LeftFeatureButtons.Length; i++)
                {
                    changed += Label(view.LeftFeatureButtons[i], i < left.Length ? left[i] : "");
                }

                changed += Label(view.DailyButton, "Check-in");
                changed += Label(view.FreeRewardButton, "Deals");
                changed += Backplate(view.LeftFeatureButtons.Length > 0 && view.LeftFeatureButtons[0] != null ? view.LeftFeatureButtons[0].transform.parent : null);
                changed += Backplate(view.DailyButton != null ? view.DailyButton.transform.parent : null);
            }

            // Layout pass (resource bar geometry, identity block, round badges, directive vs nav pop, sprite import).
            string layout = MainMenuHudLayout.Apply();

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            if (save) EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            return "[HudPolish] restyled " + changed + " HUD parts\n" + layout;
        }

        private static void Skin(UnityEngine.UI.Image img, Sprite sprite, Color color)
        {
            img.sprite = sprite;
            img.type = sprite != null && sprite.border != Vector4.zero ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            img.color = color;
        }

        /// <summary>Small outlined label under a rail button (kept as one "RailLabel" child, updated on rerun).</summary>
        private static int Label(FeatureButtonView button, string text)
        {
            // No text = leave the button alone: another builder (GalacticMenuBuilder: "Missions") owns that label.
            if (button == null || string.IsNullOrEmpty(text)) return 0;
            Transform existing = button.transform.Find("RailLabel");
            if (existing != null) Object.DestroyImmediate(existing.gameObject);
            TextMeshProUGUI t = Text(button.transform, "RailLabel", text, 26f, White, TextAlignmentOptions.Center, "Fredoka_SmallLabel");
            Place(t.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(130f, 34f));
            return 1;
        }

        private static int Backplate(Transform rail)
        {
            if (rail == null || !rail.TryGetComponent(out UnityEngine.UI.Image img)) return 0;
            Skin(img, Kit("Kit_PanelInsetDark"), new Color(1f, 1f, 1f, 0.88f));
            return 1;
        }
    }
}
