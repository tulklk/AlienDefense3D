using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Profile
{
    /// <summary>The hologram landing pad under the profile UFO: two flattened rings turning slowly in opposite
    /// directions, a softly breathing glow and a handful of energy motes rising off the pad. Independent looping
    /// tweens (DOTween forbids infinite loops nested in a Sequence), started when the screen shows and killed when it
    /// hides - nothing runs while the Profile is closed.</summary>
    public sealed class ProfileHeroFx : MonoBehaviour
    {
        [SerializeField] private RectTransform _outerRing;
        [SerializeField] private RectTransform _innerRing;
        [SerializeField] private Image _glow;
        [SerializeField] private RectTransform[] _motes = Array.Empty<RectTransform>();
        [SerializeField, Min(1f)] private float _ringSeconds = 24f;
        [SerializeField, Min(10f)] private float _moteRise = 260f;
        [SerializeField, Min(10f)] private float _padHalfWidth = 300f;

        private readonly List<Tween> _tweens = new List<Tween>(16);

        public void Wire(RectTransform outer, RectTransform inner, Image glow, RectTransform[] motes)
        {
            _outerRing = outer;
            _innerRing = inner;
            _glow = glow;
            _motes = motes;
        }

        private void OnEnable()
        {
            KillAll();
            if (_outerRing != null)
            {
                _outerRing.localRotation = Quaternion.identity;
                _tweens.Add(_outerRing.DOLocalRotate(new Vector3(0f, 0f, -360f), _ringSeconds, RotateMode.FastBeyond360)
                    .SetEase(Ease.Linear).SetLoops(-1).SetUpdate(true).SetLink(gameObject));
            }

            if (_innerRing != null)
            {
                _innerRing.localRotation = Quaternion.identity;
                _tweens.Add(_innerRing.DOLocalRotate(new Vector3(0f, 0f, 360f), _ringSeconds * 0.7f, RotateMode.FastBeyond360)
                    .SetEase(Ease.Linear).SetLoops(-1).SetUpdate(true).SetLink(gameObject));
            }

            if (_glow != null)
            {
                Color c = _glow.color;
                _glow.color = new Color(c.r, c.g, c.b, 0.55f);
                Image glow = _glow;
                _tweens.Add(DOTween.To(() => glow.color.a, a => SetAlpha(glow, a), 0.9f, 1.6f)
                    .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true).SetLink(gameObject));
            }

            for (int i = 0; i < _motes.Length; i++)
            {
                StartMote(_motes[i], i);
            }
        }

        private void StartMote(RectTransform mote, int index)
        {
            if (mote == null)
            {
                return;
            }

            var image = mote.GetComponent<Image>();
            float duration = 2.6f + (index % 3) * 0.6f;
            float x = Mathf.Lerp(-_padHalfWidth, _padHalfWidth, ((index * 37) % 11) / 10f);
            mote.anchoredPosition = new Vector2(x, 0f);
            if (image != null)
            {
                Color c = image.color;
                image.color = new Color(c.r, c.g, c.b, 0f);
            }

            // One sequence per mote (no infinite loop inside it); the sequence itself loops.
            // (The DOTween UI module is not referenced by this assembly: generic getter/setter tweens.)
            Sequence one = DOTween.Sequence();
            one.Append(DOTween.To(() => 0f, y => mote.anchoredPosition = new Vector2(x, y), _moteRise, duration).SetEase(Ease.OutSine));
            if (image != null)
            {
                one.Insert(0f, DOTween.To(() => 0f, a => SetAlpha(image, a), 0.9f, duration * 0.3f));
                one.Insert(duration * 0.55f, DOTween.To(() => 0.9f, a => SetAlpha(image, a), 0f, duration * 0.45f));
            }

            one.SetDelay(index * 0.45f).SetLoops(-1).SetUpdate(true).SetLink(mote.gameObject);
            _tweens.Add(one);
        }

        private static void SetAlpha(Image image, float alpha)
        {
            Color c = image.color;
            c.a = alpha;
            image.color = c;
        }

        private void OnDisable()
        {
            KillAll();
        }

        private void KillAll()
        {
            for (int i = 0; i < _tweens.Count; i++)
            {
                _tweens[i]?.Kill();
            }

            _tweens.Clear();
        }
    }
}
