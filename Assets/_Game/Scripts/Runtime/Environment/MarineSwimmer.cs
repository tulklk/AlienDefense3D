using UnityEngine;

namespace AlienDefense.Environment
{
    /// <summary>Ambient sea life (Level 05): moves one group of creatures - a fish school, a pair of turtles, a crab
    /// scuttling over the reef, a manta squadron - round a closed loop of world points, and animates their named child
    /// parts. One component per group updates every member: no per-creature scripts, no Find, no allocation per
    /// frame, no physics. Purely decorative: no colliders, never touches enemies, towers or the UFO.
    ///
    /// Smooth swimming (2026-11-20 jitter fix): the loop is a closed Catmull-Rom spline through the baked points, so
    /// position AND heading change continuously (the old version moved linearly between points and snapped the
    /// heading at every corner - a visible kink every ~2 m). The heading then follows the spline tangent through
    /// exponential damping with a capped turn rate, the body banks into turns, and the lateral slot offsets of a
    /// school use the damped heading so members never jump sideways. Serpentine bodies (Seg_N children) swing their
    /// segments sideways in a travelling wave instead of only twisting in place.
    ///
    /// Part animation by child-name prefix (resolved once in Awake):
    ///   Tail* (yaw sway) · FinL* / FinR* (mirrored roll flap) · WingL* / WingR* (slow mirrored roll) ·
    ///   Bell* (jellyfish squash pulse) · Seg* (serpentine wave, phase by order) · Leg* (fast pitch step) ·
    ///   Arm* (slow two-axis tentacle sway).
    /// Culling: while none of the group's renderers is visible the parts are not animated and the members are only
    /// re-placed every 8th frame (headings snapped - nobody sees it), so they never pop when they come into view.
    /// Pausing the game (time scale 0) freezes the group. OneShot groups swim the path once and switch off.</summary>
    [DisallowMultipleComponent]
    public sealed class MarineSwimmer : MonoBehaviour
    {
        private enum PartKind : byte
        {
            Tail,
            FinL,
            FinR,
            WingL,
            WingR,
            Bell,
            Seg,
            Leg,
            Arm,
        }

        [SerializeField]
        [Tooltip("Closed loop in swimming order (world space). The last point connects back to the first.")]
        private Vector3[] _points = System.Array.Empty<Vector3>();

        [SerializeField]
        private Transform[] _members = System.Array.Empty<Transform>();

        [SerializeField]
        [Tooltip("Per member: x = right, y = up, z = metres behind the leader along the loop.")]
        private Vector3[] _offsets = System.Array.Empty<Vector3>();

        [SerializeField, Min(0f)]
        private float _speed = 1.5f;

        [SerializeField, Min(0f)]
        [Tooltip("Animation rate of the parts (Hz) - small fish ~3, rays ~0.4.")]
        private float _beatRate = 2f;

        [SerializeField, Range(0f, 2f)]
        private float _amplitude = 1f;

        [SerializeField, Min(0f)]
        [Tooltip("Slow wander of each member round its slot (metres).")]
        private float _wobble = 0.25f;

        [SerializeField, Min(0f)]
        private float _bob = 0.1f;

        [SerializeField]
        [Tooltip("Extra yaw (degrees) between the swimming direction and the model front: 90 = crabs walking sideways.")]
        private float _headingOffset;

        [SerializeField]
        [Tooltip("Swim the loop once (an intro fly-by) and then switch the group off.")]
        private bool _oneShot;

        [SerializeField, Min(0f)]
        private float _startDelay;

        [SerializeField, Min(0.5f)]
        [Tooltip("How quickly the heading follows the path (1/s). Lower = lazier, wider turns.")]
        private float _turnSharpness = 4f;

        [SerializeField, Min(10f)]
        [Tooltip("Maximum turn rate (degrees per second).")]
        private float _maxTurnRate = 120f;

        [SerializeField, Range(0f, 45f)]
        [Tooltip("Roll into turns (degrees at full turn rate) - rays, sharks and turtles bank, crabs do not.")]
        private float _maxBank = 18f;

        private float[] _cumulative;
        private float _length;
        private float _openLength;
        private float _distance;
        private float _clock;
        private float[] _phase;
        private Quaternion[] _heading;
        private float[] _bank;
        private Renderer[] _probes;
        private Transform[] _parts;
        private Quaternion[] _partRest;
        private Vector3[] _partRestPosition;
        private Vector3[] _partScale;
        private PartKind[] _partKind;
        private float[] _partPhase;
        private float[] _partOrder;
        private int _frame;
        private float _sinceLastPlace;
        private bool _finished;

        public void Configure(Vector3[] points, Transform[] members, Vector3[] offsets, float speed, float beatRate, float amplitude,
            float wobble, float bob, float headingOffset = 0f, bool oneShot = false, float startDelay = 0f)
        {
            _points = points;
            _members = members;
            _offsets = offsets;
            _speed = speed;
            _beatRate = beatRate;
            _amplitude = amplitude;
            _wobble = wobble;
            _bob = bob;
            _headingOffset = headingOffset;
            _oneShot = oneShot;
            _startDelay = startDelay;
        }

        public void ConfigureSteering(float turnSharpness, float maxTurnRate, float maxBank)
        {
            _turnSharpness = turnSharpness;
            _maxTurnRate = maxTurnRate;
            _maxBank = maxBank;
        }

        private void Awake()
        {
            int n = _points.Length;
            _cumulative = new float[n + 1];
            for (int i = 0; i < n; i++)
            {
                _cumulative[i + 1] = _cumulative[i] + Vector3.Distance(_points[i], _points[(i + 1) % n]);
            }

            _length = Mathf.Max(0.01f, _cumulative[n]);
            _openLength = Mathf.Max(0.01f, _cumulative[Mathf.Max(1, n - 1)]);
            _phase = new float[_members.Length];
            _heading = new Quaternion[_members.Length];
            _bank = new float[_members.Length];
            _probes = new Renderer[_members.Length];
            var parts = new System.Collections.Generic.List<(Transform t, PartKind k, float phase, int order)>();
            for (int m = 0; m < _members.Length; m++)
            {
                Transform member = _members[m];
                _phase[m] = Mathf.Repeat(m * 2.399f, Mathf.PI * 2f); // golden-angle spread: no two members in step
                if (member == null)
                {
                    continue;
                }

                _probes[m] = member.GetComponentInChildren<Renderer>(true);
                foreach (Transform child in member.GetComponentsInChildren<Transform>(true))
                {
                    if (child == member || !TryKind(child.name, out PartKind kind, out int order))
                    {
                        continue;
                    }

                    parts.Add((child, kind, _phase[m] - order * 0.65f, order));
                }
            }

            _parts = new Transform[parts.Count];
            _partRest = new Quaternion[parts.Count];
            _partRestPosition = new Vector3[parts.Count];
            _partScale = new Vector3[parts.Count];
            _partKind = new PartKind[parts.Count];
            _partPhase = new float[parts.Count];
            _partOrder = new float[parts.Count];
            for (int i = 0; i < parts.Count; i++)
            {
                _parts[i] = parts[i].t;
                _partRest[i] = parts[i].t.localRotation;
                _partRestPosition[i] = parts[i].t.localPosition;
                _partScale[i] = parts[i].t.localScale;
                _partKind[i] = parts[i].k;
                _partPhase[i] = parts[i].phase;
                _partOrder[i] = parts[i].order;
            }

            _distance = 0f;
            PlaceMembers(0f, true);
            if (_oneShot)
            {
                SetMembersActive(false);
            }
        }

        private static bool TryKind(string name, out PartKind kind, out int order)
        {
            order = 0;
            kind = PartKind.Tail;
            if (name.StartsWith("Tail")) { kind = PartKind.Tail; }
            else if (name.StartsWith("FinL")) { kind = PartKind.FinL; }
            else if (name.StartsWith("FinR")) { kind = PartKind.FinR; }
            else if (name.StartsWith("WingL")) { kind = PartKind.WingL; }
            else if (name.StartsWith("WingR")) { kind = PartKind.WingR; }
            else if (name.StartsWith("Bell")) { kind = PartKind.Bell; }
            else if (name.StartsWith("Seg")) { kind = PartKind.Seg; }
            else if (name.StartsWith("Leg")) { kind = PartKind.Leg; }
            else if (name.StartsWith("Arm")) { kind = PartKind.Arm; }
            else { return false; }

            // trailing digits = order along the body (Seg_3, Leg2, Arm_5)
            int i = name.Length - 1;
            int scale = 1;
            while (i >= 0 && char.IsDigit(name[i]))
            {
                order += (name[i] - '0') * scale;
                scale *= 10;
                i--;
            }

            return true;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || _members.Length == 0 || _points.Length < 2 || _finished)
            {
                return;
            }

            _clock += dt;
            if (_oneShot)
            {
                if (_clock < _startDelay)
                {
                    return;
                }

                if (!_members[0] || !_members[0].gameObject.activeSelf)
                {
                    SetMembersActive(true);
                }
            }

            _distance += _speed * dt;
            if (_oneShot && _distance > _openLength + MaxTrail())
            {
                _finished = true;
                SetMembersActive(false);
                return;
            }

            _sinceLastPlace += dt;
            bool visible = AnyVisible();
            _frame++;
            if (!visible && (_frame & 7) != 0)
            {
                return;
            }

            PlaceMembers(_sinceLastPlace, !visible);
            _sinceLastPlace = 0f;
            if (visible)
            {
                AnimateParts();
            }
        }

        private float MaxTrail()
        {
            float trail = 0f;
            for (int i = 0; i < _offsets.Length; i++)
            {
                trail = Mathf.Max(trail, _offsets[i].z);
            }

            return trail + 2f;
        }

        private bool AnyVisible()
        {
            for (int i = 0; i < _probes.Length; i++)
            {
                if (_probes[i] != null && _probes[i].isVisible)
                {
                    return true;
                }
            }

            return false;
        }

        private void SetMembersActive(bool active)
        {
            for (int i = 0; i < _members.Length; i++)
            {
                if (_members[i] != null)
                {
                    _members[i].gameObject.SetActive(active);
                }
            }
        }

        /// <summary>Positions every member on the spline and turns it towards the spline tangent - damped and rate
        /// limited (snap = true when nobody is watching or on the first frame).</summary>
        private void PlaceMembers(float dt, bool snap)
        {
            float damping = 1f - Mathf.Exp(-_turnSharpness * Mathf.Max(dt, 0f));
            float maxStep = _maxTurnRate * dt;
            for (int m = 0; m < _members.Length; m++)
            {
                Transform member = _members[m];
                if (member == null)
                {
                    continue;
                }

                Vector3 offset = m < _offsets.Length ? _offsets[m] : Vector3.zero;
                float d = _distance - offset.z;
                d = _oneShot ? Mathf.Clamp(d, 0f, _openLength - 0.01f) : Mathf.Repeat(d, _length);
                Sample(d, out Vector3 position, out Vector3 tangent);
                if (tangent.sqrMagnitude < 1e-6f)
                {
                    tangent = member.forward;
                }

                Quaternion target = Quaternion.LookRotation(tangent, Vector3.up);
                Quaternion previous = _heading[m];
                if (snap)
                {
                    _heading[m] = target;
                    _bank[m] = 0f;
                }
                else
                {
                    Quaternion damped = Quaternion.Slerp(previous, target, damping);
                    _heading[m] = Quaternion.RotateTowards(previous, damped, Mathf.Max(maxStep, 0.01f));
                    // bank into the turn: signed yaw rate this frame, eased
                    float yaw = Mathf.DeltaAngle(previous.eulerAngles.y, _heading[m].eulerAngles.y) / Mathf.Max(dt, 1e-4f);
                    float targetBank = Mathf.Clamp(-yaw / Mathf.Max(_maxTurnRate, 1f), -1f, 1f) * _maxBank;
                    _bank[m] = Mathf.Lerp(_bank[m], targetBank, 1f - Mathf.Exp(-3f * dt));
                }

                Vector3 forward = _heading[m] * Vector3.forward;
                Vector3 flat = new Vector3(forward.x, 0f, forward.z);
                Vector3 right = flat.sqrMagnitude > 1e-6f ? new Vector3(flat.z, 0f, -flat.x).normalized : Vector3.right;
                float phase = _phase[m];
                float wx = Mathf.Sin(_clock * 0.37f + phase) * _wobble;
                float wy = Mathf.Sin(_clock * 0.53f + phase * 1.3f) * _wobble * 0.5f + Mathf.Sin(_clock * 1.1f + phase) * _bob;
                member.position = position + right * (offset.x + wx) + Vector3.up * (offset.y + wy);
                member.rotation = _heading[m] * Quaternion.Euler(0f, _headingOffset, _bank[m]);
            }
        }

        private void AnimateParts()
        {
            float w = _clock * _beatRate * Mathf.PI * 2f;
            float a = _amplitude;
            for (int i = 0; i < _parts.Length; i++)
            {
                Transform part = _parts[i];
                if (part == null)
                {
                    continue;
                }

                float s = Mathf.Sin(w + _partPhase[i]);
                switch (_partKind[i])
                {
                    case PartKind.Tail:
                        part.localRotation = _partRest[i] * Quaternion.Euler(0f, s * 24f * a, 0f);
                        break;
                    case PartKind.FinL:
                        part.localRotation = _partRest[i] * Quaternion.Euler(0f, 0f, s * 28f * a);
                        break;
                    case PartKind.FinR:
                        part.localRotation = _partRest[i] * Quaternion.Euler(0f, 0f, -s * 28f * a);
                        break;
                    case PartKind.WingL:
                        part.localRotation = _partRest[i] * Quaternion.Euler(0f, 0f, s * 22f * a);
                        break;
                    case PartKind.WingR:
                        part.localRotation = _partRest[i] * Quaternion.Euler(0f, 0f, -s * 22f * a);
                        break;
                    case PartKind.Bell:
                    {
                        float k = s * 0.12f * a;
                        Vector3 rest = _partScale[i];
                        part.localScale = new Vector3(rest.x * (1f + k), rest.y * (1f - k * 0.8f), rest.z * (1f + k));
                        break;
                    }
                    case PartKind.Seg:
                    {
                        // travelling body wave: each segment swings sideways (more towards the tail) and yaws with it
                        float swing = s * 0.09f * a * Mathf.Min(_partOrder[i], 6f);
                        part.localPosition = _partRestPosition[i] + new Vector3(swing, 0f, 0f);
                        part.localRotation = _partRest[i] * Quaternion.Euler(0f, Mathf.Cos(w + _partPhase[i]) * 14f * a, 0f);
                        break;
                    }
                    case PartKind.Leg:
                        part.localRotation = _partRest[i] * Quaternion.Euler(s * 18f * a, 0f, 0f);
                        break;
                    case PartKind.Arm:
                    {
                        float c = Mathf.Cos(w * 0.7f + _partPhase[i] * 1.3f);
                        part.localRotation = _partRest[i] * Quaternion.Euler(s * 14f * a, c * 12f * a, 0f);
                        break;
                    }
                }
            }
        }

        /// <summary>Centripetal-free uniform Catmull-Rom through the baked points: position and tangent at an arc-length
        /// distance (chord-length parameterised per segment, accurate enough for the evenly spaced loops).</summary>
        private void Sample(float distance, out Vector3 position, out Vector3 tangent)
        {
            int n = _points.Length;
            int lo = 0, hi = n;
            while (lo < hi - 1)
            {
                int mid = (lo + hi) >> 1;
                if (_cumulative[mid] <= distance)
                {
                    lo = mid;
                }
                else
                {
                    hi = mid;
                }
            }

            float span = _cumulative[lo + 1] - _cumulative[lo];
            float t = span > 1e-5f ? Mathf.Clamp01((distance - _cumulative[lo]) / span) : 0f;
            Vector3 p0, p1 = _points[lo], p2, p3;
            if (_oneShot)
            {
                p0 = _points[Mathf.Max(lo - 1, 0)];
                p2 = _points[Mathf.Min(lo + 1, n - 1)];
                p3 = _points[Mathf.Min(lo + 2, n - 1)];
            }
            else
            {
                p0 = _points[(lo - 1 + n) % n];
                p2 = _points[(lo + 1) % n];
                p3 = _points[(lo + 2) % n];
            }

            float t2 = t * t, t3 = t2 * t;
            position = 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
            tangent = 0.5f * ((p2 - p0) + 2f * (2f * p0 - 5f * p1 + 4f * p2 - p3) * t + 3f * (3f * p1 - p0 - 3f * p2 + p3) * t2);
        }
    }
}
