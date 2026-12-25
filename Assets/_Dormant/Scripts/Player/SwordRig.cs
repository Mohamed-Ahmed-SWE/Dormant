using System;
using UnityEngine;

namespace Dormant.Player
{
    /// <summary>
    /// Procedural sword and attack animation for a humanoid with no attack clips.
    ///
    /// Every LateUpdate (after the Animator has posed the body):
    ///   1. The torso twists into the swing.
    ///   2. A keyframed "sword path" (grip position + blade direction, in character space) is evaluated.
    ///   3. The right arm is bent with two-bone IK so the hand reaches the grip, elbow pointing out/down.
    ///   4. The sword mesh is placed in the hand along the blade direction.
    /// Out of combat the sword simply follows the hand. During a roll the whole body flips forward.
    ///
    /// The blade's base/tip positions (this frame and last) are used by PlayerCombat for hit detection.
    /// Tune the swing keyframes in BuildSwings() — positions are metres in character space
    /// (x = right, y = up, z = forward, feet at 0).
    /// </summary>
    [RequireComponent(typeof(PlayerCombat))]
    public class SwordRig : MonoBehaviour
    {
        [Header("Sword")]
        [SerializeField] float bladeLength = 1.0f;
        [SerializeField] Color steel = new Color(0.78f, 0.8f, 0.85f);
        [SerializeField] Color gripColor = new Color(0.22f, 0.14f, 0.09f);
        [SerializeField] Color guardColor = new Color(0.35f, 0.33f, 0.3f);
        [Tooltip("Idle blade direction in character space")]
        [SerializeField] Vector3 idleBlade = new Vector3(0.2f, -0.75f, 0.65f);

        [Header("Grip (in the hand bone's own space)")]
        [Tooltip("Where the grip sits, in hand-bone local units (fingers point along +X on this rig)")]
        [SerializeField] Vector3 gripOffset = new Vector3(0.0153f, 0.004f, -0.0013f);
        [Tooltip("Hand-local direction the blade leaves the fist (index-finger side)")]
        [SerializeField] Vector3 bladeAxisLocal = new Vector3(0f, 0f, -1f);
        [Tooltip("Hand-local direction the cutting edge faces (toward the knuckles)")]
        [SerializeField] Vector3 edgeAxisLocal = new Vector3(1f, 0f, 0f);
        [Tooltip("How far each finger joint bends around the grip (degrees)")]
        [SerializeField] float fingerCurl = 70f;
        [Tooltip("Finger-local axis the joints bend around")]
        [SerializeField] Vector3 curlAxisLocal = new Vector3(0f, 0f, 1f);

        [Header("Feel")]
        [SerializeField] float maxTwist = 35f;
        [SerializeField] Color trailColor = new Color(0.85f, 0.92f, 1f, 0.75f);
        [SerializeField] Color sparkColor = new Color(1f, 0.85f, 0.5f, 1f);

        public bool HasBlade => _sword != null;
        public Vector3 BladeBase { get; private set; }
        public Vector3 BladeTip { get; private set; }
        public Vector3 PreviousBladeBase { get; private set; }
        public Vector3 PreviousBladeTip { get; private set; }

        struct Key
        {
            public float t; public Vector3 grip; public Vector3 blade; public float twist;
            public Key(float t, Vector3 grip, Vector3 blade, float twist) { this.t = t; this.grip = grip; this.blade = blade.normalized; this.twist = twist; }
        }

        PlayerCombat _combat;
        PlayerInventory _inventory;
        Animator _anim;
        Transform _upperArm, _lowerArm, _hand, _spine, _chest, _bodyRoot;
        Vector3 _bodyRootLocalPos;
        Quaternion _bodyRootLocalRot;
        Vector3 _bodyRootLocalScale = Vector3.one;
        Transform _sword, _trailTip;
        TrailRenderer _trail;
        ParticleSystem _sparks;
        Key[][] _swings;
        Transform[] _fingers;
        Quaternion[] _fingerRest;
        bool _hadPrevious;

        // ---------------------------------------------------------------------

        void Awake()
        {
            _combat = GetComponent<PlayerCombat>();
            _anim = GetComponent<Animator>();
            if (_anim != null && _anim.isHuman)
            {
                _upperArm = _anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
                _lowerArm = _anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
                _hand = _anim.GetBoneTransform(HumanBodyBones.RightHand);
                _spine = _anim.GetBoneTransform(HumanBodyBones.Spine);
                _chest = _anim.GetBoneTransform(HumanBodyBones.UpperChest) ?? _anim.GetBoneTransform(HumanBodyBones.Chest);
                var fingerBones = new[]
                {
                    HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal,
                    HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal,
                    HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal,
                    HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal,
                };
                var found = new System.Collections.Generic.List<Transform>();
                foreach (var fb in fingerBones) { var ft = _anim.GetBoneTransform(fb); if (ft != null) found.Add(ft); }
                _fingers = found.ToArray();
                _fingerRest = new Quaternion[_fingers.Length];
                for (int i = 0; i < _fingers.Length; i++) _fingerRest[i] = _fingers[i].localRotation;

                var hips = _anim.GetBoneTransform(HumanBodyBones.Hips);
                _bodyRoot = hips != null ? hips.parent : null;
                if (_bodyRoot == transform) _bodyRoot = null;
            }
            if (_bodyRoot != null)
            {
                _bodyRootLocalPos = _bodyRoot.localPosition;
                _bodyRootLocalRot = _bodyRoot.localRotation;
                _bodyRootLocalScale = _bodyRoot.localScale;
            }
            BuildSwings();
            BuildSword();
            BuildSparks();
            _combat.HitLanded += OnHitLanded;
        }

        void OnDestroy()
        {
            if (_combat != null) _combat.HitLanded -= OnHitLanded;
        }

        // Swing paths. grip = hand position, blade = direction the blade points. Character space.
        void BuildSwings()
        {
            _swings = new[]
            {
                // 1: horizontal slash, right -> left
                new[]
                {
                    new Key(0.00f, new Vector3(0.30f, 1.05f, 0.25f), new Vector3(0.3f, -0.4f, 0.85f), 0f),
                    new Key(0.22f, new Vector3(0.55f, 1.30f, -0.05f), new Vector3(0.75f, 0.25f, -0.6f), -maxTwist),
                    new Key(0.42f, new Vector3(0.10f, 1.15f, 0.60f), new Vector3(0.05f, 0.0f, 1f), 0f),
                    new Key(0.62f, new Vector3(-0.40f, 1.05f, 0.40f), new Vector3(-0.95f, -0.1f, 0.25f), maxTwist),
                    new Key(1.00f, new Vector3(0.30f, 1.05f, 0.25f), new Vector3(0.3f, -0.4f, 0.85f), 0f),
                },
                // 2: backhand slash, left -> right
                new[]
                {
                    new Key(0.00f, new Vector3(-0.35f, 1.05f, 0.40f), new Vector3(-0.9f, -0.1f, 0.3f), maxTwist * 0.8f),
                    new Key(0.22f, new Vector3(-0.40f, 1.35f, 0.15f), new Vector3(-0.8f, 0.35f, -0.45f), maxTwist),
                    new Key(0.42f, new Vector3(0.10f, 1.18f, 0.62f), new Vector3(0.05f, 0.05f, 1f), 0f),
                    new Key(0.64f, new Vector3(0.55f, 1.05f, 0.30f), new Vector3(0.95f, -0.15f, 0.15f), -maxTwist),
                    new Key(1.00f, new Vector3(0.30f, 1.05f, 0.25f), new Vector3(0.3f, -0.4f, 0.85f), 0f),
                },
                // 3: overhead chop
                new[]
                {
                    new Key(0.00f, new Vector3(0.30f, 1.05f, 0.25f), new Vector3(0.3f, -0.4f, 0.85f), 0f),
                    new Key(0.30f, new Vector3(0.20f, 1.80f, 0.05f), new Vector3(0.05f, 0.85f, -0.5f), -maxTwist * 0.4f),
                    new Key(0.50f, new Vector3(0.10f, 1.30f, 0.60f), new Vector3(0.0f, 0.1f, 1f), 0f),
                    new Key(0.66f, new Vector3(0.08f, 0.85f, 0.55f), new Vector3(0.0f, -0.75f, 0.65f), maxTwist * 0.2f),
                    new Key(1.00f, new Vector3(0.30f, 1.05f, 0.25f), new Vector3(0.3f, -0.4f, 0.85f), 0f),
                },
            };
        }

        // ---------------------------------------------------------------------
        // Per frame
        // ---------------------------------------------------------------------

        void LateUpdate()
        {
            if (_sword == null || _combat == null) return;
            if (_swings == null) BuildSwings();   // e.g. after a script reload while the game is running

            PinHipsToCapsule();
            ApplyRollPose(out Quaternion bodyRoll);

            // the blade only exists in the hand once a sword has been found and equipped
            if (_inventory == null) _inventory = GetComponent<PlayerInventory>();
            bool armed = _inventory == null || _inventory.HasWeapon;
            if (_sword.gameObject.activeSelf != armed) _sword.gameObject.SetActive(armed);
            if (!armed) { _trail.emitting = false; return; }

            CurlFingers();

            if (_combat.CurrentState == PlayerCombat.State.Attacking && _hand != null)
            {
                float p = _combat.StateProgress;
                Evaluate(_swings[Mathf.Clamp(_combat.ComboIndex, 0, _swings.Length - 1)], p, out var g, out var b, out float twist);
                float weight = Mathf.Clamp01(p / 0.12f) * Mathf.Clamp01((1f - p) / 0.15f);

                // the whole swing is bent around the shoulder toward where the blow is aimed: up at something tall, down at something low
                if (Mathf.Abs(_combat.SwingPitch) > 0.1f)
                {
                    var tilt = Quaternion.AngleAxis(-_combat.SwingPitch, Vector3.right); var pivot = new Vector3(0.15f, 1.3f, 0f);
                    g = pivot + tilt * (g - pivot); b = tilt * b;
                    ApplyLean(-_combat.SwingPitch * 0.35f * weight);
                }
                ApplyTwist(twist * weight);
                Vector3 targetGrip = transform.TransformPoint(g);
                Vector3 bladeDir = transform.TransformDirection(b).normalized;
                Quaternion handStart = _hand.rotation;

                // pass 1: reach the grip point, turn the wrist so the blade points the right way
                SolveArm(targetGrip, weight);
                AimHand(bladeDir, handStart, weight);
                // pass 2: the grip sits a little beyond the wrist — move the wrist so the grip lands on target
                Vector3 correction = targetGrip - _hand.TransformPoint(gripOffset);
                SolveArm(_hand.position + correction * weight, 1f);
                AimHand(bladeDir, handStart, weight);
            }
            else if (_hand != null)
            {
                // out of combat: hold the sword low, pointing forward and down, away from the legs
                AimHand(bodyRoll * transform.TransformDirection(idleBlade.normalized), _hand.rotation, 1f);
            }

            PlaceSwordInHand(bodyRoll);

            PreviousBladeBase = _hadPrevious ? BladeBase : _sword.TransformPoint(0f, 0f, 0.1f);
            PreviousBladeTip = _hadPrevious ? BladeTip : _sword.TransformPoint(0f, 0f, 0.1f + bladeLength);
            BladeBase = _sword.TransformPoint(0f, 0f, 0.1f);
            BladeTip = _sword.TransformPoint(0f, 0f, 0.1f + bladeLength);
            _hadPrevious = true;

            bool trailOn = _combat.CurrentState == PlayerCombat.State.Attacking &&
                           _combat.StateProgress > 0.2f && _combat.StateProgress < 0.75f;
            _trail.emitting = trailOn;
        }

        /// <summary>
        /// While true (set by PlayerMoveset during a dodge or a special move) the hips keep their sideways/forward place over the
        /// capsule. Mixamo dodge and kick clips carry the body a metre forward inside the pose and then pull it back, which looked
        /// like the character stepping back and snapping to standing; the capsule already travels, so the clip only animates the body.
        /// </summary>
        public bool PinHips { get; set; }
        Transform _hipsBone;
        bool _pinCaptured;
        Vector3 _pinLocal;

        void PinHipsToCapsule()
        {
            if (!PinHips) { _pinCaptured = false; return; }
            if (_hipsBone == null && _anim != null && _anim.isHuman) _hipsBone = _anim.GetBoneTransform(HumanBodyBones.Hips);
            if (_hipsBone == null) return;
            Vector3 local = transform.InverseTransformPoint(_hipsBone.position);
            if (!_pinCaptured) { _pinLocal = local; _pinCaptured = true; return; }
            local.x = _pinLocal.x;
            local.z = _pinLocal.z;
            _hipsBone.position = transform.TransformPoint(local);
        }

        /// <summary>Puts the sword in the fist: grip at the palm, blade leaving the index-finger side.</summary>
        void PlaceSwordInHand(Quaternion bodyRoll)
        {
            if (_hand == null)
            {
                Vector3 b = bodyRoll * transform.TransformDirection(idleBlade.normalized);
                _sword.SetPositionAndRotation(transform.TransformPoint(0.3f, 1f, 0.3f), Quaternion.LookRotation(b, transform.up));
                return;
            }
            Vector3 fwd = _hand.TransformDirection(bladeAxisLocal).normalized;
            Vector3 edge = _hand.TransformDirection(edgeAxisLocal).normalized;
            Vector3 up = Vector3.Cross(fwd, edge);
            if (up.sqrMagnitude < 1e-4f) up = transform.up;
            _sword.SetPositionAndRotation(_hand.TransformPoint(gripOffset), Quaternion.LookRotation(fwd, up));
        }

        /// <summary>Turns the wrist so the blade axis points along <paramref name="bladeDir"/>.</summary>
        void AimHand(Vector3 bladeDir, Quaternion handStart, float weight)
        {
            Vector3 current = _hand.TransformDirection(bladeAxisLocal);
            Quaternion aimed = Quaternion.FromToRotation(current, bladeDir) * _hand.rotation;
            _hand.rotation = Quaternion.Slerp(handStart, aimed, weight);
        }

        void CurlFingers()
        {
            if (_fingers == null) return;
            Quaternion bend = Quaternion.AngleAxis(fingerCurl, curlAxisLocal);
            for (int i = 0; i < _fingers.Length; i++)
                _fingers[i].localRotation = _fingerRest[i] * bend;
        }

        static void Evaluate(Key[] keys, float p, out Vector3 grip, out Vector3 blade, out float twist)
        {
            int i = 0;
            while (i < keys.Length - 2 && p > keys[i + 1].t) i++;
            var a = keys[i];
            var b = keys[i + 1];
            float u = Mathf.InverseLerp(a.t, b.t, p);
            u = u * u * (3f - 2f * u); // smoothstep
            grip = Vector3.Lerp(a.grip, b.grip, u);
            blade = Vector3.Slerp(a.blade, b.blade, u);
            twist = Mathf.Lerp(a.twist, b.twist, u);
        }

        /// <summary>The body goes with the blow: back for a high one, forward for a low one.</summary>
        void ApplyLean(float degrees)
        {
            if (_spine != null) _spine.rotation = Quaternion.AngleAxis(degrees * 0.5f, transform.right) * _spine.rotation;
            if (_chest != null) _chest.rotation = Quaternion.AngleAxis(degrees * 0.5f, transform.right) * _chest.rotation;
        }

        void ApplyTwist(float degrees)
        {
            if (Mathf.Abs(degrees) < 0.01f) return;
            if (_spine != null) _spine.rotation = Quaternion.AngleAxis(degrees * 0.4f, transform.up) * _spine.rotation;
            if (_chest != null) _chest.rotation = Quaternion.AngleAxis(degrees * 0.6f, transform.up) * _chest.rotation;
        }

        /// <summary>Analytic two-bone IK (shoulder-elbow-hand) with an elbow pole, blended by weight.</summary>
        void SolveArm(Vector3 target, float weight)
        {
            if (_upperArm == null || _lowerArm == null || _hand == null || weight <= 0f) return;

            Quaternion upperStart = _upperArm.rotation;
            Quaternion lowerStart = _lowerArm.rotation;

            Vector3 a = _upperArm.position, b = _lowerArm.position, c = _hand.position;
            float lab = (b - a).magnitude, lcb = (c - b).magnitude;
            float lat = Mathf.Clamp((target - a).magnitude, 0.05f, lab + lcb - 0.002f);

            float acAb0 = Angle(c - a, b - a);
            float baBc0 = Angle(a - b, c - b);
            float acAb1 = Mathf.Acos(Mathf.Clamp((lcb * lcb - lab * lab - lat * lat) / (-2f * lab * lat), -1f, 1f));
            float baBc1 = Mathf.Acos(Mathf.Clamp((lat * lat - lab * lab - lcb * lcb) / (-2f * lab * lcb), -1f, 1f));

            Vector3 pole = transform.TransformDirection(new Vector3(1f, -0.6f, -0.4f));
            Vector3 axis0 = Vector3.Cross(c - a, b - a);
            if (axis0.sqrMagnitude < 1e-6f) axis0 = Vector3.Cross(target - a, pole);
            axis0.Normalize();

            _lowerArm.rotation = Quaternion.AngleAxis((baBc1 - baBc0) * Mathf.Rad2Deg, axis0) * _lowerArm.rotation;
            _upperArm.rotation = Quaternion.AngleAxis((acAb1 - acAb0) * Mathf.Rad2Deg, axis0) * _upperArm.rotation;

            // aim the whole arm at the target
            c = _hand.position;
            _upperArm.rotation = Quaternion.FromToRotation(c - a, target - a) * _upperArm.rotation;

            // twist around the shoulder->target axis so the elbow points toward the pole
            Vector3 axis = (target - a).normalized;
            Vector3 elbowDir = Vector3.ProjectOnPlane(_lowerArm.position - a, axis);
            Vector3 poleDir = Vector3.ProjectOnPlane(pole, axis);
            if (elbowDir.sqrMagnitude > 1e-6f && poleDir.sqrMagnitude > 1e-6f)
                _upperArm.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(elbowDir, poleDir, axis), axis) * _upperArm.rotation;

            if (weight < 1f)
            {
                _upperArm.rotation = Quaternion.Slerp(upperStart, _upperArm.rotation, weight);
                _lowerArm.rotation = Quaternion.Slerp(lowerStart, _lowerArm.rotation, weight);
            }
        }

        static float Angle(Vector3 u, Vector3 v) => Mathf.Acos(Mathf.Clamp(Vector3.Dot(u.normalized, v.normalized), -1f, 1f));

        /// <summary>
        /// Body motion for dodges when there is no roll animation: a low forward lean-and-dash
        /// (and a small hop for the backstep). Skipped when PlayerCombat plays a real roll clip.
        /// </summary>
        void ApplyRollPose(out Quaternion bodyRoll)
        {
            bodyRoll = Quaternion.identity;
            if (_bodyRoot == null) return;
            _bodyRoot.localPosition = _bodyRootLocalPos;
            _bodyRoot.localRotation = _bodyRootLocalRot;
            _bodyRoot.localScale = _bodyRootLocalScale;
            if (_combat.CurrentState != PlayerCombat.State.Rolling || _combat.UsesRollAnimation || _combat.RollClipPlaying) return;

            float p = _combat.StateProgress;
            float arc = Mathf.Sin(p * Mathf.PI);
            Vector3 pivot = transform.position;

            if (_combat.IsBackstep)
            {
                bodyRoll = Quaternion.AngleAxis(-12f * arc, transform.right);
                _bodyRoot.SetPositionAndRotation(pivot + bodyRoll * (_bodyRoot.position - pivot) + Vector3.up * 0.1f * arc,
                                                 bodyRoll * _bodyRoot.rotation);
                return;
            }

            // lean into the dash direction from the feet, and drop low
            Vector3 axis = Vector3.Cross(Vector3.up, _combat.RollDirection);
            if (axis.sqrMagnitude < 1e-4f) axis = transform.right;
            float lean = 32f * Mathf.Sin(Mathf.Min(1f, p * 1.3f) * Mathf.PI);
            bodyRoll = Quaternion.AngleAxis(lean, axis.normalized);
            _bodyRoot.SetPositionAndRotation(pivot + bodyRoll * (_bodyRoot.position - pivot) + Vector3.down * 0.18f * arc,
                                             bodyRoll * _bodyRoot.rotation);
        }

        // ---------------------------------------------------------------------
        // Construction
        // ---------------------------------------------------------------------

        void BuildSword()
        {
            _sword = new GameObject("Sword").transform;
            _sword.SetParent(transform, false);

            var steelMat = Lit(steel, 0.85f, 0.75f);
            var gripMat = Lit(gripColor, 0f, 0.25f);
            var guardMat = Lit(guardColor, 0.7f, 0.5f);

            // blade: a tapered, diamond-section mesh from z = 0.1 to the tip
            var blade = new GameObject("Blade", typeof(MeshFilter), typeof(MeshRenderer));
            blade.transform.SetParent(_sword, false);
            blade.GetComponent<MeshFilter>().sharedMesh = BladeMesh(0.1f, bladeLength, 0.085f, 0.022f);
            blade.GetComponent<MeshRenderer>().sharedMaterial = steelMat;

            Part(PrimitiveType.Cube, "Guard", new Vector3(0f, 0f, 0.085f), new Vector3(0.26f, 0.045f, 0.045f), guardMat);
            Part(PrimitiveType.Cylinder, "Grip", new Vector3(0f, 0f, -0.02f), new Vector3(0.04f, 0.09f, 0.04f), gripMat, Quaternion.Euler(90f, 0f, 0f));
            Part(PrimitiveType.Sphere, "Pommel", new Vector3(0f, 0f, -0.13f), Vector3.one * 0.06f, guardMat);

            // trail from the blade's middle to its tip
            _trailTip = new GameObject("TrailTip").transform;
            _trailTip.SetParent(_sword, false);
            _trailTip.localPosition = new Vector3(0f, 0f, 0.1f + bladeLength * 0.95f);
            _trail = _trailTip.gameObject.AddComponent<TrailRenderer>();
            _trail.time = 0.12f;
            _trail.minVertexDistance = 0.03f;
            _trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.22f), new Keyframe(1f, 0f));
            _trail.alignment = LineAlignment.View;
            _trail.material = Transparent();
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(trailColor, 0f), new GradientColorKey(trailColor, 1f) },
                new[] { new GradientAlphaKey(trailColor.a, 0f), new GradientAlphaKey(0f, 1f) });
            _trail.colorGradient = grad;
            _trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _trail.emitting = false;
        }

        void Part(PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(_sword, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        static Mesh BladeMesh(float start, float length, float width, float thickness)
        {
            float z0 = start, z1 = start + length * 0.86f, tip = start + length;
            float w = width * 0.5f, t = thickness * 0.5f;
            var v = new[]
            {
                // base ring (edge right, flat top, edge left, flat bottom)
                new Vector3(w, 0, z0), new Vector3(0, t, z0), new Vector3(-w, 0, z0), new Vector3(0, -t, z0),
                // shoulder ring before the point (slight taper)
                new Vector3(w * 0.8f, 0, z1), new Vector3(0, t * 0.8f, z1), new Vector3(-w * 0.8f, 0, z1), new Vector3(0, -t * 0.8f, z1),
                new Vector3(0, 0, tip),
            };
            var tris = new System.Collections.Generic.List<int>();
            for (int i = 0; i < 4; i++)
            {
                int a = i, b = (i + 1) % 4, c = 4 + i, d = 4 + (i + 1) % 4;
                tris.AddRange(new[] { a, b, c, b, d, c });     // sides (clockwise from outside)
                tris.AddRange(new[] { c, d, 8 });              // point
            }
            tris.AddRange(new[] { 0, 2, 1, 0, 3, 2 });           // base cap
            var mesh = new Mesh { name = "BladeMesh", vertices = v, triangles = tris.ToArray() };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Material Lit(Color c, float metallic, float smoothness)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            return m;
        }

        static Material Transparent()
        {
            var shader = Shader.Find("Sprites/Default");
            return new Material(shader != null ? shader : Shader.Find("Universal Render Pipeline/Unlit"));
        }

        void BuildSparks()
        {
            var go = new GameObject("HitSparks");
            go.transform.SetParent(transform, false);
            _sparks = go.AddComponent<ParticleSystem>();
            _sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _sparks.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.3f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
            main.startColor = sparkColor;
            main.gravityModifier = 1.2f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.useUnscaledTime = true; // still visible during hit-stop
            main.maxParticles = 200;

            var emission = _sparks.emission;
            emission.rateOverTime = 0f;
            var shape = _sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.05f;

            var col = _sparks.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(sparkColor, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = new Material(Dormant.World.ParticleMaterials.Soft(true));      // round glowing sparks, not squares
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.04f;
            renderer.lengthScale = 1f;
        }

        void OnHitLanded(Vector3 point, bool crit)
        {
            if (_sparks == null) return;
            _sparks.transform.position = point;
            _sparks.Emit(crit ? 40 : 18);
        }
    }
}
