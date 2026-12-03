using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace AlienDefense.Online.Social
{
    /// <summary>Titles, avatar frames and the achievement showcase of the signed-in player. Ownership and the showcase
    /// candidates come from the server ("cosmetics"); equipping is validated there ("equip") and shown only after the
    /// server answered. Session-bound: an account change forgets everything.</summary>
    public sealed class CosmeticsService : IDisposable
    {
        public const float MinRefreshSeconds = 30f;

        private readonly SocialGateway _gateway;
        private readonly SocialSessionCoordinator _sessions;
        private readonly HashSet<string> _owned = new HashSet<string>();
        private readonly HashSet<string> _badges = new HashSet<string>();
        private readonly List<string> _showcase = new List<string>(CosmeticCatalog.ShowcaseSize);
        private DateTime _lastRefresh;

        public CosmeticsService(SocialGateway gateway, SocialSessionCoordinator sessions)
        {
            _gateway = gateway;
            _sessions = sessions;
            _sessions.SessionChanged += HandleSession;
        }

        public bool IsLoaded { get; private set; }
        public bool IsBusy { get; private set; }
        public SocialErrorCode LastError { get; private set; }
        public string EquippedTitle { get; private set; } = CosmeticCatalog.DefaultTitle;
        public string EquippedFrame { get; private set; } = CosmeticCatalog.DefaultFrame;

        /// <summary>Server-validated equipped avatar (a_001..a_020); the default until the first answer.</summary>
        public string EquippedAvatar { get; private set; } = CosmeticCatalog.DefaultAvatar;

        /// <summary>Legacy integer of the equipped avatar (what other players and older readers see).</summary>
        public int EquippedAvatarIndex => Mathf.Max(0, CosmeticCatalog.AvatarIndex(EquippedAvatar));
        public IReadOnlyList<string> Showcase => _showcase;
        public CosmeticStats Stats { get; private set; } = new CosmeticStats();

        public event Action Changed;

        /// <summary>Items the server granted in this answer (titles / frames with a requirement).</summary>
        public event Action<IReadOnlyList<CosmeticDefinition>> Unlocked;

        public bool Owns(string id) => _owned.Contains(id) || (CosmeticCatalog.Find(id)?.IsDefault ?? false);

        /// <summary>Achievement ids the server confirmed (the only ones that can be pinned).</summary>
        public bool IsBadgeVerified(string achievementId) => _badges.Contains(achievementId);

        public int OwnedCount(CosmeticKind kind)
        {
            int n = 0;
            foreach (CosmeticDefinition d in CosmeticCatalog.All)
            {
                if (d.Kind == kind && Owns(d.Id)) n++;
            }

            return n;
        }

        public async Task<SocialResult> RefreshAsync(bool force)
        {
            if (!force && IsLoaded && _gateway.UtcNow < _lastRefresh.AddSeconds(MinRefreshSeconds)) return default;
            SocialSession session = _sessions.Current;
            _lastRefresh = _gateway.UtcNow;
            SocialResult<CosmeticsDto> r = await _gateway.ReadAsync<CosmeticsDto>("cosmetics", new EmptyPayload(), session.Token);
            if (!session.IsCurrent) return new SocialResult(SocialErrorCode.OperationCancelled, "account_changed");
            LastError = r.Error;
            if (r.Succeeded) Apply(r.Value);
            else Changed?.Invoke();
            return r.WithoutValue;
        }

        public Task<SocialResult> EquipTitleAsync(string id) =>
            Owns(id) ? EquipAsync(new EquipTitlePayload { title = id }) : Task.FromResult(new SocialResult(SocialErrorCode.NotOwned, "not_owned"));

        public Task<SocialResult> EquipFrameAsync(string id) =>
            Owns(id) ? EquipAsync(new EquipFramePayload { frame = id }) : Task.FromResult(new SocialResult(SocialErrorCode.NotOwned, "not_owned"));

        /// <summary>Equips an owned avatar; the server re-checks ownership. The frame is not touched.</summary>
        public Task<SocialResult> EquipAvatarAsync(string id) =>
            Owns(id) && CosmeticCatalog.Find(id)?.Kind == CosmeticKind.Avatar
                ? EquipAsync(new EquipAvatarPayload { avatar = id })
                : Task.FromResult(new SocialResult(SocialErrorCode.NotOwned, "not_owned"));

        /// <summary>Up to three verified achievements, in display order.</summary>
        public Task<SocialResult> SetShowcaseAsync(IReadOnlyList<string> achievementIds)
        {
            var payload = new EquipShowcasePayload();
            if (achievementIds != null)
            {
                for (int i = 0; i < achievementIds.Count && payload.showcase.Count < CosmeticCatalog.ShowcaseSize; i++)
                {
                    string id = achievementIds[i];
                    if (!IsBadgeVerified(id)) return Task.FromResult(new SocialResult(SocialErrorCode.NotOwned, "not_unlocked"));
                    if (!payload.showcase.Contains(id)) payload.showcase.Add(id);
                }
            }

            return EquipAsync(payload);
        }

        public void Dispose() => _sessions.SessionChanged -= HandleSession;

        private async Task<SocialResult> EquipAsync(object payload)
        {
            if (IsBusy) return new SocialResult(SocialErrorCode.Busy, "busy");
            SocialSession session = _sessions.Current;
            IsBusy = true;
            Changed?.Invoke();
            try
            {
                SocialResult<CosmeticsDto> r = await _gateway.MutateAsync<CosmeticsDto>("equip", payload);
                if (!session.IsCurrent) return new SocialResult(SocialErrorCode.OperationCancelled, "account_changed");
                LastError = r.Error;
                if (r.Succeeded) Apply(r.Value);
                return r.WithoutValue;
            }
            finally
            {
                IsBusy = false;
                Changed?.Invoke();
            }
        }

        private void Apply(CosmeticsDto d)
        {
            _owned.Clear();
            if (d.owned != null)
            {
                foreach (string id in d.owned)
                {
                    if (CosmeticCatalog.Find(id) != null) _owned.Add(id);
                }
            }

            _badges.Clear();
            if (d.badges != null)
            {
                foreach (string id in d.badges)
                {
                    if (CosmeticCatalog.IsShowcaseBadge(id)) _badges.Add(id);
                }
            }

            _showcase.Clear();
            if (d.showcase != null)
            {
                foreach (string id in d.showcase)
                {
                    if (_badges.Contains(id) && _showcase.Count < CosmeticCatalog.ShowcaseSize) _showcase.Add(id);
                }
            }

            EquippedTitle = d.equipped != null && Owns(d.equipped.title) ? d.equipped.title : CosmeticCatalog.DefaultTitle;
            EquippedFrame = d.equipped != null && Owns(d.equipped.frame) ? d.equipped.frame : CosmeticCatalog.DefaultFrame;
            EquippedAvatar = d.equipped != null && Owns(d.equipped.avatar) ? d.equipped.avatar : CosmeticCatalog.DefaultAvatar;
            CosmeticStatsDto s = d.stats ?? new CosmeticStatsDto();
            Stats = new CosmeticStats
            {
                Zombies = s.zombies, LevelsCompleted = s.levelsCompleted, Level = s.level, Power = s.power, Victories = s.victories,
                Friends = s.friends, GiftsSent = s.giftsSent, Rank = s.rank
            };
            IsLoaded = true;
            LastError = SocialErrorCode.None;
            var newly = new List<CosmeticDefinition>();
            if (d.newly != null)
            {
                foreach (string id in d.newly)
                {
                    CosmeticDefinition def = CosmeticCatalog.Find(id);
                    if (def != null) newly.Add(def);
                }
            }

            Changed?.Invoke();
            if (newly.Count > 0) Unlocked?.Invoke(newly);
        }

        private void HandleSession(SocialSession session)
        {
            _owned.Clear();
            _badges.Clear();
            _showcase.Clear();
            EquippedTitle = CosmeticCatalog.DefaultTitle;
            EquippedFrame = CosmeticCatalog.DefaultFrame;
            EquippedAvatar = CosmeticCatalog.DefaultAvatar;
            Stats = new CosmeticStats();
            IsLoaded = false;
            IsBusy = false;
            LastError = SocialErrorCode.None;
            _lastRefresh = default;
            Changed?.Invoke();
        }
    }
}
