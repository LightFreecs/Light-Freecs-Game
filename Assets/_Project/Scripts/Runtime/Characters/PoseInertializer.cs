using UnityEngine;

namespace LightMMORPG.Characters
{
    /// <summary>
    /// Inertialization (animation redo, 2026-12-16): when what drives the body changes at once (a move starts, ends, is
    /// cancelled or handed over to locomotion), the new pose is shown straight away, plus the gap from what was on screen,
    /// and that gap (and how fast it was moving) dies out on a critically damped spring in about <c>duration</c> seconds.
    /// Unlike a fixed-rate cross-fade it keeps the body's momentum: a fist still travelling when a move is cut carries on and
    /// settles instead of being dragged at a constant rate, and a still body eases in without a lurch.
    /// Works on the rig's bones after everything has posed them (local rotation and position) and on the model's root offset.
    /// </summary>
    public sealed class PoseInertializer
    {
        /// <summary>(1 + x) e^-x = 5% at x = 4.74: the gap is down to 5% after the duration.</summary>
        private const float SettleX = 4.74f;
        private const float MaxSpin = 40f, MaxSpeed = 20f, MaxGap = 0.6f;   // rad/s, m/s, m: a teleport isn't carried over

        private int _n = -1;
        private Quaternion[] _raw, _rawPrev, _out;
        private Vector3[] _rawPos, _rawPrevPos, _outPos, _spin, _vel, _offRot, _offRotVel, _offPos, _offPosVel;
        private bool _has, _pending, _active, _applied, _fixVel;
        private float _omega = SettleX / 0.12f;

        /// <summary>True while a gap is still dying out.</summary>
        public bool Active => _active;

        /// <summary>The target changes this frame: carry what is on screen over into it, settling in about <paramref name="duration"/> s.</summary>
        public void Begin(float duration)
        {
            _pending = true;
            _omega = SettleX / Mathf.Max(0.02f, duration);
        }

        /// <summary>Call before posing the rig: puts back the un-inertialized pose, so nothing builds on last frame's offset.</summary>
        public void Restore(Transform[] bones)
        {
            if (!_applied || bones == null || bones.Length != _n) { _applied = false; return; }
            for (int i = 0; i < _n; i++) { bones[i].localRotation = _raw[i]; bones[i].localPosition = _rawPos[i]; }
            _applied = false;
        }

        /// <summary>Call after everything has posed the rig (and set the root offset / turn) this frame.</summary>
        public void Tick(Transform[] bones, ref Vector3 rootPos, ref Quaternion rootRot, float dt)
        {
            if (bones == null) return;
            if (bones.Length != _n) Allocate(bones.Length);
            int n = _n, r = _n;   // slot n = the model root
            for (int i = 0; i < n; i++) { _raw[i] = bones[i].localRotation; _rawPos[i] = bones[i].localPosition; }
            _raw[r] = rootRot; _rawPos[r] = rootPos;
            bool velOk = dt > 1e-3f;

            if (!_has)
            {
                for (int i = 0; i <= n; i++) { _out[i] = _raw[i]; _outPos[i] = _rawPos[i]; _spin[i] = _vel[i] = Vector3.zero; }
                _has = true; _pending = false;
                CopyRaw();
                return;
            }

            if (_pending)
            {
                for (int i = 0; i <= n; i++)
                {
                    _offRot[i] = Log(_out[i] * Quaternion.Inverse(_raw[i]));
                    _offRotVel[i] = _spin[i];
                    _offPos[i] = Vector3.ClampMagnitude(_outPos[i] - _rawPos[i], MaxGap);
                    _offPosVel[i] = _vel[i];
                }
                _pending = false; _active = true; _fixVel = true;
            }
            else if (_fixVel && _active)
            {
                // the new target's own velocity, now that it has two frames: the gap moves at (old velocity - new velocity)
                if (velOk)
                    for (int i = 0; i <= n; i++)
                    {
                        _offRotVel[i] -= Vector3.ClampMagnitude(Log(_raw[i] * Quaternion.Inverse(_rawPrev[i])) / dt, MaxSpin);
                        _offPosVel[i] -= Vector3.ClampMagnitude((_rawPos[i] - _rawPrevPos[i]) / dt, MaxSpeed);
                    }
                _fixVel = false;
            }

            if (_active)
            {
                float w = _omega, e = Mathf.Exp(-w * dt);
                float big = 0f;
                for (int i = 0; i <= n; i++)
                {
                    Decay(ref _offRot[i], ref _offRotVel[i], w, e, dt);
                    Decay(ref _offPos[i], ref _offPosVel[i], w, e, dt);
                    big = Mathf.Max(big, Mathf.Max(_offRot[i].sqrMagnitude, _offPos[i].sqrMagnitude * 100f));
                }
                if (big < 1e-6f) _active = false;   // under ~0.06 deg / 0.1 mm
            }

            for (int i = 0; i <= n; i++)
            {
                Quaternion o = _active ? Exp(_offRot[i]) * _raw[i] : _raw[i];
                Vector3 p = _active ? _rawPos[i] + _offPos[i] : _rawPos[i];
                if (velOk)
                {
                    _spin[i] = Vector3.ClampMagnitude(Log(o * Quaternion.Inverse(_out[i])) / dt, MaxSpin);
                    _vel[i] = Vector3.ClampMagnitude((p - _outPos[i]) / dt, MaxSpeed);
                }
                _out[i] = o; _outPos[i] = p;
            }
            if (_active)
            {
                for (int i = 0; i < n; i++) { bones[i].localRotation = _out[i]; bones[i].localPosition = _outPos[i]; }
                rootRot = _out[r]; rootPos = _outPos[r];
                _applied = true;
            }
            CopyRaw();
        }

        private void CopyRaw()
        {
            for (int i = 0; i <= _n; i++) { _rawPrev[i] = _raw[i]; _rawPrevPos[i] = _rawPos[i]; }
        }

        private void Allocate(int n)
        {
            _n = n;
            int m = n + 1;
            _raw = new Quaternion[m]; _rawPrev = new Quaternion[m]; _out = new Quaternion[m];
            _rawPos = new Vector3[m]; _rawPrevPos = new Vector3[m]; _outPos = new Vector3[m];
            _spin = new Vector3[m]; _vel = new Vector3[m];
            _offRot = new Vector3[m]; _offRotVel = new Vector3[m]; _offPos = new Vector3[m]; _offPosVel = new Vector3[m];
            _has = _active = _applied = _pending = _fixVel = false;
        }

        /// <summary>Critically damped spring towards zero, exact for any dt.</summary>
        private static void Decay(ref Vector3 x, ref Vector3 v, float w, float e, float dt)
        {
            Vector3 j1 = v + x * w;
            x = e * (x + j1 * dt);
            v = e * (v - j1 * (w * dt));
        }

        /// <summary>Rotation → rotation vector (axis × angle, radians), the short way round.</summary>
        private static Vector3 Log(Quaternion q)
        {
            if (q.w < 0f) { q.x = -q.x; q.y = -q.y; q.z = -q.z; q.w = -q.w; }
            Vector3 v = new(q.x, q.y, q.z);
            float s = v.magnitude;
            if (s < 1e-6f) return v * 2f;
            return v * (2f * Mathf.Atan2(s, q.w) / s);
        }

        private static Quaternion Exp(Vector3 v)
        {
            float a = v.magnitude;
            if (a < 1e-6f) return new Quaternion(v.x * 0.5f, v.y * 0.5f, v.z * 0.5f, 1f).normalized;
            float s = Mathf.Sin(a * 0.5f) / a;
            return new Quaternion(v.x * s, v.y * s, v.z * s, Mathf.Cos(a * 0.5f));
        }
    }
}
