using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AlienDefense.Core;
using AlienDefense.LiveOps;
using AlienDefense.Online.Social;
using UnityEngine;

namespace AlienDefense.UI.LiveOps
{
    /// <summary>Hands a server battle ticket to the level scene of its map (Clan Boss, Arena). Same path as the Event Center START.</summary>
    public static class ModeBattleLauncher
    {
        public static bool Launch(ApplicationServices services, BattleTicket ticket, string fallbackMapLevelId)
        {
            LiveOpsHub hub = services != null ? services.LiveOps : null;
            if (hub == null || ticket == null || services.LevelCatalog == null) return false;
            string map = !string.IsNullOrEmpty(ticket.MapLevelId) ? ticket.MapLevelId : fallbackMapLevelId;
            if (hub.Modes == null || !hub.Modes.TryGet(ticket.ModeId, out GameModeDefinition mode)) return false;
            if (string.IsNullOrEmpty(map)) map = mode.MapLevelId;
            if (!services.LevelCatalog.TryResolve(map, out LevelCatalogEntry entry)) return false;
            hub.Launch.Set(ticket);
            services.LevelLaunchContext.SetSelectedLevel(entry.LevelId);
            if (services.SceneTransition != null && services.SceneTransition.TryLoadSceneViaBootstrap(entry.SceneName)) return true;
            hub.Launch.Clear();
            return false;
        }
    }

    /// <summary>Clan Center (galactic_clans). Without a clan: FIND (name / [TAG] / recommended), INVITES, CREATE. With a clan: CLAN (summary,
    /// cooperative missions, settings for the leader, leave), MEMBERS (applications, roles, management - every action re-checked by the
    /// server, destructive ones confirmed), BOSS (shared progress, attempts, milestones, START), RANKS (clan level / weekly). Shows only
    /// server data; no member, contribution or ranking is ever invented.</summary>
    public sealed class ClanCenterPresenter : MonoBehaviour
    {
        [SerializeField] private Phase5PanelView _view;
        [SerializeField] private Sprite _clanIcon;
        [SerializeField] private Sprite _bossIcon;
        [SerializeField] private Sprite[] _emblems = Array.Empty<Sprite>();

        private static readonly string[] EmblemIds = { "em_ufo", "em_planet", "em_skull", "em_star", "em_rocket", "em_shield", "em_comet", "em_crown" };
        private static readonly string[] DescIds = { "d_casual", "d_active", "d_competitive", "d_boss", "d_events", "d_friendly" };
        private static readonly string[] DescTexts = { "Casual commanders, play at your own pace.", "Active every day - help the clan grow!", "Competitive: we chase the top ranks.",
            "Boss hunters: we never miss a Clan Boss.", "Event lovers: survival, boss hunts, challenges.", "Friendly clan, newcomers welcome." };
        private static readonly string[] AnnIds = { "a_none", "a_welcome", "a_boss", "a_missions", "a_events", "a_active", "a_respect" };
        private static readonly string[] AnnTexts = { "", "Welcome to the clan, commander!", "Attack this week's Clan Boss!", "Push the clan missions this week!",
            "Play events to earn Clan XP!", "Stay active - inactive members may be removed.", "Be kind and respectful to everyone." };
        private static readonly string[] Policies = { "open", "apply", "invite" };

        private readonly Phase5Row _row = new Phase5Row();
        private ApplicationServices _services;
        private LiveOpsHub _hub;
        private ClanService _clans;
        private int _tab;
        private bool _busy;
        private int _emblem, _desc, _policy, _ann;
        private bool _weeklyRanks;
        private ClanSearchDto _search;
        private ClanRankingsDto _ranks;

        public bool IsAvailable => _clans != null && _view != null;
        public bool IsOpen => _view != null && _view.IsOpen;

        public void Initialize(ApplicationServices services)
        {
            _services = services;
            _hub = services != null ? services.LiveOps : null;
            _clans = _hub != null ? _hub.Clans : null;
            if (_view == null) return;
            _view.SetOpen(false);
            if (_clans == null) return;
            _view.CloseClicked += Close;
            _view.RetryClicked += () => _ = ReloadAsync();
            _view.TabClicked += t => { _tab = t; Render(); if (InClan && t == 3) _ = LoadRanksAsync(); };
            _view.FooterClicked += HandleFooter;
            _view.RowPrimary += HandlePrimary;
            _view.RowSecondary += HandleSecondary;
            _clans.Changed += HandleChanged;
        }

        private bool InClan => _clans.State != null && _clans.State.hasClan;

        public void Open()
        {
            if (!IsAvailable) return;
            _tab = 0;
            _view.SetTitle(T("clan.title", "ALIEN CLANS"));
            _view.SetOpen(true);
            Render();
            _ = ReloadAsync();
        }

        public void Close() => _view?.SetOpen(false);

        public bool TryHandleBack()
        {
            if (_view == null || !_view.IsOpen) return false;
            if (_view.IsConfirming) _view.HideConfirm();
            else Close();
            return true;
        }

        private void HandleChanged()
        {
            if (this != null && IsOpen) Render();
        }

        private async Task ReloadAsync()
        {
            _view.SetStatus(T("clan.loading", "Contacting the alliance network..."), true, false);
            bool ok = await _clans.RefreshAsync(true);
            if (this == null) return;
            if (!ok)
            {
                _view.SetStatus(T("clan.offline", "Clans need a connection. Try again."), false, true);
                return;
            }

            _view.SetStatus(null, false, false);
            if (!InClan && _tab == 0 && _search == null) await SearchAsync();
            Render();
        }

        private async Task SearchAsync()
        {
            SocialResult<ClanSearchDto> r = await _clans.SearchAsync(_view.Input1, 0, false, false);
            if (this == null) return;
            _search = r.Succeeded ? r.Value : null;
            if (!r.Succeeded) _view.SetStatus(Reason(r.Reason), false, false);
            Render();
        }

        private async Task LoadRanksAsync()
        {
            SocialResult<ClanRankingsDto> r = await _clans.RankingsAsync(_weeklyRanks, 0);
            if (this == null) return;
            _ranks = r.Succeeded ? r.Value : null;
            Render();
        }

        // ------------------------------------------------------------------ render

        private void Render()
        {
            if (_view == null || !_view.IsOpen) return;
            ClanStateDto s = _clans.State;
            for (int i = 0; i < 3; i++) _view.SetFooter(i, null, false);
            _view.BeginList();
            if (s == null)
            {
                _view.SetTabs(null, 0);
                _view.SetInput(false, null, null);
                _view.SetHeader(_clanIcon, T("clan.title", "ALIEN CLANS"), string.Empty, -1f, null);
                _view.EndList();
                return;
            }

            if (!s.hasClan) RenderNoClan(s);
            else RenderClan(s);
            _view.EndList();
        }

        private void RenderNoClan(ClanStateDto s)
        {
            _view.SetTabs(new[] { T("clan.tab.find", "FIND"), T("clan.tab.invites", "INVITES") + (s.invitations.Count > 0 ? " (" + s.invitations.Count + ")" : ""), T("clan.tab.create", "CREATE") }, _tab);
            _view.SetHeader(_clanIcon, T("clan.none", "JOIN AN ALIEN CLAN"), T("clan.none.sub", "Team up: cooperative missions, a weekly Clan Boss and clan rankings."), -1f, null);
            if (_tab == 0)
            {
                _view.SetInput(true, T("clan.search.hint", "Clan name or [TAG]"), null);
                _view.SetFooter(0, T("clan.search", "SEARCH"), !_busy);
                if (_search == null) return;
                _view.AddSection(_search.kind == "recommended" ? T("clan.recommended", "RECOMMENDED CLANS") : T("clan.results", "RESULTS"));
                if (_search.results.Count == 0) Row("none", null, T("clan.search.empty", "No clans found."), null, null, null);
                foreach (ClanSummaryDto c in _search.results)
                {
                    string action = c.full ? T("clan.full", "FULL") : c.policy == "open" ? T("clan.join", "JOIN") : c.policy == "apply" ? T("clan.apply", "APPLY") : T("clan.inviteonly", "INVITE ONLY");
                    Row("join:" + c.clanId, Emblem(c.emblem), "[" + c.tag + "] " + c.name, PolicyText(c.policy) + "  -  LV " + c.minLevel + "+", "LV " + c.level + "  " + c.members + "/" + c.cap,
                        action, !c.full && c.policy != "invite" && !_busy);
                }
            }
            else if (_tab == 1)
            {
                _view.SetInput(false, null, null);
                if (s.invitations.Count == 0) Row("none", null, T("clan.invites.empty", "No invitations. Friends who are officers can invite you."), null, null, null);
                foreach (ClanInvitationDto inv in s.invitations)
                    Row("inv:" + inv.clanId, Emblem(inv.emblem), "[" + inv.tag + "] " + inv.name, T("clan.invited", "invited you"), null, T("clan.accept", "ACCEPT"), !_busy, T("clan.decline", "DECLINE"));
            }
            else
            {
                _view.SetInput(true, T("clan.create.name", "Clan name (3-20)"), T("clan.create.tag", "TAG (3-5 letters/digits)"));
                Row("cy:emblem", Emblem(EmblemIds[_emblem]), T("clan.emblem", "Emblem"), null, null, T("clan.change", "CHANGE"), true);
                Row("cy:desc", null, T("clan.desc", "Description"), DescTexts[_desc], null, T("clan.change", "CHANGE"), true);
                Row("cy:policy", null, T("clan.policy", "Who can join"), PolicyText(Policies[_policy]), null, T("clan.change", "CHANGE"), true);
                _view.SetFooter(0, T("clan.create", "CREATE CLAN"), !_busy);
            }
        }

        private void RenderClan(ClanStateDto s)
        {
            ClanSummaryDto c = s.clan;
            _view.SetTabs(new[] { T("clan.tab.clan", "CLAN"), T("clan.tab.members", "MEMBERS") + (s.applications.Count > 0 ? " (" + s.applications.Count + ")" : ""), T("clan.tab.boss", "BOSS"), T("clan.tab.ranks", "RANKS") }, _tab);
            _view.SetInput(false, null, null);
            float progress = c.nextLevelXp > 0 ? Mathf.Clamp01((float)c.xp / c.nextLevelXp) : 1f;
            _view.SetHeader(Emblem(c.emblem), "[" + c.tag + "] " + c.name, "LV " + c.level + "  -  " + c.members + "/" + c.cap + " " + T("clan.members", "members") + "  -  " + RoleText(s.role),
                progress, c.xp.ToString("N0") + " / " + c.nextLevelXp.ToString("N0") + " XP");
            bool leader = s.role == "leader", officer = s.role == "officer";
            switch (_tab)
            {
                case 0:
                    string ann = AnnText(c.announcement);
                    if (!string.IsNullOrEmpty(ann)) Row("ann", null, T("clan.announcement", "ANNOUNCEMENT"), ann, null, leader ? T("clan.change", "CHANGE") : null, true);
                    Row("desc", null, DescText(c.desc), PolicyText(c.policy) + "  -  LV " + c.minLevel + "+", null, leader ? T("clan.change", "CHANGE") : null, true, leader ? T("clan.policy.short", "JOIN RULE") : null);
                    _view.AddSection(T("clan.missions", "WEEKLY CLAN MISSIONS") + "  -  " + T("clan.resets", "resets in") + " " + Span(s.weekEndsAt));
                    foreach (ClanMissionDto m in s.missions)
                    {
                        int tier = NextTier(m);
                        int target = m.targets[Mathf.Min(tier, m.targets.Count - 1)];
                        bool claimable = tier < m.targets.Count && m.progress >= target && m.eligible;
                        string reward = tier < m.rewards.Count ? Reward(m.rewards[tier]) : T("clan.mission.done", "All tiers claimed");
                        Row("cm:" + m.id + ":" + tier, null, MissionTitle(m.obj), m.progress.ToString("N0") + " / " + target.ToString("N0") + "  -  " + reward, null,
                            tier < m.targets.Count ? T("clan.claim", "CLAIM") : null, claimable && !_busy, null, Mathf.Clamp01((float)m.progress / Mathf.Max(1, target)));
                    }

                    if (!InClanEligibleText(s)) Row("hint", null, T("clan.contribute.hint", "Play events to add Clan XP and mission progress - rewards need your own contribution this week."), null, null, null);
                    _view.SetFooter(2, T("clan.leave", "LEAVE"), !_busy);
                    break;
                case 1:
                    if (s.applications.Count > 0 && (leader || officer))
                    {
                        _view.AddSection(T("clan.applications", "APPLICATIONS"));
                        foreach (ClanApplicationDto a in s.applications) Row("app:" + a.@ref, null, a.name, "LV " + a.level, null, T("clan.accept", "ACCEPT"), !_busy, T("clan.decline", "DECLINE"));
                    }

                    _view.AddSection(T("clan.tab.members", "MEMBERS"));
                    foreach (ClanMemberDto m in s.members)
                    {
                        string primary = null, secondary = null;
                        if (!m.self && leader) { primary = m.role == "member" ? T("clan.promote", "PROMOTE") : m.role == "officer" ? T("clan.makeleader", "MAKE LEADER") : null; secondary = m.role == "member" ? T("clan.remove", "REMOVE") : m.role == "officer" ? T("clan.demote", "DEMOTE") : null; }
                        else if (!m.self && officer && m.role == "member") secondary = T("clan.remove", "REMOVE");
                        Row("mem:" + m.@ref, null, m.name + (m.self ? "  (" + T("clan.you", "you") + ")" : ""), RoleText(m.role) + "  -  LV " + m.level + (m.power >= 0 ? "  -  " + m.power.ToString("N0") + " CP" : ""),
                            m.weekXp.ToString("N0") + " XP", primary, !_busy, secondary);
                    }

                    if (leader || officer) _view.SetFooter(0, T("clan.invite", "INVITE FRIENDS"), !_busy);
                    if (leader) _view.SetFooter(2, T("clan.disband", "DISBAND"), !_busy);
                    break;
                case 2:
                    ClanBossDto b = s.boss;
                    _view.SetHeader(_bossIcon != null ? _bossIcon : _clanIcon, T("clan.boss.title", "WEEKLY CLAN BOSS"), b.done ? T("clan.boss.down", "DEFEATED - claim your rewards!") :
                        T("clan.boss.left", "Ends in") + " " + Span(b.endsAt) + "  -  " + T("clan.boss.tries", "your tries today") + ": " + b.attemptsLeft + "/" + b.attemptsPerDay,
                        b.max > 0 ? 1f - (float)b.hp / b.max : 0f, b.progressPct + "%  (" + (b.max - b.hp).ToString("N0") + " / " + b.max.ToString("N0") + ")");
                    _view.AddSection(T("clan.boss.shared", "CLAN REWARDS (attack at least once)"));
                    for (int i = 0; i < b.shared.Count; i++)
                    {
                        bool claimed = b.claimed.Contains("shared:" + i);
                        Row("bs:" + i, null, b.shared[i].pct + "% " + T("clan.boss.damage", "boss damage"), Reward(b.shared[i]), null, claimed ? T("clan.claimed", "CLAIMED") : T("clan.claim", "CLAIM"),
                            !claimed && b.progressPct >= b.shared[i].pct && b.myUnits > 0 && !_busy);
                    }

                    _view.AddSection(T("clan.boss.personal", "YOUR CONTRIBUTION") + ": " + b.myUnits.ToString("N0"));
                    for (int i = 0; i < b.personal.Count; i++)
                    {
                        bool claimed = b.claimed.Contains("personal:" + i);
                        Row("bp:" + i, null, b.personal[i].units.ToString("N0") + " " + T("clan.boss.units", "damage"), Reward(b.personal[i]), null, claimed ? T("clan.claimed", "CLAIMED") : T("clan.claim", "CLAIM"),
                            !claimed && b.myUnits >= b.personal[i].units && !_busy);
                    }

                    _view.AddSection(T("clan.boss.top", "TOP ATTACKERS"));
                    if (b.top.Count == 0) Row("none", null, T("clan.boss.nobody", "No attacks yet this week."), null, null, null);
                    foreach (ClanBossTopDto t in b.top) Row("top", null, NameOf(s, t.@ref), null, t.units.ToString("N0"), null);
                    _view.SetFooter(1, T("clan.boss.start", "START BATTLE"), !b.done && b.attemptsLeft > 0 && !_busy);
                    break;
                default:
                    _view.SetFooter(0, _weeklyRanks ? T("clan.ranks.level", "SHOW LEVEL") : T("clan.ranks.weekly", "SHOW WEEKLY"), !_busy);
                    if (_ranks == null) { Row("none", null, T("clan.loading", "Loading..."), null, null, null); break; }
                    _view.AddSection(_weeklyRanks ? T("clan.ranks.weekly.title", "WEEKLY CLAN XP") + "  -  " + T("clan.resets", "resets in") + " " + Span(_ranks.resetsAt) : T("clan.ranks.level.title", "CLAN LEVEL"));
                    if (_ranks.rows.Count == 0) Row("none", null, T("clan.ranks.empty", "No ranked clans yet."), null, null, null);
                    foreach (ClanRankRowDto r in _ranks.rows)
                        Row("rank:" + r.clanId, Emblem(r.emblem), "#" + r.rank + "  [" + r.tag + "] " + r.name, "LV " + r.level + "  -  " + r.members + " " + T("clan.members", "members"), r.score.ToString("N0"), null, true, null, -1f, r.clanId == _ranks.myClanId);
                    break;
            }
        }

        private static bool InClanEligibleText(ClanStateDto s)
        {
            foreach (ClanMissionDto m in s.missions) if (m.eligible) return true;
            return false;
        }

        private void Row(string key, Sprite icon, string title, string sub, string value, string primary, bool enabled = true, string secondary = null, float progress = -1f, bool highlight = false)
        {
            _row.Key = key; _row.Icon = icon; _row.Title = title; _row.Subtitle = sub; _row.Value = value; _row.Primary = primary; _row.PrimaryEnabled = enabled;
            _row.Secondary = secondary; _row.Progress = progress; _row.Highlight = highlight;
            _view.AddRow(_row);
        }

        // ------------------------------------------------------------------ actions

        private async void Run(Func<Task<bool>> action, string doneText = null)
        {
            if (_busy) return;
            _busy = true;
            _view.SetStatus(T("clan.working", "Working..."), true, false);
            Render();
            bool ok = false;
            try { ok = await action(); }
            finally
            {
                _busy = false;
                if (this != null && _view != null)
                {
                    _view.SetStatus(ok ? doneText : Reason(_clans.LastReason), false, false);
                    Render();
                }
            }
        }

        private void HandleFooter(int index)
        {
            ClanStateDto s = _clans.State;
            if (s == null) return;
            if (!s.hasClan)
            {
                if (_tab == 0) _ = SearchAsync();
                else if (_tab == 2) Run(() => _clans.CreateAsync(_view.Input1, _view.Input2.ToUpperInvariant(), EmblemIds[_emblem], DescIds[_desc], Policies[_policy], 1), T("clan.created", "Clan created!"));
                return;
            }

            if (_tab == 0 && index == 2) _view.Confirm(s.role == "leader" ? T("clan.leave.leader", "Leave the clan? Leadership passes to the oldest officer (or member). If you are alone, the clan is disbanded.") :
                T("clan.leave.confirm", "Leave the clan? Your weekly contribution stays with the clan."), () => Run(_clans.LeaveAsync, T("clan.left", "You left the clan.")));
            else if (_tab == 1 && index == 0) InviteFriends();
            else if (_tab == 1 && index == 2) _view.Confirm(T("clan.disband.confirm", "DISBAND the clan for everyone? This cannot be undone."), () => Run(_clans.DisbandAsync, T("clan.disbanded", "Clan disbanded.")));
            else if (_tab == 2 && index == 1) _ = StartBossAsync();
            else if (_tab == 3 && index == 0) { _weeklyRanks = !_weeklyRanks; _ranks = null; Render(); _ = LoadRanksAsync(); }
        }

        private void InviteFriends()
        {
            SocialService social = _services?.Social;
            if (social == null || social.Relationships == null || social.Relationships.Friends.Count == 0)
            {
                _view.SetStatus(T("clan.invite.nofriends", "Add friends in the Friends Center first - only friends can be invited."), false, false);
                return;
            }

            _view.BeginList();
            _view.AddSection(T("clan.invite.title", "INVITE A FRIEND"));
            foreach (SocialPerson f in social.Relationships.Friends)
            {
                if (f == null || string.IsNullOrEmpty(f.MemberId)) continue;
                Row("invf:" + f.MemberId, null, f.Name, null, null, T("clan.invite.one", "INVITE"), !_busy);
            }

            _view.EndList();
        }

        private void HandlePrimary(string key)
        {
            if (string.IsNullOrEmpty(key) || _busy) return;
            ClanStateDto s = _clans.State;
            if (key.StartsWith("join:", StringComparison.Ordinal))
            {
                string id = key.Substring(5);
                ClanSummaryDto c = _search != null ? _search.results.Find(x => x.clanId == id) : null;
                if (c == null) return;
                if (c.policy == "open") Run(() => _clans.JoinAsync(id), T("clan.joined", "Welcome to the clan!"));
                else Run(() => _clans.ApplyAsync(id), T("clan.applied", "Application sent."));
            }
            else if (key.StartsWith("inv:", StringComparison.Ordinal)) Run(() => _clans.AcceptInvitationAsync(key.Substring(4)), T("clan.joined", "Welcome to the clan!"));
            else if (key == "cy:emblem") { _emblem = (_emblem + 1) % EmblemIds.Length; Render(); }
            else if (key == "cy:desc") { _desc = (_desc + 1) % DescIds.Length; Render(); }
            else if (key == "cy:policy") { _policy = (_policy + 1) % Policies.Length; Render(); }
            else if (key == "ann" && s != null) { _ann = (Array.IndexOf(AnnIds, s.clan.announcement) + 1) % AnnIds.Length; Run(() => _clans.SettingsAsync(null, null, AnnIds[_ann], null, 0)); }
            else if (key == "desc" && s != null) { int d = (Array.IndexOf(DescIds, s.clan.desc) + 1) % DescIds.Length; Run(() => _clans.SettingsAsync(null, DescIds[d], null, null, 0)); }
            else if (key.StartsWith("cm:", StringComparison.Ordinal))
            {
                string[] p = key.Split(':');
                if (p.Length == 3 && int.TryParse(p[2], out int tier)) Run(() => _clans.ClaimMissionAsync(p[1], tier), T("clan.claimed.ok", "Reward claimed!"));
            }
            else if (key.StartsWith("app:", StringComparison.Ordinal)) Run(() => _clans.AcceptApplicationAsync(key.Substring(4)), T("clan.accepted", "New member accepted."));
            else if (key.StartsWith("mem:", StringComparison.Ordinal) && s != null)
            {
                string r = key.Substring(4);
                ClanMemberDto m = s.members.Find(x => x.@ref == r);
                if (m == null) return;
                if (m.role == "member") Run(() => _clans.PromoteAsync(r), T("clan.promoted", "Promoted to officer."));
                else if (m.role == "officer") _view.Confirm(T("clan.transfer.confirm", "Make this officer the clan LEADER? You become an officer."), () => Run(() => _clans.TransferAsync(r), T("clan.transferred", "Leadership transferred.")));
            }
            else if (key.StartsWith("bs:", StringComparison.Ordinal) && int.TryParse(key.Substring(3), out int si)) Run(() => _clans.ClaimBossAsync(false, si), T("clan.claimed.ok", "Reward claimed!"));
            else if (key.StartsWith("bp:", StringComparison.Ordinal) && int.TryParse(key.Substring(3), out int pi)) Run(() => _clans.ClaimBossAsync(true, pi), T("clan.claimed.ok", "Reward claimed!"));
            else if (key.StartsWith("invf:", StringComparison.Ordinal)) Run(() => _clans.InviteFriendAsync(key.Substring(5)), T("clan.invite.sent", "Invitation sent."));
        }

        private void HandleSecondary(string key)
        {
            if (string.IsNullOrEmpty(key) || _busy) return;
            ClanStateDto s = _clans.State;
            if (key.StartsWith("inv:", StringComparison.Ordinal)) Run(() => _clans.DeclineInvitationAsync(key.Substring(4)));
            else if (key.StartsWith("app:", StringComparison.Ordinal)) Run(() => _clans.DeclineApplicationAsync(key.Substring(4)));
            else if (key == "desc" && s != null) { int p = (Array.IndexOf(Policies, s.clan.policy) + 1) % Policies.Length; Run(() => _clans.SettingsAsync(null, null, null, Policies[p], 0)); }
            else if (key.StartsWith("mem:", StringComparison.Ordinal) && s != null)
            {
                string r = key.Substring(4);
                ClanMemberDto m = s.members.Find(x => x.@ref == r);
                if (m == null) return;
                if (m.role == "officer" && s.role == "leader") Run(() => _clans.DemoteAsync(r), T("clan.demoted", "Demoted to member."));
                else _view.Confirm(T("clan.remove.confirm", "Remove this member from the clan?"), () => Run(() => _clans.RemoveAsync(r), T("clan.removed", "Member removed.")));
            }
        }

        private async Task StartBossAsync()
        {
            if (_busy) return;
            _busy = true;
            _view.SetStatus(T("clan.boss.preparing", "Preparing the boss battle..."), true, false);
            try
            {
                BattleTicket ticket = await _clans.StartBossAsync(T("clan.boss.title", "WEEKLY CLAN BOSS"));
                if (this == null) return;
                if (ticket == null || !ModeBattleLauncher.Launch(_services, ticket, null))
                {
                    _view.SetStatus(ticket == null ? Reason(_clans.LastReason) : T("clan.boss.missing", "The Clan Boss mode is not in this build."), false, false);
                }
            }
            finally
            {
                _busy = false;
            }
        }

        // ------------------------------------------------------------------ texts

        private Sprite Emblem(string id)
        {
            int i = Array.IndexOf(EmblemIds, id);
            return i >= 0 && i < _emblems.Length && _emblems[i] != null ? _emblems[i] : _clanIcon;
        }

        private static int NextTier(ClanMissionDto m)
        {
            for (int i = 0; i < m.claimed.Count; i++) if (!m.claimed[i]) return i;
            return m.claimed.Count;
        }

        private string MissionTitle(string obj) => obj == "battles" ? T("clan.m.battles", "Clan event battles") : obj == "kills" ? T("clan.m.kills", "Zombies defeated together") : T("clan.m.boss", "Clan Boss damage (%)");
        private string RoleText(string role) => role == "leader" ? T("clan.role.leader", "LEADER") : role == "officer" ? T("clan.role.officer", "OFFICER") : T("clan.role.member", "MEMBER");
        private string PolicyText(string p) => p == "open" ? T("clan.policy.open", "Open") : p == "apply" ? T("clan.policy.apply", "Application") : T("clan.policy.invite", "Invite only");
        private string DescText(string id) { int i = Array.IndexOf(DescIds, id); return i >= 0 ? T("clan." + id, DescTexts[i]) : string.Empty; }
        private string AnnText(string id) { int i = Array.IndexOf(AnnIds, id); return i > 0 ? T("clan." + id, AnnTexts[i]) : string.Empty; }

        private static string NameOf(ClanStateDto s, string memberRef)
        {
            ClanMemberDto m = s.members.Find(x => x.@ref == memberRef);
            return m != null ? m.name : "Former member";
        }

        private static string Reward(RewardDto r) => RewardText(r.coins, r.gems, r.xp);
        private static string Reward(ClanBossMilestoneDto r) => RewardText(r.coins, r.gems, r.xp);

        public static string RewardText(int coins, int gems, int xp)
        {
            var parts = new List<string>(3);
            if (coins > 0) parts.Add(coins.ToString("N0") + " coins");
            if (gems > 0) parts.Add(gems.ToString("N0") + " gems");
            if (xp > 0) parts.Add(xp.ToString("N0") + " XP");
            return parts.Count > 0 ? string.Join(", ", parts) : "-";
        }

        private string Span(long ms)
        {
            TimeSpan t = _hub != null ? _hub.Clock.Until(ms) : TimeSpan.Zero;
            return t <= TimeSpan.Zero ? "0m" : AlienDefense.UI.Missions.MissionsPresenter.FormatSpan(t);
        }

        private string Reason(string reason)
        {
            switch (reason)
            {
                case "already_in_clan": return T("clan.err.already", "You are already in a clan.");
                case "clan_full": return T("clan.err.full", "This clan is full.");
                case "level_too_low": return T("clan.err.level", "Your level is too low for this clan.");
                case "tag_taken": return T("clan.err.tag", "That tag is taken - choose another.");
                case "invalid_name": return T("clan.err.name", "Name: 3-20 letters, digits, spaces; no offensive words.");
                case "invalid_tag": return T("clan.err.tagformat", "Tag: 3-5 letters or digits.");
                case "profile_required": return T("clan.err.profile", "Open the Friends Center once to create your public profile first.");
                case "not_allowed": return T("clan.err.allowed", "Your role does not allow that.");
                case "no_attempts": return T("clan.err.tries", "No Clan Boss tries left today.");
                case "no_contribution": return T("clan.err.contrib", "Contribute this week to claim this reward.");
                case "not_reached": return T("clan.err.reached", "Not reached yet.");
                case "already_claimed": return T("clan.err.claimed", "Already claimed.");
                case "rate_limited": return T("clan.err.rate", "Too many requests - wait a moment.");
                case "not_friends": return T("clan.err.friends", "Only friends can be invited.");
                default: return string.IsNullOrEmpty(reason) ? null : T("clan.err.generic", "Something went wrong. Try again.");
            }
        }

        private string T(string key, string fallback) => _services?.Localization == null ? fallback : _services.Localization.Get(key, fallback);

        private void OnDestroy()
        {
            if (_clans != null) _clans.Changed -= HandleChanged;
        }
    }
}
