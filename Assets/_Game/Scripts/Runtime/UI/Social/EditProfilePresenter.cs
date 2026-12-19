using System;
using System.Collections.Generic;
using AlienDefense.Online.Social;
using AlienDefense.Save;
using UnityEngine;

namespace AlienDefense.UI.Social
{
    /// <summary>Edit Profile + cosmetic shop. Browse the 20 avatars and 20 frames, preview any of them (with their animation) on the live
    /// combined preview, buy, then equip. Selection is a preview only; nothing is bought or equipped by tapping a tile.
    /// Ownership: slots 1-5 are free for everyone; paid slots are owned once bought (never charged twice); earlier entitlements stay.
    /// WALLET AUTHORITY: coins and diamonds live in the device profile (PlayerProfileService), like every other sink of the game.
    /// LOCAL mode (social backend off - production today, the Editor in production mode): purchases debit the device wallet and record
    /// ownership in the SAME save (PlayerProfileService.TryPurchaseCosmetic) - atomic for this device.
    /// ONLINE mode (development, server-owned cosmetics): the server cannot verify a device balance, so purchases are refused
    /// ("PURCHASE UNAVAILABLE") instead of granting on a client claim; owned / free items equip through the server as before.</summary>
    public sealed class EditProfilePresenter
    {
        public enum Tab
        {
            Avatar = 0,
            Frame = 1
        }

        private readonly EditProfileView _view;
        private readonly SocialService _social;
        private readonly PlayerProfileService _profile;
        private readonly CosmeticArtLibrary _art;
        private readonly SocialText _text;
        private readonly Action<string, bool> _toast;
        private readonly Action _walletChanged;
        private readonly List<CosmeticDefinition> _items = new List<CosmeticDefinition>();
        private readonly string[] _selected = new string[2];
        private readonly float[] _scroll = { 1f, 1f };
        private Tab _tab;
        private bool _equipping;
        private bool _purchasing;
        private int _session;
        private CosmeticDefinition _confirming;

        /// <summary>The equipped avatar or frame changed (server-confirmed online, saved locally offline).</summary>
        public event Action Changed;

        public EditProfilePresenter(EditProfileView view, SocialService social, PlayerProfileService profile, CosmeticArtLibrary art, SocialText text,
            Action<string, bool> toast, Action walletChanged = null)
        {
            _view = view;
            _social = social;
            _profile = profile;
            _art = art;
            _text = text;
            _toast = toast;
            _walletChanged = walletChanged;
            _view.CloseClicked += Close;
            _view.TabClicked += i => SwitchTab((Tab)i);
            _view.TileClicked += Select;
            _view.ActionClicked += HandleAction;
            _view.ConfirmClicked += HandleConfirm;
            _view.ConfirmCancelled += CancelConfirm;
            if (Online)
            {
                _social.Cosmetics.Changed += HandleChanged;
                _social.Sessions.SessionChanged += _ => ResetForAccount();
            }

            if (_profile != null) _profile.ProfileReplaced += ResetForAccount; // local account switch: another profile, another wallet
        }

        public bool IsOpen => _view != null && _view.IsOpen;

        /// <summary>True when the server owns the collection; false = device mode.</summary>
        public bool Online => _social != null && _social.IsEnabled;

        private CosmeticsService Cos => _social.Cosmetics;

        public string EquippedAvatar => Online ? Cos.EquippedAvatar : LocalAvatar;
        public string EquippedFrame => Online ? Cos.EquippedFrame : LocalFrame;

        /// <summary>Whether the equipped items are known (online: after the server's first answer; local: always).</summary>
        public bool Known => !Online || Cos.IsLoaded;

        private string LocalAvatar
        {
            get
            {
                CosmeticDefinition d = CosmeticCatalog.Find(CosmeticCatalog.AvatarIdOf(_profile != null ? _profile.AvatarId : 0));
                return d != null && Owns(d) ? d.Id : CosmeticCatalog.DefaultAvatar;
            }
        }

        private string LocalFrame
        {
            get
            {
                CosmeticDefinition d = CosmeticCatalog.Find(_profile != null ? _profile.FrameId : null);
                return d != null && d.Kind == CosmeticKind.Frame && Owns(d) ? d.Id : CosmeticCatalog.DefaultFrame;
            }
        }

        private bool Owns(CosmeticDefinition d) =>
            d != null && (d.IsDefault || (Online ? Cos.Owns(d.Id) : _profile != null && _profile.OwnsCosmetic(d.Id)));

        public void Open(Tab tab = Tab.Avatar)
        {
            _tab = tab;
            _selected[(int)Tab.Avatar] = EquippedAvatar; // always start from what is really equipped
            _selected[(int)Tab.Frame] = EquippedFrame;
            _scroll[0] = _scroll[1] = 1f;
            _confirming = null;
            _view.Show();
            if (_profile != null) _view.SetReducedMotion(_profile.CurrentSettings.ReducedMotion);
            Render();
            _view.ScrollPosition = 1f;
            if (Online) _ = Cos.RefreshAsync(false);
        }

        public void Close()
        {
            _confirming = null;
            _view.Hide(); // the preview is discarded: the next Open starts from the equipped items again
        }

        /// <summary>Android back: the confirmation / reveal close first, then the popup.</summary>
        public void Back()
        {
            if (_view.IsRevealOpen) _view.HideReveal();
            else if (_view.IsConfirmOpen) CancelConfirm();
            else Close();
        }

        public void ResetForAccount()
        {
            _session++;
            _equipping = false;
            _purchasing = false;
            _confirming = null;
            if (IsOpen) Close();
        }

        private void HandleChanged()
        {
            Changed?.Invoke();
            if (IsOpen) Render();
        }

        private void SwitchTab(Tab tab)
        {
            if (tab == _tab) return;
            _scroll[(int)_tab] = _view.ScrollPosition;
            _tab = tab;
            Render();
            _view.ScrollPosition = _scroll[(int)_tab];
        }

        private void Select(int index)
        {
            if (index < 0 || index >= _items.Count || _purchasing) return;
            _selected[(int)_tab] = _items[index].Id;
            Render();
        }

        private CosmeticKind Kind => _tab == Tab.Avatar ? CosmeticKind.Avatar : CosmeticKind.Frame;
        private string Equipped => _tab == Tab.Avatar ? EquippedAvatar : EquippedFrame;

        private Sprite CurrencyIcon(CosmeticDefinition d) => d.Currency == CosmeticCurrency.Diamond ? _view.GemIcon : d.Currency == CosmeticCurrency.Coin ? _view.CoinIcon : null;
        private int Balance(CosmeticDefinition d) => _profile == null ? 0 : d.Currency == CosmeticCurrency.Diamond ? _profile.Gems : _profile.MetaCurrency;
        private static string Num(int v) => v.ToString("N0");

        private void Render()
        {
            CosmeticCatalog.Of(Kind, _items);
            string equipped = Equipped;
            string selected = _selected[(int)_tab];
            if (CosmeticCatalog.Find(selected) == null) selected = _selected[(int)_tab] = equipped;
            _view.SetTab((int)_tab);

            int owned = 0;
            for (int i = 0; i < _items.Count; i++)
            {
                CosmeticDefinition d = _items[i];
                bool has = Owns(d);
                if (has) owned++;
                Sprite portrait = _tab == Tab.Avatar ? _art.Avatar(d.Id) : null;
                Sprite frame = _tab == Tab.Frame ? _art.Frame(d.Id) : null;
                _view.Tile(i).Bind(i, portrait, frame, CosmeticCatalog.RarityColor(d.Rarity), has, d.Id == equipped, d.Id == selected, T("cos.equipped", "EQUIPPED"),
                    d.IsPurchasable ? CurrencyIcon(d) : null, d.IsPurchasable ? Num(d.Price) : null, d.IsAnimated);
                // animated items move in the grid too (lite quality); avatars 01-10 are fully static (no character motion at all)
                _view.SetTileEffects(i, _tab == Tab.Avatar && d.IsAnimated ? d.Id : null, _tab == Tab.Frame && d.IsAnimated ? d.Id : null);
            }

            _view.TrimTiles(_items.Count);
            _view.SetCounter(_text.F("cos.unlocked", "UNLOCKED {0}/{1}", owned, _items.Count));

            // live combined animated preview: the selected item with the other equipped layer (previewing never buys or equips)
            string avatarId = _tab == Tab.Avatar ? selected : EquippedAvatar;
            string frameId = _tab == Tab.Frame ? selected : EquippedFrame;
            _view.SetPreview(_art.Avatar(avatarId), _art.Frame(frameId), avatarId, frameId);

            CosmeticDefinition sel = CosmeticCatalog.Find(selected);
            bool selOwned = Owns(sel);
            bool selEquipped = sel != null && sel.Id == equipped;
            string state;
            if (sel == null) state = string.Empty;
            else if (selEquipped) state = T("cos.state.equipped", "Currently equipped");
            else if (selOwned) state = sel.IsDefault ? T("cos.state.free", "Free - tap EQUIP to use it") : T("cos.state.owned", "Owned - tap EQUIP to use it");
            else if (Online) state = T("cos.state.unavailable", "Cosmetic purchases are coming soon."); // the trusted online wallet is not live yet
            else
            {
                int missing = sel.Price - Balance(sel);
                state = missing > 0
                    ? _text.F("cos.state.missing", "You need {0} more {1}.", Num(missing), sel.Currency == CosmeticCurrency.Diamond ? T("cos.diamond", "diamonds") : T("cos.coin", "coins"))
                    : _text.F("cos.state.price", "Price: {0} {1} - preview it, then buy.", Num(sel.Price), sel.Currency == CosmeticCurrency.Diamond ? T("cos.diamond", "diamonds") : T("cos.coin", "coins"));
            }

            string rarityLine = sel == null ? string.Empty : CosmeticCatalog.RarityName(sel.Rarity) + (sel.IsAnimated ? "  -  " + T("cos.animated", "ANIMATED") : string.Empty);
            _view.SetInfo(sel != null ? sel.Name : string.Empty, rarityLine, sel != null ? CosmeticCatalog.RarityColor(sel.Rarity) : Color.white, sel != null ? sel.Lore : string.Empty, state, -1f);
            _view.SetStateIcon(sel == null ? EditProfileView.StateIcon.None : selEquipped ? EditProfileView.StateIcon.Equipped : !selOwned ? EditProfileView.StateIcon.Locked : EditProfileView.StateIcon.None);
            _view.SetPreviewTag(sel != null && !selEquipped);

            if (_equipping) _view.SetAction(T("cos.equipping", "EQUIPPING..."), false, true);
            else if (_purchasing) _view.SetAction(T("cos.processing", "PROCESSING..."), false, true);
            else if (Online && !Cos.IsLoaded && Cos.LastError != SocialErrorCode.None) _view.SetAction(T("cos.retry", "RETRY"), true, false);
            else if (Online && !Cos.IsLoaded) _view.SetAction(T("cos.loading", "LOADING..."), false, true);
            else if (sel == null) _view.SetAction(string.Empty, false, false);
            else if (selEquipped) _view.SetAction(T("cos.inuse", "IN USE"), false, false);
            else if (selOwned) _view.SetAction(T("cos.equip", "EQUIP"), true, false);
            else if (Online) _view.SetAction(T("cos.unavailable", "PURCHASE UNAVAILABLE"), false, false);
            else if (Balance(sel) < sel.Price)
                _view.SetAction(sel.Currency == CosmeticCurrency.Diamond ? T("cos.nodiamond", "NOT ENOUGH DIAMOND") : T("cos.nocoin", "NOT ENOUGH COIN"), false, false, CurrencyIcon(sel));
            else _view.SetAction(_text.F("cos.buy", "BUY  {0}", Num(sel.Price)), true, false, CurrencyIcon(sel), true);
        }

        private async void HandleAction()
        {
            if (_equipping || _purchasing) return; // one operation at a time - rapid taps are ignored
            if (Online && !Cos.IsLoaded)
            {
                Render();
                await Cos.RefreshAsync(true);
                return;
            }

            CosmeticDefinition sel = CosmeticCatalog.Find(_selected[(int)_tab]);
            if (sel == null || sel.Id == Equipped) return;
            if (!Owns(sel))
            {
                OpenConfirm(sel);
                return;
            }

            if (!Online)
            {
                // device mode: stored on this device only
                if (sel.Kind == CosmeticKind.Avatar) _profile?.SetAvatarId(Mathf.Max(0, CosmeticCatalog.AvatarIndex(sel.Id)));
                else _profile?.SetFrameId(sel.Id);
                _toast?.Invoke(_text.F("cos.equipped.local", "{0} equipped!", sel.Name), true);
                Changed?.Invoke();
                Render();
                return;
            }

            int session = _session;
            _equipping = true;
            Render();
            SocialResult r;
            try
            {
                r = sel.Kind == CosmeticKind.Avatar ? await Cos.EquipAvatarAsync(sel.Id) : await Cos.EquipFrameAsync(sel.Id);
            }
            finally
            {
                if (session == _session) _equipping = false;
            }

            if (session != _session) return; // the account changed while the request was running
            if (r.Succeeded)
            {
                if (sel.Kind == CosmeticKind.Avatar) _profile?.SetAvatarId(Cos.EquippedAvatarIndex); // legacy integer kept in step
                _toast?.Invoke(_text.F("cos.equipped.toast", "{0} equipped!", sel.Name), true);
                Changed?.Invoke();
            }
            else
            {
                // nothing changed on the server: the last confirmed equipment stays (CosmeticsService only applies confirmed answers)
                _toast?.Invoke(r.Error == SocialErrorCode.NotOwned ? T("cos.err.notowned", "Not owned yet.")
                    : r.Error == SocialErrorCode.RateLimited ? T("cos.err.rate", "Too fast - try again in a moment.")
                    : T("cos.err.generic", "Could not equip right now. Check your connection and try again."), false);
            }

            if (IsOpen) Render();
        }

        // ------------------------------------------------------------------ purchase

        private void OpenConfirm(CosmeticDefinition sel)
        {
            if (Online || !sel.IsPurchasable || _profile == null) return; // no trusted server wallet: never sold online
            if (Balance(sel) < sel.Price) return;
            _confirming = sel;
            string avatarId = sel.Kind == CosmeticKind.Avatar ? sel.Id : EquippedAvatar;
            string frameId = sel.Kind == CosmeticKind.Frame ? sel.Id : EquippedFrame;
            int balance = Balance(sel);
            _view.ShowConfirm(_art.Avatar(avatarId), _art.Frame(frameId), avatarId, frameId, sel.Name,
                CosmeticCatalog.RarityName(sel.Rarity) + (sel.IsAnimated ? "  -  " + T("cos.animated", "ANIMATED") : string.Empty), CosmeticCatalog.RarityColor(sel.Rarity),
                CurrencyIcon(sel), Num(sel.Price), _text.F("cos.confirm.balance", "Balance {0}  ->  {1}", Num(balance), Num(balance - sel.Price)));
        }

        private void CancelConfirm()
        {
            if (_purchasing) return;
            _confirming = null;
            _view.HideConfirm();
        }

        private void HandleConfirm()
        {
            CosmeticDefinition sel = _confirming;
            if (sel == null || _purchasing || Online || _profile == null) return;
            _purchasing = true;
            _view.SetConfirmBusy(true);
            // price and currency come from the catalog, never from the UI; debit + ownership are one save on this device
            PlayerProfileService.CosmeticPurchaseOutcome outcome = _profile.TryPurchaseCosmetic(sel.Id, sel.Currency == CosmeticCurrency.Diamond, sel.Price);
            _purchasing = false;
            _confirming = null;
            _view.SetConfirmBusy(false);
            _view.HideConfirm();
            switch (outcome)
            {
                case PlayerProfileService.CosmeticPurchaseOutcome.Purchased:
                {
                    _walletChanged?.Invoke();
                    string avatarId = sel.Kind == CosmeticKind.Avatar ? sel.Id : EquippedAvatar;
                    string frameId = sel.Kind == CosmeticKind.Frame ? sel.Id : EquippedFrame;
                    _view.ShowReveal(_art.Avatar(avatarId), _art.Frame(frameId), avatarId, frameId, T("cos.reveal.title", "UNLOCKED!"), sel.Name,
                        "reveal_" + sel.Rarity.ToString().ToLowerInvariant(), sel.Rarity >= CosmeticRarity.Legendary ? 2.6f : 2f);
                    break;
                }
                case PlayerProfileService.CosmeticPurchaseOutcome.AlreadyOwned:
                    _toast?.Invoke(T("cos.err.owned", "You already own this."), true);
                    break;
                case PlayerProfileService.CosmeticPurchaseOutcome.InsufficientFunds:
                    _toast?.Invoke(sel.Currency == CosmeticCurrency.Diamond ? T("cos.nodiamond.toast", "Not enough diamonds.") : T("cos.nocoin.toast", "Not enough coins."), false);
                    break;
                default:
                    _toast?.Invoke(T("cos.err.purchase", "This item cannot be bought right now."), false);
                    break;
            }

            Render();
        }

        private string T(string key, string fallback) => _text.T(key, fallback);
    }
}
