using System.Collections.Generic;
using AlienDefense.Meta.Saucers;
using UnityEngine;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.UI;

namespace AlienDefense.UI
{
    /// <summary>Dresses the movement joystick (MovementJoystick + its Handle) in the equipped saucer's
    /// SaucerJoystickSkin: own base + knob sprites, the saucer's icon on the knob, and the rarity's animated layers
    /// (rotating ring, breathing halo, rune ring, orbiting sparks, knob light sweep). Layers spin faster and glow
    /// brighter while the stick is pushed. Visual only: the OnScreenStick (range, input, feel) and
    /// FloatingJoystickZone are never touched, every added Image has raycastTarget off, and the Handle stays the
    /// last child so it is always drawn on top. Disabled / null skin = the authored joystick (Galactic Scout).
    /// Added at runtime by LevelCompositionRoot, so no level scene needs editing.</summary>
    [DisallowMultipleComponent]
    public sealed class SaucerJoystickSkinView : MonoBehaviour
    {
        private Image _base;
        private Image _handle;
        private RectTransform _handleRect;
        private OnScreenStick _stick;
        private bool _cached;
        private Sprite _authoredBase;
        private Sprite _authoredHandle;
        private Color _authoredBaseColor;
        private Color _authoredHandleColor;

        private SaucerJoystickSkin _skin;
        private readonly List<GameObject> _layers = new List<GameObject>(8);
        private RectTransform _ring;
        private RectTransform _runes;
        private Image _halo;
        private Color _haloColor;
        private RectTransform _sweep;
        private readonly List<RectTransform> _orbiters = new List<RectTransform>(3);
        private float _ringAngle;
        private float _runeAngle;
        private float _orbitAngle;
        private float _sweepAngle;

        public SaucerJoystickSkin Skin => _skin;
        public IReadOnlyList<GameObject> Layers => _layers;
        public Image BaseImage => _base;
        public Image HandleImage => _handle;

        /// <summary>The joystick ring (the RectTransform that holds the Handle).</summary>
        public static SaucerJoystickSkinView Attach(RectTransform joystick)
        {
            if (joystick == null) return null;
            SaucerJoystickSkinView view = joystick.GetComponent<SaucerJoystickSkinView>();
            return view != null ? view : joystick.gameObject.AddComponent<SaucerJoystickSkinView>();
        }

        private void Cache()
        {
            if (_cached) return;
            _cached = true;
            _base = GetComponent<Image>();
            _stick = GetComponentInChildren<OnScreenStick>(true);
            _handle = _stick != null ? _stick.GetComponent<Image>() : null;
            if (_handle == null && transform.childCount > 0) _handle = transform.GetChild(transform.childCount - 1).GetComponent<Image>();
            _handleRect = _handle != null ? _handle.rectTransform : null;
            if (_base != null)
            {
                _authoredBase = _base.sprite;
                _authoredBaseColor = _base.color;
            }

            if (_handle != null)
            {
                _authoredHandle = _handle.sprite;
                _authoredHandleColor = _handle.color;
            }
        }

        public void Apply(SaucerJoystickSkin skin)
        {
            Cache();
            ResetSkin();
            if (skin == null || !skin.Enabled || _base == null || _handle == null)
            {
                return;
            }

            _skin = skin;
            Vector2 size = ((RectTransform)transform).rect.size;
            float d = Mathf.Max(1f, Mathf.Min(size.x, size.y));
            if (skin.Base != null) _base.sprite = skin.Base;
            _base.color = new Color(1f, 1f, 1f, 0.82f);
            if (skin.Handle != null) _handle.sprite = skin.Handle;
            _handle.color = Color.white;

            if (skin.Halo != null)
            {
                _halo = Layer("SkinHalo", transform, skin.Halo, d * 1.32f, WithAlpha(skin.Accent, 0.55f));
                _haloColor = _halo.color;
            }

            if (skin.Ring != null) _ring = Layer("SkinRing", transform, skin.Ring, d * 1.1f, WithAlpha(Color.Lerp(skin.Accent, Color.white, 0.25f), 0.95f)).rectTransform;
            if (skin.Runes != null) _runes = Layer("SkinRunes", transform, skin.Runes, d * 0.82f, WithAlpha(skin.Secondary, 0.8f)).rectTransform;
            if (skin.Spark != null)
            {
                for (int i = 0; i < Mathf.Clamp(skin.Orbiters, 0, 3); i++)
                {
                    Color c = i % 2 == 0 ? Color.Lerp(skin.Accent, Color.white, 0.5f) : Color.Lerp(skin.Secondary, Color.white, 0.5f);
                    _orbiters.Add(Layer("SkinOrbiter" + i, transform, skin.Spark, d * 0.16f, c).rectTransform);
                }
            }

            _handleRect.SetAsLastSibling(); // the knob always on top of every layer
            float h = Mathf.Max(1f, Mathf.Min(_handleRect.rect.width, _handleRect.rect.height));
            if (skin.Emblem != null)
            {
                Image emblem = Layer("SkinEmblem", _handleRect, skin.Emblem, h * 0.7f, Color.white);
                emblem.preserveAspect = true;
            }

            if (skin.Sweep != null) _sweep = Layer("SkinSweep", _handleRect, skin.Sweep, h * 1.06f, WithAlpha(Color.white, 0.9f)).rectTransform;
            Pose(0f, 0f);
        }

        public void ResetSkin()
        {
            foreach (GameObject go in _layers)
            {
                if (go == null) continue;
                if (Application.isPlaying) Destroy(go);
                else DestroyImmediate(go);
            }

            _layers.Clear();
            _orbiters.Clear();
            _ring = null;
            _runes = null;
            _halo = null;
            _sweep = null;
            _skin = null;
            if (!_cached) return;
            if (_base != null)
            {
                _base.sprite = _authoredBase;
                _base.color = _authoredBaseColor;
            }

            if (_handle != null)
            {
                _handle.sprite = _authoredHandle;
                _handle.color = _authoredHandleColor;
            }
        }

        private Image Layer(string name, Transform parent, Sprite sprite, float size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.layer = gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(size, size);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false; // never steals a press from the stick or the touch zone
            image.maskable = false;
            _layers.Add(go);
            return image;
        }

        private static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        private void Update()
        {
            if (_skin == null) return;
            float drive = 0f;
            if (_handleRect != null && _stick != null && _stick.movementRange > 0.01f)
            {
                drive = Mathf.Clamp01(_handleRect.anchoredPosition.magnitude / _stick.movementRange);
            }

            Pose(Time.unscaledDeltaTime, drive);
        }

        /// <summary>Advances the animation by <paramref name="dt"/>; <paramref name="drive"/> 0..1 = how far the
        /// stick is pushed (spins faster, glows brighter). Also used by Editor captures.</summary>
        public void Pose(float dt, float drive)
        {
            if (_skin == null) return;
            float boost = 1f + drive * 1.6f;
            _ringAngle += _skin.RingSpin * boost * dt;
            _runeAngle += _skin.RuneSpin * boost * dt;
            _orbitAngle += _skin.OrbitSpeed * boost * dt;
            _sweepAngle -= 140f * dt;
            if (_ring != null) _ring.localRotation = Quaternion.Euler(0f, 0f, _ringAngle);
            if (_runes != null) _runes.localRotation = Quaternion.Euler(0f, 0f, _runeAngle);
            if (_sweep != null) _sweep.localRotation = Quaternion.Euler(0f, 0f, _sweepAngle);
            if (_halo != null)
            {
                float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 1.1f);
                Color c = _haloColor;
                c.a = Mathf.Clamp01(_haloColor.a * (1f - _skin.HaloPulse * wave) * (0.85f + 0.5f * drive));
                _halo.color = c;
            }

            if (_orbiters.Count > 0)
            {
                Vector2 size = ((RectTransform)transform).rect.size;
                float radius = Mathf.Min(size.x, size.y) * 0.53f;
                for (int i = 0; i < _orbiters.Count; i++)
                {
                    float a = (_orbitAngle + i * 360f / _orbiters.Count) * Mathf.Deg2Rad;
                    _orbiters[i].anchoredPosition = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                    _orbiters[i].localRotation = Quaternion.Euler(0f, 0f, _orbitAngle * 2f);
                }
            }
        }
    }
}
