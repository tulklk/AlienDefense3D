using System;
using UnityEngine;

namespace AlienDefense.Mail
{
    /// <summary>Optional status / state artwork of the Galactic Mail screen (data only, part of MailCatalog). Every slot may be
    /// empty: the UI then keeps its built-in fallback, so a missing file never shows a blank button or throws.</summary>
    [Serializable]
    public sealed class MailStatusArt
    {
        [Tooltip("T_Mail_Pending.png - claim in progress / waiting for the server (shown next to the 'Processing' text).")]
        public Sprite Pending;

        [Tooltip("T_Mail_Offline.png - offline / connection error (status bar).")]
        public Sprite Offline;

        [Tooltip("T_Mail_Expired.png - expired mail (card tag + detail expiry row).")]
        public Sprite Expired;

        [Tooltip("T_Mail_ClaimedStamp.png - 'claimed' seal (card + over the reward chips). Fallback: T_Mail_Check.")]
        public Sprite ClaimedStamp;

        [Tooltip("T_Mail_Clock.png - expiry time (detail expiry row).")]
        public Sprite Clock;

        [Tooltip("T_Mail_ArrowLeft.png - previous-mail arrow. Fallback: the right arrow mirrored.")]
        public Sprite ArrowLeft;

        [Tooltip("T_Mail_EmptyInbox.png - empty inbox illustration. Fallback: the hologram mail icon.")]
        public Sprite EmptyInbox;

        [Tooltip("T_Mail_ClaimAll.png - Read & Claim All glyph. Fallback: the open envelope.")]
        public Sprite ClaimAll;

        [Tooltip("T_Mail_Announcement.png - icon of LiveOps announcement mails. Fallback: the category icon.")]
        public Sprite Announcement;

        /// <summary>Number of filled slots (Artwork Manager overview / tests).</summary>
        public int BoundCount =>
            (Pending != null ? 1 : 0) + (Offline != null ? 1 : 0) + (Expired != null ? 1 : 0) + (ClaimedStamp != null ? 1 : 0) +
            (Clock != null ? 1 : 0) + (ArrowLeft != null ? 1 : 0) + (EmptyInbox != null ? 1 : 0) + (ClaimAll != null ? 1 : 0) +
            (Announcement != null ? 1 : 0);
    }
}
