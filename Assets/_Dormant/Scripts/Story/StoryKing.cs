using System.Collections;
using UnityEngine;

namespace Dormant.Story
{
    /// <summary>
    /// The Mountain King as a scripted story actor (Acts 2-7): the Pale Warden's rig and animations, grown to ~4 m, its fur
    /// bleached a ragged yellow-grey, five milky eyes, and a pair of short human-like arms under the long clawed ones.
    /// It is blind: it turns its head toward sounds (Listen), never toward what it "sees".
    /// The Act 7 boss fight uses its own brain; this class only plays the scripted beats.
    /// </summary>
    public sealed class StoryKing : MonoBehaviour
    {
        public const float Scale = 0.62f;          // the Warden model is authored ~6.5 m; the King stands ~4 m
        public Animator Anim { get; private set; }
        public Transform Head { get; private set; }
        public Transform Model { get; private set; }

        public static StoryKing Spawn(Vector3 pos, float yaw)
        {
            var prefab = Resources.Load<GameObject>("Enemies/PaleWarden");
            var root = new GameObject(StoryNames.MountainKing);
            root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            var k = root.AddComponent<StoryKing>();
            if (prefab == null) { Debug.LogError("[Story] Missing Resources/Enemies/PaleWarden"); return k; }
            var model = Instantiate(prefab, root.transform);
            model.name = "KingModel";
            model.transform.localPosition = Vector3.zero; model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one * Scale;
            k.Model = model.transform;
            k.Anim = model.GetComponentInChildren<Animator>();
            k.Anim.applyRootMotion = false;
            k.Anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (k.Anim.GetComponent<Dormant.Enemies.WardenAnimEvents>() == null) k.Anim.gameObject.AddComponent<Dormant.Enemies.WardenAnimEvents>();   // null-safe receiver
            foreach (var c in model.GetComponentsInChildren<Collider>()) Destroy(c);
            k.Head = k.Anim.isHuman ? k.Anim.GetBoneTransform(HumanBodyBones.Head) : FindDeep(model.transform, "Head");
            k.skin = CitadelCreature.Attach(root, 2f, true);
            return k;
        }

        static Transform FindDeep(Transform t, string name)
        {
            foreach (var c in t.GetComponentsInChildren<Transform>(true)) if (c.name == name) return c;
            return null;
        }

        void Dress()
        {
            // ragged yellow-grey fur, milky eyes, two extra arms
            var block = new MaterialPropertyBlock();
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                r.GetPropertyBlock(block);
                block.SetColor("_BaseColor", new Color(0.86f, 0.80f, 0.62f));
                r.SetPropertyBlock(block);
            }
            var eye = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(1.15f, 1.15f, 1.08f) };
            if (Head != null)
            {
                Vector3 fwd = transform.forward, up = Vector3.up, right = transform.right;
                Vector3 c = Head.position + fwd * 0.42f + up * 0.12f;
                Vector3[] at = { c + right * -0.22f, c + right * -0.08f + up * 0.06f, c + up * 0.12f + fwd * 0.02f, c + right * 0.08f + up * 0.06f, c + right * 0.22f };
                foreach (var p in at)
                {
                    var e = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Destroy(e.GetComponent<Collider>());
                    e.name = "MilkyEye";
                    e.transform.position = p; e.transform.localScale = Vector3.one * 0.085f;
                    e.transform.SetParent(Head, true);
                    e.GetComponent<Renderer>().sharedMaterial = eye;
                }
            }
            var chest = FindDeep(Model, "Spine2") ?? FindDeep(Model, "Chest") ?? FindDeep(Model, "Spine1");
            if (chest != null)
            {
                var fur = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.55f, 0.5f, 0.4f) };
                for (int s = -1; s <= 1; s += 2)
                {
                    var arm = new GameObject("ShortArm").transform;
                    arm.position = chest.position + transform.right * (0.42f * s) + transform.forward * 0.3f - Vector3.up * 0.2f;
                    arm.rotation = Quaternion.LookRotation(transform.forward * 0.6f - Vector3.up * 0.8f + transform.right * 0.2f * s);
                    arm.SetParent(chest, true);
                    var up = GameObject.CreatePrimitive(PrimitiveType.Capsule); Destroy(up.GetComponent<Collider>());
                    up.transform.SetParent(arm, false); up.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    up.transform.localScale = new Vector3(0.14f, 0.32f, 0.14f); up.transform.localPosition = new Vector3(0f, 0f, 0.3f);
                    var hand = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(hand.GetComponent<Collider>());
                    hand.transform.SetParent(arm, false); hand.transform.localScale = new Vector3(0.16f, 0.1f, 0.2f); hand.transform.localPosition = new Vector3(0f, 0f, 0.68f);
                    up.GetComponent<Renderer>().sharedMaterial = fur; hand.GetComponent<Renderer>().sharedMaterial = fur;
                    arm.gameObject.AddComponent<Twitch>();
                }
            }
        }

        /// <summary>The short arms never stop moving.</summary>
        sealed class Twitch : MonoBehaviour
        {
            Quaternion _rest; float _seed;
            void Start() { _rest = transform.localRotation; _seed = Random.value * 10f; }
            void Update() { transform.localRotation = _rest * Quaternion.Euler(Mathf.Sin(Time.time * 3.1f + _seed) * 14f, Mathf.Sin(Time.time * 2.3f + _seed) * 10f, 0f); }
        }

        // ------------------------------------------------------------------ scripted beats
        CitadelCreature skin;
        public void Play(string state, float fade = 0.15f)
        {
            if (Anim != null) Anim.CrossFadeInFixedTime(state, fade);
            if (skin) switch (state)
            {   // four arms: a wide swipe, two quick ones, a slow crush from above, a spin
                case "OverheadCrush": skin.Shape(0.8f, 14f); break;
                case "DoubleRake": skin.Shape(1.25f, 5f); break;
                case "Rake_L": case "Rake_R": skin.Shape(1.05f, 4f); break;
                case "TailSweep": skin.Shape(1.7f, 9f); break;
                case "Lunge": skin.Shape(0.9f, -20f); break;
                default: skin.Shape(1f, 0f); break;
            }
            if (skin) skin.Play(state == "Death" ? "DeathSide" : state == "Stagger" ? "Stagger" :
                state == "Alert" ? "Idle" : state == "Lunge" ? "Bite" : "ClawR", .9f);
        }

        public IEnumerator Land(Vector3 at, float fallTime = 0.9f)
        {
            Vector3 from = at + Vector3.up * 30f;
            transform.position = from;
            Play("Lunge", 0.05f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / fallTime)
            {
                transform.position = Vector3.Lerp(from, at, t * t);
                yield return null;
            }
            transform.position = at;
            Dormant.World.CameraShake.Shake(0.5f, 0.6f);
            Dormant.Audio.SceneAudioDirector.PlayImpact(at);
            Play("Alert", 0.1f);
        }

        public IEnumerator WalkTo(Vector3 to, float speed = 2.2f)
        {
            to = StoryStage.Ground(to);
            if (Anim != null) { Anim.CrossFadeInFixedTime("Locomotion", 0.2f); Anim.SetFloat("MoveZ", 1f); Anim.SetFloat("LocoRate", 1f); }
            while (true)
            {
                Vector3 d = to - transform.position; d.y = 0f;
                if (d.magnitude < 0.2f) break;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), 160f * Time.deltaTime);
                Vector3 np = transform.position + d.normalized * Mathf.Min(d.magnitude, speed * Time.deltaTime);
                np.y = StoryStage.Ground(np).y;
                transform.position = np;
                yield return null;
            }
            if (Anim != null) Anim.SetFloat("MoveZ", 0f);
        }

        public IEnumerator Face(Vector3 point, float degPerSec = 200f)
        {
            for (float t = 0f; t < 1.2f; t += Time.deltaTime)
            {
                Vector3 d = point - transform.position; d.y = 0f;
                if (d.sqrMagnitude < 0.01f) yield break;
                var q = Quaternion.LookRotation(d);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, q, degPerSec * Time.deltaTime);
                if (Quaternion.Angle(transform.rotation, q) < 2f) yield break;
                yield return null;
            }
        }

        /// <summary>A claw sweep toward a point; whatever stands in the arc within reach gets hit.</summary>
        public IEnumerator Swipe(Vector3 at, string state = "Rake_R")
        {
            yield return Face(at, 400f);
            Play(state, 0.1f);
            yield return new WaitForSeconds(0.55f);
            Dormant.World.CameraShake.Shake(0.15f, 0.3f);
            yield return new WaitForSeconds(0.6f);
        }

        /// <summary>The blind tyrant tilts its head toward a sound.</summary>
        public void Listen(Vector3 toward) { StartCoroutine(Face(toward, 120f)); Play("Alert", 0.2f); }
    }

}
