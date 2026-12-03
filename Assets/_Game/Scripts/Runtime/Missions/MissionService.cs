using System;
using System.Collections.Generic;
using AlienDefense.Core;
using AlienDefense.Meta;
using AlienDefense.Save;
using UnityEngine;

namespace AlienDefense.Missions
{
    /// <summary>Galactic Missions application service (ApplicationServices.Missions): daily / weekly periods, progress
    /// from real gameplay, completion detection, and safe claiming.
    ///
    /// Progress is stored as counters per scope (daily, weekly, lifetime) in PlayerProfileService; a mission reads the
    /// counter of its objective, so several missions sharing one objective all advance from the same event and a
    /// reload never duplicates anything. Battle progress is committed once per run id, on a confirmed victory only.
    /// Claims mark the reward key and pay inside one profile batch (one atomic save); a key is never paid twice.
    ///
    /// Periods are UTC (MissionSchedule) and only move forward: setting the device clock back cannot reopen a day.
    /// Without a trusted server time an offline player CAN still move the clock forward to reset early - this is a
    /// documented limitation of offline mode.</summary>
    public sealed partial class MissionService : IDisposable
    {
        public const string DailyPrefix = "d:";
        public const string WeeklyPrefix = "w:";
        public const string EventPrefix = "e:";
        private const string CampaignPrefix = "c:";
        private const string AchievementPrefix = "a:";
        private const long RollbackToleranceTicks = TimeSpan.TicksPerMinute * 5;

        private readonly PlayerProfileService _profile;
        private readonly MissionCatalog _catalog;
        private readonly LevelCatalog _levels;
        private readonly MetaItemCatalog _items;
        private readonly IMissionClock _clock;
        private readonly List<MissionDefinition> _valid = new List<MissionDefinition>(64);
        private readonly List<MissionDefinition> _newlyCompleted = new List<MissionDefinition>(8);
        private readonly List<string> _bumped = new List<string>(8);
        private readonly List<string> _groupsSeen = new List<string>(16);

        private AlienDefense.Meta.Research.ResearchService _research;
        private AlienDefense.Base.BaseProgressionService _base;
        private AlienDefense.Meta.Evolution.UfoEvolutionService _evolution;
        private InventoryService _inventory;
        private bool _claimInProgress;
        private AlienDefense.Progression.ProfileLevelAccessProvider _access;
        private readonly Dictionary<MissionObjective, Func<long>> _derived = new Dictionary<MissionObjective, Func<long>>();

        /// <summary>Anything that changes what the Missions UI shows (progress, claims, period roll).</summary>
        public event Action Changed;

        /// <summary>Missions that just became complete (for the "Mission Complete!" toast). Not raised for the
        /// one-time back-fill of progress that existed before missions shipped.</summary>
        public event Action<IReadOnlyList<MissionDefinition>> MissionsCompleted;

        public MissionService(PlayerProfileService profile, MissionCatalog catalog, LevelCatalog levels = null,
            MetaItemCatalog items = null, IMissionClock clock = null)
        {
            _profile = profile;
            _catalog = catalog;
            _levels = levels;
            _items = items;
            _clock = clock ?? new SystemMissionClock();

            if (_catalog != null)
            {
                var ids = new List<string>();
                for (int i = 0; i < _catalog.Missions.Count; i++)
                {
                    MissionDefinition d = _catalog.Missions[i];
                    if (!MissionCatalog.IsValid(d, out string error))
                    {
                        Debug.LogWarning("[MissionService] Skipped invalid mission: " + error);
                        continue;
                    }

                    if (ids.Contains(d.Id))
                    {
                        Debug.LogWarning("[MissionService] Skipped duplicate mission id '" + d.Id + "'.");
                        continue;
                    }

                    ids.Add(d.Id);
                    _valid.Add(d);
                }
            }
        }

        public MissionCatalog Catalog => _catalog;
        public bool IsAvailable => _profile != null && _catalog != null;

        /// <summary>True when the device clock is more than a few minutes behind the latest time already seen.</summary>
        public bool ClockRollbackDetected { get; private set; }

        public int CurrentDailyPeriod => _profile != null ? _profile.MissionDailyPeriod : 0;
        public int CurrentWeeklyPeriod => _profile != null ? _profile.MissionWeeklyPeriod : 0;

        // ------------------------------------------------------------------ meta sources

        /// <summary>Listens to the meta systems' success events (research, base buildings, UFO evolution, equipment).
        /// Any of them may be null. Called once by ApplicationServices.</summary>
        public void AttachMetaSources(AlienDefense.Meta.Research.ResearchService research, AlienDefense.Base.BaseProgressionService baseProgression,
            AlienDefense.Meta.Evolution.UfoEvolutionService evolution, InventoryService inventory)
        {
            DetachMetaSources();
            _research = research;
            _base = baseProgression;
            _evolution = evolution;
            _inventory = inventory;
            if (_research != null) _research.ResearchCompleted += HandleResearchCompleted;
            if (_base != null) _base.BuildingCompleted += HandleBuildingCompleted;
            if (_evolution != null) _evolution.Evolved += HandleEvolved;
            if (_inventory != null)
            {
                _inventory.EquipmentCrafted += HandleEquipmentCrafted;
                _inventory.EquipmentLevelUpgraded += HandleEquipmentCrafted;
            }
        }

        /// <summary>Source of a derived objective (player level, Combat Power, server social counts). A negative value means
        /// "unknown right now" and counts as 0. Social objectives (50+) without a source are not shown at all, so no achievement
        /// can exist that cannot be completed in this build.</summary>
        public void SetDerivedSource(MissionObjective objective, Func<long> source)
        {
            if (source == null) _derived.Remove(objective);
            else _derived[objective] = source;
        }

        public bool IsObjectiveAvailable(MissionObjective objective) =>
            objective == MissionObjective.GiftsClaimed ? GiftClaimsTracked
            : objective >= MissionObjective.EventBattlesCompleted && objective <= MissionObjective.SurvivalWavesReached ? ModeObjectivesTracked
            : (int)objective < 50 || _derived.ContainsKey(objective);

        /// <summary>Friend gift claims are counted (Social gifts exist in this build). Off = gift-claim missions hidden.</summary>
        public bool GiftClaimsTracked { get; set; }

        /// <summary>Game-mode objectives (event battles, Boss Hunt, Daily Challenge, Survival waves) exist in this build. Off = hidden.</summary>
        public bool ModeObjectivesTracked { get; set; }

        public void Dispose()
        {
            DetachMetaSources();
        }

        private void DetachMetaSources()
        {
            if (_research != null) _research.ResearchCompleted -= HandleResearchCompleted;
            if (_base != null) _base.BuildingCompleted -= HandleBuildingCompleted;
            if (_evolution != null) _evolution.Evolved -= HandleEvolved;
            if (_inventory != null)
            {
                _inventory.EquipmentCrafted -= HandleEquipmentCrafted;
                _inventory.EquipmentLevelUpgraded -= HandleEquipmentCrafted;
            }

            _research = null;
            _base = null;
            _evolution = null;
            _inventory = null;
        }

        private void HandleResearchCompleted(AlienDefense.Meta.Research.ResearchNodeData node, int level) => RecordMetaAction(MissionObjective.ResearchLevels);
        private void HandleBuildingCompleted(AlienDefense.Base.BaseBuildingDefinition definition, int level) => RecordMetaAction(MissionObjective.BaseBuildingsCompleted);
        private void HandleEvolved(AlienDefense.Meta.Evolution.UfoEvolutionData evolution) => RecordMetaAction(MissionObjective.EquipmentUpgrades);
        private void HandleEquipmentCrafted(EquipmentDefinition definition) => RecordMetaAction(MissionObjective.EquipmentUpgrades);

        // ------------------------------------------------------------------ periods

        /// <summary>Rolls daily / weekly periods forward when due, back-fills lifetime counters once and records
        /// completions that happened elsewhere (a campaign level won). Cheap; every query calls it.</summary>
        public void EnsureCurrent()
        {
            if (!IsAvailable)
            {
                return;
            }

            DateTime now = EffectiveNow();
            MissionSchedule schedule = _catalog.Schedule;
            int daily = schedule.DailyPeriodAt(now);
            int weekly = schedule.WeeklyPeriodAt(now);
            bool rolled = false;

            _profile.BeginBatch();
            try
            {
                rolled |= _profile.TryAdvanceMissionDailyPeriod(daily, DailyPrefix);
                rolled |= _profile.TryAdvanceMissionWeeklyPeriod(weekly, WeeklyPrefix);
                _profile.TouchMissionClock(_clock.UtcNow.Ticks);

                if (!_profile.MissionLifetimeSeeded)
                {
                    SeedLifetimeCounters();
                    _profile.MarkMissionLifetimeSeeded();
                    DetectCompletions(false);
                }

                DetectCompletions(true);
            }
            finally
            {
                _profile.EndBatch();
            }

            if (rolled)
            {
                Changed?.Invoke();
            }

            RaiseCompleted();
        }

        public TimeSpan TimeUntilDailyReset()
        {
            if (!IsAvailable) return TimeSpan.Zero;
            DateTime now = EffectiveNow();
            TimeSpan left = _catalog.Schedule.DailyPeriodEndUtc(_catalog.Schedule.DailyPeriodAt(now)) - now;
            return left < TimeSpan.Zero ? TimeSpan.Zero : left;
        }

        public TimeSpan TimeUntilWeeklyReset()
        {
            if (!IsAvailable) return TimeSpan.Zero;
            DateTime now = EffectiveNow();
            TimeSpan left = _catalog.Schedule.WeeklyPeriodEndUtc(_catalog.Schedule.WeeklyPeriodAt(now)) - now;
            return left < TimeSpan.Zero ? TimeSpan.Zero : left;
        }

        /// <summary>The device clock, or the latest time already seen when the clock was turned back.</summary>
        private DateTime EffectiveNow()
        {
            DateTime now = _clock.UtcNow;
            if (now.Kind == DateTimeKind.Local) now = now.ToUniversalTime();
            long last = _profile != null ? _profile.MissionLastSeenUtcTicks : 0L;
            ClockRollbackDetected = last > 0 && now.Ticks < last - RollbackToleranceTicks;
            return now.Ticks < last ? new DateTime(last, DateTimeKind.Utc) : now;
        }

        private void SeedLifetimeCounters()
        {
            _profile.RaiseMissionCounter(MissionCounterScope.Lifetime, MissionObjective.ZombiesDefeated.ToString(), _profile.ZombiesKilled);
            _profile.RaiseMissionCounter(MissionCounterScope.Lifetime, MissionObjective.BossesDefeated.ToString(), _profile.BossesKilled);
            _profile.RaiseMissionCounter(MissionCounterScope.Lifetime, MissionObjective.ResearchLevels.ToString(), _profile.GetTotalResearchLevels());

            long wins = 0, perfect = 0;
            if (_levels != null)
            {
                for (int i = 0; i < _levels.Count; i++)
                {
                    LevelCatalogEntry entry = _levels.GetEntry(i);
                    if (entry == null || string.IsNullOrEmpty(entry.LevelId)) continue;
                    LevelProgressSnapshot p = _profile.GetLevelProgress(entry.LevelId);
                    wins += Mathf.Max(0, p.CompletionCount);
                    if (p.IsCompleted && p.BestRemainingHpPercent >= 100) perfect++;
                }
            }

            _profile.RaiseMissionCounter(MissionCounterScope.Lifetime, MissionObjective.LevelsWon.ToString(), wins);
            _profile.RaiseMissionCounter(MissionCounterScope.Lifetime, MissionObjective.PerfectClears.ToString(), perfect);

            long built = 0;
            List<BaseBuildingSnapshot> buildings = _profile.GetBaseBuildings();
            for (int i = 0; i < buildings.Count; i++)
            {
                if (buildings[i].Exists && buildings[i].Level > 0) built += buildings[i].Level;
            }

            _profile.RaiseMissionCounter(MissionCounterScope.Lifetime, MissionObjective.BaseBuildingsCompleted.ToString(), built);
        }

        // ------------------------------------------------------------------ progress input

        /// <summary>Commits a confirmed victory's counts. Idempotent per run id; a defeat (Victory false) commits
        /// nothing. Returns the missions this run completed (also raised through MissionsCompleted).</summary>
        public IReadOnlyList<MissionDefinition> ApplyVictory(in BattleMissionReport report)
        {
            if (!IsAvailable || !report.Victory || string.IsNullOrWhiteSpace(report.RunId) || string.IsNullOrWhiteSpace(report.LevelId))
            {
                return Array.Empty<MissionDefinition>();
            }

            EnsureCurrent();
            var completed = new List<MissionDefinition>();
            _profile.BeginBatch();
            try
            {
                if (!_profile.TryRegisterMissionRun(report.RunId))
                {
                    Debug.LogWarning("[MissionService] Run '" + report.RunId + "' was already counted; ignoring the repeat.");
                    return Array.Empty<MissionDefinition>();
                }

                Bump(MissionObjective.ZombiesDefeated, report.ZombiesDefeated);
                Bump(MissionObjective.BossesDefeated, report.BossesDefeated);
                Bump(MissionObjective.EnergyCollected, report.EnergyCollected);
                Bump(MissionObjective.TowersBuilt, report.TowersBuilt);
                Bump(MissionObjective.TowersUpgraded, report.TowersUpgraded);
                Bump(MissionObjective.LevelsWon, 1);
                if (report.IsPerfect)
                {
                    Bump(MissionObjective.PerfectClears, 1);
                }

                // parameterised objectives: each distinct (scope, key) once
                _bumped.Clear();
                for (int i = 0; i < _valid.Count; i++)
                {
                    MissionDefinition d = _valid[i];
                    bool levelMatches = string.IsNullOrEmpty(d.LevelId) || d.LevelId == report.LevelId;
                    bool counts;
                    switch (d.Objective)
                    {
                        case MissionObjective.HighHpWins:
                            counts = levelMatches && report.RemainingHpPercent >= d.Param;
                            break;
                        case MissionObjective.LevelBossDefeated:
                            counts = d.LevelId == report.LevelId && report.FinalBossDefeated;
                            break;
                        case MissionObjective.LevelTowerStrategy:
                            counts = d.LevelId == report.LevelId && report.TowersUpgraded >= d.Param;
                            break;
                        default:
                            counts = false;
                            break;
                    }

                    if (counts)
                    {
                        AddOnce(d.Scope, d.CounterKey, 1);
                    }
                }

                DetectCompletions(true);
                completed.AddRange(_newlyCompleted);
            }
            finally
            {
                _profile.EndBatch();
            }

            Changed?.Invoke();
            RaiseCompleted();
            return completed;
        }

        /// <summary>True once the Event Center told us the current event period (event missions are shown from then on).</summary>
        public bool HasEventPeriod => _profile != null && !string.IsNullOrEmpty(_profile.MissionEventPeriod);

        /// <summary>Phase 4: the server's event period (week key). A new period empties the event counters.</summary>
        public void SetEventPeriod(string period)
        {
            if (!IsAvailable || string.IsNullOrEmpty(period) || period.Length > 32) return;
            if (_profile.TryAdvanceMissionEventPeriod(period, EventPrefix)) Changed?.Invoke();
        }

        /// <summary>Phase 4: commits a settled mode battle. Idempotent per server session id ("mode:" + id in the processed-run
        /// list). Kills / bosses count like campaign battles; Endless Survival's normal end is a defeat, so a mode battle counts
        /// whenever it reached the result screen - except practice battles (no session).</summary>
        public IReadOnlyList<MissionDefinition> ApplyModeBattle(string sessionId, AlienDefense.LiveOps.GameModeKind kind, AlienDefense.LiveOps.ModeBattleReport report, bool victory)
        {
            if (!IsAvailable || report == null || string.IsNullOrWhiteSpace(sessionId))
            {
                return Array.Empty<MissionDefinition>();
            }

            EnsureCurrent();
            var completed = new List<MissionDefinition>();
            _profile.BeginBatch();
            try
            {
                if (!_profile.TryRegisterMissionRun("mode:" + sessionId))
                {
                    return Array.Empty<MissionDefinition>();
                }

                Bump(MissionObjective.ZombiesDefeated, Math.Max(0, report.Kills));
                Bump(MissionObjective.BossesDefeated, Math.Max(0, report.Bosses));
                Bump(MissionObjective.EventBattlesCompleted, 1);
                if (victory && kind == AlienDefense.LiveOps.GameModeKind.BossHunt) Bump(MissionObjective.BossHuntsWon, 1);
                if (victory && kind == AlienDefense.LiveOps.GameModeKind.DailyChallenge) Bump(MissionObjective.DailyChallengesWon, 1);
                if (kind == AlienDefense.LiveOps.GameModeKind.EndlessSurvival || kind == AlienDefense.LiveOps.GameModeKind.ZombieInvasion)
                {
                    string key = MissionObjective.SurvivalWavesReached.ToString();
                    long waves = Math.Max(0, report.WavesCleared);
                    _profile.RaiseMissionCounter(MissionCounterScope.Daily, key, waves);
                    _profile.RaiseMissionCounter(MissionCounterScope.Weekly, key, waves);
                    _profile.RaiseMissionCounter(MissionCounterScope.Lifetime, key, waves);
                    if (HasEventPeriod) _profile.RaiseMissionCounter(MissionCounterScope.Event, key, waves);
                }

                DetectCompletions(true);
                completed.AddRange(_newlyCompleted);
            }
            finally
            {
                _profile.EndBatch();
            }

            Changed?.Invoke();
            RaiseCompleted();
            return completed;
        }

        /// <summary>A meta action succeeded (research level, base building, equipment upgrade...).</summary>
        public void RecordMetaAction(MissionObjective objective, int amount = 1)
        {
            if (!IsAvailable || amount <= 0)
            {
                return;
            }

            EnsureCurrent();
            _profile.BeginBatch();
            try
            {
                Bump(objective, amount);
                DetectCompletions(true);
            }
            finally
            {
                _profile.EndBatch();
            }

            Changed?.Invoke();
            RaiseCompleted();
        }

        /// <summary>Adds to the objective's plain counter in every scope (daily, weekly, lifetime).</summary>
        private void Bump(MissionObjective objective, long amount)
        {
            if (amount <= 0)
            {
                return;
            }

            string key = objective.ToString();
            _profile.AddMissionCounter(MissionCounterScope.Daily, key, amount);
            _profile.AddMissionCounter(MissionCounterScope.Weekly, key, amount);
            _profile.AddMissionCounter(MissionCounterScope.Lifetime, key, amount);
            if (HasEventPeriod) _profile.AddMissionCounter(MissionCounterScope.Event, key, amount);
        }

        private void AddOnce(MissionCounterScope scope, string key, long amount)
        {
            string id = (int)scope + "|" + key;
            if (_bumped.Contains(id))
            {
                return;
            }

            _bumped.Add(id);
            _profile.AddMissionCounter(scope, key, amount);
        }

        /// <summary>Stamps every mission that is complete but was never stamped (the stamp is what makes "Mission
        /// Specialist" count each daily completion exactly once). Loops so the specialist can complete too.</summary>
        private void DetectCompletions(bool announce)
        {
            long now = _clock.UtcNow.Ticks;
            bool changed = true;
            int guard = 0;
            while (changed && guard++ < 4)
            {
                changed = false;
                for (int i = 0; i < _valid.Count; i++)
                {
                    MissionDefinition d = _valid[i];
                    if (IsLocked(d) || GetRawProgress(d) < d.Target)
                    {
                        continue;
                    }

                    string key = ClaimKeyOf(d);
                    if (!_profile.TryRecordMissionCompletion(key, now))
                    {
                        continue;
                    }

                    if (announce)
                    {
                        _newlyCompleted.Add(d);
                    }
                    else
                    {
                        _profile.MarkMissionCompletionAnnounced(key);
                    }

                    if (d.Category == MissionCategory.Daily && d.Objective != MissionObjective.DailyMissionsCompleted)
                    {
                        _profile.AddMissionCounter(MissionCounterScope.Daily, MissionObjective.DailyMissionsCompleted.ToString(), 1);
                        changed = true;
                    }
                }
            }
        }

        private void RaiseCompleted()
        {
            if (_newlyCompleted.Count == 0)
            {
                return;
            }

            var copy = _newlyCompleted.ToArray();
            _newlyCompleted.Clear();
            MissionsCompleted?.Invoke(copy);
        }

        // ------------------------------------------------------------------ queries

        public long GetRawProgress(MissionDefinition d)
        {
            if (d == null || _profile == null)
            {
                return 0;
            }

            switch (d.Objective)
            {
                case MissionObjective.LevelCleared:
                {
                    LevelProgressSnapshot p = _profile.GetLevelProgress(d.LevelId);
                    return p.IsCompleted && p.BestRemainingHpPercent >= d.Param ? 1 : 0;
                }
                case MissionObjective.CampaignLevelsCleared:
                    return _profile.GetCompletedLevelCount();
                case MissionObjective.PlayerLevelReached:
                case MissionObjective.CombatPowerReached:
                case MissionObjective.FriendsMade:
                case MissionObjective.GiftsSent:
                    return _derived.TryGetValue(d.Objective, out Func<long> source) ? Math.Max(0L, source()) : 0L;
                default:
                    return _profile.GetMissionCounter(d.Scope, d.CounterKey);
            }
        }

        public bool IsLocked(MissionDefinition d)
        {
            if (d == null || string.IsNullOrEmpty(d.UnlockLevelId) || _levels == null || _profile == null)
            {
                return false;
            }

            if (_levels.IndexOf(d.UnlockLevelId) < 0)
            {
                return false;
            }

            // the game's own unlock rule: first level, a completed level, or the level after a completed one
            _access ??= new AlienDefense.Progression.ProfileLevelAccessProvider(_profile, _levels);
            return !_access.IsUnlocked(d.UnlockLevelId);
        }

        public string ClaimKeyOf(MissionDefinition d)
        {
            switch (d.Category)
            {
                case MissionCategory.Daily:
                    return DailyPrefix + d.Id + "@" + CurrentDailyPeriod;
                case MissionCategory.Weekly:
                    return WeeklyPrefix + d.Id + "@" + CurrentWeeklyPeriod;
                case MissionCategory.Event:
                    return EventPrefix + d.Id + "@" + (_profile != null ? _profile.MissionEventPeriod : string.Empty);
                case MissionCategory.Campaign:
                    return CampaignPrefix + d.Id;
                default:
                    return AchievementPrefix + d.Id;
            }
        }

        public MissionStatus GetStatus(MissionDefinition d)
        {
            if (d == null || _profile == null)
            {
                return default;
            }

            string key = ClaimKeyOf(d);
            long raw = GetRawProgress(d);
            MissionState state;
            if (_profile.IsMissionKeyClaimed(key)) state = MissionState.Claimed;
            else if (IsLocked(d)) state = MissionState.Locked;
            else if (raw >= d.Target) state = MissionState.ReadyToClaim;
            else state = MissionState.InProgress;
            return new MissionStatus(d, raw, d.Target, state, key, _profile.GetMissionCompletionTicks(key));
        }

        /// <summary>Fills <paramref name="results"/> (cleared first) with the missions of one tab, in catalog order.
        /// Achievements show one entry per Group: the lowest tier not claimed yet (or the top tier once all are).</summary>
        public void GetMissions(MissionCategory category, List<MissionStatus> results)
        {
            if (results == null)
            {
                return;
            }

            results.Clear();
            if (!IsAvailable)
            {
                return;
            }

            EnsureCurrent();
            _groupsSeen.Clear();
            for (int i = 0; i < _valid.Count; i++)
            {
                MissionDefinition d = _valid[i];
                if (d.Category != category || !IsObjectiveAvailable(d.Objective) || (category == MissionCategory.Event && !HasEventPeriod))
                {
                    continue;
                }

                if (category == MissionCategory.Achievement && !string.IsNullOrEmpty(d.Group))
                {
                    if (_groupsSeen.Contains(d.Group))
                    {
                        continue;
                    }

                    _groupsSeen.Add(d.Group);
                    results.Add(GetStatus(CurrentTierOf(d.Group)));
                    continue;
                }

                results.Add(GetStatus(d));
            }
        }

        /// <summary>The tier of an achievement group the player works on now.</summary>
        public MissionDefinition CurrentTierOf(string group)
        {
            MissionDefinition current = null, last = null;
            for (int i = 0; i < _valid.Count; i++)
            {
                MissionDefinition d = _valid[i];
                if (d.Category != MissionCategory.Achievement || d.Group != group) continue;
                if (last == null || d.Tier > last.Tier || (d.Tier == last.Tier && d.Target > last.Target)) last = d;
                if (_profile.IsMissionKeyClaimed(ClaimKeyOf(d))) continue;
                if (current == null || d.Tier < current.Tier || (d.Tier == current.Tier && d.Target < current.Target)) current = d;
            }

            return current ?? last;
        }

        /// <summary>Tiers claimed / tiers total of an achievement group (badge row).</summary>
        public void GetGroupTierProgress(string group, out int claimed, out int total)
        {
            claimed = 0;
            total = 0;
            for (int i = 0; i < _valid.Count; i++)
            {
                MissionDefinition d = _valid[i];
                if (d.Category != MissionCategory.Achievement || d.Group != group) continue;
                total++;
                if (_profile.IsMissionKeyClaimed(ClaimKeyOf(d))) claimed++;
            }
        }

        /// <summary>Mission points earned this period (sum of claimed missions' points).</summary>
        public int GetPoints(MissionCategory category)
        {
            if (!IsAvailable || (category != MissionCategory.Daily && category != MissionCategory.Weekly))
            {
                return 0;
            }

            int points = 0;
            for (int i = 0; i < _valid.Count; i++)
            {
                MissionDefinition d = _valid[i];
                if (d.Category == category && d.MissionPoints > 0 && _profile.IsMissionKeyClaimed(ClaimKeyOf(d)))
                {
                    points += d.MissionPoints;
                }
            }

            return points;
        }

        public int GetMaxPoints(MissionCategory category)
        {
            int points = 0;
            for (int i = 0; i < _valid.Count; i++)
            {
                if (_valid[i].Category == category) points += Mathf.Max(0, _valid[i].MissionPoints);
            }

            return points;
        }

        public string MilestoneKeyOf(MissionMilestone m)
        {
            return m.Category == MissionCategory.Weekly
                ? WeeklyPrefix + "ms:" + m.Id + "@" + CurrentWeeklyPeriod
                : DailyPrefix + "ms:" + m.Id + "@" + CurrentDailyPeriod;
        }

        public void GetMilestones(MissionCategory category, List<MilestoneStatus> results)
        {
            if (results == null)
            {
                return;
            }

            results.Clear();
            if (!IsAvailable)
            {
                return;
            }

            int points = GetPoints(category);
            for (int i = 0; i < _catalog.Milestones.Count; i++)
            {
                MissionMilestone m = _catalog.Milestones[i];
                if (m == null || m.Category != category || string.IsNullOrEmpty(m.Id)) continue;
                string key = MilestoneKeyOf(m);
                MissionState state = _profile.IsMissionKeyClaimed(key) ? MissionState.Claimed
                    : points >= m.PointsRequired ? MissionState.ReadyToClaim : MissionState.InProgress;
                results.Add(new MilestoneStatus(m, points, state, key));
            }
        }

        /// <summary>Claimable missions + milestones (the red badge count).</summary>
        public int CountClaimable()
        {
            int count = 0;
            for (int c = 0; c <= (int)MissionCategory.Achievement; c++)
            {
                count += CountClaimable((MissionCategory)c);
            }

            return count;
        }

        public int CountClaimable(MissionCategory category)
        {
            if (!IsAvailable)
            {
                return 0;
            }

            EnsureCurrent();
            int count = 0;
            _groupsSeen.Clear();
            for (int i = 0; i < _valid.Count; i++)
            {
                MissionDefinition d = _valid[i];
                if (d.Category != category || !IsObjectiveAvailable(d.Objective)) continue;
                if (GetStatus(d).State == MissionState.ReadyToClaim) count++;
            }

            int points = GetPoints(category);
            for (int i = 0; i < _catalog.Milestones.Count; i++)
            {
                MissionMilestone m = _catalog.Milestones[i];
                if (m != null && m.Category == category && points >= m.PointsRequired && !_profile.IsMissionKeyClaimed(MilestoneKeyOf(m))) count++;
            }

            return count;
        }

        /// <summary>The daily mission for the home screen banner: one ready to claim first, else the one closest to
        /// done. False when there is no daily mission.</summary>
        public bool TryGetHomeHighlight(out MissionStatus status)
        {
            status = default;
            if (!IsAvailable)
            {
                return false;
            }

            var list = new List<MissionStatus>(12);
            GetMissions(MissionCategory.Daily, list);
            float best = -1f;
            for (int i = 0; i < list.Count; i++)
            {
                MissionStatus s = list[i];
                if (s.State == MissionState.ReadyToClaim)
                {
                    status = s;
                    return true;
                }

                if (s.State == MissionState.InProgress && s.Progress01 > best)
                {
                    best = s.Progress01;
                    status = s;
                }
            }

            return best >= 0f;
        }

        /// <summary>Completed missions the player was not told about yet (stamped while the menu was closed, e.g.
        /// during a level). Marks them announced.</summary>
        public void TakeUnannounced(List<MissionDefinition> results)
        {
            if (results == null || !IsAvailable)
            {
                return;
            }

            results.Clear();
            EnsureCurrent();
            for (int i = 0; i < _valid.Count; i++)
            {
                MissionDefinition d = _valid[i];
                string key = ClaimKeyOf(d);
                if (_profile.GetMissionCompletionTicks(key) > 0 && !_profile.IsMissionCompletionAnnounced(key))
                {
                    results.Add(d);
                    _profile.MarkMissionCompletionAnnounced(key);
                }
            }
        }

        /// <summary>The player has been shown this completion (toast) - it is not announced again.</summary>
        public void MarkAnnounced(MissionDefinition d)
        {
            if (_profile != null && d != null)
            {
                _profile.MarkMissionCompletionAnnounced(ClaimKeyOf(d));
            }
        }

        // ------------------------------------------------------------------ claiming

        /// <summary>Pays a completed mission once. Marks the claim key and pays in one profile batch (one save).</summary>
        public MissionClaimResult TryClaim(string missionId, List<GrantedObjectiveReward> granted)
        {
            granted?.Clear();
            if (!IsAvailable || _claimInProgress)
            {
                return MissionClaimResult.Unavailable;
            }

            EnsureCurrent();
            MissionDefinition d = FindValid(missionId);
            if (d == null)
            {
                return MissionClaimResult.NotFound;
            }

            MissionStatus status = GetStatus(d);
            if (status.State == MissionState.Claimed)
            {
                return MissionClaimResult.AlreadyClaimed;
            }

            if (status.State != MissionState.ReadyToClaim)
            {
                return MissionClaimResult.NotReady;
            }

            MissionClaimResult result = Pay(status.ClaimKey, d.Rewards, granted);
            if (result == MissionClaimResult.Success)
            {
                // claiming adds points: a milestone may have become ready
                Changed?.Invoke();
            }

            return result;
        }

        public MissionClaimResult TryClaimMilestone(string milestoneId, List<GrantedObjectiveReward> granted)
        {
            granted?.Clear();
            if (!IsAvailable || _claimInProgress)
            {
                return MissionClaimResult.Unavailable;
            }

            EnsureCurrent();
            MissionMilestone m = _catalog.FindMilestone(milestoneId);
            if (m == null)
            {
                return MissionClaimResult.NotFound;
            }

            string key = MilestoneKeyOf(m);
            if (_profile.IsMissionKeyClaimed(key))
            {
                return MissionClaimResult.AlreadyClaimed;
            }

            if (GetPoints(m.Category) < m.PointsRequired)
            {
                return MissionClaimResult.NotReady;
            }

            MissionClaimResult result = Pay(key, m.Rewards, granted);
            if (result == MissionClaimResult.Success)
            {
                Changed?.Invoke();
            }

            return result;
        }

        /// <summary>Phase 5: a mission / milestone reward was paid (claim key, e.g. "d:zombie_hunter@20410"). Season XP listens.</summary>
        public event Action<string> ClaimPaid;

        private MissionClaimResult Pay(string claimKey, IReadOnlyList<ObjectiveRewardEntry> rewards, List<GrantedObjectiveReward> granted)
        {
            if (!RewardBundleGranter.Validate(rewards, _items, out string error))
            {
                Debug.LogError("[MissionService] Not paid ('" + claimKey + "'): " + error);
                return MissionClaimResult.InvalidReward;
            }

            if (RewardBundleGranter.NeedsServerWallet(_profile, rewards))
            {
                Debug.LogWarning("[MissionService] '" + claimKey + "' kept claimable: its Gems need the server wallet.");
                return MissionClaimResult.InvalidReward; // nothing marked, nothing lost
            }

            _claimInProgress = true;
            _profile.BeginBatch();
            try
            {
                if (!_profile.TryMarkMissionKeyClaimed(claimKey))
                {
                    return MissionClaimResult.AlreadyClaimed;
                }

                RewardBundleGranter.Grant(_profile, rewards, granted);
                ClaimPaid?.Invoke(claimKey);
                return MissionClaimResult.Success;
            }
            finally
            {
                _profile.EndBatch(); // claim key + payout in one write
                _claimInProgress = false;
            }
        }

        private MissionDefinition FindValid(string id)
        {
            for (int i = 0; i < _valid.Count; i++)
            {
                if (_valid[i].Id == id) return _valid[i];
            }

            return null;
        }
    }
}
