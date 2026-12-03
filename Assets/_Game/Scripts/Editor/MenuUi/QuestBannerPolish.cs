using AlienDefense.UI.MainMenu;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.EditorTools.MenuUi
{
    /// <summary>DAILY ALIEN DIRECTIVE banner polish (user request 2026-11-27): squarer plate (small corners instead of a capsule), a
    /// little taller, larger icon and larger text. In place and idempotent; called by Galactic menu 3 (RestyleQuestBanner) and by the
    /// HUD layout pass, and from its own menu.</summary>
    public static class QuestBannerPolish
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        public const float Height = 96f, Corner = 16f, IconSize = 68f, IconLeft = 16f, TextLeft = 98f;
        public const float TitleSize = 30f, ProgressSize = 23f, HeaderSize = 25f;

        [MenuItem("AlienDefense/UI Kit/Main Menu - Polish Daily Directive Banner")]
        private static void Menu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[QuestBannerPolish] exit Play mode first"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (EditorSceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Debug.Log("[QuestBannerPolish] " + Apply(Object.FindFirstObjectByType<QuestBannerView>(FindObjectsInactive.Include)));
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        }

        public static string Apply(QuestBannerView banner)
        {
            if (banner == null) return "no quest banner";
            var so = new SerializedObject(banner);
            var title = so.FindProperty("_questText").objectReferenceValue as TextMeshProUGUI;
            var progress = so.FindProperty("_questProgressText").objectReferenceValue as TextMeshProUGUI;
            var header = so.FindProperty("_headerText").objectReferenceValue as TextMeshProUGUI;
            var icon = so.FindProperty("_questIcon").objectReferenceValue as Image;

            // plate: the inset kit sprite drawn with small corners (its large border would read as a capsule)
            if (banner.TryGetComponent(out Image plate))
            {
                plate.type = Image.Type.Sliced;
                float border = plate.sprite != null ? Mathf.Max(plate.sprite.border.x, plate.sprite.border.y) : Corner;
                plate.pixelsPerUnitMultiplier = Mathf.Max(1f, border / Corner);
                EditorUtility.SetDirty(plate);
            }

            if (banner.TryGetComponent(out LayoutElement le))
            {
                le.minHeight = le.preferredHeight = Height;
                EditorUtility.SetDirty(le);
            }

            if (icon != null)
            {
                RectTransform r = icon.rectTransform;
                r.anchorMin = r.anchorMax = new Vector2(0f, 0.5f);
                r.pivot = new Vector2(0f, 0.5f);
                r.anchoredPosition = new Vector2(IconLeft, 0f);
                r.sizeDelta = new Vector2(IconSize, IconSize);
                icon.preserveAspect = true;
                EditorUtility.SetDirty(icon);
            }

            Line(title, 16f, 40f, TitleSize, 20f);
            Line(progress, -22f, 30f, ProgressSize, 16f);
            if (header != null)
            {
                header.rectTransform.anchoredPosition = new Vector2(TextLeft - 4f, 0f);
                header.rectTransform.sizeDelta = new Vector2(520f, 34f);
                header.enableAutoSizing = true;
                header.fontSizeMin = 16f;
                header.fontSizeMax = header.fontSize = HeaderSize;
                EditorUtility.SetDirty(header);
            }

            return "directive banner " + Height + " px, corners " + Corner + ", text " + TitleSize + "/" + ProgressSize + "/" + HeaderSize;
        }

        /// <summary>One text line right of the icon, stretched to the banner's right edge (badge room kept).</summary>
        private static void Line(TextMeshProUGUI t, float y, float height, float size, float min)
        {
            if (t == null) return;
            RectTransform r = t.rectTransform;
            r.anchorMin = new Vector2(0f, 0.5f);
            r.anchorMax = new Vector2(1f, 0.5f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.offsetMin = new Vector2(TextLeft, y - height * 0.5f);
            r.offsetMax = new Vector2(-44f, y + height * 0.5f);
            t.alignment = TextAlignmentOptions.MidlineLeft;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            t.enableAutoSizing = true;
            t.fontSizeMin = min;
            t.fontSizeMax = t.fontSize = size;
            EditorUtility.SetDirty(t);
        }
    }
}
