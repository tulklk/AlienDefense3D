using System.Collections.Generic;
using System.IO;
using System.Linq;
using AlienDefense.Meta.Saucers;
using AlienDefense.UI.Saucers;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AlienDefense.EditorTools.Saucers
{
    /// <summary>Editor capture of the real Hangar UI (MainMenu opened additively, never saved). The panel is filled the
    /// way the presenter would from a SAMPLE state (owned / stars / card counts given here, clearly labelled in the file
    /// name) and the preview image gets an Editor render of the actual UFO_ProfilePreview with that saucer.
    /// Menu 52b. Evidence for Docs/Saucers/Review - the player's save is never read or written.</summary>
    public static class SaucerHangarCapture
    {
        public enum Mode { Main, Unlock, Upgrade, Reveal }

        [MenuItem("AlienDefense/Setup/52b. Capture Galactic Saucer Hangar UI")]
        private static void Menu()
        {
            Debug.Log(Capture("saucer_015", Mode.Main) + "\n" + Capture("saucer_006", Mode.Unlock) + "\n" + Capture("saucer_001", Mode.Upgrade) + "\n" + Capture("saucer_013", Mode.Reveal));
        }

        public static string Capture(string selectedId, Mode mode, int width = 1080, int height = 1920)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "ABORT: exit Play mode first";
            var catalog = AssetDatabase.LoadAssetAtPath<SaucerCatalog>(SaucerBuilder.CatalogPath);
            SaucerDefinition selected = catalog.Get(selectedId);
            Texture2D preview = RenderPreview(selected);
            const string path = "Assets/_Game/Scenes/Menu/MainMenu.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            string file = SaucerBuilder.ReviewDir + "/Hangar_" + selectedId + "_" + mode.ToString().ToLowerInvariant() + "_SAMPLE.png";
            try
            {
                SaucerHangarView view = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<SaucerHangarView>(true)).First();
                for (Transform t = view.transform; t != null; t = t.parent) t.gameObject.SetActive(true);
                view.Open();
                view.SetWallet(173330, 1590);
                view.SetOwnedCount(1, catalog.Count);
                // SAMPLE progression for the screenshot only (not the player's data): default owned at 2 stars, a few cards.
                int sampleIndex = 0;
                foreach (SaucerDefinition s in catalog.Saucers)
                {
                    SaucerCardView card = Object.Instantiate(view.CardTemplate, view.Grid);
                    card.gameObject.SetActive(true);
                    bool owned = s.IsDefault;
                    int cards = owned ? 12 : (sampleIndex * 7) % 45;
                    int goal = owned ? 20 : catalog.Progression.UnlockCards(s.Rarity);
                    card.Set(s, new SaucerCardState { Owned = owned, Equipped = owned, Selected = s == selected, Stars = owned ? 2 : 0, Cards = cards, CardsGoal = goal });
                    sampleIndex++;
                }

                view.CardTemplate.gameObject.SetActive(false);
                bool selOwned = selected.IsDefault;
                Color rarity = SaucerDefinition.RarityColor(selected.Rarity);
                view.SetDetail(selected.DisplayName, SaucerDefinition.RarityLabel(selected.Rarity), rarity, selected.Specialization, selOwned ? "EQUIPPED" : "LOCKED",
                    selOwned ? new Color(0.5f, 1f, 0.55f) : new Color(1f, 0.75f, 0.45f));
                view.SetStars(selOwned ? 2 : 0, selOwned);
                for (int a = 0; a < view.AbilityRowCount; a++) view.GetAbilityRow(a).Set(selected.Abilities[a], selOwned && selected.Abilities[a].StarRequired <= 2, true);
                view.SetAction(selOwned ? "EQUIPPED" : "UNLOCK", selOwned ? new Color(0.42f, 0.5f, 0.62f) : new Color(0.98f, 0.62f, 0.14f), !selOwned);
                view.SetUpgrade(selOwned, "UPGRADE");
                if (mode == Mode.Unlock || mode == Mode.Upgrade)
                {
                    bool up = mode == Mode.Upgrade;
                    int need = up ? catalog.Progression.StarUpgradeCards(selected.Rarity, 2) : catalog.Progression.UnlockCards(selected.Rarity);
                    int have = up ? 12 : 9;
                    SaucerAbility next = selected.Abilities.FirstOrDefault(a => a.StarRequired == (up ? 3 : 1));
                    view.ShowPopup(new SaucerHangarView.PopupContent
                    {
                        Title = up ? "UPGRADE SAUCER" : "UNLOCK SAUCER", Name = selected.DisplayName, Rarity = SaucerDefinition.RarityLabel(selected.Rarity), RarityColor = rarity,
                        Art = selected.CardArt, Fill = have / (float)need, Progress = have + " / " + need, Stars = up ? "2  >  3 stars" : "Unlocks at 1 star",
                        Message = "Saucer Card " + (up ? "upgrades" : "unlocks") + " are coming soon. Nothing will be spent.",
                        ShowAbility = true, AbilityIcon = next.Icon, AbilityName = "New: " + next.DisplayName + " (concept)", Confirm = "COMING SOON", CanConfirm = false,
                    });
                }

                if (mode == Mode.Reveal) view.PlayReveal("SAUCER UNLOCKED", selected.DisplayName, selected.CardArt, rarity, 1, true);
                view.Preview.texture = preview;

                Canvas canvas = view.GetComponentsInParent<Canvas>(true).Last();
                var keep = new HashSet<Canvas>(view.GetComponentsInParent<Canvas>(true));
                foreach (Canvas c in canvas.GetComponentsInChildren<Canvas>(true))
                    if (!keep.Contains(c) && !c.transform.IsChildOf(view.transform)) c.enabled = false;
                foreach (AlienDefense.UI.FullScreenBackdrop f in view.GetComponentsInChildren<AlienDefense.UI.FullScreenBackdrop>(false)) f.SendMessage("OnEnable");
                if (mode == Mode.Reveal) DG.Tweening.DOTween.CompleteAll(true); // final pose of the reveal

                var camGo = new GameObject("UiCam");
                SceneManager.MoveGameObjectToScene(camGo, scene);
                var cam = camGo.AddComponent<Camera>();
                cam.scene = scene;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                cam.orthographic = true;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 10f;
                var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;
                cam.aspect = width / (float)height;
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)canvas.transform);
                Canvas.ForceUpdateCanvases();
                cam.Render();
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new UnityEngine.Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                Directory.CreateDirectory(SaucerBuilder.ReviewDir);
                File.WriteAllBytes(file, tex.EncodeToPNG());
                cam.targetTexture = null;
                Object.DestroyImmediate(tex);
                Object.DestroyImmediate(rt);
                DG.Tweening.DOTween.KillAll();
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
                Object.DestroyImmediate(preview);
            }

            return "[HangarCapture] " + file;
        }

        private static Texture2D RenderPreview(SaucerDefinition saucer)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SaucerBuilder.Lights(scene);
                SaucerBuilder.Pose pose = SaucerBuilder.SpawnShowcase(scene);
                pose.Root.transform.rotation = Quaternion.Euler(0f, 180f - 25f, 0f); // the showcase angle (-25)
                SaucerBuilder.Apply(pose, saucer, 1.5f);
                Bounds b = SaucerBuilder.Bounds(pose.Root);
                return SaucerBuilder.Render(scene, b.center, Quaternion.Euler(15f, 0f, 0f), b.extents.magnitude * 2.3f, 30f, 768, 576, true);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
