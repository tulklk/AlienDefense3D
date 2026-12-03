using System;
using System.Collections.Generic;

namespace AlienDefense.Online.Social
{
    public enum SocialEventKind
    {
        RequestReceived,

        /// <summary>A request this player sent was accepted.</summary>
        RequestAccepted
    }

    public readonly struct SocialEvent
    {
        public SocialEvent(SocialEventKind kind, SocialPerson person)
        {
            Kind = kind;
            Person = person;
        }

        public SocialEventKind Kind { get; }
        public SocialPerson Person { get; }
    }

    /// <summary>Badge and in-game social events, derived ONLY from the real relationship lists (no push notifications).
    /// The count is unknown (null) until the lists are loaded for the signed-in account, equals the unresolved incoming
    /// requests afterwards, and is forgotten on every account change. The first load sets the count without events; a
    /// repeated or re-ordered server event cannot count twice because lists are compared, not events counted. Being removed,
    /// declined or blocked is silent: the lists change, nobody is told.</summary>
    public sealed class SocialNotificationService : IDisposable
    {
        private readonly SocialRelationshipService _relations;
        private readonly SocialSessionCoordinator _sessions;
        private readonly Dictionary<string, RelationshipState> _known = new Dictionary<string, RelationshipState>();
        private bool _baseline;

        public SocialNotificationService(SocialRelationshipService relations, SocialSessionCoordinator sessions)
        {
            _relations = relations;
            _sessions = sessions;
            _relations.Changed += Evaluate;
            _sessions.SessionChanged += HandleSession;
        }

        /// <summary>Unresolved incoming friend requests; null = not known (show no badge).</summary>
        public int? PendingRequests { get; private set; }

        public event Action PendingRequestsChanged;
        public event Action<SocialEvent> Raised;

        public void Dispose()
        {
            _relations.Changed -= Evaluate;
            _sessions.SessionChanged -= HandleSession;
        }

        private void Evaluate()
        {
            if (!_relations.IsLoaded)
            {
                // offline or reloading: keep the last count of THIS account, learn nothing from empty lists
                return;
            }

            var now = new Dictionary<string, RelationshipState>();
            List<SocialEvent> events = null;
            Collect(_relations.Incoming, now, ref events);
            Collect(_relations.Outgoing, now, ref events);
            Collect(_relations.Friends, now, ref events);
            Collect(_relations.Blocked, now, ref events);
            _known.Clear();
            foreach (KeyValuePair<string, RelationshipState> e in now) _known[e.Key] = e.Value;
            bool first = !_baseline;
            _baseline = true;
            SetCount(_relations.Incoming.Count);
            if (first || events == null) return;
            foreach (SocialEvent e in events) Raised?.Invoke(e);
        }

        private void Collect(IReadOnlyList<SocialPerson> people, Dictionary<string, RelationshipState> now, ref List<SocialEvent> events)
        {
            foreach (SocialPerson p in people)
            {
                _known.TryGetValue(p.MemberId, out RelationshipState before); // missing = Unknown
                if (_baseline && !p.HasName)
                {
                    // a live event arrives before the name: the badge counts at once, the event waits for the name
                    if (before != RelationshipState.Unknown) now[p.MemberId] = before;
                    continue;
                }

                now[p.MemberId] = p.State;
                if (p.State == before) continue;
                if (p.State == RelationshipState.IncomingPending) (events = events ?? new List<SocialEvent>()).Add(new SocialEvent(SocialEventKind.RequestReceived, p));
                else if (p.State == RelationshipState.Friends && before == RelationshipState.OutgoingPending) (events = events ?? new List<SocialEvent>()).Add(new SocialEvent(SocialEventKind.RequestAccepted, p));
            }
        }

        private void SetCount(int? count)
        {
            if (PendingRequests == count) return;
            PendingRequests = count;
            PendingRequestsChanged?.Invoke();
        }

        private void HandleSession(SocialSession session)
        {
            _known.Clear();
            _baseline = false;
            SetCount(null);
        }
    }
}
