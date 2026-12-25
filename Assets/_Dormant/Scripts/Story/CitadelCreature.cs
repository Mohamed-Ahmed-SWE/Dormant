using UnityEngine;

namespace Dormant.Story
{
    // Keep scripted actor anchors and combat on the original root. Only instantiate the visual subtree.
    public sealed class CitadelCreature : MonoBehaviour
    {
        Animator model;
        Vector3 previous;
        float until;
        string state;
        bool isKing;
        // the four-armed King has its own rig and state names
        static string KingState(string clip) =>
            clip == "DeathSide" ? "Death" : clip == "Stagger" || clip == "HitL" ? "Hit" : clip == "Idle" || clip == "Walk" || clip == "Run" ? clip : "Attack";
        public static CitadelCreature Attach(GameObject root, float scale, bool king = false)
        {
            var prefab = Resources.Load<GameObject>(king ? "Enemies/MountainKing" : "Enemies/MountainKingLarva");
            var source = prefab.GetComponentInChildren<Animator>();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            var c = root.AddComponent<CitadelCreature>();
            c.model = Instantiate(source,root.transform,false);
            c.model.transform.localScale *= scale;
            c.model.applyRootMotion = false;
            c.model.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            c.isKing = king; c.model.fireEvents = false;
            Dormant.Enemies.QuadrupedFeet.Attach(root);
            c.previous = root.transform.position;
            c.Play("Idle",0);
            return c;
        }
        float rate = 1f, lean, leanTo;
        /// <summary>One clip, many blows: how fast it goes, and how far the body bends into it (forward for a crush, back for a leap).</summary>
        public void Shape(float speed, float bend) { rate = speed; leanTo = bend; }
        public void Play(string clip, float seconds)
        {
            if (state == "DeathSide") return;
            until = Time.time + seconds;
            if (clip == state && seconds == 0) return;
            state = clip;
            model.CrossFadeInFixedTime(isKing ? KingState(clip) : clip,.08f,0,0);
        }
        void LateUpdate()
        {
            float speed = (transform.position-previous).magnitude / Mathf.Max(.001f,Time.deltaTime);
            previous = transform.position;
            if (Time.time >= until) { rate = 1f; leanTo = 0f; }
            model.speed = rate; lean = Mathf.MoveTowards(lean, leanTo, 90f * Time.deltaTime);
            if (isKing && state != "DeathSide") model.transform.localRotation = Quaternion.Euler(lean, 0f, 0f);
            if (Time.time >= until) Play(speed > .3f ? (isKing && speed < 3.5f ? "Walk" : "Run") : "Idle",0);
        }
    }
}