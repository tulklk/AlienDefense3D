using System;
using System.Collections.Generic;
using System.Globalization;
using AlienDefense.Core;
using AlienDefense.Mail;
using AlienDefense.Meta;
using AlienDefense.Shop;
using AlienDefense.UI.MainMenu;
using AlienDefense.UI.Shop;
using DG.Tweening;
using UnityEngine;

namespace AlienDefense.UI.Mail
{
    /// <summary>Galactic Mail Center screen: shortcut badge, inbox (All / Unread / Rewards), detail with previous / next,
    /// claim, Read &amp; Claim All, delete, Delete All Read, expiry countdown and the dialogs. Wiring and display only -
    /// every rule lives in MailService. Initialized by MainMenuPresenter with the scene's ApplicationServices.</summary>
    public sealed class MailCenterPresenter : MonoBehaviour
    {
        [SerializeField] private MailCenterView _view;
        [SerializeField] private MailShortcutView _shortcut;
        [SerializeField] private MenuShellPresenter _menuShell;

        [SerializeField, Tooltip("Optional: plays the confirmed Coins / Gems / XP into the TopHUD when the mailbox closes.")]
        private MainMenuRewardFlyPresenter _rewardFly;

        [SerializeField, Min(5), Tooltip("Cards shown per page; 'Show more' adds the next page.")]
        private int _pageSize = 30;

        private ApplicationServices _services;
        private MailService _mail;
        private MailFilter _filter = MailFilter.All;
        private readonly List<MailEntry> _visible = new List<MailEntry>();
        private readonly List<MailCardView> _cards = new List<MailCardView>();
        private readonly List<ShopRewardIconView> _rewardTiles = new List<ShopRewardIconView>();
        private readonly List<ShopRewardIconView> _summaryTiles = new List<ShopRewardIconView>();
        private string _detailId;
        private bool _busy;
        private bool _open;
        private float _tick;
        private Action _confirmAction;
        private Sequence _openTween;
        private Tween _toastTween;
        private int _shown;
        private MetaItemCatalog _items;
        private MailArtSlots _art; // artwork slots added once to the built screen (MailArtworkBinder)

        /// <summary>Rewards confirmed while the mailbox was open (coins / gems / XP only - what the TopHUD fly can show).</summary>
        private readonly List<AlienDefense.Progression.VictoryReward> _confirmedForFly = new List<AlienDefense.Progression.VictoryReward>();

        public bool IsOpen => _open;

        public void Initialize(ApplicationServices services)
        {
            _services = services;
            Initialize(services != null ? services.Mail : null, services != null ? services.MetaItems : null);
        }

        /// <summary>Wiring without the whole services bundle (PlayMode tests build the view in code).</summary>
        public void Initialize(MailService mail, MetaItemCatalog items)
        {
            _mail = mail;
            _items = items;
            if (_shortcut != null)
            {
                _shortcut.gameObject.SetActive(_mail != null);
                _shortcut.Clicked -= Open;
                _shortcut.Clicked += Open;
            }

            if (_mail == null || _view == null)
            {
                return;
            }

            _mail.Changed -= HandleChanged;
            _mail.Changed += HandleChanged;
            Wire();
            if (_art == null && _mail.Catalog != null) _art = MailArtworkBinder.ApplyView(_view, _mail.Catalog.StatusArt);
            _view.gameObject.SetActive(false);
            _mail.Rebuild();
            if (_mail.IsOnline) Run(_mail.RefreshOnlineAsync());
            RefreshShortcut();
        }

        private bool _wired;

        private void Wire()
        {
            if (_wired) return;
            _wired = true;
            MailCenterView v = _view;
            v.CloseButton?.onClick.AddListener(Close);
            v.BackButton?.onClick.AddListener(Close);
            v.RefreshButton?.onClick.AddListener(() => { Run(RefreshAsync()); });
            for (int i = 0; i < v.TabButtons.Length; i++)
            {
                var filter = (MailFilter)i;
                v.TabButtons[i]?.onClick.AddListener(() => SelectFilter(filter));
            }

            v.DeleteAllReadButton?.onClick.AddListener(AskDeleteAllRead);
            v.ClaimAllButton?.onClick.AddListener(() => { Run(ClaimAllAsync()); });
            v.DetailBackButton?.onClick.AddListener(ShowInbox);
            v.DeleteButton?.onClick.AddListener(AskDeleteCurrent);
            v.ClaimButton?.onClick.AddListener(() => { Run(ClaimCurrentAsync()); });
            v.PrevButton?.onClick.AddListener(() => Step(-1));
            v.NextButton?.onClick.AddListener(() => Step(1));
            v.ExpiryInfoButton?.onClick.AddListener(() => ShowToast("Rewards must be claimed before the mail expires. Expired mail can no longer be claimed."));
            v.ConfirmCancel?.onClick.AddListener(() => v.ConfirmDialog.SetActive(false));
            v.ConfirmOk?.onClick.AddListener(() =>
            {
                v.ConfirmDialog.SetActive(false);
                Action a = _confirmAction;
                _confirmAction = null;
                a?.Invoke();
            });
            v.SummaryOk?.onClick.AddListener(() => v.SummaryDialog.SetActive(false));
            v.ShowMoreButton?.onClick.AddListener(() =>
            {
                _shown += _pageSize;
                RefreshList();
            });
            if (v.CardTemplate != null) v.CardTemplate.gameObject.SetActive(false);
            if (v.RewardTemplate != null) v.RewardTemplate.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ open / close

        public void Open()
        {
            if (_mail != null && _mail.IsOnline && !_open) Run(_mail.RefreshOnlineAsync()); // sign-in may have finished after Initialize
            if (_mail == null || _view == null || _open) return;
            _open = true;
            _view.gameObject.SetActive(true);
            _view.ConfirmDialog?.SetActive(false);
            _view.SummaryDialog?.SetActive(false);
            _view.Toast?.SetActive(false);
            _mail.Rebuild(); // also re-evaluates expiry against the clock
            ShowInbox();
            if (_mail.IsOnline) Run(RefreshAsync());
            PlayCardsIntro();

            _openTween?.Kill();
            if (_view.RootGroup != null && _view.Window != null)
            {
                _view.RootGroup.alpha = 0f;
                _view.Window.localScale = Vector3.one * 0.96f;
                _openTween = DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                    .Append(Fade(_view.RootGroup, 1f, 0.18f))
                    .Join(_view.Window.DOScale(1f, 0.24f).SetEase(Ease.OutBack));
            }
        }

        /// <summary>Cards settle in one after another on open (scale only: the list layout is never fought).</summary>
        private void PlayCardsIntro()
        {
            int n = 0;
            foreach (MailCardView card in _cards)
            {
                if (!card.gameObject.activeSelf || n >= 6) continue;
                Transform t = card.transform;
                t.DOKill();
                t.localScale = new Vector3(0.94f, 0.94f, 1f);
                t.DOScale(1f, 0.22f).SetDelay(0.05f + 0.035f * n).SetEase(Ease.OutBack).SetUpdate(true).SetLink(card.gameObject);
                n++;
            }
        }

        public void Close()
        {
            if (!_open) return;
            _open = false;
            _openTween?.Kill();
            _toastTween?.Kill();
            _view.gameObject.SetActive(false);
            RefreshShortcut();
            PlayQueuedFly();
        }

        private void QueueFly(List<MailAttachment> granted)
        {
            if (granted == null) return;
            foreach (MailAttachment a in granted)
            {
                switch (a.Type)
                {
                    case MailAttachmentType.Coins: _confirmedForFly.Add(new AlienDefense.Progression.VictoryReward(AlienDefense.Progression.VictoryRewardType.Coins, a.Amount)); break;
                    case MailAttachmentType.Gems: _confirmedForFly.Add(new AlienDefense.Progression.VictoryReward(AlienDefense.Progression.VictoryRewardType.Gems, a.Amount)); break;
                    case MailAttachmentType.PlayerXp: _confirmedForFly.Add(new AlienDefense.Progression.VictoryReward(AlienDefense.Progression.VictoryRewardType.Experience, a.Amount)); break;
                }
            }
        }

        /// <summary>The TopHUD is under the full-screen mailbox, so the confirmed rewards fly when it closes (the existing
        /// post-level reward shower; it counts the bars up from the pre-reward values). Only confirmed grants are queued.</summary>
        private void PlayQueuedFly()
        {
            if (_confirmedForFly.Count == 0) return;
            if (_rewardFly != null && _services != null && _services.PendingRewards != null)
            {
                _services.PendingRewards.Set(_confirmedForFly);
                _rewardFly.Initialize(_services, null);
            }

            _confirmedForFly.Clear();
        }

        /// <summary>App resume: pick up mail sent while the game was in the background (online mail only).</summary>
        private void OnApplicationFocus(bool focus)
        {
            if (focus && _mail != null && _mail.IsOnline) Run(_mail.RefreshOnlineAsync());
        }

        /// <summary>Android back: dialog first, then detail, then the whole screen.</summary>
        public bool TryHandleBack()
        {
            if (!_open) return false;
            if (_view.ConfirmDialog != null && _view.ConfirmDialog.activeSelf) { _view.ConfirmDialog.SetActive(false); return true; }
            if (_view.SummaryDialog != null && _view.SummaryDialog.activeSelf) { _view.SummaryDialog.SetActive(false); return true; }
            if (_view.DetailPanel != null && _view.DetailPanel.activeSelf) { ShowInbox(); return true; }
            Close();
            return true;
        }

        private async System.Threading.Tasks.Task RefreshAsync()
        {
            await _mail.RefreshOnlineAsync();
        }

        // ------------------------------------------------------------------ state

        private void HandleChanged()
        {
            RefreshShortcut();
            if (!_open) return;
            RefreshHeader();
            if (_view.DetailPanel != null && _view.DetailPanel.activeSelf)
            {
                if (_mail.Find(_detailId) == null) ShowInbox();
                else RefreshDetail(false);
            }
            else
            {
                RefreshList();
            }
        }

        private void RefreshShortcut()
        {
            if (_shortcut == null || _mail == null) return;
            _shortcut.SetState(_mail.UnreadCount, _mail.ClaimableCount, _mail.SyncStatus == MailSyncStatus.Offline);
        }

        private void RefreshHeader()
        {
            if (_view.UnreadCounter != null)
            {
                _view.UnreadCounter.text = _mail.UnreadCount > 0 ? _mail.UnreadCount + " unread" : "All read";
            }

            if (_view.RefreshButton != null) _view.RefreshButton.gameObject.SetActive(_mail.IsOnline);
            string status = null;
            switch (_mail.SyncStatus)
            {
                case MailSyncStatus.Loading: status = "Receiving transmissions..."; break;
                case MailSyncStatus.Offline: status = "Connection lost. Please reconnect to receive new mail."; break;
            }

            if (_view.StatusBar != null) _view.StatusBar.SetActive(status != null);
            if (_view.StatusText != null) _view.StatusText.text = status ?? string.Empty;
            MailStatusArt sa = _mail.Catalog != null ? _mail.Catalog.StatusArt : null;
            if (sa != null)
            {
                Sprite glyph = _mail.SyncStatus == MailSyncStatus.Offline ? sa.Offline : _mail.SyncStatus == MailSyncStatus.Loading ? sa.Pending : null;
                MailArtworkBinder.SetStatusGlyph(_art, _view.StatusText, glyph);
            }
        }

        // ------------------------------------------------------------------ inbox

        private void ShowInbox()
        {
            _detailId = null;
            bool fromDetail = _view.DetailPanel != null && _view.DetailPanel.activeSelf;
            _view.DetailPanel?.SetActive(false);
            _view.InboxPanel?.SetActive(true);
            RefreshHeader();
            RefreshTabs();
            RefreshList();
            if (fromDetail) PanelIn(_view.InboxPanel, -1f);
        }

        /// <summary>Short slide + fade of a panel that just became visible (unscaled time, killed with the presenter).</summary>
        private void PanelIn(GameObject panel, float dir)
        {
            if (panel == null || !panel.TryGetComponent(out CanvasGroup g)) return;
            var rt = (RectTransform)panel.transform;
            rt.DOKill();
            DOTween.Kill(g);
            g.alpha = 0f;
            rt.anchoredPosition = new Vector2(40f * dir, rt.anchoredPosition.y);
            Fade(g, 1f, 0.16f).SetTarget(g).SetUpdate(true).SetLink(gameObject);
            DOTween.To(() => rt.anchoredPosition.x, x => rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y), 0f, 0.2f)
                .SetTarget(rt).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(gameObject); // no DOTween UI module in this project
        }

        private void SelectFilter(MailFilter filter)
        {
            bool changed = _filter != filter;
            _filter = filter;
            _shown = _pageSize;
            RefreshTabs();
            RefreshList();
            if (_view.ListScroll != null) _view.ListScroll.verticalNormalizedPosition = 1f;
            if (!changed) return;
            int i = (int)filter;
            if (i >= 0 && i < _view.TabButtons.Length && _view.TabButtons[i] != null)
            {
                Transform tab = _view.TabButtons[i].transform;
                tab.DOKill(true);
                tab.DOPunchScale(new Vector3(0.08f, 0.08f, 0f), 0.22f, 6, 0.6f).SetUpdate(true).SetLink(gameObject);
            }

            PlayCardsIntro();
        }

        private void RefreshTabs()
        {
            for (int i = 0; i < _view.TabImages.Length; i++)
            {
                bool on = i == (int)_filter;
                if (_view.TabImages[i] != null) _view.TabImages[i].sprite = on ? _view.TabSelected : _view.TabNormal;
                if (_view.TabLabels[i] != null) _view.TabLabels[i].color = on ? Color.white : new Color(0.72f, 0.82f, 1f, 1f);
            }
        }

        private void RefreshList()
        {
            _mail.GetEntries(_filter, _visible);
            if (_shown < _pageSize) _shown = _pageSize;
            int count = Mathf.Min(_visible.Count, _shown);
            EnsureCards(count);
            for (int i = 0; i < _cards.Count; i++)
            {
                MailCardView card = _cards[i];
                bool on = i < count;
                if (card.gameObject.activeSelf != on) card.gameObject.SetActive(on);
                if (!on) continue;
                MailEntry e = _visible[i];
                card.MailId = e.Id;
                MailMessage m = e.Message;
                card.Bind(m.Subject, m.PreviewText, FormatDate(m.SentAtUtc), _mail.Catalog.GetIcon(m), _mail.Catalog.GetFrameColor(m.Category),
                    !e.IsRead, e.HasRewards, e.IsClaimed, e.IsExpired, e.IsPending, m.Pinned);
            }

            if (_view.ShowMoreButton != null)
            {
                _view.ShowMoreButton.gameObject.SetActive(_visible.Count > count);
                _view.ShowMoreButton.transform.SetAsLastSibling();
            }

            bool empty = _visible.Count == 0;
            _view.EmptyState?.SetActive(empty);
            if (empty) PlayEmptyFloat();
            if (empty && _view.EmptyTitle != null)
            {
                _view.EmptyTitle.text = _filter == MailFilter.All ? "Your inbox is empty." : _filter == MailFilter.Unread ? "No unread mail." : "No mail with rewards.";
                if (_view.EmptyBody != null) _view.EmptyBody.text = "No new transmissions from Galactic Command.";
            }

            RefreshFooterActions();
        }

        private void EnsureCards(int count)
        {
            if (_view.CardTemplate == null || _view.ListContent == null) return;
            while (_cards.Count < count)
            {
                MailCardView card = Instantiate(_view.CardTemplate, _view.ListContent);
                card.gameObject.SetActive(true);
                if (_mail.Catalog != null) MailArtworkBinder.ApplyCard(card, _mail.Catalog.StatusArt);
                MailCardView captured = card;
                card.Button?.onClick.AddListener(() => OpenDetail(captured.MailId));
                _cards.Add(card);
            }
        }

        // ------------------------------------------------------------------ detail

        private void OpenDetail(string mailId)
        {
            if (string.IsNullOrEmpty(mailId) || _mail.Find(mailId) == null) return;
            _detailId = mailId;
            _mail.MarkRead(mailId);
            bool wasInbox = _view.InboxPanel != null && _view.InboxPanel.activeSelf;
            _view.InboxPanel?.SetActive(false);
            _view.DetailPanel?.SetActive(true);
            RefreshDetail(true);
            PanelIn(_view.DetailPanel, wasInbox ? 1f : 0.5f);
        }

        private void Step(int dir)
        {
            int i = IndexInFilter(_detailId);
            int next = i + dir;
            if (i < 0 || next < 0 || next >= _visible.Count) return;
            OpenDetail(_visible[next].Id); // never claims: opening only marks read
        }

        private int IndexInFilter(string id)
        {
            for (int i = 0; i < _visible.Count; i++)
            {
                if (_visible[i].Id == id) return i;
            }

            return -1;
        }

        private void RefreshDetail(bool resetScroll)
        {
            MailEntry e = _mail.Find(_detailId);
            if (e == null) return;
            MailMessage m = e.Message;
            MailCatalog cat = _mail.Catalog;
            if (_view.Banner != null)
            {
                _view.Banner.sprite = cat.GetBanner(m);
                MailArtworkBinder.FitBanner(_art, _view.Banner.sprite);
                if (resetScroll)
                {
                    UnityEngine.UI.Image banner = _view.Banner;
                    banner.color = new Color(1f, 1f, 1f, 0.2f);
                    DOTween.To(() => banner.color.a, a => banner.color = new Color(1f, 1f, 1f, a), 1f, 0.25f).SetUpdate(true).SetLink(gameObject);
                }
            }

            Set(_view.BannerDate, m.SentAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
            if (_view.DetailIcon != null) _view.DetailIcon.sprite = cat.GetIcon(m);
            Set(_view.DetailSubject, m.Subject);
            Set(_view.DetailSender, string.IsNullOrEmpty(m.SenderDisplayName) ? string.Empty : "From: " + m.SenderDisplayName);
            // body: already sanitised by MailService; colours only darkened on screen until they read on the panel
            Set(_view.Body, MailRichTextContrast.Adjust(string.IsNullOrEmpty(m.Body) ? m.PreviewText : m.Body, _view.BodyPanelColor));

            bool rewards = e.HasRewards;
            _view.RewardsSection?.SetActive(rewards);
            if (rewards) FillRewards(_view.RewardGrid, _rewardTiles, m.Attachments, e.IsClaimed);
            MailArtworkBinder.SetClaimedStamp(_art, cat.StatusArt.ClaimedStamp, rewards && e.IsClaimed);
            RefreshClaimButton(e);
            RefreshExpiry(e);
            LayoutActionArea();

            _mail.GetEntries(_filter, _visible);
            int index = IndexInFilter(e.Id);
            // UI V2: the navigation row stays in place; the ends of the current filter disable a button instead of hiding it
            bool inFilter = index >= 0;
            if (_view.PrevButton != null)
            {
                _view.PrevButton.gameObject.SetActive(inFilter);
                _view.PrevButton.interactable = index > 0;
            }

            if (_view.NextButton != null)
            {
                _view.NextButton.gameObject.SetActive(inFilter);
                _view.NextButton.interactable = inFilter && index < _visible.Count - 1;
            }

            if (_view.NavPosition != null) _view.NavPosition.text = inFilter ? (index + 1) + " / " + _visible.Count : string.Empty;
            if (_view.DeleteButton != null) _view.DeleteButton.interactable = e.CanDelete && !_busy;
            if (resetScroll && _view.DetailScroll != null) _view.DetailScroll.verticalNormalizedPosition = 1f;
        }

        /// <summary>Sticky action area (expiry + Claim) sized to what is shown; the scroll bottom follows it, so short mail stays
        /// compact, long mail scrolls, and nothing is ever hidden under the actions or the footer. Pure arithmetic, no measuring.</summary>
        private void LayoutActionArea()
        {
            if (_view.ActionArea == null || _view.DetailScrollArea == null) return;
            bool claim = _view.ClaimButton != null && _view.ClaimButton.gameObject.activeSelf;
            bool expiry = _view.ExpiryRow != null && _view.ExpiryRow.activeSelf;
            float h = (claim ? _view.ClaimAreaHeight : 0f) + (expiry ? _view.ExpiryAreaHeight : 0f);
            _view.ActionArea.gameObject.SetActive(h > 0f);
            _view.ActionArea.sizeDelta = new Vector2(_view.ActionArea.sizeDelta.x, h);
            Vector2 min = _view.DetailScrollArea.offsetMin;
            _view.DetailScrollArea.offsetMin = new Vector2(min.x, _view.DetailScrollBottom + h + (h > 0f ? 14f : 0f));
        }

        /// <summary>Footer actions are INBOX-WIDE (every tab): Read & Claim All is enabled only while something is unread or a
        /// claim would really pay now (MailService.CountClaimableNow: not expired / pending / invalid / unapproved / offline
        /// server mail); Delete All Read only while a read mail can be deleted. Disabled = dimmed as a whole (icon + label).</summary>
        private void RefreshFooterActions()
        {
            SetAction(_view.ClaimAllButton, !_busy && (_mail.UnreadCount > 0 || _mail.CountClaimableNow() > 0));
            SetAction(_view.DeleteAllReadButton, !_busy && _mail.CountDeletableRead() > 0);
            if (_view.InboxScopeNote != null) _view.InboxScopeNote.gameObject.SetActive(_filter != MailFilter.All);
        }

        private static void SetAction(UnityEngine.UI.Button b, bool on)
        {
            if (b == null) return;
            b.interactable = on;
            CanvasGroup g = b.GetComponent<CanvasGroup>();
            if (g == null) g = b.gameObject.AddComponent<CanvasGroup>();
            g.alpha = on ? 1f : 0.45f;
        }

        private float _emptyIconY = float.NaN;

        /// <summary>Empty inbox: the hologram floats gently and its pedestal light breathes (killed when the state hides).</summary>
        private void PlayEmptyFloat()
        {
            RectTransform icon = _view.EmptyIcon;
            if (icon == null || DOTween.IsTweening(icon)) return;
            if (float.IsNaN(_emptyIconY)) _emptyIconY = icon.anchoredPosition.y;
            icon.anchoredPosition = new Vector2(icon.anchoredPosition.x, _emptyIconY);
            DOTween.To(() => icon.anchoredPosition.y, y => icon.anchoredPosition = new Vector2(icon.anchoredPosition.x, y), _emptyIconY + 14f, 1.6f)
                .SetTarget(icon).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true).SetLink(icon.gameObject, LinkBehaviour.KillOnDisable);
            RectTransform glow = _view.EmptyGlow;
            if (glow != null)
            {
                glow.localScale = Vector3.one;
                glow.DOScale(1.08f, 1.6f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true).SetLink(glow.gameObject, LinkBehaviour.KillOnDisable);
            }
        }

        private void PunchClaimedStamp()
        {
            UnityEngine.UI.Image stamp = _art?.ClaimedStamp;
            if (stamp == null || !stamp.gameObject.activeInHierarchy) return;
            Transform t = stamp.transform;
            t.DOKill();
            t.localScale = new Vector3(1.6f, 1.6f, 1f);
            t.DOScale(1f, 0.28f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(stamp.gameObject);
        }

        private void RefreshClaimButton(MailEntry e)
        {
            if (_view.ClaimButton == null) return;
            _view.ClaimButton.gameObject.SetActive(e.HasRewards);
            if (!e.HasRewards) return;
            string label;
            bool can = false;
            if (e.IsClaimed) label = "Claimed";
            else if (e.IsPending || _busy) label = "Processing...";
            else if (e.IsExpired) label = "Expired";
            else
            {
                label = "Claim";
                can = true;
            }

            Set(_view.ClaimLabel, label);
            _view.ClaimButton.interactable = can;
            if (_view.ClaimImage != null && _view.ClaimSprite != null)
            {
                _view.ClaimImage.sprite = can ? _view.ClaimSprite : (_view.ClaimedSprite != null ? _view.ClaimedSprite : _view.ClaimSprite);
            }
        }

        private void RefreshExpiry(MailEntry e)
        {
            if (_view.ExpiryRow == null) return;
            bool show = e.Message.Expires && !e.IsClaimed;
            _view.ExpiryRow.SetActive(show);
            if (!show) return;
            MailStatusArt sa = _mail.Catalog.StatusArt;
            if (e.IsExpired)
            {
                Set(_view.ExpiryText, "This mail has expired.");
                MailArtworkBinder.SetExpiryGlyph(_art, _view.ExpiryText, sa.Expired != null ? sa.Expired : sa.Clock);
                return;
            }

            TimeSpan left = new DateTime(e.Message.ExpiresAtUtcTicks, DateTimeKind.Utc) - _mail.UtcNow;
            Set(_view.ExpiryText, left.TotalDays >= 7
                ? "Expires: " + new DateTime(e.Message.ExpiresAtUtcTicks, DateTimeKind.Utc).ToLocalTime().ToString("MMM d, yyyy", CultureInfo.InvariantCulture)
                : "Expires in " + ShopFormat.Remaining(left));
            MailArtworkBinder.SetExpiryGlyph(_art, _view.ExpiryText, sa.Clock);
        }

        private void FillRewards(RectTransform grid, List<ShopRewardIconView> pool, IReadOnlyList<MailAttachment> rewards, bool claimed)
        {
            if (grid == null || _view.RewardTemplate == null) return;
            while (pool.Count < rewards.Count)
            {
                ShopRewardIconView t = Instantiate(_view.RewardTemplate, grid);
                pool.Add(t);
            }

            for (int i = 0; i < pool.Count; i++)
            {
                bool on = i < rewards.Count;
                pool[i].gameObject.SetActive(on);
                if (!on) continue;
                MailAttachment a = rewards[i];
                pool[i].Bind(IconOf(a), ShopFormat.Compact(a.Amount), null, TileColour(a, claimed));
            }
        }

        private Sprite IconOf(MailAttachment a)
        {
            switch (a.Type)
            {
                case MailAttachmentType.Coins: return _view.CoinIcon;
                case MailAttachmentType.Gems: return _view.GemIcon;
                case MailAttachmentType.PlayerXp: return _view.XpIcon;
                case MailAttachmentType.PlayEnergy: return _view.EnergyIcon != null ? _view.EnergyIcon : _view.UnknownIcon;
                case MailAttachmentType.Item:
                    MetaItemCatalog items = _items;
                    if (items != null && items.TryGet(a.ItemId, out MetaItemDefinition def) && def.Icon != null) return def.Icon;
                    return _view.UnknownIcon;
            }

            return _view.UnknownIcon;
        }

        private Color TileColour(MailAttachment a, bool claimed)
        {
            Color c;
            switch (a.Type)
            {
                case MailAttachmentType.Coins: c = new Color(0.25f, 0.7f, 0.32f); break;
                case MailAttachmentType.Gems: c = new Color(0.2f, 0.55f, 0.95f); break;
                case MailAttachmentType.PlayerXp: c = new Color(0.95f, 0.62f, 0.18f); break;
                case MailAttachmentType.PlayEnergy: c = new Color(0.98f, 0.78f, 0.2f); break;
                default:
                    int rarity = 0;
                    MetaItemCatalog items = _items;
                    if (items != null && items.TryGet(a.ItemId, out MetaItemDefinition def)) rarity = (int)def.Rarity;
                    c = rarity >= 3 ? new Color(0.95f, 0.6f, 0.15f) : rarity == 2 ? new Color(0.62f, 0.32f, 0.92f) : rarity == 1 ? new Color(0.2f, 0.55f, 0.95f) : new Color(0.45f, 0.52f, 0.62f);
                    break;
            }

            return claimed ? Color.Lerp(c, new Color(0.4f, 0.42f, 0.48f), 0.55f) : c;
        }

        // ------------------------------------------------------------------ actions

        private async System.Threading.Tasks.Task ClaimCurrentAsync()
        {
            if (_busy || string.IsNullOrEmpty(_detailId)) return;
            _busy = true;
            RefreshDetail(false);
            MailClaimOutcome o = await _mail.ClaimAsync(_detailId);
            _busy = false;
            if (this == null) return; // scene left while waiting
            switch (o.Result)
            {
                case MailClaimResult.Claimed:
                    QueueFly(o.GrantedToSave); // only what reached the save flies (never a dev sample)
                    _menuShell?.RefreshHud();
                    PunchClaimedStamp(); // confirmed claim only (never on a pending / failed answer)
                    ShowSummary("Rewards Claimed!", null, o.Granted);
                    break;
                case MailClaimResult.AlreadyClaimed: ShowToast("Rewards already claimed."); break;
                case MailClaimResult.Expired: ShowToast("This mail has expired."); break;
                case MailClaimResult.Pending: ShowToast("Processing rewards..."); break;
                case MailClaimResult.Offline: ShowToast("Connection lost. Please reconnect to claim."); break;
                case MailClaimResult.NotApproved: ShowToast("These rewards are not available yet."); break;
                case MailClaimResult.EnergyFull: ShowToast("Your energy is full. Use some energy, then claim."); break;
                case MailClaimResult.InvalidAttachment: ShowToast("This reward cannot be claimed. Please contact support."); break;
                default: ShowToast("Unable to claim rewards. Please try again."); break;
            }

            if (_open && _view.DetailPanel != null && _view.DetailPanel.activeSelf) RefreshDetail(false);
        }

        private async System.Threading.Tasks.Task ClaimAllAsync()
        {
            if (_busy) return;
            _busy = true;
            RefreshList();
            MailClaimAllOutcome all = await _mail.ReadAndClaimAllAsync();
            _busy = false;
            if (this == null) return;
            if (all.Claimed > 0)
            {
                QueueFly(all.GrantedToSave);
                _menuShell?.RefreshHud();
            }
            string message = null;
            if (all.Failed > 0 || all.Pending > 0)
            {
                message = all.Claimed + " claimed, " + (all.Failed + all.Pending) + " could not be claimed yet. Please try again.";
            }
            else if (all.Claimed == 0)
            {
                message = all.MarkedRead > 0 ? "All mail marked as read. No rewards to claim." : "Nothing to claim.";
            }

            if (all.Claimed > 0 || message != null) ShowSummary(all.Claimed > 0 ? "Rewards Claimed!" : "Mailbox Updated", message, all.Granted);
            RefreshList();
        }

        private void AskDeleteAllRead()
        {
            int n = _mail.CountDeletableRead();
            if (n == 0)
            {
                ShowToast("No read mail to delete.");
                return;
            }

            Confirm("Delete Read Mail?", "Read messages without remaining rewards will be deleted. Messages with unclaimed rewards will be kept.",
                "Delete", () =>
                {
                    int removed = _mail.DeleteAllRead();
                    ShowToast(removed == 1 ? "1 mail deleted." : removed + " mails deleted.");
                });
        }

        private void AskDeleteCurrent()
        {
            MailEntry e = _mail.Find(_detailId);
            if (e == null) return;
            if (!e.CanDelete)
            {
                ShowToast(e.IsPending ? "Rewards are being processed." : "Claim the rewards before deleting this mail.");
                return;
            }

            Confirm("Delete Mail?", "This mail will be removed from your mailbox.", "Delete", () =>
            {
                // Back to the inbox: auto-opening the next mail would mark a mail read that the player never chose to open
                // (development QA 2026-12-01: deleting one mail silently cleared another unread badge).
                if (_mail.Delete(_detailId))
                {
                    ShowInbox();
                    ShowToast("Mail deleted.");
                }
            });
        }

        private void Confirm(string title, string message, string ok, Action action)
        {
            if (_view.ConfirmDialog == null)
            {
                action();
                return;
            }

            Set(_view.ConfirmTitle, title);
            Set(_view.ConfirmMessage, message);
            Set(_view.ConfirmOkLabel, ok);
            _confirmAction = action;
            _view.ConfirmDialog.SetActive(true);
            _view.ConfirmDialog.transform.localScale = Vector3.one * 0.9f;
            _view.ConfirmDialog.transform.DOScale(1f, 0.18f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(gameObject);
        }

        private void ShowSummary(string title, string message, List<MailAttachment> granted)
        {
            if (_view.SummaryDialog == null) return;
            Set(_view.SummaryTitle, title);
            if (_view.SummaryMessage != null)
            {
                _view.SummaryMessage.gameObject.SetActive(!string.IsNullOrEmpty(message));
                _view.SummaryMessage.text = message ?? string.Empty;
            }

            FillRewards(_view.SummaryGrid, _summaryTiles, granted ?? new List<MailAttachment>(), false);
            for (int i = 0; i < _summaryTiles.Count && i < (granted?.Count ?? 0); i++)
            {
                Transform t = _summaryTiles[i].transform;
                t.localScale = Vector3.zero;
                t.DOScale(1f, 0.3f).SetDelay(0.08f * i).SetEase(Ease.OutBack).SetUpdate(true).SetLink(gameObject);
            }

            _view.SummaryDialog.SetActive(true);
            Transform rays = _view.SummaryDialog.transform.Find("Rays");
            if (rays != null)
            {
                rays.DOKill();
                rays.localRotation = Quaternion.identity;
                rays.DOLocalRotate(new Vector3(0f, 0f, -360f), 14f, RotateMode.FastBeyond360).SetEase(Ease.Linear).SetLoops(-1)
                    .SetUpdate(true).SetLink(rays.gameObject, LinkBehaviour.KillOnDisable); // subtle shine, killed when the dialog closes
            }

            Transform window = _view.SummaryDialog.transform.Find("Window");
            if (window != null)
            {
                window.DOKill();
                window.localScale = new Vector3(0.9f, 0.9f, 1f);
                window.DOScale(1f, 0.26f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(gameObject);
            }
        }

        private void ShowToast(string text)
        {
            if (_view.Toast == null) return;
            Set(_view.ToastText, text);
            _view.Toast.SetActive(true);
            var group = _view.Toast.GetComponent<CanvasGroup>();
            _toastTween?.Kill();
            if (group != null)
            {
                group.alpha = 1f;
                _toastTween = Fade(group, 0f, 0.4f).SetDelay(2.2f).SetUpdate(true).SetLink(gameObject)
                    .OnComplete(() => _view.Toast.SetActive(false));
            }
        }

        // ------------------------------------------------------------------ helpers

        private void Update()
        {
            if (!_open || _view.DetailPanel == null || !_view.DetailPanel.activeSelf) return;
            _tick += Time.unscaledDeltaTime;
            if (_tick < 1f) return;
            _tick = 0f;
            MailEntry e = _mail.Find(_detailId);
            if (e == null) return;
            bool expiredNow = e.Message.IsExpiredAt(_mail.UtcNow);
            if (expiredNow != e.IsExpired)
            {
                _mail.Rebuild(); // expired while reading: the claim button switches to "Expired"
                return;
            }

            RefreshExpiry(e);
        }

        /// <summary>Fire-and-forget with the exception surfaced (an async void-like call must never fail silently).</summary>
        private static async void Run(System.Threading.Tasks.Task task)
        {
            try
            {
                await task;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        private static Tween Fade(CanvasGroup g, float to, float seconds) => DOTween.To(() => g.alpha, a => g.alpha = a, to, seconds);

        private static string FormatDate(DateTime utc) => utc.Ticks <= 0 ? string.Empty
            : utc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

        private static void Set(TMPro.TMP_Text t, string s)
        {
            if (t != null) t.text = s ?? string.Empty;
        }

        private void OnDestroy()
        {
            _openTween?.Kill();
            _toastTween?.Kill();
            if (_mail != null) _mail.Changed -= HandleChanged;
            if (_shortcut != null) _shortcut.Clicked -= Open;
        }
    }
}
