using System.Collections;
using UnityEngine;

namespace Dormant.Story
{
    public enum ActorLook { Slave, Soldier, Veteran, Hero }

    /// <summary>
    /// A story character: a humanoid model on the StoryHumanoid controller. It is moved by whoever owns it (the march line,
    /// a beat); the Animator's Speed follows its real movement. Optional chained hands, a torch, a name for talking.
    /// </summary>
    public sealed class StoryActor : MonoBehaviour
    {
        public string displayName;
        public ActorLook look;
        public Animator Anim { get; private set; }
        public ChainedHands Hands { get; private set; }
        public bool Dead { get; private set; }

        Vector3 _last; float _speed; bool _override;

        public static StoryActor Spawn(string name, ActorLook look, Vector3 pos, float yaw, Transform parent = null)
        {
            var a = StoryAssets.I;
            var model = look == ActorLook.Slave ? a.slaveModel : a.humanModel;
            bool textured = false;                                   // the new prisoner models carry their own painted textures: no tint
            if (look == ActorLook.Slave && a.prisoners != null && a.prisoners.Length > 0) { model = a.prisoners[Random.Range(0, a.prisoners.Length)]; textured = true; }
            var go = Instantiate(model, pos, Quaternion.Euler(0f, yaw, 0f), parent);
            go.name = name;
            var actor = go.AddComponent<StoryActor>();
            actor.displayName = name; actor.look = look;
            actor.Anim = go.GetComponent<Animator>();
            if (actor.Anim == null) actor.Anim = go.AddComponent<Animator>();
            actor.Anim.runtimeAnimatorController = a.humanoid;
            actor.Anim.applyRootMotion = false;
            actor.Anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            actor.Hands = go.AddComponent<ChainedHands>();
            actor.Hands.Bind(actor.Anim);
            actor.Hands.chained = look == ActorLook.Slave;
            if (!textured) actor.Tint(look);
            actor._last = pos;
            actor.Anim.Play("Locomotion", 0, Random.value);
            return actor;
        }

        void Tint(ActorLook l)
        {
            Color c;
            switch (l)
            {
                case ActorLook.Soldier: c = new Color(0.62f, 0.42f, 0.38f); break;     // dull crimson imperial coats
                case ActorLook.Veteran: c = new Color(0.55f, 0.50f, 0.46f); break;
                case ActorLook.Hero: c = new Color(0.95f, 0.92f, 0.86f); break;
                default: c = Color.Lerp(Color.white, new Color(0.75f, 0.72f, 0.70f), Random.value); break;
            }
            var block = new MaterialPropertyBlock();
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                r.GetPropertyBlock(block);
                block.SetColor("_BaseColor", c);
                r.SetPropertyBlock(block);
            }
        }

        void LateUpdate()
        {
            if (Anim == null || Dead) return;
            Vector3 d = transform.position - _last; d.y = 0f;
            float v = Time.deltaTime > 0f ? d.magnitude / Time.deltaTime : 0f;
            _speed = Mathf.Lerp(_speed, v, Time.deltaTime * 6f);
            if (!_override) Anim.SetFloat("Speed", _speed);
            _last = transform.position;
        }

        /// <summary>Plays a one-shot state (Hit, Throw, Lunge, Block...) then returns to walking.</summary>
        public void Act(string state, float fade = 0.15f)
        {
            if (Dead || Anim == null) return;
            StopAllCoroutines();
            StartCoroutine(ActRoutine(state, fade));
        }

        IEnumerator ActRoutine(string state, float fade)
        {
            _override = true;
            Anim.CrossFadeInFixedTime(state, fade);
            yield return null;
            float len = Anim.GetNextAnimatorStateInfo(0).length;
            if (len <= 0.01f) len = Anim.GetCurrentAnimatorStateInfo(0).length;
            yield return new WaitForSeconds(Mathf.Max(0.3f, len - fade));
            Anim.CrossFadeInFixedTime("Locomotion", 0.25f);
            _override = false;
        }

        // the walk clips carry footstep events meant for the player controller; NPCs simply ignore them
        void OnFootstep(AnimationEvent e) { }
        void OnLand(AnimationEvent e) { }

        /// <summary>Down but not dead (the wounded veteran, a man who fainted): lies in the death pose until <see cref="Rise"/>.</summary>
        public void Collapse()
        {
            if (Dead || Anim == null) return;
            StopAllCoroutines();
            _override = true;
            Anim.CrossFadeInFixedTime("Death", 0.2f);
            Settle();
        }

        public void Rise()
        {
            if (Dead || Anim == null) return;
            var lying = GetComponent<Dormant.Enemies.CorpseSettle>();
            if (lying != null) { Destroy(lying); transform.position = StoryStage.Ground(transform.position); transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f); }
            _override = false;
            Anim.CrossFadeInFixedTime("Locomotion", 0.4f);
        }

        /// <summary>Holds a one-shot state's last frame (sitting by the fire, kneeling): call Rise to stand again.</summary>
        public void Hold(string state)
        {
            if (Dead || Anim == null) return;
            StopAllCoroutines();
            _override = true;
            Anim.CrossFadeInFixedTime(state, 0.25f);
        }

        public void Die()
        {
            if (Dead) return;
            StopAllCoroutines();
            Dead = true;
            if (Hands != null) Hands.chained = false;
            if (Anim != null) { Anim.CrossFadeInFixedTime("Death", 0.15f); Settle(); }
        }

        /// <summary>Fallen: the body lies on the ground where it fell and nothing drags it any more.</summary>
        void Settle()
        {
            if (GetComponent<CitadelCreature>() == null) Anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            Dormant.Enemies.CorpseSettle.Attach(gameObject, 2.4f);
        }

        /// <summary>A soldier's torch: a stick, a flame and a warm light in the right hand.</summary>
        public void GiveTorch()
        {
            var hand = Anim != null ? Anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
            var t = new GameObject("Torch").transform;
            t.SetParent(hand != null ? hand : transform, false);
            t.localPosition = Vector3.zero;
            var stick = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(stick.GetComponent<Collider>());
            stick.transform.SetParent(t, false); stick.transform.localScale = new Vector3(0.04f, 0.32f, 0.04f);
            stick.transform.localPosition = new Vector3(0f, 0.1f, 0f);
            stick.GetComponent<Renderer>().material.color = new Color(0.22f, 0.14f, 0.08f);
            var flame = new GameObject("Flame").transform; flame.SetParent(t, false);
            flame.position = stick.transform.position + Vector3.up * 0.4f;
            var l = flame.gameObject.AddComponent<Light>();
            l.type = LightType.Point; l.range = 9f; l.intensity = 2.2f; l.color = new Color(1f, 0.55f, 0.25f);
            l.shadows = LightShadows.None;
            flame.gameObject.AddComponent<Dormant.World.LightFlicker>();
            var glow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(glow.GetComponent<Collider>());
            glow.transform.SetParent(flame, false); glow.transform.localScale = new Vector3(0.12f, 0.2f, 0.12f);
            var gm = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            gm.color = new Color(1f, 0.6f, 0.2f) * 2.2f;
            glow.GetComponent<Renderer>().sharedMaterial = gm;
            glow.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            flame.gameObject.AddComponent<Dormant.World.FireEmbers>();
        }
    }
}
