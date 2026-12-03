using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using AlienDefense.Meta;
using AlienDefense.Missions;
using AlienDefense.Online.Social;
using UnityEngine;

namespace AlienDefense.UI.Social
{
    /// <summary>HALL OF HONOR. Achievements are the game's own achievement missions (MissionService: same progress, same claim,
    /// same rewards as the Missions screen - nothing is counted twice); titles and frames come from the server
    /// (CosmeticsService) and are equipped there; the showcase pins only achievements the server verified. Redraws at most
    /// once per frame; nothing is shown as done before the owner of the data (save or server) confirmed it.</summary>
    public sealed class AchievementCenterPresenter
    {
        private static readonly string[] Combat = { "zombie_exterminator", "boss_destroyer", "galactic_warrior", "perfect_commander", "master_builder" };
        private static readonly string[] Campaign = { "a_first_victory", "earth_defender", "elite_commander", "a_atlantis_conqueror" };
        private static readonly string[] BaseTech = { "galactic_collector", "ufo_engineer", "alien_scientist", "base_commander" };
        private static readonly string[] SocialGroups = { "social_commander", "generous_commander" };
        private static readonly Color[] TierColors =
        {
            new Color32(150, 170, 196, 255), new Color32(214, 140, 84, 255), new Color32(196, 214, 232, 255), new Color32(255, 196, 64, 255), new Color32(255, 96, 140, 255)
        };

        private readonly AchievementCenterView _view;
        private readonly SocialService _social;
        private readonly MissionService _missions;
        private readonly CosmeticArtLibrary _art;
        private readonly SocialText _text;
        private readonly Func<int, Sprite> _avatar;
        private readonly Func<string, Sprite> _emblem;

        /// <summary>Official honor badge (group, displayed tier, hidden secret): the same art as Galactic Missions. Null = emblem.</summary>
        public Func<string, MissionTier, bool, Sprite> Badge { get; set; }
        private readonly List<AchievementCardModel> _cards = new List<AchievementCardModel>(32);
        private readonly List<MissionStatus> _statuses = new List<MissionStatus>(32);
        private readonly List<CosmeticDefinition> _defs = new List<CosmeticDefinition>(16);
        private readonly List<GrantedObjectiveReward> _granted = new List<GrantedObjectiveReward>(4);
        private readonly Dictionary<string, string> _pinOf = new Dictionary<string, string>();
        private HonorTab _tab;
        private HonorCategory _category;
        private bool _dirty;
        private bool _resetScroll;
        private string _busy;

        public AchievementCenterPresenter(AchievementCenterView view, SocialService social, MissionService missions, CosmeticArtLibrary art, SocialText text,
            Func<int, Sprite> avatar, Func<string, Sprite> emblem)
        {
            _view = view;
            _social = social;
            _missions = missions;
            _art = art;
            _text = text;
            _avatar = avatar;
            _emblem = emblem;
            _view.CloseClicked += Close;
            _view.TabClicked += HandleTab;
            _view.CategoryClicked += HandleCategory;
            _view.CardAction += HandleAction;
            _view.CardPin += HandlePin;
            _social.Cosmetics.Changed += MarkDirty;
            _social.Profiles.Changed += MarkDirty;
            if (_missions != null) _missions.Changed += MarkDirty;
        }

        public bool IsOpen => _view.IsOpen;

        /// <summary>Opened from the main menu / profile (claimable achievements first) or from the own profile (titles).</summary>
        public void Open(HonorTab tab = HonorTab.Achievements)
        {
            _tab = tab;
            _category = HonorCategory.All;
            _resetScroll = true;
            _view.Show();
            _dirty = true;
            Tick();
            _ = _social.Cosmetics.RefreshAsync(true);
        }

        public void Close()
        {
            _busy = null;
            _view.Hide();
        }

        public void ResetForAccount() => Close();

        public void Dispose()
        {
            _view.CloseClicked -= Close;
            _view.TabClicked -= HandleTab;
            _view.CategoryClicked -= HandleCategory;
            _view.CardAction -= HandleAction;
            _view.CardPin -= HandlePin;
            _social.Cosmetics.Changed -= MarkDirty;
            _social.Profiles.Changed -= MarkDirty;
            if (_missions != null) _missions.Changed -= MarkDirty;
        }

        public void Tick()
        {
            if (!_view.IsOpen || !_dirty) return;
            _dirty = false;
            Render();
        }

        private void MarkDirty() => _dirty = true;

        private string T(string key, string fallback) => _text.T(key, fallback);

        // ------------------------------------------------------------------ drawing

        private void Render()
        {
            CosmeticsService c = _social.Cosmetics;
            PublicProfile me = _social.Profiles.Me;
            CosmeticDefinition title = CosmeticCatalog.Find(c.EquippedTitle);
            int honors = CountHonors(out int honorTotal);
            string summary = _text.F("honor.summary", "Achievements {0}/{1}  -  Titles {2}/{3}  -  Frames {4}/{5}", honors, honorTotal,
                c.OwnedCount(CosmeticKind.Title), Count(CosmeticKind.Title), c.OwnedCount(CosmeticKind.Frame), Count(CosmeticKind.Frame));
            _view.SetCommander(_avatar(me != null ? me.AvatarId : 0), _art != null ? _art.Frame(c.EquippedFrame) : null, me != null ? me.DisplayName : T("social.profile.commander", "Commander"),
                title != null ? title.Name : string.Empty, title != null ? CosmeticCatalog.RarityColor(title.Rarity) : Color.white, summary);
            _view.SetTab(_tab, _missions != null ? _missions.CountClaimable(MissionCategory.Achievement) : (int?)null);
            _cards.Clear();
            if (_tab == HonorTab.Achievements) RenderAchievements();
            else RenderCosmetics(_tab == HonorTab.Titles ? CosmeticKind.Title : CosmeticKind.Frame);
            _view.SetCards(_cards, T, _resetScroll);
            _resetScroll = false;
        }

        private void RenderAchievements()
        {
            _view.SetCategory(_category, new[] { true, true, true, true, _social.IsEnabled });
            _view.SetHint(T("honor.hint.achievements", "Pin up to 3 server-verified achievements to your public profile."));
            if (_missions == null || !_missions.IsAvailable)
            {
                _view.SetState(T("honor.unavailable", "Achievements are unavailable right now."), false);
                return;
            }

            _view.SetState(null, false);
            _missions.GetMissions(MissionCategory.Achievement, _statuses);
            _pinOf.Clear();
            // ready to claim first, then in progress, then finished - stable within each group
            for (int pass = 0; pass < 3; pass++)
            {
                foreach (MissionStatus s in _statuses)
                {
                    int rank = s.State == MissionState.ReadyToClaim ? 0 : s.State == MissionState.Claimed && IsTopTier(s.Definition) ? 2 : 1;
                    if (rank != pass || !InCategory(s.Definition)) continue;
                    _cards.Add(Achievement(s));
                }
            }

            if (_cards.Count == 0) _view.SetState(T("honor.empty", "No achievements in this category yet."), false);
        }

        private AchievementCardModel Achievement(MissionStatus s)
        {
            MissionDefinition d = s.Definition;
            string group = string.IsNullOrEmpty(d.Group) ? d.Id : d.Group;
            bool hidden = d.Secret && s.State != MissionState.ReadyToClaim && s.State != MissionState.Claimed;
            int tier = Mathf.Clamp((int)d.Tier, 0, TierColors.Length - 1);
            var m = new AchievementCardModel
            {
                Key = d.Id,
                Icon = BadgeFor(group, d, s.State, hidden),
                Accent = TierColors[tier],
                Ribbon = d.Tier == MissionTier.None ? null : T("mission.tier." + (int)d.Tier, d.Tier.ToString().ToUpperInvariant()),
                Title = hidden ? T("missions.secret.title", "Secret Achievement") : T("mission." + d.Id + ".title", d.Title),
                Description = hidden ? T("missions.secret.desc", "Keep defending the galaxy to reveal it.") : Describe(d),
                Progress = hidden ? -1f : s.Progress01,
                ProgressText = hidden ? null : AlienDefense.UI.Missions.MissionCardView.FormatProgress(s.ShownProgress, s.Target),
                Reward = hidden ? null : RewardText(d),
                RewardCoins = hidden ? 0 : RewardAmount(d, ObjectiveRewardKind.Coins),
                RewardGems = hidden ? 0 : RewardAmount(d, ObjectiveRewardKind.Gems),
                RewardExtra = hidden ? null : RewardExtraText(d),
                Action = s.State == MissionState.ReadyToClaim ? AchievementCardAction.Claim : s.State == MissionState.Claimed ? AchievementCardAction.Claimed
                    : s.State == MissionState.Locked ? AchievementCardAction.Locked : AchievementCardAction.None,
                Busy = _busy == d.Id,
                Dimmed = s.State == MissionState.Locked || hidden
            };

            string pin = PinFor(d, group);
            if (pin != null)
            {
                _pinOf[d.Id] = pin;
                m.Pinned = Contains(_social.Cosmetics.Showcase, pin);
            }

            return m;
        }

        /// <summary>Missions rule: the tier's own badge once earned (ready / claimed), the Locked badge before - never implies ownership.</summary>
        private Sprite BadgeFor(string group, MissionDefinition d, MissionState state, bool hidden)
        {
            bool earned = state == MissionState.ReadyToClaim || state == MissionState.Claimed;
            MissionTier tier = !earned ? MissionTier.None : d.Tier == MissionTier.None ? MissionTier.Bronze : d.Tier;
            Sprite official = Badge?.Invoke(group, tier, hidden);
            return official != null ? official : _emblem(group);
        }

        /// <summary>Highest tier of this group the server verified (that is what the profile shows when pinned).</summary>
        private string PinFor(MissionDefinition d, string group)
        {
            CosmeticsService c = _social.Cosmetics;
            if (!c.IsLoaded) return null;
            if (d.Id == "a_first_victory") return c.IsBadgeVerified(d.Id) ? d.Id : null;
            for (int t = 4; t >= 1; t--)
            {
                string id = "a_" + group + "_" + t.ToString(CultureInfo.InvariantCulture);
                if (c.IsBadgeVerified(id)) return id;
            }

            return null;
        }

        private void RenderCosmetics(CosmeticKind kind)
        {
            CosmeticsService c = _social.Cosmetics;
            _view.SetCategory(_category, null);
            _view.SetHint(kind == CosmeticKind.Title
                ? T("honor.hint.titles", "Titles are unlocked by the Galactic server from your progress. Everyone sees your title.")
                : T("honor.hint.frames", "Frames are unlocked by the Galactic server from your progress. Everyone sees your frame."));
            if (!c.IsLoaded)
            {
                bool failed = c.LastError != SocialErrorCode.None && c.LastError != SocialErrorCode.OperationCancelled;
                _view.SetState(failed ? _text.ErrorFor(c.LastError) : T("honor.loading", "Loading your collection..."), !failed);
                return;
            }

            _view.SetState(null, false);
            CosmeticCatalog.Of(kind, _defs);
            PublicProfile me = _social.Profiles.Me;
            Sprite avatar = _avatar(me != null ? me.AvatarId : 0);
            foreach (CosmeticDefinition d in _defs)
            {
                bool owned = c.Owns(d.Id);
                bool equipped = kind == CosmeticKind.Title ? c.EquippedTitle == d.Id : c.EquippedFrame == d.Id;
                // bought in the Edit Profile collection: there is no progress to show (never a fake 0% bar)
                bool shopOnly = !owned && d.IsPurchasable && !d.Requirements.Contains(">=");
                float progress = owned ? 1f : CosmeticCatalog.Progress(d, c.Stats);
                _cards.Add(new AchievementCardModel
                {
                    Key = d.Id,
                    Icon = kind == CosmeticKind.Frame ? avatar : null,
                    Overlay = kind == CosmeticKind.Frame && _art != null ? _art.Frame(d.Id) : null,
                    PlateText = kind == CosmeticKind.Title ? d.Name : null,
                    Accent = CosmeticCatalog.RarityColor(d.Rarity),
                    Ribbon = T("honor.rarity." + (int)d.Rarity, CosmeticCatalog.RarityName(d.Rarity)),
                    Title = d.Name,
                    Description = d.IsDefault ? T("honor.default", "Owned by every commander") : shopOnly ? T("honor.collection", "Available in Collection") : d.Description,
                    Progress = owned || shopOnly || d.Requirements.Contains("rank>=") ? -1f : progress,
                    ProgressText = owned || shopOnly || d.Requirements.Contains("rank>=") ? null : Mathf.FloorToInt(progress * 100f) + "%",
                    Reward = owned ? T("honor.owned", "Unlocked") : null,
                    RewardExtra = owned ? T("honor.owned", "Unlocked") : null,
                    Action = equipped ? AchievementCardAction.Equipped : owned ? AchievementCardAction.Equip : AchievementCardAction.Locked,
                    Busy = _busy == d.Id,
                    Dimmed = !owned
                });
            }
        }

        // ------------------------------------------------------------------ actions

        private void HandleTab(HonorTab tab)
        {
            if (tab == _tab) return;
            _tab = tab;
            _resetScroll = true;
            _dirty = true;
            Tick();
        }

        private void HandleCategory(HonorCategory category)
        {
            if (category == _category) return;
            _category = category;
            _resetScroll = true;
            _dirty = true;
            Tick();
        }

        private void HandleAction(AchievementCardModel m)
        {
            if (_busy != null) return;
            if (m.Action == AchievementCardAction.Claim) Claim(m);
            else if (m.Action == AchievementCardAction.Equip) _ = EquipAsync(m);
        }

        private void Claim(AchievementCardModel m)
        {
            if (_missions == null) return;
            MissionClaimResult r = _missions.TryClaim(m.Key, _granted);
            if (r == MissionClaimResult.Success) _view.ShowMessage(T("honor.claimed", "Reward claimed!") + " " + Granted(), true);
            else _view.ShowMessage(T("honor.claimfail", "This reward cannot be claimed right now."), false);
            _dirty = true;
        }

        private async Task EquipAsync(AchievementCardModel m)
        {
            CosmeticDefinition d = CosmeticCatalog.Find(m.Key);
            if (d == null) return;
            _busy = d.Id;
            _dirty = true;
            SocialSession session = _social.Sessions.Current;
            SocialResult r = d.Kind == CosmeticKind.Title ? await _social.Cosmetics.EquipTitleAsync(d.Id) : await _social.Cosmetics.EquipFrameAsync(d.Id);
            if (session != _social.Sessions.Current) return;
            _busy = null;
            _dirty = true;
            _view.ShowMessage(r.Succeeded ? _text.F("honor.equipped", "{0} equipped!", d.Name) : _text.ErrorFor(r.Error, r.Reason), r.Succeeded);
        }

        private void HandlePin(AchievementCardModel m)
        {
            if (_busy != null || !_pinOf.TryGetValue(m.Key, out string pin)) return;
            var next = new List<string>(_social.Cosmetics.Showcase);
            if (next.Contains(pin)) next.Remove(pin);
            else
            {
                if (next.Count >= CosmeticCatalog.ShowcaseSize)
                {
                    _view.ShowMessage(T("honor.pinfull", "Your showcase is full (3). Unpin one first."), false);
                    return;
                }

                next.Add(pin);
            }

            _ = PinAsync(m.Key, next);
        }

        private async Task PinAsync(string key, List<string> showcase)
        {
            _busy = key;
            _dirty = true;
            SocialSession session = _social.Sessions.Current;
            SocialResult r = await _social.Cosmetics.SetShowcaseAsync(showcase);
            if (session != _social.Sessions.Current) return;
            _busy = null;
            _dirty = true;
            _view.ShowMessage(r.Succeeded ? T("honor.pinned", "Showcase updated.") : _text.ErrorFor(r.Error, r.Reason), r.Succeeded);
        }

        // ------------------------------------------------------------------ helpers

        private bool InCategory(MissionDefinition d)
        {
            string g = string.IsNullOrEmpty(d.Group) ? d.Id : d.Group;
            switch (_category)
            {
                case HonorCategory.Combat: return Array.IndexOf(Combat, g) >= 0;
                case HonorCategory.Campaign: return Array.IndexOf(Campaign, g) >= 0;
                case HonorCategory.BaseTech: return Array.IndexOf(BaseTech, g) >= 0;
                case HonorCategory.Social: return Array.IndexOf(SocialGroups, g) >= 0;
                default: return true;
            }
        }

        private bool IsTopTier(MissionDefinition d) => string.IsNullOrEmpty(d.Group) || _missions.CurrentTierOf(d.Group) == d;

        private string Describe(MissionDefinition d)
        {
            try
            {
                return _text.F("mission." + d.Id + ".desc", d.Description ?? string.Empty, d.Target, d.Param);
            }
            catch (FormatException)
            {
                return d.Description ?? string.Empty;
            }
        }

        private static int RewardAmount(MissionDefinition d, ObjectiveRewardKind kind)
        {
            int total = 0;
            foreach (ObjectiveRewardEntry e in d.Rewards)
            {
                if (e != null && e.Kind == kind && e.Amount > 0) total += e.Amount;
            }

            return total;
        }

        /// <summary>Everything except Coins / Gems (those get the official icons): items, the unlocked title or frame.</summary>
        private string RewardExtraText(MissionDefinition d)
        {
            var parts = new List<string>(2);
            foreach (ObjectiveRewardEntry e in d.Rewards)
            {
                if (e == null || e.Amount <= 0 || e.Kind == ObjectiveRewardKind.Coins || e.Kind == ObjectiveRewardKind.Gems) continue;
                parts.Add(_text.F("honor.reward.item", "{0} x{1}", ItemName(e.ItemId), e.Amount));
            }

            CosmeticDefinition unlock = CosmeticCatalog.RewardOfAchievement(d.Id);
            if (unlock != null) parts.Add(unlock.Kind == CosmeticKind.Title ? _text.F("honor.reward.title", "Title: {0}", unlock.Name) : _text.F("honor.reward.frame", "Frame: {0}", unlock.Name));
            return parts.Count == 0 ? null : string.Join("  -  ", parts);
        }

        private string RewardText(MissionDefinition d)
        {
            var parts = new List<string>(4);
            foreach (ObjectiveRewardEntry e in d.Rewards)
            {
                if (e == null || e.Amount <= 0) continue;
                switch (e.Kind)
                {
                    case ObjectiveRewardKind.Coins: parts.Add(_text.F("honor.reward.coins", "{0} Coins", e.Amount.ToString("N0"))); break;
                    case ObjectiveRewardKind.Gems: parts.Add(_text.F("honor.reward.gems", "{0} Gems", e.Amount.ToString("N0"))); break;
                    default: parts.Add(_text.F("honor.reward.item", "{0} x{1}", ItemName(e.ItemId), e.Amount)); break;
                }
            }

            CosmeticDefinition unlock = CosmeticCatalog.RewardOfAchievement(d.Id);
            if (unlock != null)
            {
                parts.Add(unlock.Kind == CosmeticKind.Title ? _text.F("honor.reward.title", "Title: {0}", unlock.Name) : _text.F("honor.reward.frame", "Frame: {0}", unlock.Name));
            }

            return parts.Count == 0 ? null : _text.T("honor.reward", "Reward:") + " " + string.Join("  -  ", parts);
        }

        private static string ItemName(string id)
        {
            if (string.IsNullOrEmpty(id)) return "Item";
            var words = id.Replace('_', ' ').Split(' ');
            for (int i = 0; i < words.Length; i++)
            {
                if (words[i].Length > 0) words[i] = char.ToUpperInvariant(words[i][0]) + words[i].Substring(1);
            }

            return string.Join(" ", words);
        }

        private string Granted()
        {
            var parts = new List<string>(_granted.Count);
            foreach (GrantedObjectiveReward g in _granted) parts.Add("+" + g.Amount.ToString("N0") + " " + GrantName(g));
            return string.Join("  ", parts);
        }

        private static string GrantName(GrantedObjectiveReward g) =>
            g.Kind == ObjectiveRewardKind.Coins ? "Gold" : g.Kind == ObjectiveRewardKind.Gems ? "Gems" : ItemName(g.ItemId);

        private int CountHonors(out int total)
        {
            total = 0;
            int done = 0;
            if (_missions == null || _missions.Catalog == null) return 0;
            foreach (MissionDefinition d in _missions.Catalog.Missions)
            {
                if (d == null || d.Category != MissionCategory.Achievement || !_missions.IsObjectiveAvailable(d.Objective)) continue;
                total++;
                MissionState s = _missions.GetStatus(d).State;
                if (s == MissionState.Claimed || s == MissionState.ReadyToClaim) done++;
            }

            return done;
        }

        private static int Count(CosmeticKind kind)
        {
            int n = 0;
            foreach (CosmeticDefinition d in CosmeticCatalog.All)
            {
                if (d.Kind == kind) n++;
            }

            return n;
        }

        private static bool Contains(IReadOnlyList<string> list, string id)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == id) return true;
            }

            return false;
        }
    }
}
