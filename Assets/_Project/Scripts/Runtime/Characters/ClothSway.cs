using UnityEngine;

namespace LightMMORPG.Characters
{
    /// <summary>
    /// The clothes' cloth effect (overhaul T7): the outfit's spring bones (<see cref="OutfitModels.ClothBone"/>: the sash's
    /// tails, the loose cloth of the pant legs) trail behind the animated pose and swing back to it. Each bone's tip is a
    /// damped particle pulled towards where the animation puts it, pulled down by gravity, kept at the bone's length and within
    /// a cone round the animated direction; the bone then turns towards it. Runs after the poses (animators at 200, the face at
    /// 300), at a fixed 120 Hz step so it behaves the same at any frame rate. Purely visual: nothing is synced.
    /// </summary>
    [DefaultExecutionOrder(250)]
    public sealed class ClothSway : MonoBehaviour
    {
        private const float Step = 1f / 120f;
        private const int MaxSteps = 6;
        /// <summary>A bone moving further than this in a frame (respawn, teleport) snaps instead of swinging.</summary>
        private const float SnapDistance = 0.75f;

        private Transform[] _bones;
        private Vector3[] _tipLocal;
        private OutfitModels.ClothBone[] _data;
        private Vector3[] _tip, _prev, _lastHead;
        private float _acc;
        private bool _started;

        /// <summary>Strength of the effect (0 = the clothes follow the pose exactly).</summary>
        public float Strength { get; set; } = 1f;

        /// <summary>The cloth bones (parents before children), their tips in their own space at the bind pose, and their spring data.</summary>
        public void Init(Transform[] bones, Vector3[] tipLocal, OutfitModels.ClothBone[] data)
        {
            _bones = bones;
            _tipLocal = tipLocal;
            _data = data;
            _tip = new Vector3[bones.Length];
            _prev = new Vector3[bones.Length];
            _lastHead = new Vector3[bones.Length];
            _started = false;
        }

        private void OnEnable() => _started = false;

        private void LateUpdate()
        {
            if (_bones == null) return;
            float dt = Time.deltaTime;
            int n = _bones.Length;
            // the animated pose: every cloth bone back to its bind rotation under its (posed) parent
            for (int i = 0; i < n; i++) _bones[i].localRotation = Quaternion.identity;
            if (!_started || dt <= 0f)
            {
                if (!_started) Snap();
                _started = true;
                return;
            }
            _acc = Mathf.Min(_acc + dt, Step * MaxSteps);
            int steps = 0;
            while (_acc >= Step) { _acc -= Step; steps++; }
            // the bones in order (a child's head follows its parent's swing)
            for (int i = 0; i < n; i++)
            {
                var t = _bones[i];
                Vector3 head = t.position;
                Vector3 target = t.TransformPoint(_tipLocal[i]);
                if ((head - _lastHead[i]).sqrMagnitude > SnapDistance * SnapDistance)
                {
                    _tip[i] = _prev[i] = target;
                    _lastHead[i] = head;
                    continue;
                }
                _lastHead[i] = head;
                var d = _data[i];
                Vector3 p = _tip[i], prev = _prev[i];
                float keep = Mathf.Exp(-d.Damping * Step), pull = 1f - Mathf.Exp(-d.Stiffness * Step);
                Vector3 g = Vector3.down * (d.Gravity * Step * Step);
                for (int s = 0; s < steps; s++)
                {
                    Vector3 v = (p - prev) * keep;
                    prev = p;
                    p += v + g;
                    p = Vector3.Lerp(p, target, pull);
                }
                // keep the bone's length and stay within the cone round the animated direction
                Vector3 want = target - head;
                float len = want.magnitude;
                if (len < 1e-5f) continue;
                Vector3 dir = p - head;
                if (dir.sqrMagnitude < 1e-10f) dir = want;
                float max = d.MaxAngle * Strength;
                float angle = Vector3.Angle(want, dir);
                if (angle > max) dir = Vector3.Slerp(want / len, dir.normalized, max / angle);
                dir = dir.normalized * len;
                p = head + dir;
                _tip[i] = p;
                _prev[i] = prev;
                t.rotation = Quaternion.FromToRotation(want, dir) * t.rotation;
            }
        }

        /// <summary>Puts every tip where the pose has it (no swing).</summary>
        public void Snap()
        {
            if (_bones == null) return;
            for (int i = 0; i < _bones.Length; i++)
            {
                _bones[i].localRotation = Quaternion.identity;
                _tip[i] = _prev[i] = _bones[i].TransformPoint(_tipLocal[i]);
                _lastHead[i] = _bones[i].position;
            }
            _acc = 0f;
        }
    }
}
