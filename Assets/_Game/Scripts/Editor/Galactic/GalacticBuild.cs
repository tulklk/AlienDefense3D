using AlienDefense.UI;
using AlienDefense.UI.Localization;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static AlienDefense.EditorTools.MenuUi.MenuUiFactory;

namespace AlienDefense.EditorTools.Galactic
{
    /// <summary>Small helpers shared by the Galactic V2 builders: sprite lookup, SerializedObject wiring, localized
    /// labels, a safe-area frame for popups and a TMP input field.</summary>
    internal static class GalacticBuild
    {
        public const string G = GalacticUiArt.Folder + "/";
        public static readonly Color Holo = new Color(0.19f, 0.86f, 1f, 1f);
        public static readonly Color Green = new Color(0.22f, 0.95f, 0.32f, 1f);
        public static readonly Color Green2 = new Color(0.45f, 1f, 0.55f, 1f);
        public static readonly Color Gold = new Color(1f, 0.83f, 0.36f, 1f);
        public static readonly Color Epic = new Color(0.67f, 0.4f, 1f, 1f);
        public static readonly Color MainText = new Color(0.95f, 0.98f, 1f, 1f);
        public static readonly Color SubText = new Color(0.72f, 0.84f, 0.91f, 1f);

        public static Sprite Gal(string name) => Art(G + name + ".png");

        /// <summary>Sets object references by property name; logs (does not throw) when a name is wrong.</summary>
        public static void W(Object target, params (string name, Object value)[] pairs)
        {
            var so = new SerializedObject(target);
            foreach (var (name, value) in pairs)
            {
                SerializedProperty p = so.FindProperty(name);
                if (p == null) { Debug.LogWarning("[GalacticBuild] " + target.GetType().Name + " has no " + name); continue; }
                p.objectReferenceValue = value;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void WArray(Object target, string name, params Object[] values)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(name);
            if (p == null) { Debug.LogWarning("[GalacticBuild] " + target.GetType().Name + " has no " + name); return; }
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void WFloat(Object target, string name, float value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(name);
            if (p != null) { p.floatValue = value; so.ApplyModifiedPropertiesWithoutUndo(); }
        }

        /// <summary>Makes a builder-written label localizable (its text is the English fallback).</summary>
        public static TextMeshProUGUI Loc(TextMeshProUGUI text, string key)
        {
            var l = text.gameObject.AddComponent<LocalizedLabel>();
            l.Configure(key, text.text);
            return text;
        }

        public static TextMeshProUGUI Label(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions align, Vector2 pos, Vector2 sizeDelta,
            string preset = "Fredoka_HUD", string key = null)
        {
            TextMeshProUGUI t = Text(parent, name, text, size, color, align, preset);
            Center(t.rectTransform, pos, sizeDelta);
            if (!string.IsNullOrEmpty(key)) Loc(t, key);
            return t;
        }

        public static TextMeshProUGUI TopLabel(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions align, Vector2 pos, Vector2 sizeDelta,
            string preset = "Fredoka_HUD", string key = null)
        {
            TextMeshProUGUI t = Text(parent, name, text, size, color, align, preset);
            Place(t.rectTransform, new Vector2(0.5f, 1f), pos, sizeDelta);
            if (!string.IsNullOrEmpty(key)) Loc(t, key);
            return t;
        }

        /// <summary>One line that shrinks down to minSize before it ellipsizes, so long names / scores / translated
        /// strings never spill into a neighbour.</summary>
        public static TextMeshProUGUI FitSingleLine(TextMeshProUGUI text, float minSize)
        {
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.enableAutoSizing = true;
            text.fontSizeMax = text.fontSize;
            text.fontSizeMin = Mathf.Min(minSize, text.fontSize);
            text.overflowMode = TextOverflowModes.Ellipsis;
            return text;
        }

        /// <summary>Re-parents a popup window into a SafeAreaFitter frame so nothing (close button included) can sit
        /// under a notch or camera cut-out.</summary>
        public static RectTransform SafeFrame(RectTransform popupRoot, RectTransform window)
        {
            RectTransform frame = Stretch(Node(popupRoot, "SafeFrame"));
            frame.gameObject.AddComponent<SafeAreaFitter>();
            frame.SetSiblingIndex(window.GetSiblingIndex());
            window.SetParent(frame, false);
            return frame;
        }

        /// <summary>Filled bar: track image + left-anchored fill (anchorMax.x = progress).</summary>
        public static RectTransform Bar(Transform parent, string name, Vector2 pos, Vector2 size, Color fill, out Image fillImage, string track = "Gal2_BarTrack", string fillSprite = "Gal2_BarFill")
        {
            Image t = Image(parent, name, Gal(track));
            Center(t.rectTransform, pos, size);
            fillImage = Image(t.transform, "Fill", Gal(fillSprite), fill);
            RectTransform f = fillImage.rectTransform;
            f.anchorMin = Vector2.zero;
            f.anchorMax = new Vector2(0.5f, 1f);
            f.offsetMin = new Vector2(2f, 2f);
            f.offsetMax = new Vector2(-2f, -2f);
            return f;
        }

        public static Button SmallButton(Transform parent, string name, string kit, string label, float fontSize, Vector2 pos, Vector2 size, string key = null)
        {
            Button b = Button(parent, name, kit, label, fontSize, size, out TextMeshProUGUI l);
            Center((RectTransform)b.transform, pos, size);
            if (!string.IsNullOrEmpty(key)) Loc(l, key);
            return b;
        }

        public static TMP_InputField MakeInput(Transform parent, string name, Vector2 pos, Vector2 size, string placeholder)
        {
            Image bg = Image(parent, name, Gal("Gal2_Pill"), null, true, true);
            Center(bg.rectTransform, pos, size);
            RectTransform area = Stretch(Node(bg.transform, "Text Area"), 24f, 8f, 24f, 8f);
            area.gameObject.AddComponent<RectMask2D>();
            TextMeshProUGUI ph = Text(area, "Placeholder", placeholder, 32f, new Color(1f, 1f, 1f, 0.35f), TextAlignmentOptions.Left, "Fredoka_HUD", false);
            Stretch(ph.rectTransform);
            TextMeshProUGUI tx = Text(area, "Text", string.Empty, 32f, MainText, TextAlignmentOptions.Left, "Fredoka_HUD", false);
            Stretch(tx.rectTransform);
            tx.textWrappingMode = TextWrappingModes.NoWrap;
            var input = bg.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = area;
            input.textComponent = tx;
            input.placeholder = ph;
            input.targetGraphic = bg;
            input.characterLimit = 18;
            input.fontAsset = AlienDefense.EditorTools.MenuUi.MenuUiFactory.Font;
            input.pointSize = 32f;
            return input;
        }
    }
}
