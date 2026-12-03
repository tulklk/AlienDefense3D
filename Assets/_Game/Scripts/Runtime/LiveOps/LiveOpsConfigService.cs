using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlienDefense.LiveOps
{
    public enum LiveOpsConfigSource
    {
        Defaults = 0,
        LastKnownGood = 1,
        Server = 2
    }

    /// <summary>Versioned LiveOps configuration (feature flags, announcements, maintenance banner, feature unlock milestones,
    /// minimum app version). Order of trust: safe local defaults -> last-known-good from this device -> a validated server
    /// config (galactic_events "config"). A config that fails validation or has an unsupported schema is ignored (the previous
    /// one stays). While a battle runs the config is frozen: a newer one is staged and applied when the battle ends.
    /// Presentation / gating only - rewards and eligibility are re-checked by the server on every call.</summary>
    public sealed class LiveOpsConfigService
    {
        public const int SupportedSchema = 1;
        private const int MaxAnnouncements = 5;
        private const int MaxText = 300;

        private readonly string _storageKey;
        private readonly ILiveOpsConfigStore _store;
        private readonly Action<string> _log;
        private LiveOpsConfigDto _staged;
        private bool _frozen;

        public LiveOpsConfigService(string environment, ILiveOpsConfigStore store = null, Action<string> log = null)
        {
            _storageKey = "AlienDefense.LiveOps.Config." + (environment ?? "unknown");
            _store = store ?? new PlayerPrefsLiveOpsConfigStore();
            _log = log;
            Current = Defaults();
            Source = LiveOpsConfigSource.Defaults;
            string cached = _store.Read(_storageKey);
            if (!string.IsNullOrEmpty(cached))
            {
                LiveOpsConfigDto parsed = Parse(cached);
                if (parsed != null && Validate(parsed).Count == 0)
                {
                    Current = parsed;
                    Source = LiveOpsConfigSource.LastKnownGood;
                }
            }
        }

        public LiveOpsConfigDto Current { get; private set; }
        public LiveOpsConfigSource Source { get; private set; }
        public bool HasStaged => _staged != null;
        public event Action Changed;

        /// <summary>Safe defaults: every LiveOps feature OFF (nothing new appears without a validated server config), the
        /// unlock milestones of the design, no announcements, no maintenance.</summary>
        public static LiveOpsConfigDto Defaults() => new LiveOpsConfigDto
        {
            schema = SupportedSchema,
            version = 0,
            minAppVersion = "0.0.0",
            flags = new LiveOpsFlagsDto { onboarding = true },
            unlocks = new FeatureUnlocksDto { events = 2, friends = 1, missions = 1, bossHunt = 3 },
            maintenance = new MaintenanceDto(),
            announcements = new List<AnnouncementDto>(),
        };

        /// <summary>Applies a server config after validation. Returns the problems (empty = accepted or staged).</summary>
        public List<string> Offer(LiveOpsConfigDto incoming)
        {
            List<string> problems = Validate(incoming);
            if (problems.Count > 0)
            {
                _log?.Invoke("[LiveOps] server config refused (kept " + Source + " v" + Current.version + "): " + string.Join("; ", problems));
                return problems;
            }

            if (incoming.version < Current.version && Source == LiveOpsConfigSource.Server)
            {
                _log?.Invoke("[LiveOps] config version went back " + Current.version + " -> " + incoming.version + " (rollback published)");
            }

            _store.Write(_storageKey, JsonUtility.ToJson(incoming));
            if (_frozen)
            {
                _staged = incoming;
                return problems;
            }

            Apply(incoming);
            return problems;
        }

        /// <summary>Battles pin the config: nothing changes until <see cref="Unfreeze"/>.</summary>
        public void Freeze() => _frozen = true;

        public void Unfreeze()
        {
            _frozen = false;
            if (_staged == null) return;
            LiveOpsConfigDto staged = _staged;
            _staged = null;
            Apply(staged);
        }

        private void Apply(LiveOpsConfigDto config)
        {
            Current = config;
            Source = LiveOpsConfigSource.Server;
            Changed?.Invoke();
        }

        public bool IsUpdateRequired(string appVersion) => CompareVersions(appVersion, Current.minAppVersion) < 0;

        public bool MaintenanceActive(DateTime utcNow)
        {
            MaintenanceDto m = Current.maintenance;
            return m != null && m.active && (m.endsAt <= 0 || ServerClock.FromMs(m.endsAt) > utcNow);
        }

        /// <summary>Announcements live right now, highest priority first (bounded list).</summary>
        public void GetAnnouncements(DateTime utcNow, List<AnnouncementDto> results)
        {
            results.Clear();
            if (Current.announcements == null) return;
            foreach (AnnouncementDto a in Current.announcements)
            {
                if (a == null) continue;
                if (a.startsAt > 0 && ServerClock.FromMs(a.startsAt) > utcNow) continue;
                if (a.endsAt > 0 && ServerClock.FromMs(a.endsAt) <= utcNow) continue;
                results.Add(a);
            }

            results.Sort((x, y) => y.priority.CompareTo(x.priority));
        }

        public static LiveOpsConfigDto Parse(string json)
        {
            try
            {
                return string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<LiveOpsConfigDto>(json);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        /// <summary>Schema / bounds check. A config must never be able to reference assets or code: it only carries flags,
        /// numbers in fixed ranges and short plain texts (shown with rich text off).</summary>
        public static List<string> Validate(LiveOpsConfigDto c)
        {
            var problems = new List<string>();
            if (c == null)
            {
                problems.Add("missing");
                return problems;
            }

            if (c.schema != SupportedSchema) problems.Add("unsupported schema " + c.schema);
            if (c.version < 0) problems.Add("negative version");
            if (c.flags == null) problems.Add("no flags");
            if (c.unlocks == null) problems.Add("no unlocks");
            else if (Out(c.unlocks.events) || Out(c.unlocks.friends) || Out(c.unlocks.missions) || Out(c.unlocks.bossHunt)) problems.Add("unlock milestone out of range 0..20");
            if (c.minAppVersion != null && !TryParseVersion(c.minAppVersion, out _)) problems.Add("bad minAppVersion");
            if (c.announcements != null)
            {
                if (c.announcements.Count > MaxAnnouncements) problems.Add("too many announcements");
                foreach (AnnouncementDto a in c.announcements)
                {
                    if (a == null || string.IsNullOrEmpty(a.id) || Long(a.title) || Long(a.body)) problems.Add("bad announcement");
                }
            }

            if (c.maintenance != null && (Long(c.maintenance.title) || Long(c.maintenance.body))) problems.Add("maintenance text too long");
            return problems;
        }

        private static bool Out(int v) => v < 0 || v > 20;
        private static bool Long(string s) => s != null && s.Length > MaxText;

        public static int CompareVersions(string a, string b)
        {
            if (!TryParseVersion(a, out int[] x)) return 0; // unknown app version: never lock the player out
            if (!TryParseVersion(b, out int[] y)) return 0;
            for (int i = 0; i < 3; i++)
            {
                if (x[i] != y[i]) return x[i].CompareTo(y[i]);
            }

            return 0;
        }

        public static bool TryParseVersion(string value, out int[] parts)
        {
            parts = new int[3];
            if (string.IsNullOrEmpty(value)) return false;
            string[] split = value.Split('.');
            if (split.Length < 1 || split.Length > 3) return false;
            for (int i = 0; i < split.Length; i++)
            {
                if (!int.TryParse(split[i], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out parts[i])) return false;
            }

            return true;
        }
    }

    public interface ILiveOpsConfigStore
    {
        string Read(string key);
        void Write(string key, string json);
    }

    public sealed class PlayerPrefsLiveOpsConfigStore : ILiveOpsConfigStore
    {
        public string Read(string key) => PlayerPrefs.GetString(key, string.Empty);

        public void Write(string key, string json)
        {
            PlayerPrefs.SetString(key, json ?? string.Empty);
            PlayerPrefs.Save();
        }
    }
}
