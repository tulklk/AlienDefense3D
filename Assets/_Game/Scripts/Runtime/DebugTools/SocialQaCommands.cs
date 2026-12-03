#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using AlienDefense.Online.Social;
using UnityEngine;

namespace AlienDefense.DebugTools
{
    /// <summary>Development builds only: drives the real SocialService without a Friends screen (Phase 2), for device QA.
    /// Logs never contain a full Player ID, a token or a Google identity.
    ///   social status | open | refresh | search &lt;q&gt; | more | profile &lt;target&gt; | send &lt;target&gt;
    ///   social accept|decline|cancel|remove|block|unblock &lt;target or index in its list&gt;
    ///   social privacy &lt;everyone|nobody&gt; &lt;searchable true|false&gt; &lt;showOnline true|false&gt; &lt;everyone|friends|private&gt;</summary>
    public static class SocialQaCommands
    {
        private static SocialService _hooked;

        public static void Run(SocialService social, string line)
        {
            if (social == null)
            {
                Debug.Log("[SocialQA] disabled in this environment");
                return;
            }

            if (_hooked != social)
            {
                _hooked = social;
                social.Notifications.Raised += e => Debug.Log("[SocialQA] EVENT " + e.Kind + " " + Who(e.Person));
                social.Notifications.PendingRequestsChanged += () => Debug.Log("[SocialQA] BADGE " + (social.Notifications.PendingRequests?.ToString() ?? "unknown"));
            }

            _ = RunAsync(social, line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
        }

        public static string Status(SocialService s)
        {
            var b = new StringBuilder("[SocialQA] state=" + s.State + " session=" + s.Sessions.Current.Generation + " me=" + Short(s.Sessions.Current.PlayerId));
            PublicProfile me = s.Profiles.Me;
            b.Append(" code=").Append(s.Profiles.FriendCode ?? "-").Append(me != null && me.IsStale ? "(stale)" : string.Empty);
            if (me != null) b.Append(" name=").Append(me.DisplayName).Append('|').Append(me.Handle).Append(" lv=").Append(N(me.Level)).Append(" pow=").Append(N(me.Power)).Append(" wins=").Append(N(me.Victories));
            b.Append(" privacy=").Append(s.Profiles.Privacy == null ? "unknown" : s.Profiles.Privacy.Requests + "/" + s.Profiles.Privacy.Searchable + "/" + s.Profiles.Privacy.ShowOnline + "/" + s.Profiles.Privacy.Visibility);
            b.Append(" badge=").Append(s.Notifications.PendingRequests?.ToString() ?? "unknown").Append(" presence=").Append(s.Presence.Published);
            b.Append(" stale=").Append(s.Relationships.IsStale).Append(" lastError=").Append(s.Profiles.LastError);
            List(b, "friends", s.Relationships.Friends);
            List(b, "in", s.Relationships.Incoming);
            List(b, "out", s.Relationships.Outgoing);
            List(b, "blocked", s.Relationships.Blocked);
            return b.ToString();
        }

        private static async Task RunAsync(SocialService s, string[] a)
        {
            string verb = a.Length > 0 ? a[0].ToLowerInvariant() : "status";
            string arg = a.Length > 1 ? string.Join(" ", a, 1, a.Length - 1) : string.Empty;
            float start = Time.realtimeSinceStartup;
            string outcome;
            try
            {
                switch (verb)
                {
                    case "status": outcome = "ok"; break;
                    case "open": outcome = Text(await s.OpenAsync()); break;
                    case "refresh": outcome = Text(await s.RefreshAsync(true)); break;
                    case "search":
                        await s.Directory.SearchAsync(arg, true);
                        outcome = s.Directory.State + " " + s.Directory.Error + " n=" + s.Directory.Results.Count + Names(s.Directory.Results);
                        break;
                    case "more":
                        await s.Directory.LoadMoreAsync();
                        outcome = "n=" + s.Directory.Results.Count;
                        break;
                    case "profile":
                        SocialResult<PublicProfile> p = await s.Profiles.GetAsync(arg, true);
                        outcome = p.Error + (p.IsStale ? " STALE" : string.Empty) + (p.Value == null ? string.Empty : " " + p.Value.DisplayName + "|" + p.Value.Handle + " rel=" + p.Value.Relationship + " details=" + p.Value.HasDetails +
                            " lv=" + N(p.Value.Level) + " pow=" + N(p.Value.Power) + " high=" + N(p.Value.HighestLevel) + " wins=" + N(p.Value.Victories) + " score=" + N(p.Value.CampaignScore) + " rank=" + N(p.Value.CampaignRank));
                        break;
                    case "privacy":
                        outcome = Text(await s.Profiles.SetPrivacyAsync(new SocialPrivacy(a[1] == "nobody" ? RequestPolicy.Nobody : RequestPolicy.Everyone,
                            bool.Parse(a[2]), bool.Parse(a[3]), (ProfileVisibility)Enum.Parse(typeof(ProfileVisibility), a[4], true))));
                        break;
                    default:
                        var action = (SocialAction)Enum.Parse(typeof(SocialAction), verb, true);
                        outcome = Text(await s.Relationships.ActAsync(action, Target(s, action, arg)));
                        break;
                }
            }
            catch (Exception e)
            {
                outcome = "EXCEPTION " + e.GetType().Name + " " + e.Message;
            }

            Debug.Log("[SocialQA] " + verb + " -> " + outcome + " (" + ((Time.realtimeSinceStartup - start) * 1000f).ToString("F0") + " ms)");
            Debug.Log(Status(s));
        }

        private static string Target(SocialService s, SocialAction action, string arg)
        {
            if (!int.TryParse(arg, out int index)) return arg;
            IReadOnlyList<SocialPerson> list = action == SocialAction.Accept || action == SocialAction.Decline ? s.Relationships.Incoming
                : action == SocialAction.Cancel ? s.Relationships.Outgoing
                : action == SocialAction.Unblock ? s.Relationships.Blocked
                : s.Relationships.Friends;
            return index >= 0 && index < list.Count ? list[index].MemberId : string.Empty;
        }

        private static string Text(SocialResult r) => r.Error + (string.IsNullOrEmpty(r.Reason) ? string.Empty : "/" + r.Reason);
        private static string N(int? v) => v.HasValue ? v.Value.ToString() : "unavailable";
        private static string Short(string id) => string.IsNullOrEmpty(id) ? "-" : id.Length > 6 ? "…" + id.Substring(id.Length - 6) : "…";
        private static string Who(SocialPerson p) => p == null ? "-" : p.Name + " " + Short(p.MemberId);

        private static string Names(IReadOnlyList<PublicProfile> list)
        {
            var b = new StringBuilder();
            for (int i = 0; i < list.Count && i < 5; i++) b.Append(" [").Append(list[i].DisplayName).Append('|').Append(list[i].Tag).Append(' ').Append(list[i].Relationship).Append(']');
            return b.ToString();
        }

        private static void List(StringBuilder b, string title, IReadOnlyList<SocialPerson> people)
        {
            b.Append(' ').Append(title).Append('=').Append(people.Count);
            for (int i = 0; i < people.Count && i < 4; i++) b.Append('(').Append(people[i].Name).Append(' ').Append(Short(people[i].MemberId)).Append(' ').Append(people[i].Presence).Append(')');
        }
    }
}
#endif
