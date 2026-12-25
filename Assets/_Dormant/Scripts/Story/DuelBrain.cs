using Dormant.Combat;
using UnityEngine;

namespace Dormant.Story
{
    /// <summary>
    /// A human swordsman as a melee opponent on a StoryActor: the young soldier's duel in Act 6. Closes in, telegraphs
    /// (a readable wind-up), strikes once or twice, backs off when hit hard, never more than 2 damage a hit.
    /// Weakened (poisoned) = slower, softer, fewer combos.
    /// </summary>
    public sealed class DuelBrain : MonoBehaviour
    {
        public float speed = 3.6f, reach = 1.9f, windup = 0.5f, cooldown = 1.2f;
        public int damage = 2, combo = 2;
        public System.Action onDeath;
        public bool Held;

        StoryActor _actor; Health _hp; float _next, _strikeAt, _backUntil; int _left; bool _winding; Vector3 _backDir;
        public Health Health => _hp;
        public bool Dead => _hp == null || _hp.IsDead;
        static StoryDirector D => StoryDirector.Instance;

        public static DuelBrain Make(StoryActor a, int hp, bool weakened)
        {
            var b = a.gameObject.AddComponent<DuelBrain>();
            b._actor = a;
            b._hp = a.gameObject.AddComponent<Health>();
            b._hp.SetMax(hp, true);
            b._hp.Died += b.OnDied;
            b._hp.Damaged += b.OnHurt;
            var col = a.gameObject.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.9f, 0f); col.height = 1.8f; col.radius = 0.4f;
            a.gameObject.AddComponent<LockOnTarget>();
            if (weakened) { b.speed = 2.4f; b.windup = 0.8f; b.cooldown = 1.9f; b.damage = 1; b.combo = 1; }
            b.GiveSword();
            return b;
        }

        void GiveSword()
        {
            var hand = _actor.Anim != null ? _actor.Anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
            if (hand == null) return;
            var torch = hand.Find("Torch"); if (torch != null) torch.gameObject.SetActive(false);
            var blade = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(blade.GetComponent<Collider>());
            blade.name = "HeroSword";
            blade.transform.SetParent(hand, false);
            blade.transform.localScale = new Vector3(0.04f, 0.9f, 0.015f);
            blade.transform.localPosition = new Vector3(0f, 0.5f, 0.03f);
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.82f, 0.84f, 0.9f) };
            m.SetFloat("_Metallic", 0.8f); m.SetFloat("_Smoothness", 0.75f);
            blade.GetComponent<Renderer>().sharedMaterial = m;
        }

        void OnHurt(int amount, GameObject src)
        {
            if (Dead) return;
            if (Random.value < 0.35f)          // gives ground, parries
            {
                _winding = false;
                _backDir = transform.position - (D != null ? D.Player.position : transform.position); _backDir.y = 0f; _backDir.Normalize();
                _backUntil = Time.time + 0.45f;
                _actor.Act("Block", 0.08f);
            }
        }

        void OnDied()
        {
            _actor.Die();
            var col = GetComponent<Collider>(); if (col != null) col.enabled = false;
            var lt = GetComponent<LockOnTarget>(); if (lt != null) Destroy(lt);
            onDeath?.Invoke();
        }

        void OnDestroy() { if (_hp != null) { _hp.Died -= OnDied; _hp.Damaged -= OnHurt; } }

        void Update()
        {
            if (Dead || Held || D == null || D.Player == null || Dormant.Player.ShadowArts.Unseen) return;
            Vector3 to = D.Player.position - transform.position; to.y = 0f;
            float dist = to.magnitude;
            if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 360f * Time.deltaTime);

            if (Time.time < _backUntil)
            {
                Vector3 np = transform.position + _backDir * 4f * Time.deltaTime;
                np.y = StoryStage.Ground(np).y; transform.position = np;
                return;
            }
            if (_winding)
            {
                if (Time.time >= _strikeAt)
                {
                    _winding = false;
                    if (dist <= reach + 0.5f && D.PlayerHealth != null && !D.PlayerHealth.IsDead) D.PlayerHealth.TakeDamage(Mathf.Min(2, damage), gameObject);
                    if (--_left > 0) { _winding = true; _strikeAt = Time.time + windup * 0.7f; _actor.Act("Lunge", 0.06f); }
                    else _next = Time.time + cooldown;
                }
                return;
            }
            if (dist > reach * 0.9f)
            {
                Vector3 np = transform.position + to.normalized * Mathf.Min(dist - reach * 0.8f, speed * Time.deltaTime);
                np.y = StoryStage.Ground(np).y;
                transform.position = np;
            }
            else if (Time.time >= _next)
            {
                _left = Random.Range(1, combo + 1);
                _winding = true; _strikeAt = Time.time + windup;
                _actor.Act("Lunge", 0.1f);
            }
        }
    }
}
