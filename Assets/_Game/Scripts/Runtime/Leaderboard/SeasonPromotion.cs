using System;
using UnityEngine;

namespace AlienDefense.Leaderboards
{
    /// <summary>Remembers the highest season tier a player was already shown, per environment + Player ID + season.</summary>
    public interface IPromotionSeenStore
    {
        /// <summary>-1 = nothing recorded yet.</summary>
        int Get(string key);
        void Set(string key, int value);
    }

    /// <summary>PlayerPrefs store (device-local; a reinstall shows the current tier once more, never a reward).</summary>
    public sealed class PlayerPrefsPromotionStore : IPromotionSeenStore
    {
        private const string Prefix = "AlienDefense.SeasonPromotion.";
        public int Get(string key) => PlayerPrefs.GetInt(Prefix + key, -1);

        public void Set(string key, int value)
        {
            PlayerPrefs.SetInt(Prefix + key, value);
            PlayerPrefs.Save();
        }
    }

    public readonly struct PromotionEvent
    {
        public readonly string EventId;
        public readonly string SeasonId;
        public readonly SeasonRankTier From;
        public readonly SeasonRankTier To;
        public readonly int Score;
        public readonly bool Provisional;

        public PromotionEvent(string eventId, string seasonId, SeasonRankTier from, SeasonRankTier to, int score, bool provisional)
        {
            EventId = eventId;
            SeasonId = seasonId;
            From = from;
            To = to;
            Score = score;
            Provisional = provisional;
        }
    }

    /// <summary>Detects a season tier promotion from SERVER-confirmed data only (season answer + board rank). Not a
    /// singleton: the rankings presenter owns one. Never grants anything - rewards are separate server entitlements.
    /// Rules: shown once per (environment, player, season, tier); a lower tier (someone overtook you, title lost) never
    /// shows a popup and never lowers the record; the first observation of a season with a tier shows it once.</summary>
    public sealed class SeasonPromotionService
    {
        private readonly IPromotionSeenStore _store;

        public SeasonPromotionService(IPromotionSeenStore store)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
        }

        public static string Key(string environment, string playerId, string seasonId) => environment + "|" + playerId + "|" + seasonId;

        /// <param name="serverConfirmed">False when the standing came from a cache / offline state: never a popup then.</param>
        public bool TryDetect(string environment, string playerId, string seasonId, SeasonStanding standing, bool serverConfirmed, out PromotionEvent promotion)
        {
            promotion = default;
            if (!serverConfirmed || string.IsNullOrEmpty(playerId) || string.IsNullOrEmpty(seasonId) || string.IsNullOrEmpty(environment)) return false;
            string key = Key(environment, playerId, seasonId);
            int seen = _store.Get(key);
            if ((int)standing.Display <= seen) return false;
            if (standing.Display == SeasonRankTier.Unranked)
            {
                _store.Set(key, 0);
                return false;
            }

            var from = (SeasonRankTier)Math.Max(0, seen);
            promotion = new PromotionEvent(seasonId + ":" + (int)standing.Display, seasonId, from, standing.Display, standing.Score, standing.Provisional);
            return true;
        }

        /// <summary>Called when the popup was shown: the same promotion never appears again (also after a restart).</summary>
        public void Acknowledge(string environment, string playerId, in PromotionEvent promotion)
        {
            string key = Key(environment, playerId, promotion.SeasonId);
            if ((int)promotion.To > _store.Get(key)) _store.Set(key, (int)promotion.To);
        }
    }
}
