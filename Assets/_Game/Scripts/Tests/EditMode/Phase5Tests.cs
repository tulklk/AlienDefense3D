using AlienDefense.Core;
using AlienDefense.Data;
using AlienDefense.LiveOps;
using AlienDefense.Towers;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Phase 5 client tests (lightweight; no network): tickets of the clan / arena modules, the arena tower lineup filter, the
    /// Clan Boss + Arena modes on the shared engine, feature-flag defaults, wire parsing.</summary>
    public class Phase5Tests
    {
        private const string CatalogPath = "Assets/_Game/Data/LiveOps/GameModeCatalog.asset";
        private const string LevelsPath = "Assets/_Game/Data/Levels/LevelCatalog.asset";

        [Test]
        public void FeatureFlags_RankedPremiumShopOff_ProductionOff()
        {
            Assert.IsFalse(Phase5FeatureGates.RankedPvpEnabled);
            Assert.IsFalse(Phase5FeatureGates.PremiumPassEnabled);
            Assert.IsFalse(Phase5FeatureGates.ClanShopEnabled);
            Assert.IsFalse(Phase5FeatureGates.ClansEnabledFor(AlienDefense.Online.UgsEnvironment.Production));
            Assert.IsFalse(Phase5FeatureGates.ArenaEnabledFor(AlienDefense.Online.UgsEnvironment.Production));
            Assert.IsTrue(Phase5FeatureGates.ClansEnabledFor(AlienDefense.Online.UgsEnvironment.Development));
        }

        [Test]
        public void ArenaTicket_PinsMapLineupAndTarget_AndClampsCost()
        {
            var dto = new ModeTicketDto { sessionId = "a0123456789abcde", modeId = "arena_pvp", kind = 9, seed = 5, difficulty = "normal", energyCost = 99, map = "level_03", target = 7000, opponentKind = "ai" };
            for (int i = 0; i < 7; i++) dto.towers.Add(new ArenaTowerDto { id = "tower_" + i, lvl = 2 });
            BattleTicket t = BattleTicket.FromModeTicket(dto, BattleSource.Arena, "owner", "ARENA");
            Assert.AreEqual(BattleSource.Arena, t.Source);
            Assert.AreEqual(GameModeKind.Arena, t.Kind);
            Assert.AreEqual("level_03", t.MapLevelId);
            Assert.AreEqual(5, t.AllowedTowerIds.Count, "lineup capped at 5");
            Assert.AreEqual(30, t.EnergyCost);
            Assert.AreEqual(7000, t.TargetScore);
            Assert.IsFalse(t.Ranked);
            Assert.IsNull(BattleTicket.FromModeTicket(new ModeTicketDto(), BattleSource.Arena, "o", "x"));
        }

        [Test]
        public void ClanBossAndArenaModes_BuildOnTheSharedEngine_AndArenaUsesTheDefenderLineup()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<GameModeCatalog>(CatalogPath);
            var levels = AssetDatabase.LoadAssetAtPath<LevelCatalog>(LevelsPath);
            Assert.IsTrue(catalog.TryGet("clan_boss_overlord", out GameModeDefinition boss));
            Assert.AreEqual(GameModeKind.ClanBoss, boss.Kind);
            Assert.IsTrue(catalog.TryGet("arena_pvp", out GameModeDefinition arena));
            var bossTicket = BattleTicket.FromModeTicket(new ModeTicketDto { sessionId = "b0123456789abcde", modeId = "clan_boss_overlord", kind = 8, difficulty = "normal", timeLimitSec = 300 },
                BattleSource.ClanBoss, "o", "BOSS");
            GameModeRuntime r1 = GameModeRuntime.TryCreate(bossTicket, catalog, levels, out string e1);
            Assert.IsNotNull(r1, e1);
            levels.TryResolve(boss.MapLevelId, out LevelCatalogEntry bossMap);
            LevelDefinition v1 = r1.BuildLevel(bossMap.LevelDefinition);
            Assert.IsTrue(v1.BossEncounter != null && v1.BossEncounter.IsValid);
            r1.Dispose();

            var arenaDto = new ModeTicketDto { sessionId = "a0123456789abcde", modeId = "arena_pvp", kind = 9, difficulty = "normal", map = "level_03", targetWaves = 20 };
            arenaDto.towers.Add(new ArenaTowerDto { id = "tower_blaster", lvl = 3 });
            GameModeRuntime r2 = GameModeRuntime.TryCreate(BattleTicket.FromModeTicket(arenaDto, BattleSource.Arena, "o", "ARENA"), catalog, levels, out string e2);
            Assert.IsNotNull(r2, e2);
            var towers = AssetDatabase.LoadAssetAtPath<TowerCatalog>("Assets/_Game/Data/Towers/TowerCatalog.asset");
            var all = new TowerDefinition[towers.Count];
            for (int i = 0; i < all.Length; i++) all[i] = towers.GetTower(i);
            TowerDefinition[] filtered = r2.FilterTowers(all);
            Assert.AreEqual(1, filtered.Length);
            Assert.AreEqual("tower_blaster", filtered[0].Id);
            levels.TryResolve("level_03", out LevelCatalogEntry arenaMap);
            LevelDefinition v2 = r2.BuildLevel(arenaMap.LevelDefinition);
            Assert.AreEqual(20, v2.WaveCount);
            r2.Dispose();
        }

        [Test]
        public void ClanState_ParsesServerJson()
        {
            const string json = "{\"pending\":[],\"invitations\":[{\"clanId\":\"c0123456789abcde\",\"name\":\"Star Raiders\",\"tag\":\"STAR\",\"emblem\":\"em_ufo\",\"at\":1}],\"serverNow\":5,\"hasClan\":true," +
                "\"clan\":{\"clanId\":\"c0123456789abcde\",\"name\":\"Star Raiders\",\"tag\":\"STAR\",\"level\":2,\"xp\":600,\"nextLevelXp\":1500,\"members\":3,\"cap\":30,\"policy\":\"open\",\"minLevel\":1}," +
                "\"role\":\"leader\",\"members\":[{\"ref\":\"m0123456789a\",\"role\":\"leader\",\"name\":\"Trần Nova\",\"self\":true,\"weekXp\":25}],\"applications\":[],\"missions\":[{\"id\":\"cm_battles\",\"obj\":\"battles\",\"progress\":3,\"targets\":[30,80,150],\"claimed\":[false,false,false],\"eligible\":true}]," +
                "\"boss\":{\"max\":1450,\"hp\":850,\"progressPct\":41,\"claimed\":[\"shared:0\"],\"top\":[]},\"weekEndsAt\":9}";
            ClanStateDto s = JsonUtility.FromJson<ClanStateDto>(json);
            Assert.IsTrue(s.hasClan);
            Assert.AreEqual("Trần Nova", s.members[0].name);
            Assert.AreEqual("m0123456789a", s.members[0].@ref);
            Assert.AreEqual(3, s.missions[0].targets.Count);
            Assert.AreEqual(41, s.boss.progressPct);
            Assert.AreEqual("shared:0", s.boss.claimed[0]);
        }
    }
}
