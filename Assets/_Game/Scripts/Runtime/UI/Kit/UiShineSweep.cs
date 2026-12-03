using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AlienDefense.UI.Kit
{
    /// <summary>A soft white strip that sweeps across its parent now and then (put the parent under a RectMask2D).
    /// Runs only while visible.</summary>
    public sealed class UiShineSweep : MonoBehaviour
    {
        [SerializeField, Min(0.2f)]
        private float _sweepTime = 0.7f;

        [SerializeField, Min(0f)]
        private float _pause = 2.6f;

        private RectTransform _rect;
        private RectTransform _parent;
        private float _clock;

        private void Awake()
        {
            _rect = (RectTransform)transform;
            _parent = _rect.parent as RectTransform;
        }

        private void OnEnable()
        {
            _clock = Random.Range(0f, _pause);
        }

        private void Update()
        {
            if (_parent == null) return;
            _clock += Time.unscaledDeltaTime;
            float cycle = _sweepTime + _pause;
            if (_clock > cycle) _clock -= cycle;
            float t = Mathf.Clamp01(_clock / _sweepTime);
            float w = _parent.rect.width, sw = _rect.rect.width;
            _rect.anchoredPosition = new Vector2(Mathf.Lerp(-w * 0.5f - sw, w * 0.5f + sw, t), 0f);
        }
    }
}
