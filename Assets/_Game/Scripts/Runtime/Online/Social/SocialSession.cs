using System;
using System.Threading;
using AlienDefense.Online.Authentication;

namespace AlienDefense.Online.Social
{
    /// <summary>One signed-in account's social lifetime. Everything that awaits captures the session it started in and
    /// checks IsCurrent afterwards: an answer for account A can never reach account B's screens or caches.</summary>
    public sealed class SocialSession
    {
        private readonly CancellationTokenSource _cancel = new CancellationTokenSource();

        internal SocialSession(string playerId, int generation)
        {
            PlayerId = playerId;
            Generation = generation;
            Token = _cancel.Token;
        }

        /// <summary>Null = nobody is signed in.</summary>
        public string PlayerId { get; }
        public int Generation { get; }
        public CancellationToken Token { get; }
        public bool IsCurrent { get; private set; } = true;

        /// <summary>Client session id of this account in this app run (orders the profile writes of one device).</summary>
        public string Id { get; } = Guid.NewGuid().ToString("N");

        internal void End()
        {
            IsCurrent = false;
            _cancel.Cancel();
        }
    }

    /// <summary>Turns the game's ONE authentication service into social sessions. It never signs in, out or links anything;
    /// it only follows PlayerIdChanged (guest sign-in, linking keeps the id, returning sign-in, sign out, switch).</summary>
    public sealed class SocialSessionCoordinator : IDisposable
    {
        private readonly IPlayerAuthenticationService _auth;

        public SocialSessionCoordinator(IPlayerAuthenticationService auth)
        {
            _auth = auth;
            Current = new SocialSession(auth != null ? auth.PlayerId : null, 0);
            if (_auth != null) _auth.PlayerIdChanged += HandlePlayerIdChanged;
        }

        public SocialSession Current { get; private set; }

        /// <summary>The access token is valid AND belongs to the current session.</summary>
        public bool IsAuthorized => _auth != null && _auth.IsAuthorized && !string.IsNullOrEmpty(Current.PlayerId) && _auth.PlayerId == Current.PlayerId;

        public bool HasIdentity => !string.IsNullOrEmpty(Current.PlayerId);

        /// <summary>Main thread; the previous session is already ended and cancelled.</summary>
        public event Action<SocialSession> SessionChanged;

        public void Dispose()
        {
            if (_auth != null) _auth.PlayerIdChanged -= HandlePlayerIdChanged;
            Current.End();
        }

        private void HandlePlayerIdChanged(string playerId)
        {
            string id = string.IsNullOrEmpty(playerId) ? null : playerId;
            if (id == Current.PlayerId) return; // e.g. a Google link: same Player ID, same social identity
            Current.End();
            Current = new SocialSession(id, Current.Generation + 1);
            SessionChanged?.Invoke(Current);
        }
    }
}
