using System;
using AlienDefense.Save;

namespace AlienDefense.Meta.Saucers
{
    /// <summary>Result of an equip / unlock / star request. Serialized nowhere - append only for readability.</summary>
    public enum SaucerActionResult
    {
        Success = 0,
        AlreadyDone = 1,
        UnknownSaucer = 2,
        NotOwned = 3,
        AcquisitionNotAvailable = 4,
        NotEnoughCards = 5,
        MaxStars = 6,
        Busy = 7,
    }

    /// <summary>Galactic Saucer Collection rules over the player's save (PlayerProfileService):
    /// - the default saucer is always owned; owned saucers are at least 1 star;
    /// - only an owned saucer can be equipped (never by preview selection); unknown ids fall back to the default;
    /// - unlocking and star upgrades spend the saucer's own Saucer Card (a MetaItem in the shared inventory), all or
    ///   nothing, inside one save batch, guarded against re-entry (double tap / retry). Both are refused with
    ///   AcquisitionNotAvailable while SaucerProgressionConfig.EconomyApproved is off - the shipped values are
    ///   proposals, so nothing is spent today.
    /// Visual only: no combat stat reads this service (abilities are concepts until AbilitiesApproved).</summary>
    public sealed class SaucerService
    {
        private readonly PlayerProfileService _profile;
        private bool _busy;

        public SaucerService(PlayerProfileService profile, SaucerCatalog catalog)
        {
            _profile = profile;
            Catalog = catalog;
        }

        public SaucerCatalog Catalog { get; }
        public SaucerProgressionConfig Progression => Catalog != null ? Catalog.Progression : null;
        public bool EconomyApproved => Progression != null && Progression.EconomyApproved;
        public bool AbilitiesApproved => Progression != null && Progression.AbilitiesApproved;

        /// <summary>Raised after the equipped saucer, the owned set, stars or card counts changed through this service.</summary>
        public event Action Changed;

        public SaucerDefinition Equipped
        {
            get
            {
                SaucerDefinition equipped = Catalog != null ? Catalog.Get(_profile?.EquippedSaucerId) : null;
                return equipped != null && IsOwned(equipped) ? equipped : Catalog?.Default;
            }
        }

        public bool IsOwned(SaucerDefinition saucer)
        {
            if (saucer == null) return false;
            if (saucer.IsDefault || Catalog != null && Catalog.Default == saucer) return true;
            return _profile != null && _profile.IsSaucerRecordedOwned(saucer.Id);
        }

        public bool IsEquipped(SaucerDefinition saucer) => saucer != null && Equipped == saucer;

        public int OwnedCount
        {
            get
            {
                int n = 0;
                if (Catalog == null) return 0;
                foreach (SaucerDefinition s in Catalog.Saucers) if (IsOwned(s)) n++;
                return n;
            }
        }

        // ------------------------------------------------------------------ cards and stars

        /// <summary>0 when not owned; owned saucers are 1..5.</summary>
        public int GetStars(SaucerDefinition saucer)
        {
            if (!IsOwned(saucer)) return 0;
            int saved = _profile != null ? _profile.GetSaucerStars(saucer.Id) : 0;
            return Math.Max(1, Math.Min(SaucerProgressionConfig.MaxStars, saved));
        }

        public int GetCardCount(SaucerDefinition saucer)
        {
            string id = saucer != null ? saucer.CardItemId : null;
            return string.IsNullOrEmpty(id) || _profile == null ? 0 : _profile.GetItemAmount(id);
        }

        public int UnlockCardsRequired(SaucerDefinition saucer) =>
            saucer == null || saucer.IsDefault || Progression == null ? 0 : Progression.UnlockCards(saucer.Rarity);

        /// <summary>Cards for the next star (0 = not owned or already at 5 stars).</summary>
        public int NextStarCardsRequired(SaucerDefinition saucer) =>
            saucer == null || Progression == null || !IsOwned(saucer) ? 0 : Progression.StarUpgradeCards(saucer.Rarity, GetStars(saucer));

        /// <summary>Cards the current goal needs: unlock while locked, the next star while owned (0 at max stars).</summary>
        public int CurrentGoalCards(SaucerDefinition saucer) => IsOwned(saucer) ? NextStarCardsRequired(saucer) : UnlockCardsRequired(saucer);

        public bool CanUnlock(SaucerDefinition saucer) =>
            EconomyApproved && saucer != null && !IsOwned(saucer) && GetCardCount(saucer) >= UnlockCardsRequired(saucer);

        public bool CanUpgradeStar(SaucerDefinition saucer)
        {
            int need = NextStarCardsRequired(saucer);
            return EconomyApproved && need > 0 && GetCardCount(saucer) >= need;
        }

        // ------------------------------------------------------------------ actions

        /// <summary>Equips an owned saucer (free). Preview selection never calls this.</summary>
        public SaucerActionResult Equip(string saucerId)
        {
            SaucerDefinition saucer = Catalog != null ? Catalog.Get(saucerId) : null;
            if (saucer == null) return SaucerActionResult.UnknownSaucer;
            if (!IsOwned(saucer)) return SaucerActionResult.NotOwned;
            if (IsEquipped(saucer)) return SaucerActionResult.AlreadyDone;
            _profile.SetEquippedSaucer(saucer.IsDefault ? string.Empty : saucer.Id);
            Changed?.Invoke();
            return SaucerActionResult.Success;
        }

        /// <summary>Unlock with the saucer's own cards: validates, spends exactly the requirement, grants ownership at
        /// 1 star - one save write. A second call (double tap, retry) answers AlreadyDone and spends nothing.</summary>
        public SaucerActionResult TryUnlock(string saucerId)
        {
            SaucerDefinition saucer = Catalog != null ? Catalog.Get(saucerId) : null;
            if (saucer == null) return SaucerActionResult.UnknownSaucer;
            if (IsOwned(saucer)) return SaucerActionResult.AlreadyDone;
            if (!EconomyApproved || string.IsNullOrEmpty(saucer.CardItemId)) return SaucerActionResult.AcquisitionNotAvailable;
            if (_busy) return SaucerActionResult.Busy;
            int need = UnlockCardsRequired(saucer);
            if (GetCardCount(saucer) < need) return SaucerActionResult.NotEnoughCards;
            _busy = true;
            try
            {
                _profile.BeginBatch();
                try
                {
                    if (!_profile.TrySpendItem(saucer.CardItemId, need)) return SaucerActionResult.NotEnoughCards;
                    _profile.RecordSaucerOwned(saucer.Id);
                    _profile.SetSaucerStars(saucer.Id, 1);
                }
                finally
                {
                    _profile.EndBatch();
                }
            }
            finally
            {
                _busy = false;
            }

            Changed?.Invoke();
            return SaucerActionResult.Success;
        }

        /// <summary>Raises an owned saucer by one star with its own cards (same all-or-nothing rules as TryUnlock).</summary>
        public SaucerActionResult TryUpgradeStar(string saucerId)
        {
            SaucerDefinition saucer = Catalog != null ? Catalog.Get(saucerId) : null;
            if (saucer == null) return SaucerActionResult.UnknownSaucer;
            if (!IsOwned(saucer)) return SaucerActionResult.NotOwned;
            int stars = GetStars(saucer);
            if (stars >= SaucerProgressionConfig.MaxStars) return SaucerActionResult.MaxStars;
            if (!EconomyApproved || string.IsNullOrEmpty(saucer.CardItemId)) return SaucerActionResult.AcquisitionNotAvailable;
            if (_busy) return SaucerActionResult.Busy;
            int need = NextStarCardsRequired(saucer);
            if (need <= 0 || GetCardCount(saucer) < need) return SaucerActionResult.NotEnoughCards;
            _busy = true;
            try
            {
                _profile.BeginBatch();
                try
                {
                    if (!_profile.TrySpendItem(saucer.CardItemId, need)) return SaucerActionResult.NotEnoughCards;
                    _profile.SetSaucerStars(saucer.Id, stars + 1);
                }
                finally
                {
                    _profile.EndBatch();
                }
            }
            finally
            {
                _busy = false;
            }

            Changed?.Invoke();
            return SaucerActionResult.Success;
        }

        /// <summary>Requirement text for cards / popups (honest: proposals are labelled as such).</summary>
        public string RequirementLabel(SaucerDefinition saucer)
        {
            if (saucer == null) return string.Empty;
            if (saucer.IsDefault) return "Starting saucer";
            string text = UnlockCardsRequired(saucer) + " " + saucer.DisplayName + " Cards";
            return EconomyApproved ? text : text + " (coming soon)";
        }

        /// <summary>Static fallback used where no service is at hand (no proposal numbers).</summary>
        public static string RequirementText(SaucerDefinition saucer) =>
            saucer == null ? string.Empty : saucer.IsDefault ? "Starting saucer" : saucer.DisplayName + " Cards (coming soon)";

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Debug / QA only: grants a saucer without any cost (Editor and development builds).</summary>
        public bool DebugGrant(string saucerId)
        {
            SaucerDefinition saucer = Catalog != null ? Catalog.Get(saucerId) : null;
            if (saucer == null || IsOwned(saucer)) return false;
            bool granted = _profile.RecordSaucerOwned(saucer.Id);
            if (granted) Changed?.Invoke();
            return granted;
        }
#endif
    }
}
