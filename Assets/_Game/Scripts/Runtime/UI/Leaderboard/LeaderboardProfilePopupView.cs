using System;
using AlienDefense.Leaderboards;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Leaderboard
{
    /// <summary>Commander profile: avatar, nickname (editable for the current player), rank, campaign stats, earned
    /// honor emblems, best level records, and PUBLIC LEADERBOARD VISIBILITY (Public / Private with an honest sync
    /// line). Public data only - never inventory, currencies, purchases, e-mail or device ids.</summary>
    public sealed class LeaderboardProfilePopupView : MonoBehaviour
    {
        [Serializable]
        public struct Stat
        {
            public TMP_Text Label;
            public TMP_Text Value;
        }

        [SerializeField] private RectTransform _window;
        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _backdrop;
        [SerializeField] private Image _avatar;
        [SerializeField] private TMP_Text _name;
        [SerializeField] private TMP_Text _rank;
        [SerializeField] private TMP_Text _source;
        [SerializeField] private Stat[] _stats = Array.Empty<Stat>();
        [SerializeField] private TMP_Text _records;
        [SerializeField] private GameObject _emptyRoot;
        [SerializeField] private Image[] _honorEmblems = Array.Empty<Image>();

        [Header("Nickname")]
        [SerializeField] private GameObject _nameEditRoot;
        [SerializeField] private TMP_InputField _nameInput;
        [SerializeField] private Button _nameSave;
        [SerializeField] private TMP_Text _nameHint;

        [Header("Privacy")]
        [SerializeField] private GameObject _privacyRoot;
        [SerializeField] private Button _publicButton;
        [SerializeField] private Button _privateButton;
        [SerializeField] private Image _publicBackground;
        [SerializeField] private Image _privateBackground;
        [SerializeField] private Sprite _optionOn;
        [SerializeField] private Sprite _optionOff;
        [SerializeField] private TMP_Text _privacyStatus;
        [SerializeField] private TMP_Text _privacyExplain;

        [Serializable]
        public struct RecordRow
        {
            public GameObject Root;
            public Image Background;
            public Image Medal;
            public TMP_Text Rank;
            public Image Thumb;
            public TMP_Text Name;
            public TMP_Text Detail;
            public TMP_Text Score;
            public GameObject Perfect;
        }

        public enum SyncState
        {
            Info,
            Pending,
            Synced,
            Problem
        }

        public enum HintState
        {
            Neutral,
            Valid,
            Busy,
            Error
        }

        [Header("V4 layout (optional)")]
        [Tooltip("Ranking-only plate behind the portrait; shown when the real equipped cosmetic frame is not known.")]
        [SerializeField] private Image _framePlate;
        [Tooltip("The player's REAL equipped cosmetic frame (read only; never changed here).")]
        [SerializeField] private Image _equippedFrame;
        [SerializeField] private Image[] _statIcons = Array.Empty<Image>();
        [SerializeField] private Sprite _seasonNeutralIcon;
        [SerializeField] private TMP_Text _honorsCount;
        [SerializeField] private TMP_Text _honorsEmpty;
        [SerializeField] private RecordRow[] _recordRows = Array.Empty<RecordRow>();
        [SerializeField] private Sprite _rowGold;
        [SerializeField] private Sprite _rowSilver;
        [SerializeField] private Sprite _rowBronze;
        [SerializeField] private Sprite _rowStandard;
        [SerializeField] private Sprite _medalGold;
        [SerializeField] private Sprite _medalSilver;
        [SerializeField] private Sprite _medalBronze;
        [SerializeField] private Image _syncIcon;
        [SerializeField] private Sprite _syncInfo;
        [SerializeField] private Sprite _syncPending;
        [SerializeField] private Sprite _syncDone;
        [SerializeField] private Sprite _syncProblem;
        [SerializeField] private GameObject _publicCheck;
        [SerializeField] private GameObject _privateCheck;
        [SerializeField] private ScrollRect _scroll;

        private float _popT = 1f;

        public event Action<string> NameSubmitted;
        /// <summary>Raised while typing (display-only validation; nothing is saved until SAVE).</summary>
        public event Action<string> NameEdited;
        public event Action<bool> VisibilityChosen;

        public bool IsOpen => gameObject.activeSelf;

        private void Awake()
        {
            if (_closeButton != null) _closeButton.onClick.AddListener(Hide);
            if (_backdrop != null) _backdrop.onClick.AddListener(Hide);
            if (_nameSave != null) _nameSave.onClick.AddListener(() => NameSubmitted?.Invoke(_nameInput != null ? _nameInput.text : string.Empty));
            if (_publicButton != null) _publicButton.onClick.AddListener(() => VisibilityChosen?.Invoke(true));
            if (_privateButton != null) _privateButton.onClick.AddListener(() => VisibilityChosen?.Invoke(false));
            if (_nameInput != null) _nameInput.onValueChanged.AddListener(v => NameEdited?.Invoke(v));
        }

        public void Show(PlayerPublicProfile profile, Sprite avatar, string rankText, Func<int, string> levelName)
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            _popT = 0f;
            if (profile == null) profile = new PlayerPublicProfile();
            if (_avatar != null)
            {
                _avatar.sprite = avatar;
                _avatar.enabled = avatar != null;
            }

            if (_name != null) _name.text = string.IsNullOrEmpty(profile.DisplayName) ? "Commander" : profile.DisplayName;
            if (_rank != null) _rank.text = rankText;
            if (_nameEditRoot != null) _nameEditRoot.SetActive(profile.IsCurrentPlayer);
            if (_privacyRoot != null) _privacyRoot.SetActive(profile.IsCurrentPlayer);
            if (_nameInput != null)
            {
                _nameInput.text = profile.DisplayName ?? string.Empty;
                _nameInput.characterLimit = 18;
            }

            if (_emptyRoot != null) _emptyRoot.SetActive(!profile.HasPublicData);
            if (_scroll != null) _scroll.verticalNormalizedPosition = 1f;
            if (_records != null)
            {
                var sb = new System.Text.StringBuilder(160);
                int shown = 0;
                for (int i = 0; i < profile.BestRecords.Count && shown < 5; i++, shown++)
                {
                    LeaderboardEntry e = profile.BestRecords[i];
                    if (sb.Length > 0) sb.Append('\n');
                    sb.Append(levelName != null ? levelName(e.LevelNumber) : "Level " + e.LevelNumber)
                      .Append("   <color=#FFD45B>").Append(e.Score.ToString("N0")).Append("</color>")
                      .Append("   ").Append(e.HpPercent).Append("% HP");
                    if (e.HpPercent >= 100) sb.Append("  <color=#73FF8C>PERFECT</color>");
                }

                _records.text = sb.ToString();
                _records.gameObject.SetActive(shown > 0);
            }
        }

        /// <summary>Portrait plus the player's real equipped frame (null = unknown: the neutral ranking plate is shown instead).</summary>
        public void SetAvatar(Sprite portrait, Sprite equippedFrame)
        {
            if (_avatar != null)
            {
                _avatar.sprite = portrait;
                _avatar.enabled = portrait != null;
            }

            if (_equippedFrame != null)
            {
                _equippedFrame.sprite = equippedFrame;
                _equippedFrame.enabled = equippedFrame != null;
            }

            if (_framePlate != null) _framePlate.enabled = equippedFrame == null || _equippedFrame == null;
        }

        /// <summary>Season Rank card: the official rank badge, or the neutral season icon when no rank is held / no season runs.</summary>
        public void SetSeasonStat(string label, string value, Sprite badge)
        {
            SetStat(5, label, value);
            if (_statIcons.Length > 5 && _statIcons[5] != null)
            {
                _statIcons[5].sprite = badge != null ? badge : _seasonNeutralIcon;
                _statIcons[5].color = Color.white;
            }
        }

        public Sprite StatIcon(int i) => i >= 0 && i < _statIcons.Length && _statIcons[i] != null ? _statIcons[i].sprite : null;

        public void SetHonorsSummary(string count, string emptyText)
        {
            if (_honorsCount != null) _honorsCount.text = count;
            if (_honorsEmpty != null)
            {
                _honorsEmpty.gameObject.SetActive(!string.IsNullOrEmpty(emptyText));
                _honorsEmpty.text = emptyText ?? string.Empty;
            }
        }

        public int RecordRowCount => _recordRows.Length;

        /// <summary>One best-record card (index 0 = highest record; medal for the first three, like Personal Records).
        /// Null name hides the card.</summary>
        public void SetRecord(int index, Sprite thumb, string name, string detail, string score, bool perfect)
        {
            if (index < 0 || index >= _recordRows.Length) return;
            RecordRow r = _recordRows[index];
            bool show = !string.IsNullOrEmpty(name);
            if (r.Root != null) r.Root.SetActive(show);
            if (!show) return;
            Sprite medal = index == 0 ? _medalGold : index == 1 ? _medalSilver : index == 2 ? _medalBronze : null;
            if (r.Medal != null)
            {
                r.Medal.sprite = medal;
                r.Medal.gameObject.SetActive(medal != null);
            }

            if (r.Rank != null)
            {
                r.Rank.text = (index + 1).ToString();
                r.Rank.gameObject.SetActive(medal == null);
            }

            if (r.Background != null)
            {
                Sprite bg = index == 0 ? _rowGold : index == 1 ? _rowSilver : index == 2 ? _rowBronze : _rowStandard;
                if (bg != null) r.Background.sprite = bg;
            }

            if (r.Thumb != null)
            {
                r.Thumb.sprite = thumb;
                r.Thumb.enabled = thumb != null;
            }

            if (r.Name != null) r.Name.text = name;
            if (r.Detail != null) r.Detail.text = detail;
            if (r.Score != null) r.Score.text = score;
            if (r.Perfect != null) r.Perfect.SetActive(perfect);
        }

        public void SetSource(string text)
        {
            if (_source != null) _source.text = text;
        }

        public void SetStat(int i, string label, string value)
        {
            if (i < 0 || i >= _stats.Length) return;
            if (_stats[i].Label != null) _stats[i].Label.text = label;
            if (_stats[i].Value != null) _stats[i].Value.text = value;
        }

        public int HonorSlots => _honorEmblems.Length;

        public void SetHonor(int i, Sprite emblem)
        {
            if (i < 0 || i >= _honorEmblems.Length || _honorEmblems[i] == null) return;
            _honorEmblems[i].gameObject.SetActive(emblem != null);
            _honorEmblems[i].sprite = emblem;
        }

        public void SetName(string name)
        {
            if (_name != null) _name.text = name;
            if (_nameInput != null) _nameInput.text = name;
        }

        public void SetNameHint(string text, bool error) => SetNameHint(text, error ? HintState.Error : HintState.Neutral);

        public void SetNameHint(string text, HintState state)
        {
            if (_nameHint == null) return;
            _nameHint.text = text;
            _nameHint.color = state == HintState.Error ? new Color(1f, 0.42f, 0.46f)
                : state == HintState.Valid ? new Color(0.45f, 1f, 0.55f)
                : state == HintState.Busy ? new Color(1f, 0.85f, 0.4f)
                : new Color(0.78f, 0.88f, 1f);
        }

        public string NameHintText => _nameHint != null ? _nameHint.text : string.Empty;

        public string NameInputText => _nameInput != null ? _nameInput.text : string.Empty;

        public void SetVisibility(bool isPublic, string status, string explanation, SyncState sync)
        {
            SetVisibility(isPublic, status, explanation);
            if (_syncIcon != null)
            {
                Sprite icon = sync == SyncState.Synced ? _syncDone : sync == SyncState.Pending ? _syncPending : sync == SyncState.Problem ? _syncProblem : _syncInfo;
                _syncIcon.sprite = icon;
                _syncIcon.enabled = icon != null;
            }
        }

        public void SetVisibility(bool isPublic, string status, string explanation)
        {
            if (_publicCheck != null) _publicCheck.SetActive(isPublic);   // not colour alone: the chosen option carries a check
            if (_privateCheck != null) _privateCheck.SetActive(!isPublic);
            if (_publicBackground != null && _optionOn != null) _publicBackground.sprite = isPublic ? _optionOn : _optionOff;
            if (_privateBackground != null && _optionOn != null) _privateBackground.sprite = isPublic ? _optionOff : _optionOn;
            if (_privacyStatus != null) _privacyStatus.text = status;
            if (_privacyExplain != null) _privacyExplain.text = explanation;
        }

        public void Hide() => gameObject.SetActive(false);

        private void Update()
        {
            if (_popT >= 1f || _window == null) return;
            _popT = Mathf.Min(1f, _popT + Time.unscaledDeltaTime / 0.2f);
            float s = 1f + 2.2f * Mathf.Pow(_popT - 1f, 3f) + 1.2f * Mathf.Pow(_popT - 1f, 2f);
            _window.localScale = Vector3.one * Mathf.LerpUnclamped(0.85f, 1f, s);
        }
    }
}
