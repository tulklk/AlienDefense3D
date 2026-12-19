using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Social
{
    /// <summary>Plays the animation profiles of an avatar and a frame on a CosmeticAvatarView: pooled UI images in four layers (behind the
    /// portrait, inside the portrait mask, inside the frame mask, in front). The source artwork is never modified - every effect is an
    /// overlay. Tiers: Full (previews, profile), Light (main menu / cards: only layers flagged Light, max 4 particles) and Static.
    /// Stops on disable, on profile change and when reduced motion is on. No allocations per frame after Play.</summary>
    public sealed class CosmeticFxPlayer : MonoBehaviour
    {
        public enum Tier
        {
            Static,
            Light,
            Full
        }

        [SerializeField] private CosmeticFxLibrary _library;
        [SerializeField] private RectTransform _root;
        [SerializeField] private Image _portrait;
        [SerializeField] private Image _frame;
        [SerializeField] private Tier _tier = Tier.Full;

        private sealed class Run
        {
            public CosmeticFxLayer Layer;
            public RectTransform Container;
            public readonly List<Image> Items = new List<Image>();
            public float Alpha = 1f;
            public bool PortraitSpace;
        }

        private readonly List<Run> _runs = new List<Run>();
        private readonly Dictionary<RectTransform, List<Image>> _pool = new Dictionary<RectTransform, List<Image>>();
        private readonly Dictionary<RectTransform, int> _used = new Dictionary<RectTransform, int>();
        private RectTransform _back, _front, _portraitFx, _frameFx;
        private CosmeticFxProfile _avatarProfile, _frameProfile;
        private Vector2 _portraitPos;
        private Vector3 _portraitScale = Vector3.one;
        private bool _breathing;
        private bool _reducedMotion;

        public CosmeticFxLibrary Library => _library;
        public bool IsPlaying => _runs.Count > 0;
        public bool ReducedMotion => _reducedMotion;
        public Tier CurrentTier => _tier;

        public void Configure(CosmeticFxLibrary library, RectTransform root, Image portrait, Image frame, Tier tier)
        {
            _library = library;
            _root = root;
            _portrait = portrait;
            _frame = frame;
            _tier = tier;
        }

        public void SetTier(Tier tier)
        {
            if (_tier == tier) return;
            _tier = tier;
            Rebuild();
        }

        public void SetReducedMotion(bool reduced)
        {
            if (_reducedMotion == reduced) return;
            _reducedMotion = reduced;
            Rebuild();
        }

        /// <summary>Plays the profiles of the given cosmetic ids (null / unknown = static). Old effects stop first.</summary>
        public void Play(string avatarId, string frameId)
        {
            _avatarProfile = _library != null ? _library.Find(avatarId) : null;
            _frameProfile = _library != null ? _library.Find(frameId) : null;
            Rebuild();
        }

        public void PlayProfile(CosmeticFxProfile profile)
        {
            _avatarProfile = profile;
            _frameProfile = null;
            Rebuild();
        }

        public void Stop()
        {
            _runs.Clear();
            foreach (KeyValuePair<RectTransform, List<Image>> kv in _pool)
            {
                foreach (Image img in kv.Value) if (img != null) img.gameObject.SetActive(false);
            }

            _used.Clear();
            if (_breathing && _portrait != null)
            {
                _portrait.rectTransform.anchoredPosition = _portraitPos;
                _portrait.rectTransform.localScale = _portraitScale;
            }

            _breathing = false;
        }

        private void OnDisable() => Stop();

        private void OnEnable()
        {
            if (_avatarProfile != null || _frameProfile != null) Rebuild();
        }

        private void Rebuild()
        {
            Stop();
            if (_tier == Tier.Static || _reducedMotion || _library == null || _root == null || !isActiveAndEnabled) return;
            bool both = _avatarProfile != null && _frameProfile != null;
            Add(_avatarProfile, both);
            Add(_frameProfile, both);
        }

        private void Add(CosmeticFxProfile profile, bool both)
        {
            if (profile == null) return;
            // Avatar Animation V2: avatars with a character profile move INSIDE the portrait (AvatarCharacterAnimator) and get shines
            // on their own reflective parts, so the V1 whole-portrait breathe and the full-portrait light sweep across the face are off.
            bool character = _library.Characters != null && profile.Id != null && _library.Characters.Find(profile.Id) != null;
            foreach (CosmeticFxLayer layer in profile.Layers)
            {
                if (layer == null || (_tier == Tier.Light && !layer.Light)) continue;
                if (character && layer.Kind == CosmeticFxKind.Sweep && layer.Target == CosmeticFxTarget.Portrait) continue;
                if (layer.Kind == CosmeticFxKind.Breathe)
                {
                    if (!character && _portrait != null && layer.Target == CosmeticFxTarget.Portrait && !_breathing)
                    {
                        _portraitPos = _portrait.rectTransform.anchoredPosition;
                        _portraitScale = _portrait.rectTransform.localScale;
                        _breathing = true;
                        _runs.Add(new Run { Layer = layer });
                    }

                    continue;
                }

                var run = new Run { Layer = layer, Alpha = both ? 0.85f : 1f };
                run.Container = ContainerFor(layer, out run.PortraitSpace);
                if (run.Container == null) continue;
                int count = Mathf.Max(1, layer.Count);
                if (layer.Kind == CosmeticFxKind.BorderRun) count *= 4; // head + 3 trail copies
                if (layer.Kind == CosmeticFxKind.Glow || layer.Kind == CosmeticFxKind.Rays || layer.Kind == CosmeticFxKind.Sweep || layer.Kind == CosmeticFxKind.Scan) count = Mathf.Max(1, layer.Count);
                if (layer.Kind == CosmeticFxKind.CornerNodes) count = 4;
                if (_tier == Tier.Light) count = Mathf.Min(count, 4);
                if (both && count > 3) count = Mathf.CeilToInt(count * 0.7f); // combined intensity budget
                Sprite sprite = _library.Sprite(layer.Sprite);
                for (int i = 0; i < count; i++) run.Items.Add(Take(run.Container, sprite));
                _runs.Add(run);
            }
        }

        private RectTransform ContainerFor(CosmeticFxLayer layer, out bool portraitSpace)
        {
            portraitSpace = false;
            bool masked = layer.Kind == CosmeticFxKind.Sweep || layer.Kind == CosmeticFxKind.Scan || layer.Kind == CosmeticFxKind.Equalizer
                || (layer.Kind == CosmeticFxKind.Twinkle && !layer.Front && layer.Points.Length == 0);
            if (masked && layer.Target == CosmeticFxTarget.Portrait && _portrait != null)
            {
                portraitSpace = true;
                return _portraitFx != null ? _portraitFx : _portraitFx = MaskedLayer(_portrait, "PortraitFx");
            }

            if (masked && layer.Target == CosmeticFxTarget.Frame && _frame != null) return _frameFx != null ? _frameFx : _frameFx = MaskedLayer(_frame, "FrameFx");
            if (layer.Front) return _front != null ? _front : _front = Layer("FxFront", true);
            return _back != null ? _back : _back = Layer("FxBack", false);
        }

        private RectTransform Layer(string name, bool front)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(_root, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            if (front) rt.SetAsLastSibling();
            else rt.SetAsFirstSibling();
            return rt;
        }

        private static RectTransform MaskedLayer(Image host, string name)
        {
            if (host.GetComponent<Mask>() == null) host.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(host.transform, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        private Image Take(RectTransform container, Sprite sprite)
        {
            if (!_pool.TryGetValue(container, out List<Image> list)) _pool[container] = list = new List<Image>();
            _used.TryGetValue(container, out int used);
            Image img;
            if (used < list.Count) img = list[used];
            else
            {
                var go = new GameObject("Fx", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(container, false);
                img = go.GetComponent<Image>();
                img.raycastTarget = false;
                list.Add(img);
            }

            _used[container] = used + 1;
            img.sprite = sprite;
            img.preserveAspect = false;
            img.gameObject.SetActive(true);
            return img;
        }

        // ------------------------------------------------------------------ animation

        private void Update()
        {
            if (_runs.Count == 0) return;
            float t = Time.unscaledTime;
            for (int r = 0; r < _runs.Count; r++) Animate(_runs[r], t);
        }

        private static float Hash(int i, float salt)
        {
            float h = Mathf.Sin(i * 127.1f + salt * 311.7f) * 43758.5453f;
            return h - Mathf.Floor(h);
        }

        private static float Frac(float v) => v - Mathf.Floor(v);

        private void Animate(Run run, float t)
        {
            CosmeticFxLayer L = run.Layer;
            float P = Mathf.Max(0.05f, L.Period);
            if (L.Kind == CosmeticFxKind.Breathe)
            {
                float s = Mathf.Sin(t * 2f * Mathf.PI / P);
                RectTransform pr = _portrait.rectTransform;
                pr.anchoredPosition = _portraitPos + new Vector2(0f, s * L.Amount * pr.rect.height);
                pr.localScale = _portraitScale * (1f + Mathf.Abs(s) * L.Amount * 0.35f);
                return;
            }

            Rect rect = run.Container.rect;
            float W = rect.width, H = rect.height;
            int n = run.Items.Count;
            for (int i = 0; i < n; i++)
            {
                Image img = run.Items[i];
                RectTransform rt = img.rectTransform;
                float seed = Hash(i, L.Size + (int)L.Kind * 3.7f);
                Vector2 pos = Vector2.zero;
                float size = L.Size, alpha = 1f, rot = 0f;
                Color col = L.ColorA;
                switch (L.Kind)
                {
                    case CosmeticFxKind.Glow:
                    {
                        float s = Mathf.Sin(t * 2f * Mathf.PI / P + i);
                        pos = L.Points.Length > i ? L.Points[i] : Vector2.zero;
                        size = L.Size * (1f + L.Amount * s);
                        col = Color.Lerp(L.ColorA, L.ColorB, s * 0.5f + 0.5f);
                        alpha = 0.75f + 0.25f * s;
                        break;
                    }
                    case CosmeticFxKind.Sweep:
                    {
                        float u = Frac(t / P + i * 0.5f);
                        alpha = u < 0.45f ? Mathf.Sin(u / 0.45f * Mathf.PI) : 0f;
                        pos = new Vector2(Mathf.Lerp(-0.85f, 0.85f, Mathf.Clamp01(u / 0.45f)), 0f);
                        rot = -25f;
                        col = Color.Lerp(L.ColorA, L.ColorB, Frac(t / (P * 2f)));
                        rt.sizeDelta = new Vector2(L.Size * W, 1.9f * H);
                        rt.anchoredPosition = new Vector2(pos.x * W, 0f);
                        rt.localEulerAngles = new Vector3(0f, 0f, rot);
                        img.color = new Color(col.r, col.g, col.b, col.a * alpha * run.Alpha);
                        continue;
                    }
                    case CosmeticFxKind.Rise:
                    case CosmeticFxKind.Fall:
                    case CosmeticFxKind.Drift:
                    {
                        float u = Frac(t / P * (0.7f + 0.6f * seed) + seed);
                        Vector2 b = Sample(L.Region, i, seed);
                        float sway = Mathf.Sin((t + seed * 9f) * 1.7f) * 0.025f;
                        if (L.Kind == CosmeticFxKind.Rise) pos = new Vector2(b.x + sway, Mathf.Lerp(-0.5f, -0.5f + L.Amount, u));
                        else if (L.Kind == CosmeticFxKind.Fall) pos = new Vector2(b.x + sway, Mathf.Lerp(0.5f, 0.5f - L.Amount, u));
                        else pos = new Vector2(Mathf.Lerp(-0.55f, 0.55f, u), b.y + sway);
                        alpha = Mathf.Sin(u * Mathf.PI);
                        size = L.Size * (0.6f + 0.6f * Hash(i, 5.3f));
                        rot = seed * 360f + u * 240f * (L.Sprite == CosmeticFxSprite.Petal || L.Sprite == CosmeticFxSprite.Confetti ? 1f : 0f);
                        col = Color.Lerp(L.ColorA, L.ColorB, Hash(i, 2.1f));
                        if (L.Sprite == CosmeticFxSprite.Confetti) col = Color.HSVToRGB(Hash(i, 8.8f), 0.65f, 1f);
                        break;
                    }
                    case CosmeticFxKind.Orbit:
                    {
                        float a = 2f * Mathf.PI * (t / P + (float)i / n) * (L.ColorB.a < 0.5f ? -1f : 1f);
                        float depth = Mathf.Sin(a);
                        pos = new Vector2(Mathf.Cos(a) * L.Amount, Mathf.Sin(a) * L.Amount * 0.42f + 0.04f);
                        size = L.Size * (0.75f + 0.25f * depth);
                        alpha = 0.55f + 0.45f * depth;
                        col = L.ColorA;
                        break;
                    }
                    case CosmeticFxKind.Rays:
                        rot = t * 360f / P;
                        alpha = 0.8f + 0.2f * Mathf.Sin(t * 1.3f);
                        col = Color.Lerp(L.ColorA, L.ColorB, Mathf.Sin(t * 0.7f) * 0.5f + 0.5f);
                        break;
                    case CosmeticFxKind.BorderRun:
                    {
                        int runner = i / 4, trail = i % 4;
                        int runners = Mathf.Max(1, n / 4);
                        float u = Frac(t / P + (float)runner / runners - trail * 0.012f);
                        pos = RoundedRectPoint(u, L.Amount, L.Amount * 0.22f);
                        size = L.Size * (1f - trail * 0.2f);
                        alpha = 1f - trail * 0.27f;
                        col = Color.Lerp(L.ColorA, L.ColorB, (float)runner / runners);
                        break;
                    }
                    case CosmeticFxKind.Scan:
                    {
                        float u = Frac(t / P);
                        rt.sizeDelta = new Vector2(1.1f * W, L.Size * H);
                        rt.anchoredPosition = new Vector2(0f, Mathf.Lerp(0.6f, -0.6f, u) * H);
                        rt.localEulerAngles = Vector3.zero;
                        img.color = new Color(L.ColorA.r, L.ColorA.g, L.ColorA.b, L.ColorA.a * Mathf.Sin(u * Mathf.PI) * run.Alpha);
                        continue;
                    }
                    case CosmeticFxKind.Twinkle:
                    {
                        pos = L.Points.Length > i ? L.Points[i] : Sample(L.Region, i, seed);
                        float s = Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * (t / P + seed)));
                        alpha = s * s * s;
                        size = L.Size * (0.6f + 0.6f * alpha);
                        rot = 45f * Mathf.Floor(Frac(t / P + seed) * 2f);
                        col = Color.Lerp(L.ColorA, L.ColorB, Hash(i, 4.4f));
                        break;
                    }
                    case CosmeticFxKind.Equalizer:
                    {
                        float x = Mathf.Lerp(-0.42f, 0.42f, n > 1 ? (float)i / (n - 1) : 0.5f);
                        float h = L.Amount * (0.25f + 0.75f * Mathf.Abs(Mathf.Sin(t * (2f + seed * 4f) * Mathf.PI / P + seed * 6f)));
                        rt.sizeDelta = new Vector2(L.Size * W, h * H);
                        rt.anchoredPosition = new Vector2(x * W, (-0.5f + h * 0.5f) * H);
                        rt.localEulerAngles = Vector3.zero;
                        col = Color.Lerp(L.ColorA, L.ColorB, (float)i / Mathf.Max(1, n - 1));
                        img.color = new Color(col.r, col.g, col.b, col.a * run.Alpha);
                        continue;
                    }
                    case CosmeticFxKind.Bolt:
                    {
                        float cyc = t / P + seed;
                        float u = Frac(cyc);
                        int k = Mathf.FloorToInt(cyc);
                        alpha = u < 0.14f ? (Hash(k, 1.1f + i) > 0.25f ? 1f - u / 0.14f : 0.3f) : 0f;
                        pos = Sample(L.Region, k * 7 + i, Hash(k, 3.3f + i));
                        rot = Hash(k, 9.9f + i) * 360f;
                        break;
                    }
                    case CosmeticFxKind.CornerNodes:
                    {
                        int active = Mathf.FloorToInt(t / P * 4f) % 4;
                        float d = L.Amount;
                        pos = i == 0 ? new Vector2(-d, d) : i == 1 ? new Vector2(d, d) : i == 2 ? new Vector2(d, -d) : new Vector2(-d, -d);
                        float since = Frac(t / P * 4f);
                        alpha = i == active ? 1f - since * 0.5f : 0.15f;
                        size = L.Size * (i == active ? 1.2f - since * 0.3f : 0.8f);
                        break;
                    }
                    case CosmeticFxKind.Halo:
                    {
                        float u = Frac(t / P + (float)i / n);
                        size = L.Size * (1f + u * L.Amount);
                        alpha = (1f - u) * (1f - u);
                        break;
                    }
                }

                float side = size * Mathf.Min(W, H);
                rt.sizeDelta = new Vector2(side, side);
                rt.anchoredPosition = new Vector2(pos.x * W, pos.y * H);
                rt.localEulerAngles = new Vector3(0f, 0f, rot);
                img.color = new Color(col.r, col.g, col.b, col.a * alpha * run.Alpha);
            }
        }

        /// <summary>Spawn point (display rect -0.5..0.5) for a region; deterministic per index.</summary>
        private static Vector2 Sample(CosmeticFxRegion region, int i, float seed)
        {
            float a = Hash(i, 1.3f), b = Hash(i, 7.7f);
            switch (region)
            {
                case CosmeticFxRegion.Edges:
                    return a < 0.5f ? new Vector2(Mathf.Lerp(-0.47f, -0.27f, b), Mathf.Lerp(-0.45f, 0.45f, seed)) : new Vector2(Mathf.Lerp(0.27f, 0.47f, b), Mathf.Lerp(-0.45f, 0.45f, seed));
                case CosmeticFxRegion.Bottom: return new Vector2(Mathf.Lerp(-0.45f, 0.45f, a), Mathf.Lerp(-0.48f, -0.25f, b));
                case CosmeticFxRegion.Top: return new Vector2(Mathf.Lerp(-0.45f, 0.45f, a), Mathf.Lerp(0.25f, 0.48f, b));
                case CosmeticFxRegion.Ring: return RoundedRectPoint(a, 0.41f, 0.09f);
                case CosmeticFxRegion.Outside: return RoundedRectPoint(a, 0.48f, 0.1f);
                default: return new Vector2(Mathf.Lerp(-0.45f, 0.45f, a), Mathf.Lerp(-0.45f, 0.45f, b));
            }
        }

        /// <summary>Point at fraction u along a rounded square of half-size h and corner radius r (display rect units), clockwise from top.</summary>
        public static Vector2 RoundedRectPoint(float u, float h, float r)
        {
            float straight = 2f * (h - r);
            float arc = 0.5f * Mathf.PI * r;
            float total = 4f * (straight + arc);
            float d = Frac(u) * total;
            for (int side = 0; side < 4; side++)
            {
                // top edge (left->right), right corner, right edge (top->bottom), ...
                if (d <= straight)
                {
                    float x = -h + r + d;
                    Vector2 p = new Vector2(x, h);
                    return Rotate(p, side);
                }

                d -= straight;
                if (d <= arc)
                {
                    float ang = Mathf.PI * 0.5f - d / r;
                    Vector2 p = new Vector2(h - r + Mathf.Cos(ang) * r, h - r + Mathf.Sin(ang) * r);
                    return Rotate(p, side);
                }

                d -= arc;
            }

            return new Vector2(0f, h);
        }

        private static Vector2 Rotate(Vector2 p, int quarterTurnsClockwise)
        {
            for (int k = 0; k < quarterTurnsClockwise; k++) p = new Vector2(p.y, -p.x);
            return p;
        }
    }
}
