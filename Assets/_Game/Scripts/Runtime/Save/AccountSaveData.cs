using System;

namespace AlienDefense.Save
{
    /// <summary>How the commander's private display name was chosen (save v12).</summary>
    public enum CommanderNameSource
    {
        /// <summary>Legacy default ("UFO_Pilot_...") - never chosen by anyone.</summary>
        LegacyDefault = 0,

        /// <summary>Random sci-fi guest name generated once for this account.</summary>
        GuestRandom = 1,

        /// <summary>Display name of the linked / signed-in Google account.</summary>
        Google = 2,

        /// <summary>Typed by the player - always wins over the Google name.</summary>
        Custom = 3,

        /// <summary>Adopted from the Unity Player Name read online (previous behaviour).</summary>
        OnlineName = 4
    }

    /// <summary>The player's one-time answer to "Use this name publicly?" (per account).</summary>
    public enum PublicNameConsent
    {
        NotAsked = 0,
        UseGoogleName = 1,
        KeepCurrentName = 2,
        EditedName = 3
    }

    /// <summary>Save v12: who owns this save and where the commander name came from. The owner is the authenticated
    /// Unity Player ID of one UGS environment - never an e-mail, a Google id or a commander name. Empty owner = a
    /// legacy (v11) save or a fresh save created before the first sign-in; AccountSaveStore assigns it once.</summary>
    [Serializable]
    public sealed class AccountSaveData
    {
        public string OwnerPlayerId;
        public string OwnerEnvironment;
        public long OwnerAssignedUtcTicks;

        public int NameSource;
        public string GuestName;
        public string GoogleDisplayName;
        public long GoogleNameUpdatedUtcTicks;
        public int PublicNameConsent;

        /// <summary>Local cloud-progress bookkeeping (Development prototype): last server revision applied / uploaded.</summary>
        public int CloudRevision;
        public long CloudSyncedUtcTicks;
    }
}
