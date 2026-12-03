namespace AlienDefense.Save
{
    /// <summary>Saucer collection record. The only place the save's saucer data is read or changed; SaucerService owns
    /// the rules (default always owned, equip only what is owned).</summary>
    public sealed partial class PlayerProfileService
    {
        private SaucerSaveData Saucers
        {
            get
            {
                if (_data.Saucers == null) _data.Saucers = new SaucerSaveData();
                _data.Saucers.Owned ??= new System.Collections.Generic.List<string>();
                _data.Saucers.Stars ??= new System.Collections.Generic.List<SaucerStarSaveData>();
                return _data.Saucers;
            }
        }

        public string EquippedSaucerId => Saucers.EquippedId ?? string.Empty;

        public bool IsSaucerRecordedOwned(string saucerId) => !string.IsNullOrEmpty(saucerId) && Saucers.Owned.Contains(saucerId);

        public void SetEquippedSaucer(string saucerId)
        {
            Saucers.EquippedId = saucerId ?? string.Empty;
            RequestImmediateSave();
        }

        /// <summary>Saved star level (0 = none recorded; SaucerService treats an owned saucer as at least 1 star).</summary>
        public int GetSaucerStars(string saucerId)
        {
            if (string.IsNullOrEmpty(saucerId)) return 0;
            foreach (SaucerStarSaveData s in Saucers.Stars)
                if (s != null && s.Id == saucerId) return UnityEngine.Mathf.Clamp(s.Stars, 0, 5);
            return 0;
        }

        public void SetSaucerStars(string saucerId, int stars)
        {
            if (string.IsNullOrWhiteSpace(saucerId)) return;
            stars = UnityEngine.Mathf.Clamp(stars, 1, 5);
            foreach (SaucerStarSaveData s in Saucers.Stars)
            {
                if (s != null && s.Id == saucerId)
                {
                    s.Stars = stars;
                    RequestImmediateSave();
                    return;
                }
            }

            Saucers.Stars.Add(new SaucerStarSaveData { Id = saucerId, Stars = stars });
            RequestImmediateSave();
        }

        /// <summary>Records ownership (an approved acquisition or a reward). Idempotent: a second grant changes nothing.</summary>
        public bool RecordSaucerOwned(string saucerId)
        {
            if (string.IsNullOrWhiteSpace(saucerId) || Saucers.Owned.Contains(saucerId)) return false;
            Saucers.Owned.Add(saucerId);
            RequestImmediateSave();
            return true;
        }
    }
}
