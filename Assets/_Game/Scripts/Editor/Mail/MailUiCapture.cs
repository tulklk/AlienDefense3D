using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using AlienDefense.Mail;
using AlienDefense.Meta;
using AlienDefense.Save;
using AlienDefense.UI;
using AlienDefense.UI.Mail;
using AlienDefense.UI.Shop;
using DG.Tweening;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AlienDefense.EditorTools.Mail
{
    /// <summary>Galactic Mail UI V2 visual QA. Copies the built Mail screen (and, for the shortcut shot, the whole MainMenu
    /// canvas) into an isolated preview scene and drives the REAL MailCenterPresenter with a fixture MailService: a temporary
    /// profile under Application.temporaryCachePath (deleted afterwards), fixture mails, a fixed clock. Nothing is claimed,
    /// granted, sent or saved; no Play mode; MainMenu is never saved. Every image is labelled "QA FIXTURE".</summary>
    public static class MailUiCapture
    {
        public const string OutRoot = "Docs/Mail/Review/UIV2";
        private const float ReferenceHeight = 2280f;
        private static readonly DateTime Now = new DateTime(2026, 12, 2, 9, 0, 0, DateTimeKind.Utc);

        public static readonly Vector2Int[] Resolutions =
        {
            new Vector2Int(1080, 2400), new Vector2Int(1080, 1920), new Vector2Int(720, 1600), new Vector2Int(1440, 3200),
        };

        public sealed class Shot
        {
            public string Name, File;
            public Vector2Int Resolution;
            public readonly List<string> Issues = new List<string>();
            public readonly List<string> Notes = new List<string>();
        }

        [MenuItem("AlienDefense/Art/Galactic Mail UI V2 Capture (QA fixtures)", false, 62)]
        private static void Menu()
        {
            List<Shot> shots = Run("after");
            Debug.Log($"[MailUiCapture] {shots.Count} shots, {shots.Sum(s => s.Issues.Count)} issue(s) -> {OutRoot}/after");
            foreach (Shot s in shots.Where(s => s.Issues.Count > 0)) Debug.LogWarning($"[MailUiCapture] {s.Name}: {string.Join(" | ", s.Issues)}");
        }

        // ------------------------------------------------------------------ fixtures

        private static MailMessage M(string id, MailCategory c, string subject, string preview, string body, int hoursAgo, params MailAttachment[] att) =>
            new MailMessage
            {
                MailId = "qa_ui_" + id, Origin = MailOrigin.Catalog, Category = c, SenderDisplayName = "Galactic Command",
                Subject = subject, PreviewText = preview, Body = body,
                CreatedAtUtcTicks = Now.AddHours(-hoursAgo).Ticks, DeliverAtUtcTicks = Now.AddHours(-hoursAgo).Ticks,
                Attachments = new List<MailAttachment>(att),
            };

        private static List<MailMessage> Fixtures(MetaItemCatalog items)
        {
            string item1 = items != null && items.Items.Count > 0 ? items.Items[0].Id : null;
            string item2 = items != null && items.Items.Count > 1 ? items.Items[1].Id : null;
            var daily = new List<MailAttachment>
            {
                new MailAttachment(MailAttachmentType.Coins, 1500), new MailAttachment(MailAttachmentType.Gems, 10),
                new MailAttachment(MailAttachmentType.PlayEnergy, 30), new MailAttachment(MailAttachmentType.PlayerXp, 300),
            };
            if (item1 != null) daily.Add(new MailAttachment(MailAttachmentType.Item, 3, item1));
            if (item2 != null) daily.Add(new MailAttachment(MailAttachmentType.Item, 2, item2));

            MailMessage sorry = M("sorry", MailCategory.Compensation, "Sorry for the Trouble", "A gift from the support team.",
                "<b>Hello, Commander!</b>\n\nWe are sorry for the connection issues during the last event. Please accept this gift from the support team.", 70,
                new MailAttachment(MailAttachmentType.Gems, 50));
            sorry.ExpiresAtUtcTicks = Now.AddDays(24).Ticks;
            MailMessage expired = M("expired", MailCategory.RankingRewards, "Weekly Ranking Rewards", "Your ranking chest has expired.", "QA fixture: expired reward mail.", 200,
                new MailAttachment(MailAttachmentType.Coins, 800));
            expired.ExpiresAtUtcTicks = Now.AddDays(-1).Ticks;
            // same rich text as the bundled "Long transmission (QA)" sample (orange section titles, cyan words, bold / italic)
            var longBody = new System.Text.StringBuilder("<b>Long transmission (QA fixture)</b>\n\n");
            for (int i = 1; i <= 8; i++)
            {
                longBody.Append("<color=#FF9B4A><b>Section ").Append(i).Append(":</b></color> ")
                    .Append("This paragraph checks wrapping, scrolling and readability of long developer notes in the mail detail screen. ")
                    .Append("It contains <b>bold</b>, <i>italic</i> and <color=#7CF0FF>coloured</color> words.\n\n");
            }

            longBody.Append("<b>End of transmission.</b>");

            return new List<MailMessage>
            {
                M("daily", MailCategory.DailyLogin, "Daily Login Rewards", "Here are your unclaimed rewards.", "QA fixture: daily login rewards with many attachments.", 2, daily.ToArray()),
                M("zombie", MailCategory.EventRewards, "Zombie Invasion Completed", "Your event rewards are ready.", "QA fixture: event rewards.", 5, new MailAttachment(MailAttachmentType.Gems, 25)),
                M("season", MailCategory.SeasonRewards, "Galactic Season Results", "Your season rewards await.", "QA fixture: claimed season rewards.", 26, new MailAttachment(MailAttachmentType.Coins, 2000)),
                M("maint", MailCategory.Maintenance, "Scheduled Maintenance", "Important server announcement.", "QA fixture: informational mail without rewards.\n\nServers rest for 30 minutes on Friday at 02:00 UTC.", 50),
                sorry,
                M("dev", MailCategory.DeveloperUpdate, "Developer Update", "Discover the latest improvements.", longBody.ToString(), 90),
                M("long", MailCategory.CampaignRewards, "Operation Nebula Shield: Extended Deep-Space Recon Debrief and Bonus Rewards",
                    "A very long preview line that keeps going to check that the ellipsis only appears when the text really runs out of room.", "QA fixture: long subject.", 110,
                    new MailAttachment(MailAttachmentType.Coins, 750)),
                M("clan", MailCategory.ClanRewards, "Clan War Rewards", "Processing your clan chest.", "QA fixture: pending claim.", 130, new MailAttachment(MailAttachmentType.Gems, 15)),
                expired,
            };
        }

        internal sealed class ListSource : IMailSource
        {
            public readonly List<MailMessage> Mails = new List<MailMessage>();
            public void Collect(DateTime utcNow, List<MailMessage> into) => into.AddRange(Mails);
        }

        private sealed class OfflineBackend : IOnlineMailBackend
        {
            private static Task<T> Fail<T>() => Task.FromException<T>(new MailBackendException("network", true));
            public Task<MailInboxDataDto> FetchAsync() => Fail<MailInboxDataDto>();
            public Task<MailClaimDataDto> ClaimAsync(string mailId) => Fail<MailClaimDataDto>();
            public Task MarkReadAsync(IReadOnlyList<string> mailIds) => Fail<bool>();
            public Task<int> DeleteAsync(IReadOnlyList<string> mailIds) => Fail<int>();
            public Task AckAsync(IReadOnlyList<string> transactionIds) => Fail<bool>();
        }

        // ------------------------------------------------------------------ run

        /// <summary>Captures every fixture state at 1080x2400 plus the responsive set at all 4 resolutions into OutRoot/&lt;tag&gt;.</summary>
        public static List<Shot> Run(string tag) => Run(tag, OutRoot);

        public const string PremiumRoot = "Docs/Mail/Review/PremiumUIV31";

        public static List<Shot> Run(string tag, string root)
        {
            var shots = new List<Shot>();
            if (EditorApplication.isPlayingOrWillChangePlaymode) return shots;
            string dir = root + "/" + tag;
            Directory.CreateDirectory(dir);

            Scene opened = default;
            GameObject canvasRoot = FindMainCanvas();
            if (canvasRoot == null)
            {
                opened = EditorSceneManager.OpenScene(MailArtwork.ScenePath, OpenSceneMode.Additive);
                canvasRoot = FindMainCanvas();
            }

            string tempDir = Path.Combine(Application.temporaryCachePath, "MailUiCapture_" + Guid.NewGuid().ToString("N"));
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                MailCenterView source = canvasRoot != null ? canvasRoot.GetComponentInChildren<MailCenterView>(true) : null;
                var catalog = AssetDatabase.LoadAssetAtPath<MailCatalog>(MailArtwork.CatalogPath);
                var items = AssetDatabase.LoadAssetAtPath<MetaItemCatalog>("Assets/_Game/Data/Meta/MetaItemCatalog.asset");
                if (source == null || catalog == null) throw new InvalidOperationException("MailCenterView / MailCatalog not found");

                var states = new (string name, bool responsive, Action<MailCenterPresenter, MailService> act, bool empty, bool offline)[]
                {
                    ("01_inbox_all", true, (p, m) => { }, false, false),
                    ("02_inbox_unread", false, (p, m) => Call(p, "SelectFilter", MailFilter.Unread), false, false),
                    ("03_inbox_rewards", false, (p, m) => Call(p, "SelectFilter", MailFilter.Rewards), false, false),
                    ("03b_unread_tab_all_read_footer_state", false, (p, m) =>
                    {
                        var list = new List<MailEntry>();
                        m.GetEntries(MailFilter.All, list);
                        foreach (MailEntry e in list) m.MarkRead(e.Id); // read state in the temporary profile only
                        Call(p, "SelectFilter", MailFilter.Unread);
                    }, false, false),
                    ("04_inbox_empty", true, (p, m) => { }, true, false),
                    ("05_inbox_offline", false, (p, m) => { }, false, true),
                    ("05b_detail_event", false, (p, m) => Call(p, "OpenDetail", "qa_ui_zombie"), false, false),
                    ("06_detail_daily_many_rewards", true, (p, m) => Call(p, "OpenDetail", "qa_ui_daily"), false, false),
                    ("07_detail_compensation_one_reward", true, (p, m) => Call(p, "OpenDetail", "qa_ui_sorry"), false, false),
                    ("08_detail_info_no_reward", false, (p, m) => Call(p, "OpenDetail", "qa_ui_maint"), false, false),
                    ("09_detail_long_content", false, (p, m) => Call(p, "OpenDetail", "qa_ui_dev"), false, false),
                    ("09b_detail_long_content_scrolled_to_end", false, (p, m) => { Call(p, "OpenDetail", "qa_ui_dev"); ScrollToEnd(p); }, false, false),
                    ("10_detail_long_subject", false, (p, m) => Call(p, "OpenDetail", "qa_ui_long"), false, false),
                    ("11_detail_expired", false, (p, m) => Call(p, "OpenDetail", "qa_ui_expired"), false, false),
                    ("12_detail_claimed", false, (p, m) => Call(p, "OpenDetail", "qa_ui_season"), false, false),
                    ("13_detail_pending", false, (p, m) => Call(p, "OpenDetail", "qa_ui_clan"), false, false),
                    ("15_reward_popup_SIMULATION", true, (p, m) =>
                    {
                        // labelled visual simulation: the popup is shown with the fixture's attachments; nothing is claimed or granted
                        Call(p, "OpenDetail", "qa_ui_daily");
                        MailEntry e = m.Find("qa_ui_daily");
                        p.GetType().GetMethod("ShowSummary", BindingFlags.Instance | BindingFlags.NonPublic)
                            .Invoke(p, new object[] { "Rewards Claimed!", "SIMULATION - QA fixture, nothing granted", new List<MailAttachment>(e.Message.Attachments) });
                    }, false, false),
                };

                int run = 0;
                foreach (var st in states)
                foreach (Vector2Int res in st.responsive ? Resolutions : new[] { Resolutions[0] })
                {
                    string profileDir = tempDir + "/" + run++;
                    var save = new SaveService(new SaveFileRepository(profileDir));
                    var profile = new PlayerProfileService(save, save.LoadOrCreateDefault(null, "L1"));
                    var src = new ListSource();
                    if (!st.empty) src.Mails.AddRange(Fixtures(items));
                    // fixture states written only into the temporary profile (no grant, no transaction, no server)
                    profile.MarkMailRead("qa_ui_maint", Now);
                    profile.MarkMailRead("qa_ui_dev", Now);
                    profile.MarkMailRead("qa_ui_season", Now);
                    profile.SetMailClaimState("qa_ui_season", (int)MailClaimState.Claimed, "qa_fixture", Now);
                    profile.SetMailClaimState("qa_ui_clan", (int)MailClaimState.Pending, "qa_fixture", Now);
                    var mail = new MailService(profile, catalog, items, () => Now, new IMailSource[] { src }, new MockMailRewardSink(), new MockMailRewardSink(),
                        st.offline ? new OfflineBackend() : null);

                    var shot = new Shot { Name = st.name, Resolution = res, File = $"{dir}/{st.name}_{res.x}x{res.y}.png" };
                    Render(source.gameObject, preview, res, shot, copy =>
                    {
                        var view = copy.GetComponent<MailCenterView>();
                        var presenter = copy.AddComponent<MailCenterPresenter>();
                        var so = new SerializedObject(presenter);
                        so.FindProperty("_view").objectReferenceValue = view;
                        so.ApplyModifiedPropertiesWithoutUndo();
                        presenter.Initialize(mail, items);
                        presenter.Open();
                        st.act(presenter, mail);
                        DOTween.CompleteAll(true);
                        DOTween.KillAll();
                        return view;
                    }, $"QA FIXTURE - EDITOR RENDER - {res.x}x{res.y} - {st.name}", st.name.Contains("scrolled_to_end"));
                    shots.Add(shot);
                }

                // MainMenu shortcut: the whole MainMenu canvas as saved in the scene (other panels keep their saved state)
                foreach (Vector2Int res in Resolutions)
                {
                    var shot = new Shot { Name = "14_mainmenu_shortcut", Resolution = res, File = $"{dir}/14_mainmenu_shortcut_{res.x}x{res.y}.png" };
                    Render(canvasRoot, preview, res, shot, copy =>
                    {
                        Transform panel = copy.transform.Find("MailCenterPanel");
                        if (panel != null) panel.gameObject.SetActive(false);
                        MailShortcutView sc = copy.GetComponentInChildren<MailShortcutView>(true);
                        if (sc != null)
                        {
                            sc.gameObject.SetActive(true);
                            sc.SetState(3, 2, false);
                            MeasureShortcut(copy, sc, shot);
                        }
                        else shot.Issues.Add("MailShortcutView not found");

                        return null;
                    }, $"QA FIXTURE - EDITOR RENDER - {res.x}x{res.y} - MainMenu (3D world not rendered)");
                    shots.Add(shot);
                }
            }
            finally
            {
                DOTween.KillAll();
                EditorSceneManager.ClosePreviewScene(preview);
                if (opened.IsValid()) EditorSceneManager.CloseScene(opened, true); // opened read-only by us: never saved
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }

            WriteIndex(dir, tag, shots);
            return shots;
        }

        /// <summary>Completes and kills every tween (Editor previews / tests: the UI shows its final animated state).</summary>
        public static void SettleTweens()
        {
            DOTween.CompleteAll(true);
            DOTween.KillAll();
        }

        /// <summary>Lays the detail out, then scrolls it to the very end (proves the last line is reachable).</summary>
        private static void ScrollToEnd(MailCenterPresenter p)
        {
            var v = (MailCenterView)p.GetType().GetField("_view", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(p);
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(v.DetailScroll.content);
            v.DetailScroll.verticalNormalizedPosition = 0f;
        }

        internal static void Call(object target, string method, object arg)
        {
            MethodInfo m = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            m?.Invoke(target, new[] { arg });
        }

        internal static GameObject FindMainCanvas()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene s = SceneManager.GetSceneAt(i);
                if (!s.isLoaded) continue;
                foreach (GameObject root in s.GetRootGameObjects())
                {
                    if (root.name == "Canvas" && root.GetComponentInChildren<MailCenterView>(true) != null) return root;
                }
            }

            return null;
        }

        // ------------------------------------------------------------------ render + measure

        internal static void Render(GameObject source, Scene preview, Vector2Int res, Shot shot, Func<GameObject, MailCenterView> setup, string label, bool scrollEnd = false,
            Action<MailCenterView, RectTransform, Shot> extraMeasure = null)
        {
            var camGo = new GameObject("MailCaptureCamera");
            SceneManager.MoveGameObjectToScene(camGo, preview);
            var cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.scene = preview;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.05f, 0.16f, 1f);
            cam.orthographic = true;
            var rt = new RenderTexture(res.x, res.y, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            cam.targetTexture = rt;
            var holder = new GameObject("MailCaptureRoot");
            SceneManager.MoveGameObjectToScene(holder, preview);
            GameObject copy = Object.Instantiate(source, holder.transform);
            copy.SetActive(true);
            AlienDefense.UI.Social.AvatarCharacterAnimator.CopyPoses(source, copy); // live avatar pose (runtime state is not cloned)
            try
            {
                Canvas canvas = copy.GetComponent<Canvas>();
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

                Canvas.ForceUpdateCanvases(); // the real screen size first, then the presenter binds (as on a device)
                MailCenterView view = setup(copy);
                AddLabel(copy.transform, label);
                for (int pass = 0; pass < 2; pass++)
                {
                    Canvas.ForceUpdateCanvases();
                    LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)copy.transform);
                    foreach (RectTransform r in copy.GetComponentsInChildren<RectTransform>(false)) LayoutRebuilder.ForceRebuildLayoutImmediate(r);
                }

                // ScrollRect does its scrollbar auto-hide in LateUpdate (runtime); run it once so the render matches a device frame
                MethodInfo late = typeof(ScrollRect).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
                foreach (ScrollRect sr in copy.GetComponentsInChildren<ScrollRect>(false))
                {
                    late?.Invoke(sr, null);
                    // in Edit mode ScrollRect treats scrolling as always needed; apply the Play-mode auto-hide rule explicitly
                    if (sr.verticalScrollbar != null && sr.verticalScrollbarVisibility != ScrollRect.ScrollbarVisibility.Permanent)
                        sr.verticalScrollbar.gameObject.SetActive(sr.content.rect.height > sr.viewport.rect.height + 0.01f);
                }

                Canvas.ForceUpdateCanvases();

                if (scrollEnd && view != null && view.DetailScroll != null)
                {
                    view.DetailScroll.verticalNormalizedPosition = 0f;
                    Canvas.ForceUpdateCanvases();
                    MeasureScrollEnd(view, (RectTransform)copy.transform, shot);
                }

                Canvas.ForceUpdateCanvases();
                foreach (TMP_Text t in copy.GetComponentsInChildren<TMP_Text>(false)) t.ForceMeshUpdate();
                if (view != null) Measure(view, (RectTransform)copy.transform, shot);
                if (view != null) extraMeasure?.Invoke(view, (RectTransform)copy.transform, shot);

                cam.Render();
                var tex = new Texture2D(res.x, res.y, TextureFormat.RGB24, false);
                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, res.x, res.y), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(shot.File, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }
            finally
            {
                cam.targetTexture = null;
                rt.Release();
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(holder);
                Object.DestroyImmediate(camGo);
            }
        }

        private static void AddLabel(Transform root, string text)
        {
            var go = new GameObject("CaptureLabel", typeof(RectTransform));
            var r = (RectTransform)go.transform;
            r.SetParent(root, false);
            r.anchorMin = new Vector2(0f, 0f);
            r.anchorMax = new Vector2(1f, 0f);
            r.pivot = new Vector2(0.5f, 0f);
            r.sizeDelta = new Vector2(0f, 34f);
            r.anchoredPosition = new Vector2(0f, 4f);
            var t = go.AddComponent<TextMeshProUGUI>();
            TMP_Text any = root.GetComponentInChildren<TMP_Text>(true);
            if (any != null) t.font = any.font;
            t.text = text;
            t.fontSize = 22f;
            t.color = new Color(1f, 0.85f, 0.2f, 0.95f);
            t.alignment = TextAlignmentOptions.Center;
            t.raycastTarget = false;
        }

        /// <summary>Real checks on the laid-out copy: elements inside the screen, card text width / size, text vs right-side
        /// indicators, touch targets, mail navigation vs rewards, empty reward panel.</summary>
        private static void Measure(MailCenterView v, RectTransform root, Shot shot)
        {
            Rect canvas = root.rect;
            Rect R(Component c) => RectIn(root, (RectTransform)c.transform);
            void Inside(Component c, string name)
            {
                if (c == null || !c.gameObject.activeInHierarchy) return;
                Rect r = R(c);
                if (r.xMin < canvas.xMin - 2f || r.xMax > canvas.xMax + 2f || r.yMin < canvas.yMin - 2f || r.yMax > canvas.yMax + 2f)
                    shot.Issues.Add($"{name} outside the screen");
            }

            void Touch(Button b, string name)
            {
                if (b == null || !b.gameObject.activeInHierarchy) return;
                Rect r = R(b);
                if (Mathf.Min(r.width, r.height) < 88f) shot.Issues.Add($"{name} touch target {r.width:0}x{r.height:0} units (< 88)");
            }

            foreach (Button b in new[] { v.CloseButton, v.RefreshButton, v.ClaimAllButton, v.DeleteAllReadButton, v.BackButton, v.PrevButton, v.NextButton, v.ClaimButton, v.DeleteButton, v.DetailBackButton })
            {
                if (b == null) continue;
                Inside(b, b.name);
                Touch(b, b.name);
            }

            for (int i = 0; i < v.TabButtons.Length; i++)
            {
                Inside(v.TabButtons[i], "Tab " + i);
                Touch(v.TabButtons[i], "Tab " + i);
            }

            if (v.ListContent != null && v.InboxPanel != null && v.InboxPanel.activeInHierarchy)
            {
                foreach (MailCardView card in v.ListContent.GetComponentsInChildren<MailCardView>(false))
                {
                    Rect cr = R(card); // cards scroll under the list mask vertically: only the width must fit
                    if (cr.xMin < canvas.xMin - 2f || cr.xMax > canvas.xMax + 2f) shot.Issues.Add("Card wider than the screen");
                    foreach (TMP_Text t in card.GetComponentsInChildren<TMP_Text>(false).Where(x => x.name == "Subject" || x.name == "Preview"))
                    {
                        Rect tr = R(t);
                        shot.Notes.Add($"{t.name} \"{Short(t.text)}\": box {tr.width:0} units, font {t.fontSize:0.#}");
                        if (t.name == "Subject" && tr.width < 400f) shot.Issues.Add($"subject box only {tr.width:0} units wide: \"{Short(t.text)}\"");
                        if (t.name == "Subject" && t.fontSize < 36f) shot.Issues.Add($"subject font shrank to {t.fontSize:0.#}: \"{Short(t.text)}\"");
                        foreach (Transform ind in card.GetComponentsInChildren<Transform>(false).Where(x => x.name == "Gift" || x.name == "Claimed" || x.name == "Expired" || x.name == "Pending"))
                        {
                            Rect ir = R(ind);
                            if (tr.Overlaps(ir)) shot.Issues.Add($"{t.name} box overlaps the {ind.name} indicator: \"{Short(t.text)}\"");
                        }
                    }
                }
            }

            if (v.DetailPanel != null && v.DetailPanel.activeInHierarchy)
            {
                if (v.RewardsSection != null && v.RewardsSection.activeInHierarchy && v.RewardGrid != null &&
                    v.RewardGrid.Cast<Transform>().Count(t => t.gameObject.activeSelf) == 0)
                    shot.Issues.Add("reward panel shown without rewards");
                if (v.RewardsSection != null && v.RewardsSection.activeInHierarchy)
                {
                    Rect rr = R(v.RewardsSection.transform);
                    foreach (Button nav in new[] { v.PrevButton, v.NextButton })
                    {
                        if (nav != null && nav.gameObject.activeInHierarchy && R(nav).Overlaps(rr)) shot.Issues.Add($"{nav.name} overlaps the rewards section");
                    }
                }

                if (v.DetailSubject != null) shot.Notes.Add($"detail subject font {v.DetailSubject.fontSize:0.#}");
            }
        }

        /// <summary>Scrolled to the end: the last body line must be inside the viewport (not under the action area / footer).</summary>
        private static void MeasureScrollEnd(MailCenterView v, RectTransform root, Shot shot)
        {
            Rect viewport = RectIn(root, v.DetailScroll.viewport);
            Rect body = RectIn(root, v.Body.rectTransform);
            float overflow = viewport.yMin - body.yMin;
            shot.Notes.Add($"scrolled to end: content {v.DetailScroll.content.rect.height:0} units, viewport {viewport.height:0} units, body bottom {body.yMin:0} vs viewport bottom {viewport.yMin:0}");
            if (overflow > 2f) shot.Issues.Add($"last body line hidden below the viewport by {overflow:0} units after scrolling to the end");
            if (v.DetailScroll.content.rect.height <= viewport.height) shot.Notes.Add("content fits without scrolling");
        }

        private static void MeasureShortcut(GameObject canvas, MailShortcutView sc, Shot shot)
        {
            var root = (RectTransform)canvas.transform;
            Canvas.ForceUpdateCanvases();
            Rect me = RectIn(root, (RectTransform)sc.transform);
            shot.Notes.Add($"shortcut {me.width:0}x{me.height:0} units at ({me.center.x:0},{me.center.y:0})");
            if (Mathf.Min(me.width, me.height) < 88f) shot.Issues.Add("shortcut touch target below 88 units");
            Rect screen = root.rect;
            if (me.xMin < screen.xMin || me.xMax > screen.xMax || me.yMin < screen.yMin || me.yMax > screen.yMax) shot.Issues.Add("shortcut outside the screen");
            foreach (string other in new[] { "StartButton", "PlayButton", "Directive", "BottomNav", "Objective", "Chest" })
            {
                foreach (RectTransform t in canvas.GetComponentsInChildren<RectTransform>(false).Where(x => x.name.IndexOf(other, StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    if (t == sc.transform || t.IsChildOf(sc.transform)) continue;
                    if (RectIn(root, t).Overlaps(me)) shot.Issues.Add($"shortcut overlaps {t.name}");
                }
            }
        }

        internal static Rect RectIn(RectTransform root, RectTransform r)
        {
            var c = new Vector3[4];
            r.GetWorldCorners(c);
            Vector3 a = root.InverseTransformPoint(c[0]), b = root.InverseTransformPoint(c[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        private static string Short(string s) => string.IsNullOrEmpty(s) ? string.Empty : s.Length > 36 ? s.Substring(0, 36) + "..." : s;

        private static void WriteIndex(string dir, string tag, List<Shot> shots)
        {
            var sb = new System.Text.StringBuilder($"# Galactic Mail UI V2 - {tag} captures\n\nEditor renders of the real Mail screen driven by the real MailCenterPresenter with QA FIXTURE mails (temporary profile, nothing claimed or saved). Not device captures. Placeholder art where no final PNG exists.\n\n| Shot | Resolution | Issues | Measurements |\n|---|---|---|---|\n");
            foreach (Shot s in shots)
            {
                sb.Append($"| `{Path.GetFileName(s.File)}` | {s.Resolution.x}x{s.Resolution.y} | {(s.Issues.Count == 0 ? "none" : string.Join("<br>", s.Issues))} | {string.Join("<br>", s.Notes.Take(8))} |\n");
            }

            File.WriteAllText(dir + "/README.md", sb.ToString());
        }
    }
}
