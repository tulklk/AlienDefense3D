using AlienDefense.UI.MainMenu;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Rewards
{
    /// <summary>One reward card of the chest reward popup: rarity frame, soft glow, sharp icon (aspect kept), name and
    /// an amount that counts up. Has no Update: ChestRewardPopupView drives <see cref="Tick"/> while revealing, so a
    /// whole grid costs one Update. Counting uses TMP SetText with a number argument (no string garbage per frame).</summary>
    public sealed class RewardCardView : MonoBehaviour
    {
        [SerializeField]
        private CanvasGroup _group;

        [SerializeField]
        private RectTransform _body;

        [SerializeField]
        private Image _frame;

        [SerializeField]
        private Image _glow;

        [SerializeField]
        private Image _icon;

        [SerializeField]
        private Image _burst;

        [SerializeField]
        private TMP_Text _amount;

        [SerializeField]
        private TMP_Text _name;

        private const float PopDuration = 0.34f;
        private const float CountDuration = 0.45f;

        private int _target;
        private int _shown = -1;
        private float _time = -1f;
        private float _delay;
        private Color _glowColor;
        private bool _strongReveal;

        public bool Done => _time >= PopDuration + CountDuration;

        public void Bind(Sprite icon, Sprite frame, Color glow, string displayName, int amount, bool strongReveal)
        {
            _target = Mathf.Max(0, amount);
            _glowColor = glow;
            _strongReveal = strongReveal;
            if (_frame != null) _frame.sprite = frame;
            if (_icon != null)
            {
                _icon.sprite = icon;
                _icon.enabled = icon != null;
                _icon.preserveAspect = true;
            }

            if (_name != null)
            {
                _name.text = displayName;
                _name.gameObject.SetActive(!string.IsNullOrEmpty(displayName));
            }

            if (_glow != null) _glow.color = new Color(glow.r, glow.g, glow.b, 0f);
            if (_burst != null) _burst.color = new Color(glow.r, glow.g, glow.b, 0f);
        }

        /// <summary>Hidden, waiting <paramref name="delay"/> seconds before popping in.</summary>
        public void Arm(float delay)
        {
            _delay = delay;
            _time = -delay;
            _shown = -1;
            if (_group != null) _group.alpha = 0f;
            if (_body != null) _body.localScale = Vector3.one * 0.4f;
            if (_amount != null) _amount.SetText("x{0}", 0);
        }

        /// <summary>Advances the reveal; call every frame while the popup reveals.</summary>
        public void Tick(float dt)
        {
            if (Done)
            {
                return;
            }

            _time += dt;
            if (_time < 0f)
            {
                return;
            }

            // pop: scale 0.4 -> 1.12 -> 1 (ease out back), fade in, rise a little
            float p = Mathf.Clamp01(_time / PopDuration);
            float back = 1f + 2.4f * Mathf.Pow(p - 1f, 3f) + 1.4f * Mathf.Pow(p - 1f, 2f);
            if (_group != null) _group.alpha = Mathf.Clamp01(p * 2.5f);
            if (_body != null)
            {
                _body.localScale = Vector3.one * Mathf.LerpUnclamped(0.4f, 1f, back);
                _body.anchoredPosition = new Vector2(0f, (1f - p) * 40f);
            }

            // one glow flash as it lands, then a calm halo
            float flash = Mathf.Exp(-Mathf.Pow((_time - PopDuration * 0.8f) * 6f, 2f));
            if (_glow != null) _glow.color = new Color(_glowColor.r, _glowColor.g, _glowColor.b, 0.35f + 0.55f * flash);
            if (_burst != null)
            {
                float b = _strongReveal ? flash : flash * 0.5f;
                _burst.color = new Color(_glowColor.r, _glowColor.g, _glowColor.b, b);
                _burst.rectTransform.localScale = Vector3.one * (0.6f + p * (_strongReveal ? 1.1f : 0.7f));
            }

            // amount counts up after the icon landed
            float c = Mathf.Clamp01((_time - PopDuration * 0.6f) / CountDuration);
            int value = Mathf.RoundToInt(_target * (1f - Mathf.Pow(1f - c, 3f)));
            if (value != _shown && _amount != null && c > 0f)
            {
                _shown = value;
                if (c >= 1f) _amount.text = "x" + CurrencyFormatter.Format(_target);
                else _amount.SetText("x{0}", value);
            }
        }

        /// <summary>Jumps to the final look (skip).</summary>
        public void Finish()
        {
            _time = PopDuration + CountDuration;
            if (_group != null) _group.alpha = 1f;
            if (_body != null)
            {
                _body.localScale = Vector3.one;
                _body.anchoredPosition = Vector2.zero;
            }

            if (_glow != null) _glow.color = new Color(_glowColor.r, _glowColor.g, _glowColor.b, 0.35f);
            if (_burst != null) _burst.color = new Color(_glowColor.r, _glowColor.g, _glowColor.b, 0f);
            if (_amount != null) _amount.text = "x" + CurrencyFormatter.Format(_target);
            _shown = _target;
        }

        /// <summary>Last glow when the player presses Collect (0..1).</summary>
        public void SetCollectGlow(float k)
        {
            if (_glow != null) _glow.color = new Color(_glowColor.r, _glowColor.g, _glowColor.b, 0.35f + 0.65f * k);
        }
    }
}
