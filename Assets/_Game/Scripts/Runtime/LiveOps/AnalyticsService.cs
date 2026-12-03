using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlienDefense.LiveOps
{
    /// <summary>The analytics event schema: every event name and the only parameter keys it may carry. Anything else is dropped
    /// before it reaches a sink. No parameter may hold an email, real name, Player ID, token, device id or location - keys
    /// are fixed here and string values are sanitized (see AnalyticsService.Clean). Documented in Docs/Roadmap/PHASE_04_ANALYTICS.md.</summary>
    public static class AnalyticsSchema
    {
        public const string FirstLaunch = "first_launch";
        public const string SessionStart = "session_start";
        public const string TutorialStarted = "tutorial_started";
        public const string TutorialStep = "tutorial_step";
        public const string TutorialCompleted = "tutorial_completed";
        public const string TutorialSkipped = "tutorial_skipped";
        public const string CampaignStarted = "campaign_started";
        public const string CampaignCompleted = "campaign_completed";
        public const string CampaignFailed = "campaign_failed";
        public const string EventEntered = "event_entered";
        public const string EventCompleted = "event_completed";
        public const string EventFailed = "event_failed";
        public const string BossHuntCompleted = "boss_hunt_completed";
        public const string TowerUpgrade = "tower_upgrade";
        public const string WeaponUpgrade = "weapon_upgrade";
        public const string MissionCompleted = "mission_completed";
        public const string RewardClaimed = "reward_claimed";
        public const string ResourceSource = "resource_source";
        public const string ResourceSink = "resource_sink";
        public const string GiftSent = "gift_sent";
        public const string GiftClaimed = "gift_claimed";
        public const string AchievementCompleted = "achievement_completed";
        public const string ShopOpened = "shop_opened";
        public const string AuthOutcome = "auth_outcome";

        private static readonly Dictionary<string, string[]> Keys = new Dictionary<string, string[]>
        {
            { FirstLaunch, new string[0] },
            { SessionStart, new[] { "session_number" } },
            { TutorialStarted, new[] { "step" } },
            { TutorialStep, new[] { "step", "index" } },
            { TutorialCompleted, new[] { "step" } },
            { TutorialSkipped, new[] { "step" } },
            { CampaignStarted, new[] { "level", "attempt" } },
            { CampaignCompleted, new[] { "level", "stars", "hp_pct", "seconds" } },
            { CampaignFailed, new[] { "level", "wave", "seconds" } },
            { EventEntered, new[] { "event", "mode", "difficulty" } },
            { EventCompleted, new[] { "event", "mode", "score", "waves", "seconds" } },
            { EventFailed, new[] { "event", "mode", "score", "waves", "seconds" } },
            { BossHuntCompleted, new[] { "boss", "difficulty", "victory", "seconds" } },
            { TowerUpgrade, new[] { "tower", "level", "context" } },
            { WeaponUpgrade, new[] { "item", "level" } },
            { MissionCompleted, new[] { "mission", "category" } },
            { RewardClaimed, new[] { "source", "coins", "gems", "xp" } },
            { ResourceSource, new[] { "resource", "amount", "source" } },
            { ResourceSink, new[] { "resource", "amount", "sink" } },
            { GiftSent, new[] { "count" } },
            { GiftClaimed, new[] { "count", "energy" } },
            { AchievementCompleted, new[] { "achievement", "tier" } },
            { ShopOpened, new[] { "tab" } },
            { AuthOutcome, new[] { "provider", "result" } },
        };

        public static bool IsKnown(string name) => name != null && Keys.ContainsKey(name);

        public static bool Allows(string name, string key) => Keys.TryGetValue(name, out string[] keys) && Array.IndexOf(keys, key) >= 0;

        public static IEnumerable<string> EventNames => Keys.Keys;
    }

    /// <summary>One sanitized event as handed to a sink.</summary>
    public sealed class AnalyticsEvent
    {
        public string Name;
        public long UtcMs;
        public readonly Dictionary<string, object> Parameters = new Dictionary<string, object>(6);
    }

    public interface IAnalyticsSink
    {
        void Send(AnalyticsEvent e);
    }

    /// <summary>Keeps the last events in memory (QA / Editor inspection in development builds). Sends nothing anywhere.</summary>
    public sealed class RingBufferAnalyticsSink : IAnalyticsSink
    {
        private readonly AnalyticsEvent[] _items;
        private int _next;

        public RingBufferAnalyticsSink(int capacity = 200)
        {
            _items = new AnalyticsEvent[Mathf.Clamp(capacity, 8, 2000)];
        }

        public int Count { get; private set; }

        public void Send(AnalyticsEvent e)
        {
            _items[_next] = e;
            _next = (_next + 1) % _items.Length;
            Count = Mathf.Min(Count + 1, _items.Length);
        }

        public void CopyTo(List<AnalyticsEvent> results)
        {
            results.Clear();
            for (int i = 0; i < Count; i++)
            {
                AnalyticsEvent e = _items[(_next - Count + i + _items.Length) % _items.Length];
                if (e != null) results.Add(e);
            }
        }
    }

    public enum AnalyticsConsentState
    {
        Unknown = 0,
        Granted = 1,
        Denied = 2
    }

    /// <summary>Structured, consent-gated analytics. Nothing is collected unless (1) the player granted consent, (2) the LiveOps
    /// flag "analytics" is on and (3) a sink exists. No analytics SDK is installed in this project: the only sink today is the
    /// in-memory ring buffer of development builds; the UGS Analytics sink is BLOCKED pending owner approval of the package and
    /// of the consent / privacy text. App-lifetime, owned by the LiveOps hub.</summary>
    public sealed class AnalyticsService
    {
        private const string ConsentKey = "AlienDefense.Analytics.Consent";
        private const string LaunchedKey = "AlienDefense.Analytics.Launched";
        private const string SessionsKey = "AlienDefense.Analytics.Sessions";
        private const int MaxString = 48;
        private readonly List<IAnalyticsSink> _sinks = new List<IAnalyticsSink>(2);
        private readonly Func<bool> _flagEnabled;
        private readonly Func<long> _nowMs;
        private int _dropped;

        public AnalyticsService(Func<bool> flagEnabled, Func<long> nowMs = null)
        {
            _flagEnabled = flagEnabled ?? (() => false);
            _nowMs = nowMs ?? (() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            Consent = (AnalyticsConsentState)Mathf.Clamp(PlayerPrefs.GetInt(ConsentKey, 0), 0, 2);
        }

        public AnalyticsConsentState Consent { get; private set; }
        public int Dropped => _dropped;
        public bool IsCollecting => Consent == AnalyticsConsentState.Granted && _flagEnabled() && _sinks.Count > 0;
        public event Action<AnalyticsConsentState> ConsentChanged;

        public void AddSink(IAnalyticsSink sink)
        {
            if (sink != null && !_sinks.Contains(sink)) _sinks.Add(sink);
        }

        public void SetConsent(bool granted)
        {
            Consent = granted ? AnalyticsConsentState.Granted : AnalyticsConsentState.Denied;
            PlayerPrefs.SetInt(ConsentKey, (int)Consent);
            PlayerPrefs.Save();
            ConsentChanged?.Invoke(Consent);
        }

        /// <summary>first_launch once per install, session_start every app start (both only when collecting).</summary>
        public void TrackAppStart()
        {
            int sessions = PlayerPrefs.GetInt(SessionsKey, 0) + 1;
            PlayerPrefs.SetInt(SessionsKey, sessions);
            if (PlayerPrefs.GetInt(LaunchedKey, 0) == 0)
            {
                PlayerPrefs.SetInt(LaunchedKey, 1);
                Track(AnalyticsSchema.FirstLaunch);
            }

            Track(AnalyticsSchema.SessionStart, ("session_number", sessions));
        }

        public void Track(string name, params (string key, object value)[] parameters)
        {
            if (!IsCollecting) return;
            if (!AnalyticsSchema.IsKnown(name))
            {
                _dropped++;
                return;
            }

            var e = new AnalyticsEvent { Name = name, UtcMs = _nowMs() };
            if (parameters != null)
            {
                foreach ((string key, object value) in parameters)
                {
                    if (!AnalyticsSchema.Allows(name, key)) { _dropped++; continue; }
                    object clean = Clean(value);
                    if (clean != null) e.Parameters[key] = clean;
                }
            }

            for (int i = 0; i < _sinks.Count; i++)
            {
                try
                {
                    _sinks[i].Send(e);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[Analytics] sink failed: " + ex.GetType().Name);
                }
            }
        }

        /// <summary>Numbers and booleans pass; strings are cut to 48 chars and refused when they look like an email, a URL or
        /// a long opaque id (Player IDs, tokens).</summary>
        public static object Clean(object value)
        {
            switch (value)
            {
                case null: return null;
                case bool b: return b;
                case int i: return i;
                case long l: return l;
                case float f: return float.IsNaN(f) || float.IsInfinity(f) ? 0f : f;
                case string s:
                    if (s.IndexOf('@') >= 0 || s.IndexOf("://", StringComparison.Ordinal) >= 0) return null;
                    if (s.Length > 20 && s.IndexOf(' ') < 0 && s.IndexOf('_') < 0) return null; // opaque id / token shape
                    return s.Length > MaxString ? s.Substring(0, MaxString) : s;
                default: return null;
            }
        }
    }
}
