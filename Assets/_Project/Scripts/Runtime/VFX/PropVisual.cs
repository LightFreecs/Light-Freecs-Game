using LightMMORPG.Characters;
using LightMMORPG.Config;
using UnityEngine;

namespace LightMMORPG.VFX
{
    /// <summary>
    /// A battle item's prop in the left fist while it's used (overhaul T6: the Stamina Draught's flask), shown between two times. The
    /// mesh is baked in Blender (tools/prop_blender.py -> Resources/Props/&lt;name&gt;.bytes) in the fist's frame: z = out of the thumb side
    /// (the flask's neck), tipped 0.35 along the forearm, the same hold as <see cref="SwordVisual"/>'s blade but in the left hand, so the
    /// keyed drink (Technique.drink) tips the neck to the mouth. Built from the bind pose, it rides the fist's roll and the wrist.
    /// </summary>
    public sealed class PropVisual : MonoBehaviour
    {
        private Transform _root;
        private string _model, _built;
        private float _from, _to = -1f;

        public static PropVisual For(Component fighter) =>
            fighter.TryGetComponent(out PropVisual v) ? v : fighter.gameObject.AddComponent<PropVisual>();

        /// <summary>Show this prop from <paramref name="from"/> to <paramref name="to"/> (Time.time).</summary>
        public void Show(string model, float from, float to)
        {
            _model = model;
            _from = from;
            _to = to;
        }

        public void Hide() => _to = -1f;

        private void Build()
        {
            if (_root != null && _built == _model) return;
            if (_root != null) Destroy(_root.gameObject);
            _root = null;
            _built = _model;
            var rig = GetComponentInChildren<CharacterRig>();
            Transform hand = rig != null ? rig[CharacterBone.LeftHand] : null;
            var mesh = string.IsNullOrEmpty(_model) ? null : BakedMesh.Load("Props", _model);
            if (hand == null || mesh == null) return;
            Vector3 fore = rig.BindLocal(CharacterBone.LeftHand);
            float forearm = Mathf.Max(0.12f, fore.magnitude);
            fore /= forearm;
            Vector3 up = Vector3.ProjectOnPlane(rig.BindLocal(CharacterBone.LeftThumbProximal), fore);
            if (up.sqrMagnitude < 1e-8f) up = Vector3.ProjectOnPlane(Vector3.forward, fore);
            Vector3 axis = (up.normalized + fore * 0.35f).normalized;
            _root = new GameObject("Prop").transform;
            _root.SetParent(hand, false);
            _root.localPosition = fore * (forearm * 0.25f);
            _root.localRotation = Quaternion.LookRotation(axis, fore);
            mesh.Spawn(_root, forearm / 0.27f, GameConfig.Load().fighterBodyMaterial);
        }

        private void LateUpdate()
        {
            float now = Time.time;
            bool on = now >= _from && now <= _to;
            if (on && (_root == null || _built != _model)) Build();   // the rig may have been rebuilt (customisation)
            if (_root != null && _root.gameObject.activeSelf != on) _root.gameObject.SetActive(on);
        }
    }
}
