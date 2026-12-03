using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using AlienDefense.Leaderboards;
using AlienDefense.UI.Kit;
using AlienDefense.UI.Leaderboard;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace AlienDefense.Tests.PlayMode
{
    /// <summary>Galactic Online UI in Play mode (real frames, real Update / unscaled time): GALACTIC RANK ASCENSION popup,
    /// the shared season sheet (rewards / legacy / dossier), Reduced Motion and the once-only promotion record across a
    /// "restart". Components are built in code (the same serialized fields the builders wire), no scene, no network.</summary>
    public class GalacticOnlineUiPlayModeTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private const string Env = "playmode-test";

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned) if (go != null) Object.Destroy(go);
            _spawned.Clear();
            PlayerPrefs.DeleteKey("AlienDefense.SeasonPromotion." + SeasonPromotionService.Key(Env, "player-PM-0001", "S001"));
            PlayerPrefs.DeleteKey("AlienDefense.SeasonPromotion." + SeasonPromotionService.Key(Env, "player-PM-0002", "S001"));
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        private GameObject Go(string name, Transform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (parent != null) go.transform.SetParent(parent, false);
            else _spawned.Add(go);
            return go;
        }

        private T Text<T>(string name, Transform parent) where T : TMP_Text => Go(name, parent).AddComponent<T>();

        // ---------------------------------------------------------------- rank ascension popup
        private RankPromotionPopupView BuildPopup(out Button cont, out TMP_Text tier)
        {
            GameObject root = Go("RankAscension");
            root.SetActive(false);
            var view = root.AddComponent<RankPromotionPopupView>();
            var group = root.AddComponent<CanvasGroup>();
            var emblem = (RectTransform)Go("Emblem", root.transform).transform;
            var ring = (RectTransform)Go("Ring", root.transform).transform;
            var glow = Go("Glow", root.transform).AddComponent<Image>();
            tier = Text<TextMeshProUGUI>("Tier", root.transform);
            cont = Go("Continue", root.transform).AddComponent<Button>();
            Set(view, "_root", root);
            Set(view, "_group", group);
            Set(view, "_emblem", emblem);
            Set(view, "_ring", ring);
            Set(view, "_coreGlow", glow);
            Set(view, "_tierName", tier);
            Set(view, "_caption", Text<TextMeshProUGUI>("Caption", root.transform));
            Set(view, "_fromTo", Text<TextMeshProUGUI>("FromTo", root.transform));
            Set(view, "_score", Text<TextMeshProUGUI>("Score", root.transform));
            Set(view, "_note", Text<TextMeshProUGUI>("Note", root.transform));
            Set(view, "_continue", cont);
            view.enabled = false; // Awake runs on activation; re-enable after wiring
            view.enabled = true;
            typeof(RankPromotionPopupView).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(view, null);
            return view;
        }

        [UnityTest]
        public IEnumerator Ascension_AnimatesIn_ContinueClosesOnce()
        {
            RankPromotionPopupView popup = BuildPopup(out Button cont, out TMP_Text tier);
            int closed = 0;
            popup.Closed += () => closed++;
            popup.Show("RANK PROMOTED", "GOLD COMMANDER", Color.yellow, "Silver > Gold", "6,150", "note", 3);
            Assert.IsTrue(popup.IsOpen);
            Assert.AreEqual(0, tier.maxVisibleCharacters, "the rank name starts hidden and reveals over time");
            yield return null;
            yield return new WaitForSecondsRealtime(1.3f);
            Assert.AreEqual(tier.text.Length, tier.maxVisibleCharacters, "fully revealed after the sequence");
            cont.onClick.Invoke();
            cont.onClick.Invoke(); // double tap
            yield return new WaitForSecondsRealtime(0.35f);
            Assert.IsFalse(popup.IsOpen);
            Assert.AreEqual(1, closed, "Closed fires once even on a double tap");
        }

        [UnityTest]
        public IEnumerator Ascension_ReducedMotion_ShowsFinalStateAtOnce()
        {
            RankPromotionPopupView popup = BuildPopup(out _, out TMP_Text tier);
            popup.ReducedMotion = true;
            popup.Show("RANK PROMOTED", "SILVER COMMANDER", Color.white, "Bronze > Silver", "4,200", "note", 2);
            Assert.AreEqual(tier.text.Length, tier.maxVisibleCharacters, "no reveal animation");
            yield return null;
            var ring = (RectTransform)typeof(RankPromotionPopupView).GetField("_ring", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(popup);
            Quaternion before = ring.localRotation;
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(before, ring.localRotation, "the energy ring does not spin");
        }

        // ---------------------------------------------------------------- season sheet
        private GalacticSheetView BuildSheet(out RectTransform content, out GameObject confirm, out Button yes)
        {
            GameObject root = Go("Sheet");
            var view = root.AddComponent<GalacticSheetView>();
            var window = (RectTransform)Go("Window", root.transform).transform;
            var group = window.gameObject.AddComponent<CanvasGroup>();
            content = (RectTransform)Go("Content", window).transform;
            GameObject row = Go("RowTemplate", content);
            var rowView = row.AddComponent<AllianceRowView>();
            Set(rowView, "_name", Text<TextMeshProUGUI>("Name", row.transform));
            confirm = Go("Confirm", window);
            yes = Go("Yes", confirm.transform).AddComponent<Button>();
            Set(view, "_root", root);
            Set(view, "_window", window);
            Set(view, "_group", group);
            Set(view, "_listContent", content);
            Set(view, "_rowTemplate", rowView);
            Set(view, "_confirmRoot", confirm);
            Set(view, "_confirmYes", yes);
            Set(view, "_title", Text<TextMeshProUGUI>("Title", window));
            typeof(GalacticSheetView).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(view, null);
            return view;
        }

        [UnityTest]
        public IEnumerator Sheet_OpensAnimated_RowsAreReused_ConfirmRunsOnce()
        {
            GalacticSheetView sheet = BuildSheet(out RectTransform content, out GameObject confirm, out Button yes);
            sheet.Show("GALACTIC SEASON REWARDS", "S001");
            var group = (CanvasGroup)typeof(GalacticSheetView).GetField("_group", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(sheet);
            Assert.Less(group.alpha, 0.5f, "starts faded");
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.AreEqual(1f, group.alpha, 1e-3f, "fully visible after 0.22 s");

            sheet.SetRows(new[] { new AllianceRowModel("A", "1"), new AllianceRowModel("B", "2"), new AllianceRowModel("C", "3") });
            int children = content.childCount;
            sheet.SetRows(new[] { new AllianceRowModel("A", "1") });
            sheet.SetRows(new[] { new AllianceRowModel("A", "1"), new AllianceRowModel("B", "2") });
            Assert.AreEqual(children, content.childCount, "re-binding never instantiates more rows than the largest list");

            int ran = 0;
            sheet.Confirm("Remove?", () => ran++);
            Assert.IsTrue(confirm.activeSelf);
            Assert.IsTrue(sheet.TryHandleBack(), "back closes the confirm first");
            Assert.IsFalse(confirm.activeSelf);
            Assert.IsTrue(sheet.IsOpen, "...and keeps the sheet open");
            sheet.Confirm("Remove?", () => ran++);
            yes.onClick.Invoke();
            yes.onClick.Invoke();
            Assert.AreEqual(1, ran, "a confirmed action runs exactly once");
            sheet.Hide();
            Assert.IsFalse(sheet.IsOpen);
        }

        [UnityTest]
        public IEnumerator Sheet_ReducedMotion_IsFullyVisibleImmediately()
        {
            GalacticSheetView sheet = BuildSheet(out _, out _, out _);
            sheet.ReducedMotion = true;
            sheet.Show("GALACTIC LEGACY ARCHIVE", "");
            var group = (CanvasGroup)typeof(GalacticSheetView).GetField("_group", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(sheet);
            Assert.AreEqual(1f, group.alpha, 1e-3f);
            yield return null;
            Assert.AreEqual(1f, group.alpha, 1e-3f);
        }

        // ---------------------------------------------------------------- badge pulse
        [UnityTest]
        public IEnumerator Pulse_Still_KeepsBadgeVisibleAndStatic()
        {
            GameObject badge = Go("Badge");
            var img = badge.AddComponent<Image>();
            var pulse = badge.AddComponent<UiPulse>();
            pulse.Configure(img, 0.12f, 0.9f);
            yield return new WaitForSecondsRealtime(0.2f);
            pulse.Still = true;
            Vector3 rest = badge.transform.localScale;
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(rest, badge.transform.localScale, "no pulsing");
            Assert.IsTrue(img.enabled, "the badge stays visible (the pulse is not disabled)");
            Assert.AreEqual(1f, img.color.a, 1e-3f);
        }

        // ---------------------------------------------------------------- Settings > Other (4 options incl. Reduced motion)
        [UnityTest]
        public IEnumerator SettingsOther_FourOptions_FourthIsTappable()
        {
            // Regressions (found on device 2026-11-23): (1) a fixed 3-slot action array made Settings > Other throw
            // IndexOutOfRange once Reduced motion became the 4th option; (2) the view sits on an INACTIVE object, so
            // its Awake runs during the first Show - Awake must not wipe the actions Show just stored.
            GameObject host = Go("InfoPopup");
            host.SetActive(false);
            GameObject root = host; // as in the scene: the view's own object is the root Show activates
            var panel = (RectTransform)Go("Panel", root.transform).transform;
            var buttons = new Button[4];
            var labels = new TMP_Text[4];
            for (int i = 0; i < 4; i++)
            {
                buttons[i] = Go("Option_" + i, panel).AddComponent<Button>();
                labels[i] = Text<TextMeshProUGUI>("Label", buttons[i].transform);
            }

            var popup = host.AddComponent<AlienDefense.UI.Profile.ProfileInfoPopupView>();
            popup.Wire(root, panel, Text<TextMeshProUGUI>("Title", panel), null, buttons, labels, new Image[0], null, null);
            Assert.IsFalse(host.activeSelf, "still inactive: Show performs the first activation (and Awake)");
            int motion = 0;
            popup.Show("Other", null, new[] { "Graphics", "Frame rate", "Camera shake", "Reduced motion: Off" },
                new System.Action[] { null, null, null, () => motion++ });
            yield return null;
            Assert.IsTrue(buttons[3].gameObject.activeSelf, "the 4th option is shown");
            Assert.AreEqual("Reduced motion: Off", labels[3].text);
            buttons[3].onClick.Invoke();
            Assert.AreEqual(1, motion, "tapping the 4th option runs its action");
        }

        // ---------------------------------------------------------------- once-only promotion across a restart
        [UnityTest]
        public IEnumerator Promotion_ShownOnce_SurvivesRestart_IsolatedPerAccount()
        {
            var standing = new SeasonStanding(SeasonRankTier.Gold, SeasonRankTier.Unranked, SeasonRankTier.Gold, 6500, 40, true);
            var first = new SeasonPromotionService(new PlayerPrefsPromotionStore());
            Assert.IsTrue(first.TryDetect(Env, "player-PM-0001", "S001", standing, true, out PromotionEvent p));
            first.Acknowledge(Env, "player-PM-0001", p);
            yield return null;
            var restarted = new SeasonPromotionService(new PlayerPrefsPromotionStore()); // app restart: PlayerPrefs on disk
            Assert.IsFalse(restarted.TryDetect(Env, "player-PM-0001", "S001", standing, true, out _));
            Assert.IsTrue(restarted.TryDetect(Env, "player-PM-0002", "S001", standing, true, out _), "another account is not affected");
            Assert.IsFalse(restarted.TryDetect(Env, "player-PM-0002", "S001", standing, false, out _), "cached / offline data never shows a popup");
        }
    }
}
