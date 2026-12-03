using System.Collections.Generic;
using AlienDefense.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AlienDefense.EditorTools.BattleUi
{
    /// <summary>One menu rebuilds the whole in-match result UI of every gameplay level (2026-11-11 redesign after the
    /// user's reference screenshots):
    ///  - Pause panel (PausePanelBuilder): gold / silver / bronze damage-leader podium, working chart button;
    ///  - Victory and Defeat panels (VictoryPanelBuilder): same layout, yellow vs red slime banner, podium, reward
    ///    grid on tinted glossy tiles, Next;
    ///  - one shared Damage Statistics popup (DamageStatisticsPopupBuilder) opened from all three;
    ///  - the x1 / x2 battle-speed button under the HUD pause button (and a matching pause button).
    /// Every part is rebuilt from scratch, so re-running is the normal workflow.</summary>
    internal static class BattleUiBuilder
    {
        public const string FontPath = "Assets/_Game/Font/Fredoka-Bold SDF.asset";
        public const string HudMaterialPath = "Assets/_Game/Font/Materials/Fredoka_HUD.mat";
        public const string TitleMaterialPath = "Assets/_Game/Font/Materials/Fredoka_Title.mat";
        private const string UfoIconPath = "Assets/_Game/Art/Sprite/Play/WinPanel/Reward/Stats/TowerCards/TowerCard_UFO.png"; // TowerStatsIconBaker

        private static readonly string[] Scenes =
        {
            "Assets/_Game/Scenes/Levels/Level_01.unity",
            "Assets/_Game/Scenes/Levels/Level_02.unity",
            "Assets/_Game/Scenes/Levels/Level_03.unity",
            "Assets/_Game/Scenes/Levels/Level_04.unity",
        };

        private static readonly Color[] SpotlightTints =
        {
            new Color(1f, 0.86f, 0.35f, 0.75f), // gold
            new Color(0.75f, 0.92f, 1f, 0.7f),  // silver
            new Color(1f, 0.62f, 0.3f, 0.7f),   // bronze
        };

        [MenuItem("AlienDefense/Setup/HUD/Battle UI/Rebuild Battle UI (Levels 1-4)")]
        private static void RebuildAllFromMenu()
        {
            Debug.Log(RebuildAll());
        }

        [MenuItem("AlienDefense/Setup/HUD/Battle UI/Rebuild Battle UI (Open Scene)")]
        private static void RebuildOpenFromMenu()
        {
            Debug.Log(RebuildOpenScene(save: true));
        }

        public static string RebuildAll()
        {
            if (EditorApplication.isPlaying)
            {
                return "[BattleUiBuilder] Stop Play mode first.";
            }

            BattleUiArt.GenerateAll();
            var report = new List<string>();
            foreach (string path in Scenes)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
                {
                    continue;
                }

                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                report.Add(RebuildOpenScene(save: true));
            }

            return "[BattleUiBuilder] Done.\n" + string.Join("\n", report);
        }

        public static string RebuildOpenScene(bool save)
        {
            Scene scene = EditorSceneManager.GetActiveScene();
            var controller = Object.FindFirstObjectByType<GameStateUIController>(FindObjectsInactive.Include);
            if (controller == null)
            {
                return scene.name + ": no GameStateUIController, skipped";
            }

            if (BattleUiArt.PedestalGold == null)
            {
                BattleUiArt.GenerateAll();
            }

            PausePanelView pause = PausePanelBuilder.RebuildInOpenScene(controller);
            VictoryPanelView victory = VictoryPanelBuilder.RebuildInOpenScene(controller, defeat: false);
            VictoryPanelView defeat = VictoryPanelBuilder.RebuildInOpenScene(controller, defeat: true);
            Transform safeArea = pause != null ? pause.transform.parent : victory.transform.parent;
            DamageStatisticsPopupView popup = DamageStatisticsPopupBuilder.BuildShared(safeArea);

            foreach (Object view in new Object[] { pause, victory, defeat })
            {
                if (view == null)
                {
                    continue;
                }

                var so = new SerializedObject(view);
                so.FindProperty("_statisticsPopup").objectReferenceValue = popup;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(view);
            }

            // draw order: pause, victory, defeat, then the popup over all of them
            if (pause != null)
            {
                pause.transform.SetAsLastSibling();
            }

            victory.transform.SetAsLastSibling();
            defeat.transform.SetAsLastSibling();
            popup.transform.SetAsLastSibling();

            string hud = BuildSpeedButton();

            EditorSceneManager.MarkSceneDirty(scene);
            if (save)
            {
                EditorSceneManager.SaveScene(scene);
            }

            return scene.name + ": pause, victory, defeat, statistics popup rebuilt; " + hud;
        }

        // ------------------------------------------------------------------------------------------------ podium

        /// <summary>The damage-leader podium inside <paramref name="parent"/> (stretched over it): three slots, gold
        /// in the middle, each a spotlight, the source icon standing on its pedestal and the value under it, plus
        /// the "No statistics yet" label.</summary>
        public static DamageLeadersView BuildPodium(Transform parent, float height, float spacing, float scale, string emptyText)
        {
            var root = new GameObject("DamageLeaders", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            var rootRect = (RectTransform)root.transform;
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = rootRect.offsetMax = Vector2.zero;
            var view = root.AddComponent<DamageLeadersView>();
            var so = new SerializedObject(view);

            Sprite[] pedestals = { BattleUiArt.PedestalGold, BattleUiArt.PedestalSilver, BattleUiArt.PedestalBronze };
            SerializedProperty slots = so.FindProperty("_slots");
            slots.arraySize = 3;
            float slotHeight = height;
            for (int i = 0; i < 3; i++)
            {
                float s = scale * (i == 0 ? 1.08f : 1f);
                var slot = new GameObject("Slot_" + (i == 0 ? "Gold" : i == 1 ? "Silver" : "Bronze"), typeof(RectTransform), typeof(CanvasGroup));
                slot.transform.SetParent(root.transform, false);
                var slotRect = (RectTransform)slot.transform;
                slotRect.anchorMin = slotRect.anchorMax = new Vector2(0.5f, 0f);
                slotRect.pivot = new Vector2(0.5f, 0f);
                slotRect.sizeDelta = new Vector2(spacing, slotHeight);
                slotRect.anchoredPosition = new Vector2(DamageLeadersView.SlotX(i, 3) * spacing, 0f);

                // value text at the bottom, pedestal above it, spotlight + icon above the pedestal
                const float valueHeight = 48f;
                float pedestalWidth = 210f * s, pedestalHeight = pedestalWidth * 230f / 420f;
                float pedestalBottom = valueHeight - 4f;
                Image light = Image(slot.transform, "Spotlight", BattleUiArt.Spotlight, new Vector2(0.5f, 0f),
                    new Vector2(0f, pedestalBottom + pedestalHeight * 0.45f), new Vector2(170f * s, 230f * s));
                light.color = SpotlightTints[i];
                Image(slot.transform, "Pedestal", pedestals[i], new Vector2(0.5f, 0f), new Vector2(0f, pedestalBottom), new Vector2(pedestalWidth, pedestalHeight));
                float iconSize = Mathf.Min(150f * s, slotHeight - pedestalBottom - pedestalHeight * 0.55f);
                Image icon = Image(slot.transform, "Icon", null, new Vector2(0.5f, 0f),
                    new Vector2(0f, pedestalBottom + pedestalHeight * 0.52f), new Vector2(iconSize, iconSize));
                icon.preserveAspect = true;
                TMP_Text value = Text(slot.transform, "ValueText", "0", 40f * Mathf.Min(1f, s), new Vector2(0.5f, 0f),
                    new Vector2(0f, 0f), new Vector2(spacing, valueHeight), TextAlignmentOptions.Center);

                SerializedProperty element = slots.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("Root").objectReferenceValue = slotRect;
                element.FindPropertyRelative("Icon").objectReferenceValue = icon;
                element.FindPropertyRelative("ValueText").objectReferenceValue = value;
                slot.SetActive(false);
            }

            TMP_Text empty = Text(root.transform, "NoStatisticsLabel", emptyText, 40f, new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(spacing * 3f, 70f), TextAlignmentOptions.Center);
            so.FindProperty("_emptyLabel").objectReferenceValue = empty.gameObject;
            so.FindProperty("_spacing").floatValue = spacing;
            so.FindProperty("_fallbackIcon").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(UfoIconPath);
            so.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        // ------------------------------------------------------------------------------------------------ HUD

        /// <summary>Restyles the HUD pause button (dark rounded tile with a II icon) and builds the speed button under
        /// it: same tile, a ">>" icon and the x1 / x2 label, wired to GameHUDView (the presenter toggles 1 <-> 2
        /// through GameSpeedController).</summary>
        private static string BuildSpeedButton()
        {
            var hud = Object.FindFirstObjectByType<GameHUDView>(FindObjectsInactive.Include);
            if (hud == null)
            {
                return "no GameHUDView (speed button skipped)";
            }

            var hudSo = new SerializedObject(hud);
            var pause = hudSo.FindProperty("_pauseButton").objectReferenceValue as Button;
            if (pause == null)
            {
                return "no HUD pause button (speed button skipped)";
            }

            // ---- pause: rounded tile + icon instead of the flat box with a "II" label
            var pauseRect = (RectTransform)pause.transform;
            pauseRect.sizeDelta = new Vector2(96f, 84f);
            var pauseImage = pause.GetComponent<Image>();
            pauseImage.sprite = BattleUiArt.HudButton;
            pauseImage.type = UnityEngine.UI.Image.Type.Sliced;
            pauseImage.color = Color.white;
            Transform oldLabel = pause.transform.Find("Label");
            if (oldLabel != null)
            {
                oldLabel.gameObject.SetActive(false);
            }

            Transform oldIcon = pause.transform.Find("Icon");
            if (oldIcon != null)
            {
                Object.DestroyImmediate(oldIcon.gameObject);
            }

            Image pauseIcon = Image(pause.transform, "Icon", BattleUiArt.PauseIcon, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(58f, 58f));
            pauseIcon.raycastTarget = false;
            EnsurePressScale(pause.gameObject);

            // ---- speed: under the pause button, left edges aligned
            Transform parent = pause.transform.parent;
            Transform existing = parent.Find("SpeedButton");
            if (existing != null)
            {
                Object.DestroyImmediate(existing.gameObject);
            }

            var speed = new GameObject("SpeedButton", typeof(RectTransform), typeof(Image), typeof(Button));
            speed.transform.SetParent(parent, false);
            speed.transform.SetSiblingIndex(pause.transform.GetSiblingIndex() + 1);
            var speedRect = (RectTransform)speed.transform;
            const float width = 150f, height = 84f;
            speedRect.anchorMin = speedRect.anchorMax = pauseRect.anchorMin;
            speedRect.pivot = new Vector2(0f, 1f);
            // left edge of the pause button, in the same anchor space
            float pauseLeft = pauseRect.anchoredPosition.x - pauseRect.pivot.x * pauseRect.sizeDelta.x;
            float pauseBottom = pauseRect.anchoredPosition.y - pauseRect.pivot.y * pauseRect.sizeDelta.y;
            speedRect.anchoredPosition = new Vector2(pauseLeft, pauseBottom - 16f);
            speedRect.sizeDelta = new Vector2(width, height);

            var speedImage = speed.GetComponent<Image>();
            speedImage.sprite = BattleUiArt.HudButton;
            speedImage.type = UnityEngine.UI.Image.Type.Sliced;
            var button = speed.GetComponent<Button>();
            button.targetGraphic = speedImage;
            ColorBlock colors = button.colors;
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.fadeDuration = 0.05f;
            button.colors = colors;
            EnsurePressScale(speed);

            Image speedIcon = Image(speed.transform, "Icon", BattleUiArt.SpeedIcon, new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(58f, 58f));
            TMP_Text label = Text(speed.transform, "SpeedText", "x1", 42f, new Vector2(1f, 0.5f), new Vector2(-12f, 2f),
                new Vector2(76f, 60f), TextAlignmentOptions.Right);

            hudSo.FindProperty("_speedButton").objectReferenceValue = button;
            hudSo.FindProperty("_speedText").objectReferenceValue = label;
            hudSo.FindProperty("_speedIcon").objectReferenceValue = speedIcon;
            hudSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(hud);
            return "speed button x1/x2 under the pause button";
        }

        private static void EnsurePressScale(GameObject go)
        {
            if (go.GetComponent<UiPressScale>() == null)
            {
                go.AddComponent<UiPressScale>();
            }
        }

        // ------------------------------------------------------------------------------------------------ helpers

        public static Image Image(Transform parent, string name, Sprite sprite, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.enabled = sprite != null;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>White Fredoka with the HUD's dark outline (or the thicker title outline).</summary>
        public static TMP_Text Text(Transform parent, string name, string content, float size, Vector2 anchor, Vector2 position,
            Vector2 box, TextAlignmentOptions alignment, bool title = false)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = box;
            var text = go.AddComponent<TextMeshProUGUI>();
            text.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            var material = AssetDatabase.LoadAssetAtPath<Material>(title ? TitleMaterialPath : HudMaterialPath);
            if (material != null)
            {
                text.fontSharedMaterial = material;
            }

            text.text = content;
            text.fontSize = size;
            text.fontStyle = FontStyles.Bold;
            text.color = Color.white;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            return text;
        }
    }
}
