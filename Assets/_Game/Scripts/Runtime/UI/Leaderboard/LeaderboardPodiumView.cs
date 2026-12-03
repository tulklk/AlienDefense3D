using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Leaderboard
{
    /// <summary>Top-3 podium (2 - 1 - 3, the winner highest in the middle): layered UI platforms, avatar, name, score,
    /// crown / medals, glow. A missing place shows an honest empty slot - never a made-up player. Light animation on
    /// unscaled time: the crown bobs, the winner's glow pulses, slots pop in when shown.</summary>
    public sealed class LeaderboardPodiumView : MonoBehaviour
    {
        [Serializable]
        public struct Slot
        {
            public RectTransform Root;
            public Button Button;
            public Image Avatar;
            public TMP_Text Name;
            public TMP_Text Score;
            public TMP_Text Detail;
            public GameObject Filled;
            public GameObject Empty;
            public Image Glow;
        }

        [Tooltip("0 = first place (centre), 1 = second (left), 2 = third (right).")]
        [SerializeField] private Slot[] _slots = new Slot[3];
        [SerializeField] private RectTransform _crown;
        [SerializeField] private RectTransform _sparkles;

        private float _t;
        private float _popT = 1f;
        private Vector2 _crownBase;
        private bool _crownCached;

        public event Action<int> SlotClicked;

        /// <summary>Settings > Reduced motion: no bob / pulse / sparkle spin / pop (final pose at once).</summary>
        public bool ReducedMotion { get; set; }

        private void Awake()
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                int place = i;
                if (_slots[i].Button != null) _slots[i].Button.onClick.AddListener(() => SlotClicked?.Invoke(place));
            }
        }

        public void SetSlot(int place, Sprite avatar, string name, string score, string detail)
        {
            if (place < 0 || place >= _slots.Length) return;
            Slot s = _slots[place];
            if (s.Filled != null) s.Filled.SetActive(true);
            if (s.Empty != null) s.Empty.SetActive(false);
            if (s.Avatar != null)
            {
                s.Avatar.sprite = avatar;
                s.Avatar.enabled = avatar != null;
            }

            if (s.Name != null) s.Name.text = name;
            if (s.Score != null) s.Score.text = score;
            if (s.Detail != null) s.Detail.text = detail;
            if (s.Button != null) s.Button.interactable = true;
        }

        public void SetEmpty(int place)
        {
            if (place < 0 || place >= _slots.Length) return;
            Slot s = _slots[place];
            if (s.Filled != null) s.Filled.SetActive(false);
            if (s.Empty != null) s.Empty.SetActive(true);
            if (s.Button != null) s.Button.interactable = false;
            if (place == 0 && _crown != null) _crown.gameObject.SetActive(false);
        }

        public void SetCrownVisible(bool visible)
        {
            if (_crown != null) _crown.gameObject.SetActive(visible);
            if (_sparkles != null) _sparkles.gameObject.SetActive(visible);
        }

        /// <summary>Entrance 2 - 1 - 3 order: second place rises first, the winner lands last and brightest.</summary>
        public void PlayPop()
        {
            if (ReducedMotion)
            {
                _popT = 1f;
                for (int i = 0; i < _slots.Length; i++)
                {
                    if (_slots[i].Root != null) _slots[i].Root.localScale = Vector3.one;
                }

                return;
            }

            _popT = 0f;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (ReducedMotion)
            {
                if (_crown != null && _crownCached) _crown.anchoredPosition = _crownBase;
                if (_crown != null) _crown.localRotation = Quaternion.identity;
                return;
            }

            _t += dt;
            if (_crown != null && _crown.gameObject.activeInHierarchy)
            {
                if (!_crownCached)
                {
                    _crownBase = _crown.anchoredPosition;
                    _crownCached = true;
                }

                _crown.anchoredPosition = _crownBase + new Vector2(0f, Mathf.Sin(_t * 2f) * 5f);
                _crown.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(_t * 1.5f) * 3f);
            }

            if (_slots.Length > 0 && _slots[0].Glow != null)
            {
                // soft golden breathing (no flashing)
                Color c = _slots[0].Glow.color;
                c.a = 0.32f + 0.14f * Mathf.Sin(_t * 2f);
                _slots[0].Glow.color = c;
            }

            if (_sparkles != null && _sparkles.gameObject.activeInHierarchy)
            {
                _sparkles.localRotation = Quaternion.Euler(0f, 0f, _t * 8f);
            }

            if (_popT < 1f)
            {
                _popT = Mathf.Min(1f, _popT + dt / 0.6f);
                for (int i = 0; i < _slots.Length; i++)
                {
                    if (_slots[i].Root == null) continue;
                    // 2 - 1 - 3: second place (index 1) first, the winner (0) last
                    float delay = i == 1 ? 0f : i == 2 ? 0.12f : 0.24f;
                    float local = Mathf.Clamp01((_popT - delay) / 0.7f);
                    float s = local < 1f ? 1f + 2.2f * Mathf.Pow(local - 1f, 3f) + 1.2f * Mathf.Pow(local - 1f, 2f) : 1f;
                    _slots[i].Root.localScale = Vector3.one * Mathf.LerpUnclamped(0.6f, 1f, s);
                }
            }
        }
    }
}
