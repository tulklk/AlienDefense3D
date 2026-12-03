using System;
using AlienDefense.Meta.Saucers;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Saucers
{
    /// <summary>What one ALL SAUCERS cell shows (computed by the presenter from SaucerService).</summary>
    public struct SaucerCardState
    {
        public bool Owned, Equipped, Selected, Ready, Max;
        public int Stars, Cards, CardsGoal;
    }

    /// <summary>One cell of the ALL SAUCERS grid: the saucer's own card artwork, rarity frame, name, lock, EQUIPPED
    /// badge, stars, Saucer Card progress (card icon + count / goal), READY glow and an animated selection outline.
    /// Nothing is baked into the artwork. The selection lift scales the inner body only, so the grid never re-layouts
    /// (no ScrollRect jump).</summary>
    public sealed class SaucerCardView : MonoBehaviour
    {
        [SerializeField] private Button _button;
        [SerializeField] private RectTransform _body;
        [SerializeField] private Image _frame;
        [SerializeField] private Image _art;
        [SerializeField] private Image _nameStrip;
        [SerializeField] private TMP_Text _name;
        [SerializeField] private GameObject _lock;
        [SerializeField] private GameObject _equipped;
        [SerializeField] private Image _selection;
        [SerializeField] private GameObject _readyGlow;
        [SerializeField] private Image[] _stars = Array.Empty<Image>();
        [SerializeField] private Image _progressFill;
        [SerializeField] private Image _cardIcon;
        [SerializeField] private TMP_Text _progressLabel;
        [SerializeField] private Sprite _starOn;
        [SerializeField] private Sprite _starOff;
        [SerializeField] private Image _thumbFrame;
        [SerializeField] private Image _artBorder;

        /// <summary>Progress fill: anchor-driven for sliced bars (square corners stay crisp), fillAmount for Filled images.</summary>
        public static void SetFill(Image fill, float t)
        {
            if (fill == null) return;
            t = Mathf.Clamp01(t);
            if (fill.type == Image.Type.Filled) { fill.fillAmount = t; return; }
            fill.enabled = t > 0.001f;
            RectTransform r = fill.rectTransform;
            r.anchorMax = new Vector2(t, r.anchorMax.y);
        }

        private Tween _pulse;
        private bool _selected;

        public event Action Clicked;

        private void Awake()
        {
            if (_button != null) _button.onClick.AddListener(() => Clicked?.Invoke());
        }

        private void OnDisable()
        {
            _pulse?.Kill();
            _pulse = null;
        }

        public void Set(SaucerDefinition saucer, SaucerCardState state)
        {
            Color rarity = SaucerDefinition.RarityColor(saucer.Rarity);
            if (_frame != null) _frame.color = rarity;
            if (_nameStrip != null) _nameStrip.color = Color.Lerp(rarity, Color.black, 0.35f);
            if (_name != null) _name.text = saucer.DisplayName;
            if (_art != null)
            {
                _art.sprite = saucer.CardArt;
                _art.enabled = saucer.CardArt != null;
                _art.color = state.Owned ? Color.white : new Color(0.78f, 0.8f, 0.88f, 1f); // locked stays readable
            }

            if (_lock != null) _lock.SetActive(!state.Owned);
            if (_equipped != null) _equipped.SetActive(state.Equipped);
            if (_readyGlow != null) _readyGlow.SetActive(state.Ready);
            for (int i = 0; i < _stars.Length; i++)
            {
                if (_stars[i] == null) continue;
                _stars[i].gameObject.SetActive(state.Owned);
                _stars[i].sprite = i < state.Stars ? _starOn : _starOff;
            }

            if (_cardIcon != null)
            {
                _cardIcon.sprite = saucer.CardArt;
                _cardIcon.enabled = saucer.CardArt != null;
            }

            if (_thumbFrame != null) _thumbFrame.color = rarity;
            if (_artBorder != null) _artBorder.color = Color.Lerp(rarity, Color.white, 0.35f);
            SetFill(_progressFill, state.Max ? 1f : state.CardsGoal > 0 ? state.Cards / (float)state.CardsGoal : 0f);
            if (_progressFill != null) _progressFill.color = state.Max ? new Color(0.95f, 0.62f, 0.1f) : state.Ready ? new Color(0.2f, 0.72f, 0.28f) : new Color(0.13f, 0.5f, 0.95f);
            if (_progressLabel != null) _progressLabel.text = state.Max ? "MAX" : state.CardsGoal > 0 ? state.Cards + "/" + state.CardsGoal : state.Cards.ToString();
            SetSelected(state.Selected);
        }

        private void SetSelected(bool selected)
        {
            if (_selection != null) _selection.gameObject.SetActive(selected);
            if (_body != null) _body.localScale = selected ? Vector3.one * 1.04f : Vector3.one;
            if (selected == _selected && (_pulse != null || !selected)) return;
            _selected = selected;
            _pulse?.Kill();
            _pulse = null;
            if (selected && _selection != null && isActiveAndEnabled)
            {
                _selection.color = new Color(0.5f, 1f, 1f, 1f);
                Image outline = _selection; // DOTween UI module is not referenced by the runtime assembly: tween the alpha
                _pulse = DOTween.To(() => outline.color.a, a => { Color c = outline.color; c.a = a; outline.color = c; }, 0.45f, 0.6f)
                    .SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine).SetUpdate(true).SetTarget(outline);
            }
        }

#if UNITY_EDITOR
        public void EditorSetupThumbFrame(Image frame) => _thumbFrame = frame;
        public void EditorSetupArtBorder(Image border) => _artBorder = border;

        public void EditorSetup(Button button, RectTransform body, Image frame, Image art, Image nameStrip, TMP_Text name, GameObject lockIcon, GameObject equipped,
            Image selection, GameObject readyGlow, Image[] stars, Image progressFill, Image cardIcon, TMP_Text progressLabel, Sprite starOn, Sprite starOff)
        {
            _button = button; _body = body; _frame = frame; _art = art; _nameStrip = nameStrip; _name = name; _lock = lockIcon; _equipped = equipped;
            _selection = selection; _readyGlow = readyGlow; _stars = stars; _progressFill = progressFill; _cardIcon = cardIcon; _progressLabel = progressLabel;
            _starOn = starOn; _starOff = starOff;
        }
#endif
    }
}
