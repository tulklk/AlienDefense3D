using System;
using System.Collections.Generic;

namespace AlienDefense.Save
{
    /// <summary>Galactic Mail Center: this account's state of every mail (added 2026-11-30, additive - older saves read an
    /// empty list, no save-version bump). Mail CONTENT is not saved here: it comes from the catalog / LiveOps / server.
    /// Read, claim and deletion are independent; a deletion is a tombstone so a re-synced mail does not come back.</summary>
    [Serializable]
    public sealed class MailSaveData
    {
        public List<MailRecipientSaveData> Records = new List<MailRecipientSaveData>();
    }

    [Serializable]
    public sealed class MailRecipientSaveData
    {
        public string MailId;
        public long DeliveredUtcTicks;
        public long ReadUtcTicks;

        /// <summary>AlienDefense.Mail.MailClaimState as int (0 none, 1 pending, 2 claimed).</summary>
        public int ClaimState;

        public long ClaimedUtcTicks;

        /// <summary>The reward-ledger transaction of the claim (kept for recovery / audits).</summary>
        public string ClaimTransactionId;

        public long DeletedUtcTicks;
    }
}
