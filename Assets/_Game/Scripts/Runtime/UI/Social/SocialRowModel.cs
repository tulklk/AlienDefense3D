using System;
using System.Collections.Generic;
using AlienDefense.Online.Social;

namespace AlienDefense.UI.Social
{
    public enum SocialRowButton
    {
        None,
        Profile,
        AddFriend,
        RequestSent,
        Accept,
        Decline,
        Cancel,
        Friends,
        Unblock,

        /// <summary>No action exists in this state (own row, blocked, unknown).</summary>
        Unavailable,

        // Social Phase 3 - Friend Energy Gifts
        SendGift,

        /// <summary>Already sent today (disabled).</summary>
        GiftSent,
        Claim,

        /// <summary>Daily gift limit reached (disabled).</summary>
        LimitReached
    }

    public enum SocialRowCommand
    {
        OpenProfile,
        Primary,
        Secondary,
        Menu
    }

    /// <summary>Everything one row shows, as a value: rows re-draw only when their model really differs, so one friend going
    /// online does not rebuild the others.</summary>
    public sealed class SocialRowModel : IEquatable<SocialRowModel>
    {
        /// <summary>Stable identity of the person inside this list (member id or Friend Code) - never shown.</summary>
        public string Key;

        /// <summary>What actions and the profile request address: member id for people in the lists, Friend Code otherwise.</summary>
        public string Target;
        public string Name;
        public string Tag;
        public int AvatarId;
        public string Level;
        public string Power;
        public string Status;
        public SocialPresence Presence;
        public bool ShowPresence;
        public SocialRowButton Primary;
        public SocialRowButton Secondary;
        public bool HasMenu;
        public bool Busy;

        /// <summary>Offline: actions are shown but cannot be used (viewing a profile still works).</summary>
        public bool Locked;
        public RelationshipState State;

        /// <summary>Equipped avatar frame id (CosmeticCatalog); empty = standard frame.</summary>
        public string Frame;

        /// <summary>Energy shown with the official Energy icon (gift rows); 0 = no reward line.</summary>
        public int Reward;

        public bool Equals(SocialRowModel o) =>
            o != null && Key == o.Key && Target == o.Target && Name == o.Name && Tag == o.Tag && AvatarId == o.AvatarId && Level == o.Level && Power == o.Power &&
            Status == o.Status && Presence == o.Presence && ShowPresence == o.ShowPresence && Primary == o.Primary && Secondary == o.Secondary &&
            HasMenu == o.HasMenu && Busy == o.Busy && Locked == o.Locked && State == o.State && Frame == o.Frame && Reward == o.Reward;

        public override bool Equals(object obj) => Equals(obj as SocialRowModel);
        public override int GetHashCode() => Key != null ? Key.GetHashCode() : 0;
    }

    public enum FriendSort
    {
        Name,
        Level,
        Power
    }

    /// <summary>Pure mapping from the social services to rows (unit-tested without scenes).</summary>
    public static class SocialRows
    {
        public static bool IsOnline(SocialPerson p) => SocialText.IsOnline(p.Presence);

        /// <summary>Online first, then alphabetical (or level / power, unknown values last), filtered by name, tag or code.</summary>
        public static List<SocialPerson> SortFriends(IReadOnlyList<SocialPerson> friends, FriendSort sort, string filter)
        {
            string f = PlayerDirectoryService.Fold(filter);
            var list = new List<SocialPerson>(friends.Count);
            foreach (SocialPerson p in friends)
            {
                if (f.Length > 0 && PlayerDirectoryService.Fold(DisplayName(p)).IndexOf(f, StringComparison.Ordinal) < 0 &&
                    PlayerDirectoryService.Fold(p.Profile?.FriendCode).IndexOf(f, StringComparison.Ordinal) < 0) continue;
                list.Add(p);
            }

            list.Sort((a, b) =>
            {
                int c = IsOnline(b).CompareTo(IsOnline(a));
                if (c != 0) return c;
                if (sort == FriendSort.Level) c = (b.Profile?.Level ?? -1).CompareTo(a.Profile?.Level ?? -1);
                else if (sort == FriendSort.Power) c = (b.Profile?.Power ?? -1).CompareTo(a.Profile?.Power ?? -1);
                if (c != 0) return c;
                c = string.Compare(PlayerDirectoryService.Fold(DisplayName(a)), PlayerDirectoryService.Fold(DisplayName(b)), StringComparison.Ordinal);
                return c != 0 ? c : string.CompareOrdinal(a.MemberId, b.MemberId);
            });
            return list;
        }

        /// <summary>The public card's spelling (may carry accents) when it is loaded, otherwise the safe handle name.</summary>
        public static string DisplayName(SocialPerson p) =>
            p.Profile != null && !string.IsNullOrEmpty(p.Profile.DisplayName) && p.Profile.DisplayName != "Commander" ? p.Profile.DisplayName : p.Name;

        public static SocialRowModel Friend(SocialPerson p, SocialText text, bool busy) => Person(p, text, busy, SocialRowButton.Profile, SocialRowButton.None, true, text.Presence(p.Presence), true);

        public static SocialRowModel Received(SocialPerson p, SocialText text, bool busy) =>
            Person(p, text, busy, SocialRowButton.Accept, SocialRowButton.Decline, false, text.T("social.row.wants", "Wants to be your friend"), false);

        public static SocialRowModel Sent(SocialPerson p, SocialText text, bool busy) =>
            Person(p, text, busy, SocialRowButton.Cancel, SocialRowButton.None, false, text.T("social.row.pending", "Waiting for an answer"), false);

        public static SocialRowModel BlockedPlayer(SocialPerson p, SocialText text, bool busy) =>
            Person(p, text, busy, SocialRowButton.Unblock, SocialRowButton.None, false, text.T("social.row.blocked", "Blocked"), false);

        public static SocialRowModel SearchResult(PublicProfile p, RelationshipState state, SocialText text, bool busy)
        {
            return new SocialRowModel
            {
                Key = p.FriendCode,
                Target = p.FriendCode,
                Name = p.DisplayName,
                Tag = p.Tag,
                AvatarId = p.AvatarId,
                Level = p.HasDetails ? text.Level(p.Level) : string.Empty,
                Power = p.HasDetails ? SocialText.Compact(p.Power) : string.Empty,
                Status = p.HasDetails ? p.FriendCode : text.T("social.row.private", "Private profile"),
                Primary = ActionFor(state),
                Secondary = SocialRowButton.Profile,
                Busy = busy,
                State = state,
                Frame = p.Frame
            };
        }

        /// <summary>Gifts / SEND page: one friend, the server's "sent today" list decides the button.</summary>
        public static SocialRowModel GiftFriend(SocialPerson p, bool sentToday, int amount, SocialText text, bool busy)
        {
            SocialRowModel m = Person(p, text, busy, sentToday ? SocialRowButton.GiftSent : SocialRowButton.SendGift, SocialRowButton.None, false,
                // the Energy icon + "+2" already says what is sent: no duplicate "Send +2 energy" line, only the sent state
                sentToday ? text.T("social.gift.row.sent", "Gift sent today") : string.Empty, false);
            m.Key = "gs:" + p.MemberId;
            m.Reward = amount;
            return m;
        }

        /// <summary>Gifts / RECEIVE page: one gift of the inbox (open ones can be claimed, the rest is history).</summary>
        public static SocialRowModel GiftReceived(EnergyGift g, DateTime serverNow, SocialText text, bool busy) => GiftReceived(g, null, serverNow, text, busy);

        /// <summary>sender = the friend who sent it, when still in the friends list with a loaded card: its CURRENT avatar and
        /// frame are shown (the gift only keeps a snapshot from the moment it was sent).</summary>
        public static SocialRowModel GiftReceived(EnergyGift g, SocialPerson sender, DateTime serverNow, SocialText text, bool busy)
        {
            PublicProfile live = sender != null && sender.MemberId == g.SenderMemberId ? sender.Profile : null;
            string status;
            switch (g.Status)
            {
                case GiftStatus.Claimed: status = text.T("social.gift.row.claimed", "Claimed"); break;
                case GiftStatus.Expired: status = text.T("social.gift.row.expired", "Expired"); break;
                default: status = text.F("social.gift.row.expires", "Expires in {0}", SocialText.Span(g.ExpiresUtc - serverNow)); break;
            }

            return new SocialRowModel
            {
                Key = "gr:" + g.Id,
                Target = g.Id,
                Name = string.IsNullOrEmpty(g.SenderName) ? "Commander" : g.SenderName,
                AvatarId = live != null ? live.AvatarId : g.SenderAvatarId,
                Level = string.Empty,
                Reward = g.Status == GiftStatus.Pending ? g.Amount : 0,
                Power = string.Empty,
                Status = status,
                Primary = g.Status == GiftStatus.Pending ? SocialRowButton.Claim : SocialRowButton.None,
                Secondary = SocialRowButton.None,
                Busy = busy,
                State = RelationshipState.Unknown,
                Frame = live != null ? live.Frame : g.SenderFrame
            };
        }

        /// <summary>Daily gift limit reached (sends or claims left = 0): the action is shown disabled with the reason, never sent.</summary>
        public static void MarkDailyLimit(SocialRowModel m, SocialText text)
        {
            if (m == null) return;
            if (m.Primary == SocialRowButton.SendGift || m.Primary == SocialRowButton.Claim) m.Primary = SocialRowButton.LimitReached;
            m.Status = text.T("social.gift.row.limit", "Daily limit reached");
        }

        public static SocialRowButton ActionFor(RelationshipState state)
        {
            switch (state)
            {
                case RelationshipState.None: return SocialRowButton.AddFriend;
                case RelationshipState.OutgoingPending: return SocialRowButton.RequestSent;
                case RelationshipState.IncomingPending: return SocialRowButton.Accept;
                case RelationshipState.Friends: return SocialRowButton.Friends;
                default: return SocialRowButton.Unavailable;
            }
        }

        private static SocialRowModel Person(SocialPerson p, SocialText text, bool busy, SocialRowButton primary, SocialRowButton secondary, bool menu, string status, bool presence)
        {
            PublicProfile c = p.Profile;
            bool details = c != null && c.HasDetails;
            SocialPresence shown = presence && p.State == RelationshipState.Friends && c != null && c.Relationship == RelationshipState.Friends && !c.SharesPresence ? SocialPresence.Unknown : p.Presence;
            if (presence && shown != p.Presence) status = text.Presence(shown);
            return new SocialRowModel
            {
                Key = p.MemberId,
                Target = p.MemberId,
                Name = DisplayName(p),
                Tag = p.Tag,
                AvatarId = c != null ? c.AvatarId : 0,
                Level = details ? text.Level(c.Level) : string.Empty,
                Power = details ? SocialText.Compact(c.Power) : string.Empty,
                Status = status,
                Presence = shown,
                ShowPresence = presence,
                Primary = primary,
                Secondary = secondary,
                HasMenu = menu,
                Busy = busy,
                State = p.State,
                Frame = c != null ? c.Frame : string.Empty
            };
        }
    }
}
