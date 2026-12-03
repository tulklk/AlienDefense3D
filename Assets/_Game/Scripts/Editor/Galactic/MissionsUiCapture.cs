using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using AlienDefense.Core;
using AlienDefense.EditorTools.Mail;
using AlienDefense.Meta;
using AlienDefense.Missions;
using AlienDefense.Save;
using AlienDefense.UI.Localization;
using AlienDefense.UI.Missions;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AlienDefense.EditorTools.Galactic
{
    /// <summary>Galactic Missions visual QA. Copies the built GALACTIC MISSIONS popup from MainMenu into an isolated preview
    /// scene and drives the REAL MissionsPresenter with a fixture MissionService: the real MissionCatalog / LevelCatalog /
    /// texts, a TEMPORARY profile under Application.temporaryCachePath (deleted afterwards) and a fixed clock. Fixture
    /// progress (one victory, one claim, two cleared levels) exists only in that temporary profile: nothing reaches the real
    /// save, the wallet or a server. No Play mode; MainMenu is never saved. Each image is labelled as an Editor render.</summary>
    public static class MissionsUiCapture
    {
        public const string OutRoot = "Docs/Missions/Review/PremiumUI";
        public const string FinalRoot = "Docs/Missions/Review/FinalPolish";
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private static readonly DateTime Now = new DateTime(2026, 12, 2, 9, 0, 0, DateTimeKind.Utc);

        public static readonly Vector2Int[] Resolutions =
        {
            new Vector2Int(1080, 2400), new Vector2Int(720, 1280), new Vector2Int(720, 1600), new Vector2Int(1080, 1920), new Vector2Int(1440, 3200),
        };

        public sealed class Shot
        {
            public string Name, File;
            public Vector2Int Resolution;
            public readonly List<string> Issues = new List<string>();
            public readonly List<string> Notes = new List<string>();
        }

        private sealed class FixedClock : IMissionClock
        {
            public DateTime UtcNow => Now;
        }

        [MenuItem("AlienDefense/Galactic/Missions Premium UI Capture (QA fixtures)", false, 80)]
        private static void Menu()
        {
            List<Shot> shots = Run("after");
            Debug.Log($"[MissionsUiCapture] {shots.Count} shots, {shots.Sum(s => s.Issues.Count)} issue(s) -> {OutRoot}/after");
            foreach (Shot s in shots.Where(s => s.Issues.Count > 0)) Debug.LogWarning($"[MissionsUiCapture] {s.Name} {s.Resolution.x}x{s.Resolution.y}: {string.Join(" | ", s.Issues)}");
        }

        // ------------------------------------------------------------------ fixture

        /// <summary>Temporary profile with fixture progress: level_01 + level_02 cleared, one big victory (counts towards
        /// daily / weekly / honors), then the first claimable daily mission claimed - inside the temporary profile only.</summary>
        private static MissionService Fixture(string dir, MetaContentCatalog content, LevelCatalog levels, MetaItemCatalog items, bool claimOne, out PlayerProfileService profile)
        {
            var save = new SaveService(new SaveFileRepository(dir));
            profile = new PlayerProfileService(save, save.LoadOrCreateDefault(null, "L1"));
            profile.SetLevelCompleted(new LevelCompletedResult("level_01", 3, 100, 100));
            profile.SetLevelCompleted(new LevelCompletedResult("level_02", 2, 60, 60));
            var missions = new MissionService(profile, content.Missions, levels, items, new FixedClock());
            missions.EnsureCurrent();
            missions.ApplyVictory(new BattleMissionReport("level_02", "qa_fixture_run", true, 100, 160, 2, 1, 420, 9, 7, 420));
            if (claimOne)
            {
                var list = new List<MissionStatus>();
                missions.GetMissions(MissionCategory.Daily, list);
                // two claims inside the temporary profile: claimed cards + enough points for the first reward chest
                foreach (MissionStatus ready in list.Where(s => s.State == MissionState.ReadyToClaim).Take(2).ToList())
                    missions.TryClaim(ready.Definition.Id, new List<GrantedObjectiveReward>());
            }

            return missions;
        }

        /// <summary>SIMULATION for screenshots only: many large fixture victories in the TEMPORARY profile so honor tiers up to
        /// Legendary become reachable (ready to claim). Never touches the real save.</summary>
        private static void Simulate(MissionService missions)
        {
            for (int i = 0; i < 60; i++)
                missions.ApplyVictory(new BattleMissionReport("level_0" + (1 + i % 5), "qa_sim_" + i, true, 100, 1200, 3, 2, 3000, 30, 25, 600));
        }

        // ------------------------------------------------------------------ run

        public static List<Shot> Run(string tag) => Run(tag, OutRoot);

        public static List<Shot> Run(string tag, string root)
        {
            var shots = new List<Shot>();
            if (EditorApplication.isPlayingOrWillChangePlaymode) return shots;
            string dir = root + "/" + tag;
            Directory.CreateDirectory(dir);

            Scene opened = default;
            GameObject canvasRoot = FindCanvas();
            if (canvasRoot == null)
            {
                opened = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                canvasRoot = FindCanvas();
            }

            string tempDir = Path.Combine(Application.temporaryCachePath, "MissionsUiCapture_" + Guid.NewGuid().ToString("N"));
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                MissionsPanelView source = canvasRoot != null ? canvasRoot.GetComponentInChildren<MissionsPanelView>(true) : null;
                var content = AssetDatabase.LoadAssetAtPath<MetaContentCatalog>("Assets/_Game/Data/Meta/MetaContentCatalog.asset");
                var levels = AssetDatabase.LoadAssetAtPath<LevelCatalog>("Assets/_Game/Data/Levels/LevelCatalog.asset");
                var items = AssetDatabase.LoadAssetAtPath<MetaItemCatalog>("Assets/_Game/Data/Meta/MetaItemCatalog.asset");
                if (source == null || content == null || content.Missions == null) throw new InvalidOperationException("MissionsPanelView / MetaContentCatalog.Missions not found");
                var loc = new TextLocalizer(content.GalacticText, () => "en");

                var states = new (string name, MissionCategory tab, bool responsive, EventMissionsAvailability evt, bool fresh, Action<MissionsPanelView, MissionsPresenter> act)[]
                {
                    ("01_daily_claimable_and_claimed", MissionCategory.Daily, true, EventMissionsAvailability.Unknown, false, null),
                    ("02_weekly", MissionCategory.Weekly, false, EventMissionsAvailability.Unknown, false, null),
                    ("03_campaign_chapters", MissionCategory.Campaign, true, EventMissionsAvailability.Unknown, false, null),
                    ("04_honors_grid", MissionCategory.Achievement, true, EventMissionsAvailability.Unknown, false, null),
                    ("05_event_empty_ready", MissionCategory.Event, true, EventMissionsAvailability.Ready, false, null),
                    ("05b_event_empty_loading", MissionCategory.Event, false, EventMissionsAvailability.Loading, false, null),
                    ("05c_event_empty_unavailable", MissionCategory.Event, false, EventMissionsAvailability.Unavailable, false, null),
                    ("05d_event_with_missions", MissionCategory.Event, false, EventMissionsAvailability.Ready, false, (v, p) =>
                    {
                        p.Service.ModeObjectivesTracked = true;
                        p.Service.SetEventPeriod("qa-fixture-week"); // temporary profile only
                        Invoke(p, "Refresh", true);
                    }),
                    ("06_daily_new_player", MissionCategory.Daily, false, EventMissionsAvailability.Unknown, true, null),
                    ("07_honor_details_popup", MissionCategory.Achievement, false, EventMissionsAvailability.Unknown, false, (v, p) =>
                    {
                        var groups = new List<string>();
                        p.Service.GetAchievementGroups(groups);
                        if (groups.Count > 0) Invoke(p, "OpenDetails", groups[0]);
                    }),
                    ("02b_daily_chest_claimed_SIMULATION", MissionCategory.Daily, false, EventMissionsAvailability.Unknown, false, (v, p) =>
                    {
                        // temporary profile only: the 40-point chest is claimed through the real service, then the track shows it
                        var ms = new List<MilestoneStatus>();
                        p.Service.GetMilestones(MissionCategory.Daily, ms);
                        foreach (MilestoneStatus m in ms.Where(x => x.State == MissionState.ReadyToClaim).Take(1))
                            p.Service.TryClaimMilestone(m.Milestone.Id, new List<GrantedObjectiveReward>());
                        Invoke(p, "Refresh", true);
                    }),
                    ("08_honors_high_tiers_SIMULATION", MissionCategory.Achievement, true, EventMissionsAvailability.Unknown, false, (v, p) =>
                    {
                        Simulate(p.Service);
                        Invoke(p, "Refresh", true);
                    }),
                    ("09_honor_details_high_tier_SIMULATION", MissionCategory.Achievement, false, EventMissionsAvailability.Unknown, false, (v, p) =>
                    {
                        Simulate(p.Service);
                        Invoke(p, "Refresh", true);
                        Invoke(p, "OpenDetails", "zombie_exterminator");
                    }),
                };

                int run = 0;
                foreach (var st in states)
                foreach (Vector2Int res in st.responsive ? Resolutions : new[] { Resolutions[0] })
                {
                    MissionService missions = Fixture(tempDir + "/" + run++, content, levels, items, !st.fresh, out _);
                    var shot = new Shot { Name = st.name, Resolution = res, File = $"{dir}/{st.name}_{res.x}x{res.y}.png" };
                    var uiShot = new MailUiCapture.Shot { Name = st.name, Resolution = res, File = shot.File };
                    MailUiCapture.Render(source.gameObject, preview, res, uiShot, copy =>
                    {
                        var view = copy.GetComponent<MissionsPanelView>();
                        var presenter = copy.AddComponent<MissionsPresenter>();
                        var so = new SerializedObject(presenter);
                        so.FindProperty("_view").objectReferenceValue = view;
                        CopyArt(source, so);
                        so.ApplyModifiedPropertiesWithoutUndo();
                        if (st.evt != EventMissionsAvailability.Unknown)
                        {
                            EventMissionsAvailability evt = st.evt;
                            presenter.EventAvailability = () => evt;
                            presenter.OpenEventCenter = () => { }; // preview: the button is shown, nothing opens
                        }

                        presenter.Initialize(missions, loc, levels);
                        OpenForPreview(presenter, view, loc, st.tab);
                        st.act?.Invoke(view, presenter);
                        Settle(copy);
                        Measure(copy, shot);
                        return null;
                    }, $"EDITOR RENDER of the real Missions UI - QA FIXTURE (temporary profile) - {res.x}x{res.y} - {st.name}", false,
                        null);
                    shot.Issues.AddRange(uiShot.Issues);
                    shots.Add(shot);
                }

                // MainMenu Missions shortcut: the whole MainMenu canvas as saved (Missions popup hidden, 3D world not rendered)
                var menuShot = new Shot { Name = "23_mainmenu_missions_shortcut", Resolution = Resolutions[0], File = $"{dir}/23_mainmenu_missions_shortcut_1080x2400.png" };
                var menuUi = new MailUiCapture.Shot { Name = menuShot.Name, Resolution = menuShot.Resolution, File = menuShot.File };
                MailUiCapture.Render(canvasRoot, preview, Resolutions[0], menuUi, copy =>
                {
                    MissionsPanelView panel = copy.GetComponentInChildren<MissionsPanelView>(true);
                    if (panel != null) panel.gameObject.SetActive(false);
                    return null;
                }, "EDITOR RENDER of the saved MainMenu canvas - 1080x2400 - Missions shortcut (3D world not rendered)");
                shots.Add(menuShot);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
                if (opened.IsValid()) EditorSceneManager.CloseScene(opened, true); // opened read-only by us: never saved
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }

            WriteIndex(dir, tag, shots);
            return shots;
        }

        /// <summary>Open() without MenuModal (the copy must never ask the real scene's modal queue to open anything).</summary>
        public static void OpenForPreview(MissionsPresenter p, MissionsPanelView v, TextLocalizer loc, MissionCategory tab)
        {
            v.gameObject.SetActive(true);
            typeof(MissionsPresenter).GetField("_tab", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(p, tab);
            loc?.Apply(v.transform);
            var expanded = (HashSet<string>)typeof(MissionsPresenter).GetField("_expanded", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(p);
            string current = p.Service.GetCurrentChapterLevelId();
            if (!string.IsNullOrEmpty(current)) expanded.Add(current);
            Invoke(p, "Refresh", true);
        }

        /// <summary>Edit mode has no Update: finish entrance / fill animations the way a settled device frame shows them.</summary>
        public static void Settle(GameObject root)
        {
            foreach (MissionCardView c in root.GetComponentsInChildren<MissionCardView>(false))
                typeof(MissionCardView).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(c, null);
            foreach (MilestoneBarView m in root.GetComponentsInChildren<MilestoneBarView>(false))
            {
                FieldInfo shown = typeof(MilestoneBarView).GetField("_shownFill", BindingFlags.Instance | BindingFlags.NonPublic);
                FieldInfo target = typeof(MilestoneBarView).GetField("_targetFill", BindingFlags.Instance | BindingFlags.NonPublic);
                shown.SetValue(m, target.GetValue(m));
                typeof(MilestoneBarView).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(m, null);
            }

            foreach (MonoBehaviour b in root.GetComponentsInChildren<MonoBehaviour>(false))
            {
                MethodInfo settle = b.GetType().GetMethod("SettleForPreview", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                settle?.Invoke(b, null);
            }
        }

        private static void CopyArt(MissionsPanelView source, SerializedObject target)
        {
            MissionsPresenter real = Object.FindFirstObjectByType<MissionsPresenter>(FindObjectsInactive.Include);
            if (real == null) return;
            var src = new SerializedObject(real);
            foreach (string f in new[] { "_icons", "_emblemGroups", "_emblems", "_tierFrames", "_coinsIcon", "_gemsIcon", "_chapterBadge", "_itemCatalog", "_artwork" })
            {
                SerializedProperty from = src.FindProperty(f);
                if (from != null) target.CopyFromSerializedProperty(from);
            }
        }

        /// <summary>Real checks on the laid-out copy: window inside the screen, tab labels whole and >= 26, card texts not
        /// clipped and >= 22 (ellipsis on a long title / description is noted, not hidden), reward column never over the
        /// text column, touch targets >= 88 units, the event empty state inside the list tray.</summary>
        public static void Measure(GameObject copy, Shot shot)
        {
            var root = (RectTransform)copy.transform;
            for (int pass = 0; pass < 2; pass++)
            {
                Canvas.ForceUpdateCanvases();
                foreach (RectTransform r in copy.GetComponentsInChildren<RectTransform>(false)) LayoutRebuilder.ForceRebuildLayoutImmediate(r);
            }

            Rect screen = root.rect;
            Rect R(Transform t) => MailUiCapture.RectIn(root, (RectTransform)t);
            Transform window = copy.transform.Find("SafeFrame/Window");
            if (window != null)
            {
                Rect w = R(window);
                if (w.xMin < screen.xMin - 1f || w.xMax > screen.xMax + 1f || w.yMin < screen.yMin - 1f || w.yMax > screen.yMax + 1f) shot.Issues.Add($"window {w.width:0}x{w.height:0} outside the screen {screen.width:0}x{screen.height:0}");
                shot.Notes.Add($"window {w.width:0}x{w.height:0} units on a {screen.width:0}x{screen.height:0} canvas");
            }

            foreach (Button b in copy.GetComponentsInChildren<Button>(false))
            {
                if (!b.name.StartsWith("Tab_") && b.name != "ClaimButton" && b.name != "ClaimAll" && b.name != "CloseButton" && b.name != "OpenEventCenter") continue;
                Rect r = R(b.transform);
                if (Mathf.Min(r.width, r.height) < 87.5f) shot.Issues.Add($"{b.name} touch target {r.width:0}x{r.height:0} (< 88)");
                if (!b.name.StartsWith("Tab_")) continue;
                foreach (TMP_Text t in b.GetComponentsInChildren<TMP_Text>(false))
                {
                    if (t.name == "Count") continue;
                    t.ForceMeshUpdate();
                    if (t.isTextOverflowing || t.textInfo.characterCount > 0 && t.textInfo.characterInfo[t.textInfo.characterCount - 1].character == '…') shot.Issues.Add($"tab \"{t.text}\" clipped");
                    if (t.fontSize < 26f) shot.Issues.Add($"tab \"{t.text}\" font {t.fontSize:0.#} (< 26)");
                }
            }

            foreach (MissionCardView card in copy.GetComponentsInChildren<MissionCardView>(false))
            {
                Transform body = card.transform.Find("Body");
                if (body == null) continue;
                foreach (TMP_Text t in body.GetComponentsInChildren<TMP_Text>(false))
                {
                    t.ForceMeshUpdate();
                    if (t.fontSize < 22f) shot.Issues.Add($"card text \"{t.text}\" font {t.fontSize:0.#} (< 22)");
                    if (t.isTextOverflowing && t.overflowMode != TextOverflowModes.Ellipsis) shot.Issues.Add($"card text \"{t.text}\" overflows");
                    else if (t.isTextOverflowing && t.name == "Title") shot.Issues.Add($"card title truncated: \"{t.text}\"");
                    else if (t.isTextOverflowing) shot.Notes.Add($"ellipsis: \"{t.text}\"");
                }

                Transform title = body.Find("Title"), rewards = body.Find("Rewards");
                if (title != null && rewards != null && rewards.gameObject.activeInHierarchy)
                {
                    foreach (Transform slot in rewards)
                    {
                        if (slot.gameObject.activeSelf && R(slot).Overlaps(R(title))) shot.Issues.Add("reward slot overlaps the title column");
                    }
                }
            }

            // any visible label whose box is too small: TMP Truncate then drops whole lines (it can render NOTHING)
            foreach (TMP_Text t in copy.GetComponentsInChildren<TMP_Text>(false))
            {
                if (string.IsNullOrEmpty(t.text) || t.name == "CaptureLabel" || !t.enabled) continue;
                t.ForceMeshUpdate();
                if (t.isTextTruncated) shot.Issues.Add($"text \"{t.text}\" ({t.name}) truncated by its box");
            }

            var view = copy.GetComponent<MissionsPanelView>();
            var evt = view != null ? new SerializedObject(view).FindProperty("_eventEmpty").objectReferenceValue as GameObject : null;
            if (evt != null && evt.activeInHierarchy)
            {
                Rect tray = R(evt.transform.parent);
                foreach (Graphic g in evt.GetComponentsInChildren<Graphic>(false))
                {
                    if (g.name == "HoloGlow") continue;
                    Rect r = R(g.transform);
                    if (r.yMin < tray.yMin - 1f || r.yMax > tray.yMax + 1f) shot.Issues.Add($"event empty \"{g.name}\" outside the list tray");
                }
            }
        }

        internal static void Invoke(object target, string method, object arg)
        {
            MethodInfo m = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            m?.Invoke(target, new[] { arg });
        }

        private static GameObject FindCanvas()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene s = SceneManager.GetSceneAt(i);
                if (!s.isLoaded) continue;
                foreach (GameObject r in s.GetRootGameObjects())
                {
                    if (r.name == "Canvas" && r.GetComponentInChildren<MissionsPanelView>(true) != null) return r;
                }
            }

            return null;
        }

        private static void WriteIndex(string dir, string tag, List<Shot> shots)
        {
            var sb = new System.Text.StringBuilder($"# Galactic Missions - {tag} captures\n\nEditor renders of the real MainMenu GALACTIC MISSIONS popup driven by the real MissionsPresenter, the real MissionCatalog and texts, with a TEMPORARY fixture profile (one victory, one claim, two cleared levels - nothing reaches the real save, wallet or server). Not Play-mode Game View, not device captures.\n\n| Shot | Resolution | Issues | Notes |\n|---|---|---|---|\n");
            foreach (Shot s in shots)
                sb.Append($"| `{Path.GetFileName(s.File)}` | {s.Resolution.x}x{s.Resolution.y} | {(s.Issues.Count == 0 ? "none" : string.Join("<br>", s.Issues))} | {string.Join("<br>", s.Notes.Distinct().Take(6)).Replace("|", "/")} |\n");
            File.WriteAllText(dir + "/README.md", sb.ToString());
        }
    }
}
