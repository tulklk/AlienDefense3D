using System;
using AlienDefense.Vfx;
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace AlienDefense.Towers
{
    /// <summary>Shows a tower's in-level visual phase (1-3) and plays the upgrade transition. Visual only: it never
    /// changes stats, target, cooldown or the tower object itself - the gameplay root stays, only the model under
    /// VisualRoot changes. On every swap it re-points TowerVisual (turret pivot, keeping its current heading),
    /// TowerAttackController (muzzles) and TowerConstructionVFX (renderers) at the new model's TowerVisualAnchors.
    ///
    /// The 3 phase models are prefab instances baked into the tower prefab by AlienDefense/Setup/40 (no runtime
    /// Instantiate). TowerDefinition stays the source of truth: if a phase's model there differs from the baked one,
    /// the definition's model is instantiated once at Initialize instead, so swapping a model needs no rebuild.
    /// Missing phases fall back to the nearest one (TowerDefinition.ResolvePhaseWithModel).</summary>
    [DisallowMultipleComponent]
    public sealed class TowerPhaseVisualController : MonoBehaviour
    {
        private const int Phases = TowerDefinition.PhaseCount;

        [SerializeField]
        [Tooltip("Parent of the phase models. Never holds gameplay components.")]
        private Transform _visualRoot;

        [SerializeField]
        [Tooltip("Baked phase model instances (index 0 = Phase 1). Written by the phase builder.")]
        private TowerVisualAnchors[] _bakedPhases = new TowerVisualAnchors[Phases];

        [SerializeField]
        [Tooltip("The prefab each baked instance was made from - compared with the TowerDefinition at Initialize.")]
        private GameObject[] _bakedSources = new GameObject[Phases];

        [SerializeField]
        private TowerVisual _visual;

        [SerializeField]
        private TowerAttackController _attack;

        [SerializeField]
        [Tooltip("Optional. Re-pointed at the active model; its bottom-up energy line doubles as the upgrade sweep.")]
        private TowerConstructionVFX _construction;

        [Header("Upgrade transition")]
        [SerializeField, Range(0.05f, 0.4f)]
        [Tooltip("Old model shrinks to Shrink Scale.")]
        private float _shrinkDuration = 0.15f;

        [SerializeField, Range(0.7f, 1f)]
        private float _shrinkScale = 0.85f;

        [SerializeField, Range(0.1f, 0.6f)]
        [Tooltip("New model: Shrink Scale -> Overshoot -> 1.")]
        private float _growDuration = 0.35f;

        [SerializeField, Range(1f, 1.2f)]
        private float _overshoot = 1.05f;

        [SerializeField, Range(0.2f, 1.2f)]
        [Tooltip("Energy line running up the new model.")]
        private float _sweepDuration = 0.45f;

        [SerializeField, Range(0f, 0.9f)]
        [Tooltip("Where the sweep starts (0 = ground). Above 0 the lower part shows at once: the tower never vanishes.")]
        private float _sweepFrom = 0.45f;

        [SerializeField, Range(0f, 0.6f)]
        [Tooltip("Shots held while the models swap (target and cooldown are kept).")]
        private float _firePause = 0.3f;

        [SerializeField]
        [Tooltip("Optional. Pooled burst at the energy core when the new phase lands.")]
        private VfxDefinition _upgradeBurst;

        [SerializeField, Min(0.1f)]
        private float _phase3BurstScale = 1.5f;

        [Header("Phase label (PHASE II / PHASE III)")]
        [SerializeField]
        private bool _showLabel = true;

        [SerializeField]
        [Tooltip("Optional. Without a font no label is shown.")]
        private TMP_FontAsset _labelFont;

        [SerializeField]
        private Material _labelMaterial;

        [SerializeField]
        private Color _phase2Color = new Color(0.36f, 0.95f, 1f);

        [SerializeField]
        private Color _phase3Color = new Color(1f, 0.82f, 0.3f);

        [SerializeField, Range(0.4f, 1.5f)]
        private float _labelDuration = 0.9f;

        /// <summary>(previous phase, new phase). Raised for every phase change, animated or not.</summary>
        public event Action<int, int> PhaseChanged;

        private readonly TowerVisualAnchors[] _slots = new TowerVisualAnchors[Phases];
        private readonly TowerPhaseVisual[] _layout = new TowerPhaseVisual[Phases];
        private readonly Transform[][] _extraMuzzles = new Transform[Phases][];
        private TowerDefinition _definition;
        private VfxService _vfx;
        private Sequence _transition;
        private TextMeshPro _label;
        private Tween _labelTween;
        private int _phase;

        public int CurrentPhase => _phase;
        public bool HasPhases => _slots[0] != null;
        public TowerVisualAnchors ActiveAnchors => _phase > 0 ? _slots[_phase - 1] : null;

        /// <summary>Resolves the 3 phase models for <paramref name="definition"/> (baked instance, else the definition's
        /// model instantiated once, else the nearest phase) and shows Phase 1 without animation.</summary>
        public void Initialize(TowerDefinition definition)
        {
            _definition = definition;
            KillTransition();
            if (_visualRoot == null)
            {
                _visualRoot = transform;
            }

            for (int p = 1; p <= Phases; p++)
            {
                _slots[p - 1] = null;
                _layout[p - 1] = null;
                int source = definition != null ? definition.ResolvePhaseWithModel(p) : 0;
                if (source > 0)
                {
                    _layout[p - 1] = definition.GetPhaseVisual(source);
                    _slots[p - 1] = ResolveInstance(source, _layout[p - 1].Model);
                }
                else
                {
                    _slots[p - 1] = Baked(p); // no phase data: keep whatever the prefab carries
                }
            }

            // Nothing usable at all: keep the prefab's own wiring untouched.
            if (_slots[0] == null && _slots[1] == null && _slots[2] == null)
            {
                _phase = 0;
                return;
            }

            for (int i = 0; i < Phases; i++)
            {
                _slots[i] ??= _slots[0] ?? _slots[1] ?? _slots[2];
                _extraMuzzles[i] = ExtrasOf(_slots[i]);
            }

            // Hide every model first (a fallback slot can share an instance), then show Phase 1.
            for (int i = 0; i < _visualRoot.childCount; i++)
            {
                Transform child = _visualRoot.GetChild(i);
                if (child.GetComponent<TowerVisualAnchors>() != null)
                {
                    child.gameObject.SetActive(false);
                }
            }

            _phase = 0;
            SetPhase(1, false);
        }

        /// <summary>Optional. Pool used for the upgrade burst (the tower's own VFX service).</summary>
        public void SetVfxService(VfxService vfx)
        {
            _vfx = vfx;
        }

        /// <summary>Shows <paramref name="phase"/> (1-3). Animated = the upgrade transition (rapid calls finish the
        /// previous one instantly first, so models, scales and labels never pile up).</summary>
        public void SetPhase(int phase, bool animate)
        {
            phase = Mathf.Clamp(phase, 1, Phases);
            if (_slots[phase - 1] == null || phase == _phase)
            {
                return;
            }

            int previous = _phase;
            TowerVisualAnchors from = previous > 0 ? _slots[previous - 1] : null;
            TowerVisualAnchors to = _slots[phase - 1];
            KillTransition();
            _phase = phase;

            if (!animate || from == null || from == to || !isActiveAndEnabled)
            {
                Swap(from, to, phase);
                PhaseChanged?.Invoke(previous, phase);
                return;
            }

            PlayTransition(from, to, phase);
            PhaseChanged?.Invoke(previous, phase);
        }

        private void Swap(TowerVisualAnchors from, TowerVisualAnchors to, int phase)
        {
            ApplyLayout(to, phase, 1f);
            if (from != null && from != to)
            {
                ApplyLayout(from, IndexOf(from) + 1, 1f);
                from.gameObject.SetActive(false);
            }

            to.gameObject.SetActive(true);
            Bind(to, phase);
        }

        /// <summary>Old model glows down and shrinks, the new one pops in (Shrink -> Overshoot -> 1) while the build
        /// line sweeps up it, then a burst and the phase label. About 0.6 s; shots are held for Fire Pause.</summary>
        private void PlayTransition(TowerVisualAnchors from, TowerVisualAnchors to, int phase)
        {
            _attack?.DelayNextShot(_firePause);
            float baseFrom = ScaleOf(IndexOf(from) + 1);
            float baseTo = ScaleOf(phase);

            _transition = DOTween.Sequence().SetLink(gameObject);
            _transition.Append(from.transform.DOScale(baseFrom * _shrinkScale, _shrinkDuration).SetEase(Ease.InQuad));
            _transition.AppendCallback(() =>
            {
                Swap(from, to, phase);
                to.transform.localScale = Vector3.one * (baseTo * _shrinkScale);
                if (_construction != null)
                {
                    _construction.PlayConstruction(_sweepDuration, _sweepFrom);
                }
            });
            _transition.Append(to.transform.DOScale(baseTo * _overshoot, _growDuration * 0.55f).SetEase(Ease.OutQuad));
            _transition.Append(to.transform.DOScale(baseTo, _growDuration * 0.45f).SetEase(Ease.InOutSine));
            _transition.AppendCallback(() => Land(to, phase));
        }

        private void Land(TowerVisualAnchors to, int phase)
        {
            Vector3 point = to.EffectPoint.position;
            if (_vfx != null && _upgradeBurst != null)
            {
                _vfx.Play(_upgradeBurst, point, Quaternion.identity, phase >= Phases ? _phase3BurstScale : 1f);
            }

            ShowLabel(phase, point);
        }

        /// <summary>Gameplay follows the active model: aim pivot (keeping its heading) and muzzles. Cached arrays only.</summary>
        private void Bind(TowerVisualAnchors anchors, int phase)
        {
            if (_visual != null)
            {
                _visual.SetTurret(anchors.TurretPivot, anchors.ForwardAxis);
            }

            if (_attack != null)
            {
                Transform primary = anchors.PrimaryMuzzle;
                if (primary == null)
                {
                    Debug.LogWarning($"[TowerVisual] Missing Muzzle anchor: {DefinitionName} Phase{phase} - shots leave from the model root.", anchors);
                    primary = anchors.transform;
                }

                _attack.SetFirePoints(primary, _extraMuzzles[phase - 1]);
            }

            if (_construction != null)
            {
                _construction.SetVisualRoot(anchors.transform);
            }
        }

        private void ShowLabel(int phase, Vector3 point)
        {
            if (!_showLabel || _labelFont == null || phase < 2)
            {
                return;
            }

            if (_label == null)
            {
                var go = new GameObject("PhaseLabel");
                go.transform.SetParent(transform, false);
                _label = go.AddComponent<TextMeshPro>();
                _label.font = _labelFont;
                if (_labelMaterial != null)
                {
                    _label.fontSharedMaterial = _labelMaterial;
                }

                _label.alignment = TextAlignmentOptions.Center;
                _label.fontSize = 4.5f;
                _label.textWrappingMode = TextWrappingModes.NoWrap;
                _label.rectTransform.sizeDelta = new Vector2(4f, 1f);
            }

            _labelTween?.Kill();
            _label.text = phase >= Phases ? "PHASE III" : "PHASE II";
            _label.color = phase >= Phases ? _phase3Color : _phase2Color;
            _label.alpha = 1f;
            _label.gameObject.SetActive(true);

            Camera view = Camera.main; // once per upgrade, not per frame
            Transform t = _label.transform;
            t.position = point + Vector3.up * 0.5f;
            t.rotation = view != null ? view.transform.rotation : Quaternion.identity;
            t.localScale = Vector3.one * 0.6f;

            Sequence label = DOTween.Sequence().SetLink(gameObject);
            label.Append(t.DOScale(1f, 0.18f).SetEase(Ease.OutBack));
            label.Join(t.DOMove(t.position + Vector3.up * 0.7f, _labelDuration).SetEase(Ease.OutCubic));
            label.Insert(_labelDuration * 0.55f, DOTween.To(() => _label.alpha, a => _label.alpha = a, 0f, _labelDuration * 0.45f));
            label.OnComplete(() => _label.gameObject.SetActive(false));
            _labelTween = label;
        }

        private void KillTransition()
        {
            if (_transition == null)
            {
                return;
            }

            _transition.Kill();
            _transition = null;

            // Land where the interrupted transition was heading: only that model active, every scale at rest.
            TowerVisualAnchors current = _phase > 0 ? _slots[_phase - 1] : null;
            for (int i = 0; i < Phases; i++)
            {
                if (_slots[i] != null)
                {
                    ApplyLayout(_slots[i], i + 1, 1f);
                    _slots[i].gameObject.SetActive(_slots[i] == current);
                }
            }

            if (current != null)
            {
                Bind(current, _phase);
            }
        }

        private void ApplyLayout(TowerVisualAnchors anchors, int phase, float scaleMultiplier)
        {
            TowerPhaseVisual layout = phase >= 1 && phase <= Phases ? _layout[phase - 1] : null;
            if (layout == null)
            {
                return; // baked instance without data: its prefab transform stays
            }

            Transform t = anchors.transform;
            t.localPosition = layout.Position;
            t.localRotation = Quaternion.Euler(layout.Rotation);
            t.localScale = Vector3.one * (layout.Scale * scaleMultiplier);
        }

        private float ScaleOf(int phase)
        {
            TowerPhaseVisual layout = phase >= 1 && phase <= Phases ? _layout[phase - 1] : null;
            return layout != null ? layout.Scale : _slots[Mathf.Clamp(phase, 1, Phases) - 1].transform.localScale.x;
        }

        private int IndexOf(TowerVisualAnchors anchors)
        {
            for (int i = 0; i < Phases; i++)
            {
                if (_slots[i] == anchors)
                {
                    return i;
                }
            }

            return 0;
        }

        private TowerVisualAnchors Baked(int phase)
        {
            return _bakedPhases != null && phase - 1 < _bakedPhases.Length ? _bakedPhases[phase - 1] : null;
        }

        /// <summary>The baked instance when it was made from <paramref name="model"/>, else a fresh one (once).</summary>
        private TowerVisualAnchors ResolveInstance(int phase, GameObject model)
        {
            for (int i = 0; i < Phases; i++)
            {
                if (_bakedPhases != null && i < _bakedPhases.Length && _bakedPhases[i] != null &&
                    _bakedSources != null && i < _bakedSources.Length && _bakedSources[i] == model)
                {
                    return _bakedPhases[i];
                }
            }

            for (int i = 0; i < phase - 1; i++)
            {
                if (_slots[i] != null && _layout[i] != null && _layout[i].Model == model)
                {
                    return _slots[i]; // same model as a lower phase
                }
            }

            GameObject instance = Instantiate(model, _visualRoot, false);
            instance.name = "Model_P" + phase;
            instance.SetActive(false);
            var anchors = instance.GetComponent<TowerVisualAnchors>();
            if (anchors == null)
            {
                Debug.LogWarning($"[TowerVisual] {DefinitionName} Phase{phase} model '{model.name}' has no TowerVisualAnchors - " +
                    "it cannot aim or place muzzles.", model);
                anchors = instance.AddComponent<TowerVisualAnchors>();
            }

            return anchors;
        }

        private static Transform[] ExtrasOf(TowerVisualAnchors anchors)
        {
            Transform[] muzzles = anchors != null ? anchors.Muzzles : null;
            if (muzzles == null || muzzles.Length <= 1)
            {
                return Array.Empty<Transform>();
            }

            var extras = new Transform[muzzles.Length - 1];
            Array.Copy(muzzles, 1, extras, 0, extras.Length);
            return extras;
        }

        private string DefinitionName => _definition != null ? _definition.name : name;

        // ------------------------------------------------------------------------------------------------ debug

        [ContextMenu("Preview Phase 1")]
        private void PreviewPhase1() => DebugPreview(1);

        [ContextMenu("Preview Phase 2")]
        private void PreviewPhase2() => DebugPreview(2);

        [ContextMenu("Preview Phase 3")]
        private void PreviewPhase3() => DebugPreview(3);

        /// <summary>Play Mode: the real transition. Edit Mode (a tower prefab in a scene): just toggles the baked models.</summary>
        public void DebugPreview(int phase)
        {
            if (Application.isPlaying && HasPhases)
            {
                SetPhase(phase, true);
                return;
            }

            for (int i = 0; i < Phases; i++)
            {
                TowerVisualAnchors baked = Baked(i + 1);
                if (baked != null)
                {
                    baked.gameObject.SetActive(i == phase - 1);
                }
            }
        }

#if UNITY_EDITOR
        public void EditorSetup(Transform visualRoot, TowerVisualAnchors[] baked, GameObject[] sources, TowerVisual visual,
            TowerAttackController attack, TowerConstructionVFX construction, VfxDefinition burst, TMP_FontAsset font, Material labelMaterial)
        {
            _visualRoot = visualRoot;
            _bakedPhases = baked;
            _bakedSources = sources;
            _visual = visual;
            _attack = attack;
            _construction = construction;
            _upgradeBurst = burst;
            _labelFont = font;
            _labelMaterial = labelMaterial;
        }
#endif

        private void OnDestroy()
        {
            _transition?.Kill();
            _labelTween?.Kill();
        }
    }
}
