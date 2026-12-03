using System.IO;
using AlienDefense.UI.MainMenu;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AlienDefense.EditorTools
{
    /// <summary>Bottom-nav selected tab, matching the reference: the selected tile is twice as wide, pops taller above
    /// the bar OVER the tab content, with a big icon, a large label and a light-green frame.
    ///
    /// The pop used to be hidden because MenuContentRoot drew after BottomNavigationSlot. The slot now sits after
    /// MenuContentRoot; the full-screen popups that live inside the content (Inventory popups, artifact merge,
    /// UFO Evolution) get their own sorting canvas so they still cover the nav while open. Re-runnable; run it
    /// again after rebuilding the Inventory tab or the main menu scaffold.</summary>
    public static class BottomNavPolishTool
    {
        public const string SelectedSpritePath = "Assets/_Game/Art/Sprite/MainMenu/Tab/Rectangle Select Framed.png";
        private const string MainMenuPath = "Assets/_Game/Scenes/Menu/MainMenu.unity";

        /// <summary>Above the root menu canvas (0), below the loading / transition overlays (250+).</summary>
        public const int ModalSortingOrder = 5;

        private static readonly string[] ContentModals = { "PopupLayer", "ArtifactMerge", "UfoEvolutionPanel" };

        private const float SelectedTileScale = 1.16f; // ~40 px above the bar
        /// <summary>How far the selected tile rises above the bar (plus margin): content sitting right on the nav
        /// keeps at least this much room.</summary>
        public const float NavPopClearance = 36f;

        private const float SelectedIconScale = 1.3f;
        private const float SelectedContentLift = 45f; // big icon pokes above the popped tile
        private const float LabelY = -31f; // = bottom of the tile once the content group is lifted
        private const string LabelMaterialPath = "Assets/_Game/Font/Materials/Fredoka_HUD.mat"; // thick outline, same atlas
        private const float SelectedWidthMultiplier = 2f; // a third of the bar, like the reference
        private const float LabelFontSize = 40f;

        [MenuItem("AlienDefense/UI/Polish Bottom Nav Selected Tab")]
        public static void Run()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[BottomNavPolishTool] Exit Play mode first.");
                return;
            }

            Sprite selected = PaintSelectedTile();
            Scene scene = SceneManager.GetSceneByPath(MainMenuPath);
            bool openedHere = !scene.isLoaded;
            if (openedHere)
            {
                scene = EditorSceneManager.OpenScene(MainMenuPath, OpenSceneMode.Additive);
            }

            int tabs = 0;
            string layering = "no SafeArea";
            try
            {
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (BottomNavTabView tab in root.GetComponentsInChildren<BottomNavTabView>(true))
                    {
                        Apply(tab, selected);
                        tabs++;
                    }

                    Transform safeArea = root.transform.Find("SafeArea");
                    if (safeArea != null && safeArea.Find("BottomNavigationSlot") != null)
                    {
                        layering = ApplyLayering(safeArea);
                    }
                }

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            finally
            {
                if (openedHere)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }

            Debug.Log($"[BottomNavPolishTool] {tabs} tabs styled; {layering}");
        }

        /// <summary>Selected-state values for one tab (shared with MainMenuSceneScaffolder).</summary>
        public static void Apply(BottomNavTabView tab, Sprite selectedSprite)
        {
            var so = new SerializedObject(tab);
            so.FindProperty("_selectedTileSprite").objectReferenceValue = selectedSprite;
            so.FindProperty("_selectedScale").floatValue = SelectedTileScale;
            so.FindProperty("_iconSelectedScale").floatValue = SelectedIconScale;
            so.FindProperty("_selectedFlexibleWidthMultiplier").floatValue = SelectedWidthMultiplier;
            so.FindProperty("_selectedContentLift").floatValue = SelectedContentLift;
            var icon = so.FindProperty("_icon").objectReferenceValue as Image;
            var tile = so.FindProperty("_tileBackground").objectReferenceValue as Image;
            var label = so.FindProperty("_label").objectReferenceValue as TMP_Text;
            var content = so.FindProperty("_contentGroup").objectReferenceValue as RectTransform;
            so.ApplyModifiedPropertiesWithoutUndo();

            if (tile != null)
            {
                tile.type = Image.Type.Sliced; // the plain "Rectangle" has no border, so it still draws as before
                tile.pixelsPerUnitMultiplier = 1f;
                EditorUtility.SetDirty(tile);
            }

            if (label != null)
            {
                label.enableAutoSizing = false;
                label.fontSize = LabelFontSize;
                var labelMaterial = AssetDatabase.LoadAssetAtPath<Material>(LabelMaterialPath);
                if (labelMaterial != null)
                {
                    label.fontSharedMaterial = labelMaterial;
                }

                label.rectTransform.sizeDelta = new Vector2(240f, 48f);
                label.rectTransform.anchoredPosition = new Vector2(0f, LabelY);
                if (icon != null && label.transform.parent == icon.transform.parent)
                {
                    label.transform.SetSiblingIndex(icon.transform.GetSiblingIndex() + 1); // drawn over the icon
                }

                EditorUtility.SetDirty(label);
            }

            if (content != null)
            {
                content.anchoredPosition = Vector2.zero; // rest position, in case the scene was saved mid-pop
                EditorUtility.SetDirty(content);
            }

            EditorUtility.SetDirty(tab);
        }

        /// <summary>Nav after the tab content (so the selected tile pops over it), content modals above the nav.</summary>
        public static string ApplyLayering(Transform safeArea)
        {
            Transform slot = safeArea.Find("BottomNavigationSlot");
            Transform content = safeArea.Find("MenuContentRoot");
            if (slot == null || content == null)
            {
                return "BottomNavigationSlot / MenuContentRoot not found";
            }

            if (slot.GetSiblingIndex() < content.GetSiblingIndex())
            {
                slot.SetSiblingIndex(content.GetSiblingIndex());
            }

            int modals = 0;
            foreach (Transform t in content.GetComponentsInChildren<Transform>(true))
            {
                if (System.Array.IndexOf(ContentModals, t.name) >= 0)
                {
                    MakeModalLayer(t.gameObject);
                    modals++;
                }
            }

            // Inventory's sub-tab row sits right on the nav: lift it (and shrink the list above) so the popped tile
            // does not cover it. Same numbers as InventoryTabBuilder.
            string clearance = "inventory sub-tabs not found";
            foreach (Transform t in content.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != "InventorySubTabs" || t.parent == null)
                {
                    continue;
                }

                var tabs = (RectTransform)t;
                tabs.anchoredPosition = new Vector2(tabs.anchoredPosition.x, 8f + NavPopClearance);
                var list = t.parent.Find("InventoryContentArea") as RectTransform;
                if (list != null)
                {
                    list.offsetMin = new Vector2(list.offsetMin.x, tabs.anchoredPosition.y + tabs.sizeDelta.y + 8f);
                    EditorUtility.SetDirty(list);
                }

                EditorUtility.SetDirty(tabs);
                clearance = "inventory sub-tabs lifted " + NavPopClearance + " px";
            }

            return $"nav drawn after content (index {slot.GetSiblingIndex()}), {modals} content modals on their own canvas, {clearance}";
        }

        /// <summary>Own sorting canvas (+ raycaster for its buttons) so a popup nested inside the tab content still
        /// draws over the bottom nav and blocks taps on it.</summary>
        public static void MakeModalLayer(GameObject modal)
        {
            Canvas canvas = modal.GetComponent<Canvas>();
            if (canvas == null)
            {
                canvas = modal.AddComponent<Canvas>();
            }

            // Written through the serialized fields: the overrideSorting setter is ignored while the canvas is not
            // yet part of an active canvas hierarchy (inactive popups, scenes opened by an editor tool).
            var so = new SerializedObject(canvas);
            so.FindProperty("m_OverrideSorting").boolValue = true;
            so.FindProperty("m_SortingOrder").intValue = ModalSortingOrder;
            so.ApplyModifiedPropertiesWithoutUndo();
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.Normal
                | AdditionalCanvasShaderChannels.Tangent;
            if (modal.GetComponent<GraphicRaycaster>() == null)
            {
                modal.AddComponent<GraphicRaycaster>();
            }

            EditorUtility.SetDirty(modal);
        }

        /// <summary>Flat green tile like the reference (same green as "Rectangle Select") with a light-green frame on
        /// the top and sides; the bottom runs off the screen edge. 9-sliced.</summary>
        public static Sprite PaintSelectedTile()
        {
            const int size = 64;
            const int frame = 5;
            Color fill = new Color(0.16f, 0.66f, 0.31f);
            Color light = new Color(0.52f, 0.90f, 0.50f);
            Color shade = new Color(0.10f, 0.50f, 0.22f);

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int fromSide = Mathf.Min(x, size - 1 - x);
                    int fromTop = size - 1 - y;
                    int edge = Mathf.Min(fromSide, fromTop);
                    Color c = fill;
                    if (edge < frame)
                    {
                        c = light;
                    }
                    else if (edge < frame + 2)
                    {
                        c = shade; // thin inner line so the frame reads against the fill
                    }

                    pixels[y * size + x] = c;
                }
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.SetPixels(pixels);
            texture.Apply();
            File.WriteAllBytes(SelectedSpritePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(SelectedSpritePath, ImportAssetOptions.ForceUpdate);

            var importer = (TextureImporter)AssetImporter.GetAtPath(SelectedSpritePath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point; // crisp frame edges when sliced
            importer.spriteBorder = new Vector4(frame + 3, 2, frame + 3, frame + 3); // L, B, R, T
            TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.format = TextureImporterFormat.ASTC_4x4;
            android.maxTextureSize = 64;
            android.compressionQuality = 100;
            importer.SetPlatformTextureSettings(android);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(SelectedSpritePath);
        }
    }
}
