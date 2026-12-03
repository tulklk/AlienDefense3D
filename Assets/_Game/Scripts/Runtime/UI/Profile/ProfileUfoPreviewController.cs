using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Profile
{
    /// <summary>Off-screen UFO garage preview → RenderTexture → RawImage. Visual-only; no Player scripts.</summary>
    public sealed class ProfileUfoPreviewController : MonoBehaviour
    {
        public const string PreviewLayerName = "MainMenuPreview";

        [SerializeField]
        private Camera _previewCamera;

        [SerializeField]
        private Transform _ufoRoot;

        [SerializeField]
        private Transform _modelPivot;

        [SerializeField]
        private RawImage _targetImage;

        [SerializeField]
        private int _textureWidth = 512;

        [SerializeField]
        private int _textureHeight = 384;

        [SerializeField]
        private float _hoverAmplitude = 0.04f;

        [SerializeField]
        private float _hoverFrequency = 0.55f;

        [SerializeField]
        private float _spinDegreesPerSecond = 20f;

        [SerializeField]
        private float _cameraFov = 22f;

        [SerializeField]
        private float _cameraPitch = 15f;

        [SerializeField]
        private float _frameFill = 1.45f;

        [SerializeField, Range(0.6f, 1f)]
        [Tooltip("However big the frame fill asks the model to be, its full turning width and its height are kept " +
            "inside this fraction of the picture, so wide saucers (spikes, wings) are never cut off at the edges.")]
        private float _edgeSafeFraction = 0.94f;

        private RenderTexture _renderTexture;
        private Vector3 _restRootPosition;
        private Quaternion _restRootRotation;
        private Vector3 _restRootScale = Vector3.one;
        private Vector3 _pivotBaseLocalPosition;
        private float _spinAngle;
        private Tween _bobTween;
        private Tween _entryTween;
        private bool _active;
        private bool _framed;
        private bool _idleRunning;
        private float _frameFillOverride;

        public void Configure(Camera previewCamera, Transform ufoRoot, RawImage targetImage)
        {
            _previewCamera = previewCamera;
            _ufoRoot = ufoRoot;
            _targetImage = targetImage;
            CacheRestPose();
            EnsureRenderTexture();
            ApplyCameraDefaults();
            SetActive(false);
        }

        public void SetPreviewModel(GameObject prefab)
        {
            if (prefab == null || _ufoRoot == null)
            {
                return;
            }

            EnsureModelPivot();
            for (int i = _modelPivot.childCount - 1; i >= 0; i--)
            {
                Destroy(_modelPivot.GetChild(i).gameObject);
            }

            GameObject instance = Instantiate(prefab, _modelPivot);
            instance.name = prefab.name;
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            instance.transform.localScale = Vector3.one;
            StripGameplay(instance);
            ApplyLayerRecursive(instance.transform, LayerMask.NameToLayer(PreviewLayerName));
            _framed = false;
            _pivotBaseLocalPosition = _modelPivot.localPosition;
        }

        /// <summary>Shows the UFO evolution stage on the preview model (needs a UfoEvolutionVisual on the preview copy;
        /// MetaPhase3Setup adds it). Null = the plain starting UFO.</summary>
        public void ApplyEvolution(AlienDefense.Meta.Evolution.UfoEvolutionData evolution)
        {
            EnsureModelPivot();
            AlienDefense.Player.UfoEvolutionVisual visual = _modelPivot != null
                ? _modelPivot.GetComponentInChildren<AlienDefense.Player.UfoEvolutionVisual>(true)
                : null;
            if (visual == null)
            {
                return;
            }

            visual.Apply(evolution);
            Reframe();
        }

        /// <summary>Shows a Galactic Saucer on the preview UFO (Hangar selection or the equipped one). Null = original UFO.
        /// Showcase mode: unscaled-time motion and every effect. Reframes when the look changed.</summary>
        public void ApplySaucer(AlienDefense.Meta.Saucers.SaucerDefinition saucer)
        {
            EnsureModelPivot();
            AlienDefense.Player.Saucers.SaucerVisual visual = _modelPivot != null
                ? _modelPivot.GetComponentInChildren<AlienDefense.Player.Saucers.SaucerVisual>(true)
                : null;
            if (visual == null)
            {
                return;
            }

            AlienDefense.Meta.Saucers.SaucerDefinition shown = saucer != null && saucer.HullPrefab != null ? saucer : null;
            if (visual.Current == shown && visual.IsShowcase)
            {
                return;
            }

            visual.Apply(shown, true);
            Reframe();
        }

        /// <summary>Shows the player's equipped pieces on the preview UFO (its UfoEquipmentVisual; parts changed only
        /// when the loadout did). Called when the menu starts and on every InventoryService.Changed.</summary>
        public void ApplyEquipment(AlienDefense.Meta.InventoryService inventory)
        {
            EnsureModelPivot();
            if (_equipmentVisual == null && _modelPivot != null)
            {
                _equipmentVisual = _modelPivot.GetComponentInChildren<AlienDefense.Player.UfoEquipmentVisual>(true);
            }

            if (_equipmentVisual != null && _equipmentVisual.ApplyFrom(inventory))
            {
                Reframe(); // parts reach a little past the hull: keep them in frame
            }
        }

        private AlienDefense.Player.UfoEquipmentVisual _equipmentVisual;

        /// <summary>How much of the image the UFO fills while a screen borrows the preview (0 = the garage default,
        /// which overfills on purpose). The UFO Evolution panel uses a looser fit so the accent parts stay in frame.</summary>
        public float FrameFillOverride => _frameFillOverride;

        public void SetFrameFillOverride(float frameFill)
        {
            _frameFillOverride = Mathf.Max(0f, frameFill);
            Reframe();
        }

        /// <summary>Fits the camera to the model again (after its size or parts changed). Next show when hidden.</summary>
        public void Reframe()
        {
            if (_active)
            {
                FrameTarget();
                _framed = true;
            }
            else
            {
                _framed = false;
            }
        }

        public void Show()
        {
            RestoreDefaultTarget();
            _showcase = false;
            SetActive(true);
        }

        [Header("Profile showcase (no spin)")]
        [SerializeField]
        [Tooltip("Showcase angle (degrees): the front three-quarter view the Profile screen rests on.")]
        private float _showcaseYaw = -25f; // the AlienDrive pilot looks to the viewer's right

        [SerializeField, Range(0f, 15f)]
        [Tooltip("Gentle back-and-forth around the showcase angle (degrees each side).")]
        private float _showcaseSwayDegrees = 4f;

        [SerializeField, Range(2f, 20f)]
        private float _showcaseSwaySeconds = 7f;

        [SerializeField, Range(0f, 0.2f)]
        [Tooltip("Hover height in the showcase (the garage uses Hover Amplitude).")]
        private float _showcaseHoverAmplitude = 0.06f;

        [SerializeField, Range(1f, 5f)]
        [Tooltip("Seconds for one full hover up-and-down in the showcase.")]
        private float _showcaseHoverSeconds = 2.6f;

        private bool _showcase;
        private bool _dragging;
        private float _dragYaw;
        private float _swayTime;

        /// <summary>The Profile screen: the default picture, a calm hover + slight sway instead of the garage spin,
        /// and a drag-to-turn that eases back. <paramref name="frameFill"/> sets how big the UFO is in the picture.</summary>
        public void ShowShowcase(float frameFill)
        {
            RestoreDefaultTarget();
            _showcase = true;
            _dragYaw = 0f;
            _swayTime = 0f;
            _frameFillOverride = Mathf.Max(0f, frameFill);
            SetActive(true);
        }

        public void BeginDrag()
        {
            _dragging = true;
        }

        private float _showcaseSpinSpeed;
        private float _spinYaw;
        private Tween _swapTween;
        private Vector3 _pivotRestScale = Vector3.one;
        private bool _pivotScaleCached;

        /// <summary>Hangar turntable (degrees per second, unscaled). 0 = the Profile's calm sway. Drags keep working.</summary>
        public void SetShowcaseSpin(float degreesPerSecond)
        {
            _showcaseSpinSpeed = Mathf.Max(0f, degreesPerSecond);
            if (_showcaseSpinSpeed <= 0f)
            {
                _spinYaw = 0f;
                _dragYaw = 0f;
            }
        }

        /// <summary>Hangar: shows the tractor beam of <paramref name="saucer"/> under the preview UFO (null = hide).</summary>
        public void ShowBeamPreview(AlienDefense.Meta.Saucers.SaucerDefinition saucer)
        {
            EnsureModelPivot();
            AlienDefense.Player.Saucers.SaucerBeamPreview beam = _modelPivot != null
                ? _modelPivot.GetComponentInChildren<AlienDefense.Player.Saucers.SaucerBeamPreview>(true)
                : null;
            if (beam == null) return;
            if (saucer == null) beam.Hide();
            else beam.Show(saucer.Beam);
        }

        /// <summary>Short scale pop after the shown saucer changed (no re-instantiate, no flicker).</summary>
        public void PlaySwapPop()
        {
            EnsureModelPivot();
            if (_modelPivot == null || !_active) return;
            _swapTween?.Kill(true); // complete: the pivot ends at its rest scale
            if (!_pivotScaleCached) { _pivotRestScale = _modelPivot.localScale; _pivotScaleCached = true; }
            Vector3 rest = _pivotRestScale;
            _modelPivot.localScale = rest * 0.9f;
            _swapTween = _modelPivot.DOScale(rest, 0.28f).SetEase(Ease.OutBack).SetUpdate(true);
        }

        public void Drag(float degrees)
        {
            _dragYaw += degrees;
        }

        public void EndDrag()
        {
            _dragging = false;
        }

        /// <summary>Applies the saucer stage only when it differs from what the preview model already shows (the
        /// stage's parts are rebuilt on every Apply).</summary>
        public void ApplyEvolutionIfChanged(AlienDefense.Meta.Evolution.UfoEvolutionData evolution)
        {
            EnsureModelPivot();
            AlienDefense.Player.UfoEvolutionVisual visual = _modelPivot != null
                ? _modelPivot.GetComponentInChildren<AlienDefense.Player.UfoEvolutionVisual>(true)
                : null;
            if (visual != null && visual.Applied != evolution)
            {
                visual.Apply(evolution);
                Reframe();
            }
        }

        public void Hide() => SetActive(false);

        private RawImage _defaultTarget;
        private RawImage _borrowedTarget;

        /// <summary>Lets another screen (the Inventory) show the same garage UFO in its own RawImage, so the scene
        /// keeps a single preview camera. The camera renders only while one of the two is shown.</summary>
        public void ShowOn(RawImage target)
        {
            if (target == null)
            {
                return;
            }

            if (_defaultTarget == null && _borrowedTarget == null)
            {
                _defaultTarget = _targetImage;
            }

            _borrowedTarget = target;
            _targetImage = target;
            _showcase = true; // the Inventory shows the same front three-quarter showcase angle as the Profile (no spin)
            _dragYaw = 0f;
            _swayTime = 0f;
            BindTexture();
            SetActive(true);
        }

        /// <summary>Stops a borrowed preview (only if that screen is still the one showing it).</summary>
        public void HideFrom(RawImage target)
        {
            if (_borrowedTarget != target || _targetImage != target)
            {
                return;
            }

            SetActive(false);
            RestoreDefaultTarget();
        }

        private void RestoreDefaultTarget()
        {
            if (_borrowedTarget == null)
            {
                return;
            }

            _borrowedTarget = null;
            if (_defaultTarget != null)
            {
                _targetImage = _defaultTarget;
                BindTexture();
            }
        }

        private void Awake()
        {
            CacheRestPose();
            EnsureModelPivot();
            if (_modelPivot != null)
            {
                _pivotBaseLocalPosition = _modelPivot.localPosition;
            }

            EnsureRenderTexture();
            ApplyCameraDefaults();
            SetActive(false);
        }

        private void Update()
        {
            if (!_idleRunning || _modelPivot == null)
            {
                return;
            }

            if (_showcase)
            {
                // Calm showcase: slight sway around the showcase angle; a drag turns it, then it eases back.
                _swayTime += Time.unscaledDeltaTime;
                if (!_dragging)
                {
                    _dragYaw = Mathf.Lerp(_dragYaw, 0f, 1f - Mathf.Exp(-2.5f * Time.unscaledDeltaTime));
                }

                if (_showcaseSpinSpeed > 0f)
                {
                    // Hangar: slow turntable; a drag turns it and the spin carries on from where it was left.
                    if (!_dragging) _spinYaw = Mathf.Repeat(_spinYaw + _showcaseSpinSpeed * Time.unscaledDeltaTime, 360f);
                    _modelPivot.localRotation = Quaternion.Euler(0f, _showcaseYaw + _spinYaw + _dragYaw, 0f);
                    return;
                }

                float sway = Mathf.Sin(_swayTime * Mathf.PI * 2f / _showcaseSwaySeconds) * _showcaseSwayDegrees;
                _modelPivot.localRotation = Quaternion.Euler(0f, _showcaseYaw + sway + _dragYaw, 0f);
                return;
            }

            _spinAngle = (_spinAngle + _spinDegreesPerSecond * Time.unscaledDeltaTime) % 360f;
            _modelPivot.localRotation = Quaternion.Euler(0f, _spinAngle, 0f);
        }

        private void OnDestroy()
        {
            StopIdle();
            _entryTween?.Kill();
            _swapTween?.Kill(true); // complete: the pivot ends at its rest scale
            ReleaseRenderTexture();
        }

        public void SetActive(bool active)
        {
            _active = active;
            if (_previewCamera != null)
            {
                _previewCamera.enabled = active;
            }

            if (_ufoRoot != null)
            {
                _ufoRoot.gameObject.SetActive(active);
            }

            if (_targetImage != null)
            {
                _targetImage.raycastTarget = false;
                Color c = _targetImage.color;
                c.a = 1f;
                _targetImage.color = c;
            }

            if (active)
            {
                EnsureRenderTexture();
                // Always re-frame after hierarchy may have changed (inactive beams, etc.).
                FrameTarget();
                _framed = true;
                PlayEntryThenIdle();
            }
            else
            {
                StopIdle();
                _entryTween?.Kill();
            _swapTween?.Kill(true); // complete: the pivot ends at its rest scale
                _entryTween = null;
            }
        }

        private void CacheRestPose()
        {
            if (_ufoRoot == null)
            {
                return;
            }

            _restRootPosition = _ufoRoot.localPosition;
            _restRootRotation = _ufoRoot.localRotation;
            _restRootScale = _ufoRoot.localScale;
        }

        private void EnsureModelPivot()
        {
            if (_ufoRoot == null)
            {
                return;
            }

            if (_modelPivot != null)
            {
                return;
            }

            Transform existing = _ufoRoot.Find("ModelPivot");
            if (existing != null)
            {
                _modelPivot = existing;
                return;
            }

            var pivot = new GameObject("ModelPivot");
            pivot.transform.SetParent(_ufoRoot, false);
            _modelPivot = pivot.transform;
            for (int i = _ufoRoot.childCount - 1; i >= 0; i--)
            {
                Transform child = _ufoRoot.GetChild(i);
                if (child == _modelPivot || child.name.Contains("Hologram"))
                {
                    continue;
                }

                child.SetParent(_modelPivot, true);
            }
        }

        private void ApplyCameraDefaults()
        {
            if (_previewCamera == null)
            {
                return;
            }

            _previewCamera.clearFlags = CameraClearFlags.SolidColor;
            _previewCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _previewCamera.orthographic = false;
            _previewCamera.fieldOfView = _cameraFov;
            _previewCamera.nearClipPlane = 0.05f;
            _previewCamera.farClipPlane = 80f;
            _previewCamera.allowHDR = false;
            _previewCamera.allowMSAA = false;

            int layer = LayerMask.NameToLayer(PreviewLayerName);
            if (layer >= 0)
            {
                _previewCamera.cullingMask = 1 << layer;
            }
        }

        private void FrameTarget()
        {
            EnsureModelPivot();
            if (_previewCamera == null || _modelPivot == null)
            {
                return;
            }

            // Activate root so activeInHierarchy is true while measuring.
            bool wasActive = _ufoRoot != null && _ufoRoot.gameObject.activeSelf;
            if (_ufoRoot != null && !wasActive)
            {
                _ufoRoot.gameObject.SetActive(true);
            }

            Renderer[] renderers = _modelPivot.GetComponentsInChildren<Renderer>(true);
            Bounds bounds = default;
            bool hasBounds = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (!IsBodyRenderer(r))
                {
                    continue;
                }

                if (!hasBounds)
                {
                    bounds = r.bounds;
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(r.bounds);
                }
            }

            if (!hasBounds)
            {
                _previewCamera.transform.localPosition = new Vector3(0f, 1.1f, -3.8f);
                _previewCamera.transform.localRotation = Quaternion.Euler(_cameraPitch, 0f, 0f);
                if (_ufoRoot != null && !wasActive)
                {
                    _ufoRoot.gameObject.SetActive(false);
                }

                return;
            }

            Vector3 center = bounds.center;
            float radius = Mathf.Max(bounds.extents.x, bounds.extents.y, bounds.extents.z);
            float halfFovRad = _cameraFov * 0.5f * Mathf.Deg2Rad;
            float distance = (radius / Mathf.Max(0.01f, Mathf.Sin(halfFovRad))) / Mathf.Max(0.2f, _frameFillOverride > 0f ? _frameFillOverride : _frameFill);
            distance = Mathf.Max(distance, FitDistance(renderers, bounds, halfFovRad));
            distance = Mathf.Clamp(distance, 1.2f, 8f);

            Vector3 camDir = Quaternion.Euler(_cameraPitch, 0f, 0f) * Vector3.back;
            _previewCamera.transform.position = center + camDir * distance;
            _previewCamera.transform.rotation = Quaternion.LookRotation(center - _previewCamera.transform.position, Vector3.up);

            if (_ufoRoot != null && !wasActive)
            {
                _ufoRoot.gameObject.SetActive(false);
            }
        }

        /// <summary>The closest the camera may be so the whole model stays inside <see cref="_edgeSafeFraction"/> of the
        /// picture: its turning radius (the model spins / sways / is dragged around the pivot's vertical axis, so any
        /// part may swing to the side) against the horizontal field of view, and its tilted height against the vertical
        /// one. The near side of the model is closer to the camera and looks bigger, hence the depth allowance.</summary>
        private float FitDistance(Renderer[] renderers, Bounds bounds, float halfFovRad)
        {
            Vector3 axis = _modelPivot != null ? _modelPivot.position : bounds.center;
            float turnRadius = 0f;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (!IsBodyRenderer(r)) continue;
                Bounds b = r.bounds;
                float offset = new Vector2(b.center.x - axis.x, b.center.z - axis.z).magnitude;
                turnRadius = Mathf.Max(turnRadius, offset + Mathf.Max(b.extents.x, b.extents.z));
            }

            float aspect = _previewCamera.targetTexture != null
                ? _previewCamera.targetTexture.width / (float)Mathf.Max(1, _previewCamera.targetTexture.height)
                : Mathf.Max(0.1f, _previewCamera.aspect);
            float tanV = Mathf.Tan(halfFovRad);
            float tanH = tanV * aspect;
            float safe = Mathf.Clamp(_edgeSafeFraction, 0.6f, 1f);
            float pitch = _cameraPitch * Mathf.Deg2Rad;
            float halfHeight = bounds.extents.y * Mathf.Cos(pitch) + turnRadius * Mathf.Sin(pitch);
            float widthFit = turnRadius / (tanH * safe) + turnRadius * 0.25f;
            float heightFit = halfHeight / (tanV * safe) + turnRadius * 0.25f;
            return Mathf.Max(widthFit, heightFit);
        }

        private static bool IsBodyRenderer(Renderer r)
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy)
            {
                return false;
            }

            if (r is ParticleSystemRenderer)
            {
                return false;
            }

            string n = r.gameObject.name;
            if (n.IndexOf("Beam", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Shadow", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Particle", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Glow", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Spark", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Streak", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Orb", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return false;
            }

            return true;
        }

        private void PlayEntryThenIdle()
        {
            StopIdle();
            _entryTween?.Kill();
            _swapTween?.Kill(true); // complete: the pivot ends at its rest scale
            if (_ufoRoot == null)
            {
                return;
            }

            _ufoRoot.localScale = _restRootScale * 0.85f;
            _ufoRoot.localPosition = _restRootPosition + Vector3.down * 0.05f;
            _ufoRoot.localRotation = _restRootRotation;

            Sequence seq = DOTween.Sequence().SetUpdate(true);
            seq.Join(_ufoRoot.DOScale(_restRootScale, 0.35f).SetEase(Ease.OutBack));
            seq.Join(_ufoRoot.DOLocalMove(_restRootPosition, 0.35f).SetEase(Ease.OutQuad));
            seq.OnComplete(StartIdle);
            _entryTween = seq;
        }

        private void StartIdle()
        {
            StopIdle();
            EnsureModelPivot();
            if (_modelPivot == null)
            {
                return;
            }

            _pivotBaseLocalPosition = _modelPivot.localPosition;
            _spinAngle = _modelPivot.localEulerAngles.y;

            float amplitude = _showcase ? _showcaseHoverAmplitude : _hoverAmplitude;
            float frequency = _showcase ? 1f / _showcaseHoverSeconds : _hoverFrequency;
            if (amplitude > 0f && frequency > 0f)
            {
                float halfCycle = 1f / (frequency * 2f);
                _modelPivot.localPosition = _pivotBaseLocalPosition - new Vector3(0f, amplitude, 0f);
                _bobTween = _modelPivot.DOLocalMoveY(_pivotBaseLocalPosition.y + amplitude, halfCycle)
                    .SetEase(Ease.InOutSine)
                    .SetLoops(-1, LoopType.Yoyo)
                    .SetUpdate(true);
            }

            _idleRunning = true;
        }

        private void StopIdle()
        {
            _idleRunning = false;
            _bobTween?.Kill();
            _bobTween = null;
            if (_modelPivot != null)
            {
                _modelPivot.localPosition = _pivotBaseLocalPosition;
            }

            if (_ufoRoot != null)
            {
                _ufoRoot.localPosition = _restRootPosition;
                _ufoRoot.localScale = _restRootScale;
            }
        }

        private void EnsureRenderTexture()
        {
            if (_renderTexture != null)
            {
                BindTexture();
                return;
            }

            _renderTexture = new RenderTexture(_textureWidth, _textureHeight, 16, RenderTextureFormat.ARGB32)
            {
                name = "ProfileUfoPreviewRT",
                // 1 sample, like the camera (allowMSAA = false). A 2x MSAA texture here made URP's final blit on
                // Vulkan fail every frame ("Attachment 0 was created with 1 samples but 2 samples were requested")
                // and the preview showed garbage on a Redmi Note 14 (Mali-G57).
                antiAliasing = 1,
                filterMode = FilterMode.Bilinear,
            };
            _renderTexture.Create();
            BindTexture();
        }

        private void BindTexture()
        {
            if (_previewCamera != null)
            {
                _previewCamera.targetTexture = _renderTexture;
            }

            if (_targetImage != null)
            {
                _targetImage.texture = _renderTexture;
            }
        }

        private void ReleaseRenderTexture()
        {
            if (_previewCamera != null)
            {
                _previewCamera.targetTexture = null;
            }

            if (_targetImage != null)
            {
                _targetImage.texture = null;
            }

            if (_renderTexture != null)
            {
                _renderTexture.Release();
                Destroy(_renderTexture);
                _renderTexture = null;
            }
        }

        public static void StripGameplay(GameObject root)
        {
            if (root == null)
            {
                return;
            }

            foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour == null)
                {
                    continue;
                }

                string typeName = behaviour.GetType().Name;
                if (typeName.Contains("Player") || typeName.Contains("Movement") ||
                    typeName.Contains("Hover") || typeName.Contains("Flight") ||
                    typeName.Contains("Controller") || typeName.Contains("Weapon") ||
                    typeName.Contains("Health") || typeName.Contains("Input") ||
                    typeName.Contains("Audio") || typeName.Contains("Pool") ||
                    typeName.Contains("Tractor") || typeName.Contains("Beam") ||
                    typeName.Contains("Combat") || typeName.Contains("Damage") ||
                    typeName.Contains("Target") || typeName.Contains("Attractor"))
                {
                    behaviour.enabled = false;
                }
            }

            foreach (CharacterController cc in root.GetComponentsInChildren<CharacterController>(true))
            {
                cc.enabled = false;
            }

            foreach (Collider col in root.GetComponentsInChildren<Collider>(true))
            {
                col.enabled = false;
            }

            foreach (Rigidbody rb in root.GetComponentsInChildren<Rigidbody>(true))
            {
                rb.isKinematic = true;
                rb.detectCollisions = false;
            }

            string[] disableNames =
            {
                "TractorBeamRoot", "GroundIndicator", "CameraFollowTarget", "CollectionPoint",
                "Shadow", "BeamConeOuter", "BeamConeInner", "TractorBeamParticles", "HoverEffect",
                "VFX", "BeamGroundGlow", "BeamTopGlow", "BeamGroundAnchor", "CaptureSocket",
                "CaptureFlashPoint", "PS_EnergySparks", "PS_EnergyStreaks", "PS_EnergyOrbs"
            };
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                for (int n = 0; n < disableNames.Length; n++)
                {
                    if (all[i].name == disableNames[n] ||
                        all[i].name.IndexOf(disableNames[n], System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        all[i].gameObject.SetActive(false);
                        break;
                    }
                }
            }
        }

        public static void ApplyLayerRecursive(Transform root, int layer)
        {
            if (root == null || layer < 0)
            {
                return;
            }

            root.gameObject.layer = layer;
            for (int i = 0; i < root.childCount; i++)
            {
                ApplyLayerRecursive(root.GetChild(i), layer);
            }
        }
    }
}
