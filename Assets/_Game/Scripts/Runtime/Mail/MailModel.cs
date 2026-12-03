using System;
using System.Collections.Generic;

namespace AlienDefense.Mail
{
    /// <summary>What a mail is about. Drives the card icon, frame colour and detail banner. Serialized by number - append only.</summary>
    public enum MailCategory
    {
        System = 0,
        Welcome = 1,
        DeveloperUpdate = 2,
        PatchNotes = 3,
        Maintenance = 4,
        EventRewards = 5,
        DailyLogin = 6,
        Compensation = 7,
        CampaignRewards = 8,
        RankingRewards = 9,
        SeasonRewards = 10,
        ClanRewards = 11,
        SocialGift = 12,
        /// <summary>Future integration only (no IAP / store SDK in the project).</summary>
        Receipt = 13,

        /// <summary>A gift from Galactic Command (support / admin).</summary>
        SystemGift = 14,
    }

    /// <summary>Kinds of attachment the existing economy can pay. Item = any MetaItemCatalog id (cards, materials, keys...).
    /// Serialized by number - append only.</summary>
    public enum MailAttachmentType
    {
        Coins = 0,
        Gems = 1,
        PlayerXp = 2,
        Item = 3,

        /// <summary>Play Energy. Paid only while it fits under the energy cap (never silently lost).</summary>
        PlayEnergy = 4,
    }

    /// <summary>Where a mail came from. Decides who may pay its rewards: bundled catalog mail (local, approval-gated),
    /// LiveOps announcements (no rewards), the galactic_mail server (authoritative), development samples (mock economy).</summary>
    public enum MailOrigin
    {
        Catalog = 0,
        LiveOpsAnnouncement = 1,
        Server = 2,
        DevSample = 3,
    }

    public enum MailFilter
    {
        All = 0,
        Unread = 1,
        Rewards = 2,
    }

    /// <summary>Per-player claim progress. Independent of read and deletion state.</summary>
    public enum MailClaimState
    {
        None = 0,
        /// <summary>A claim was sent and its outcome is not known yet (online): the same transaction is retried, never a new one.</summary>
        Pending = 1,
        Claimed = 2,
    }

    public enum MailClaimResult
    {
        Claimed = 0,
        NothingToClaim = 1,
        AlreadyClaimed = 2,
        Expired = 3,
        NotDelivered = 4,
        NotFound = 5,
        InvalidAttachment = 6,
        /// <summary>Bundled catalog mail may only pay real rewards once the owner approved it (MailCatalog gate).</summary>
        NotApproved = 7,
        Pending = 8,
        Offline = 9,
        Failed = 10,
        WrongAccount = 11,

        /// <summary>The energy bar has no room for the attached Play Energy right now.</summary>
        EnergyFull = 12,
    }

    [Serializable]
    public struct MailAttachment
    {
        public MailAttachmentType Type;

        /// <summary>MetaItemCatalog id for Item attachments (stable id, never a display name); empty otherwise.</summary>
        public string ItemId;

        public int Amount;

        public MailAttachment(MailAttachmentType type, int amount, string itemId = null)
        {
            Type = type;
            Amount = amount;
            ItemId = itemId ?? string.Empty;
        }

        public string Key => Type == MailAttachmentType.Item ? "item:" + ItemId : Type.ToString();
    }

    /// <summary>One mail as delivered: immutable content shared by every recipient (the per-player state lives in the save).</summary>
    [Serializable]
    public sealed class MailMessage
    {
        public const int SchemaVersion = 1;

        public string MailId;
        public string TemplateId;
        public MailCategory Category;
        public MailOrigin Origin;
        public string SenderDisplayName;
        public string Subject;
        public string PreviewText;
        public string Body;
        public string BannerId;
        public int Priority;
        public bool Pinned;
        public long CreatedAtUtcTicks;
        public long DeliverAtUtcTicks;

        /// <summary>0 = never expires.</summary>
        public long ExpiresAtUtcTicks;

        public string SourceType;
        public string SourceId;
        public List<MailAttachment> Attachments = new List<MailAttachment>();

        public bool HasAttachments => Attachments != null && Attachments.Count > 0;
        public bool Expires => ExpiresAtUtcTicks > 0;
        public DateTime SentAtUtc => new DateTime(Math.Max(DeliverAtUtcTicks, CreatedAtUtcTicks), DateTimeKind.Utc);
        public bool IsExpiredAt(DateTime utcNow) => Expires && utcNow.Ticks >= ExpiresAtUtcTicks;
        public bool IsDeliveredAt(DateTime utcNow) => DeliverAtUtcTicks <= 0 || utcNow.Ticks >= DeliverAtUtcTicks;
    }

    /// <summary>A mail joined with the player's state, as the UI shows it. Rebuilt by MailService on every change.</summary>
    public sealed class MailEntry
    {
        public MailMessage Message;
        public bool IsRead;
        public MailClaimState ClaimState;
        public long ClaimedAtUtcTicks;
        public bool IsExpired;

        public string Id => Message.MailId;
        public bool HasRewards => Message.HasAttachments;
        public bool IsClaimed => ClaimState == MailClaimState.Claimed;
        public bool IsPending => ClaimState == MailClaimState.Pending;

        /// <summary>Rewards still waiting (not claimed, not pending, not expired).</summary>
        public bool HasClaimableRewards => HasRewards && ClaimState == MailClaimState.None && !IsExpired;

        /// <summary>Deletable when nothing can be lost: no rewards, all claimed, or expired - and never while a claim is pending.</summary>
        public bool CanDelete => !IsPending && (!HasRewards || IsClaimed || IsExpired);
    }

    /// <summary>Outcome of one claim (or of every mail in a "Read &amp; Claim All").</summary>
    public sealed class MailClaimOutcome
    {
        public MailClaimResult Result;
        public string MailId;
        public readonly List<MailAttachment> Granted = new List<MailAttachment>();

        /// <summary>The part of Granted that really reached the player's save (never a development sample paid by the
        /// mock sink). Only these may fly into the TopHUD bars.</summary>
        public readonly List<MailAttachment> GrantedToSave = new List<MailAttachment>();
    }

    public sealed class MailClaimAllOutcome
    {
        public readonly List<MailClaimOutcome> PerMail = new List<MailClaimOutcome>();

        /// <summary>Everything paid, merged by attachment key (for the summary popup).</summary>
        public readonly List<MailAttachment> Granted = new List<MailAttachment>();

        /// <summary>Merged GrantedToSave of every mail (reward fly).</summary>
        public readonly List<MailAttachment> GrantedToSave = new List<MailAttachment>();

        public int Claimed, Failed, Skipped, Pending;
        public int MarkedRead;

        public bool AllSucceeded => Failed == 0 && Pending == 0;
    }
}
