using System;
using System.Collections.Generic;

namespace AlienDefense.Save
{
    /// <summary>Galactic Mail Center state. Like the rest of PlayerProfileService, the only place the save's mail record is
    /// read or changed; MailService decides WHEN, this class only stores. Rewards never go through here - a claim pays
    /// through the normal currency / item methods inside one batch with the reward-ledger entry.</summary>
    public sealed partial class PlayerProfileService
    {
        /// <summary>Upper bound of remembered mail states. Only finished ones (deleted, or claimed and read) are trimmed.</summary>
        public const int MaxMailRecords = 400;

        private MailSaveData MailData
        {
            get
            {
                _data.Mail ??= new MailSaveData();
                _data.Mail.Records ??= new List<MailRecipientSaveData>();
                return _data.Mail;
            }
        }

        public MailRecipientSaveData FindMailRecord(string mailId)
        {
            if (string.IsNullOrEmpty(mailId))
            {
                return null;
            }

            List<MailRecipientSaveData> records = MailData.Records;
            for (int i = 0; i < records.Count; i++)
            {
                if (records[i] != null && records[i].MailId == mailId)
                {
                    return records[i];
                }
            }

            return null;
        }

        /// <summary>The record of a mail, created (as delivered now) when missing. Does not save on its own.</summary>
        private MailRecipientSaveData GetOrCreateMailRecord(string mailId, DateTime utcNow)
        {
            MailRecipientSaveData record = FindMailRecord(mailId);
            if (record != null)
            {
                return record;
            }

            record = new MailRecipientSaveData { MailId = mailId, DeliveredUtcTicks = utcNow.Ticks };
            MailData.Records.Add(record);
            TrimMailRecords();
            return record;
        }

        public bool MarkMailRead(string mailId, DateTime utcNow)
        {
            if (string.IsNullOrWhiteSpace(mailId))
            {
                return false;
            }

            MailRecipientSaveData record = GetOrCreateMailRecord(mailId, utcNow);
            if (record.ReadUtcTicks > 0)
            {
                return false;
            }

            record.ReadUtcTicks = utcNow.Ticks;
            RequestDebouncedSave();
            return true;
        }

        /// <summary>Claim bookkeeping (state + ledger id). The caller pays the rewards inside the same batch.</summary>
        public void SetMailClaimState(string mailId, int claimState, string transactionId, DateTime utcNow)
        {
            if (string.IsNullOrWhiteSpace(mailId))
            {
                return;
            }

            MailRecipientSaveData record = GetOrCreateMailRecord(mailId, utcNow);
            record.ClaimState = claimState;
            if (!string.IsNullOrEmpty(transactionId))
            {
                record.ClaimTransactionId = transactionId;
            }

            if (claimState == 2)
            {
                record.ClaimedUtcTicks = utcNow.Ticks;
                if (record.ReadUtcTicks <= 0)
                {
                    record.ReadUtcTicks = utcNow.Ticks; // claiming implies reading
                }
            }

            RequestImmediateSave();
        }

        public bool MarkMailDeleted(string mailId, DateTime utcNow)
        {
            if (string.IsNullOrWhiteSpace(mailId))
            {
                return false;
            }

            MailRecipientSaveData record = GetOrCreateMailRecord(mailId, utcNow);
            if (record.DeletedUtcTicks > 0)
            {
                return false;
            }

            record.DeletedUtcTicks = utcNow.Ticks;
            RequestDebouncedSave();
            return true;
        }

        /// <summary>Keeps the list bounded: drops the oldest deleted records first, then the oldest claimed+read ones.
        /// Unread, unclaimed and pending records are never dropped. Deleted tombstones of mails that may still be
        /// re-delivered are what keeps them hidden, so only very old ones go.</summary>
        private void TrimMailRecords()
        {
            List<MailRecipientSaveData> records = MailData.Records;
            if (records.Count <= MaxMailRecords)
            {
                return;
            }

            records.Sort((a, b) => a.DeliveredUtcTicks.CompareTo(b.DeliveredUtcTicks));
            for (int i = 0; i < records.Count && records.Count > MaxMailRecords;)
            {
                MailRecipientSaveData r = records[i];
                bool finished = r.DeletedUtcTicks > 0 || (r.ClaimState == 2 && r.ReadUtcTicks > 0);
                if (finished)
                {
                    records.RemoveAt(i);
                }
                else
                {
                    i++;
                }
            }
        }
    }
}
