using AlienDefense.Core;
using AlienDefense.LiveOps;
using UnityEngine;

namespace AlienDefense.UI.LiveOps
{
    /// <summary>MainMenu onboarding: a moment after the menu settles (and only while no other screen is open) it shows the next
    /// due step of OnboardingService over the real UI element (START, energy bar, Missions, Defense tab, EVENTS, Friends). One hint
    /// at a time; GOT IT completes it, SKIP TUTORIAL ends the skippable ones. Steps for features that are not available are never due.</summary>
    public sealed class OnboardingPresenter : MonoBehaviour
    {
        [SerializeField] private OnboardingOverlayView _overlay;
        [SerializeField] private MainMenuView _menu;
        [SerializeField] private EventCenterPresenter _events;
        [SerializeField] private AlienDefense.UI.Social.SocialMenuPresenter _social;
        [SerializeField] private AlienDefense.UI.Missions.MissionsPresenter _missions;
        [SerializeField, Min(0.5f)] private float _firstDelay = 2.2f;

        private ApplicationServices _services;
        private OnboardingService _onboarding;
        private OnboardingStep _current;
        private float _nextCheck;

        public bool IsShowing => _overlay != null && _overlay.IsShowing;

        public void Initialize(ApplicationServices services)
        {
            _services = services;
            _onboarding = services != null ? services.Onboarding : null;
            if (_overlay == null || _onboarding == null) return;
            _overlay.OkClicked += HandleOk;
            _overlay.SkipClicked += HandleSkip;
            _onboarding.StepEvent += HandleStepEvent;
            _nextCheck = Time.unscaledTime + _firstDelay;
        }

        private void HandleStepEvent(string step, string what)
        {
            AnalyticsService analytics = _services?.LiveOps?.Analytics;
            if (analytics == null) return;
            if (what == "shown") analytics.Track(AnalyticsSchema.TutorialStep, ("step", step));
            else if (what == "done") analytics.Track(AnalyticsSchema.TutorialCompleted, ("step", step));
            else analytics.Track(AnalyticsSchema.TutorialSkipped, ("step", step));
        }

        private void Update()
        {
            if (_onboarding == null || _current != null || Time.unscaledTime < _nextCheck) return;
            _nextCheck = Time.unscaledTime + 1.5f;
            if (OtherScreenOpen()) return;
            var facts = new OnboardingFacts
            {
                LevelsCompleted = _services.PlayerProfileService != null ? _services.PlayerProfileService.GetCompletedLevelCount() : 0,
                MissionsAvailable = _missions != null && _missions.IsAvailable,
                EventsUnlocked = _events != null && _events.IsUnlockedForOnboarding,
                FriendsAvailable = _social != null && _social.IsAvailable && _social.FriendsButtonRect != null,
            };
            OnboardingStep step = _onboarding.Next(OnboardingContext.MainMenu, facts);
            if (step == null) return;
            RectTransform target = TargetOf(step.Target);
            if (step.Target != OnboardingTarget.None && (target == null || !target.gameObject.activeInHierarchy)) return; // wait until it exists
            _current = step;
            _overlay.Show(T(step.TitleKey, step.Title), T(step.BodyKey, step.Body), target, step.Skippable, true);
            _onboarding.NotifyShown(step);
        }

        private bool OtherScreenOpen() =>
            (_events != null && _events.IsOpen) || (_missions != null && _missions.IsOpen) || (_social != null && _social.IsOpen);

        private RectTransform TargetOf(OnboardingTarget target)
        {
            if (_menu == null) return null;
            switch (target)
            {
                case OnboardingTarget.PlayButton: return _menu.PlayButtonView != null ? (RectTransform)_menu.PlayButtonView.transform : null;
                case OnboardingTarget.EnergyBar: return _menu.EnergyWidget != null ? (RectTransform)_menu.EnergyWidget.transform : null;
                case OnboardingTarget.MissionsButton:
                    return _menu.LeftFeatureButtons != null && _menu.LeftFeatureButtons.Length > 2 && _menu.LeftFeatureButtons[2] != null ? (RectTransform)_menu.LeftFeatureButtons[2].transform : null;
                case OnboardingTarget.DefenseTab: return _menu.BottomNavigation != null && _menu.BottomNavigation.DefenseTab != null ? (RectTransform)_menu.BottomNavigation.DefenseTab.transform : null;
                case OnboardingTarget.EventsButton: return _events != null ? _events.RailButtonRect : null;
                case OnboardingTarget.FriendsButton: return _social != null ? _social.FriendsButtonRect : null;
                default: return null;
            }
        }

        private void HandleOk()
        {
            if (_current != null) _onboarding.Complete(_current);
            Dismiss();
        }

        private void HandleSkip()
        {
            _onboarding.SkipAll(_current);
            Dismiss();
        }

        private void Dismiss()
        {
            _current = null;
            _overlay.Hide();
            _nextCheck = Time.unscaledTime + 1.2f;
        }

        public bool TryHandleBack()
        {
            if (_current == null) return false;
            HandleOk();
            return true;
        }

        private string T(string key, string fallback) =>
            string.IsNullOrEmpty(key) || _services?.Localization == null ? fallback : _services.Localization.Get(key, fallback);

        private void OnDestroy()
        {
            if (_onboarding != null) _onboarding.StepEvent -= HandleStepEvent;
        }
    }
}
