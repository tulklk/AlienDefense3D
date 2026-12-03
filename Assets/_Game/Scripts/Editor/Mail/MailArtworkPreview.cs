using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AlienDefense.Mail;
using AlienDefense.UI;
using AlienDefense.UI.Mail;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AlienDefense.EditorTools.Mail
{
    /// <summary>Editor-only visual preview of the Galactic Mail screen with the current artwork. It copies the built screen
    /// from MainMenu into an isolated preview scene, fills it with QA FIXTURE data (no MailService, no save, no server, no
    /// Play mode), lays it out at real phone resolutions, measures overflow + the banner's on-screen pixels, and renders PNGs.
    /// The scene file is never saved or modified; every image carries an "EDITOR PREVIEW - QA FIXTURE DATA" label.</summary>
    public static class MailArtworkPreview
    {
        public const string OutDir = "Docs/Mail/Review/Artwork";
        public const float ReferenceHeight = 2280f; // MainMenu CanvasScaler: 1080x2280, match height

        public static readonly Vector2Int[] Resolutions =
        {
            new Vector2Int(1080, 2400), new Vector2Int(1080, 1920), new Vector2Int(720, 1600), new Vector2Int(1440, 3200),
        };

        public enum State
        {
            Inbox,
            Offline,
            Detail,
            DetailClaimed,
            Empty,
        }

        public sealed class Result
        {
            public Vector2Int Resolution;
            public State State;
            public string File;
            public Vector2 CanvasUnits;
            public Vector2 BannerPixels;
            public readonly List<string> Issues = new List<string>();
        }

        [MenuItem("AlienDefense/Art/Galactic Mail Artwork Preview (render)", false, 61)]
        private static void MenuRender()
        {
            List<Result> r = Run(true);
            Debug.Log("[MailArtworkPreview] " + r.Count + " renders, " + r.Sum(x => x.Issues.Count) + " layout issue(s) -> " + OutDir);
        }

        /// <summary>Lays out every state at every resolution; renders PNGs when render is true. Returns the measurements.</summary>
        public static List<Result> Run(bool render, IEnumerable<State> states = null)
        {
            var results = new List<Result>();
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[MailArtworkPreview] not in Play mode (the preview is an Editor tool).");
                return results;
            }

            Scene opened = default;
            MailCenterView source = FindView();
            if (source == null)
            {
                opened = EditorSceneManager.OpenScene(MailArtwork.ScenePath, OpenSceneMode.Additive);
                source = FindView();
            }

            Scene preview = EditorSceneManager.NewPreviewScene();
            var catalog = AssetDatabase.LoadAssetAtPath<MailCatalog>(MailArtwork.CatalogPath);
            try
            {
                if (source == null || catalog == null)
                {
                    Debug.LogError("[MailArtworkPreview] MailCenterView / MailCatalog not found - run the Mail Center builder first.");
                    return results;
                }

                if (render) Directory.CreateDirectory(OutDir);
                foreach (State st in states ?? (State[])Enum.GetValues(typeof(State)))
                foreach (Vector2Int res in Resolutions)
                {
                    results.Add(RenderOne(source, catalog, preview, st, res, render));
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
                if (opened.IsValid()) EditorSceneManager.CloseScene(opened, true); // opened read-only by us: never saved
            }

            return results;
        }

        private static MailCenterView FindView()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene s = SceneManager.GetSceneAt(i);
                if (!s.isLoaded) continue;
                foreach (GameObject root in s.GetRootGameObjects())
                {
                    MailCenterView v = root.GetComponentInChildren<MailCenterView>(true);
                    if (v != null) return v;
                }
            }

            return null;
        }

        private static Result RenderOne(MailCenterView source, MailCatalog catalog, Scene preview, State state, Vector2Int res, bool render)
        {
            var result = new Result { Resolution = res, State = state };
            var camGo = new GameObject("MailPreviewCamera");
            SceneManager.MoveGameObjectToScene(camGo, preview);
            var cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.scene = preview;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.orthographic = true;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            var rt = new RenderTexture(res.x, res.y, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            cam.targetTexture = rt;

            var holder = new GameObject("MailPreviewRoot");
            SceneManager.MoveGameObjectToScene(holder, preview);
            GameObject copy = Object.Instantiate(source.gameObject, holder.transform);
            copy.SetActive(true);
            try
            {
                var canvas = copy.GetComponent<Canvas>();
                if (canvas == null) canvas = copy.AddComponent<Canvas>();
                canvas.overrideSorting = false;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 10f;
                foreach (CanvasScaler sc in copy.GetComponentsInChildren<CanvasScaler>(true)) sc.enabled = false;
                canvas.scaleFactor = res.y / ReferenceHeight;
                foreach (SafeAreaFitter f in copy.GetComponentsInChildren<SafeAreaFitter>(true))
                {
                    f.enabled = false;
                    var r = (RectTransform)f.transform;
                    r.anchorMin = Vector2.zero;
                    r.anchorMax = Vector2.one;
                    r.offsetMin = r.offsetMax = Vector2.zero;
                }

                var view = copy.GetComponent<MailCenterView>();
                MailArtSlots slots = MailArtworkBinder.ApplyView(view, catalog.StatusArt);
                Fill(view, catalog, slots, state);
                AddLabel(copy.transform, view, $"EDITOR PREVIEW - QA FIXTURE DATA - {res.x}x{res.y} - {state}");

                Canvas.ForceUpdateCanvases();
                MailArtworkBinder.FitRows(view); // footer fit uses the real canvas width (runtime: OnRectTransformDimensionsChange)

                foreach (RectTransform r in copy.GetComponentsInChildren<RectTransform>(false)) LayoutRebuilder.MarkLayoutForRebuild(r);
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)copy.transform);
                Canvas.ForceUpdateCanvases();
                foreach (TMP_Text t in copy.GetComponentsInChildren<TMP_Text>(false)) t.ForceMeshUpdate();

                var root = (RectTransform)copy.transform;
                result.CanvasUnits = root.rect.size;
                Measure(view, root, canvas.scaleFactor, result);

                if (render)
                {
                    cam.Render();
                    var tex = new Texture2D(res.x, res.y, TextureFormat.RGB24, false);
                    RenderTexture prev = RenderTexture.active;
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, res.x, res.y), 0, 0);
                    tex.Apply();
                    RenderTexture.active = prev;
                    result.File = $"{OutDir}/MailArt_{state}_{res.x}x{res.y}.png";
                    File.WriteAllBytes(result.File, tex.EncodeToPNG());
                    Object.DestroyImmediate(tex);
                }
            }
            finally
            {
                cam.targetTexture = null;
                rt.Release();
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(holder);
                Object.DestroyImmediate(camGo);
            }

            return result;
        }

        // ------------------------------------------------------------------ fixture data (clearly fake, never saved)

        private static MailMessage Msg(MailCategory c, string subject, string preview, int hoursAgo, MailOrigin origin = MailOrigin.Catalog) =>
            new MailMessage
            {
                Category = c, Origin = origin, Subject = subject, PreviewText = preview, SenderDisplayName = "Galactic Command",
                CreatedAtUtcTicks = new DateTime(2026, 12, 2, 9, 0, 0, DateTimeKind.Utc).AddHours(-hoursAgo).Ticks,
            };

        private static void Fill(MailCenterView v, MailCatalog cat, MailArtSlots slots, State state)
        {
            bool detail = state == State.Detail || state == State.DetailClaimed;
            v.InboxPanel?.SetActive(!detail);
            v.DetailPanel?.SetActive(detail);
            v.ConfirmDialog?.SetActive(false);
            v.SummaryDialog?.SetActive(false);
            v.Toast?.SetActive(false);
            if (v.UnreadCounter != null) v.UnreadCounter.text = state == State.Empty ? "All read" : "3 unread";
            for (int i = 0; i < v.TabImages.Length; i++)
            {
                if (v.TabImages[i] != null) v.TabImages[i].sprite = i == 0 ? v.TabSelected : v.TabNormal;
            }

            bool offline = state == State.Offline;
            v.StatusBar?.SetActive(offline);
            if (v.StatusText != null) v.StatusText.text = offline ? "Connection lost. Please reconnect to receive new mail." : string.Empty;
            MailArtworkBinder.SetStatusGlyph(slots, v.StatusText, offline ? cat.StatusArt.Offline : null);

            if (!detail)
            {
                bool empty = state == State.Empty;
                v.EmptyState?.SetActive(empty);
                if (v.EmptyTitle != null) v.EmptyTitle.text = "Your inbox is empty.";
                if (v.EmptyBody != null) v.EmptyBody.text = "No new transmissions from Galactic Command.";
                if (v.CardTemplate != null) v.CardTemplate.gameObject.SetActive(false);
                if (v.ShowMoreButton != null) v.ShowMoreButton.gameObject.SetActive(false);
                if (empty) return;
                var rows = new (MailMessage m, bool unread, bool gift, bool claimed, bool expired, bool pending)[]
                {
                    (Msg(MailCategory.EventRewards, "Cosmic Treasure rewards", "Your event chest is ready to claim.", 1), true, true, false, false, false),
                    (Msg(MailCategory.Maintenance, "Scheduled maintenance", "Servers rest for 30 minutes tonight.", 3, MailOrigin.LiveOpsAnnouncement), true, false, false, false, false),
                    (Msg(MailCategory.Compensation, "Galactic Mail Recovery QA", "Thank you for your patience, Commander.", 5), false, true, false, false, true),
                    (Msg(MailCategory.RankingRewards, "Season ranking rewards", "Top 10 % of the galaxy - well done!", 26), false, true, true, false, false),
                    (Msg(MailCategory.DailyLogin, "Daily login bonus", "Day 3 reward waiting in your hangar.", 50), false, true, false, true, false),
                    (Msg(MailCategory.Welcome, "Welcome, Commander!", "Your saucer is fuelled and the base is waiting.", 90), false, false, false, false, false),
                };
                foreach ((MailMessage m, bool unread, bool gift, bool claimed, bool expired, bool pending) in rows)
                {
                    MailCardView card = Object.Instantiate(v.CardTemplate, v.ListContent);
                    card.gameObject.SetActive(true);
                    MailArtworkBinder.ApplyCard(card, cat.StatusArt);
                    card.Bind(m.Subject, m.PreviewText, m.SentAtUtc.ToString("yyyy-MM-dd HH:mm"), cat.GetIcon(m), cat.GetFrameColor(m.Category),
                        unread, gift, claimed, expired, pending, false);
                }

                return;
            }

            bool claimedState = state == State.DetailClaimed;
            MailMessage d = Msg(claimedState ? MailCategory.RankingRewards : MailCategory.EventRewards,
                claimedState ? "Season ranking rewards" : "Cosmic Treasure rewards", "", 1);
            if (v.Banner != null)
            {
                v.Banner.sprite = cat.GetBanner(d);
                MailArtworkBinder.FitBanner(slots, v.Banner.sprite);
            }

            if (v.BannerDate != null) v.BannerDate.text = "2026-12-02 08:00";
            if (v.DetailIcon != null) v.DetailIcon.sprite = cat.GetIcon(d);
            if (v.DetailSubject != null) v.DetailSubject.text = d.Subject;
            if (v.DetailSender != null) v.DetailSender.text = "From: Galactic Command";
            if (v.Body != null) v.Body.text = "QA FIXTURE TEXT. Commander, your rewards from the last operation have arrived. Claim them before the transmission expires.";
            v.RewardsSection?.SetActive(true);
            if (v.RewardTemplate != null && v.RewardGrid != null)
            {
                v.RewardTemplate.gameObject.SetActive(false);
                foreach ((Sprite icon, string amount) in new[] { (v.CoinIcon, "1.5K"), (v.GemIcon, "25"), (v.XpIcon, "300") })
                {
                    var tile = Object.Instantiate(v.RewardTemplate, v.RewardGrid);
                    tile.gameObject.SetActive(true);
                    tile.Bind(icon, amount, null, claimedState ? new Color(0.7f, 0.74f, 0.8f, 1f) : Color.white);
                }
            }

            if (v.ClaimLabel != null) v.ClaimLabel.text = claimedState ? "Claimed" : "Claim";
            if (v.ClaimImage != null) v.ClaimImage.sprite = claimedState ? v.ClaimedSprite : v.ClaimSprite;
            MailArtworkBinder.SetClaimedStamp(slots, cat.StatusArt.ClaimedStamp, claimedState);
            v.ExpiryRow?.SetActive(!claimedState);
            if (v.ExpiryText != null) v.ExpiryText.text = "Expires in 2d 4h";
            MailArtworkBinder.SetExpiryGlyph(slots, v.ExpiryText, cat.StatusArt.Clock);
            v.PrevButton?.gameObject.SetActive(true);
            v.NextButton?.gameObject.SetActive(true);
        }

        private static void AddLabel(Transform root, MailCenterView v, string text)
        {
            var go = new GameObject("PreviewLabel", typeof(RectTransform));
            var r = (RectTransform)go.transform;
            r.SetParent(root, false);
            r.anchorMin = new Vector2(0f, 0f);
            r.anchorMax = new Vector2(1f, 0f);
            r.pivot = new Vector2(0.5f, 0f);
            r.sizeDelta = new Vector2(0f, 40f);
            r.anchoredPosition = new Vector2(0f, 6f);
            var t = go.AddComponent<TextMeshProUGUI>();
            if (v.UnreadCounter != null) t.font = v.UnreadCounter.font;
            t.text = text;
            t.fontSize = 24f;
            t.color = new Color(1f, 0.85f, 0.2f, 0.95f);
            t.alignment = TextAlignmentOptions.Center;
            t.raycastTarget = false;
        }

        // ------------------------------------------------------------------ responsive measurements

        private static void Measure(MailCenterView v, RectTransform root, float scale, Result result)
        {
            Rect canvas = root.rect;
            void Inside(Component c, string name)
            {
                if (c == null || !c.gameObject.activeInHierarchy) return;
                Rect r = RectIn(root, (RectTransform)c.transform);
                const float tol = 2f;
                if (r.xMin < canvas.xMin - tol || r.xMax > canvas.xMax + tol || r.yMin < canvas.yMin - tol || r.yMax > canvas.yMax + tol)
                {
                    result.Issues.Add($"{name} outside the screen ({r.xMin:0},{r.yMin:0})-({r.xMax:0},{r.yMax:0}) vs canvas {canvas.width:0}x{canvas.height:0}");
                }
            }

            Inside(v.Window, "Window");
            Inside(v.CloseButton, "Close button");
            Inside(v.RefreshButton, "Refresh button");
            Inside(v.ClaimAllButton, "Read & Claim All");
            Inside(v.DeleteAllReadButton, "Delete all read");
            Inside(v.BackButton, "Back");
            Inside(v.PrevButton, "Prev arrow");
            Inside(v.NextButton, "Next arrow");
            Inside(v.ClaimButton, "Claim button");
            Inside(v.DeleteButton, "Delete button");
            Inside(v.DetailBackButton, "Detail back");
            for (int i = 0; i < v.TabButtons.Length; i++) Inside(v.TabButtons[i], "Tab " + i);
            if (v.ListContent != null)
            {
                foreach (MailCardView c in v.ListContent.GetComponentsInChildren<MailCardView>(false))
                {
                    Inside(c, "Card");
                    foreach (TMP_Text t in c.GetComponentsInChildren<TMP_Text>(false).Where(x => x.name == "Subject" || x.name == "Preview"))
                    {
                        // the rendered text (not its box) must not run under a visible right-side tag
                        float textRight = RectIn(root, t.rectTransform).xMin + Mathf.Min(t.preferredWidth, t.rectTransform.rect.width) * t.rectTransform.lossyScale.x / root.lossyScale.x;
                        foreach (GameObject tag in new[] { c.PendingTag, c.ExpiredTag, c.ClaimedCheck })
                        {
                            if (tag == null || !tag.activeInHierarchy) continue;
                            Rect tr = RectIn(root, (RectTransform)tag.transform);
                            Rect txt = RectIn(root, t.rectTransform);
                            bool rowsOverlap = txt.yMin < tr.yMax && txt.yMax > tr.yMin;
                            if (rowsOverlap && textRight > tr.xMin + 1f) result.Issues.Add($"card text \"{Short(t.text)}\" runs under the {tag.name} tag");
                        }
                    }
                }
            }

            foreach (TMP_Text t in root.GetComponentsInChildren<TMP_Text>(false))
            {
                if (t.name == "PreviewLabel" || string.IsNullOrEmpty(t.text)) continue;
                if (t.isTextOverflowing && t.overflowMode == TextOverflowModes.Overflow)
                {
                    result.Issues.Add($"text overflows: {Path(t.transform, root)} \"{Short(t.text)}\"");
                }
            }

            if (v.Banner != null && v.Banner.gameObject.activeInHierarchy)
            {
                Transform mask = v.Banner.transform.parent;
                Rect m = ((RectTransform)mask).rect;
                result.BannerPixels = new Vector2(m.width * scale, m.height * scale);
            }
        }

        private static Rect RectIn(RectTransform root, RectTransform r)
        {
            var c = new Vector3[4];
            r.GetWorldCorners(c);
            Vector3 a = root.InverseTransformPoint(c[0]), b = root.InverseTransformPoint(c[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        private static string Path(Transform t, Transform root)
        {
            string p = t.name;
            while (t.parent != null && t.parent != root)
            {
                t = t.parent;
                p = t.name + "/" + p;
            }

            return p;
        }

        private static string Short(string s) => s.Length > 40 ? s.Substring(0, 40) + "..." : s;
    }
}
