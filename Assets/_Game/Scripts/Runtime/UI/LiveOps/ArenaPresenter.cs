using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AlienDefense.Core;
using AlienDefense.LiveOps;
using AlienDefense.Online.Social;
using AlienDefense.Towers;
using UnityEngine;

namespace AlienDefense.UI.LiveOps
{
    /// <summary>Galactic Arena (galactic_arena): OPPONENTS (real players near your rating + explicitly labelled AI practice drones), DEFENSE
    /// (your snapshot: map + up to 5 of YOUR unlocked towers at your permanent levels), HISTORY, FRIENDS (unranked Friends Challenge). The
    /// header always says whether battles are ranked: today they are PRACTICE (ranked rating needs server-validated combat).</summary>
    public sealed class ArenaPresenter : MonoBehaviour
    {
        [SerializeField] private Phase5PanelView _view;
        [SerializeField] private Sprite _arenaIcon;

        private readonly Phase5Row _row = new Phase5Row();
        private readonly List<ArenaTowerDto> _draft = new List<ArenaTowerDto>(5);
        private ApplicationServices _services;
        private ArenaService _arena;
        private ArenaOpponentsDto _opponents;
        private int _tab;
        private int _map;
        private bool _busy;
        private bool _draftLoaded;

        public bool IsAvailable => _arena != null && _view != null;
        public bool IsOpen => _view != null && _view.IsOpen;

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
            _view.RowSecondary += HandleSecondary;
        }

        public void Open()
        {
            if (!IsAvailable) return;
            _tab = 0;
            _view.SetTitle(T("arena.title", "GALACTIC ARENA"));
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

        private async Task ReloadAsync()
        {
            _view.SetStatus(T("arena.loading", "Scanning the arena..."), true, false);
            bool ok = await _arena.RefreshArenaAsync();
            if (this == null) return;
            if (!ok)
            {
                _view.SetStatus(T("arena.offline", "The arena needs a connection. Try again."), false, true);
                return;
            }

            if (!_draftLoaded)
            {
                _draft.Clear();
                if (_arena.Arena.hasDefense) _draft.AddRange(_arena.Arena.defense.towers);
                _map = Mathf.Max(0, _arena.Arena.maps.IndexOf(_arena.Arena.defense.map));
                _draftLoaded = true;
            }

            SocialResult<ArenaOpponentsDto> o = await _arena.OpponentsAsync();
            if (this == null) return;
            _opponents = o.Succeeded ? o.Value : null;
            _view.SetStatus(null, false, false);
            Render();
        }

        private void Render()
        {
            if (_view == null || !_view.IsOpen) return;
            ArenaStateDto a = _arena.Arena;
            _view.SetTabs(new[] { T("arena.tab.opponents", "OPPONENTS"), T("arena.tab.defense", "DEFENSE"), T("arena.tab.history", "HISTORY"), T("arena.tab.friends", "FRIENDS") }, _tab);
            _view.SetInput(false, null, null);
            for (int i = 0; i < 3; i++) _view.SetFooter(i, null, false);
            _view.BeginList();
            if (a == null)
            {
                _view.SetHeader(_arenaIcon, T("arena.title", "GALACTIC ARENA"), string.Empty, -1f, null);
                _view.EndList();
                return;
            }

            string mode = a.rankedEnabled ? T("arena.ranked", "RANKED") + "  -  " + a.division.name + "  -  " + a.rating : T("arena.practice", "PRACTICE SEASON - ranked rating is not enabled yet");
            _view.SetHeader(_arenaIcon, T("arena.headline", "BEAT THEIR DEFENSE SCORE"), mode + "  -  " + T("arena.tries", "tries today") + " " + a.attemptsLeft + "/" + a.attemptsPerDay, -1f, null);
            switch (_tab)
            {
                case 0:
                    if (!a.hasDefense) Row("hint", null, T("arena.setdef", "Set up your DEFENSE first so other commanders can challenge you."), null, null, null);
                    if (_opponents == null) { Row("none", null, T("arena.loading", "Scanning the arena..."), null, null, null); break; }
                    _view.AddSection(T("arena.players", "COMMANDERS"));
                    if (_opponents.opponents.Count == 0) Row("none", null, T("arena.noplayers", "No commanders with a defense near your rating right now - try the AI drones."), null, null, null);
                    foreach (ArenaOpponentDto o in _opponents.opponents)
                        Row("opp:" + o.token, null, o.name, "LV " + o.level + "  -  " + MapName(o.map) + "  -  " + Lineup(o.towers), T("arena.target", "Score to beat") + " " + o.target.ToString("N0"),
                            T("arena.challenge", "CHALLENGE"), a.attemptsLeft > 0 && !_busy);
                    _view.AddSection(T("arena.ai", "AI PRACTICE (not real players)"));
                    foreach (ArenaOpponentDto o in _opponents.ai)
                        Row("opp:" + o.token, null, o.name + "  [AI]", MapName(o.map) + "  -  " + Lineup(o.towers), T("arena.target", "Score to beat") + " " + o.target.ToString("N0"), T("arena.practicebtn", "PRACTICE"), !_busy);
                    _view.SetFooter(0, T("arena.refresh", "REFRESH"), !_busy);
                    break;
                case 1:
                    Row("map", null, T("arena.map", "Arena map"), MapName(a.maps.Count > 0 ? a.maps[_map % a.maps.Count] : ""), null, T("clan.change", "CHANGE"), true);
                    _view.AddSection(T("arena.lineup", "YOUR LINEUP") + " (" + _draft.Count + "/" + a.maxTowers + ")");
                    foreach (string id in a.approvedTowers)
                    {
                        TowerDefinition def = FindTower(id);
                        bool owned = def != null && _services.PlayerProfileService != null && _services.PlayerProfileService.IsTowerUnlocked(id);
                        if (!owned) continue; // only towers the player really owns
                        bool inLineup = _draft.Exists(t => t.id == id);
                        int lvl = LevelOf(def);
                        Row("tw:" + id, def.Icon, def.DisplayName, "LV " + lvl, null, inLineup ? T("arena.remove", "REMOVE") : T("arena.add", "ADD"), inLineup || _draft.Count < a.maxTowers, null, -1f, inLineup);
                    }

                    _view.SetFooter(1, T("arena.save", "SAVE DEFENSE"), _draft.Count > 0 && !_busy);
                    break;
                case 2:
                    if (a.history.Count == 0) Row("none", null, T("arena.nohistory", "No arena battles yet."), null, null, null);
                    foreach (ArenaHistoryDto h in a.history)
                        Row("h", null, (h.won ? T("arena.win", "WIN") : T("arena.loss", "LOSS")) + "  -  " + KindText(h.kind), h.score.ToString("N0") + " vs " + h.target.ToString("N0"),
                            a.rankedEnabled && h.delta != 0 ? (h.delta > 0 ? "+" : "") + h.delta : null, null, true, null, -1f, h.won);
                    break;
                default:
                    SocialService social = _services?.Social;
                    if (social == null || social.Relationships == null || social.Relationships.Friends.Count == 0)
                    {
                        Row("none", null, T("arena.nofriends", "Add friends to challenge their defenses (practice, no rewards)."), null, null, null);
                        break;
                    }

                    _view.AddSection(T("arena.friends.title", "FRIENDS CHALLENGE - practice, no rewards"));
                    foreach (SocialPerson f in social.Relationships.Friends)
                        if (f != null && !string.IsNullOrEmpty(f.MemberId)) Row("fr:" + f.MemberId, null, f.Name, null, null, T("arena.challenge", "CHALLENGE"), !_busy);
                    break;
            }

            _view.EndList();
        }

        private void Row(string key, Sprite icon, string title, string sub, string value, string primary, bool enabled = true, string secondary = null, float progress = -1f, bool highlight = false)
        {
            _row.Key = key; _row.Icon = icon; _row.Title = title; _row.Subtitle = sub; _row.Value = value; _row.Primary = primary; _row.PrimaryEnabled = enabled;
            _row.Secondary = secondary; _row.Progress = progress; _row.Highlight = highlight;
            _view.AddRow(_row);
        }

        private void HandleFooter(int index)
        {
            if (_busy) return;
            if (_tab == 0 && index == 0) _ = ReloadAsync();
            else if (_tab == 1 && index == 1) _ = SaveAsync();
        }

        private async Task SaveAsync()
        {
            ArenaStateDto a = _arena.Arena;
            if (a == null || a.maps.Count == 0) return;
            _busy = true;
            _view.SetStatus(T("arena.saving", "Saving defense..."), true, false);
            bool ok = await _arena.SaveDefenseAsync(a.maps[_map % a.maps.Count], _draft);
            _busy = false;
            if (this == null) return;
            _view.SetStatus(ok ? T("arena.saved", "Defense saved - other commanders can now challenge it.") : T("arena.savefail", "Could not save the defense."), false, false);
            Render();
        }

        private void HandlePrimary(string key)
        {
            if (string.IsNullOrEmpty(key) || _busy) return;
            if (key.StartsWith("opp:", StringComparison.Ordinal)) _ = StartAsync(key.Substring(4), null);
            else if (key.StartsWith("fr:", StringComparison.Ordinal)) _ = StartAsync(null, key.Substring(3));
            else if (key == "map" && _arena.Arena != null && _arena.Arena.maps.Count > 0) { _map = (_map + 1) % _arena.Arena.maps.Count; Render(); }
            else if (key.StartsWith("tw:", StringComparison.Ordinal))
            {
                string id = key.Substring(3);
                int i = _draft.FindIndex(t => t.id == id);
                if (i >= 0) _draft.RemoveAt(i);
                else if (_arena.Arena != null && _draft.Count < _arena.Arena.maxTowers) _draft.Add(new ArenaTowerDto { id = id, lvl = LevelOf(FindTower(id)) });
                Render();
            }
        }

        private void HandleSecondary(string key) { }

        private async Task StartAsync(string token, string friendId)
        {
            _busy = true;
            _view.SetStatus(T("arena.preparing", "Preparing the arena battle..."), true, false);
            try
            {
                BattleTicket ticket = await _arena.StartAsync(token, friendId, T("arena.title", "GALACTIC ARENA"));
                if (this == null) return;
                if (ticket == null || !ModeBattleLauncher.Launch(_services, ticket, null))
                {
                    _view.SetStatus(ticket == null ? Reason(_arena.LastReason) : T("arena.missing", "The arena mode is not in this build."), false, false);
                }
            }
            finally
            {
                _busy = false;
            }
        }

        private TowerDefinition FindTower(string id)
        {
            TowerCatalog catalog = _services?.TowerCatalog;
            if (catalog == null) return null;
            for (int i = 0; i < catalog.Count; i++)
            {
                TowerDefinition t = catalog.GetTower(i);
                if (t != null && t.Id == id) return t;
            }

            // Collection towers live on the Defense config's cards, not in the base catalog (an AI or a commander may field them).
            DefenseMetaConfig config = catalog.DefenseConfig;
            for (int i = 0; config != null && i < config.ComingSoonCardCount; i++)
            {
                TowerDefinition t = config.GetComingSoonCard(i).Tower;
                if (t != null && t.Id == id) return t;
            }

            return null;
        }

        private int LevelOf(TowerDefinition def)
        {
            if (def == null || _services?.PlayerProfileService == null || _services.TowerCatalog == null) return 1;
            var meta = new TowerMetaUpgradeService(_services.PlayerProfileService, _services.TowerCatalog.DefenseConfig);
            return Mathf.Clamp(meta.GetCurrentLevelIndex(def) + 1, 1, 10);
        }

        private string Lineup(List<ArenaTowerDto> towers)
        {
            if (towers == null || towers.Count == 0) return "-";
            var names = new List<string>(towers.Count);
            foreach (ArenaTowerDto t in towers)
            {
                TowerDefinition d = FindTower(t.id);
                names.Add((d != null ? d.DisplayName : t.id) + " " + t.lvl);
            }

            return string.Join(", ", names);
        }

        private string MapName(string levelId)
        {
            int i = _services?.LevelCatalog != null ? _services.LevelCatalog.IndexOf(levelId) : -1;
            return i >= 0 ? T("arena.map.n", "Map") + " " + (i + 1) : levelId;
        }

        private string KindText(string kind) => kind == "ai" ? T("arena.kind.ai", "AI practice") : kind == "friend" ? T("arena.kind.friend", "Friends Challenge") : T("arena.kind.player", "Commander");

        private string Reason(string reason)
        {
            switch (reason)
            {
                case "no_attempts": return T("arena.err.tries", "No arena tries left today.");
                case "no_defense": return T("arena.err.nodef", "That commander has no defense set.");
                case "not_friends": return T("arena.err.friends", "You can only challenge friends.");
                case "opponent_not_found": return T("arena.err.opp", "Opponent list expired - refresh.");
                case "rate_limited": return T("clan.err.rate", "Too many requests - wait a moment.");
                default: return T("clan.err.generic", "Something went wrong. Try again.");
            }
        }

        private string T(string key, string fallback) => _services?.Localization == null ? fallback : _services.Localization.Get(key, fallback);
    }
}
