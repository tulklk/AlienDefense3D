using AlienDefense.UI.Kit;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.EditorTools.MenuUi
{
    /// <summary>Small uGUI construction kit shared by the menu UI builders: rect helpers, kit-sprite images, Fredoka
    /// TMP text with the project's font material presets, glossy buttons with press feedback, popup shells
    /// (dim + window + header + close) and reward cells. Keeps every rebuilt screen on the same visual tokens.</summary>
    public static class MenuUiFactory
    {
        public const string FontPath = "Assets/_Game/Font/Fredoka-Bold SDF.asset";
        public const string FontMaterialFolder = "Assets/_Game/Font/Materials/";

        public static readonly Color White = Color.white;
        public static readonly Color TextSoft = new Color(0.86f, 0.93f, 1f, 1f);
        public static readonly Color TextDark = new Color(0.06f, 0.12f, 0.28f, 1f);
        public static readonly Color GoldText = new Color(1f, 0.86f, 0.33f, 1f);
        public static readonly Color GreenText = new Color(0.55f, 1f, 0.5f, 1f);

        private static TMP_FontAsset _font;

        public static Sprite Kit(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(MenuUiKitArt.Folder + "/" + name + ".png");

        public static Sprite Art(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);

        public static TMP_FontAsset Font => _font != null ? _font : (_font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath));

        public static Material FontMaterial(string preset) => AssetDatabase.LoadAssetAtPath<Material>(FontMaterialFolder + preset + ".mat");

        // ------------------------------------------------------------------ rects

        public static RectTransform Node(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent != null ? parent.gameObject.layer : 5;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Center(RectTransform rt, Vector2 position, Vector2 size) => Place(rt, new Vector2(0.5f, 0.5f), position, size);

        public static RectTransform Stretch(RectTransform rt, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        // ------------------------------------------------------------------ graphics

        public static Image Image(Transform parent, string name, Sprite sprite, Color? color = null, bool sliced = true, bool raycast = false)
        {
            RectTransform rt = Node(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color ?? Color.white;
            img.type = sliced && sprite != null && sprite.border != Vector4.zero ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            img.preserveAspect = !sliced;
            img.raycastTarget = raycast;
            return img;
        }

        public static TextMeshProUGUI Text(Transform parent, string name, string text, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Center, string preset = "Fredoka_HUD", bool autoSize = true)
        {
            RectTransform rt = Node(parent, name);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = Font;
            Material m = FontMaterial(preset);
            if (m != null) t.fontSharedMaterial = m;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Ellipsis;
            if (autoSize)
            {
                t.enableAutoSizing = true;
                t.fontSizeMax = size;
                t.fontSizeMin = Mathf.Max(14f, size * 0.55f);
            }

            return t;
        }

        /// <summary>Glossy kit button with a label and press-scale feedback. The label sits slightly above centre
        /// (the sprite has a bottom lip).</summary>
        public static Button Button(Transform parent, string name, string kitSprite, string label, float fontSize, Vector2 size, out TextMeshProUGUI labelText)
        {
            Image bg = Image(parent, name, Kit(kitSprite), null, true, true);
            Center(bg.rectTransform, Vector2.zero, size);
            var button = bg.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            ColorBlock colors = button.colors;
            colors.disabledColor = new Color(0.62f, 0.62f, 0.66f, 1f);
            colors.pressedColor = new Color(0.9f, 0.9f, 0.9f, 1f);
            button.colors = colors;
            bg.gameObject.AddComponent<UiPressScale>();
            labelText = Text(bg.transform, "Label", label, fontSize, White, TextAlignmentOptions.Center, "Fredoka_Button");
            Stretch(labelText.rectTransform, 18f, size.y * 0.12f, 18f, 6f);
            return button;
        }

        public static Button CloseButton(Transform parent, Vector2 position, float size = 120f)
        {
            Image img = Image(parent, "CloseButton", Kit("Kit_Close"), null, false, true);
            Center(img.rectTransform, position, new Vector2(size, size));
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            img.gameObject.AddComponent<UiPressScale>();
            return b;
        }

        // ------------------------------------------------------------------ popup shell

        public sealed class Popup
        {
            public RectTransform Root;
            public RectTransform Window;
            public TextMeshProUGUI Title;
            public Button Close;
            public MenuModal Modal;
        }

        /// <summary>Full-screen modal: dim backdrop (blocks clicks), panel window, glossy header with title over the
        /// top edge, red close button. The root carries a MenuModal wired to the queue.</summary>
        public static Popup BuildPopup(Transform canvas, string name, string title, Vector2 windowSize, string panelSprite, string headerSprite, MenuModalQueue queue, float windowY = -20f)
        {
            RectTransform root = Stretch(Node(canvas, name));
            // own canvas above every nested menu canvas (level chests, nav, HUD use override sorting too)
            MakeOverlayCanvas(root.gameObject, PopupSortingOrder);
            Image dim = Image(root, "Dim", Kit("Kit_Vignette"), new Color(1f, 1f, 1f, 1f), false, true);
            Stretch(dim.rectTransform);
            dim.type = UnityEngine.UI.Image.Type.Simple;
            dim.preserveAspect = false;

            Image window = Image(root, "Window", Kit(panelSprite), null, true, true);
            Center(window.rectTransform, new Vector2(0f, windowY), windowSize);

            Image header = Image(window.transform, "Header", Kit(headerSprite), null, true, false);
            Place(header.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(Mathf.Min(660f, windowSize.x - 180f), 132f));
            TextMeshProUGUI titleText = Text(header.transform, "Title", title, 58f, White, TextAlignmentOptions.Center, "Fredoka_Title");
            Stretch(titleText.rectTransform, 30f, 22f, 30f, 10f);

            Button close = CloseButton(window.transform, Vector2.zero);
            Place((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(-30f, -24f), new Vector2(118f, 118f));

            var modal = root.gameObject.AddComponent<MenuModal>();
            modal.Configure(queue, window.rectTransform);
            root.gameObject.SetActive(false);
            return new Popup { Root = root, Window = window.rectTransform, Title = titleText, Close = close, Modal = modal };
        }

        public const int PopupSortingOrder = 400; // above the main-menu objective chests (260) and their preview bubble (300)

        /// <summary>Nested canvas with override sorting + raycaster. Canvas.overrideSorting must go through the
        /// serialized m_OverrideSorting (the setter is ignored on inactive objects).</summary>
        public static void MakeOverlayCanvas(GameObject go, int order)
        {
            Canvas c = go.GetComponent<Canvas>();
            if (c == null) c = go.AddComponent<Canvas>();
            if (go.GetComponent<GraphicRaycaster>() == null) go.AddComponent<GraphicRaycaster>();
            var so = new SerializedObject(c);
            so.FindProperty("m_OverrideSorting").boolValue = true;
            so.FindProperty("m_SortingOrder").intValue = order;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Soft glow disc that can pulse (UiPulse disabled by default; enable it for "claimable").</summary>
        public static Image Glow(Transform parent, string name, string kitGlow, Vector2 position, float size, bool pulsing)
        {
            Image glow = Image(parent, name, Kit(kitGlow), new Color(1f, 1f, 1f, 0.7f), false, false);
            Center(glow.rectTransform, position, new Vector2(size, size));
            if (pulsing)
            {
                var pulse = glow.gameObject.AddComponent<UiPulse>();
                pulse.Configure(glow, 0.08f, 1.2f);
            }

            return glow;
        }

        public static void SetSerialized(Object target, string property, Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(property);
            if (p == null)
            {
                Debug.LogWarning("[MenuUiFactory] " + target.GetType().Name + " has no " + property);
                return;
            }

            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
