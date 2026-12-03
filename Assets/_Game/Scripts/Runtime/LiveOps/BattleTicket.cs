using System;
using System.Collections.Generic;

namespace AlienDefense.LiveOps
{
    /// <summary>One server-issued mode battle, pinned when it starts: session id, event instance, mode + configuration version,
    /// difficulty, seed and modifiers. The level reads it once; later config changes never reach a running battle. The owner
    /// Player ID is kept so a result can never be settled into another account's save.</summary>
    public sealed class BattleTicket
    {
        public string SessionId { get; private set; }
        public string InstanceId { get; private set; }
        public string EventId { get; private set; }
        public int EventVersion { get; private set; }
        public string ModeId { get; private set; }
        public GameModeKind Kind { get; private set; }
        public int ConfigVersion { get; private set; }
        public ModeDifficulty Difficulty { get; private set; }
        public int Seed { get; private set; }
        public IReadOnlyList<ModifierDto> Modifiers { get; private set; }
        public int TimeLimitSeconds { get; private set; }
        public int TargetWaves { get; private set; }
        public int EnergyCost { get; private set; }
        public long StartedAtMs { get; private set; }
        public long ExpiresAtMs { get; private set; }
        public string OwnerPlayerId { get; private set; }
        public string EventTitle { get; private set; }
        public BattleSessionState State { get; set; } = BattleSessionState.Preparing;

        /// <summary>Phase 5: who settles this battle (galactic_events / galactic_clans / galactic_arena).</summary>
        public BattleSource Source { get; private set; } = BattleSource.Events;

        /// <summary>Arena: the defender's map (overrides the mode's map), tower lineup and score to beat. Empty otherwise.</summary>
        public string MapLevelId { get; private set; } = string.Empty;
        public IReadOnlyList<string> AllowedTowerIds { get; private set; } = Array.Empty<string>();
        public int TargetScore { get; private set; }
        public bool Ranked { get; private set; }
        public string OpponentKind { get; private set; } = string.Empty;

        /// <summary>Tickets of galactic_clans (Clan Boss) and galactic_arena (PvP). Same pinning rules as event tickets.</summary>
        public static BattleTicket FromModeTicket(ModeTicketDto dto, BattleSource source, string ownerPlayerId, string title)
        {
            if (dto == null || string.IsNullOrEmpty(dto.sessionId) || string.IsNullOrEmpty(dto.modeId)) return null;
            var towers = new List<string>();
            if (dto.towers != null) foreach (ArenaTowerDto t in dto.towers) if (t != null && !string.IsNullOrEmpty(t.id) && towers.Count < 5) towers.Add(t.id);
            return new BattleTicket
            {
                SessionId = dto.sessionId,
                InstanceId = string.Empty,
                EventId = source == BattleSource.Arena ? "arena" : "clan_boss",
                ModeId = dto.modeId,
                Kind = Enum.IsDefined(typeof(GameModeKind), dto.kind) ? (GameModeKind)dto.kind : GameModeKind.ClanBoss,
                Difficulty = ParseDifficulty(dto.difficulty),
                Seed = dto.seed,
                Modifiers = Array.Empty<ModifierDto>(),
                TimeLimitSeconds = Math.Max(0, dto.timeLimitSec),
                TargetWaves = Math.Max(0, dto.targetWaves),
                EnergyCost = Math.Max(0, Math.Min(30, dto.energyCost)),
                StartedAtMs = dto.startedAt,
                ExpiresAtMs = dto.expiresAt,
                OwnerPlayerId = ownerPlayerId,
                EventTitle = title ?? string.Empty,
                Source = source,
                MapLevelId = dto.map ?? string.Empty,
                AllowedTowerIds = towers,
                TargetScore = Math.Max(0, dto.target),
                Ranked = dto.ranked,
                OpponentKind = dto.opponentKind ?? string.Empty,
            };
        }

        public static ModeDifficulty ParseDifficulty(string value)
        {
            switch (value)
            {
                case "hard": return ModeDifficulty.Hard;
                case "nightmare": return ModeDifficulty.Nightmare;
                default: return ModeDifficulty.Normal;
            }
        }

        public static string DifficultyId(ModeDifficulty d) => d == ModeDifficulty.Hard ? "hard" : d == ModeDifficulty.Nightmare ? "nightmare" : "normal";

        public static BattleTicket FromDto(TicketDto dto, string ownerPlayerId, string eventTitle)
        {
            if (dto == null || string.IsNullOrEmpty(dto.sessionId) || string.IsNullOrEmpty(dto.modeId)) return null;
            return new BattleTicket
            {
                SessionId = dto.sessionId,
                InstanceId = dto.instanceId ?? string.Empty,
                EventId = dto.eventId ?? string.Empty,
                EventVersion = dto.eventVersion,
                ModeId = dto.modeId,
                Kind = Enum.IsDefined(typeof(GameModeKind), dto.kind) ? (GameModeKind)dto.kind : GameModeKind.EndlessSurvival,
                ConfigVersion = dto.configVersion,
                Difficulty = ParseDifficulty(dto.difficulty),
                Seed = dto.seed,
                Modifiers = (IReadOnlyList<ModifierDto>)dto.modifiers ?? Array.Empty<ModifierDto>(),
                TimeLimitSeconds = Math.Max(0, dto.timeLimitSec),
                TargetWaves = Math.Max(0, dto.targetWaves),
                EnergyCost = Math.Max(0, Math.Min(30, dto.energyCost)),
                StartedAtMs = dto.startedAt,
                ExpiresAtMs = dto.expiresAt,
                OwnerPlayerId = ownerPlayerId,
                EventTitle = eventTitle ?? string.Empty,
            };
        }

        /// <summary>Local practice ticket (Editor / tests only): no session, nothing is ever settled.</summary>
        public static BattleTicket Practice(string modeId, GameModeKind kind, ModeDifficulty difficulty, int seed) => new BattleTicket
        {
            SessionId = string.Empty,
            InstanceId = string.Empty,
            EventId = string.Empty,
            ModeId = modeId,
            Kind = kind,
            Difficulty = difficulty,
            Seed = seed,
            Modifiers = Array.Empty<ModifierDto>(),
            OwnerPlayerId = string.Empty,
            EventTitle = string.Empty,
        };

        public bool IsPractice => string.IsNullOrEmpty(SessionId);
    }

    /// <summary>App-lifetime hand-off of the next mode battle from the Event Center to the level scene (like LevelLaunchContext).
    /// Owned by ApplicationCompositionRoot; consumed once by LevelCompositionRoot. The campaign never sets it, so a campaign
    /// battle can never pick up a stale ticket (it is cleared when a campaign level is selected and when the account changes).</summary>
    public sealed class GameModeLaunchContext
    {
        private BattleTicket _pending;

        /// <summary>The last finished mode battle (session id + result) for the Event Center to show on return. Presentation only.</summary>
        public BattleResultDto LastResult { get; private set; }

        public bool HasPending => _pending != null;

        public void Set(BattleTicket ticket)
        {
            _pending = ticket;
            if (ticket != null) ticket.State = BattleSessionState.Loading;
        }

        public BattleTicket Consume()
        {
            BattleTicket t = _pending;
            _pending = null;
            return t;
        }

        public BattleTicket Peek() => _pending;

        public void Clear()
        {
            _pending = null;
        }

        public void SetLastResult(BattleResultDto result) => LastResult = result;

        public BattleResultDto TakeLastResult()
        {
            BattleResultDto r = LastResult;
            LastResult = null;
            return r;
        }
    }
}
