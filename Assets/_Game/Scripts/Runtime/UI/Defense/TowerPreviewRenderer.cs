using AlienDefense.Towers;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Rendering;

namespace AlienDefense.UI.Defense
{
    /// <summary>The Defense review's 3D showcase: ONE camera, ONE RenderTexture, ONE small environment (pad, grass,
    /// rocks, a workshop prop, a soft painted backdrop) and ONE model at a time, all on their own layer so no other
    /// camera sees them. Visual only: it clones just the model branch / preview prefab of an entry, switches off
    /// everything scripted that came along (except TowerIdleAnimator - idle motion is wanted), and never touches the
    /// source prefab.
    ///
    /// The camera renders only while the showcase is on screen (SetVisible); the texture is created once and
    /// released with this object. The model is framed from its renderer bounds (rotation-safe), so towers of any
    /// size and the much larger Base need no per-model camera values; TowerPreviewSettings can still nudge one.
    /// The model turns slowly by itself; a horizontal drag turns it by hand and auto-rotation resumes after a pause.
    ///
    /// Lighting is the showcase's own: while (and only while) its camera renders, its Key Light stands in as the
    /// scene's sun - so it is URP's main light and casts the real contact shadow; otherwise the menu's sun (the
    /// profile UFO light) would win and every showcase light would be shadowless - and the ambient is a fixed sky /
    /// ground gradient, so BaseWorld's day/night tint never reaches the showcase. Both are restored right after.
    /// The scene itself is built by TowerPreviewWorldBuilder (menu AlienDefense/Setup/42).</summary>
    public sealed class TowerPreviewRenderer : MonoBehaviour
    {
        public enum IdleMotion
        {
            /// <summary>Full slow turn (the original behaviour).</summary>
            Turntable = 0,
            /// <summary>Gentle back-and-forth around the best-facing angle - the front never turns away.</summary>
            Sway = 1,
        }

        [SerializeField] private Camera _camera;
        [SerializeField] private Transform _anchor;
        [SerializeField] private Transform _pad;

        [Header("Lighting (showcase only)")]
        [SerializeField]
        [Tooltip("Directional light that becomes the main (shadow-casting) light while the showcase camera renders.")]
        private Light _keyLight;
        [SerializeField]
        [Tooltip("Back light that separates the tower from the background; tinted towards the tower's element colour.")]
        private Light _rimLight;
        [SerializeField, Range(0f, 1f)]
        [Tooltip("How far the rim light leans towards the tower's element colour (0 = always neutral).")]
        private float _accentStrength = 0.45f;
        [SerializeField] private Color _ambientSky = new Color(0.62f, 0.72f, 0.82f);
        [SerializeField] private Color _ambientEquator = new Color(0.55f, 0.62f, 0.52f);
        [SerializeField] private Color _ambientGround = new Color(0.36f, 0.4f, 0.28f);

        [Header("Render texture")]
        [SerializeField, Min(64)] private int _textureWidth = 640;
        [SerializeField, Min(64)] private int _textureHeight = 368;

        [Header("Framing")]
        [SerializeField, Range(5f, 40f)] private float _cameraPitch = 30f;
        [SerializeField, Range(-80f, 80f)] private float _cameraYaw = 28f;
        [Tooltip("Safe area: the tower (at any turn) keeps at least this share of the picture free above it.")]
        [SerializeField, Range(0f, 0.3f)] private float _topMargin = 0.1f;
        [Tooltip("Safe area: free share left and right of the tower (at any turn).")]
        [SerializeField, Range(0f, 0.3f)] private float _sideMargin = 0.1f;
        [Tooltip("Free share below the platform's front edge (the level plate overlaps the bottom of the picture).")]
        [SerializeField, Range(-0.1f, 0.3f)] private float _bottomMargin = 0.03f;
        [Tooltip("Free share left and right of the platform (it may come closer to the edges than the tower).")]
        [SerializeField, Range(-0.1f, 0.3f)] private float _padSideMargin = 0.03f;
        [SerializeField, Range(-180f, 180f)]
        [Tooltip("Starting turn applied to every model so its muzzle points to the left of the picture, a little towards the viewer (measured on the tower models: 0 shows their back). TowerPreviewSettings can override it per entry.")]
        private float _modelYaw = 60f;

        [SerializeField, Min(0.1f)]
        [Tooltip("Models larger than this (metres, biggest side) are scaled down to it so they still stand on the pad.")]
        private float _maxModelSize = 2.2f;

        [Header("Idle / input")]
        [SerializeField]
        [Tooltip("Turntable = slow full turn. Sway = small back-and-forth around the starting angle.")]
        private IdleMotion _idleMotion = IdleMotion.Turntable;
        [SerializeField, Range(0f, 30f)]
        [Tooltip("Auto-rotation speed (degrees per second).")]
        private float _autoRotateSpeed = 10f;
        [SerializeField, Range(0f, 60f)]
        [Tooltip("Sway only: degrees to each side.")]
        private float _swayDegrees = 18f;
        [SerializeField, Range(2f, 30f)]
        [Tooltip("Sway only: seconds for one full back-and-forth.")]
        private float _swayPeriod = 9f;
        [SerializeField, Range(90f, 720f)]
        [Tooltip("Degrees turned by a drag across the whole screen width.")]
        private float _dragDegreesPerScreen = 360f;
        [SerializeField, Range(0f, 5f)]
        [Tooltip("Seconds after a drag before auto-rotation starts again.")]
        private float _resumeDelay = 1.5f;
        [SerializeField, Range(0f, 0.5f)]
        [Tooltip("Scale-in time of a newly shown model (0.92 -> 1).")]
        private float _appearSeconds = 0.16f;

        private RenderTexture _texture;
        private GameObject _model;
        private GameObject _modelSource;
        private TowerPreviewSettings _settings;
        private Tween _appear;
        private Tween _punch;
        private bool _visible;
        private bool _framed;
        private bool _dragging;
        private float _yaw;
        private float _resumeAt;
        private float _swayTime;
        private Color _rimBaseColor;
        private bool _hasRimBase;
        private Light _savedSun;
        private SphericalHarmonicsL2 _savedAmbient;
        private SphericalHarmonicsL2 _ambient;
        private bool _swapped;

        /// <summary>The picture; bind it to a RawImage. Created on first use.</summary>
        public RenderTexture Texture
        {
            get
            {
                EnsureTexture();
                return _texture;
            }
        }

        public bool HasModel => _model != null;

        private void Awake()
        {
            if (_camera != null)
            {
                _camera.enabled = false;
            }

            if (_rimLight != null)
            {
                _rimBaseColor = _rimLight.color;
                _hasRimBase = true;
            }

            _ambient = BuildAmbient(_ambientSky, _ambientEquator, _ambientGround);
        }

        /// <summary>Sky / horizon / ground gradient as an ambient probe (what the showcase's shadow sides see).</summary>
        /// Solved so it evaluates to exactly <paramref name="sky"/> straight up, <paramref name="equator"/> sideways and
        /// <paramref name="ground"/> straight down (one constant + one light from above + one from below).
        public static SphericalHarmonicsL2 BuildAmbient(Color sky, Color equator, Color ground)
        {
            var constant = new SphericalHarmonicsL2();
            constant.AddAmbientLight(Color.white);
            var fromAbove = new SphericalHarmonicsL2();
            fromAbove.AddDirectionalLight(Vector3.up, Color.white, 1f);
            var fromBelow = new SphericalHarmonicsL2();
            fromBelow.AddDirectionalLight(Vector3.down, Color.white, 1f);

            Vector3[] directions = { Vector3.up, Vector3.right, Vector3.down };
            var samples = new Color[3];
            var m = new float[3, 3];
            SphericalHarmonicsL2[] basis = { constant, fromAbove, fromBelow };
            for (int b = 0; b < 3; b++)
            {
                basis[b].Evaluate(directions, samples);
                for (int d = 0; d < 3; d++)
                {
                    m[d, b] = samples[d].r;
                }
            }

            Vector3 r = Solve3(m, new Vector3(sky.r, equator.r, ground.r));
            Vector3 g = Solve3(m, new Vector3(sky.g, equator.g, ground.g));
            Vector3 bl = Solve3(m, new Vector3(sky.b, equator.b, ground.b));
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(new Color(r.x, g.x, bl.x));
            sh.AddDirectionalLight(Vector3.up, new Color(r.y, g.y, bl.y), 1f);
            sh.AddDirectionalLight(Vector3.down, new Color(r.z, g.z, bl.z), 1f);
            return sh;
        }

        private static Vector3 Solve3(float[,] m, Vector3 t)
        {
            float det = Det(m[0, 0], m[0, 1], m[0, 2], m[1, 0], m[1, 1], m[1, 2], m[2, 0], m[2, 1], m[2, 2]);
            if (Mathf.Abs(det) < 1e-6f)
            {
                return new Vector3(t.y, 0f, 0f);
            }

            float x = Det(t.x, m[0, 1], m[0, 2], t.y, m[1, 1], m[1, 2], t.z, m[2, 1], m[2, 2]) / det;
            float y = Det(m[0, 0], t.x, m[0, 2], m[1, 0], t.y, m[1, 2], m[2, 0], t.z, m[2, 2]) / det;
            float z = Det(m[0, 0], m[0, 1], t.x, m[1, 0], m[1, 1], t.y, m[2, 0], m[2, 1], t.z) / det;
            return new Vector3(x, y, z);
        }

        private static float Det(float a, float b, float c, float d, float e, float f, float g, float h, float i)
        {
            return a * (e * i - f * h) - b * (d * i - f * g) + c * (d * h - e * g);
        }

        // Subscribed only while the showcase is active (SetVisible), so the hooks cost nothing while it is hidden.
        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += HandleBeginCamera;
            RenderPipelineManager.endCameraRendering += HandleEndCamera;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= HandleBeginCamera;
            RenderPipelineManager.endCameraRendering -= HandleEndCamera;
            RestoreLighting();
        }

        private void HandleBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _camera || _swapped)
            {
                return;
            }

            _savedSun = RenderSettings.sun;
            _savedAmbient = RenderSettings.ambientProbe;
            if (_keyLight != null)
            {
                RenderSettings.sun = _keyLight;
            }

            RenderSettings.ambientProbe = _ambient;
            _swapped = true;
        }

        private void HandleEndCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera == _camera)
            {
                RestoreLighting();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if (!_renderLogged)
                {
                    _renderLogged = true;
                    Diagnose("first frame rendered");
                }
#endif
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private bool _renderLogged;
#endif

        /// <summary>Development builds only (compiled out of release): one line per event - never per frame - with what
        /// the preview depends on: graphics API, render texture, camera, and for the model every renderer's mesh,
        /// material shader and whether the GPU supports it. This is what tells an Android failure apart.</summary>
        [System.Diagnostics.Conditional("UNITY_EDITOR"), System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        private void Diagnose(string stage)
        {
            var sb = new System.Text.StringBuilder(512);
            sb.Append("[TowerPreview] ").Append(stage).Append(" | api ").Append(SystemInfo.graphicsDeviceType)
                .Append(" | rt ").Append(_texture != null ? _texture.width + "x" + _texture.height + " " + _texture.graphicsFormat + " aa" + _texture.antiAliasing + " created " + _texture.IsCreated() : "none");
            if (_camera != null)
            {
                sb.Append(" | cam enabled ").Append(_camera.enabled).Append(" active ").Append(_camera.gameObject.activeInHierarchy)
                    .Append(" mask 0x").Append(_camera.cullingMask.ToString("X")).Append(" target ").Append(_camera.targetTexture == _texture)
                    .Append(" msaa ").Append(_camera.allowMSAA).Append(" hdr ").Append(_camera.allowHDR)
                    .Append(" pos ").Append(_camera.transform.position).Append(" far ").Append(_camera.farClipPlane.ToString("0.0"));
            }

            if (_model != null)
            {
                Renderer[] renderers = _model.GetComponentsInChildren<Renderer>(true);
                sb.Append(" | model layer ").Append(_model.layer).Append(" active ").Append(_model.activeInHierarchy).Append(" renderers ").Append(renderers.Length);
                int shown = 0;
                foreach (Renderer r in renderers)
                {
                    if (shown++ >= 6) { sb.Append(" ..."); break; }
                    Mesh mesh = r is SkinnedMeshRenderer smr ? smr.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                    Material m = r.sharedMaterial;
                    sb.Append(" || ").Append(r.name).Append(r.enabled && r.gameObject.activeInHierarchy ? "" : " (off)")
                        .Append(" mesh ").Append(mesh != null ? mesh.name + " v" + mesh.vertexCount : "NULL")
                        .Append(" mat ").Append(m != null ? m.name : "NULL")
                        .Append(" shader ").Append(m != null && m.shader != null ? m.shader.name + (m.shader.isSupported ? "" : " UNSUPPORTED") : "NULL");
                }
            }

            Debug.Log(sb.ToString());
        }

        private void RestoreLighting()
        {
            if (!_swapped)
            {
                return;
            }

            RenderSettings.sun = _savedSun;
            RenderSettings.ambientProbe = _savedAmbient;
            _savedSun = null;
            _swapped = false;
        }

        private void EnsureTexture()
        {
            if (_texture != null)
            {
                return;
            }

            // SINGLE-SAMPLE texture + MSAA-off camera. Verified on a real phone (Redmi Note 14, Mali-G57, Vulkan,
            // 2026-11-23): the former 2x MSAA texture made URP's post-processing blit fail every frame ("Attachment 0 was
            // created with 1 samples but 2 samples were requested" / "EndRenderPass: Not inside a Renderpass") and the
            // preview showed uninitialised memory - fine in the Editor (D3D11), broken on Android. Edges come from FXAA
            // on the camera and from rendering at about the on-screen size instead of upscaling a small texture.
            Vector2Int size = TextureSize();
            var descriptor = new RenderTextureDescriptor(size.x, size.y)
            {
                graphicsFormat = SystemInfo.GetGraphicsFormat(UnityEngine.Experimental.Rendering.DefaultFormat.LDR),
                depthStencilFormat = SystemInfo.GetGraphicsFormat(UnityEngine.Experimental.Rendering.DefaultFormat.DepthStencil),
                msaaSamples = 1,
                useMipMap = false,
                autoGenerateMips = false,
            };
            _texture = new RenderTexture(descriptor) { name = "TowerPreviewRT" };
            _texture.Create();
            if (_camera != null)
            {
                _camera.allowMSAA = false; // must match the single-sample texture (also for scenes built before this fix)
                _camera.targetTexture = _texture;
                var data = _camera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                if (data != null && data.antialiasing == UnityEngine.Rendering.Universal.AntialiasingMode.None)
                {
                    data.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.FastApproximateAntialiasing;
                }
            }

            Diagnose("render texture created");
        }

        /// <summary>Texture size: the configured aspect, at about the picture's on-screen width (85 % of the screen in
        /// the portrait popup) so the model is not upscaled and blurred; never below the configured size, at most 1024
        /// wide (~2.4 MB colour + depth) to stay cheap on phones. Multiples of 8.</summary>
        private Vector2Int TextureSize()
        {
            float aspect = _textureHeight / (float)Mathf.Max(1, _textureWidth);
            int width = Mathf.Clamp(Mathf.RoundToInt(Mathf.Min(Screen.width, Screen.height) * 0.85f), _textureWidth, 1024);
            width = Mathf.Max(64, width / 8 * 8);
            int height = Mathf.Max(64, Mathf.RoundToInt(width * aspect) / 8 * 8);
            return new Vector2Int(width, height);
        }

        /// <summary>Turns the showcase on or off. Off = the camera does not render and nothing moves.</summary>
        public void SetVisible(bool visible)
        {
            if (_visible == visible)
            {
                return;
            }

            _visible = visible;
            if (visible)
            {
                EnsureTexture();
            }

            gameObject.SetActive(visible);
            if (_camera != null)
            {
                _camera.enabled = visible;
            }

            if (visible)
            {
                // Renderer bounds are only valid while active, so a model handed over while hidden is framed now.
                if (_model != null && !_framed)
                {
                    Frame();
                    PlayAppear();
                }
            }
            else
            {
                _appear?.Kill(true);
                _punch?.Kill(true);
                _dragging = false;
            }
        }

        public void Show(GameObject source)
        {
            Show(source, default);
        }

        /// <summary>Shows a visual-only clone of <paramref name="source"/> (a model branch, preview prefab or model
        /// asset). The same source again is a no-op, so refreshing the popup never re-instantiates. Null clears the
        /// pad. Only one model exists at a time: the previous clone is destroyed first.</summary>
        public void Show(GameObject source, TowerPreviewSettings settings)
        {
            Show(source, settings, new Color(0f, 0f, 0f, 0f));
        }

        /// <summary>As Show, and tints the rim light towards <paramref name="accent"/> (the tower's element colour;
        /// alpha 0 = neutral). The environment itself never changes per tower.</summary>
        public void Show(GameObject source, TowerPreviewSettings settings, Color accent)
        {
            if (_rimLight != null && _hasRimBase)
            {
                _rimLight.color = accent.a > 0f ? Color.Lerp(_rimBaseColor, accent, _accentStrength) : _rimBaseColor;
            }

            if (source == _modelSource && _model != null)
            {
                return;
            }

            if (_model != null)
            {
                Destroy(_model);
                _model = null;
            }

            _modelSource = source;
            _settings = settings;
            _framed = false;
            if (source == null || _anchor == null)
            {
                return;
            }

            _appear?.Kill();
            _punch?.Kill();
            _anchor.localRotation = Quaternion.identity;
            _anchor.localScale = Vector3.one;
            _model = Instantiate(source, _anchor);
            _model.name = source.name;
            _model.transform.localPosition = Vector3.zero;
            float startYaw = settings.OverrideRotation ? settings.RotationY : _modelYaw;
            _model.transform.localRotation = Quaternion.Euler(0f, startYaw, 0f) * source.transform.localRotation;
            _model.transform.localScale = source.transform.localScale;
            _model.SetActive(true);
            MakeVisualOnly(_model, settings.EnableVfx);
            Diagnose("show " + source.name);
            _yaw = 0f;
            _swayTime = 0f;
            _resumeAt = 0f;
            if (_visible)
            {
                Frame();
                PlayAppear();
            }
        }

        /// <summary>Switches off everything that is not a renderer or the idle animator, and moves the clone onto
        /// this object's layer. No gameplay script, collider, light or audio runs in the preview; particle effects only
        /// when the entry asks for them (its own looping idle effects - one-shot gameplay bursts stay off).</summary>
        private void MakeVisualOnly(GameObject model, bool enableVfx)
        {
            foreach (Behaviour behaviour in model.GetComponentsInChildren<Behaviour>(true))
            {
                // Scripts, animators, lights, audio - off. Visual-only scripts (tower idle motion, the UFO Base
                // headquarters and its alien crew) keep running, and so does a crew member's Animator, otherwise the
                // crew would stand in its bind pose in the Base review.
                behaviour.enabled = behaviour is IVisualOnlyComponent
                    || (behaviour is Animator && behaviour.GetComponentInParent<AlienDefense.Base.Headquarters.BaseHeadquartersWorker>(true) != null);
            }

            foreach (Collider collider in model.GetComponentsInChildren<Collider>(true))
            {
                collider.enabled = false;
            }

            foreach (ParticleSystem particles in model.GetComponentsInChildren<ParticleSystem>(true))
            {
                bool keep = enableVfx && particles.main.loop;
                particles.gameObject.SetActive(keep);
            }

            // The model stands in the key light: it casts the contact shadow on the pad and takes the pad's light.
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is ParticleSystemRenderer || renderer is TrailRenderer || renderer is LineRenderer)
                {
                    continue;
                }

                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = true;
            }

            int layer = gameObject.layer;
            foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = layer;
            }
        }

        /// <summary>Scales an oversized model down, stands it centred on the pad and pulls the camera back until the
        /// model - at any turn - fills the configured share of the picture.</summary>
        private void Frame()
        {
            _anchor.localRotation = Quaternion.identity;
            _anchor.localScale = Vector3.one;
            if (!TryGetBounds(out Bounds bounds))
            {
                return;
            }

            float biggest = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            float fit = biggest > _maxModelSize ? _maxModelSize / biggest : 1f;
            float scale = fit * _settings.ScaleOrDefault;
            if (!Mathf.Approximately(scale, 1f))
            {
                _model.transform.localScale *= scale;
                TryGetBounds(out bounds);
            }

            // Stand the model's own pivot (the middle of its base - where it stands on a build node) on the middle of
            // the pad, feet on the pad. Centring the bounds instead would let a long barrel push the base off-centre.
            // A model whose pivot lies outside its own footprint falls back to the bounds centre.
            Vector3 pivot = _model.transform.position;
            bool pivotInside = pivot.x >= bounds.min.x && pivot.x <= bounds.max.x && pivot.z >= bounds.min.z && pivot.z <= bounds.max.z;
            Vector3 foot = pivotInside ? new Vector3(pivot.x, bounds.min.y, pivot.z) : new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            Vector3 offset = _anchor.position - foot + Vector3.up * _settings.YOffset;
            _model.transform.position += offset;
            bounds.center += offset;

            // Horizontal reach from the turn axis (the anchor): the bounds' farthest corner (the volume the model sweeps
            // while it spins) and its typical footprint radius (what it stands on).
            // The AABB corner over-states a round model by up to 41% (the Base came out tiny), the half-extent under-
            // states a square one; 1.2x the half-extent (capped at the corner) keeps both in the picture at any turn.
            Vector3 axis = _anchor.position;
            float halfX = Mathf.Max(bounds.max.x - axis.x, axis.x - bounds.min.x);
            float halfZ = Mathf.Max(bounds.max.z - axis.z, axis.z - bounds.min.z);
            float footprint = Mathf.Max(halfX, halfZ);
            float reach = Mathf.Min(Mathf.Sqrt(halfX * halfX + halfZ * halfZ), footprint * 1.2f);

            float padRadius = 0f, padBottom = bounds.min.y;
            if (_pad != null)
            {
                // The pad's top plate (r 0.82 at scale 1) grows with the footprint so every model stands inside its rim.
                float padScale = Mathf.Clamp(footprint * 1.05f / PadTopRadius, 0.85f, 1.45f);
                _pad.localScale = new Vector3(padScale, 1f, padScale);
                padRadius = PadOuterRadius * padScale;
                padBottom = _pad.position.y;
            }

            _framed = true;
            if (_camera == null)
            {
                return;
            }

            // Auto-fit: everything the model sweeps while it turns, and the whole platform it stands on, inside the
            // picture's safe area - the tower keeps _topMargin / _sideMargin free, the platform may come closer to the
            // bottom and the sides (the level plate overlaps the bottom edge). Tall towers pull the camera back by
            // height, wide ones (the Base, Singularity, Omega) by width; small ones bring it closer, so every tower
            // ends up about the same size. Each sample (radius from the turn axis, height) is a ring; readable meshes
            // give their real vertices, so a dome narrower than its foot is not treated as a full-width cylinder.
            CollectSweepSamples(axis, bounds, reach);
            int modelSamples = _sweep.Count;
            if (padRadius > 0f)
            {
                _sweep.Add(new Vector2(padRadius, padBottom));
                _sweep.Add(new Vector2(padRadius, bounds.min.y));
            }

            Quaternion rotation = Quaternion.Euler(_cameraPitch, 180f + _cameraYaw, 0f);
            Vector3 right = rotation * Vector3.right, up = rotation * Vector3.up, forward = rotation * Vector3.forward;
            float tanV = Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float tanH = tanV * (_textureWidth / (float)Mathf.Max(1, _textureHeight));
            float bottom = Mathf.Min(padBottom, bounds.min.y);
            Vector3 focus = new Vector3(axis.x, (bounds.max.y + bottom) * 0.5f, axis.z);
            float distance = 1f;

            // Distance for a given aim point, then re-aim so the content sits between the top and bottom margins;
            // a few rounds settle both (the perspective makes them depend on each other).
            for (int round = 0; round < 4; round++)
            {
                distance = 0.5f;
                for (int s = 0; s < _sweep.Count; s++)
                {
                    bool isPad = s >= modelSamples;
                    float limitH = tanH * (1f - 2f * (isPad ? _padSideMargin : _sideMargin));
                    float limitUp = tanV * (1f - 2f * (isPad ? _bottomMargin : _topMargin));
                    float limitDown = tanV * (1f - 2f * _bottomMargin);
                    Vector2 sample = _sweep[s]; // x = radius, y = height
                    for (int i = 0; i < SweepSamples; i++)
                    {
                        float angle = i * Mathf.PI * 2f / SweepSamples;
                        Vector3 point = new Vector3(axis.x + Mathf.Cos(angle) * sample.x, sample.y, axis.z + Mathf.Sin(angle) * sample.x) - focus;
                        float depth = Vector3.Dot(point, forward);
                        float y = Vector3.Dot(point, up);
                        distance = Mathf.Max(distance, Mathf.Abs(Vector3.Dot(point, right)) / limitH - depth);
                        distance = Mathf.Max(distance, Mathf.Abs(y) / (y > 0f ? limitUp : limitDown) - depth);
                    }
                }

                // Where the content lands on screen (-1 bottom .. 1 top) vs where the margins want it.
                float high = -10f, low = 10f;
                for (int s = 0; s < _sweep.Count; s++)
                {
                    Vector2 sample = _sweep[s];
                    for (int i = 0; i < SweepSamples; i++)
                    {
                        float angle = i * Mathf.PI * 2f / SweepSamples;
                        Vector3 point = new Vector3(axis.x + Mathf.Cos(angle) * sample.x, sample.y, axis.z + Mathf.Sin(angle) * sample.x) - focus;
                        float screenY = Vector3.Dot(point, up) / ((distance + Vector3.Dot(point, forward)) * tanV);
                        high = Mathf.Max(high, s < modelSamples ? screenY + 2f * _topMargin : screenY + 2f * _bottomMargin);
                        low = Mathf.Min(low, screenY - 2f * _bottomMargin);
                    }
                }

                // Centre the [low, high] span (margins included) on the picture: move the aim point along the camera's up.
                float offCentre = (high + low) * 0.5f;
                focus += up * (offCentre * tanV * distance);
            }

            distance *= _settings.CameraDistanceOrDefault;
            _camera.transform.SetPositionAndRotation(focus - forward * distance, rotation);
            _camera.nearClipPlane = 0.1f;
            _camera.farClipPlane = distance + 40f;
            ApplyYaw();
            Diagnose("framed: bounds " + bounds.center + " size " + bounds.size + " cam dist " + distance.ToString("0.00"));
        }

        private const float PadTopRadius = 0.82f;
        private const float PadOuterRadius = 1.14f; // the platform's skirt at scale 1 (TowerPreviewWorldBuilder)
        private const int SweepSamples = 16;
        private const int MaxVertexSamples = 1200;

        private readonly System.Collections.Generic.List<Vector2> _sweep = new System.Collections.Generic.List<Vector2>(MaxVertexSamples + 8);
        private readonly System.Collections.Generic.List<Vector3> _vertices = new System.Collections.Generic.List<Vector3>(4096);

        /// <summary>Fills _sweep with (radius from the turn axis, world height) samples of the shown model: real mesh
        /// vertices where the mesh is readable (editor, generated meshes), else the bounds' cylinder. Runs once per
        /// shown model, never per frame; the lists are reused.</summary>
        private void CollectSweepSamples(Vector3 axis, Bounds bounds, float reach)
        {
            _sweep.Clear();
            bool unreadable = false;
            int totalVertices = 0;
            MeshFilter[] filters = _model.GetComponentsInChildren<MeshFilter>(false);
            for (int i = 0; i < filters.Length; i++)
            {
                Mesh mesh = filters[i].sharedMesh;
                if (mesh == null)
                {
                    continue;
                }

                if (!mesh.isReadable)
                {
                    unreadable = true;
                    break;
                }

                totalVertices += mesh.vertexCount;
            }

            if (unreadable || totalVertices == 0 || _model.GetComponentInChildren<SkinnedMeshRenderer>() != null)
            {
                for (int level = 0; level < 2; level++)
                {
                    _sweep.Add(new Vector2(reach, level == 0 ? bounds.min.y : bounds.max.y));
                }

                return;
            }

            int stride = Mathf.Max(1, Mathf.CeilToInt(totalVertices / (float)MaxVertexSamples));
            for (int i = 0; i < filters.Length; i++)
            {
                Mesh mesh = filters[i].sharedMesh;
                Renderer renderer = filters[i].GetComponent<Renderer>();
                if (mesh == null || renderer == null || !renderer.enabled)
                {
                    continue;
                }

                mesh.GetVertices(_vertices);
                Matrix4x4 toWorld = filters[i].transform.localToWorldMatrix;
                for (int v = 0; v < _vertices.Count; v += stride)
                {
                    Vector3 p = toWorld.MultiplyPoint3x4(_vertices[v]);
                    _sweep.Add(new Vector2(new Vector2(p.x - axis.x, p.z - axis.z).magnitude, p.y));
                }
            }

            _vertices.Clear();
        }

        private bool TryGetBounds(out Bounds bounds)
        {
            bounds = default;
            bool any = false;
            foreach (Renderer renderer in _model.GetComponentsInChildren<Renderer>(false))
            {
                if (renderer is ParticleSystemRenderer || renderer is TrailRenderer || !renderer.enabled)
                {
                    continue;
                }

                if (any)
                {
                    bounds.Encapsulate(renderer.bounds);
                }
                else
                {
                    bounds = renderer.bounds;
                    any = true;
                }
            }

            return any;
        }

        private void Update()
        {
            // Android can drop GPU resources when the app goes to the background: recreate the same texture object so
            // the RawImage keeps its reference (cheap check, only while the showcase is visible).
            if (_visible && _texture != null && !_texture.IsCreated())
            {
                _texture.Create();
                Diagnose("render texture recreated");
            }

            if (!_visible || _model == null || !_framed || _dragging)
            {
                return;
            }

            if (_settings.DisableAutoRotate || Time.unscaledTime < _resumeAt)
            {
                return;
            }

            if (_idleMotion == IdleMotion.Sway)
            {
                if (_swayDegrees <= 0f)
                {
                    return;
                }

                // Eases from wherever a drag left it back into the sway (no jump).
                _swayTime += Time.unscaledDeltaTime;
                float target = Mathf.Sin(_swayTime * Mathf.PI * 2f / _swayPeriod) * _swayDegrees;
                _yaw = Mathf.LerpAngle(_yaw, target, 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime));
            }
            else
            {
                if (_autoRotateSpeed <= 0f)
                {
                    return;
                }

                _yaw += _autoRotateSpeed * Time.unscaledDeltaTime;
            }

            ApplyYaw();
        }

        private void ApplyYaw()
        {
            _yaw = Mathf.Repeat(_yaw, 360f);
            if (_anchor != null)
            {
                _anchor.localRotation = Quaternion.Euler(0f, _yaw, 0f);
            }
        }

        /// <summary>Drag input from the preview picture (screen pixels). Turns the model around Y.</summary>
        public void BeginDrag()
        {
            _dragging = true;
        }

        public void Drag(float screenDeltaX)
        {
            if (_model == null)
            {
                return;
            }

            float width = Mathf.Max(1f, Screen.width);
            _yaw -= screenDeltaX / width * _dragDegreesPerScreen;
            ApplyYaw();
            _resumeAt = Time.unscaledTime + _resumeDelay;
        }

        public void EndDrag()
        {
            _dragging = false;
            _resumeAt = Time.unscaledTime + _resumeDelay;
        }

        /// <summary>The new model grows in from 92%.</summary>
        private void PlayAppear()
        {
            _appear?.Kill();
            if (_anchor == null || _appearSeconds <= 0f)
            {
                return;
            }

            _anchor.localScale = Vector3.one * 0.92f;
            _appear = _anchor.DOScale(1f, _appearSeconds).SetEase(Ease.OutBack).SetUpdate(true).SetLink(gameObject);
        }

        /// <summary>The level-up pop: the model swells and settles.</summary>
        public void PlayPunch()
        {
            if (_anchor == null)
            {
                return;
            }

            _appear?.Kill(true);
            _punch?.Kill(true);
            _anchor.localScale = Vector3.one;
            _punch = _anchor.DOPunchScale(Vector3.one * 0.09f, 0.4f, 5, 0.6f).SetUpdate(true).SetLink(gameObject);
        }

        private void OnDestroy()
        {
            _appear?.Kill();
            _punch?.Kill();
            if (_camera != null)
            {
                _camera.targetTexture = null;
            }

            if (_texture != null)
            {
                _texture.Release();
                Destroy(_texture);
                _texture = null;
            }
        }
    }
}
