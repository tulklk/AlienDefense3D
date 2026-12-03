using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using AlienDefense.Online.Authentication;
using AlienDefense.UI.Account;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace AlienDefense.Tests.PlayMode
{
    /// <summary>GALACTIC IDENTITY view in Play mode (real frames, unscaled time): guest / connecting / connected / error
    /// rendering, button events, confirmation runs once, Android-back closes overlays first, the staged entrance and
    /// Reduced Motion. The view is built in code with the same serialized fields the builder (menu 48) wires; states
    /// come from GalacticIdentityModel - nothing here signs in to anything.</summary>
    public class GalacticIdentityPlayModeTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned) if (go != null) Object.Destroy(go);
            _spawned.Clear();
        }

        private sealed class Rig
        {
            public AccountCenterView View;
            public CanvasGroup Window, Commander, Play;
            public Button Primary, Secondary, Back, Close, Yes, No, ConflictBack;
            public TMP_Text PrimaryLabel, Status, Message;
            public GameObject Confirm, Conflict, Spinner, Check;
            public RectTransform Ufo, Ring;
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

        private TMP_Text Text(string name, Transform parent) => Go(name, parent).AddComponent<TextMeshProUGUI>();
        private Button Btn(string name, Transform parent) => Go(name, parent).AddComponent<Image>().gameObject.AddComponent<Button>();

        private Rig Build()
        {
            var r = new Rig();
            GameObject root = Go("AccountCenterPopup");
            root.SetActive(false);
            r.View = root.AddComponent<AccountCenterView>();
            r.Window = Go("Window", root.transform).AddComponent<CanvasGroup>();
            r.Commander = Go("Commander", root.transform).AddComponent<CanvasGroup>();
            r.Play = Go("Play", root.transform).AddComponent<CanvasGroup>();
            r.Ufo = (RectTransform)Go("Ufo", root.transform).transform;
            r.Ring = (RectTransform)Go("Ring", root.transform).transform;
            r.Primary = Btn("Primary", root.transform);
            r.PrimaryLabel = Text("Label", r.Primary.transform);
            r.Spinner = Go("Spinner", r.Primary.transform);
            r.Check = Go("Check", r.Primary.transform);
            r.Secondary = Btn("Secondary", root.transform);
            r.Back = Btn("Back", root.transform);
            r.Close = Btn("Close", root.transform);
            r.Status = Text("Status", root.transform);
            r.Message = Text("Message", root.transform);
            r.Confirm = Go("Confirm", root.transform);
            r.Yes = Btn("Yes", r.Confirm.transform);
            r.No = Btn("No", r.Confirm.transform);
            r.Conflict = Go("Conflict", root.transform);
            r.ConflictBack = Btn("ConflictBack", r.Conflict.transform);

            Set(r.View, "_windowGroup", r.Window);
            Set(r.View, "_commanderGroup", r.Commander);
            Set(r.View, "_googleGroup", r.Play);
            Set(r.View, "_ufo", r.Ufo);
            Set(r.View, "_holoRing", r.Ring);
            Set(r.View, "_googleButton", r.Primary);
            Set(r.View, "_googleLabel", r.PrimaryLabel);
            Set(r.View, "_googleSpinner", (RectTransform)r.Spinner.transform);
            Set(r.View, "_googleCheck", r.Check.AddComponent<Image>());
            Set(r.View, "_secondaryButton", r.Secondary);
            Set(r.View, "_backButton", r.Back);
            Set(r.View, "_closeButton", r.Close);
            Set(r.View, "_statusText", r.Status);
            Set(r.View, "_cardMessage", r.Message);
            Set(r.View, "_confirmPanel", r.Confirm);
            Set(r.View, "_confirmYesButton", r.Yes);
            Set(r.View, "_confirmNoButton", r.No);
            Set(r.View, "_conflictPanel", r.Conflict);
            Set(r.View, "_conflictBackButton", r.ConflictBack);
            root.SetActive(true); // Awake + OnEnable with the wired fields, like the scene
            return r;
        }

        private static IdentityInputs Guest() => new IdentityInputs
        {
            State = PlayerAuthState.AuthenticatedAnonymous,
            Authorized = true,
            PlayerId = "PLAYERabcdef123456",
            GoogleAvailable = true,
            SecondsUntilRetry = -1f
        };

        [UnityTest]
        public IEnumerator Guest_ConnectIsLive_AndClicksReachThePresenter()
        {
            Rig r = Build();
            r.View.Render(GalacticIdentityModel.Build(Guest())); // production gates: no account switching
            Assert.IsFalse(r.Secondary.gameObject.activeSelf, "no returning-player sign-in where Commanders share one save");
            IdentityInputs dev = Guest();
            dev.ReturningSignInAllowed = true; // development: account-bound save on
            r.View.Render(GalacticIdentityModel.Build(dev));
            int primary = 0, secondary = 0, closed = 0;
            r.View.GoogleClicked += () => primary++;
            r.View.SecondaryClicked += () => secondary++;
            r.View.CloseClicked += () => closed++;
            yield return null;

            Assert.AreEqual("Continue with Google", r.PrimaryLabel.text);
            Assert.IsTrue(r.Primary.interactable);
            Assert.AreEqual("ACCOUNT NOT LINKED", r.Status.text);
            Assert.IsTrue(r.Secondary.gameObject.activeSelf, "returning-player sign-in offered to guests");
            r.Primary.onClick.Invoke();
            r.Secondary.onClick.Invoke();
            r.Back.onClick.Invoke();
            Assert.AreEqual(1, primary);
            Assert.AreEqual(1, secondary);
            Assert.AreEqual(1, closed);
        }

        [UnityTest]
        public IEnumerator Connecting_DisablesConnect_ShowsSpinner()
        {
            Rig r = Build();
            IdentityInputs i = Guest();
            i.Operation = IdentityOperation.LinkingGoogle;
            r.View.Render(GalacticIdentityModel.Build(i));
            yield return null;
            Assert.AreEqual("Connecting to Google...", r.PrimaryLabel.text);
            Assert.IsFalse(r.Primary.interactable, "no second request while connecting");
            Assert.IsTrue(r.Spinner.activeSelf);
            Assert.AreEqual("CONNECTING TO GOOGLE...", r.Status.text);
        }

        [UnityTest]
        public IEnumerator Connected_ShowsCheck_NoActionLeft()
        {
            Rig r = Build();
            IdentityInputs i = Guest();
            i.State = PlayerAuthState.AuthenticatedLinked;
            i.GoogleLinked = true;
            i.Outcome = IdentityOutcome.Linked;
            r.View.Render(GalacticIdentityModel.Build(i));
            r.View.PlaySuccess();
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.AreEqual("Connected with Google", r.PrimaryLabel.text);
            Assert.IsFalse(r.Primary.interactable);
            Assert.IsTrue(r.Check.activeSelf);
            Assert.IsFalse(r.Spinner.activeSelf);
            Assert.AreEqual("GOOGLE ACCOUNT CONNECTED", r.Status.text);
            Assert.IsFalse(r.Secondary.gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator SuccessEffect_IsCancelled_WhenNoLongerConnected()
        {
            Rig r = Build();
            Image badge = Go("Badge", r.View.transform).AddComponent<Image>();
            Set(r.View, "_successBadge", badge);
            IdentityInputs connected = Guest();
            connected.State = PlayerAuthState.AuthenticatedLinked;
            connected.GoogleLinked = true;
            r.View.Render(GalacticIdentityModel.Build(connected));
            r.View.PlaySuccess();
            yield return new WaitForSecondsRealtime(0.15f);
            IdentityInputs error = Guest();
            error.Outcome = IdentityOutcome.ProviderFailed;
            r.View.Render(GalacticIdentityModel.Build(error));
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.AreEqual(Vector3.zero, badge.rectTransform.localScale, "no connected badge on a not-connected Commander");
        }

        [UnityTest]
        public IEnumerator Conflict_OpensPanel_BackClosesItFirst_ThenTheScreen()
        {
            Rig r = Build();
            IdentityInputs i = Guest();
            i.Outcome = IdentityOutcome.Conflict;
            r.View.Render(GalacticIdentityModel.Build(i));
            int closed = 0;
            r.View.CloseClicked += () => closed++;
            yield return null;
            Assert.IsTrue(r.Conflict.activeSelf);
            Assert.IsTrue(r.View.TryHandleBack());
            Assert.IsFalse(r.Conflict.activeSelf, "Android back closes the conflict panel first");
            Assert.AreEqual(0, closed);
            Assert.IsTrue(r.View.TryHandleBack());
            Assert.AreEqual(1, closed);
        }

        [UnityTest]
        public IEnumerator Confirm_RunsOnce_CancelRunsNothing()
        {
            Rig r = Build();
            int ran = 0;
            r.View.Confirm("SIGN IN WITH GOOGLE?", "body", "SWITCH COMMANDER", () => ran++);
            Assert.IsTrue(r.Confirm.activeSelf);
            r.No.onClick.Invoke();
            Assert.IsFalse(r.Confirm.activeSelf);
            Assert.AreEqual(0, ran);
            r.View.Confirm("SIGN IN WITH GOOGLE?", "body", "SWITCH COMMANDER", () => ran++);
            r.Yes.onClick.Invoke();
            r.Yes.onClick.Invoke(); // double tap
            yield return null;
            Assert.AreEqual(1, ran, "a confirmed account switch starts exactly once");
        }

        [UnityTest]
        public IEnumerator Entrance_Animates_ThenUfoHovers()
        {
            Rig r = Build();
            Assert.Less(r.Window.alpha, 0.5f, "starts faded");
            yield return new WaitForSecondsRealtime(0.85f);
            Assert.AreEqual(1f, r.Window.alpha, 1e-3f);
            Assert.AreEqual(1f, r.Play.alpha, 1e-3f);
            Vector2 a = r.Ufo.anchoredPosition;
            yield return new WaitForSecondsRealtime(0.35f);
            Assert.AreNotEqual(a, r.Ufo.anchoredPosition, "the UFO hovers");
        }

        [UnityTest]
        public IEnumerator ReducedMotion_FinalStateAtOnce_EverythingStill()
        {
            Rig r = Build();
            r.View.gameObject.SetActive(false);
            r.View.ReducedMotion = true;
            r.View.gameObject.SetActive(true);
            Assert.AreEqual(1f, r.Window.alpha, 1e-3f, "no fade-in");
            Assert.AreEqual(1f, r.Commander.alpha, 1e-3f);
            Vector2 ufo = r.Ufo.anchoredPosition;
            Quaternion ring = r.Ring.localRotation;
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.AreEqual(ufo, r.Ufo.anchoredPosition, "no hover");
            Assert.AreEqual(ring, r.Ring.localRotation, "no ring drift");
        }
    }
}
