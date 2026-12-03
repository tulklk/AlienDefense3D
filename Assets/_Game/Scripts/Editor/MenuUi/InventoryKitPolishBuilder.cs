using AlienDefense.UI.Inventory;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static AlienDefense.EditorTools.MenuUi.MenuUiFactory;

namespace AlienDefense.EditorTools.MenuUi
{
    /// <summary>Brings the Inventory tab (built by InventoryTabBuilder, menu 30) onto the shared UI kit without touching
    /// its logic: glossy highlight on every item card (template + the six UFO sockets, rarity tint still applies),
    /// soft powered glow behind the sockets, kit Evolve button and Power capsule. Idempotent; rerun after menu 30.</summary>
    public static class InventoryKitPolishBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";

        [MenuItem("AlienDefense/UI Kit/Polish Inventory Tab")]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(Build(true));
        }

        public static string Build(bool save)
        {
            if (EditorSceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var view = Object.FindFirstObjectByType<InventoryScreenView>(FindObjectsInactive.Include);
            if (view == null) return "[InventoryPolish] InventoryScreenView not found";
            int changed = 0;

            if (view.CardTemplate != null) changed += AddShine(view.CardTemplate.transform);
            foreach (InvItemCardView slot in view.Slots)
            {
                if (slot == null) continue;
                changed += AddShine(slot.transform);
                changed += AddSocketGlow(slot.transform);
            }

            if (view.UfoArea != null)
            {
                Transform evolve = view.UfoArea.transform.Find("EvolveButton");
                if (evolve != null && evolve.TryGetComponent(out UnityEngine.UI.Image evolveImg))
                {
                    evolveImg.sprite = Kit("Kit_Button_Blue");
                    evolveImg.type = UnityEngine.UI.Image.Type.Sliced;
                    evolveImg.color = Color.white;
                    ((RectTransform)evolve).sizeDelta = new Vector2(250f, 92f);
                    if (!evolve.GetComponent<AlienDefense.UI.Kit.UiPressScale>()) evolve.gameObject.AddComponent<AlienDefense.UI.Kit.UiPressScale>();
                    Transform dot = evolve.Find("Dot");
                    if (dot != null && dot.TryGetComponent(out UnityEngine.UI.Image dotImg))
                    {
                        dotImg.sprite = Kit("Kit_Dot");
                        dotImg.color = new Color(1f, 0.22f, 0.2f, 1f);
                    }

                    changed++;
                }

                Transform powerBg = view.UfoArea.transform.Find("PowerBonus/Bg");
                if (powerBg != null && powerBg.TryGetComponent(out UnityEngine.UI.Image powerImg))
                {
                    powerImg.sprite = Kit("Kit_Capsule");
                    powerImg.type = UnityEngine.UI.Image.Type.Sliced;
                    powerImg.color = Color.white;
                    changed++;
                }
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            if (save) EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            return "[InventoryPolish] restyled " + changed + " parts";
        }

        /// <summary>Top gloss over the card background (under the icon), one "KitShine" child, replaced on rerun.</summary>
        private static int AddShine(Transform card)
        {
            Transform old = card.Find("KitShine");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            Transform background = card.Find("Background");
            Image shine = Image(card, "KitShine", Kit("Kit_Shine"), new Color(1f, 1f, 1f, 0.42f), false, false);
            shine.type = UnityEngine.UI.Image.Type.Simple;
            shine.preserveAspect = false;
            RectTransform rt = shine.rectTransform;
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.offsetMin = new Vector2(10f, 0f);
            rt.offsetMax = new Vector2(-10f, -8f);
            rt.SetSiblingIndex(background != null ? background.GetSiblingIndex() + 1 : 0);
            return 1;
        }

        /// <summary>Soft cyan glow behind a UFO socket: kept as a sibling placed right before the slot.</summary>
        private static int AddSocketGlow(Transform slot)
        {
            Transform parent = slot.parent;
            string name = slot.name + "_Glow";
            Transform old = parent.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            Image glow = Image(parent, name, Kit("Kit_Glow"), new Color(0.35f, 0.95f, 1f, 0.38f), false, false);
            var src = (RectTransform)slot;
            RectTransform rt = glow.rectTransform;
            rt.anchorMin = src.anchorMin;
            rt.anchorMax = src.anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = src.anchoredPosition + Vector2.Scale(new Vector2(0.5f, 0.5f) - src.pivot, src.sizeDelta);
            rt.sizeDelta = src.sizeDelta * 1.55f;
            rt.SetSiblingIndex(slot.GetSiblingIndex());
            if (glow.TryGetComponent(out LayoutElement le)) le.ignoreLayout = true;
            return 1;
        }
    }
}
