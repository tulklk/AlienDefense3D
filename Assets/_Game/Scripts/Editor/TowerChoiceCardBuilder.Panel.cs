using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.EditorTools
{
    /// <summary>Energy UX on the Choose Tower sheet (installed with the cards, re-runnable - old copies are replaced):
    /// an "Available N  ·  Node a + Bag b/c" row above the cards, a close (X) button in the header so the player can
    /// keep charging the node for a stronger tower, a short toast for "Need N more Energy", and the one-time
    /// explanation bubble.</summary>
    internal static partial class TowerChoiceCardBuilder
    {
        private const string BubbleSpritePath = "Assets/_Game/Art/Sprite/MainMenu/Defense/tooltip.png";
        private const string PanelSpritePath = "Assets/_Game/Art/Sprite/MainMenu/Defense/popup_inner.png";
        private const string GreenButtonPath = "Assets/_Game/Art/Sprite/MainMenu/Defense/btn_green.png";

        private static void InstallPanelExtras(AlienDefense.UI.TowerChoiceView view, SerializedObject so)
        {
            Transform root = view.transform;
            Transform panel = root.Find("Background");
            Transform header = panel != null ? panel.Find("HeaderRow") : null;
            if (panel == null || header == null)
            {
                Debug.LogWarning("[TowerChoiceCardBuilder] Choose Tower panel has no Background/HeaderRow - energy UI skipped.");
                return;
            }

            foreach (string old in new[] { "EnergySummary", "Toast" })
            {
                Transform t = panel.Find(old);
                if (t != null)
                {
                    Object.DestroyImmediate(t.gameObject);
                }
            }

            Transform oldClose = header.Find("CloseButton");
            if (oldClose != null)
            {
                Object.DestroyImmediate(oldClose.gameObject);
            }

            Transform oldBubble = root.Find("TutorialBubble");
            if (oldBubble != null)
            {
                Object.DestroyImmediate(oldBubble.gameObject);
            }

            Sprite energy = AssetDatabase.LoadAssetAtPath<Sprite>(EnergyIconPath);
            Sprite bubble = AssetDatabase.LoadAssetAtPath<Sprite>(BubbleSpritePath);

            // ---- "Available 13          Node 10 + Bag 3/10" between the header and the cards
            RectTransform row = NewRect("EnergySummary", panel);
            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = new Vector2(1f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.offsetMin = new Vector2(40f, -196f);
            row.offsetMax = new Vector2(-40f, -122f);
            Image rowBack = row.gameObject.AddComponent<Image>();
            rowBack.sprite = bubble;
            rowBack.type = Image.Type.Sliced;
            rowBack.color = new Color(0.02f, 0.07f, 0.16f, 0.72f);
            rowBack.raycastTarget = false;

            Image icon = NewImage("EnergyIcon", row, energy, Image.Type.Simple);
            icon.preserveAspect = true;
            icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            icon.rectTransform.pivot = new Vector2(0f, 0.5f);
            icon.rectTransform.anchoredPosition = new Vector2(14f, 0f);
            icon.rectTransform.sizeDelta = new Vector2(54f, 54f);

            TMP_Text main = NewText("AvailableText", row, "Available 10", 38f, TitleMaterialPath);
            main.rectTransform.anchorMin = new Vector2(0f, 0f);
            main.rectTransform.anchorMax = new Vector2(0.58f, 1f);
            main.rectTransform.offsetMin = new Vector2(78f, 0f);
            main.rectTransform.offsetMax = Vector2.zero;
            main.alignment = TextAlignmentOptions.MidlineLeft;
            main.enableAutoSizing = true;
            main.fontSizeMin = 22f;
            main.fontSizeMax = 38f;
            main.textWrappingMode = TextWrappingModes.NoWrap;

            TMP_Text detail = NewText("DetailText", row, "Node 10 + Bag 0/10", 28f, ButtonMaterialPath);
            detail.rectTransform.anchorMin = new Vector2(0.56f, 0f);
            detail.rectTransform.anchorMax = new Vector2(1f, 1f);
            detail.rectTransform.offsetMin = Vector2.zero;
            detail.rectTransform.offsetMax = new Vector2(-18f, 0f);
            detail.alignment = TextAlignmentOptions.MidlineRight;
            detail.color = new Color(0.72f, 0.92f, 1f);
            detail.enableAutoSizing = true;
            detail.fontSizeMin = 16f;
            detail.fontSizeMax = 28f;
            detail.textWrappingMode = TextWrappingModes.NoWrap;

            // ---- close (X): left of Refresh in the header
            RectTransform close = NewRect("CloseButton", header);
            close.anchorMin = close.anchorMax = new Vector2(1f, 0.5f);
            close.pivot = new Vector2(1f, 0.5f);
            close.anchoredPosition = new Vector2(-272f, 0f);
            close.sizeDelta = new Vector2(78f, 72f);
            Image closeImage = close.gameObject.AddComponent<Image>();
            closeImage.sprite = bubble;
            closeImage.type = Image.Type.Sliced;
            closeImage.color = new Color(0.05f, 0.1f, 0.22f, 0.95f);
            Button closeButton = close.gameObject.AddComponent<Button>();
            closeButton.targetGraphic = closeImage;
            close.gameObject.AddComponent<AlienDefense.UI.UiPressScale>();
            TMP_Text x = NewText("X", close, "X", 38f, TitleMaterialPath);
            Stretch(x.rectTransform);

            // ---- toast
            RectTransform toast = NewRect("Toast", panel);
            // Just above the sheet (over the battlefield), so the Energy row stays readable under it.
            toast.anchorMin = toast.anchorMax = new Vector2(0.5f, 1f);
            toast.pivot = new Vector2(0.5f, 0f);
            toast.anchoredPosition = new Vector2(0f, 18f);
            toast.sizeDelta = new Vector2(940f, 104f);
            var toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            toastGroup.blocksRaycasts = false;
            toastGroup.interactable = false;
            Image toastImage = toast.gameObject.AddComponent<Image>();
            toastImage.sprite = bubble;
            toastImage.type = Image.Type.Sliced;
            toastImage.color = new Color(0.12f, 0.04f, 0.02f, 0.95f);
            toastImage.raycastTarget = false;
            TMP_Text toastText = NewText("Text", toast, "Need 4 more Energy", 32f, ButtonMaterialPath);
            Stretch(toastText.rectTransform);
            toastText.rectTransform.offsetMin = new Vector2(20f, 6f);
            toastText.rectTransform.offsetMax = new Vector2(-20f, -6f);
            toastText.color = new Color(1f, 0.82f, 0.5f);
            toastText.enableAutoSizing = true;
            toastText.fontSizeMin = 18f;
            toastText.fontSizeMax = 32f;
            toast.gameObject.SetActive(false);

            // ---- one-time bubble (full-screen blocker + card)
            RectTransform tutorial = NewRect("TutorialBubble", root);
            Stretch(tutorial);
            Image blocker = tutorial.gameObject.AddComponent<Image>();
            blocker.color = new Color(0f, 0f, 0f, 0.55f);
            blocker.raycastTarget = true;

            RectTransform card = NewRect("Card", tutorial);
            card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.3f);
            card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(960f, 520f);
            Image cardImage = card.gameObject.AddComponent<Image>();
            cardImage.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(PanelSpritePath);
            cardImage.type = Image.Type.Sliced;
            cardImage.color = new Color(0.07f, 0.17f, 0.32f, 0.98f);

            TMP_Text title = NewText("Title", card, "STRONGER TOWERS NEED MORE ENERGY", 38f, TitleMaterialPath);
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(1f, 1f);
            title.rectTransform.pivot = new Vector2(0.5f, 1f);
            title.rectTransform.offsetMin = new Vector2(30f, -110f);
            title.rectTransform.offsetMax = new Vector2(-30f, -24f);
            title.color = new Color(1f, 0.86f, 0.3f);
            title.enableAutoSizing = true;
            title.fontSizeMin = 24f;
            title.fontSizeMax = 38f;

            TMP_Text body = NewText("Body", card, "...", 30f, ButtonMaterialPath);
            body.rectTransform.anchorMin = new Vector2(0f, 0f);
            body.rectTransform.anchorMax = new Vector2(1f, 1f);
            body.rectTransform.offsetMin = new Vector2(40f, 130f);
            body.rectTransform.offsetMax = new Vector2(-40f, -116f);
            body.enableAutoSizing = true;
            body.fontSizeMin = 18f;
            body.fontSizeMax = 30f;
            body.textWrappingMode = TextWrappingModes.Normal;

            RectTransform got = NewRect("GotItButton", card);
            got.anchorMin = got.anchorMax = new Vector2(0.5f, 0f);
            got.pivot = new Vector2(0.5f, 0f);
            got.anchoredPosition = new Vector2(0f, 26f);
            got.sizeDelta = new Vector2(340f, 92f);
            Image gotImage = got.gameObject.AddComponent<Image>();
            gotImage.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(GreenButtonPath);
            gotImage.type = Image.Type.Sliced;
            Button gotButton = got.gameObject.AddComponent<Button>();
            gotButton.targetGraphic = gotImage;
            got.gameObject.AddComponent<AlienDefense.UI.UiPressScale>();
            TMP_Text gotText = NewText("Text", got, "GOT IT", 36f, TitleMaterialPath);
            Stretch(gotText.rectTransform);
            tutorial.gameObject.SetActive(false);
            tutorial.SetAsLastSibling();

            so.FindProperty("_energyText").objectReferenceValue = main;
            so.FindProperty("_energyDetailText").objectReferenceValue = detail;
            so.FindProperty("_closeButton").objectReferenceValue = closeButton;
            so.FindProperty("_toastGroup").objectReferenceValue = toastGroup;
            so.FindProperty("_toastText").objectReferenceValue = toastText;
            so.FindProperty("_tutorialRoot").objectReferenceValue = tutorial.gameObject;
            so.FindProperty("_tutorialTitle").objectReferenceValue = title;
            so.FindProperty("_tutorialBody").objectReferenceValue = body;
            so.FindProperty("_tutorialButton").objectReferenceValue = gotButton;
        }
    }
}
