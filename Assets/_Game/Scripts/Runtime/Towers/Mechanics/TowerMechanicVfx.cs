using UnityEngine;

namespace AlienDefense.Towers
{
    /// <summary>Line-based visuals of the mechanic towers, built once from code on the tower itself (no prefabs, no
    /// per-shot instantiation): a small pool of jagged lightning arcs, a ground aura ring with an expanding pulse ring,
    /// and a gravity vortex (rings + spiral arms) for lingering fields. Everything fades on unscaled-free game time
    /// and goes idle (no Update work) when nothing is showing.</summary>
    public sealed class TowerMechanicVfx : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("Additive unlit material; the lines are tinted by vertex colour.")]
        private Material _lineMaterial;

        [SerializeField, Range(2, 12)]
        private int _arcPoolSize = 6;

        private const int ArcPoints = 9;
        private const int CirclePoints = 40;
        private const int SpiralArms = 5;
        private const int SpiralPoints = 14;

        private struct Arc
        {
            public LineRenderer Line;   // coloured glow
            public LineRenderer Core;   // thin white-hot core on top
            public LineRenderer Branch; // short side spur (strong arcs only)
            public float Life;
            public float Age;
            public float NextFlicker;
            public float Width;
            public Color Color;
            public Vector3 From, To;
            public bool HasBranch;
        }

        private const float FlickerInterval = 0.04f;
        private const int BranchPoints = 4;
        private readonly Vector3[] _branchBuffer = new Vector3[BranchPoints];

        private Arc[] _arcs;
        private int _nextArc;
        private readonly Vector3[] _arcBuffer = new Vector3[ArcPoints];
        private readonly Vector3[] _circleBuffer = new Vector3[CirclePoints];
        private readonly Vector3[] _spiralBuffer = new Vector3[SpiralPoints];

        private LineRenderer _auraRing;
        private LineRenderer _pulseRing;
        private float _auraRadius;
        private Color _auraColor;
        private float _pulseAge = -1f;
        private float _pulseRadius;
        private Color _pulseColor;
        private const float PulseLife = 0.45f;

        private Transform _fieldRoot;
        private LineRenderer _fieldOuter;
        private LineRenderer _fieldInner;
        private LineRenderer[] _fieldArms;
        private float _fieldRadius;
        private float _fieldTime;
        private float _fieldRemaining;
        private Color _fieldColor;
        private Color _fieldColor2;
        private bool _built;

        private void Build()
        {
            if (_built)
            {
                return;
            }

            _built = true;
            _arcs = new Arc[_arcPoolSize];
            for (int i = 0; i < _arcs.Length; i++)
            {
                _arcs[i].Line = MakeLine("Arc_" + i, ArcPoints, false, transform);
                _arcs[i].Core = MakeLine("ArcCore_" + i, ArcPoints, false, transform);
                _arcs[i].Branch = MakeLine("ArcBranch_" + i, BranchPoints, false, transform);
            }
        }

        private LineRenderer MakeLine(string name, int points, bool loop, Transform parent)
        {
            var go = new GameObject(name);
            go.layer = gameObject.layer;
            go.transform.SetParent(parent, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = _lineMaterial;
            line.positionCount = points;
            line.loop = loop;
            line.useWorldSpace = true;
            line.numCapVertices = 2;
            line.numCornerVertices = 1;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.alignment = LineAlignment.View;
            line.enabled = false;
            return line;
        }

        // ------------------------------------------------------------------ lightning

        /// <summary>A jagged lightning arc from <paramref name="from"/> to <paramref name="to"/> that fades out: a
        /// coloured glow with a thin white-hot core, re-jagged every few frames while it lives (it crackles instead of
        /// hanging still), and a short side spur on strong arcs (width 0.12+). It always connects the two points it
        /// was given - the strategy passes the real targets of the jump.</summary>
        public void PlayArc(Vector3 from, Vector3 to, Color color, float width, float life = 0.16f)
        {
            Build();
            ref Arc arc = ref _arcs[_nextArc];
            _nextArc = (_nextArc + 1) % _arcs.Length;
            arc.From = from;
            arc.To = to;
            arc.Life = life;
            arc.Age = 0f;
            arc.NextFlicker = FlickerInterval;
            arc.Color = color;
            arc.Width = width;
            arc.HasBranch = width >= 0.12f;
            Jag(ref arc);
            arc.Line.widthMultiplier = width;
            arc.Core.widthMultiplier = width * 0.35f;
            arc.Line.startColor = arc.Line.endColor = color;
            arc.Core.startColor = arc.Core.endColor = Color.white;
            arc.Line.enabled = true;
            arc.Core.enabled = true;
            arc.Branch.enabled = arc.HasBranch;
            enabled = true;
        }

        /// <summary>New random zigzag for an arc (glow and core share it) and its spur.</summary>
        private void Jag(ref Arc arc)
        {
            Vector3 delta = arc.To - arc.From;
            Vector3 side = Vector3.Cross(delta.normalized, Vector3.up);
            if (side.sqrMagnitude < 0.01f)
            {
                side = Vector3.right;
            }

            float jitter = Mathf.Clamp(delta.magnitude * 0.08f, 0.05f, 0.35f);
            for (int i = 0; i < ArcPoints; i++)
            {
                float t = i / (float)(ArcPoints - 1);
                Vector3 p = Vector3.Lerp(arc.From, arc.To, t);
                if (i > 0 && i < ArcPoints - 1)
                {
                    p += side * Random.Range(-jitter, jitter) + Vector3.up * Random.Range(-jitter, jitter) * 0.6f;
                }

                _arcBuffer[i] = p;
            }

            arc.Line.SetPositions(_arcBuffer);
            arc.Core.SetPositions(_arcBuffer);
            if (!arc.HasBranch)
            {
                return;
            }

            // spur: leaves the arc a third of the way along and fizzles out sideways
            Vector3 start = _arcBuffer[ArcPoints / 3];
            Vector3 dir = (delta.normalized * 0.5f + side * (Random.value < 0.5f ? -1f : 1f) + Vector3.up * 0.3f).normalized;
            float length = Mathf.Clamp(delta.magnitude * 0.25f, 0.3f, 1.2f);
            for (int i = 0; i < BranchPoints; i++)
            {
                float t = i / (float)(BranchPoints - 1);
                _branchBuffer[i] = start + dir * (length * t) + (i > 0 ? side * Random.Range(-jitter, jitter) * 0.5f : Vector3.zero);
            }

            arc.Branch.SetPositions(_branchBuffer);
            arc.Branch.widthMultiplier = arc.Width * 0.5f;
        }

        // ------------------------------------------------------------------ aura

        /// <summary>A soft ring on the ground at <paramref name="radius"/> around the tower (the aura's reach).</summary>
        public void ShowAura(float radius, Color color)
        {
            Build();
            if (_auraRing == null)
            {
                _auraRing = MakeLine("AuraRing", CirclePoints, true, transform);
                _pulseRing = MakeLine("PulseRing", CirclePoints, true, transform);
            }

            _auraRadius = radius;
            _auraColor = color;
            DrawCircle(_auraRing, transform.position + Vector3.up * 0.08f, radius, 0f);
            _auraRing.widthMultiplier = 0.06f;
            _auraRing.startColor = _auraRing.endColor = new Color(color.r, color.g, color.b, 0.35f);
            _auraRing.enabled = true;
            enabled = true;
        }

        /// <summary>A bright ring that sweeps out from the tower to <paramref name="radius"/>.</summary>
        public void PlayPulse(float radius, Color color)
        {
            Build();
            if (_pulseRing == null)
            {
                ShowAura(radius, color);
            }

            _pulseRadius = radius;
            _pulseColor = color;
            _pulseAge = 0f;
            _pulseRing.enabled = true;
            enabled = true;
        }

        // ------------------------------------------------------------------ field

        /// <summary>A gravity vortex (two rings and spiral arms) at <paramref name="center"/> for <paramref name="duration"/> seconds.</summary>
        public void ShowField(Vector3 center, float radius, Color color, Color color2, float duration)
        {
            Build();
            if (_fieldRoot == null)
            {
                _fieldRoot = new GameObject("GravityField").transform;
                _fieldRoot.SetParent(transform, false);
                _fieldOuter = MakeLine("Outer", CirclePoints, true, _fieldRoot);
                _fieldInner = MakeLine("Inner", CirclePoints, true, _fieldRoot);
                _fieldArms = new LineRenderer[SpiralArms];
                for (int i = 0; i < SpiralArms; i++)
                {
                    _fieldArms[i] = MakeLine("Arm_" + i, SpiralPoints, false, _fieldRoot);
                }
            }

            _fieldRoot.position = new Vector3(center.x, center.y + 0.12f, center.z);
            _fieldRadius = radius;
            _fieldColor = color;
            _fieldColor2 = color2;
            _fieldRemaining = duration;
            _fieldTime = 0f;
            SetFieldVisible(true);
            enabled = true;
        }

        /// <summary>Keeps a running field visible longer (kills inside it).</summary>
        public void ExtendField(float seconds)
        {
            _fieldRemaining += seconds;
        }

        public void HideField()
        {
            _fieldRemaining = 0f;
            SetFieldVisible(false);
        }

        private void SetFieldVisible(bool visible)
        {
            if (_fieldOuter == null)
            {
                return;
            }

            _fieldOuter.enabled = visible;
            _fieldInner.enabled = visible;
            for (int i = 0; i < _fieldArms.Length; i++)
            {
                _fieldArms[i].enabled = visible;
            }
        }

        // ------------------------------------------------------------------ update

        private void Update()
        {
            float dt = Time.deltaTime;
            bool busy = false;

            if (_arcs != null)
            {
                for (int i = 0; i < _arcs.Length; i++)
                {
                    if (!_arcs[i].Line.enabled)
                    {
                        continue;
                    }

                    _arcs[i].Age += dt;
                    float k = 1f - _arcs[i].Age / Mathf.Max(0.01f, _arcs[i].Life);
                    if (k <= 0f)
                    {
                        _arcs[i].Line.enabled = false;
                        _arcs[i].Core.enabled = false;
                        _arcs[i].Branch.enabled = false;
                        continue;
                    }

                    _arcs[i].NextFlicker -= dt;
                    if (_arcs[i].NextFlicker <= 0f)
                    {
                        _arcs[i].NextFlicker = FlickerInterval;
                        Jag(ref _arcs[i]);
                    }

                    Color c = _arcs[i].Color;
                    c.a *= k;
                    _arcs[i].Line.startColor = _arcs[i].Line.endColor = c;
                    Color core = new Color(1f, 1f, 1f, k);
                    _arcs[i].Core.startColor = _arcs[i].Core.endColor = core;
                    if (_arcs[i].HasBranch)
                    {
                        _arcs[i].Branch.startColor = _arcs[i].Branch.endColor = c;
                    }

                    busy = true;
                }
            }

            if (_pulseAge >= 0f)
            {
                _pulseAge += dt;
                float t = _pulseAge / PulseLife;
                if (t >= 1f)
                {
                    _pulseAge = -1f;
                    _pulseRing.enabled = false;
                }
                else
                {
                    DrawCircle(_pulseRing, transform.position + Vector3.up * 0.12f, Mathf.Lerp(0.3f, _pulseRadius, t), 0f);
                    _pulseRing.widthMultiplier = Mathf.Lerp(0.35f, 0.08f, t);
                    Color c = _pulseColor;
                    c.a = 1f - t;
                    _pulseRing.startColor = _pulseRing.endColor = c;
                    busy = true;
                }
            }

            if (_auraRing != null && _auraRing.enabled)
            {
                // Gentle breathing so the reach reads without a static decal.
                float a = 0.25f + 0.12f * Mathf.Sin(Time.time * 3f);
                _auraRing.startColor = _auraRing.endColor = new Color(_auraColor.r, _auraColor.g, _auraColor.b, a);
                busy = true;
            }

            if (_fieldRemaining > 0f)
            {
                _fieldRemaining -= dt;
                _fieldTime += dt;
                if (_fieldRemaining <= 0f)
                {
                    SetFieldVisible(false);
                }
                else
                {
                    DrawField();
                    busy = true;
                }
            }

            if (!busy)
            {
                enabled = false;
            }
        }

        private void DrawField()
        {
            Vector3 c = _fieldRoot.position;
            float appear = Mathf.Clamp01(_fieldTime / 0.25f) * Mathf.Clamp01(_fieldRemaining / 0.3f);
            float r = _fieldRadius * Mathf.Lerp(0.6f, 1f, appear);
            float spin = _fieldTime * 160f * Mathf.Deg2Rad;

            DrawCircle(_fieldOuter, c, r, 0f);
            _fieldOuter.widthMultiplier = 0.1f;
            SetColor(_fieldOuter, _fieldColor, 0.85f * appear);

            DrawCircle(_fieldInner, c, r * (0.35f + 0.08f * Mathf.Sin(_fieldTime * 7f)), 0f);
            _fieldInner.widthMultiplier = 0.16f;
            SetColor(_fieldInner, _fieldColor2, appear);

            for (int a = 0; a < _fieldArms.Length; a++)
            {
                float start = spin + a * Mathf.PI * 2f / _fieldArms.Length;
                for (int i = 0; i < SpiralPoints; i++)
                {
                    float t = i / (float)(SpiralPoints - 1);
                    float radius = Mathf.Lerp(r, r * 0.12f, t);
                    float angle = start + t * 2.4f; // arms curl in towards the core
                    _spiralBuffer[i] = c + new Vector3(Mathf.Cos(angle) * radius, 0.02f + t * 0.25f, Mathf.Sin(angle) * radius);
                }

                _fieldArms[a].SetPositions(_spiralBuffer);
                _fieldArms[a].widthMultiplier = 0.07f;
                SetColor(_fieldArms[a], Color.Lerp(_fieldColor, _fieldColor2, 0.5f), 0.7f * appear);
            }
        }

        private void DrawCircle(LineRenderer line, Vector3 center, float radius, float yOffset)
        {
            for (int i = 0; i < CirclePoints; i++)
            {
                float angle = i * Mathf.PI * 2f / CirclePoints;
                _circleBuffer[i] = center + new Vector3(Mathf.Cos(angle) * radius, yOffset, Mathf.Sin(angle) * radius);
            }

            line.SetPositions(_circleBuffer);
        }

        private static void SetColor(LineRenderer line, Color color, float alpha)
        {
            color.a = alpha;
            line.startColor = line.endColor = color;
        }
    }
}
