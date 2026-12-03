namespace AlienDefense.EditorTools.Galactic
{
    /// <summary>Phase 5 texts (Clan Center, Arena, Season Pass, Event Center hub). English shipped, Vietnamese authored for the headings
    /// (unshipped like the rest of the table). Every key here is used by ClanCenterPresenter / ArenaPresenter / SeasonPassPresenter with the
    /// same English fallback.</summary>
    public static partial class GalacticLocalizationSetup
    {
        private static void AddPhase5Texts(System.Action<string, string, string> A)
        {
            A("events.hub.clan", "CLAN", "CLAN");
            A("events.hub.arena", "ARENA", "ĐẤU TRƯỜNG");
            A("events.hub.pass", "SEASON PASS", "THẺ MÙA");
            A("common.confirm", "CONFIRM", "XÁC NHẬN");
            A("common.cancel", "CANCEL", "HỦY");
            string[,] clan =
            {
                { "clan.title", "ALIEN CLANS", "CLAN NGOÀI HÀNH TINH" }, { "clan.loading", "Contacting the alliance network...", "" }, { "clan.offline", "Clans need a connection. Try again.", "" },
                { "clan.tab.find", "FIND", "TÌM" }, { "clan.tab.invites", "INVITES", "LỜI MỜI" }, { "clan.tab.create", "CREATE", "TẠO" }, { "clan.tab.clan", "CLAN", "CLAN" },
                { "clan.tab.members", "MEMBERS", "THÀNH VIÊN" }, { "clan.tab.boss", "BOSS", "BOSS" }, { "clan.tab.ranks", "RANKS", "XẾP HẠNG" },
                { "clan.none", "JOIN AN ALIEN CLAN", "" }, { "clan.none.sub", "Team up: cooperative missions, a weekly Clan Boss and clan rankings.", "" },
                { "clan.search.hint", "Clan name or [TAG]", "" }, { "clan.search", "SEARCH", "TÌM" }, { "clan.recommended", "RECOMMENDED CLANS", "" }, { "clan.results", "RESULTS", "" },
                { "clan.search.empty", "No clans found.", "" }, { "clan.full", "FULL", "ĐẦY" }, { "clan.join", "JOIN", "VÀO" }, { "clan.apply", "APPLY", "XIN VÀO" },
                { "clan.inviteonly", "INVITE ONLY", "" }, { "clan.invites.empty", "No invitations. Friends who are officers can invite you.", "" }, { "clan.invited", "invited you", "" },
                { "clan.accept", "ACCEPT", "ĐỒNG Ý" }, { "clan.decline", "DECLINE", "TỪ CHỐI" }, { "clan.create.name", "Clan name (3-20)", "" }, { "clan.create.tag", "TAG (3-5 letters/digits)", "" },
                { "clan.emblem", "Emblem", "" }, { "clan.desc", "Description", "" }, { "clan.policy", "Who can join", "" }, { "clan.change", "CHANGE", "ĐỔI" },
                { "clan.create", "CREATE CLAN", "TẠO CLAN" }, { "clan.members", "members", "" }, { "clan.announcement", "ANNOUNCEMENT", "" }, { "clan.policy.short", "JOIN RULE", "" },
                { "clan.missions", "WEEKLY CLAN MISSIONS", "" }, { "clan.resets", "resets in", "" }, { "clan.mission.done", "All tiers claimed", "" }, { "clan.claim", "CLAIM", "NHẬN" },
                { "clan.contribute.hint", "Play events to add Clan XP and mission progress - rewards need your own contribution this week.", "" }, { "clan.leave", "LEAVE", "RỜI" },
                { "clan.applications", "APPLICATIONS", "" }, { "clan.promote", "PROMOTE", "THĂNG" }, { "clan.makeleader", "MAKE LEADER", "" }, { "clan.remove", "REMOVE", "LOẠI" },
                { "clan.demote", "DEMOTE", "GIÁNG" }, { "clan.you", "you", "" }, { "clan.invite", "INVITE FRIENDS", "" }, { "clan.disband", "DISBAND", "GIẢI TÁN" },
                { "clan.boss.title", "WEEKLY CLAN BOSS", "" }, { "clan.boss.down", "DEFEATED - claim your rewards!", "" }, { "clan.boss.left", "Ends in", "" }, { "clan.boss.tries", "your tries today", "" },
                { "clan.boss.shared", "CLAN REWARDS (attack at least once)", "" }, { "clan.boss.damage", "boss damage", "" }, { "clan.claimed", "CLAIMED", "ĐÃ NHẬN" },
                { "clan.boss.personal", "YOUR CONTRIBUTION", "" }, { "clan.boss.units", "damage", "" }, { "clan.boss.top", "TOP ATTACKERS", "" }, { "clan.boss.nobody", "No attacks yet this week.", "" },
                { "clan.boss.start", "START BATTLE", "" }, { "clan.ranks.level", "SHOW LEVEL", "" }, { "clan.ranks.weekly", "SHOW WEEKLY", "" }, { "clan.ranks.weekly.title", "WEEKLY CLAN XP", "" },
                { "clan.ranks.level.title", "CLAN LEVEL", "" }, { "clan.ranks.empty", "No ranked clans yet.", "" }, { "clan.working", "Working...", "" }, { "clan.created", "Clan created!", "" },
                { "clan.leave.leader", "Leave the clan? Leadership passes to the oldest officer (or member). If you are alone, the clan is disbanded.", "" },
                { "clan.leave.confirm", "Leave the clan? Your weekly contribution stays with the clan.", "" }, { "clan.left", "You left the clan.", "" },
                { "clan.disband.confirm", "DISBAND the clan for everyone? This cannot be undone.", "" }, { "clan.disbanded", "Clan disbanded.", "" },
                { "clan.invite.nofriends", "Add friends in the Friends Center first - only friends can be invited.", "" }, { "clan.invite.title", "INVITE A FRIEND", "" },
                { "clan.invite.one", "INVITE", "MỜI" }, { "clan.joined", "Welcome to the clan!", "" }, { "clan.applied", "Application sent.", "" }, { "clan.claimed.ok", "Reward claimed!", "" },
                { "clan.accepted", "New member accepted.", "" }, { "clan.promoted", "Promoted to officer.", "" }, { "clan.transfer.confirm", "Make this officer the clan LEADER? You become an officer.", "" },
                { "clan.transferred", "Leadership transferred.", "" }, { "clan.invite.sent", "Invitation sent.", "" }, { "clan.demoted", "Demoted to member.", "" },
                { "clan.remove.confirm", "Remove this member from the clan?", "" }, { "clan.removed", "Member removed.", "" }, { "clan.boss.preparing", "Preparing the boss battle...", "" },
                { "clan.boss.missing", "The Clan Boss mode is not in this build.", "" }, { "clan.m.battles", "Clan event battles", "" }, { "clan.m.kills", "Zombies defeated together", "" },
                { "clan.m.boss", "Clan Boss damage (%)", "" }, { "clan.role.leader", "LEADER", "THỦ LĨNH" }, { "clan.role.officer", "OFFICER", "SĨ QUAN" }, { "clan.role.member", "MEMBER", "THÀNH VIÊN" },
                { "clan.policy.open", "Open", "" }, { "clan.policy.apply", "Application", "" }, { "clan.policy.invite", "Invite only", "" },
                { "clan.d_casual", "Casual commanders, play at your own pace.", "" }, { "clan.d_active", "Active every day - help the clan grow!", "" },
                { "clan.d_competitive", "Competitive: we chase the top ranks.", "" }, { "clan.d_boss", "Boss hunters: we never miss a Clan Boss.", "" },
                { "clan.d_events", "Event lovers: survival, boss hunts, challenges.", "" }, { "clan.d_friendly", "Friendly clan, newcomers welcome.", "" },
                { "clan.a_welcome", "Welcome to the clan, commander!", "" }, { "clan.a_boss", "Attack this week's Clan Boss!", "" }, { "clan.a_missions", "Push the clan missions this week!", "" },
                { "clan.a_events", "Play events to earn Clan XP!", "" }, { "clan.a_active", "Stay active - inactive members may be removed.", "" }, { "clan.a_respect", "Be kind and respectful to everyone.", "" },
                { "clan.err.already", "You are already in a clan.", "" }, { "clan.err.full", "This clan is full.", "" }, { "clan.err.level", "Your level is too low for this clan.", "" },
                { "clan.err.tag", "That tag is taken - choose another.", "" }, { "clan.err.name", "Name: 3-20 letters, digits, spaces; no offensive words.", "" },
                { "clan.err.tagformat", "Tag: 3-5 letters or digits.", "" }, { "clan.err.profile", "Open the Friends Center once to create your public profile first.", "" },
                { "clan.err.allowed", "Your role does not allow that.", "" }, { "clan.err.tries", "No Clan Boss tries left today.", "" }, { "clan.err.contrib", "Contribute this week to claim this reward.", "" },
                { "clan.err.reached", "Not reached yet.", "" }, { "clan.err.claimed", "Already claimed.", "" }, { "clan.err.rate", "Too many requests - wait a moment.", "" },
                { "clan.err.friends", "Only friends can be invited.", "" }, { "clan.err.generic", "Something went wrong. Try again.", "" },
                { "arena.title", "GALACTIC ARENA", "ĐẤU TRƯỜNG THIÊN HÀ" }, { "arena.loading", "Scanning the arena...", "" }, { "arena.offline", "The arena needs a connection. Try again.", "" },
                { "arena.tab.opponents", "OPPONENTS", "ĐỐI THỦ" }, { "arena.tab.defense", "DEFENSE", "PHÒNG THỦ" }, { "arena.tab.history", "HISTORY", "LỊCH SỬ" }, { "arena.tab.friends", "FRIENDS", "BẠN BÈ" },
                { "arena.ranked", "RANKED", "" }, { "arena.practice", "PRACTICE SEASON - ranked rating is not enabled yet", "" }, { "arena.headline", "BEAT THEIR DEFENSE SCORE", "" },
                { "arena.tries", "tries today", "" }, { "arena.setdef", "Set up your DEFENSE first so other commanders can challenge you.", "" }, { "arena.players", "COMMANDERS", "" },
                { "arena.noplayers", "No commanders with a defense near your rating right now - try the AI drones.", "" }, { "arena.target", "Score to beat", "" },
                { "arena.challenge", "CHALLENGE", "THÁCH ĐẤU" }, { "arena.ai", "AI PRACTICE (not real players)", "" }, { "arena.practicebtn", "PRACTICE", "LUYỆN TẬP" },
                { "arena.refresh", "REFRESH", "LÀM MỚI" }, { "arena.map", "Arena map", "" }, { "arena.lineup", "YOUR LINEUP", "" }, { "arena.remove", "REMOVE", "BỎ" }, { "arena.add", "ADD", "THÊM" },
                { "arena.save", "SAVE DEFENSE", "" }, { "arena.nohistory", "No arena battles yet.", "" }, { "arena.win", "WIN", "THẮNG" }, { "arena.loss", "LOSS", "THUA" },
                { "arena.nofriends", "Add friends to challenge their defenses (practice, no rewards).", "" }, { "arena.friends.title", "FRIENDS CHALLENGE - practice, no rewards", "" },
                { "arena.saving", "Saving defense...", "" }, { "arena.saved", "Defense saved - other commanders can now challenge it.", "" }, { "arena.savefail", "Could not save the defense.", "" },
                { "arena.preparing", "Preparing the arena battle...", "" }, { "arena.missing", "The arena mode is not in this build.", "" }, { "arena.map.n", "Map", "" },
                { "arena.kind.ai", "AI practice", "" }, { "arena.kind.friend", "Friends Challenge", "" }, { "arena.kind.player", "Commander", "" },
                { "arena.err.tries", "No arena tries left today.", "" }, { "arena.err.nodef", "That commander has no defense set.", "" }, { "arena.err.friends", "You can only challenge friends.", "" },
                { "arena.err.opp", "Opponent list expired - refresh.", "" },
                { "pass.title", "SEASON PASS", "THẺ MÙA" }, { "pass.loading", "Loading the season...", "" }, { "pass.offline", "The Season Pass needs a connection. Try again.", "" },
                { "pass.tab.rewards", "REWARDS", "PHẦN THƯỞNG" }, { "pass.tab.earn", "HOW TO EARN", "CÁCH NHẬN XP" }, { "pass.none", "NO ACTIVE SEASON", "" }, { "pass.none.sub", "The next season starts soon.", "" },
                { "pass.ends", "Season ends in", "" }, { "pass.claimuntil", "Claim rewards within", "" }, { "pass.tier", "TIER", "BẬC" }, { "pass.max", "MAX TIER", "" },
                { "pass.claimed", "CLAIMED", "ĐÃ NHẬN" }, { "pass.claim", "CLAIM", "NHẬN" }, { "pass.locked", "LOCKED", "KHÓA" }, { "pass.premium.off", "Premium track: not available in this version.", "" },
                { "pass.claimall", "CLAIM ALL", "NHẬN HẾT" }, { "pass.earn", "SEASON XP", "" }, { "pass.earn.events", "Event battles: 40-300 XP each (more for victories and Boss Hunts).", "" },
                { "pass.earn.clan", "Clan Boss attacks and clan mission rewards.", "" }, { "pass.earn.arena", "Arena battles against commanders or AI drones (not Friends Challenge).", "" },
                { "pass.earn.campaign", "Campaign victories (daily limit).", "" }, { "pass.earn.missions", "Daily and weekly mission rewards (daily limit).", "" },
                { "pass.claiming", "Claiming...", "" }, { "pass.received", "Received", "" }, { "pass.partial", "some tiers were already claimed", "" },
            };
            for (int i = 0; i < clan.GetLength(0); i++) A(clan[i, 0], clan[i, 1], clan[i, 2]);
        }
    }
}
