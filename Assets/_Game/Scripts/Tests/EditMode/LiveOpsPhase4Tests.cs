using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using AlienDefense.Core;
using AlienDefense.Data;
using AlienDefense.Economy;
using AlienDefense.LiveOps;
using AlienDefense.Missions;
using AlienDefense.Save;
using AlienDefense.Waves;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Phase 4 (events / game modes / LiveOps) unit tests. Lightweight: no scene, no network, no device.</summary>
    public class LiveOpsPhase4Tests
    {
        private const string CatalogPath = "Assets/_Game/Data/LiveOps/GameModeCatalog.asset";
        private const string LevelsPath = "Assets/_Game/Data/Levels/LevelCatalog.asset";
        private const string ScriptPath = "Assets/_Game/UGS/CloudCode/galactic_events.js";
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "ad_phase4_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        [TearDown]
        public void TearDown()
        {
            try { Directory.Delete(_dir, true); } catch (IOException) { }
        }

        private PlayerProfileService Profile(string owner = "player-A", int levelsCompleted = 0)
        {
            var data = new PlayerProfileSaveData { SaveVersion = SaveConstants.CurrentSaveVersion, ProfileId = Guid.NewGuid().ToString("N") };
            SaveValidator.ValidateAndRepair(data);
            data.Account.OwnerPlayerId = owner;
            var profile = new PlayerProfileService(new SaveService(new SaveFileRepository(Path.Combine(_dir, owner))), data);
            for (int i = 0; i < levelsCompleted; i++) profile.SetLevelCompleted(new LevelCompletedResult("level_0" + (i + 1), 3, 100, 100));
            return profile;
        }

        [Test]
        public void ApprovedModifiers_ClampKnownIgnoreUnknown()
        {
            Assert.IsTrue(ApprovedModifiers.TryClamp(ApprovedModifiers.EnemyHealth, 900, out int v));
            Assert.AreEqual(250, v);
            Assert.IsTrue(ApprovedModifiers.TryClamp(ApprovedModifiers.MaxTowers, 0, out v));
            Assert.AreEqual(2, v);
            Assert.IsFalse(ApprovedModifiers.TryClamp("god_mode", 1, out _));
        }

        [Test]
        public void ModeRules_ApplyServerModifiersOnTopOfTheMode()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<GameModeCatalog>(CatalogPath);
            Assert.IsTrue(catalog.TryGet("daily_challenge_b", out GameModeDefinition mode));
            var dto = new TicketDto { sessionId = "s0123456789abcdef", modeId = "daily_challenge_b", kind = 4, difficulty = "normal", seed = 7, energyCost = 99 };
            dto.modifiers.Add(new ModifierDto { id = "enemy_hp", value = 150 });
            dto.modifiers.Add(new ModifierDto { id = "max_towers", value = 4 });
            dto.modifiers.Add(new ModifierDto { id = "unknown", value = 5 });
            BattleTicket ticket = BattleTicket.FromDto(dto, "player-A", "DAILY");
            Assert.AreEqual(30, ticket.EnergyCost, "energy cost clamped to 30");
            ModeRules rules = ModeRules.Resolve(mode, ticket);
            Assert.AreEqual(mode.HealthMultiplier * 1.5f, rules.HealthMultiplier, 0.001f);
            Assert.AreEqual(4, rules.MaxTowers, "the stricter of mode (6) and modifier (4)");
            Assert.AreEqual(2, rules.Modifiers.Count, "unknown modifier dropped");
        }

        [Test]
        public void EndlessWaves_AreDeterministicAndBounded()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<GameModeCatalog>(CatalogPath);
            Assert.IsTrue(catalog.TryGet("endless_survival", out GameModeDefinition mode));
            WaveDefinition[] a = EndlessWaveGenerator.Generate(mode.Waves, 42, 40);
            WaveDefinition[] b = EndlessWaveGenerator.Generate(mode.Waves, 42, 40);
            try
            {
                Assert.AreEqual(40, a.Length);
                for (int i = 0; i < a.Length; i++)
                {
                    Assert.AreEqual(a[i].TotalPlannedEnemyCount(), b[i].TotalPlannedEnemyCount(), "wave " + i);
                    Assert.LessOrEqual(a[i].TotalPlannedEnemyCount(), mode.Waves.MaxCountPerWave + mode.Waves.MaxElitesPerWave + 1);
                }

                float step = mode.Waves.BoundedHealthStep(40);
                Assert.LessOrEqual(1f + 39 * step, mode.Waves.MaxHealthMultiplier + 0.001f);
            }
            finally
            {
                EndlessWaveGenerator.DestroyRuntime(a);
                EndlessWaveGenerator.DestroyRuntime(b);
            }
        }

        [Test]
        public void EveryCatalogMode_BuildsAPlayableLevelVariant_AndLeavesTheMapUntouched()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<GameModeCatalog>(CatalogPath);
            var levels = AssetDatabase.LoadAssetAtPath<LevelCatalog>(LevelsPath);
            Assert.AreEqual(0, catalog.Validate(id => levels.TryResolve(id, out _)).Count);
            foreach (GameModeDefinition mode in catalog.Modes)
            {
                Assert.IsTrue(levels.TryResolve(mode.MapLevelId, out LevelCatalogEntry map), mode.ModeId);
                int mapWaves = map.LevelDefinition.WaveCount;
                var ticket = BattleTicket.Practice(mode.ModeId, mode.Kind, ModeDifficulty.Normal, 3);
                GameModeRuntime runtime = GameModeRuntime.TryCreate(ticket, catalog, levels, out string error);
                Assert.IsNotNull(runtime, mode.ModeId + ": " + error);
                try
                {
                    LevelDefinition variant = runtime.BuildLevel(map.LevelDefinition);
                    Assert.AreNotSame(map.LevelDefinition, variant);
                    Assert.IsTrue(variant.WaveCount > 0 || variant.HasContinuousInvasion, mode.ModeId + " has no waves");
                    for (int i = 0; i < variant.WaveCount; i++) Assert.Greater(variant.GetWave(i).TotalPlannedEnemyCount(), 0, mode.ModeId + " wave " + i);
                    if (mode.Kind == GameModeKind.BossHunt) Assert.IsTrue(variant.BossEncounter != null && variant.BossEncounter.IsValid, mode.ModeId + " boss");
                    Assert.AreEqual(0, variant.VictoryRewards.Count, "mode battles never pay campaign rewards");
                    Assert.AreEqual(mapWaves, map.LevelDefinition.WaveCount, "map asset untouched");
                }
                finally
                {
                    runtime.Dispose();
                }
            }
        }

        [Test]
        public void UnknownMode_IsRefused()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<GameModeCatalog>(CatalogPath);
            var levels = AssetDatabase.LoadAssetAtPath<LevelCatalog>(LevelsPath);
            Assert.IsNull(GameModeRuntime.TryCreate(BattleTicket.Practice("nope", GameModeKind.GoldRush, ModeDifficulty.Normal, 1), catalog, levels, out string error));
            StringAssert.Contains("not in this build", error);
            Assert.IsNull(GameModeRuntime.TryCreate(BattleTicket.Practice("gold_rush", GameModeKind.GoldRush, ModeDifficulty.Nightmare, 1), catalog, levels, out _));
        }

        [Test]
        public void ClientModes_AndModifierRanges_MatchTheServerScript()
        {
            string js = File.ReadAllText(ScriptPath);
            var catalog = AssetDatabase.LoadAssetAtPath<GameModeCatalog>(CatalogPath);
            foreach (GameModeDefinition m in catalog.Modes)
            {
                if (m.Kind == GameModeKind.ClanBoss || m.Kind == GameModeKind.Arena) continue; // served by galactic_clans / galactic_arena
                Assert.IsTrue(Regex.IsMatch(js, "\\n    " + m.ModeId + ": \\{ kind: " + (int)m.Kind + ","), "server CONFIG.modes misses " + m.ModeId + " (kind " + (int)m.Kind + ")");
            }

            foreach (string id in ApprovedModifiers.All)
            {
                Match match = Regex.Match(js, id + ": \\[(\\d+), (\\d+)\\]");
                Assert.IsTrue(match.Success, "server misses modifier " + id);
                Assert.IsTrue(ApprovedModifiers.TryClamp(id, int.MinValue, out int lo));
                Assert.IsTrue(ApprovedModifiers.TryClamp(id, int.MaxValue, out int hi));
                Assert.AreEqual(int.Parse(match.Groups[1].Value), lo, id + " min");
                Assert.AreEqual(int.Parse(match.Groups[2].Value), hi, id + " max");
            }
        }

        private sealed class MemoryStore : ILiveOpsConfigStore
        {
            public readonly Dictionary<string, string> Items = new Dictionary<string, string>();
            public string Read(string key) => Items.TryGetValue(key, out string v) ? v : null;
            public void Write(string key, string json) => Items[key] = json;
        }

        [Test]
        public void LiveOpsConfig_ValidatesKeepsLastKnownGoodAndFreezesDuringBattles()
        {
            var store = new MemoryStore();
            var service = new LiveOpsConfigService("test", store);
            Assert.AreEqual(LiveOpsConfigSource.Defaults, service.Source);
            Assert.IsFalse(service.Current.flags.events, "safe default: events off");
            LiveOpsConfigDto good = LiveOpsConfigService.Defaults();
            good.version = 3;
            good.flags.events = true;
            Assert.AreEqual(0, service.Offer(good).Count);
            Assert.IsTrue(service.Current.flags.events);
            LiveOpsConfigDto bad = LiveOpsConfigService.Defaults();
            bad.schema = 99;
            Assert.Greater(service.Offer(bad).Count, 0);
            Assert.AreEqual(3, service.Current.version, "a refused config never replaces the current one");

            var reloaded = new LiveOpsConfigService("test", store);
            Assert.AreEqual(LiveOpsConfigSource.LastKnownGood, reloaded.Source);
            Assert.AreEqual(3, reloaded.Current.version);

            reloaded.Freeze();
            LiveOpsConfigDto next = LiveOpsConfigService.Defaults();
            next.version = 4;
            reloaded.Offer(next);
            Assert.AreEqual(3, reloaded.Current.version, "frozen during a battle");
            reloaded.Unfreeze();
            Assert.AreEqual(4, reloaded.Current.version);
            Assert.IsTrue(LiveOpsConfigService.CompareVersions("1.2.0", "1.10") < 0);
            Assert.AreEqual(0, LiveOpsConfigService.CompareVersions("garbage", "9.9.9"), "unknown version never locks players out");
        }

        [Test]
        public void Onboarding_LegacyPlayersSkipBeginnerSteps_NewPlayersSeeThem()
        {
            var fresh = new OnboardingService(Profile("new-player"));
            Assert.IsNotNull(fresh.Next(OnboardingContext.MainMenu, new OnboardingFacts { LevelsCompleted = 0 }));
            Assert.AreEqual("menu_start", fresh.Next(OnboardingContext.MainMenu, new OnboardingFacts()).Id);

            var legacy = new OnboardingService(Profile("old-player", 2));
            Assert.IsTrue(legacy.IsLegacyPlayer);
            Assert.IsNull(legacy.Next(OnboardingContext.Battle, new OnboardingFacts { InFirstLevel = true }), "no forced battle tutorial for existing players");
            OnboardingStep events = legacy.Next(OnboardingContext.MainMenu, new OnboardingFacts { LevelsCompleted = 2, EventsUnlocked = true });
            Assert.AreEqual("menu_events", events.Id, "new features are still introduced");
            legacy.Complete(events);
            Assert.IsNull(legacy.Next(OnboardingContext.MainMenu, new OnboardingFacts { LevelsCompleted = 2, EventsUnlocked = true }));
            legacy.Replay();
            Assert.IsNotNull(legacy.Next(OnboardingContext.Battle, new OnboardingFacts { InFirstLevel = true }), "replay shows everything again");
        }

        [Test]
        public void Onboarding_SkipAllEndsSkippableSteps()
        {
            var service = new OnboardingService(Profile("skipper"));
            service.SkipAll(null);
            OnboardingStep next = service.Next(OnboardingContext.MainMenu, new OnboardingFacts { LevelsCompleted = 0 });
            Assert.AreEqual("menu_start", next.Id, "the one essential step stays");
            Assert.IsNull(service.Next(OnboardingContext.Battle, new OnboardingFacts { InFirstLevel = true }));
        }

        [Test]
        public void Analytics_NothingWithoutConsent_AndSanitizes()
        {
            var sink = new RingBufferAnalyticsSink(16);
            var analytics = new AnalyticsService(() => true);
            analytics.AddSink(sink);
            bool consented = analytics.Consent == AnalyticsConsentState.Granted;
            if (!consented) analytics.Track(AnalyticsSchema.EventEntered, ("event", "x"));
            Assert.AreEqual(0, consented ? 0 : sink.Count);
            Assert.IsNull(AnalyticsService.Clean("someone@example.com"));
            Assert.IsNull(AnalyticsService.Clean("eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9abcdef"));
            Assert.AreEqual("level_01", AnalyticsService.Clean("level_01"));
            Assert.IsFalse(AnalyticsSchema.Allows(AnalyticsSchema.EventEntered, "email"));
            StringAssert.DoesNotContain("someone@example.com", DiagnosticsService.Sanitize("login failed for someone@example.com token eyJabcdefghijklmnop.qrstuvwxyz"));
        }

        [Test]
        public void EventRewardSink_AppliesOnceAndOnlyForTheOwner()
        {
            PlayerProfileService profile = Profile("owner-1");
            var sink = new ProfileEventRewardSink(profile);
            int coins = profile.MetaCurrency;
            var grant = new GrantDto { tx = "ev_0123456789abcdef", coins = 300, gems = 5, xp = 100 };
            Assert.AreEqual(EventGrantApply.NotOwner, sink.ApplyOnce("someone-else", grant));
            Assert.AreEqual(EventGrantApply.Applied, sink.ApplyOnce("owner-1", grant));
            Assert.AreEqual(EventGrantApply.AlreadyApplied, sink.ApplyOnce("owner-1", grant));
            Assert.AreEqual(coins + 300, profile.MetaCurrency);
        }

        [Test]
        public void EventMissions_CountAModeBattleOncePerSession_AndResetWithTheEventPeriod()
        {
            PlayerProfileService profile = Profile("missions-1");
            var catalog = AssetDatabase.LoadAssetAtPath<MissionCatalog>("Assets/_Game/Data/Meta/Missions/MissionCatalog.asset");
            var missions = new MissionService(profile, catalog) { ModeObjectivesTracked = true };
            missions.SetEventPeriod("w2969");
            var report = new ModeBattleReport { Outcome = "defeat", WavesCleared = 12, Kills = 300 };
            missions.ApplyModeBattle("s0000000000000001", GameModeKind.EndlessSurvival, report, false);
            missions.ApplyModeBattle("s0000000000000001", GameModeKind.EndlessSurvival, report, false);
            string battles = MissionObjective.EventBattlesCompleted.ToString();
            Assert.AreEqual(1, profile.GetMissionCounter(MissionCounterScope.Lifetime, battles));
            Assert.AreEqual(1, profile.GetMissionCounter(MissionCounterScope.Event, battles));
            Assert.AreEqual(12, profile.GetMissionCounter(MissionCounterScope.Lifetime, MissionObjective.SurvivalWavesReached.ToString()));
            missions.ApplyModeBattle("s0000000000000002", GameModeKind.EndlessSurvival, new ModeBattleReport { WavesCleared = 5 }, false);
            Assert.AreEqual(12, profile.GetMissionCounter(MissionCounterScope.Lifetime, MissionObjective.SurvivalWavesReached.ToString()), "a best, not a sum");
            missions.SetEventPeriod("w2970");
            Assert.AreEqual(0, profile.GetMissionCounter(MissionCounterScope.Event, battles), "new event period starts over");
            Assert.AreEqual(2, profile.GetMissionCounter(MissionCounterScope.Lifetime, battles));
        }

        [Test]
        public void PlayEnergy_TrySpendIsBoundedAndAllOrNothing()
        {
            PlayerProfileService profile = Profile("energy-1");
            var energy = new PlayEnergyService(profile, 60, 5, 8f);
            DateTime now = new DateTime(2026, 11, 26, 12, 0, 0, DateTimeKind.Utc);
            Assert.IsTrue(energy.TrySpend(8, now));
            Assert.AreEqual(52, energy.GetCurrent(now));
            Assert.IsTrue(energy.TrySpend(500, now), "clamped to 30");
            Assert.AreEqual(22, energy.GetCurrent(now));
            Assert.IsFalse(energy.TrySpend(30, now));
            Assert.AreEqual(22, energy.GetCurrent(now), "nothing spent on failure");
        }

        [Test]
        public void ServerClock_UsesTheServerOffsetAndIgnoresImplausibleTimes()
        {
            DateTime device = new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var clock = new ServerClock(() => device);
            Assert.AreEqual(device, clock.UtcNow);
            long server = (long)(new DateTime(2026, 11, 26, 12, 0, 0, DateTimeKind.Utc) - DateTime.UnixEpoch).TotalMilliseconds;
            clock.Observe(server);
            Assert.IsTrue(clock.IsSynced);
            Assert.AreEqual(new DateTime(2026, 11, 26, 12, 0, 0, DateTimeKind.Utc), clock.UtcNow);
            clock.Observe(5);
            Assert.AreEqual(new DateTime(2026, 11, 26, 12, 0, 0, DateTimeKind.Utc), clock.UtcNow, "implausible server time ignored");
        }

        [Test]
        public void ScoreEstimate_MatchesTheServerFormula()
        {
            var r = new ModeBattleReport { WavesCleared = 5, Kills = 80 };
            Assert.AreEqual(5800, GameModeRuntime.EstimateScore(GameModeKind.EndlessSurvival, r, false, 0f));
            var boss = new ModeBattleReport { BossHpPercent = 0 };
            Assert.AreEqual(10000 + 110 * 10, GameModeRuntime.EstimateScore(GameModeKind.BossHunt, boss, true, 110f));
            Assert.AreEqual(10_000_000, GameModeRuntime.EstimateScore(GameModeKind.EndlessSurvival, new ModeBattleReport { WavesCleared = 100, Kills = int.MaxValue / 20 }, true, 0f));
        }

        [Test]
        public void EconomySimulator_IsDeterministicAndRespectsEnergy()
        {
            var model = new EconomyModel { EnergyMax = 60, CampaignEnergyCost = 5, EnergyRegenMinutes = 8f };
            model.Levels.Add(new[] { 100, 50, 200, 100, 0, 5 });
            model.TowerUpgradeCoinCosts.Add(200);
            EconomyArchetype a = EconomySimulator.DefaultArchetypes()[2];
            List<EconomyDay> x = EconomySimulator.Run(model, a, 30);
            List<EconomyDay> y = EconomySimulator.Run(model, a, 30);
            for (int i = 0; i < x.Count; i++)
            {
                Assert.AreEqual(x[i].Coins, y[i].Coins);
                Assert.LessOrEqual(x[i].EnergySpent, model.EnergyMax * a.SessionsPerDay + 20);
            }
        }
    }
}
