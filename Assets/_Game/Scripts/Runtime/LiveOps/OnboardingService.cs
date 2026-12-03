using System;
using System.Collections.Generic;
using AlienDefense.Save;

namespace AlienDefense.LiveOps
{
    public enum OnboardingContext
    {
        MainMenu = 0,
        Battle = 1
    }

    /// <summary>Which UI element a hint points at. The presenter of the context maps it to a RectTransform (or none).</summary>
    public enum OnboardingTarget
    {
        None = 0,
        PlayButton = 1,
        EnergyBar = 2,
        MissionsButton = 3,
        DefenseTab = 4,
        EventsButton = 5,
        FriendsButton = 6,
        Joystick = 7,
        BuildSpot = 8
    }

    /// <summary>One contextual hint about a mechanic that really exists. Order matters inside a context: the first step that
    /// is due and not done is shown, one at a time.</summary>
    public sealed class OnboardingStep
    {
        public string Id;
        public OnboardingContext Context;
        public OnboardingTarget Target;
        public string TitleKey;
        public string Title;
        public string BodyKey;
        public string Body;
        public bool Skippable = true;

        /// <summary>Players who already had progress when onboarding shipped never see it.</summary>
        public bool SkipForExistingPlayers = true;

        public Func<OnboardingFacts, bool> IsDue = _ => true;
    }

    /// <summary>What the steps need to know about the player (read from real systems by the presenter).</summary>
    public struct OnboardingFacts
    {
        public int LevelsCompleted;
        public int TowersBuiltThisBattle;
        public bool InFirstLevel;
        public bool MissionsAvailable;
        public bool EventsUnlocked;
        public bool FriendsAvailable;
    }

    /// <summary>Contextual onboarding. Progress is the save's existing one-time-tip list (TutorialProgressSaveData.SeenTips, ids
    /// "ob:*"), so it is account-scoped (account-bound save), survives restarts and needs no schema change. Migration: the first
    /// time this runs for a save, a save that already has campaign progress is marked "ob:legacy" and never sees the beginner
    /// steps (no forced tutorial for existing players). Every step can be dismissed; "skip tutorial" ends all skippable steps;
    /// Settings can replay it (clears only the "ob:" ids).</summary>
    public sealed class OnboardingService
    {
        public const string Prefix = "ob:";
        private const string VersionTip = "ob:v1";
        private const string LegacyTip = "ob:legacy";
        private const string SkippedTip = "ob:skipped";

        private readonly PlayerProfileService _profile;
        private readonly Func<bool> _enabled;
        private readonly List<OnboardingStep> _steps;

        public OnboardingService(PlayerProfileService profile, Func<bool> enabled = null, List<OnboardingStep> steps = null)
        {
            _profile = profile;
            _enabled = enabled ?? (() => true);
            _steps = steps ?? DefaultSteps();
            MigrateOnce();
        }

        public IReadOnlyList<OnboardingStep> Steps => _steps;
        public bool IsLegacyPlayer => _profile != null && _profile.HasSeenTip(LegacyTip);
        public bool IsSkipped => _profile != null && _profile.HasSeenTip(SkippedTip);

        /// <summary>Raised with (step id, event) for analytics: "shown" | "done" | "skipped".</summary>
        public event Action<string, string> StepEvent;

        private void MigrateOnce()
        {
            if (_profile == null || _profile.HasSeenTip(VersionTip)) return;
            bool existing = _profile.GetCompletedLevelCount() > 0 || _profile.IsTutorialCompleted;
            if (existing) _profile.MarkTipSeen(LegacyTip);
            _profile.MarkTipSeen(VersionTip);
        }

        public bool IsDone(OnboardingStep step)
        {
            if (_profile == null || step == null) return true;
            if (_profile.HasSeenTip(Prefix + step.Id)) return true;
            if (step.SkipForExistingPlayers && IsLegacyPlayer) return true;
            return step.Skippable && IsSkipped;
        }

        /// <summary>The next hint to show in this context, or null.</summary>
        public OnboardingStep Next(OnboardingContext context, in OnboardingFacts facts)
        {
            if (_profile == null || !_enabled()) return null;
            foreach (OnboardingStep s in _steps)
            {
                if (s.Context != context || IsDone(s)) continue;
                if (s.IsDue(facts)) return s;
            }

            return null;
        }

        public void NotifyShown(OnboardingStep step) => StepEvent?.Invoke(step.Id, "shown");

        public void Complete(OnboardingStep step)
        {
            if (step == null || _profile == null) return;
            _profile.MarkTipSeen(Prefix + step.Id);
            StepEvent?.Invoke(step.Id, "done");
        }

        public void SkipAll(OnboardingStep current)
        {
            if (_profile == null) return;
            _profile.MarkTipSeen(SkippedTip);
            StepEvent?.Invoke(current != null ? current.Id : "all", "skipped");
        }

        /// <summary>Settings > replay tutorial: every onboarding step shows again (the migration marker stays).</summary>
        public void Replay()
        {
            _profile?.RemoveSeenTips(id => id != null && id.StartsWith(Prefix, StringComparison.Ordinal) && id != VersionTip);
        }

        public static List<OnboardingStep> DefaultSteps() => new List<OnboardingStep>
        {
            new OnboardingStep
            {
                Id = "menu_start", Context = OnboardingContext.MainMenu, Target = OnboardingTarget.PlayButton, Skippable = false,
                TitleKey = "ob.menu_start.title", Title = "WELCOME, COMMANDER!",
                BodyKey = "ob.menu_start.body", Body = "Zombies are marching on Earth. Tap START to launch your first defense.",
                IsDue = f => f.LevelsCompleted == 0,
            },
            new OnboardingStep
            {
                Id = "battle_move", Context = OnboardingContext.Battle, Target = OnboardingTarget.Joystick,
                TitleKey = "ob.battle_move.title", Title = "FLY YOUR UFO",
                BodyKey = "ob.battle_move.body", Body = "Drag anywhere to fly. Your tractor beam pulls in energy cubes and zombies below you.",
                IsDue = f => f.InFirstLevel,
            },
            new OnboardingStep
            {
                Id = "battle_build", Context = OnboardingContext.Battle, Target = OnboardingTarget.BuildSpot,
                TitleKey = "ob.battle_build.title", Title = "BUILD A TOWER",
                BodyKey = "ob.battle_build.body", Body = "Hover over a glowing build spot and hold still to spend energy on a tower.",
                IsDue = f => f.InFirstLevel && f.TowersBuiltThisBattle == 0,
            },
            new OnboardingStep
            {
                Id = "battle_upgrade", Context = OnboardingContext.Battle, Target = OnboardingTarget.BuildSpot,
                TitleKey = "ob.battle_upgrade.title", Title = "UPGRADE TOWERS",
                BodyKey = "ob.battle_upgrade.body", Body = "Hover over one of your towers with enough energy to upgrade it.",
                IsDue = f => f.InFirstLevel && f.TowersBuiltThisBattle > 0,
            },
            new OnboardingStep
            {
                Id = "menu_energy", Context = OnboardingContext.MainMenu, Target = OnboardingTarget.EnergyBar,
                TitleKey = "ob.menu_energy.title", Title = "ENERGY",
                BodyKey = "ob.menu_energy.body", Body = "Every battle costs energy. It refills over time, even while the game is closed.",
                IsDue = f => f.LevelsCompleted >= 1,
            },
            new OnboardingStep
            {
                Id = "menu_upgrade", Context = OnboardingContext.MainMenu, Target = OnboardingTarget.DefenseTab,
                TitleKey = "ob.menu_upgrade.title", Title = "STRONGER TOWERS",
                BodyKey = "ob.menu_upgrade.body", Body = "Spend coins and cards in the Defense tab to make your towers stronger for every battle.",
                IsDue = f => f.LevelsCompleted >= 1,
            },
            new OnboardingStep
            {
                Id = "menu_missions", Context = OnboardingContext.MainMenu, Target = OnboardingTarget.MissionsButton,
                TitleKey = "ob.menu_missions.title", Title = "MISSIONS",
                BodyKey = "ob.menu_missions.body", Body = "Daily and weekly missions pay extra coins and gems. Claim them here.",
                IsDue = f => f.LevelsCompleted >= 1 && f.MissionsAvailable,
            },
            new OnboardingStep
            {
                Id = "menu_events", Context = OnboardingContext.MainMenu, Target = OnboardingTarget.EventsButton, SkipForExistingPlayers = false,
                TitleKey = "ob.menu_events.title", Title = "EVENTS UNLOCKED!",
                BodyKey = "ob.menu_events.body", Body = "Survival, Boss Hunts and daily challenges with their own rewards. Open the Event Center.",
                IsDue = f => f.EventsUnlocked,
            },
            new OnboardingStep
            {
                Id = "menu_friends", Context = OnboardingContext.MainMenu, Target = OnboardingTarget.FriendsButton, SkipForExistingPlayers = false,
                TitleKey = "ob.menu_friends.title", Title = "FRIENDS",
                BodyKey = "ob.menu_friends.body", Body = "Add friends with their Friend Code and send each other energy every day.",
                IsDue = f => f.FriendsAvailable && f.LevelsCompleted >= 2,
            },
        };
    }
}
