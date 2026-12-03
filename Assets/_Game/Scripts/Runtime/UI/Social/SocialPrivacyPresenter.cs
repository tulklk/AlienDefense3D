using System;
using System.Threading.Tasks;
using AlienDefense.Online.Identity;
using AlienDefense.Online.Social;

namespace AlienDefense.UI.Social
{
    /// <summary>Social privacy settings, persisted and enforced by the server. While a change is being saved the controls are
    /// locked and "Saving..." shows; a rejected change goes back to the last CONFIRMED value with a retry.</summary>
    public sealed class SocialPrivacyPresenter
    {
        private readonly SocialPrivacyView _view;
        private readonly SocialService _social;
        private readonly IPlayerDisplayNameService _names;
        private readonly SocialText _text;
        private SocialPrivacy _failed;
        private SocialPrivacy _pending;
        private SocialErrorCode _loadError;
        private bool _busy;
        private bool _saved;
        private string _error;

        public SocialPrivacyPresenter(SocialPrivacyView view, SocialService social, IPlayerDisplayNameService names, SocialText text)
        {
            _view = view;
            _social = social;
            _names = names;
            _text = text;
            _view.CloseClicked += Close;
            _view.ToggleClicked += HandleToggle;
            _view.VisibilityClicked += HandleVisibility;
            _view.EditNameClicked += HandleEditName;
            _view.RetryClicked += HandleRetry;
            _social.Profiles.Changed += HandleChanged;
        }

        public event Action EditNameRequested;
        public bool IsOpen => _view.IsOpen;

        public void Open()
        {
            _failed = null;
            _pending = null;
            _saved = false;
            _error = null;
            _view.Show();
            Render();
            if (_social.Profiles.Privacy == null) _ = LoadAsync();
        }

        public void Close() => _view.Hide();

        public void ResetForAccount()
        {
            _busy = false;
            _pending = null;
            _failed = null;
            Close();
        }

        public void Dispose()
        {
            _view.CloseClicked -= Close;
            _view.ToggleClicked -= HandleToggle;
            _view.VisibilityClicked -= HandleVisibility;
            _view.EditNameClicked -= HandleEditName;
            _view.RetryClicked -= HandleRetry;
            _social.Profiles.Changed -= HandleChanged;
        }

        private async Task LoadAsync()
        {
            SocialSession session = _social.Sessions.Current;
            _busy = true;
            Render();
            SocialResult r = await _social.Profiles.EnsureRegisteredAsync();
            if (session != _social.Sessions.Current) return;
            _busy = false;
            _loadError = r.Error;
            Render();
        }

        private void HandleChanged()
        {
            if (IsOpen && !_busy) Render();
        }

        private void HandleToggle(SocialPrivacyView.Toggle t)
        {
            SocialPrivacy p = _social.Profiles.Privacy;
            if (p == null || _busy) return;
            switch (t)
            {
                case SocialPrivacyView.Toggle.Requests:
                    _ = SaveAsync(new SocialPrivacy(p.Requests == RequestPolicy.Everyone ? RequestPolicy.Nobody : RequestPolicy.Everyone, p.Searchable, p.ShowOnline, p.Visibility));
                    break;
                case SocialPrivacyView.Toggle.Searchable:
                    _ = SaveAsync(new SocialPrivacy(p.Requests, !p.Searchable, p.ShowOnline, p.Visibility));
                    break;
                default:
                    _ = SaveAsync(new SocialPrivacy(p.Requests, p.Searchable, !p.ShowOnline, p.Visibility));
                    break;
            }
        }

        private void HandleVisibility(ProfileVisibility v)
        {
            SocialPrivacy p = _social.Profiles.Privacy;
            if (p == null || _busy || p.Visibility == v) return;
            _ = SaveAsync(new SocialPrivacy(p.Requests, p.Searchable, p.ShowOnline, v));
        }

        private void HandleRetry()
        {
            if (_busy) return;
            if (_failed != null) _ = SaveAsync(_failed);
            else _ = LoadAsync();
        }

        private void HandleEditName() => EditNameRequested?.Invoke();

        private async Task SaveAsync(SocialPrivacy wanted)
        {
            SocialSession session = _social.Sessions.Current;
            _busy = true;
            _pending = wanted;
            _failed = null;
            _saved = false;
            _error = null;
            Render();
            SocialResult r = await _social.Profiles.SetPrivacyAsync(wanted);
            if (session != _social.Sessions.Current) return;
            _busy = false;
            _pending = null;
            _saved = r.Succeeded;
            if (!r.Succeeded)
            {
                _failed = wanted;
                _error = _text.ErrorFor(r.Error, r.Reason);
            }

            Render();
        }

        private void Render()
        {
            if (!IsOpen) return;
            SocialPrivacy confirmed = _social.Profiles.Privacy;
            _view.SetValues(_pending ?? confirmed, _text.T("social.on", "ON"), _text.T("social.off", "OFF")); // pending = what is being saved, confirmed otherwise
            _view.SetInteractable(confirmed != null && !_busy);
            PublicProfile me = _social.Profiles.Me;
            _view.SetPublicName(me != null ? me.DisplayName + (string.IsNullOrEmpty(me.Tag) ? string.Empty : "  #" + me.Tag) : _names?.OnlineFullName ?? "-");
            if (_busy) _view.SetStatus(_pending != null ? _text.T("social.privacy.saving", "Saving...") : _text.T("social.privacy.loading", "Loading your settings..."), SocialText.Muted, true, false);
            else if (_failed != null) _view.SetStatus(_text.F("social.privacy.failed", "Not saved. {0}", _error), SocialText.Error, false, true);
            else if (confirmed == null) _view.SetStatus(_text.ErrorFor(_loadError == SocialErrorCode.None ? SocialErrorCode.NetworkUnavailable : _loadError), SocialText.Error, false, true);
            else _view.SetStatus(_saved ? _text.T("social.privacy.saved", "Saved.") : string.Empty, SocialText.Online, false, false);
        }
    }
}
