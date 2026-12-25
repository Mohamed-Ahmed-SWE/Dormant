using System.Collections;
using UnityEngine;

namespace Dormant.Story
{
    /// <summary>
    /// In the First Nightmare the player is a temple slave, not an armoured knight: this hides the player's own body
    /// (keeping the sword and its effects) and shows the slave model instead, copying the player's animated pose onto it
    /// every frame (HumanPoseHandler), so every move, attack and roll still plays. It can also take over for a moment to
    /// play a story clip of its own (a stumble when whipped), and binds the wrists together while chained.
    /// </summary>
    [DefaultExecutionOrder(150)]
    public sealed class PlayerSlaveVisual : MonoBehaviour
    {
        public static PlayerSlaveVisual Instance { get; private set; }

        Animator _source, _anim;
        HumanPoseHandler _from, _to;
        HumanPose _pose;
        GameObject _body;
        Renderer[] _hidden;
        public ChainedHands Hands { get; private set; }
        bool _override;

        public Transform Body => _body != null ? _body.transform : null;

        public static PlayerSlaveVisual Attach(Transform player)
        {
            if (Instance != null) return Instance;
            var src = player.GetComponentInChildren<Animator>();
            if (src == null || !src.isHuman || StoryAssets.I == null) return null;
            var v = src.gameObject.AddComponent<PlayerSlaveVisual>();
            v.Init(src);
            return v;
        }

        void Init(Animator src)
        {
            Instance = this;
            _source = src;
            _body = Instantiate(StoryAssets.I.heroModel != null ? StoryAssets.I.heroModel : StoryAssets.I.slaveModel, src.transform.position, src.transform.rotation, src.transform.parent);
            _body.name = "SlaveBody";
            foreach (var c in _body.GetComponentsInChildren<Collider>()) Destroy(c);
            _anim = _body.GetComponent<Animator>();
            if (_anim == null) _anim = _body.AddComponent<Animator>();
            _anim.runtimeAnimatorController = StoryAssets.I.humanoid;
            _anim.applyRootMotion = false;
            _anim.enabled = false;
            _from = new HumanPoseHandler(_source.avatar, _source.transform);
            _to = new HumanPoseHandler(_anim.avatar, _body.transform);
            Hands = _body.AddComponent<ChainedHands>();
            Hands.Bind(_anim);
            Hands.chained = false;

            // hide the knight's body, keep the sword and its trail / sparks (they are built at runtime by SwordRig)
            var list = new System.Collections.Generic.List<Renderer>();
            foreach (var smr in _source.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            { if (smr.enabled) { smr.enabled = false; list.Add(smr); } }
            _hidden = list.ToArray();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_hidden != null) foreach (var r in _hidden) if (r != null) r.enabled = true;
            if (_body != null) Destroy(_body);
            _from?.Dispose(); _to?.Dispose();
        }

        Transform _sword; bool _swordShown = true, _swordLatched;

        /// <summary>A chained slave on the march has no sword in his hand: hide it until the story hands it to him.</summary>
        void UpdateSwordVisibility()
        {
            if (_sword == null)
            {
                var rig = _source.GetComponentInParent<Dormant.Player.SwordRig>();
                if (rig != null) _sword = rig.transform.Find("Sword");
                if (_sword == null) return;
            }
            // the sword stays out of sight on the march only; it appears the moment he swings or when the story arrives at the monsters, then stays
            if (!_swordLatched)
            {
                var cb = _source.GetComponentInParent<Dormant.Player.PlayerCombat>();
                bool attacking = cb != null && cb.IsBusy;
                if (attacking || StoryDirector.Instance == null || StoryDirector.Instance.CurrentAct > 1) _swordLatched = true;
            }
            bool show = _swordLatched;
            if (show == _swordShown) return;
            _swordShown = show;
            foreach (var r in _sword.GetComponentsInChildren<Renderer>(true)) r.enabled = show;
        }

        void LateUpdate()
        {
            if (_body == null || _source == null) return;
            UpdateSwordVisibility();
            _body.transform.SetPositionAndRotation(_source.transform.position, _source.transform.rotation);
            if (_override) return;
            _from.GetHumanPose(ref _pose);
            _to.SetHumanPose(ref _pose);
            Align();
            StickSwordToVisibleHand();
        }

        Transform _sHand, _tHand, _tKnuckle;
        /// <summary>The sword is built around the (hidden) knight's hand; move it into the visible hero's hand, keeping the blade's aim.</summary>
        void StickSwordToVisibleHand()
        {
            if (_sword == null) return;
            if (_sHand == null) { _sHand = _source.GetBoneTransform(HumanBodyBones.RightHand); _tHand = _anim.GetBoneTransform(HumanBodyBones.RightHand); if (_sHand == null || _tHand == null) return; }
            _sword.localScale = Vector3.one * 0.78f;   // a slave's blade: shorter than the knight's, in proportion to the thinner hero
            // The two rigs' hand bones point different ways, so a hand-local rotation turned the blade back through his body.
            // SwordRig has already aimed the blade in world space (that is also the path that hits): keep that aim, move only the grip.
            if (_tKnuckle == null) _tKnuckle = _anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            Vector3 palm = _tKnuckle != null ? Vector3.Lerp(_tHand.position, _tKnuckle.position, 0.8f) : _tHand.position;
            _sword.position = palm;
        }

        Transform _sh, _sHead, _sL, _sR, _th, _tHead, _tL, _tR;
        Transform[] _sFeet, _tFeet;

        static float LowestY(Transform[] t) { float m = float.MaxValue; foreach (var x in t) if (x != null && x.position.y < m) m = x.position.y; return m; }

        /// <summary>
        /// SetHumanPose places the limbs right but not the body as a whole (its body position is not in the space we need),
        /// so turn and move the slave's root until its hips frame matches the player's.
        /// </summary>
        void Align()
        {
            if (_sh == null)
            {
                _sh = _source.GetBoneTransform(HumanBodyBones.Hips); _sHead = _source.GetBoneTransform(HumanBodyBones.Head);
                _sL = _source.GetBoneTransform(HumanBodyBones.LeftUpperLeg); _sR = _source.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                _th = _anim.GetBoneTransform(HumanBodyBones.Hips); _tHead = _anim.GetBoneTransform(HumanBodyBones.Head);
                _tL = _anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg); _tR = _anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                if (_sh == null || _th == null || _sHead == null || _tHead == null || _sL == null || _tL == null) { _sh = null; return; }
            }
            Quaternion fs = Frame(_sh, _sHead, _sL, _sR), ft = Frame(_th, _tHead, _tL, _tR);
            var root = _body.transform;
            root.rotation = fs * Quaternion.Inverse(ft) * root.rotation;
            root.position += _sh.position - _th.position;
            // the new hero's legs are not the knight's length: matching the hips alone leaves him hovering (or sunk). Put his feet on the same ground as the knight's.
            if (_sFeet == null)
            {
                _sFeet = new[] { _source.GetBoneTransform(HumanBodyBones.LeftFoot), _source.GetBoneTransform(HumanBodyBones.RightFoot), _source.GetBoneTransform(HumanBodyBones.LeftToes), _source.GetBoneTransform(HumanBodyBones.RightToes) };
                _tFeet = new[] { _anim.GetBoneTransform(HumanBodyBones.LeftFoot), _anim.GetBoneTransform(HumanBodyBones.RightFoot), _anim.GetBoneTransform(HumanBodyBones.LeftToes), _anim.GetBoneTransform(HumanBodyBones.RightToes) };
            }
            float dy = LowestY(_sFeet) - LowestY(_tFeet);
            if (Mathf.Abs(dy) < 1.0f) root.position += Vector3.up * dy;
        }

        static Quaternion Frame(Transform hips, Transform head, Transform l, Transform r)
        {
            Vector3 up = (head.position - hips.position).normalized;
            Vector3 right = r.position - l.position;
            Vector3 fwd = Vector3.Cross(right, up);
            if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
            return Quaternion.LookRotation(fwd.normalized, up);
        }

        /// <summary>Plays one of the story clips on the slave body (Hit, Death...), then goes back to copying the player.</summary>
        public void Act(string state, float seconds = -1f)
        {
            StopAllCoroutines();
            StartCoroutine(ActRoutine(state, seconds));
        }

        IEnumerator ActRoutine(string state, float seconds)
        {
            _override = true;
            _anim.enabled = true;
            _anim.Play(state, 0, 0f);
            yield return null;
            float len = seconds > 0f ? seconds : _anim.GetCurrentAnimatorStateInfo(0).length;
            yield return new WaitForSeconds(Mathf.Max(0.2f, len));
            _anim.enabled = false;
            _override = false;
        }
    }
}
