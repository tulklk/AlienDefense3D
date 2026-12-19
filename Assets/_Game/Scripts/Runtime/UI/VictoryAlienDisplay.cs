using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace AlienDefense.UI
{
    /// <summary>Shows the rigged victory alien behind the "Victory!" header. The panel's canvas is Screen Space - Overlay, where
    /// sprite renderers cannot draw, so one orthographic camera renders the alien alone (its own layer, far below the level) into a
    /// transparent RenderTexture shown by this object's RawImage. The header art, drawn later, hides the lower body.
    ///
    /// Lifecycle: the alien and camera are created on the first Play and reused; they are active and the texture exists only while the
    /// victory panel is open. Play is ignored while already playing, so refreshing rewards never restarts the animation.
    /// Decoration only: no raycasts, never touches Time.timeScale, rewards or the game state.</summary>
    [RequireComponent(typeof(RawImage))]
    public sealed class VictoryAlienDisplay : MonoBehaviour
    {
        // The part of the rig's bind layout the camera frames (1 unit = 100 layout px; the rig root is the hem of the suit).
        public const float ViewWidth = 5.6f;
        public const float ViewBottom = -0.3f;
        public const float ViewTop = 5.3f;
        public const float HeaderLine = 0.42f; // rig height that sits on the header's top edge; everything lower is hidden
        public const float HeadTop = 4.77f;
        private const float Headroom = 0.3f;   // the jump's overshoot

        [SerializeField] private RawImage _image;
        [SerializeField] private VictoryAlienRig _prefab;
        [SerializeField] private VictoryCelebrationView _celebration;
        [SerializeField, Tooltip("The main panel: its top edge places the alien.")] private RectTransform _panel;
        [SerializeField, Tooltip("Header top edge, canvas units below the panel's top edge.")] private float _headerInset = 70f;
        [SerializeField, Tooltip("Visible height above the header (canvas units); shrinks on short screens / notches.")] private Vector2 _height = new Vector2(120f, 360f);
        [SerializeField] private float _topMargin = 14f;
        [SerializeField, Tooltip("Seconds after the panel starts to open.")] private float _enterDelay = 0.3f;
        [SerializeField, Tooltip("Layer only this camera renders.")] private int _layer = 18;

        private static readonly Vector3 StagePosition = new Vector3(0f, -2000f, 0f);

        private GameObject _stage;
        private Camera _camera;
        private VictoryAlienRig _rig;
        private RenderTexture _texture;
        private bool _playing, _entered, _peakRaised;
        private float _delay;
        private Vector2Int _screen;
        private Rect _safeArea;
        private Vector2 _canvasSize;

        /// <summary>First arms-up moment of a newly opened victory panel (sound cue; once per panel, never for the special cheer).</summary>
        public static event Action FirstCheerPeak;

        public bool IsPlaying => _playing;
        public VictoryAlienRig Rig => _rig;
        public RenderTexture Texture => _texture;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => FirstCheerPeak = null;

        public void Play()
        {
            if (_playing || _prefab == null) return;
            _playing = true;
            _entered = false;
            _peakRaised = false;
            _delay = _enterDelay;
            _image.enabled = false;
            EnsureStage();
            Layout();
            EnsureTexture();
        }

        /// <summary>Stops everything at once (Next, panel hidden, scene leaving).</summary>
        public void Stop()
        {
            _playing = false;
            if (_image != null)
            {
                _image.enabled = false;
                _image.texture = null;
            }

            if (_stage != null) _stage.SetActive(false);
            ReleaseTexture();
        }

        private void OnDisable() => Stop();

        private void OnDestroy()
        {
            ReleaseTexture();
            if (_rig != null) _rig.CheerPeak -= HandleCheerPeak;
            if (_stage != null) Destroy(_stage);
        }

        private void Update()
        {
            if (!_playing) return;
            if (!_entered)
            {
                _delay -= Mathf.Min(Time.unscaledDeltaTime, 0.05f); // a hitch while the panel opens never eats the entrance
                if (_delay > 0f) return;
                _entered = true;
                Layout(); // the panel may have been filled before it was activated
                _stage.SetActive(true);
                _rig.Restart();
                _image.texture = _texture;
                _image.enabled = true;
            }

            // the canvas follows a resolution change a frame later than Screen does, so both are watched
            if (_screen.x != Screen.width || _screen.y != Screen.height || _safeArea != Screen.safeArea || _canvasSize != ((RectTransform)transform.parent).rect.size)
            {
                Layout();
                EnsureTexture();
                _image.texture = _texture;
            }
        }

        // ------------------------------------------------------------------ stage

        private void EnsureStage()
        {
            if (_stage != null) return;
            _stage = new GameObject("VictoryAlienStage");
            _stage.SetActive(false);
            _stage.transform.position = StagePosition;
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(_stage, gameObject.scene);

            _rig = Instantiate(_prefab, _stage.transform);
            _rig.CheerPeak += HandleCheerPeak;
            foreach (Transform t in _rig.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = _layer;

            var camGo = new GameObject("VictoryAlienCamera");
            camGo.transform.SetParent(_stage.transform, false);
            camGo.transform.localPosition = new Vector3(0f, (ViewTop + ViewBottom) * 0.5f, -10f);
            _camera = camGo.AddComponent<Camera>();
            _camera.orthographic = true;
            _camera.orthographicSize = (ViewTop - ViewBottom) * 0.5f;
            _camera.nearClipPlane = 1f;
            _camera.farClipPlane = 20f;
            _camera.cullingMask = 1 << _layer;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Color.clear;
            _camera.allowHDR = false;
            _camera.allowMSAA = false;
            _camera.useOcclusionCulling = false;
            _camera.depth = -50f;
            UniversalAdditionalCameraData data = _camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.requiresColorOption = CameraOverrideOption.Off;
            data.requiresDepthOption = CameraOverrideOption.Off;
            data.antialiasing = AntialiasingMode.None;
            data.volumeLayerMask = 0;
        }

        private void EnsureTexture()
        {
            Canvas canvas = _image.canvas;
            float scale = canvas != null ? canvas.rootCanvas.scaleFactor : 1f;
            int height = Mathf.Clamp(Mathf.CeilToInt(_image.rectTransform.rect.height * scale / 16f) * 16, 128, 1024);
            int width = Mathf.Max(16, Mathf.RoundToInt(height * ViewWidth / (ViewTop - ViewBottom)));
            if (_texture != null && _texture.width == width && _texture.height == height) return;
            ReleaseTexture();
            _texture = new RenderTexture(width, height, 16, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = "VictoryAlienRT", antiAliasing = 1, useMipMap = false, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
            };
            _texture.Create();
            if (_camera != null) _camera.targetTexture = _texture;
        }

        private void ReleaseTexture()
        {
            if (_texture == null) return;
            if (_camera != null) _camera.targetTexture = null;
            _texture.Release();
            Destroy(_texture);
            _texture = null;
        }

        // ------------------------------------------------------------------ layout

        /// <summary>Visible alien height for the free space between the header and the top of the safe area.</summary>
        public static float FitHeight(float freeSpace, Vector2 range) => Mathf.Clamp(freeSpace, range.x, range.y);

        private void Layout()
        {
            _screen = new Vector2Int(Screen.width, Screen.height);
            _safeArea = Screen.safeArea;
            var parent = (RectTransform)transform.parent;
            _canvasSize = parent.rect.size;
            float header = _panel.anchoredPosition.y + _panel.rect.height * (1f - _panel.pivot.y) - _headerInset; // from the parent's centre
            float safeTop = _screen.y > 0 ? _safeArea.yMax / _screen.y : 1f;
            float top = parent.rect.height * (Mathf.Clamp01(safeTop) - 0.5f);
            float visible = FitHeight(top - _topMargin - header, _height);
            float unit = visible / (HeadTop + Headroom - HeaderLine);
            RectTransform rt = _image.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, (HeaderLine - ViewBottom) / (ViewTop - ViewBottom)); // pivot = the header line
            rt.sizeDelta = new Vector2(ViewWidth, ViewTop - ViewBottom) * unit;
            rt.anchoredPosition = new Vector2(_panel.anchoredPosition.x, header);
        }

        // ------------------------------------------------------------------ cheer

        private void HandleCheerPeak(int index)
        {
            if (!_playing) return;
            if (!_peakRaised)
            {
                _peakRaised = true;
                FirstCheerPeak?.Invoke();
            }

            if (_celebration == null) return;
            _celebration.CheerBurst(ToCanvasWorld(_rig.FistLeft), -1, index == 0);
            _celebration.CheerBurst(ToCanvasWorld(_rig.FistRight), 1, index == 0);
        }

        private Vector3 ToCanvasWorld(Vector3 stagePoint)
        {
            Vector3 v = _camera.WorldToViewportPoint(stagePoint);
            Rect r = _image.rectTransform.rect;
            return _image.rectTransform.TransformPoint(new Vector3(r.xMin + v.x * r.width, r.yMin + v.y * r.height, 0f));
        }

#if UNITY_EDITOR
        public void EditorSetup(RawImage image, VictoryAlienRig prefab, VictoryCelebrationView celebration, RectTransform panel)
        {
            _image = image;
            _prefab = prefab;
            _celebration = celebration;
            _panel = panel;
        }
#endif
    }
}
