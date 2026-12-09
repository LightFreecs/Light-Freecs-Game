using LightMMORPG.Combat;
using LightMMORPG.Player;
using UnityEngine;

namespace LightMMORPG.Cameras
{
    /// <summary>
    /// Third-person camera for the local owner. Follows the player's FishNet graphical object ("Graphics", smoothed), orbits
    /// with mouse / right stick / touch drag in free mode, pulls in on collision. In a duel (duel plane D1,
    /// <see cref="PlayerStats.DuelOpponent"/>) it is a true side view like a 2D fighter: at right angles to the line through
    /// both fighters, on the side it was nearer to when the duel started, framing both (further out as the gap grows), and it
    /// never leaves that view while the duel lasts. <see cref="DuelOpponent"/> / <see cref="AimDirection"/> are what combat
    /// aims with. Lives on the scene's Main Camera.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class ThirdPersonCamera : MonoBehaviour
    {
        public static ThirdPersonCamera Instance { get; private set; }

        // Close framing (owner, 2026-11-29: "get the camera closer ... make the characters feel bigger and more solid"):
        // near and at shoulder height with a longer lens, so the fighters fill the frame like the close shots of a DBZ exchange.
        [Header("Orbit")]
        public float distance = 3.6f;
        public float pivotHeight = 1.55f;
        public float shoulderOffset = 0.6f;
        public float minPitch = -35f, maxPitch = 70f;
        public float followSharpness = 18f;
        /// <summary>Base field of view (degrees) before the speed widening and impact punches.</summary>
        public float fieldOfView = 50f;
        [Header("Duel side view")]
        /// <summary>Closest the side camera comes (the fighters toe to toe).</summary>
        public float duelMinDistance = 3.3f;
        /// <summary>Furthest it backs off for a wide gap (the duel breaks at 20 m anyway).</summary>
        public float duelMaxDistance = 18f;
        /// <summary>Metres kept between each fighter and the screen edge.</summary>
        public float duelEdgeMargin = 0.8f;
        /// <summary>Where the framing centre sits between you (0) and the opponent (1).</summary>
        public float duelPivotShare = 0.5f;
        /// <summary>
        /// Height the side view centres on (the middle of the body), so the close framing (owner, 2026-12-08: the fighters felt
        /// small in a lot of empty space) keeps both feet and heads in.
        /// </summary>
        public float duelPivotHeight = 1.2f;
        /// <summary>Degrees the side camera looks down on the pair.</summary>
        public float duelPitch = 5f;
        /// <summary>How fast the camera swings to (and turns with) the side view.</summary>
        public float duelTurnSharpness = 6f;
        [Header("Collision")]
        public float collisionRadius = 0.3f;
        public float minDistance = 0.8f;
        public float Yaw => _yaw;
        public float Pitch => _pitch;
        /// <summary>The fighter the local player is dueling (the side view frames them), or null in free mode.</summary>
        public PlayerStats DuelOpponent => _stats != null ? _stats.DuelOpponent : null;
        public bool InDuel => DuelOpponent != null;

        private PlayerMotor _player;
        private PlayerStats _stats;
        private static float _shakeAmp, _shakeUntil, _shakeDuration = 0.1f;

        /// <summary>Camera shake (metres of jitter, seconds). Stronger calls override weaker ones.</summary>
        public static void Shake(float amplitude, float duration)
        {
            float remaining = Mathf.Max(0f, _shakeUntil - Time.time);
            float current = remaining > 0f ? _shakeAmp * remaining / _shakeDuration : 0f;
            if (amplitude < current) return;
            _shakeAmp = amplitude;
            _shakeDuration = Mathf.Max(0.01f, duration);
            _shakeUntil = Time.time + duration;
        }

        /// <summary>Shake scaled down by distance from the local player (beams, explosions).</summary>
        public static void ShakeNear(Vector3 worldPos, float amplitude, float duration)
        {
            if (Instance == null || Instance._player == null) return;
            float d = Vector3.Distance(Instance._player.transform.position, worldPos);
            float k = Mathf.Clamp01(1f - d / 25f);
            if (k > 0f) Shake(amplitude * k, duration);
        }
        private Transform _follow;
        private float _yaw, _pitch = 12f;
        private Vector3 _pivot;
        private float _currentDistance;
        private readonly RaycastHit[] _hits = new RaycastHit[16];
        private float _shoulder;
        // duel: the line through the fighters (flat), the side the camera sits on (flat, at right angles to it), whose duel it is
        private Vector3 _duelAxis = Vector3.right, _duelSide = Vector3.back;
        private PlayerStats _duelFramed;

        /// <summary>Unit vector the local player should aim along (chest → target, else camera forward).</summary>
        public Vector3 AimDirection
        {
            get
            {
                var opp = DuelOpponent;
                if (opp != null && _player != null)
                {
                    Vector3 d = TargetPoint(opp.transform) - (_player.transform.position + Vector3.up * 1.3f);
                    if (d.sqrMagnitude > 0.01f) return d.normalized;
                }
                return transform.forward;
            }
        }

        private void Awake()
        {
            Instance = this;
            _currentDistance = distance;
            PlayerMotor.CameraYawProvider = () => _yaw;
            // in a duel the motor runs left / right on screen along the line to the opponent, facing them
            PlayerMotor.DuelTargetProvider = () =>
            {
                var opp = DuelOpponent;
                return opp != null ? opp.transform.position : (Vector3?)null;
            };
            PlayerMotor.OnLocalPlayerStarted += Attach;
            if (PlayerMotor.Local != null) Attach(PlayerMotor.Local);
        }

        private void OnDestroy()
        {
            PlayerMotor.OnLocalPlayerStarted -= Attach;
            if (Instance == this) Instance = null;
        }

        public void Attach(PlayerMotor player)
        {
            _player = player;
            _stats = player.GetComponent<PlayerStats>();
            var gfx = player.transform.Find("Graphics");
            _follow = gfx != null ? gfx : player.transform;
            _yaw = player.transform.eulerAngles.y;
            _pivot = _follow.position + Vector3.up * pivotHeight;
            _shoulder = shoulderOffset;
            _duelFramed = null;
        }

        private void LateUpdate()
        {
            if (_player == null || _follow == null) return;
            var input = _player.Input;
            float dt = Time.deltaTime;

            Vector2 look = input != null ? input.Look : Vector2.zero;
            Vector3 self = _follow.position;
            Vector3 desiredPivot = self + Vector3.up * pivotHeight;
            float desiredDistance = distance;

            float wantShoulder = shoulderOffset;
            var opp = DuelOpponent;
            if (opp != null)
            {
                FrameDuel(opp, self, dt, ref desiredPivot, ref desiredDistance);
                wantShoulder = 0f;
            }
            else
            {
                _duelFramed = null;
                _yaw += look.x;
                _pitch = Mathf.Clamp(_pitch - look.y, minPitch, maxPitch);
            }
            _shoulder = Mathf.Lerp(_shoulder, wantShoulder, 1f - Mathf.Exp(-6f * dt));

            _pivot = Vector3.Lerp(_pivot, desiredPivot, 1f - Mathf.Exp(-followSharpness * dt));
            Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 origin = _pivot + rot * new Vector3(_shoulder, 0f, 0f);
            Vector3 back = rot * Vector3.back;

            float allowed = CollisionDistance(origin, back, desiredDistance);
            // pull in instantly, ease back out
            _currentDistance = allowed < _currentDistance ? allowed : Mathf.Lerp(_currentDistance, allowed, 1f - Mathf.Exp(-5f * dt));

            Vector3 shake = Vector3.zero;
            float shakeLeft = _shakeUntil - Time.time;
            if (shakeLeft > 0f)
            {
                float a = _shakeAmp * (shakeLeft / _shakeDuration);
                float t = Time.time * 38f;
                shake = rot * new Vector3((Mathf.PerlinNoise(t, 0.1f) - 0.5f) * 2f, (Mathf.PerlinNoise(0.7f, t) - 0.5f) * 2f, 0f) * a;
            }
            transform.SetPositionAndRotation(origin + back * _currentDistance + shake, rot);

            // field of view: widens with speed (dash, lunge, being sent flying) and punches in on big impacts
            if (_cam == null) TryGetComponent(out _cam);
            if (_cam != null)
            {
                _baseFov = fieldOfView;
                float fast = _player.IsDashing || _player.IsLunging ? 1f : Mathf.InverseLerp(10f, 26f, _player.Velocity.magnitude);
                _speedFov = Mathf.Lerp(_speedFov, fast * 8f, 1f - Mathf.Exp(-8f * dt));
                float p = Mathf.Clamp01((_punchUntil - Time.time) / _punchDuration);
                _cam.fieldOfView = _baseFov + _speedFov + _punchAmp * p * p;
            }
        }

        private Camera _cam;
        private float _baseFov, _speedFov;
        private static float _punchAmp, _punchUntil, _punchDuration = 0.1f;

        /// <summary>Field-of-view kick in degrees (negative = punch in on an impact), easing back over the duration.</summary>
        public static void Punch(float fovDelta, float duration)
        {
            if (Time.time < _punchUntil && Mathf.Abs(_punchAmp) > Mathf.Abs(fovDelta)) return;
            _punchAmp = fovDelta;
            _punchDuration = Mathf.Max(0.01f, duration);
            _punchUntil = Time.time + duration;
        }

        private float CollisionDistance(Vector3 origin, Vector3 dir, float maxDist)
        {
            int n = Physics.SphereCastNonAlloc(origin, collisionRadius, dir, _hits, maxDist, ~0, QueryTriggerInteraction.Ignore);
            float best = maxDist;
            for (int i = 0; i < n; i++)
            {
                var h = _hits[i];
                if (h.collider.GetComponentInParent<PlayerMotor>() != null) continue; // ignore players
                if (h.distance <= 0f) continue; // started inside
                best = Mathf.Min(best, h.distance);
            }
            return Mathf.Max(minDistance, best);
        }

        // ---------------- duel side view ----------------

        /// <summary>
        /// The side view: the camera looks at right angles across the duel axis, from the side it was nearer to when this duel
        /// started (kept through crossovers: the side is carried over frame to frame, never re-picked from the axis' sign), centred
        /// between the pair and backed off until both fit with a margin, across the screen and in height.
        /// </summary>
        private void FrameDuel(PlayerStats opp, Vector3 self, float dt, ref Vector3 desiredPivot, ref float desiredDistance)
        {
            Vector3 mine = self + Vector3.up * 1.3f;
            Vector3 theirs = TargetPoint(opp.transform);
            Vector3 axis = theirs - mine;
            axis.y = 0f;
            if (axis.sqrMagnitude > 0.09f) _duelAxis = axis.normalized;   // right on top of each other: keep the last line
            Vector3 n = Vector3.Cross(Vector3.up, _duelAxis);
            if (opp != _duelFramed)
            {
                Vector3 fromMid = transform.position - (mine + theirs) * 0.5f;
                _duelSide = Vector3.Dot(fromMid, n) >= 0f ? n : -n;
                _duelFramed = opp;
            }
            else _duelSide = Vector3.Dot(n, _duelSide) >= 0f ? n : -n;

            Vector3 fwd = -_duelSide;
            float k = 1f - Mathf.Exp(-duelTurnSharpness * dt);
            _yaw = Mathf.LerpAngle(_yaw, Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg, k);
            _pitch = Mathf.Lerp(_pitch, duelPitch, k);

            if (_cam == null) TryGetComponent(out _cam);
            float tanV = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
            float tanH = tanV * (_cam != null ? _cam.aspect : 16f / 9f);
            float gap = new Vector3(theirs.x - mine.x, 0f, theirs.z - mine.z).magnitude;
            float rise = Mathf.Abs(theirs.y - mine.y);
            float need = Mathf.Max((gap * 0.5f + duelEdgeMargin) / tanH, (rise * 0.5f + 1.3f) / tanV);
            desiredDistance = Mathf.Clamp(need, duelMinDistance, duelMaxDistance);
            desiredPivot = Vector3.Lerp(mine, theirs, duelPivotShare) + Vector3.up * (duelPivotHeight - 1.3f);
        }

        private static Vector3 TargetPoint(Transform t)
        {
            var gfx = t.Find("Graphics");
            return (gfx != null ? gfx.position : t.position) + Vector3.up * 1.3f;
        }
    }
}
