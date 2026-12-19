using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI
{
    /// <summary>The victory screen's celebration (2026-11-14): animated golden rays and a breathing aura behind the
    /// "Victory!" banner, slow twinkling sparkles around the top of the panel, stylised fireworks launching up the two
    /// sides of the panel and bursting outwards, and a soft glow behind Next once it can be pressed.
    ///
    /// Pure UI, so it renders correctly on the Screen Space canvas the panel lives on (no ParticleSystem, no lights, no
    /// new package): the rays are one procedural mesh (<see cref="VictoryRaysGraphic"/>), everything else is pooled
    /// UI Images on one generated atlas (one material, one texture). The pools are created once, on the first Play,
    /// and reused; nothing is instantiated or destroyed while it runs and Update allocates nothing.
    ///
    /// Runs on unscaled time - the result screen can open while the game clock is stopped - and never touches
    /// Time.timeScale, the rewards or the game state. Decoration only: every image has raycastTarget off.
    /// VictoryPanelView drives it: Play when the reveal starts, SetNextReady when Next becomes pressable, Stop on Next
    /// (also on disable, so a scene change or a hidden panel always leaves it clean).</summary>
    public sealed class VictoryCelebrationView : MonoBehaviour
    {
        public enum Quality
        {
            Auto = 0,
            Low = 1,
            Medium = 2,
            High = 3,
        }

        private sealed class Particle
        {
            public RectTransform Rect;
            public Image Image;
            public CanvasRenderer Renderer;
            public bool Active;
            public Vector2 Position;
            public Vector2 Velocity;
            public float Age;
            public float Life;
            public float Size;
            public float Phase;
            public int Kind;           // spark: 0 streak, 1 twinkle dot, 2 star, 3 confetti | flash/ring: 0 flash, 1 ring
            public float Spin;
        }

        private sealed class Rocket
        {
            public Particle Head;
            public Particle Trail;
            public bool Active;
            public Vector2 Start;
            public Vector2 Control;
            public Vector2 End;
            public float Age;
            public float Duration;
            public int Side;
            public bool Big;
            public Color Color;
        }

        private struct Launch
        {
            public float Time;
            public int Side;
            public bool Big;
        }

        [Header("Golden rays")]
        [SerializeField]
        private VictoryRaysGraphic _raysMain;

        [SerializeField]
        [Tooltip("Optional. A second, softer fan turning the other way - where the two overlap the light shifts.")]
        private VictoryRaysGraphic _raysSoft;

        [SerializeField]
        [Tooltip("Optional. Soft golden glow behind the banner.")]
        private Image _aura;

        [SerializeField, Range(0f, 30f)]
        [Tooltip("Degrees per second.")]
        private float _raysSpeed = 6f;

        [SerializeField, Range(-30f, 30f)]
        private float _softRaysSpeed = -4f;

        [SerializeField, Range(0.5f, 6f)]
        private float _auraPulsePeriod = 2.6f;

        [Header("Sparkles")]
        [SerializeField]
        [Tooltip("Area around the top of the panel the sparkles appear in (they are parented to it).")]
        private RectTransform _sparkleArea;

        [SerializeField, Range(0.1f, 2f)]
        [Tooltip("Average seconds between two sparkles.")]
        private float _sparkleInterval = 0.32f;

        [SerializeField]
        [Tooltip("Optional. No sparkle appears inside this rect (the alien's face).")]
        private RectTransform _keepClear;

        [Header("Fireworks")]
        [SerializeField]
        [Tooltip("Full-screen layer the fireworks are drawn on (in front of the panel art, behind Next and the popups).")]
        private RectTransform _fireworksLayer;

        [SerializeField]
        [Tooltip("The main panel: bursts are placed off its real corners, so they follow any screen size.")]
        private RectTransform _panel;

        [SerializeField]
        [Tooltip("The generated 256 x 256 effect atlas (VictoryPanelBuilder): glow, ring, star, dot and streak in fixed " +
                 "cells. One texture for every particle keeps the whole celebration in a single batch.")]
        private Texture2D _atlas;

        [SerializeField]
        private Color[] _palette =
        {
            new Color32(0xFF, 0xD5, 0x4A, 0xFF), // golden yellow
            new Color32(0xFF, 0xAA, 0x24, 0xFF), // bright gold
            new Color32(0x36, 0xE7, 0xFF, 0xFF), // cyan
            new Color32(0xFF, 0x65, 0xD8, 0xFF), // magical pink
            new Color32(0xAA, 0x65, 0xFF, 0xFF), // purple
        };

        [SerializeField]
        private Color _softWhite = new Color32(0xFF, 0xF6, 0xDA, 0xFF);

        [Header("Next")]
        [SerializeField]
        [Tooltip("Optional. Glow behind the Next button, breathing once Next can be pressed.")]
        private Image _nextGlow;

        [Header("Quality")]
        [SerializeField]
        [Tooltip("Auto follows the game's graphics quality (Settings): the lowest level is Low, the highest High.")]
        private Quality _quality = Quality.Auto;

        [Header("Continuous Fireworks")]
        [SerializeField]
        [Tooltip("Keep launching rockets after the opening volley until the panel closes.")]
        private bool _continuousFireworks = true;

        [SerializeField, Range(0.3f, 3f)]
        [Tooltip("Seconds between looping rockets at Medium quality (Low x1.8, High x0.75), +-25% jitter.")]
        private float _loopInterval = 0.85f;

        private const int MaxSparks = 112;
        private const int MaxFlashes = 10;
        private const int MaxRockets = 4;
        private const int MaxSparkles = 12;
        private const int MaxLaunches = 8;

        private Particle[] _sparks;
        private Particle[] _flashes;
        private Particle[] _sparkles;
        private Rocket[] _rockets;
        private readonly Launch[] _launches = new Launch[MaxLaunches];
        private readonly Vector3[] _corners = new Vector3[4];
        private int _launchCount;
        private int _nextLaunch;
        private bool _playing;
        private bool _nextReady;
        private float _time;
        private float _nextReadyTime;
        private float _nextSparkle;
        private float _nextLoopLaunch;
        private int _loopSide = -1;
        private int _loopCount;
        private Quality _resolved = Quality.Medium;

        public bool IsPlaying => _playing;

        /// <summary>Starts (or restarts) the celebration from its first frame.</summary>
        public void Play()
        {
            EnsurePools();
            Clear();
            _resolved = ResolveQuality();
            BuildSchedule();
            _time = 0f;
            _nextLaunch = 0;
            _loopCount = 0;
            _loopSide = -1;
            _nextLoopLaunch = float.MaxValue; // armed by the last opening launch
            _nextReady = false;
            _nextSparkle = 0.5f;
            _playing = true;
            enabled = true;

            if (_raysMain != null)
            {
                _raysMain.rectTransform.localEulerAngles = Vector3.zero;
            }

            if (_raysSoft != null)
            {
                _raysSoft.rectTransform.localEulerAngles = new Vector3(0f, 0f, 15f);
            }

            UpdateRays(); // first frame already in its intro pose, never a pop at full brightness
        }

        /// <summary>Next can be pressed: its glow starts breathing.</summary>
        public void SetNextReady()
        {
            if (!_playing || _nextReady)
            {
                return;
            }

            _nextReady = true;
            _nextReadyTime = _time;
        }

        /// <summary>Clears every effect at once (Next pressed, panel hidden, scene leaving).</summary>
        public void Stop()
        {
            _playing = false;
            Clear();
        }

        private void OnDisable()
        {
            Stop();
        }

        private void OnDestroy()
        {
            // the five runtime sprites are this instance's own objects - free them with it (no leak across levels)
            DestroySprite(_glowSprite);
            DestroySprite(_ringSprite);
            DestroySprite(_starSprite);
            DestroySprite(_dotSprite);
            DestroySprite(_streakSprite);
            DestroySprite(_confettiSprite);
        }

        private static void DestroySprite(Sprite sprite)
        {
            if (sprite != null)
            {
                Destroy(sprite);
            }
        }

        private void Update()
        {
            if (!_playing)
            {
                return;
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f); // a hitch never teleports the sparks
            _time += dt;

            UpdateRays();
            UpdateSparkles(dt);
            UpdateSchedule();
            UpdateRockets(dt);
            UpdateSparks(dt);
            UpdateFlashes(dt);
            UpdateNextGlow();
        }

        // ------------------------------------------------------------------ golden rays + aura

        private void UpdateRays()
        {
            // 0.1-0.5 s: the light opens up from behind the banner with a small overshoot; then it just lives.
            float intro = Smooth01((_time - 0.1f) / 0.4f);
            float scale = Mathf.LerpUnclamped(0.45f, 1f, EaseOutBack(intro));
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            if (_raysMain != null)
            {
                RectTransform rt = _raysMain.rectTransform;
                rt.localScale = Vector3.one * scale;
                rt.Rotate(0f, 0f, _raysSpeed * dt);
                _raysMain.canvasRenderer.SetAlpha(intro * (0.82f + 0.18f * Mathf.Sin(_time * 2.4f)));
            }

            if (_raysSoft != null)
            {
                RectTransform rt = _raysSoft.rectTransform;
                rt.localScale = Vector3.one * (scale * 1.08f);
                rt.Rotate(0f, 0f, _softRaysSpeed * dt);
                _raysSoft.canvasRenderer.SetAlpha(intro * (0.6f + 0.25f * Mathf.Sin(_time * 1.9f + 1.3f)));
            }

            if (_aura != null)
            {
                float pulse = Mathf.Sin(_time * Mathf.PI * 2f / _auraPulsePeriod);
                // a brighter swell as the panel lands, settling into the slow breath
                float swell = 1f + 0.35f * Mathf.Exp(-Mathf.Max(0f, _time - 0.5f) * 2.5f) * intro;
                _aura.rectTransform.localScale = Vector3.one * (scale * (1f + 0.06f * pulse) * swell);
                _aura.canvasRenderer.SetAlpha(intro * (0.78f + 0.22f * pulse));
            }
        }

        // ------------------------------------------------------------------ sparkles

        private void UpdateSparkles(float dt)
        {
            if (_sparkleArea != null && _time >= _nextSparkle)
            {
                int max = _resolved == Quality.Low ? 5 : _resolved == Quality.High ? MaxSparkles : 9;
                _nextSparkle = _time + _sparkleInterval * Random.Range(0.6f, 1.4f) * (_resolved == Quality.Low ? 1.6f : 1f);
                Particle p = Acquire(_sparkles, max);
                if (p != null)
                {
                    Rect area = _sparkleArea.rect;
                    p.Position = KeepClear(new Vector2(Random.Range(area.xMin, area.xMax), Random.Range(area.yMin, area.yMax)), area);
                    p.Velocity = new Vector2(Random.Range(-4f, 4f), Random.Range(12f, 28f));
                    p.Life = Random.Range(0.8f, 1.5f);
                    p.Size = Random.Range(28f, 58f);
                    p.Spin = Random.Range(-80f, 80f);
                    p.Image.color = Color.Lerp(_palette.Length > 0 ? _palette[0] : Color.yellow, _softWhite, Random.value);
                    p.Rect.localEulerAngles = new Vector3(0f, 0f, Random.Range(0f, 90f));
                    Show(p);
                }
            }

            for (int i = 0; i < _sparkles.Length; i++)
            {
                Particle p = _sparkles[i];
                if (!p.Active)
                {
                    continue;
                }

                p.Age += dt;
                float u = p.Age / p.Life;
                if (u >= 1f)
                {
                    Hide(p);
                    continue;
                }

                p.Position += p.Velocity * dt;
                float bell = Mathf.Sin(u * Mathf.PI);
                p.Rect.anchoredPosition = p.Position;
                p.Rect.sizeDelta = new Vector2(p.Size, p.Size) * (0.35f + 0.65f * bell);
                p.Rect.Rotate(0f, 0f, p.Spin * dt);
                p.Renderer.SetAlpha(bell * bell);
            }
        }

        /// <summary>Moves a sparkle that would land on the alien's face out to the nearer side of it.</summary>
        private Vector2 KeepClear(Vector2 position, Rect area)
        {
            if (_keepClear == null || !_keepClear.gameObject.activeInHierarchy)
            {
                return position;
            }

            Rect r = _keepClear.rect;
            Vector2 min = _sparkleArea.InverseTransformPoint(_keepClear.TransformPoint(r.min));
            Vector2 max = _sparkleArea.InverseTransformPoint(_keepClear.TransformPoint(r.max));
            if (position.x > min.x && position.x < max.x && position.y > min.y && position.y < max.y)
            {
                position.x = position.x < (min.x + max.x) * 0.5f ? Random.Range(area.xMin, min.x) : Random.Range(max.x, area.xMax);
            }

            return position;
        }

        // ------------------------------------------------------------------ the alien's cheer

        /// <summary>A fist at the top of its swing: a small flash, golden stars and gold / cyan / purple confetti thrown up and away
        /// from the face. Uses the fireworks' pools; confetti fades before it could fall over the header.</summary>
        public void CheerBurst(Vector3 worldPosition, int side, bool big)
        {
            if (!_playing || _fireworksLayer == null || !PanelBounds(out _, out _, out float top, out _))
            {
                return;
            }

            _confettiFloor = top - 40f;
            Vector2 centre = _fireworksLayer.InverseTransformPoint(worldPosition);
            SpawnFlash(centre, big ? 190f : 130f, 0.3f, Color.Lerp(_softWhite, Pick(0), 0.4f), 0f, 0);
            int stars = _resolved == Quality.Low ? 3 : big ? 6 : 4;
            int confetti = _resolved == Quality.Low ? 3 : big ? 9 : 5;
            float baseAngle = side < 0 ? 125f : 55f; // up and outward
            for (int i = 0; i < stars + confetti; i++)
            {
                Particle p = Acquire(_sparks, _sparks.Length);
                if (p == null)
                {
                    return;
                }

                bool star = i < stars;
                float spread = star ? Mathf.Lerp(-40f, 80f, (i + Random.value) / stars) * -side : Random.Range(-30f, 55f) * -side;
                float angle = (baseAngle + spread) * Mathf.Deg2Rad;
                p.Kind = star ? 2 : 3;
                p.Position = centre;
                p.Velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (star ? Random.Range(260f, 420f) : Random.Range(300f, 560f));
                p.Life = star ? Random.Range(0.55f, 0.85f) : Random.Range(1f, 1.5f);
                p.Size = star ? Random.Range(30f, 50f) : Random.Range(10f, 15f);
                p.Phase = Random.Range(0f, 6.28f);
                p.Spin = Random.Range(-260f, 260f);
                p.Image.sprite = star ? _starSprite : _confettiSprite;
                p.Image.color = star ? Color.Lerp(Pick(0), _softWhite, Random.value * 0.6f) : Pick(i % 3 == 0 ? 0 : i % 3 == 1 ? 2 : 4);
                p.Rect.sizeDelta = Vector2.zero;
                p.Rect.localEulerAngles = new Vector3(0f, 0f, Random.Range(0f, 360f));
                Show(p);
            }
        }

        // ------------------------------------------------------------------ fireworks

        /// <summary>Left first, then right, then smaller bursts alternating sides, then quiet. Low quality keeps the
        /// first two only; High adds two more.</summary>
        private void BuildSchedule()
        {
            _launchCount = 0;
            AddLaunch(0.4f, -1, true);   // bursts at 0.8 s
            AddLaunch(1.0f, 1, true);    // bursts at 1.4 s
            if (_resolved == Quality.Low)
            {
                return;
            }

            AddLaunch(1.8f, -1, false);
            AddLaunch(2.35f, 1, false);
            AddLaunch(2.9f, -1, false);
            if (_resolved == Quality.High)
            {
                AddLaunch(3.4f, 1, false);
                AddLaunch(4.1f, -1, false);
                AddLaunch(4.7f, 1, false);
            }
        }

        private void AddLaunch(float time, int side, bool big)
        {
            if (_launchCount < _launches.Length)
            {
                _launches[_launchCount++] = new Launch { Time = time, Side = side, Big = big };
            }
        }

        private void UpdateSchedule()
        {
            while (_nextLaunch < _launchCount && _time >= _launches[_nextLaunch].Time)
            {
                Launch launch = _launches[_nextLaunch++];
                StartRocket(launch.Side, launch.Big);
                _loopSide = -launch.Side;
                _nextLoopLaunch = _time + LoopInterval();
            }

            // After the opening volley the show keeps going for as long as the panel is up (user request
            // 2026-11-15: continuous fireworks), alternating sides with every few rockets a big one. The pools cap
            // what is on screen, so a slow device just skips a rocket instead of allocating.
            if (_continuousFireworks && _nextLaunch >= _launchCount && _time >= _nextLoopLaunch)
            {
                _loopCount++;
                StartRocket(_loopSide, _loopCount % 3 == 0 && _resolved != Quality.Low);
                _loopSide = -_loopSide;
                _nextLoopLaunch = _time + LoopInterval();
            }
        }

        private float LoopInterval()
        {
            float interval = _resolved == Quality.Low ? _loopInterval * 1.8f : _resolved == Quality.High ? _loopInterval * 0.75f : _loopInterval;
            return interval * Random.Range(0.75f, 1.25f);
        }

        /// <summary>Panel corners in the fireworks layer's space (they move with the reveal's scale; read live).</summary>
        private bool PanelBounds(out float left, out float right, out float top, out float bottom)
        {
            left = right = top = bottom = 0f;
            if (_panel == null || _fireworksLayer == null)
            {
                return false;
            }

            _panel.GetWorldCorners(_corners);
            Vector3 bl = _fireworksLayer.InverseTransformPoint(_corners[0]);
            Vector3 tr = _fireworksLayer.InverseTransformPoint(_corners[2]);
            left = bl.x;
            bottom = bl.y;
            right = tr.x;
            top = tr.y;
            return true;
        }

        private void StartRocket(int side, bool big)
        {
            if (!PanelBounds(out float left, out float right, out float top, out float bottom))
            {
                return;
            }

            Rocket rocket = null;
            for (int i = 0; i < _rockets.Length; i++)
            {
                if (!_rockets[i].Active)
                {
                    rocket = _rockets[i];
                    break;
                }
            }

            if (rocket == null)
            {
                return;
            }

            Rect layer = _fireworksLayer.rect;
            float height = top - bottom;
            float headerY = top - height * 0.09f; // the "Victory!" banner
            float edge = side < 0 ? left : right;

            // Bursts sit on the panel's outer edge, level with or above the banner - well clear of the reward box.
            Vector2 end = big
                ? new Vector2(edge - side * Random.Range(20f, 90f), headerY + Random.Range(30f, 130f))
                : new Vector2(edge - side * Random.Range(-20f, 120f), headerY + Random.Range(-40f, 200f));
            end.x = Mathf.Clamp(end.x, layer.xMin + 90f, layer.xMax - 90f);
            end.y = Mathf.Min(end.y, layer.yMax - 220f); // beside the banner, never up where half the burst would leave the screen

            var start = new Vector2(edge + side * 40f, headerY - Random.Range(380f, 480f));
            start.x = Mathf.Clamp(start.x, layer.xMin + 30f, layer.xMax - 30f);

            rocket.Start = start;
            rocket.End = end;
            rocket.Control = (start + end) * 0.5f + new Vector2(side * 70f, 40f); // bows outward on the way up
            rocket.Age = 0f;
            rocket.Duration = big ? 0.4f : 0.34f;
            rocket.Side = side;
            rocket.Big = big;
            rocket.Color = Pick(Random.Range(0, 3) == 0 ? 2 : Random.Range(0, 2)); // gold mostly, sometimes cyan
            rocket.Active = true;
            rocket.Head.Image.color = Color.Lerp(rocket.Color, _softWhite, 0.5f);
            rocket.Trail.Image.color = rocket.Color;
            Show(rocket.Head);
            Show(rocket.Trail);
        }

        private void UpdateRockets(float dt)
        {
            for (int i = 0; i < _rockets.Length; i++)
            {
                Rocket r = _rockets[i];
                if (!r.Active)
                {
                    continue;
                }

                r.Age += dt;
                float t = Mathf.Clamp01(r.Age / r.Duration);
                float eased = 1f - (1f - t) * (1f - t); // fast off the pad, slowing into the burst
                Vector2 position = Bezier(r.Start, r.Control, r.End, eased);
                Vector2 tangent = Bezier(r.Start, r.Control, r.End, Mathf.Min(1f, eased + 0.02f)) - position;
                float angle = Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg;

                r.Head.Rect.anchoredPosition = position;
                r.Head.Rect.sizeDelta = new Vector2(46f, 46f);
                r.Head.Renderer.SetAlpha(1f);

                float trailLength = Mathf.Lerp(90f, 40f, t);
                Vector2 back = tangent.sqrMagnitude > 0.0001f ? tangent.normalized : Vector2.up;
                r.Trail.Rect.anchoredPosition = position - back * (trailLength * 0.5f);
                r.Trail.Rect.sizeDelta = new Vector2(trailLength, 20f);
                r.Trail.Rect.localEulerAngles = new Vector3(0f, 0f, angle);
                r.Trail.Renderer.SetAlpha(0.85f);

                if (t >= 1f)
                {
                    r.Active = false;
                    Hide(r.Head);
                    Hide(r.Trail);
                    Burst(r.End, r.Side, r.Big, r.Color);
                }
            }
        }

        /// <summary>One explosion: a short centre flash, one or two expanding rings, radial streak sparks thrown
        /// outward (away from the panel) and a few slower twinkling dots that linger.</summary>
        private void Burst(Vector2 centre, int side, bool big, Color launchColor)
        {
            Color primary = launchColor;
            Color secondary = Pick(Random.Range(2, _palette.Length)); // cyan / pink / purple against the gold

            SpawnFlash(centre, big ? 380f : 250f, 0.34f, Color.Lerp(_softWhite, primary, 0.25f), 0f, 0);
            SpawnFlash(centre, big ? 470f : 310f, 0.62f, primary, 0f, 1);
            if (big && _resolved != Quality.Low)
            {
                SpawnFlash(centre, 330f, 0.6f, secondary, -0.08f, 1);
            }

            int count = big
                ? (_resolved == Quality.Low ? 12 : _resolved == Quality.High ? 24 : 18)
                : (_resolved == Quality.Low ? 9 : _resolved == Quality.High ? 16 : 12);
            // Outward-and-up cone: everything except the wedge pointing down into the panel.
            float baseAngle = side < 0 ? 150f : 30f; // outward and a little up
            for (int i = 0; i < count; i++)
            {
                Particle p = Acquire(_sparks, _sparks.Length);
                if (p == null)
                {
                    return;
                }

                float angle = (baseAngle + Mathf.Lerp(-110f, 110f, (i + Random.value) / count)) * Mathf.Deg2Rad;
                bool twinkle = i % 3 == 2;
                float speed = (big ? Random.Range(470f, 780f) : Random.Range(330f, 540f)) * (twinkle ? 0.5f : 1f);
                p.Kind = twinkle ? 1 : 0;
                p.Position = centre;
                p.Velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;
                p.Life = twinkle ? Random.Range(1.3f, 1.8f) : (big ? Random.Range(1.0f, 1.5f) : Random.Range(0.8f, 1.2f));
                p.Size = twinkle ? Random.Range(24f, 36f) : Random.Range(15f, 21f);
                p.Phase = Random.Range(0f, 6.28f);
                p.Image.sprite = twinkle ? _dotSprite : _streakSprite;
                Color tint = Random.value < 0.6f ? primary : (Random.value < 0.5f ? secondary : _softWhite);
                p.Image.color = Color.Lerp(tint, Color.white, twinkle ? 0.1f : 0.22f); // a hot core reads brighter on the dim overlay
                Show(p);
            }
        }

        private void SpawnFlash(Vector2 centre, float size, float life, Color colour, float startAge, int kind)
        {
            Particle p = Acquire(_flashes, _flashes.Length);
            if (p == null)
            {
                return;
            }

            p.Kind = kind;
            p.Position = centre;
            p.Size = size;
            p.Life = life;
            p.Age = startAge;
            p.Image.sprite = kind == 0 ? _glowSprite : _ringSprite;
            p.Image.color = colour;
            p.Rect.anchoredPosition = centre;
            p.Rect.sizeDelta = Vector2.zero;
            Show(p, keepAge: true);
        }

        private void UpdateSparks(float dt)
        {
            float drag = Mathf.Exp(-2.4f * dt);
            for (int i = 0; i < _sparks.Length; i++)
            {
                Particle p = _sparks[i];
                if (!p.Active)
                {
                    continue;
                }

                p.Age += dt;
                float u = p.Age / p.Life;
                if (u >= 1f)
                {
                    Hide(p);
                    continue;
                }

                p.Velocity *= drag;
                p.Velocity.y -= (p.Kind == 1 ? 40f : 90f) * dt; // a little gravity: the sparks droop as they slow
                p.Position += p.Velocity * dt;
                p.Rect.anchoredPosition = p.Position;
                float fade = 1f - u * u * u; // stays bright, then goes quickly
                if (p.Kind == 0)
                {
                    float speed = p.Velocity.magnitude;
                    p.Rect.sizeDelta = new Vector2(p.Size * 2.2f + speed * 0.12f, p.Size * (1f - 0.55f * u));
                    p.Rect.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(p.Velocity.y, p.Velocity.x) * Mathf.Rad2Deg);
                    p.Renderer.SetAlpha(fade);
                }
                else if (p.Kind == 2)
                {
                    float size = p.Size * Mathf.Min(1f, u * 6f) * (1f - 0.4f * u);
                    p.Rect.sizeDelta = new Vector2(size, size);
                    p.Rect.Rotate(0f, 0f, p.Spin * 0.4f * dt);
                    p.Renderer.SetAlpha(fade);
                }
                else if (p.Kind == 3)
                {
                    p.Velocity.y -= 170f * dt;
                    p.Rect.sizeDelta = new Vector2(p.Size, p.Size * 1.5f * Mathf.Max(0.15f, Mathf.Abs(Mathf.Cos(p.Age * 9f + p.Phase)))); // flutter
                    p.Rect.Rotate(0f, 0f, p.Spin * dt);
                    p.Renderer.SetAlpha(fade * Mathf.Clamp01((p.Position.y - _confettiFloor) / 40f));
                }
                else
                {
                    float size = p.Size * (1f - 0.5f * u);
                    p.Rect.sizeDelta = new Vector2(size, size);
                    p.Renderer.SetAlpha(fade * (0.55f + 0.45f * Mathf.Sin(p.Age * 32f + p.Phase)));
                }
            }
        }

        private void UpdateFlashes(float dt)
        {
            for (int i = 0; i < _flashes.Length; i++)
            {
                Particle p = _flashes[i];
                if (!p.Active)
                {
                    continue;
                }

                p.Age += dt;
                if (p.Age < 0f)
                {
                    p.Renderer.SetAlpha(0f);
                    continue;
                }

                float u = p.Age / p.Life;
                if (u >= 1f)
                {
                    Hide(p);
                    continue;
                }

                float grow = 1f - (1f - u) * (1f - u);
                float size = p.Kind == 0 ? p.Size * Mathf.Lerp(0.35f, 1.15f, grow) : p.Size * Mathf.Lerp(0.15f, 1f, grow);
                p.Rect.sizeDelta = new Vector2(size, size);
                p.Renderer.SetAlpha(p.Kind == 0 ? (1f - u) * (1f - u) : 0.9f * (1f - u));
            }
        }

        // ------------------------------------------------------------------ Next

        private void UpdateNextGlow()
        {
            if (_nextGlow == null)
            {
                return;
            }

            if (!_nextReady)
            {
                _nextGlow.canvasRenderer.SetAlpha(0f);
                return;
            }

            float k = Smooth01((_time - _nextReadyTime) / 0.4f);
            float wave = 0.5f + 0.5f * Mathf.Sin((_time - _nextReadyTime) * Mathf.PI * 2f / 1.6f);
            _nextGlow.canvasRenderer.SetAlpha(k * (0.55f + 0.45f * wave));
            _nextGlow.rectTransform.localScale = Vector3.one * (1f + 0.05f * wave);
        }

        // ------------------------------------------------------------------ pools

        // Atlas cells (pixels, origin bottom-left) - must match VictoryPanelBuilder's atlas layout.
        public static readonly RectInt GlowCell = new RectInt(0, 128, 128, 128);
        public static readonly RectInt RingCell = new RectInt(128, 128, 128, 128);
        public static readonly RectInt StarCell = new RectInt(0, 64, 64, 64);
        public static readonly RectInt DotCell = new RectInt(64, 64, 64, 64);
        public static readonly RectInt StreakCell = new RectInt(128, 64, 128, 64);
        private static readonly RectInt ConfettiCell = new RectInt(60, 188, 8, 8); // the solid core of the glow: a flat paper chip

        private Sprite _glowSprite;
        private Sprite _ringSprite;
        private Sprite _starSprite;
        private Sprite _dotSprite;
        private Sprite _streakSprite;
        private Sprite _confettiSprite;
        private float _confettiFloor;

        private Sprite Cut(RectInt cell)
        {
            return _atlas != null
                ? Sprite.Create(_atlas, new Rect(cell.x, cell.y, cell.width, cell.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect)
                : null;
        }

        /// <summary>Once per panel instance: the five sprites and every pooled image.</summary>
        private void EnsurePools()
        {
            if (_sparks != null)
            {
                return;
            }

            _glowSprite = Cut(GlowCell);
            _ringSprite = Cut(RingCell);
            _starSprite = Cut(StarCell);
            _dotSprite = Cut(DotCell);
            _streakSprite = Cut(StreakCell);
            _confettiSprite = Cut(ConfettiCell);
            if (_nextGlow != null && _nextGlow.sprite == null)
            {
                _nextGlow.sprite = _glowSprite;
            }

            _sparks = MakePool("Spark", _fireworksLayer, MaxSparks, _streakSprite);
            _flashes = MakePool("Flash", _fireworksLayer, MaxFlashes, _glowSprite);
            _sparkles = MakePool("Sparkle", _sparkleArea, MaxSparkles, _starSprite);
            _rockets = new Rocket[MaxRockets];
            Particle[] heads = MakePool("RocketHead", _fireworksLayer, MaxRockets, _glowSprite);
            Particle[] trails = MakePool("RocketTrail", _fireworksLayer, MaxRockets, _streakSprite);
            for (int i = 0; i < MaxRockets; i++)
            {
                _rockets[i] = new Rocket { Head = heads[i], Trail = trails[i] };
            }
        }

        private static Particle[] MakePool(string name, RectTransform parent, int count, Sprite sprite)
        {
            var pool = new Particle[count];
            for (int i = 0; i < count; i++)
            {
                var particle = new Particle();
                pool[i] = particle;
                if (parent == null)
                {
                    continue;
                }

                var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                go.layer = parent.gameObject.layer;
                var rect = (RectTransform)go.transform;
                rect.SetParent(parent, false);
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                var image = go.GetComponent<Image>();
                image.sprite = sprite;
                image.raycastTarget = false;
                image.maskable = false;
                image.enabled = false;
                particle.Rect = rect;
                particle.Image = image;
                particle.Renderer = go.GetComponent<CanvasRenderer>();
            }

            return pool;
        }

        private static Particle Acquire(Particle[] pool, int limit)
        {
            if (pool == null)
            {
                return null;
            }

            int count = Mathf.Min(limit, pool.Length);
            for (int i = 0; i < count; i++)
            {
                if (!pool[i].Active && pool[i].Image != null)
                {
                    return pool[i];
                }
            }

            return null; // at the cap: the effect simply skips a particle
        }

        private static void Show(Particle p, bool keepAge = false)
        {
            p.Active = true;
            if (!keepAge)
            {
                p.Age = 0f;
            }

            p.Rect.anchoredPosition = p.Position;
            p.Renderer.SetAlpha(0f);
            p.Image.enabled = true;
        }

        private static void Hide(Particle p)
        {
            p.Active = false;
            if (p.Image != null)
            {
                p.Image.enabled = false;
            }
        }

        private void Clear()
        {
            HideAll(_sparks);
            HideAll(_flashes);
            HideAll(_sparkles);
            if (_rockets != null)
            {
                for (int i = 0; i < _rockets.Length; i++)
                {
                    _rockets[i].Active = false;
                    Hide(_rockets[i].Head);
                    Hide(_rockets[i].Trail);
                }
            }

            if (_nextGlow != null)
            {
                _nextGlow.canvasRenderer.SetAlpha(0f);
            }

            _nextReady = false;
        }

        private static void HideAll(Particle[] pool)
        {
            if (pool == null)
            {
                return;
            }

            for (int i = 0; i < pool.Length; i++)
            {
                Hide(pool[i]);
            }
        }

        // ------------------------------------------------------------------ helpers

        private Quality ResolveQuality()
        {
            if (_quality != Quality.Auto)
            {
                return _quality;
            }

            int levels = QualitySettings.names.Length;
            int level = QualitySettings.GetQualityLevel();
            if (levels <= 1)
            {
                return Quality.Medium;
            }

            // Project levels: Very Low, Low | Medium, High | Very High, Ultra.
            float position = level / (float)(levels - 1);
            return position < 0.3f ? Quality.Low : position > 0.7f ? Quality.High : Quality.Medium;
        }

        private Color Pick(int index)
        {
            return _palette != null && _palette.Length > 0 ? _palette[Mathf.Clamp(index, 0, _palette.Length - 1)] : _softWhite;
        }

        private static Vector2 Bezier(Vector2 a, Vector2 b, Vector2 c, float t)
        {
            float u = 1f - t;
            return u * u * a + 2f * u * t * b + t * t * c;
        }

        private static float Smooth01(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.4f;
            const float c3 = c1 + 1f;
            float x = t - 1f;
            return 1f + c3 * x * x * x + c1 * x * x;
        }

#if UNITY_EDITOR
        public void EditorSetKeepClear(RectTransform keepClear) => _keepClear = keepClear;

        public void EditorSetup(VictoryRaysGraphic raysMain, VictoryRaysGraphic raysSoft, Image aura, RectTransform sparkleArea,
            RectTransform fireworksLayer, RectTransform panel, Image nextGlow, Texture2D atlas)
        {
            _atlas = atlas;
            _raysMain = raysMain;
            _raysSoft = raysSoft;
            _aura = aura;
            _sparkleArea = sparkleArea;
            _fireworksLayer = fireworksLayer;
            _panel = panel;
            _nextGlow = nextGlow;
        }
#endif
    }
}
