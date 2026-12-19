using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Social
{
    /// <summary>Character animation of a premium avatar portrait (AvatarAnimationProfile). The flat artwork is cut into an adaptive grid
    /// (denser around the eyes and moving parts) and each region gets its own motion:
    ///  - head: small tilt around the neck pivot + bob (rigid inside the head, the neck absorbs it - the head never stretches);
    ///  - body: breathing rise of the shoulders;
    ///  - eyes: a blink is a vertical squash of the eye ellipse only, the skin around it closes over it (the face is untouched);
    ///  - parts: antennae / stem / hat sway around their anchor and lag behind the head (secondary motion);
    ///  - lifts: eyebrow raise / jaw / beard regions moved by the signature move;
    ///  - glows: light overlays on eyes, LEDs, gems that pulse / flicker and follow the head;
    ///  - shines: a soft light band across a helmet / visor / glasses rect (RectMask2D with soft edges).
    /// The picture border never moves, so the rounded card outline and the frame stay aligned. Updates stop while the portrait is
    /// hidden, culled or scrolled out of its viewport, and in reduced motion. Allocates only in Play(), never per frame.</summary>
    [RequireComponent(typeof(Graphic))]
    public sealed class AvatarCharacterAnimator : BaseMeshEffect
    {
        public enum Quality
        {
            Full, // previews, profile card: everything incl. signature moves and shines
            Lite  // grid tiles: coarser grid, 30 fps, no signature / shines, only glows flagged Lite
        }

        private static readonly float[] EyeRowsFull = { -1.5f, -1.25f, -1f, -0.75f, -0.4f, 0f, 0.4f, 0.75f, 1f, 1.25f, 1.5f };
        private static readonly float[] EyeRowsLite = { -1.5f, -1f, -0.5f, 0f, 0.5f, 1f, 1.5f };
        private static readonly float[] EyeCols = { -1.2f, -0.8f, -0.4f, 0f, 0.4f, 0.8f, 1.2f };
        private const float LidOffset = 0.2f; // closed-lid line, fraction of the eye radius below the centre

        private AvatarAnimationProfile _p;
        private CosmeticFxLibrary _sprites;
        private CosmeticFxPlayer _gate;
        private Quality _quality;
        private bool _allowed = true, _active;

        // grid
        private readonly List<float> _xs = new List<float>(72), _ys = new List<float>(72);
        private readonly List<UIVertex> _verts = new List<UIVertex>(3000);
        private readonly List<int> _indices = new List<int>(16000);
        private readonly List<UIVertex> _quad = new List<UIVertex>(4);
        private Vector3 _bl;
        private Vector2 _size = Vector2.one;
        private bool _hasRect;

        // animation state
        private System.Random _rnd;
        private float _time, _phase, _frameAcc;
        private float _tilt, _lagTilt, _nod, _breath, _lift, _flare, _shineFlash = -1f;
        private float[] _eyeClose = new float[0];
        private float[] _partAngle = new float[0];
        private float _nextBlink, _blinkT = -1f;
        private bool _doubleBlink;
        private float _nextSig, _sigT = -1f;

        // overlays
        private readonly List<Image> _glows = new List<Image>();
        private readonly List<RectTransform> _shineMasks = new List<RectTransform>();
        private readonly List<Image> _shineBands = new List<Image>();
        private readonly List<RectMask2D> _shineClips = new List<RectMask2D>();

        // visibility
        private RectTransform _viewport;
        private float _visibilityCheck;
        private bool _visible = true;
        private readonly Vector3[] _mine = new Vector3[4], _view = new Vector3[4];

        public AvatarAnimationProfile Profile => _p;
        public bool IsAnimating => _active;
        public int VertexCount => _xs.Count * _ys.Count;
        public Quality CurrentQuality => _quality;

        /// <summary>Starts the profile (null = Stop). gate: effect player whose reduced-motion switch also freezes the character.</summary>
        public void Play(AvatarAnimationProfile profile, CosmeticFxLibrary sprites, Quality quality, bool allowed, CosmeticFxPlayer gate = null)
        {
            if (profile == null)
            {
                Stop();
                return;
            }

            bool same = _p == profile && _quality == quality;
            _p = profile;
            _sprites = sprites;
            _quality = quality;
            _gate = gate;
            _allowed = allowed;
            if (!same) Setup();
            Refresh(true);
        }

        public void SetAllowed(bool allowed)
        {
            _allowed = allowed;
            Refresh(false);
        }

        public void Stop()
        {
            _p = null;
            _active = false;
            HideOverlays();
            if (graphic != null) graphic.SetVerticesDirty();
        }

        private bool ShouldRun => _p != null && _allowed && (_gate == null || !_gate.ReducedMotion);

        private void Refresh(bool force)
        {
            bool run = ShouldRun;
            if (run == _active && !force) return;
            _active = run;
            if (!run) HideOverlays();
            else ShowOverlays();
            if (graphic != null) graphic.SetVerticesDirty();
        }

        // ------------------------------------------------------------------ setup (allocations allowed here only)

        private void Setup()
        {
            _rnd = new System.Random(GetInstanceID() ^ _p.Id.GetHashCode());
            _phase = (float)_rnd.NextDouble() * 10f;
            _time = 0f;
            _eyeClose = new float[_p.Eyes.Count];
            _partAngle = new float[_p.Parts.Count];
            _blinkT = _sigT = -1f;
            _shineFlash = -1f;
            _nextBlink = Range(0.8f, 2.2f);
            _nextSig = Range(2.5f, 4.5f); // the first signature comes soon so a player sees it while choosing
            BuildGrid();
            BuildOverlays();
            Transform t = transform.parent;
            ScrollRect scroll = t != null ? t.GetComponentInParent<ScrollRect>(true) : null;
            _viewport = scroll != null ? (scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform) : null;
            _visible = true;
        }

        private float Range(float a, float b) => a + (float)_rnd.NextDouble() * (b - a);

        private static void AddLine(List<float> list, float v)
        {
            if (v > 0f && v < 1f) list.Add(v);
        }

        private void BuildGrid()
        {
            _xs.Clear();
            _ys.Clear();
            bool full = _quality == Quality.Full;
            int n = full ? 24 : 12;
            for (int i = 0; i <= n; i++)
            {
                _xs.Add((float)i / n);
                _ys.Add((float)i / n);
            }

            float[] rows = full ? EyeRowsFull : EyeRowsLite;
            foreach (AvatarEye e in _p.Eyes)
            {
                foreach (float k in rows) AddLine(_ys, e.Center.y + e.Radius.y * k);
                foreach (float k in EyeCols) AddLine(_xs, e.Center.x + e.Radius.x * k);
            }

            int partLines = full ? 5 : 3;
            foreach (AvatarSwayPart part in _p.Parts)
            {
                float x0 = Mathf.Min(part.Anchor.x, part.Tip.x) - part.Width, x1 = Mathf.Max(part.Anchor.x, part.Tip.x) + part.Width;
                float y0 = Mathf.Min(part.Anchor.y, part.Tip.y) - part.Width, y1 = Mathf.Max(part.Anchor.y, part.Tip.y) + part.Width;
                for (int i = 0; i <= partLines; i++)
                {
                    AddLine(_xs, Mathf.Lerp(x0, x1, (float)i / partLines));
                    AddLine(_ys, Mathf.Lerp(y0, y1, (float)i / partLines));
                }
            }

            if (full)
            {
                foreach (AvatarLift l in _p.Lifts)
                {
                    for (int i = -2; i <= 2; i++)
                    {
                        AddLine(_xs, l.Center.x + l.Radius.x * i * 0.5f);
                        AddLine(_ys, l.Center.y + l.Radius.y * i * 0.5f);
                    }
                }
            }

            Dedupe(_xs);
            Dedupe(_ys);
            _indices.Clear();
            int cols = _xs.Count;
            for (int r = 0; r < _ys.Count - 1; r++)
            {
                for (int c = 0; c < cols - 1; c++)
                {
                    int i0 = r * cols + c, i1 = i0 + cols;
                    _indices.Add(i0); _indices.Add(i1); _indices.Add(i1 + 1);
                    _indices.Add(i1 + 1); _indices.Add(i0 + 1); _indices.Add(i0);
                }
            }
        }

        private static void Dedupe(List<float> list)
        {
            list.Sort();
            int w = 0;
            for (int i = 0; i < list.Count; i++)
            {
                if (w > 0 && list[i] - list[w - 1] < 0.004f)
                {
                    if (list[i] >= 1f) list[w - 1] = 1f; // keep the exact border
                    continue;
                }

                list[w++] = list[i];
            }

            list.RemoveRange(w, list.Count - w);
        }

        private void BuildOverlays()
        {
            HideOverlays();
            int glowCount = 0;
            foreach (AvatarGlow g in _p.Glows)
            {
                if (_quality == Quality.Lite && !g.Lite) continue;
                Image img = TakeGlow(glowCount++);
                img.sprite = _sprites != null ? _sprites.Sprite(g.Sprite) : null;
            }

            for (int i = glowCount; i < _glows.Count; i++) _glows[i].gameObject.SetActive(false);
            if (_quality == Quality.Full)
            {
                for (int i = 0; i < _p.Shines.Count; i++) TakeShine(i);
            }
        }

        private Image TakeGlow(int i)
        {
            while (_glows.Count <= i)
            {
                var go = new GameObject("CharGlow", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(transform, false);
                var img = go.GetComponent<Image>();
                img.raycastTarget = false;
                var rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                _glows.Add(img);
            }

            _glows[i].gameObject.SetActive(true);
            return _glows[i];
        }

        private void TakeShine(int i)
        {
            while (_shineMasks.Count <= i)
            {
                var mask = new GameObject("CharShine", typeof(RectTransform), typeof(RectMask2D));
                mask.transform.SetParent(transform, false);
                var mrt = (RectTransform)mask.transform;
                mrt.anchorMin = mrt.anchorMax = new Vector2(0.5f, 0.5f);
                var band = new GameObject("Band", typeof(RectTransform), typeof(Image));
                band.transform.SetParent(mask.transform, false);
                var img = band.GetComponent<Image>();
                img.raycastTarget = false;
                _shineMasks.Add(mrt);
                _shineBands.Add(img);
                _shineClips.Add(mask.GetComponent<RectMask2D>());
            }

            _shineMasks[i].gameObject.SetActive(true);
            _shineBands[i].sprite = _sprites != null ? _sprites.Sprite(CosmeticFxSprite.Band) : null;
        }

        private void HideOverlays()
        {
            foreach (Image g in _glows) if (g != null) g.gameObject.SetActive(false);
            foreach (RectTransform m in _shineMasks) if (m != null) m.gameObject.SetActive(false);
        }

        private void ShowOverlays()
        {
            if (_p == null) return;
            BuildOverlays();
        }

        // ------------------------------------------------------------------ per frame

        private void Update()
        {
            if (_p == null || _frozen) return;
            if (ShouldRun != _active) Refresh(false);
            if (!_active || graphic == null || !graphic.isActiveAndEnabled || graphic.canvasRenderer.cull) return;

            float dt = Time.unscaledDeltaTime;
            _visibilityCheck -= dt;
            if (_visibilityCheck <= 0f)
            {
                _visibilityCheck = 0.25f;
                _visible = InViewport();
            }

            if (!_visible) return;
            if (_quality == Quality.Lite)
            {
                _frameAcc += dt;
                if (_frameAcc < 1f / 30f) return;
                dt = _frameAcc;
            }

            _frameAcc = 0f;
            Advance(Mathf.Min(dt, 0.1f));
            UpdateOverlays();
            graphic.SetVerticesDirty();
        }

        private bool InViewport()
        {
            if (_viewport == null) return true;
            graphic.rectTransform.GetWorldCorners(_mine);
            _viewport.GetWorldCorners(_view);
            return _mine[2].x > _view[0].x && _mine[0].x < _view[2].x && _mine[2].y > _view[0].y && _mine[0].y < _view[2].y;
        }

        private static float Smooth01(float x) => x <= 0f ? 0f : x >= 1f ? 1f : x * x * (3f - 2f * x);

        private static float Wave(float t, float period, float phase = 0f) => Mathf.Sin((t / Mathf.Max(0.05f, period) + phase) * 2f * Mathf.PI);

        /// <summary>0 open .. 1 closed: fast close, a short hold, slower open (0.24 s).</summary>
        private static float BlinkCurve(float t)
        {
            if (t < 0.07f) return Smooth01(t / 0.07f);
            if (t < 0.1f) return 1f;
            return 1f - Smooth01((t - 0.1f) / 0.14f);
        }

        private void Advance(float dt)
        {
            _time += dt;
            float t = _time + _phase;
            AvatarAnimationProfile p = _p;
            _tilt = p.TiltDegrees * (0.75f * Wave(t, p.TiltPeriod) + 0.25f * Wave(t, p.TiltPeriod * 2.3f, 0.3f));
            _nod = p.NodAmount * Wave(t, p.NodPeriod, 0.15f);
            float b = Wave(t, p.BreathPeriod);
            _breath = p.BreathAmount * (0.5f + 0.5f * (b * 0.5f + 0.5f * b * Mathf.Abs(b)));
            _lift = 0f;
            _flare = 0f;

            // blink (every eye together; the wink signature overrides one eye below)
            float close = 0f;
            if (p.Eyes.Count > 0)
            {
                if (_blinkT < 0f && _time >= _nextBlink) _blinkT = 0f;
                if (_blinkT >= 0f)
                {
                    _blinkT += dt;
                    close = BlinkCurve(_blinkT);
                    if (_blinkT >= 0.24f)
                    {
                        _blinkT = -1f;
                        close = 0f;
                        if (_doubleBlink)
                        {
                            _doubleBlink = false;
                            _nextBlink = _time + 0.12f;
                        }
                        else
                        {
                            _nextBlink = _time + Range(p.BlinkInterval.x, p.BlinkInterval.y);
                            _doubleBlink = _rnd.NextDouble() < p.DoubleBlinkChance;
                        }
                    }
                }
            }

            for (int i = 0; i < _eyeClose.Length; i++) _eyeClose[i] = close;

            // signature move
            float partBoing = 0f;
            if (_quality == Quality.Full && p.Signature != AvatarSignature.None)
            {
                if (_sigT < 0f && _time >= _nextSig)
                {
                    _sigT = 0f;
                    if ((p.Signature & AvatarSignature.ShineFlash) != 0) _shineFlash = 0f;
                }

                if (_sigT >= 0f)
                {
                    _sigT += dt;
                    float D = Mathf.Max(0.3f, p.SignatureDuration);
                    float u = Mathf.Clamp01(_sigT / D);
                    float env = Mathf.Sin(u * Mathf.PI);
                    float hold = Mathf.Min(1f, env * 1.8f);
                    AvatarSignature s = p.Signature;
                    if ((s & AvatarSignature.HeadShake) != 0) _tilt += Mathf.Sin(u * 2f * Mathf.PI * 3f) * env * Mathf.Max(3f, p.TiltDegrees * 1.8f);
                    if ((s & AvatarSignature.BeatNod) != 0) _nod -= Mathf.Abs(Mathf.Sin(u * Mathf.PI * 4f)) * 0.012f * hold;
                    if ((s & AvatarSignature.ProudRise) != 0)
                    {
                        _nod += 0.012f * hold;
                        _tilt *= 1f - 0.6f * hold;
                    }

                    if ((s & AvatarSignature.Lift) != 0) _lift = hold;
                    if ((s & AvatarSignature.GlowFlare) != 0) _flare = env;
                    if ((s & AvatarSignature.PartBoing) != 0) partBoing = Mathf.Sin(u * 2f * Mathf.PI * 4f) * (1f - u);
                    if ((s & AvatarSignature.Wink) != 0 && p.WinkEye >= 0 && p.WinkEye < _eyeClose.Length)
                    {
                        float w = u < 0.2f ? Smooth01(u / 0.2f) : u < 0.55f ? 1f : 1f - Smooth01((u - 0.55f) / 0.3f);
                        _eyeClose[p.WinkEye] = Mathf.Max(_eyeClose[p.WinkEye], w);
                    }

                    if (_sigT >= D)
                    {
                        _sigT = -1f;
                        _nextSig = _time + Range(p.SignatureInterval.x, p.SignatureInterval.y);
                    }
                }
            }

            // parts lag behind the head (secondary motion) on top of their own sway
            _lagTilt = Mathf.Lerp(_lagTilt, _tilt, Mathf.Clamp01(dt * 3.5f));
            for (int i = 0; i < _partAngle.Length; i++)
            {
                AvatarSwayPart part = p.Parts[i];
                _partAngle[i] = part.Degrees * Wave(t, part.Period, part.Phase) + (_lagTilt - _tilt) * 1.4f + partBoing * part.Degrees * 3f;
            }

            if (_shineFlash >= 0f)
            {
                _shineFlash += dt / 0.7f;
                if (_shineFlash > 1f) _shineFlash = -1f;
            }
        }

        /// <summary>Animated position (normalised image space) of the rest point (u, v).</summary>
        public Vector2 Displace(float u, float v)
        {
            AvatarAnimationProfile p = _p;
            float x = u, y = v;
            float aspect = _size.y > 0f ? _size.x / _size.y : 1f;

            // blink: only the strongest eye acts on a point (no double squash on the bridge between two eyes); the lids meet a little
            // below the eye centre, so the upper lid travels further (like a real blink)
            float bestW = 0f, lidY = 0f;
            for (int i = 0; i < p.Eyes.Count; i++)
            {
                float c = _eyeClose[i];
                if (c <= 0.001f) continue;
                AvatarEye e = p.Eyes[i];
                float dx = (u - e.Center.x) / e.Radius.x, dy = (v - e.Center.y) / e.Radius.y;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d >= 1.5f) continue;
                float w = (d <= 1f ? 1f : 1f - Smooth01((d - 1f) / 0.5f)) * c;
                if (w <= bestW) continue;
                bestW = w;
                lidY = e.Center.y - e.Radius.y * LidOffset;
            }

            if (bestW > 0f) y = lidY + (y - lidY) * (1f - bestW);

            if (_lift > 0f)
            {
                foreach (AvatarLift l in p.Lifts)
                {
                    float dx = (u - l.Center.x) / l.Radius.x, dy = (v - l.Center.y) / l.Radius.y;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d >= 1.6f) continue;
                    float w = 1f - Smooth01((d - 0.6f) / 1f);
                    x += l.Offset.x * _lift * w;
                    y += l.Offset.y * _lift * w;
                }
            }

            for (int i = 0; i < p.Parts.Count; i++)
            {
                AvatarSwayPart part = p.Parts[i];
                Vector2 axis = part.Tip - part.Anchor;
                float len = axis.magnitude;
                if (len < 0.0001f) continue;
                Vector2 dir = axis / len;
                float rx = u - part.Anchor.x, ry = v - part.Anchor.y;
                float along = (rx * dir.x + ry * dir.y) / len;
                float perp = Mathf.Abs(rx * dir.y - ry * dir.x);
                float w = Smooth01(along * 1.25f) * (1f - Smooth01((along - 1.15f) / 0.35f)) * (1f - Smooth01((perp - part.Width * 0.5f) / (part.Width * 0.6f)));
                if (w <= 0f) continue;
                Rotate(ref x, ref y, part.Anchor, _partAngle[i] * w * Mathf.Deg2Rad, aspect);
            }

            {
                float dx = (u - p.HeadCenter.x) / p.HeadRadius.x, dy = (v - p.HeadCenter.y) / p.HeadRadius.y;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float w = (1f - Smooth01((d - 0.9f) / 0.55f)) * Smooth01((v - (p.NeckPivot.y - 0.05f)) / 0.1f);
                if (w > 0f)
                {
                    Rotate(ref x, ref y, p.NeckPivot, _tilt * w * Mathf.Deg2Rad, aspect);
                    y += _nod * w;
                }
            }

            y += _breath * Smooth01(v / 0.2f);
            float m = Smooth01(Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v)) / 0.06f);
            return new Vector2(u + (x - u) * m, v + (y - v) * m);
        }

        private static void Rotate(ref float x, ref float y, Vector2 pivot, float angle, float aspect)
        {
            if (Mathf.Abs(angle) < 0.00001f) return;
            float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
            float dx = (x - pivot.x) * aspect, dy = y - pivot.y;
            x = pivot.x + (dx * cos - dy * sin) / aspect;
            y = pivot.y + dx * sin + dy * cos;
        }

        private Vector3 Local(Vector2 n) => new Vector3(_bl.x + n.x * _size.x, _bl.y + n.y * _size.y, 0f);

        private void UpdateOverlays()
        {
            if (!_hasRect) return;
            AvatarAnimationProfile p = _p;
            float t = _time + _phase;
            int gi = 0;
            for (int i = 0; i < p.Glows.Count; i++)
            {
                AvatarGlow g = p.Glows[i];
                if (_quality == Quality.Lite && !g.Lite) continue;
                if (gi >= _glows.Count) break;
                Image img = _glows[gi++];
                float s = g.Flicker ? Mathf.PerlinNoise(t * 7f, i * 3.1f) * 2f - 1f : Wave(t, g.Period, i * 0.37f);
                float flare = g.Flare ? _flare : 0f;
                Color c = g.Rainbow ? Color.HSVToRGB(Mathf.Repeat(t / Mathf.Max(0.1f, g.Period), 1f), 0.75f, 1f) : Color.Lerp(g.ColorA, g.ColorB, s * 0.5f + 0.5f);
                float shut = g.Eye >= 0 && g.Eye < _eyeClose.Length ? _eyeClose[g.Eye] : 0f; // an eye glow goes out while the lid is closed
                c.a = Mathf.Clamp01(g.ColorA.a * (1f - g.Pulse * 0.5f + g.Pulse * 0.5f * s) * (1f + flare * 0.9f)) * (1f - shut);
                img.color = c;
                float side = g.Size * _size.x * (1f + g.Pulse * 0.25f * s + flare * 0.6f);
                img.rectTransform.sizeDelta = new Vector2(side, side);
                img.rectTransform.localPosition = Local(Displace(g.Center.x, g.Center.y));
            }

            if (_quality != Quality.Full) return;
            for (int i = 0; i < p.Shines.Count && i < _shineMasks.Count; i++)
            {
                AvatarShine sh = p.Shines[i];
                RectTransform mask = _shineMasks[i];
                Vector2 c = (sh.Min + sh.Max) * 0.5f;
                Vector2 sz = new Vector2((sh.Max.x - sh.Min.x) * _size.x, (sh.Max.y - sh.Min.y) * _size.y);
                mask.localPosition = Local(Displace(c.x, c.y));
                mask.sizeDelta = sz;
                RectMask2D rm = _shineClips[i];
                int soft = Mathf.RoundToInt(Mathf.Min(sz.x, sz.y) * 0.18f);
                if (rm != null && rm.softness.x != soft) rm.softness = new Vector2Int(soft, soft);

                float u = _shineFlash >= 0f ? _shineFlash : Mathf.Repeat(t / Mathf.Max(0.5f, sh.Period) + i * 0.31f, 1f) / 0.4f;
                Image band = _shineBands[i];
                float bw = sh.Width * _size.x;
                float alpha = u <= 1f ? Mathf.Sin(u * Mathf.PI) : 0f;
                band.rectTransform.sizeDelta = new Vector2(bw, Mathf.Sqrt(sz.x * sz.x + sz.y * sz.y) * 1.2f);
                band.rectTransform.localPosition = new Vector3(Mathf.Lerp(-0.5f * sz.x - bw, 0.5f * sz.x + bw, Mathf.Clamp01(u)), 0f, 0f);
                band.rectTransform.localEulerAngles = new Vector3(0f, 0f, sh.Angle);
                band.color = new Color(sh.Color.r, sh.Color.g, sh.Color.b, sh.Color.a * alpha * (_shineFlash >= 0f ? 1.4f : 1f));
            }
        }

        // ------------------------------------------------------------------ mesh

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || _p == null || vh.currentVertCount != 4) return;
            _quad.Clear();
            for (int i = 0; i < 4; i++)
            {
                UIVertex q = default;
                vh.PopulateUIVertex(ref q, i);
                _quad.Add(q);
            }

            // Image simple quad: bottom-left, top-left, top-right, bottom-right
            Vector3 bl = _quad[0].position, tr = _quad[2].position;
            if (tr.x - bl.x <= 0f || tr.y - bl.y <= 0f) return;
            _bl = bl;
            _size = new Vector2(tr.x - bl.x, tr.y - bl.y);
            _hasRect = true;
            if (!_active) return; // rest pose: the plain quad

            Vector4 uvMin = _quad[0].uv0, uvMax = _quad[2].uv0;
            UIVertex template = _quad[0];
            _verts.Clear();
            for (int r = 0; r < _ys.Count; r++)
            {
                float fy = _ys[r];
                for (int c = 0; c < _xs.Count; c++)
                {
                    float fx = _xs[c];
                    Vector2 d = Displace(fx, fy);
                    UIVertex v = template;
                    v.position = new Vector3(bl.x + d.x * _size.x, bl.y + d.y * _size.y, bl.z);
                    v.uv0 = new Vector4(Mathf.Lerp(uvMin.x, uvMax.x, fx), Mathf.Lerp(uvMin.y, uvMax.y, fy), 0f, 0f);
                    _verts.Add(v);
                }
            }

            vh.Clear();
            vh.AddUIVertexStream(_verts, _indices);
        }

        // ------------------------------------------------------------------ QA hooks (capture tools / tests)

        private bool _frozen;

        /// <summary>QA: blink now (next frame).</summary>
        public void TriggerBlink() => _nextBlink = _time;

        /// <summary>QA: start the signature move now (Full quality only).</summary>
        public void TriggerSignature() => _nextSig = _time;

        /// <summary>QA pose sheets (Editor): a deterministic pose. time = idle clock (s), blinkClosed = eyes shut, signatureU = 0..1 progress
        /// of the signature move (negative = none). Call QaOverlays() after the canvas rebuilt the mesh.</summary>
        public void QaPose(float time, bool blinkClosed, float signatureU)
        {
            if (_p == null) return;
            _active = true;
            _phase = 0f;
            _time = time;
            _lagTilt = 0f;
            _blinkT = blinkClosed ? 0.085f : -1f;
            _nextBlink = blinkClosed ? 0f : float.MaxValue;
            _doubleBlink = false;
            _sigT = signatureU >= 0f ? signatureU * Mathf.Max(0.3f, _p.SignatureDuration) : -1f;
            _nextSig = float.MaxValue;
            _shineFlash = -1f;
            Advance(0f);
            if (signatureU >= 0f && (_p.Signature & AvatarSignature.ShineFlash) != 0) _shineFlash = Mathf.Clamp01(signatureU * 1.4f);
            if (_hasRect) UpdateOverlays();
            if (graphic != null) graphic.SetVerticesDirty();
        }

        /// <summary>QA: hold the current pose (Play-mode stills); false resumes the live animation.</summary>
        public void QaHold(bool hold) => _frozen = hold;

        public void QaOverlays() => UpdateOverlays();

        /// <summary>Capture tools render an Instantiate()d copy of a canvas: runtime state is not serialized, so the copy would show the
        /// rest pose. This copies the live pose of every animator under source onto the matching one under copy (same hierarchy) and
        /// freezes the copy (its cloned overlay children already hold the live glow / shine transforms).</summary>
        public static void CopyPoses(GameObject source, GameObject copy)
        {
            if (source == null || copy == null) return;
            AvatarCharacterAnimator[] a = source.GetComponentsInChildren<AvatarCharacterAnimator>(true);
            AvatarCharacterAnimator[] b = copy.GetComponentsInChildren<AvatarCharacterAnimator>(true);
            for (int i = 0; i < a.Length && i < b.Length; i++) b[i].CopyPoseFrom(a[i]);
        }

        private void CopyPoseFrom(AvatarCharacterAnimator o)
        {
            _frozen = true;
            _p = o._p;
            _sprites = o._sprites;
            _quality = o._quality;
            _active = o._active;
            _xs.Clear(); _xs.AddRange(o._xs);
            _ys.Clear(); _ys.AddRange(o._ys);
            _indices.Clear(); _indices.AddRange(o._indices);
            _eyeClose = (float[])o._eyeClose.Clone();
            _partAngle = (float[])o._partAngle.Clone();
            _tilt = o._tilt; _nod = o._nod; _breath = o._breath; _lift = o._lift; _flare = o._flare;
            if (graphic != null) graphic.SetVerticesDirty();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            _frameAcc = 0f;
        }
    }
}
