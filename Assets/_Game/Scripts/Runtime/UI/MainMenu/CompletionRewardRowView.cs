using System;
using System.Collections.Generic;
using AlienDefense.Meta;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.MainMenu
{
    /// <summary>One campaign level on the Completion Rewards list: preview thumbnail, level title + progress line and
    /// the three objective chests (Clear / 50%+ HP / Perfect). Dumb view: the presenter decides every state.</summary>
    public sealed class CompletionRewardRowView : MonoBehaviour
    {
        [Serializable]
        public sealed class ChestCell
        {
            public CanvasGroup Group;
            public Image Frame;
            public Image Chest;
            public GameObject Glow;
            public GameObject LockIcon;
            public GameObject Check;
            public Image[] RewardIcons;
            public TMP_Text[] RewardAmounts;
            public Button ClaimButton;
            public TMP_Text StateText;
        }

        [SerializeField]
        private Image _background;

        [SerializeField]
        private Image _preview;

        [SerializeField]
        private TMP_Text _previewFallbackText;

        [SerializeField]
        private GameObject _previewLock;

        [SerializeField]
        private Button _previewButton;

        [SerializeField]
        private TMP_Text _title;

        [SerializeField]
        private TMP_Text _status;

        [SerializeField]
        private GameObject _currentBadge;

        [SerializeField]
        private ChestCell[] _chests = new ChestCell[3];

        [Header("Sprites")]
        [SerializeField]
        private Sprite _chestClosed;

        [SerializeField]
        private Sprite _chestOpen;

        [SerializeField]
        private Sprite _frameIdle;

        [SerializeField]
        private Sprite _frameClaimable;

        [SerializeField]
        private Sprite _frameLocked;

        [SerializeField]
        private Sprite _rowNormal;

        [SerializeField]
        private Sprite _rowCurrent;

        private int _catalogIndex;

        public event Action<int, LevelObjectiveKind> ClaimClicked;
        public event Action<int> PreviewClicked;

        private void Awake()
        {
            for (int i = 0; i < _chests.Length; i++)
            {
                ChestCell cell = _chests[i];
                if (cell?.ClaimButton == null) continue;
                LevelObjectiveKind kind = KindAt(i);
                cell.ClaimButton.onClick.AddListener(() => ClaimClicked?.Invoke(_catalogIndex, kind));
            }

            if (_previewButton != null)
            {
                _previewButton.onClick.AddListener(() => PreviewClicked?.Invoke(_catalogIndex));
            }
        }

        public static LevelObjectiveKind KindAt(int chestIndex)
        {
            switch (chestIndex)
            {
                case 1: return LevelObjectiveKind.Hp50;
                case 2: return LevelObjectiveKind.Perfect;
                default: return LevelObjectiveKind.Clear;
            }
        }

        public void SetLevel(int catalogIndex, string title, string status, Sprite preview, bool levelUnlocked, bool isCurrent)
        {
            _catalogIndex = catalogIndex;
            if (_title != null) _title.text = title;
            if (_status != null) _status.text = status;
            if (_preview != null)
            {
                _preview.sprite = preview;
                _preview.enabled = preview != null;
                _preview.color = levelUnlocked ? Color.white : new Color(0.55f, 0.6f, 0.7f, 1f);
            }

            if (_previewFallbackText != null)
            {
                _previewFallbackText.gameObject.SetActive(preview == null);
                _previewFallbackText.text = (catalogIndex + 1).ToString();
            }

            if (_previewLock != null) _previewLock.SetActive(!levelUnlocked);
            if (_previewButton != null) _previewButton.interactable = true;
            if (_currentBadge != null) _currentBadge.SetActive(isCurrent);
            if (_background != null && _rowNormal != null)
            {
                _background.sprite = isCurrent && _rowCurrent != null ? _rowCurrent : _rowNormal;
            }
        }

        public void SetChest(int chestIndex, CompletionChestState state, IReadOnlyList<CompletionRewardIcon> rewards)
        {
            if (chestIndex < 0 || chestIndex >= _chests.Length || _chests[chestIndex] == null)
            {
                return;
            }

            ChestCell cell = _chests[chestIndex];
            bool claimable = state == CompletionChestState.Claimable;
            bool claimed = state == CompletionChestState.Claimed;

            if (cell.Group != null) cell.Group.alpha = state == CompletionChestState.LevelLocked ? 0.55f : 1f;
            if (cell.Frame != null)
            {
                cell.Frame.sprite = claimable ? _frameClaimable : state == CompletionChestState.LevelLocked ? _frameLocked : _frameIdle;
            }

            if (cell.Chest != null)
            {
                cell.Chest.sprite = claimed ? _chestOpen : _chestClosed;
                cell.Chest.color = state == CompletionChestState.NotAchieved || state == CompletionChestState.LevelLocked
                    ? new Color(0.62f, 0.68f, 0.8f, 1f)
                    : Color.white;
            }

            if (cell.Glow != null) cell.Glow.SetActive(claimable);
            if (cell.LockIcon != null) cell.LockIcon.SetActive(state == CompletionChestState.LevelLocked);
            if (cell.Check != null) cell.Check.SetActive(claimed);
            if (cell.ClaimButton != null) cell.ClaimButton.gameObject.SetActive(claimable);
            if (cell.StateText != null)
            {
                cell.StateText.gameObject.SetActive(!claimable);
                cell.StateText.text = state == CompletionChestState.Claimed ? "Claimed"
                    : state == CompletionChestState.LevelLocked ? "Locked"
                    : "Not achieved";
                cell.StateText.color = claimed ? new Color(0.55f, 1f, 0.5f, 1f) : new Color(0.78f, 0.86f, 1f, 1f);
            }

            int count = rewards?.Count ?? 0;
            for (int i = 0; i < cell.RewardIcons.Length; i++)
            {
                bool on = i < count && rewards[i].Icon != null;
                Image icon = cell.RewardIcons[i];
                if (icon != null)
                {
                    icon.transform.parent.gameObject.SetActive(on);
                    if (on)
                    {
                        icon.sprite = rewards[i].Icon;
                        icon.color = claimed ? new Color(1f, 1f, 1f, 0.55f) : Color.white;
                    }
                }

                if (on && i < cell.RewardAmounts.Length && cell.RewardAmounts[i] != null)
                {
                    cell.RewardAmounts[i].text = "x" + CurrencyFormatter.Format(rewards[i].Amount);
                }
            }
        }
    }
}
