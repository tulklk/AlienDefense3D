using System;
using System.Threading.Tasks;
using AlienDefense.Core;
using AlienDefense.LiveOps;
using UnityEngine;

namespace AlienDefense.UI.LiveOps
{
    /// <summary>Season + Battle Pass (galactic_arena): season name, server-time countdown, tier + Season XP progress, the free reward track
    /// (LOCKED / CLAIM / CLAIMED), CLAIM ALL, and how Season XP is earned. The premium track is shown only when enabled AND owned: today it is
    /// disabled (no purchase verification), so no purchase button or price is ever displayed.</summary>
    public sealed class SeasonPassPresenter : MonoBehaviour
    {
        [SerializeField] private Phase5PanelView _view;
        [SerializeField] private Sprite _passIcon;
        [SerializeField] private Sprite _coinIcon;
        [SerializeField] private Sprite _gemIcon;

        private readonly Phase5Row _row = new Phase5Row();
        private ApplicationServices _services;
        private ArenaService _arena;
        private int _tab;
        private bool _busy;

        public bool IsAvailable => _arena != null && _view != null;
        public bool IsOpen => _view != null && _view.IsOpen;

        /// <summary>Raised after rewards were added (HUD refresh).</summary>
        public event Action RewardsGranted;

        public void Initialize(ApplicationServices services)
        {
            _services = services;
            _arena = services?.LiveOps != null ? services.LiveOps.Arena : null;
            if (_view == null) return;
            _view.SetOpen(false);
            if (_arena == null) return;
            _view.CloseClicked += Close;
            _view.RetryClicked += () => _ = ReloadAsync();
            _view.TabClicked += t => { _tab = t; Render(); };
            _view.FooterClicked += HandleFooter;
            _view.RowPrimary += HandlePrimary;
            _arena.GrantsApplied += _ => RewardsGranted?.Invoke();
        }

        public void Open()
        {
            if (!IsAvailable) return;
            _tab = 0;
            _view.SetTitle(T("pass.title", "SEASON PASS"));
            _view.SetOpen(true);
            Render();
            _ = ReloadAsync();
        }

        public void Close() => _view?.SetOpen(false);

        public bool TryHandleBack()
        {
            if (_view == null || !_view.IsOpen) return false;
            Close();
            return true;
        }

        private async Task ReloadAsync()
        {
            _view.SetStatus(T("pass.loading", "Loading the season..."), true, false);
            bool ok = await _arena.RefreshSeasonAsync();
            if (this == null) return;
            _view.SetStatus(ok ? null : T("pass.offline", "The Season Pass needs a connection. Try again."), false, !ok);
            Render();
        }

        private SeasonDto Current()
        {
            SeasonStateDto s = _arena.Season;
            if (s == null) return null;
            foreach (SeasonDto x in s.seasons) if (x.state == "active") return x;
            foreach (SeasonDto x in s.seasons) if (x.state == "claimable") return x;
            return null;
        }

        private void Render()
        {
            if (_view == null || !_view.IsOpen) return;
            _view.SetTabs(new[] { T("pass.tab.rewards", "REWARDS"), T("pass.tab.earn", "HOW TO EARN") }, _tab);
            _view.SetInput(false, null, null);
            for (int i = 0; i < 3; i++) _view.SetFooter(i, null, false);
            _view.BeginList();
            SeasonDto s = Current();
            if (s == null)
            {
                _view.SetHeader(_passIcon, T("pass.none", "NO ACTIVE SEASON"), _arena.Season != null ? T("pass.none.sub", "The next season starts soon.") : string.Empty, -1f, null);
                _view.EndList();
                return;
            }

            long end = s.state == "active" ? s.endsAt : s.claimDeadline;
            string when = (s.state == "active" ? T("pass.ends", "Season ends in") : T("pass.claimuntil", "Claim rewards within")) + " " + Span(end);
            int span = Mathf.Max(1, s.nextTierXp - s.tierStartXp);
            float progress = s.tier >= s.tiers ? 1f : Mathf.Clamp01((float)(s.xp - s.tierStartXp) / span);
            _view.SetHeader(_passIcon, s.name, when + "  -  " + T("pass.tier", "TIER") + " " + s.tier + "/" + s.tiers, progress,
                s.tier >= s.tiers ? T("pass.max", "MAX TIER") : (s.xp - s.tierStartXp).ToString("N0") + " / " + span.ToString("N0") + " XP");
            if (_tab == 0)
            {
                int claimable = 0;
                foreach (PassTierDto t in s.track)
                {
                    bool reached = s.tier >= t.tier;
                    if (reached && !t.freeClaimed) claimable++;
                    string state = t.freeClaimed ? T("pass.claimed", "CLAIMED") : reached ? T("pass.claim", "CLAIM") : T("pass.locked", "LOCKED");
                    _row.Key = "tier:" + t.tier;
                    _row.Icon = t.free.gems > 0 ? _gemIcon : _coinIcon;
                    _row.Title = T("pass.tier", "TIER") + " " + t.tier;
                    _row.Subtitle = ClanCenterPresenter.RewardText(t.free.coins, t.free.gems, t.free.xp);
                    _row.Value = t.xp.ToString("N0") + " XP";
                    _row.Primary = state;
                    _row.PrimaryEnabled = reached && !t.freeClaimed && !_busy;
                    _row.Secondary = null;
                    _row.Progress = -1f;
                    _row.Highlight = reached && !t.freeClaimed;
                    _view.AddRow(_row);
                }

                if (!s.premiumEnabled) Note(T("pass.premium.off", "Premium track: not available in this version."));
                _view.SetFooter(1, T("pass.claimall", "CLAIM ALL") + (claimable > 0 ? " (" + claimable + ")" : ""), claimable > 0 && !_busy);
            }
            else
            {
                _view.AddSection(T("pass.earn", "SEASON XP"));
                Note(T("pass.earn.events", "Event battles: 40-300 XP each (more for victories and Boss Hunts)."));
                Note(T("pass.earn.clan", "Clan Boss attacks and clan mission rewards."));
                Note(T("pass.earn.arena", "Arena battles against commanders or AI drones (not Friends Challenge)."));
                Note(T("pass.earn.campaign", "Campaign victories (daily limit)."));
                Note(T("pass.earn.missions", "Daily and weekly mission rewards (daily limit)."));
            }

            _view.EndList();
        }

        private void Note(string text)
        {
            _row.Key = "note"; _row.Icon = null; _row.Title = text; _row.Subtitle = null; _row.Value = null; _row.Primary = null; _row.Secondary = null; _row.Progress = -1f; _row.Highlight = false;
            _view.AddRow(_row);
        }

        private void HandleFooter(int index)
        {
            SeasonDto s = Current();
            if (s != null && index == 1) _ = ClaimAsync(s.id, 0, true);
        }

        private void HandlePrimary(string key)
        {
            SeasonDto s = Current();
            if (s == null || _busy || key == null || !key.StartsWith("tier:", StringComparison.Ordinal)) return;
            if (int.TryParse(key.Substring(5), out int tier)) _ = ClaimAsync(s.id, tier, false);
        }

        private async Task ClaimAsync(string seasonId, int tier, bool all)
        {
            _busy = true;
            _view.SetStatus(T("pass.claiming", "Claiming..."), true, false);
            Render();
            PassClaimDto r = await _arena.ClaimPassAsync(seasonId, tier, all);
            _busy = false;
            if (this == null) return;
            _view.SetStatus(r != null ? T("pass.received", "Received") + ": " + ClanCenterPresenter.RewardText(r.grant.coins, r.grant.gems, r.grant.xp) + (r.partial ? "  (" + T("pass.partial", "some tiers were already claimed") + ")" : "")
                : T("clan.err.generic", "Something went wrong. Try again."), false, false);
            Render();
        }

        private string Span(long ms)
        {
            TimeSpan t = _services?.LiveOps != null ? _services.LiveOps.Clock.Until(ms) : TimeSpan.Zero;
            return t <= TimeSpan.Zero ? "0m" : AlienDefense.UI.Missions.MissionsPresenter.FormatSpan(t);
        }

        private string T(string key, string fallback) => _services?.Localization == null ? fallback : _services.Localization.Get(key, fallback);
    }
}
