using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Missions
{
    /// <summary>Daily / weekly milestone track: a points bar with up to four chest nodes. A node is a button only
    /// when its chest is claimable (pulsing gold glow); claimed nodes show the open chest + tick.</summary>
    public sealed class MilestoneBarView : MonoBehaviour
    {
        [Serializable]
        public struct Node
        {
            public RectTransform Root;
            public Button Button;
            public Image Chest;
            public Image Glow;
            public GameObject Check;
            public TMP_Text PointsLabel;
        }

        [SerializeField] private RectTransform _fill;
        [Tooltip("Optional energy pulse travelling along the filled pipeline.")]
        [SerializeField] private RectTransform _glint;
        [SerializeField] private TMP_Text _pointsText;
        [SerializeField] private Node[] _nodes = Array.Empty<Node>();
        [SerializeField] private Sprite _chestClosed;
        [SerializeField] private Sprite _chestOpen;
        [Tooltip("Optional chest art while the milestone is claimable (official RewardChests). Empty = the closed chest.")]
        [SerializeField] private Sprite _chestReady;

        [Tooltip("Chest tint while its points are not reached yet (available = full colour + glow, claimed = open chest + check).")]
        [SerializeField] private Color _lockedChestTint = Color.white;

        private readonly string[] _ids = new string[4];
        private readonly bool[] _ready = new bool[4];
        private float _pulse;
        private float _shownFill;
        private float _targetFill;

        public event Action<string> MilestoneClicked;

        private void Awake()
        {
            for (int i = 0; i < _nodes.Length; i++)
            {
                int index = i;
                if (_nodes[i].Button != null)
                {
                    _nodes[i].Button.onClick.AddListener(() => HandleClick(index));
                }
            }
        }

        public int NodeCount => _nodes.Length;

        /// <param name="pointsText">Localized "{points} / {max} pts" line; null = English default.</param>
        public void SetPoints(int points, int maxPoints, string pointsText = null)
        {
            if (_pointsText != null) _pointsText.text = pointsText ?? points + " / " + maxPoints + " pts";
            _targetFill = maxPoints > 0 ? Mathf.Clamp01((float)points / maxPoints) : 0f;
        }

        private void OnEnable()
        {
            // Write the fill once even when the target equals the eased value (both 0 on a fresh day): Update only
            // writes while easing, so the builder's placeholder width would otherwise stay on screen.
            if (_fill != null) _fill.anchorMax = new Vector2(_shownFill, 1f);
        }

        /// <summary>Places node <paramref name="index"/> at its threshold along the bar.</summary>
        public void SetNode(int index, string milestoneId, int required, int maxPoints, bool ready, bool claimed)
        {
            if (index < 0 || index >= _nodes.Length || index >= _ids.Length) return;
            Node n = _nodes[index];
            _ids[index] = milestoneId;
            _ready[index] = ready;
            if (n.Root != null)
            {
                n.Root.gameObject.SetActive(true);
                float x = maxPoints > 0 ? Mathf.Clamp01((float)required / maxPoints) : 0f;
                n.Root.anchorMin = n.Root.anchorMax = new Vector2(x, 0.5f);
                n.Root.anchoredPosition = new Vector2(0f, n.Root.anchoredPosition.y);
            }

            if (n.Chest != null)
            {
                n.Chest.sprite = claimed ? _chestOpen : ready && _chestReady != null ? _chestReady : _chestClosed;
                n.Chest.color = ready || claimed ? Color.white : _lockedChestTint;
            }
            if (n.Check != null) n.Check.SetActive(claimed);
            if (n.Glow != null) n.Glow.gameObject.SetActive(ready);
            if (n.Button != null) n.Button.interactable = ready;
            if (n.PointsLabel != null) n.PointsLabel.text = required.ToString();
        }

        public void HideNodesFrom(int index)
        {
            for (int i = Mathf.Max(0, index); i < _nodes.Length; i++)
            {
                if (_nodes[i].Root != null) _nodes[i].Root.gameObject.SetActive(false);
                if (i < _ready.Length) _ready[i] = false;
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (!Mathf.Approximately(_shownFill, _targetFill))
            {
                _shownFill = Mathf.MoveTowards(_shownFill, _targetFill, dt * 1.2f);
                if (_fill != null) _fill.anchorMax = new Vector2(_shownFill, 1f);
            }

            _pulse += dt;
            if (_glint != null)
            {
                float u = Mathf.Repeat(_pulse * 0.45f, 1.2f) - 0.1f;
                _glint.anchorMin = _glint.anchorMax = new Vector2(Mathf.Clamp01(u) * _shownFill, 0.5f);
                _glint.gameObject.SetActive(_shownFill > 0.02f);
            }

            float p = 0.5f + 0.5f * Mathf.Sin(_pulse * 4.5f);
            for (int i = 0; i < _nodes.Length && i < _ready.Length; i++)
            {
                if (!_ready[i]) continue;
                if (_nodes[i].Glow != null)
                {
                    Color c = _nodes[i].Glow.color;
                    c.a = Mathf.Lerp(0.35f, 0.9f, p);
                    _nodes[i].Glow.color = c;
                }

                if (_nodes[i].Chest != null)
                {
                    _nodes[i].Chest.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(_pulse * 9f) * 6f * p);
                }
            }
        }

        private void HandleClick(int index)
        {
            if (index < _ids.Length && _ready[index] && !string.IsNullOrEmpty(_ids[index]))
            {
                MilestoneClicked?.Invoke(_ids[index]);
            }
        }
    }
}
