using StarterAssets;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Dormant.Player
{
    /// <summary>
    /// Makes moving feel quicker and gives sprinting real weight:
    ///  - the default move speed is a brisk jog instead of the slow Starter Assets walk,
    ///  - holding Left Ctrl (or Left Shift, which already sprints) runs,
    ///  - while running the camera widens its field of view and pulls back a little, and the body leans into the run.
    /// It attaches itself to every player with a ThirdPersonController, so no scene or prefab edit is needed.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    public class PlayerRunFeel : MonoBehaviour
    {
        [Header("Speed")]
        [SerializeField] float jogSpeed = 3.4f;
        [SerializeField] float sprintSpeed = 6f;

        [Header("Camera")]
        [SerializeField] float fovKick = 14f;
        [SerializeField] float pullBack = 0.8f;

        [Header("Body lean (degrees at full sprint)")]
        [SerializeField] float leanDegrees = 14f;

        ThirdPersonController _tpc;
        StarterAssetsInputs _input;
        PlayerCombat _combat;
        Animator _anim;
        CinemachineCamera _vcam;
        CinemachineThirdPersonFollow _follow;
        Transform _spine, _chest, _head;
        float _baseFov, _baseDistance, _t, _punch;
        bool _ctrlSprint;
        PlayerLockOn _lock; float _side; Vector3 _baseShoulder;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded += (_, __) => AttachAll();
            AttachAll();
        }

        static void AttachAll()
        {
            foreach (var tpc in FindObjectsByType<ThirdPersonController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (tpc.GetComponent<PlayerRunFeel>() == null) tpc.gameObject.AddComponent<PlayerRunFeel>();
                // PlayerDodgeFeel (procedural dodge pose) is parked: it did not look right. See Docs/TODO.md.
            }
        }

        void Awake()
        {
            _tpc = GetComponent<ThirdPersonController>();
            _input = GetComponent<StarterAssetsInputs>();
            _combat = GetComponent<PlayerCombat>();
            _anim = GetComponent<Animator>();

            if (_tpc.MoveSpeed < jogSpeed) _tpc.MoveSpeed = jogSpeed;
            if (_tpc.SprintSpeed < sprintSpeed) _tpc.SprintSpeed = sprintSpeed;

            // snappier jump: a bit higher, heavier fall, and no long wait between jumps
            _tpc.JumpHeight = Mathf.Max(_tpc.JumpHeight, 1.5f);
            _tpc.Gravity = Mathf.Min(_tpc.Gravity, -24f);
            _tpc.JumpTimeout = Mathf.Min(_tpc.JumpTimeout, 0.1f);

            if (_anim != null)
            {
                _anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;   // the lean is re-applied every frame on top of a fresh pose
                if (_anim.isHuman)
                {
                    _spine = _anim.GetBoneTransform(HumanBodyBones.Spine);
                    _chest = _anim.GetBoneTransform(HumanBodyBones.Chest);
                    _head = _anim.GetBoneTransform(HumanBodyBones.Head);
                }
            }

            _vcam = transform.root.GetComponentInChildren<CinemachineCamera>(true);
            if (_vcam != null)
            {
                _baseFov = _vcam.Lens.FieldOfView;
                _follow = _vcam.GetComponent<CinemachineThirdPersonFollow>();
                if (_follow != null) { _baseDistance = _follow.CameraDistance; _baseShoulder = _follow.ShoulderOffset; }
            }
        }

        ShadowArts _arts; float _wide;

        void Update()
        {
            if (_input == null) return;

            // Left Ctrl = hold to run. Shift keeps its own behaviour (tap = roll, hold = run), handled elsewhere.
            var kb = Keyboard.current;
            bool exhausted = _combat != null && _combat.Exhausted;
            bool ctrl = kb != null && kb.leftCtrlKey.isPressed && !exhausted;
            if (ctrl)
            {
                _input.sprint = true;
                _ctrlSprint = true;
            }
            else if (_ctrlSprint)
            {
                _ctrlSprint = false;
                _input.sprint = kb != null && kb.leftShiftKey.isPressed && !exhausted;
            }

            bool running = _input.sprint && _input.move.sqrMagnitude > 0.01f && !_tpc.ControlLocked;
            float target = 0f;
            if (running)
            {
                var v = _tpc.GetComponent<CharacterController>().velocity;
                float speed = new Vector2(v.x, v.z).magnitude;
                target = Mathf.InverseLerp(_tpc.MoveSpeed + 0.3f, _tpc.SprintSpeed, speed);
            }
            _t = Mathf.Lerp(_t, target, 1f - Mathf.Exp(-7f * Time.deltaTime));

            // a short camera punch while dodging
            bool dodging = _combat != null && _combat.CurrentState == PlayerCombat.State.Rolling;
            _punch = Mathf.Lerp(_punch, dodging ? 1f : 0f, 1f - Mathf.Exp(-12f * Time.deltaTime));

            if (_vcam != null)
            {
                var lens = _vcam.Lens;
                lens.FieldOfView = Dormant.Core.GameSettings.Fov + fovKick * _t + 7f * _punch;   // base FOV comes from Settings
                _vcam.Lens = lens;
            }
            if (_follow != null)
            {
                // the hero stands left of the middle, so what he faces (and the mark on it) is beside him, never behind his back; further over while locked on
                if (_lock == null) _lock = GetComponent<PlayerLockOn>();
                _side = Mathf.Lerp(_side, _lock != null && _lock.Current != null ? 1f : 0f, 1f - Mathf.Exp(-5f * Time.deltaTime));
                // close enough to feel the blows; the eye steps back for a giant and while he flies
                if (_arts == null) _arts = GetComponent<ShadowArts>();
                float far = Mathf.Min(_baseDistance, 5.2f); var foe = _lock != null && _lock.Current != null ? _lock.Current.GetComponent<CharacterController>() : null;
                if (foe != null && foe.height * foe.transform.lossyScale.y > 2.6f || _arts != null && _arts.Flying) far = Mathf.Max(far, 7f);
                _wide = Mathf.Lerp(_wide <= 0f ? far : _wide, far, 1f - Mathf.Exp(-4f * Time.deltaTime));
                _follow.CameraDistance = _wide + pullBack * _t;
                _follow.CameraSide = 1f;
                _follow.ShoulderOffset = new Vector3(Mathf.Lerp(0.85f, 1.25f, _side), _baseShoulder.y + 0.25f * _side, _baseShoulder.z);
            }
        }

        void LateUpdate()
        {
            if (_t < 0.005f || _tpc.ControlLocked) return;     // dodges and attacks pose the body themselves
            float a = leanDegrees * _t;
            Vector3 axis = transform.right;                  // pitch forward around the body's own right axis, any rig
            Lean(_spine, axis, a * 0.55f);
            Lean(_chest, axis, a * 0.45f);
            Lean(_head, axis, -a * 0.4f);                    // keep the eyes up instead of staring at the ground
        }

        static void Lean(Transform bone, Vector3 axis, float degrees)
        {
            if (bone != null) bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;
        }
    }
}
