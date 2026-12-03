using System;
using AlienDefense.Core;
using AlienDefense.LiveOps;
using UnityEngine;

namespace AlienDefense.UI.LiveOps
{
    /// <summary>In-battle onboarding for the FIRST campaign level only: shows the due battle steps (fly the UFO, build a tower,
    /// upgrade) as a non-blocking hint while combat runs. Added by LevelCompositionRoot (campaign battles, onboarding not done);
    /// checks once per second, never during pause / countdown / boss intro, auto-hides after a few seconds (the step then counts as
    /// done so it never nags).</summary>
    public sealed class BattleOnboardingDriver : MonoBehaviour
    {
        private OnboardingService _onboarding;
        private OnboardingOverlayView _view;
        private GameFlowController _flow;
        private Func<int> _towersBuilt;
        private Func<bool> _blocked;
        private Func<string, string, string> _text;
        private OnboardingStep _current;
        private float _next;
        private float _hideAt;
        private float _combatSince = -1f;

        public void Bind(OnboardingService onboarding, OnboardingOverlayView view, GameFlowController flow, Func<int> towersBuilt, Func<bool> blocked,
            Func<string, string, string> text)
        {
            _onboarding = onboarding;
            _view = view;
            _flow = flow;
            _towersBuilt = towersBuilt;
            _blocked = blocked ?? (() => false);
            _text = text ?? ((k, f) => f);
            if (_view != null)
            {
                _view.OkClicked += Done;
                _view.SkipClicked += Skip;
            }
        }

        private void Update()
        {
            if (_onboarding == null || _view == null || _flow == null) return;
            bool playing = _flow.CurrentState == GameState.PlayingWave || _flow.CurrentState == GameState.PreparingWave;
            if (_current != null)
            {
                if (!playing) { _view.Hide(); return; } // paused / ended: hidden, shown again when combat resumes
                if (!_view.IsShowing) _view.Show(_text(_current.TitleKey, _current.Title), _text(_current.BodyKey, _current.Body), null, _current.Skippable, false);
                if (Time.unscaledTime >= _hideAt) Done();
                return;
            }

            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 1f;
            if (!playing || _blocked()) { _combatSince = -1f; return; }
            if (_combatSince < 0f) _combatSince = Time.unscaledTime;
            if (Time.unscaledTime - _combatSince < 2f) return;
            var facts = new OnboardingFacts { InFirstLevel = true, TowersBuiltThisBattle = _towersBuilt != null ? _towersBuilt() : 0 };
            OnboardingStep step = _onboarding.Next(OnboardingContext.Battle, facts);
            if (step == null) return;
            _current = step;
            _hideAt = Time.unscaledTime + 9f;
            _view.Show(_text(step.TitleKey, step.Title), _text(step.BodyKey, step.Body), null, step.Skippable, false);
            _onboarding.NotifyShown(step);
        }

        private void Done()
        {
            if (_current != null) _onboarding.Complete(_current);
            _current = null;
            _view.Hide();
            _next = Time.unscaledTime + 4f;
        }

        private void Skip()
        {
            _onboarding.SkipAll(_current);
            _current = null;
            _view.Hide();
        }

        private void OnDestroy()
        {
            if (_view != null)
            {
                _view.OkClicked -= Done;
                _view.SkipClicked -= Skip;
            }
        }
    }
}
