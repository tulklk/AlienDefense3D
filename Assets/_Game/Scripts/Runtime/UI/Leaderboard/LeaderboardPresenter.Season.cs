using System;
using System.Collections.Generic;
using AlienDefense.Core;
using AlienDefense.Leaderboards;
using AlienDefense.Online.Friends;
using AlienDefense.Online.Identity;
using AlienDefense.Online.Leaderboards;
using UnityEngine;

namespace AlienDefense.UI.Leaderboard
{
    /// <summary>Galactic Season extras of the rankings screen: GALACTIC SEASON REWARDS, GALACTIC LEGACY ARCHIVE,
    /// ALIEN COMMANDER DOSSIER and the GALACTIC RANK ASCENSION popup. Data comes from the server only (season answer,
    /// season board page, season_rewards entitlements, verified friends); nothing is invented for missing backends.</summary>
    public sealed partial class LeaderboardPresenter
    {
        private static readonly Color HoloColor = new Color(0.19f, 0.86f, 1f, 1f);
        private static readonly Color GoldColor = new Color(1f, 0.83f, 0.36f, 1f);
        private static readonly Color PlasmaColor = new Color(0.67f, 0.4f, 1f, 1f);
        private static readonly Color AlienGreen = new Color(0.22f, 0.95f, 0.32f, 1f);

        private SeasonRewardsService _seasonRewards;
        private SeasonPromotionService _promotions;
        private PromotionEvent _pendingPromotion;
        private bool _hasPendingPromotion;
        private int _rewardsRequest;

        private void InitializeSeasonExtras(ApplicationServices services)
        {
            _seasonRewards = services != null ? services.SeasonRewards : null;
            _promotions = new SeasonPromotionService(new PlayerPrefsPromotionStore());
            _view.SetSeasonButtonsVisible(false);
            _view.SeasonRewardsClicked += OpenRewards;
            _view.SeasonHistoryClicked += OpenHistory;
            if (_view.RewardsSheet != null) _view.RewardsSheet.CloseClicked += () => _view.RewardsSheet.Hide();
            if (_view.HistorySheet != null) _view.HistorySheet.CloseClicked += () => _view.HistorySheet.Hide();
            if (_view.DossierSheet != null) _view.DossierSheet.CloseClicked += () => _view.DossierSheet.Hide();
            if (_view.Promotion != null) _view.Promotion.Closed += HandlePromotionClosed;
            _view.SeasonRanksToggled += HandleSeasonRanksToggled;
            _settings = services != null ? services.SettingsService : null;
            ApplyMotion();
            if (_settings != null) _settings.SettingsChanged += HandleSettingsChanged;
        }

        private AlienDefense.Settings.SettingsService _settings;

        private void HandleSettingsChanged(AlienDefense.Save.GameSettings settings) => ApplyMotion();

        /// <summary>Settings > Reduced motion for the season sheets and the ascension popup.</summary>
        private void ApplyMotion()
        {
            bool reduced = _settings != null && _settings.Current.ReducedMotion;
            _view.ReducedMotion = reduced; // podiums, record lists, trophy ring, season ranks gallery
            if (_view.RewardsSheet != null) _view.RewardsSheet.ReducedMotion = reduced;
            if (_view.HistorySheet != null) _view.HistorySheet.ReducedMotion = reduced;
            if (_view.DossierSheet != null) _view.DossierSheet.ReducedMotion = reduced;
            if (_view.Promotion != null) _view.Promotion.ReducedMotion = reduced;
        }

        private void DetachSeasonExtras()
        {
            if (_settings != null) _settings.SettingsChanged -= HandleSettingsChanged;
        }

        // ------------------------------------------------------------------ season page (hero + SEASON RANKS gallery)
        private SeasonScreenState _seasonState;
        private SeasonInfo? _seasonAnswer;

        /// <summary>Live season: RANKS / BOARD toggle on the Season tab.</summary>
        private void HandleSeasonRanksToggled()
        {
            bool show = !_view.SeasonTiersShown;
            _view.SetSeasonTiersShown(show);
            if (show) BindSeasonPage(true);
        }

        /// <summary>Hero + tier cards from the SERVER season answer and LeaderboardConfig only. The player's standing is
        /// used only while a season is live (season score from the server, rank from the season board).</summary>
        private void BindSeasonPage(bool playEntrance)
        {
            SeasonTierGalleryView gallery = _view.SeasonGallery;
            if (gallery == null) return;
            bool live = _seasonState == SeasonScreenState.Active || _seasonState == SeasonScreenState.Closing;
            SeasonStanding? standing = live && _season.HasValue ? StandingFor(_player) : (SeasonStanding?)null;
            gallery.SetHero(SeasonScreenModel.Hero(_seasonState, _seasonAnswer, DateTime.UtcNow, standing));
            LeaderboardConfig c = _service.Config;
            gallery.SetSectionTitle(_seasonState == SeasonScreenState.ComingSoon && ShowProposedTags ? T("season.ranks.proposed", "SEASON RANKS  -  PROPOSED") : T("season.ranks", "SEASON RANKS"));
            gallery.SetTiers(SeasonScreenModel.Tiers(c != null ? c.SeasonTierThresholds : null, c != null ? c.EliteMinScore : 0, c != null ? c.LegendMinScore : 0, standing),
                playEntrance);
        }

        private string SeasonConnectionLine(SeasonScreenState state)
        {
            switch (state)
            {
                case SeasonScreenState.ComingSoon: return T("rank.status.season", "GALACTIC SEASONS  -  COMING SOON");
                case SeasonScreenState.Offline: return T("rank.status.season.offline", "OFFLINE  -  GALACTIC SEASONS");
                case SeasonScreenState.Upcoming: return T("rank.status.season.upcoming", "GALACTIC SEASON  -  UPCOMING");
                case SeasonScreenState.Finalizing: return T("rank.status.season.finalizing", "GALACTIC SEASON  -  FINALIZING");
                case SeasonScreenState.Archived: return T("rank.status.season.ended", "GALACTIC SEASON  -  ENDED");
                default: return T("rank.status.season.unavailable", "GALACTIC SEASONS  -  UNAVAILABLE");
            }
        }

        private string Environment => _auth != null ? _auth.EnvironmentName : null;
        private string PlayerKey => _auth != null && _auth.IsAuthorized ? _auth.PlayerId : null;

        // ------------------------------------------------------------------ tiers / promotion
        private SeasonStanding StandingFor(LeaderboardEntry me)
        {
            int score = me != null && me.Rank > 0 ? me.Score : (_season.HasValue ? _season.Value.Score : 0);
            int rank = me != null ? me.Rank : 0;
            LeaderboardConfig c = _service.Config;
            bool final = _season.HasValue && _season.Value.PhaseAt(DateTime.UtcNow) == SeasonPhase.Archived;
            return SeasonRules.Resolve(score, rank, c != null ? c.SeasonTierThresholds : null, c != null ? c.EliteMinScore : int.MaxValue,
                c != null ? c.LegendMinScore : int.MaxValue, final);
        }

        private void CheckPromotion(LeaderboardEntry me)
        {
            if (_view.Promotion == null || !_season.HasValue || _view.Promotion.IsOpen) return;
            SeasonStanding standing = StandingFor(me);
            if (!_promotions.TryDetect(Environment, PlayerKey, _season.Value.SeasonId, standing, me != null, out PromotionEvent p)) return;
            _pendingPromotion = p;
            _hasPendingPromotion = true;
            _view.Promotion.Show(
                T("promo.caption", "RANK PROMOTED"),
                TierName(p.To).ToUpperInvariant(),
                TierColor(p.To),
                p.From == SeasonRankTier.Unranked ? T("promo.first", "YOUR FIRST GALACTIC RANK") : TierName(p.From) + "  >  " + TierName(p.To),
                F("promo.score", "SEASON SCORE  {0:N0}", p.Score),
                p.Provisional ? T("promo.provisional", "YOUR GALACTIC POWER HAS INCREASED  -  provisional until the season is final")
                    : T("promo.final", "YOUR GALACTIC POWER HAS INCREASED"),
                (int)p.To);
        }

        private void HandlePromotionClosed()
        {
            if (!_hasPendingPromotion) return;
            _hasPendingPromotion = false;
            if (PlayerKey != null) _promotions.Acknowledge(Environment, PlayerKey, _pendingPromotion);
        }

        private string TierName(SeasonRankTier tier) => T("season.tier." + (int)tier, SeasonRules.DisplayName(tier));

        private static Color TierColor(SeasonRankTier tier)
        {
            switch (tier)
            {
                case SeasonRankTier.CosmicLegend: return GoldColor;
                case SeasonRankTier.GalacticElite: return PlasmaColor;
                case SeasonRankTier.Diamond: return HoloColor;
                case SeasonRankTier.Gold: return GoldColor;
                default: return AlienGreen;
            }
        }

        // ------------------------------------------------------------------ rewards
        private async void OpenRewards()
        {
            GalacticSheetView sheet = _view.RewardsSheet;
            if (sheet == null || !_season.HasValue) return;
            sheet.Show(T("rewards.title", "GALACTIC SEASON REWARDS"), F("rewards.subtitle", "SEASON {0}  -  COSMIC DOMINION", _season.Value.SeasonId));
            SeasonStanding standing = StandingFor(_player);
            int toNext = SeasonRules.PointsToNextTier(standing.Score, _service.Config != null ? _service.Config.SeasonTierThresholds : null);
            float progress = ProgressToNext(standing.Score);
            sheet.SetBanner(TierName(standing.Display).ToUpperInvariant(),
                F("rewards.banner", "{0:N0} pts  -  {1}", standing.Score, toNext > 0 ? F("season.tonext.short", "{0:N0} to next tier", toNext) : T("rewards.top", "top point tier reached")),
                progress, TierColor(standing.Display));
            sheet.SetRows(Array.Empty<AllianceRowModel>());
            sheet.SetEmpty(null);
            if (_seasonRewards == null)
            {
                sheet.SetStatus(T("rewards.offline", "Season rewards are not active in this build."), EmptyColor);
                return;
            }

            sheet.SetStatus(T("rewards.loading", "SYNCING WITH GALACTIC COMMAND..."), SyncingColor);
            int request = ++_rewardsRequest;
            SeasonRewardsAnswer answer = await _seasonRewards.ListAsync();
            if (_destroyed || request != _rewardsRequest || !sheet.IsOpen) return; // closed / reopened meanwhile
            BindRewards(sheet, answer);
        }

        private float ProgressToNext(int score)
        {
            IReadOnlyList<int> t = _service.Config != null ? _service.Config.SeasonTierThresholds : null;
            if (t == null || t.Count == 0) return -1f;
            int prev = 0;
            for (int i = 0; i < t.Count; i++)
            {
                if (score < t[i]) return (score - prev) / (float)Math.Max(1, t[i] - prev);
                prev = t[i];
            }

            return 1f;
        }

        private void BindRewards(GalacticSheetView sheet, SeasonRewardsAnswer answer)
        {
            var rows = new List<AllianceRowModel>();
            if (answer == null || answer.status != "ok")
            {
                sheet.SetStatus(answer != null && answer.status == "disabled" ? T("rewards.disabled", "Season rewards are not open yet.")
                    : T("rewards.error", "Galactic Command is not reachable - try again later."), EmptyColor);
                sheet.SetRows(rows);
                return;
            }

            // Finalized seasons with entitlements (claim buttons only where the SERVER allows claims).
            if (answer.seasons != null)
            {
                foreach (RewardSeasonDto s in answer.seasons)
                {
                    if (s == null) continue;
                    rows.Add(new AllianceRowModel(F("rewards.season.header", "SEASON {0}  -  FINAL RANK {1}  -  {2:N0} PTS", s.seasonId,
                        s.rank > 0 ? "#" + s.rank.ToString("N0") : "-", s.score), null, true));
                    if (s.entitlements == null || s.entitlements.Count == 0)
                    {
                        rows.Add(new AllianceRowModel(T("rewards.none", "No reward earned"), T("rewards.none.detail", "Reach Bronze Commander (1,000 pts) to earn season rewards.")));
                        continue;
                    }

                    foreach (RewardEntitlementDto e in s.entitlements)
                    {
                        if (e == null) continue;
                        string id = e.entitlementId;
                        bool canClaim = answer.claimEnabled && e.claimStatus == "eligible";
                        bool canRecover = answer.claimEnabled && e.claimStatus == "other_device";
                        string state = e.claimStatus == "delivered" ? T("rewards.state.claimed", "CLAIMED")
                            : e.claimStatus == "claimed" ? T("rewards.state.pending", "DELIVERY PENDING")
                            : e.claimStatus == "other_device" ? T("rewards.state.otherdevice", "CLAIMED ON ANOTHER DEVICE")
                            : e.claimStatus == "recovery_pending" ? T("rewards.state.recovery", "RECOVERY REQUESTED - SUPPORT WILL CHECK")
                            : T("rewards.state.ready", "READY");
                        rows.Add(new AllianceRowModel(RewardTitle(e.kind, e.tier), Amounts(e.coins, e.gems) + "  -  " + state, false,
                            canClaim ? T("rewards.claim", "CLAIM") : canRecover ? T("rewards.recover", "LOST DEVICE?") : null,
                            canClaim ? (Action)(() => Claim(id)) : canRecover ? (Action)(() => RequestRecovery(id)) : null));
                    }
                }
            }

            // Preview of the reward track (values from the server definitions; marked as a preview while claims are off).
            rows.Add(new AllianceRowModel(answer.claimEnabled ? T("rewards.track", "REWARD TRACK") : T("rewards.preview", "REWARD TRACK  -  PREVIEW (NOT ACTIVE YET)"), null, true));
            if (answer.definitions != null)
            {
                foreach (RewardDefinitionDto d in answer.definitions)
                {
                    if (d != null) rows.Add(new AllianceRowModel(RewardTitle(d.kind, d.tier), Amounts(d.coins, d.gems)));
                }
            }

            sheet.SetRows(rows);
            sheet.SetStatus(answer.claimEnabled ? T("rewards.rule", "Rewards unlock when a season is final (end + 6 h). Each reward can be claimed once.")
                : T("rewards.notactive", "Preview only - season rewards are not active yet. Nothing can be claimed."), answer.claimEnabled ? AlienGreen : EmptyColor);
        }

        private async void Claim(string entitlementId)
        {
            GalacticSheetView sheet = _view.RewardsSheet;
            if (_seasonRewards == null || sheet == null) return;
            sheet.SetStatus(T("rewards.claiming", "CLAIMING..."), SyncingColor);
            RewardClaimOutcome outcome = await _seasonRewards.ClaimAsync(entitlementId);
            if (_destroyed || !sheet.IsOpen) return;
            string text;
            Color color;
            switch (outcome)
            {
                case RewardClaimOutcome.Granted: text = T("rewards.granted", "REWARD RECEIVED!"); color = AlienGreen; break;
                case RewardClaimOutcome.AlreadyReceived: text = T("rewards.already", "Already received."); color = SyncingColor; break;
                case RewardClaimOutcome.PendingOtherDevice: text = T("rewards.otherdevice", "Being delivered on another device - try again later."); color = EmptyColor; break;
                case RewardClaimOutcome.AccountChanged: text = T("rewards.account", "Your account changed - nothing was claimed."); color = DisconnectedColor; break;
                default: text = T("rewards.failed", "Claim failed - nothing was lost, try again."); color = DisconnectedColor; break;
            }

            SeasonRewardsAnswer refreshed = await _seasonRewards.ListAsync();
            if (_destroyed || !sheet.IsOpen) return;
            BindRewards(sheet, refreshed);
            sheet.SetStatus(text, color);
        }

        /// <summary>Lost device flow: confirm, then record a recovery request (never re-binds by itself).</summary>
        private void RequestRecovery(string entitlementId)
        {
            GalacticSheetView sheet = _view.RewardsSheet;
            if (_seasonRewards == null || sheet == null) return;
            sheet.Confirm(T("rewards.recover.confirm", "This reward was claimed on another device. If that device is lost, ask support to move it here. It can only be delivered once."),
                async () =>
                {
                    bool ok = await _seasonRewards.RequestRecoveryAsync(entitlementId);
                    if (_destroyed || !sheet.IsOpen) return;
                    BindRewards(sheet, await _seasonRewards.ListAsync());
                    sheet.SetStatus(ok ? T("rewards.recover.sent", "Recovery requested. Support will verify and move the reward.") : T("rewards.failed", "Claim failed - nothing was lost, try again."),
                        ok ? SyncingColor : DisconnectedColor);
                });
        }

        private string RewardTitle(string kind, string tier)
        {
            switch (kind + ":" + tier)
            {
                case "placement:legend": return TierName(SeasonRankTier.CosmicLegend) + "  (Top 10)";
                case "placement:elite": return TierName(SeasonRankTier.GalacticElite) + "  (Top 100)";
                case "tier:bronze": return TierName(SeasonRankTier.Bronze);
                case "tier:silver": return TierName(SeasonRankTier.Silver);
                case "tier:gold": return TierName(SeasonRankTier.Gold);
                case "tier:platinum": return TierName(SeasonRankTier.Platinum);
                case "tier:diamond": return TierName(SeasonRankTier.Diamond);
                default: return tier ?? "-";
            }
        }

        private string Amounts(int coins, int gems) =>
            gems > 0 ? F("rewards.amount2", "{0:N0} coins  +  {1:N0} gems", coins, gems) : F("rewards.amount1", "{0:N0} coins", coins);

        // ------------------------------------------------------------------ history
        private void OpenHistory()
        {
            GalacticSheetView sheet = _view.HistorySheet;
            if (sheet == null || !_season.HasValue) return;
            SeasonInfo s = _season.Value;
            sheet.Show(T("legacy.title", "GALACTIC LEGACY ARCHIVE"), T("legacy.subtitle", "YOUR PAST SEASONS"));
            sheet.SetBanner(F("legacy.current", "SEASON {0} IN PROGRESS", s.SeasonId),
                F("legacy.dates", "{0:dd MMM yyyy} - {1:dd MMM yyyy} (UTC)", s.StartUtc.ToUniversalTime(), s.EndUtc.ToUniversalTime()), -1f, HoloColor);
            var rows = new List<AllianceRowModel>();
            LeaderboardConfig c = _service.Config;
            foreach (SeasonHistoryRecord h in s.History)
            {
                SeasonStanding st = SeasonRules.Resolve(h.Score, h.Rank, c != null ? c.SeasonTierThresholds : null,
                    c != null ? c.EliteMinScore : int.MaxValue, c != null ? c.LegendMinScore : int.MaxValue, h.Finalized);
                rows.Add(new AllianceRowModel(F("legacy.row", "SEASON {0}  -  {1}", h.SeasonId, TierName(st.Display)),
                    F("legacy.row.detail", "Final rank {0}  -  {1:N0} pts  -  {2}", h.Rank > 0 ? "#" + h.Rank.ToString("N0") : "-", h.Score,
                        h.Finalized ? T("legacy.archived", "archived") : T("legacy.finalizing", "finalizing"))));
            }

            sheet.SetRows(rows);
            sheet.SetEmpty(rows.Count == 0 ? T("legacy.empty", "No finished season yet. Your first season result will be archived here.") : null);
            sheet.SetStatus(T("legacy.rule", "Season boards are never reset - each finished season stays here as its archive."), SubTextColor);
        }

        private static readonly Color SubTextColor = new Color(0.72f, 0.84f, 0.91f, 1f);

        // ------------------------------------------------------------------ dossier
        /// <summary>ALIEN COMMANDER DOSSIER of an ally (FRIENDS tab). Public data only: name, tag, the score on the
        /// board being viewed and its rank inside the alliance. No email, no ids, no private save data; fields without a
        /// public backend say so.</summary>
        private void OpenDossier(LeaderboardEntry entry)
        {
            GalacticSheetView sheet = _view.DossierSheet;
            if (sheet == null || entry == null || _friendsService == null) return;
            FriendEntry ally = FindAlly(entry.PublicId);
            if (ally.MemberId == null) return; // not a verified ally (anymore): no dossier
            string memberId = ally.MemberId;
            string name = CommanderNamePolicy.SafeDisplayName(ally.FullName, memberId);
            sheet.Show(T("dossier.title", "ALIEN COMMANDER DOSSIER"), name);
            bool scored = entry.Rank > 0;
            string board = _friendsSeason ? T("dossier.board.season", "SEASON SCORE") : T("dossier.board.alltime", "ALL-TIME SCORE");
            sheet.SetBanner(scored ? entry.Score.ToString("N0") : "-", board + (scored ? "  -  " + F("dossier.rank", "#{0} in your alliance", entry.Rank) : "  -  " + T("dossier.noscore", "no score yet")), -1f, GoldColor);
            var rows = new List<AllianceRowModel>
            {
                new AllianceRowModel(T("dossier.id", "COMMANDER TAG"), entry.PublicId ?? "-"),
                new AllianceRowModel(T("dossier.status", "STATUS"), T("dossier.ally", "Galactic Ally")),
            };
            if (_friendsSeason && scored)
            {
                SeasonStanding st = SeasonRules.Resolve(entry.Score, 0, _service.Config != null ? _service.Config.SeasonTierThresholds : null, int.MaxValue, int.MaxValue, false);
                rows.Add(new AllianceRowModel(T("dossier.tier", "SEASON TIER"), TierName(st.Display)));
            }

            rows.Add(new AllianceRowModel(T("dossier.private", "CAMPAIGN & BADGES"), T("dossier.private.detail", "Not shared - only public rankings are visible.")));
            rows.Add(new AllianceRowModel(T("dossier.actions", "ALLIANCE ACTIONS"), null, false,
                T("alliance.remove", "REMOVE"), () => sheet.Confirm(F("alliance.confirm.remove", "Remove {0} from your alliance?", name), () => RunAllyAction(sheet, memberId, false)),
                T("alliance.block", "BLOCK"), () => sheet.Confirm(F("alliance.confirm.block", "Block {0}? They will be removed and cannot send you requests.", name), () => RunAllyAction(sheet, memberId, true))));
            sheet.SetRows(rows);
            sheet.SetEmpty(null);
            sheet.SetStatus(string.Empty, SubTextColor);
        }

        private FriendEntry FindAlly(string publicTag)
        {
            if (string.IsNullOrEmpty(publicTag)) return default;
            IReadOnlyList<FriendEntry> friends = _friendsService.Friends;
            for (int i = 0; i < friends.Count; i++)
            {
                if (!string.IsNullOrEmpty(friends[i].MemberId) && CommanderAlias.Tag(friends[i].MemberId) == publicTag) return friends[i];
            }

            return default;
        }

        private async void RunAllyAction(GalacticSheetView sheet, string memberId, bool block)
        {
            sheet.SetStatus(T("alliance.working", "WORKING..."), SyncingColor);
            FriendActionResult result = block ? await _friendsService.BlockAsync(memberId) : await _friendsService.RemoveAsync(memberId);
            if (_destroyed) return;
            if (result.Succeeded)
            {
                sheet.Hide();
                if (_view.IsOpen && _category == LeaderboardCategory.Friends) Load(true); // drop the stale ally row (cache invalidated by force)
            }
            else if (sheet.IsOpen)
            {
                sheet.SetStatus(result.Message, DisconnectedColor);
            }
        }
    }
}
