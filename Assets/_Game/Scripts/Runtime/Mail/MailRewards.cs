using System.Collections.Generic;
using AlienDefense.Meta;
using AlienDefense.Save;
using UnityEngine;

namespace AlienDefense.Mail
{
    /// <summary>Checks attachments against the real economy before anything is shown as claimable or paid: known type,
    /// positive amount under the catalog clamp, and - for items - an id that exists in MetaItemCatalog.</summary>
    public sealed class MailAttachmentValidator
    {
        private readonly MetaItemCatalog _items;
        private readonly int _maxAmount;

        public MailAttachmentValidator(MetaItemCatalog items, int maxAmount)
        {
            _items = items;
            _maxAmount = Mathf.Max(1, maxAmount);
        }

        /// <summary>Null when every attachment is valid, else the first problem (for the admin tool and logs).</summary>
        public string Validate(IReadOnlyList<MailAttachment> attachments)
        {
            if (attachments == null)
            {
                return null;
            }

            var seen = new HashSet<string>();
            foreach (MailAttachment a in attachments)
            {
                if (a.Amount <= 0) return "amount must be positive (" + a.Key + ")";
                if (a.Amount > _maxAmount) return "amount above the safety clamp " + _maxAmount + " (" + a.Key + ")";
                switch (a.Type)
                {
                    case MailAttachmentType.Coins:
                    case MailAttachmentType.Gems:
                    case MailAttachmentType.PlayerXp:
                    case MailAttachmentType.PlayEnergy:
                        break;
                    case MailAttachmentType.Item:
                        if (string.IsNullOrWhiteSpace(a.ItemId)) return "item attachment without an item id";
                        if (_items == null || !_items.TryGet(a.ItemId, out _)) return "unknown item id '" + a.ItemId + "'";
                        break;
                    default:
                        return "unsupported attachment type " + (int)a.Type;
                }

                if (!seen.Add(a.Key)) return "duplicate attachment " + a.Key;
            }

            return null;
        }
    }

    /// <summary>Where mail rewards land.</summary>
    public interface IMailRewardSink
    {
        /// <summary>Pays the attachments once per transaction id. False = already paid under that id (nothing paid now).
        /// Called inside the profile batch that also records the claim, so ledger + rewards + claim state save together.</summary>
        bool TryApply(string transactionId, IReadOnlyList<MailAttachment> attachments);

        /// <summary>True when every attachment fits right now (Play Energy under its cap). Checked before a claim.</summary>
        bool Fits(IReadOnlyList<MailAttachment> attachments);
    }

    /// <summary>The real economy: the save's reward ledger (shared with level rewards, events, season rewards, gifts - so a
    /// source that pays under the same transaction id can never pay twice), then the normal currency / item methods.</summary>
    public sealed class ProfileMailRewardSink : IMailRewardSink
    {
        private readonly PlayerProfileService _profile;
        private readonly AlienDefense.Economy.PlayEnergyService _energy;

        public ProfileMailRewardSink(PlayerProfileService profile, AlienDefense.Economy.PlayEnergyService energy = null)
        {
            _profile = profile;
            _energy = energy;
        }

        public bool Fits(IReadOnlyList<MailAttachment> attachments)
        {
            foreach (MailAttachment a in attachments)
            {
                if (a.Type != MailAttachmentType.PlayEnergy) continue;
                if (_energy == null || _energy.GetGiftCapacity(System.DateTime.UtcNow) < a.Amount) return false;
            }

            return true;
        }

        public bool TryApply(string transactionId, IReadOnlyList<MailAttachment> attachments)
        {
            if (_profile == null || !_profile.TryRegisterRewardTransaction(transactionId))
            {
                return false;
            }

            foreach (MailAttachment a in attachments)
            {
                switch (a.Type)
                {
                    case MailAttachmentType.Coins:
                        _profile.AddMetaCurrency(a.Amount);
                        break;
                    case MailAttachmentType.Gems:
                        _profile.AddGems(a.Amount);
                        break;
                    case MailAttachmentType.PlayerXp:
                        _profile.AddPlayerExperience(a.Amount);
                        break;
                    case MailAttachmentType.Item:
                        _profile.AddItem(a.ItemId, a.Amount);
                        break;
                    case MailAttachmentType.PlayEnergy:
                        _energy?.AddGiftEnergy(a.Amount, System.DateTime.UtcNow); // Fits() was checked first
                        break;
                }
            }

            return true;
        }
    }

    /// <summary>Development samples only: remembers what it "paid" in memory and never touches the save or any economy.</summary>
    public sealed class MockMailRewardSink : IMailRewardSink
    {
        private readonly HashSet<string> _paid = new HashSet<string>();
        public readonly List<MailAttachment> Paid = new List<MailAttachment>();

        public bool Fits(IReadOnlyList<MailAttachment> attachments) => true;

        public bool TryApply(string transactionId, IReadOnlyList<MailAttachment> attachments)
        {
            if (string.IsNullOrEmpty(transactionId) || !_paid.Add(transactionId))
            {
                return false;
            }

            Paid.AddRange(attachments);
            return true;
        }
    }
}
