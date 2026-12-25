using Dormant.Combat;
using UnityEngine;

namespace Dormant.Story
{
    /// <summary>
    /// A Mountain King's Larva: a dead slave's body twisted into a beast (bone spikes, claws). Crawls fast, lunges, hits for 1.
    /// Built on a StoryActor (slave model) with a Health and a collider so the player's fists and sword can hit it.
    /// When it is hurt enough and close, the player can finish it with the chain (Strangle, E).
    /// </summary>
    public sealed class LarvaBrain : MonoBehaviour
    {
        public float speed = 2.9f, reach = 1.5f, cooldown = 2f, windup = 0.75f;
        public bool canStrangle = true;
        public System.Action<LarvaBrain> onDeath;

        GameObject _lastSource;
        StoryActor _actor; Health _hp; float _nextAttack, _windUntil; bool _winding;
        public Health Health => _hp;
        public bool Dead => _hp == null || _hp.IsDead;
        public bool Held;            // a beat holds it (Hero fighting it, a cutscene)

        static StoryDirector D => StoryDirector.Instance;

        public static LarvaBrain Make(StoryActor body, int hp = 30)
        {
            var l = body.gameObject.AddComponent<LarvaBrain>();
            l._actor = body;
            body.Hands.chained = false;
            l._hp = body.gameObject.AddComponent<Health>();
            l._hp.SetMax(hp, true);
            l._hp.Died += l.OnDied;
            l._hp.Damaged += (amount, src) => l._lastSource = src;
            var col = body.gameObject.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.8f, 0f); col.height = 1.6f; col.radius = 0.4f;
            body.gameObject.AddComponent<LockOnTarget>();
            l.skin = CitadelCreature.Attach(body.gameObject, 1f);
            col.radius = .62f;
            col.height = 1.8f;
            col.center = Vector3.up * .9f;
            l._hp.Damaged += (amount, src) => { if (!l.Dead && !l._winding) l.skin.Play("HitL", .24f); };
            return l;
        }

        float _leap = -1f, _nextLeap = -1f; bool _bit, _crouch, _tail; Vector3 _from, _to;
        CitadelCreature skin;
        void Twist()
        {
            // pale, blood-dark skin and bone spikes through the back and arms
            var block = new MaterialPropertyBlock();
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                r.GetPropertyBlock(block); block.SetColor("_BaseColor", new Color(0.62f, 0.5f, 0.5f)); r.SetPropertyBlock(block);
            }
            var bone = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.88f, 0.85f, 0.76f) };
            var a = _actor.Anim;
            HumanBodyBones[] at = { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm, HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder };
            foreach (var b in at)
            {
                var t = a.GetBoneTransform(b); if (t == null) continue;
                for (int i = 0; i < 2; i++)
                {
                    var spike = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    Destroy(spike.GetComponent<Collider>());
                    spike.name = "BoneSpike";
                    spike.transform.SetParent(t, false);
                    spike.transform.position = t.position - transform.forward * 0.12f + Random.insideUnitSphere * 0.06f;
                    spike.transform.rotation = Quaternion.LookRotation(-transform.forward + Vector3.up * Random.Range(0.2f, 0.9f) + transform.right * Random.Range(-0.6f, 0.6f)) * Quaternion.Euler(90f, 0f, 0f);
                    spike.transform.localScale = new Vector3(0.035f, Random.Range(0.12f, 0.22f), 0.035f);
                    spike.GetComponent<Renderer>().sharedMaterial = bone;
                }
            }
            transform.localScale *= 0.95f;
        }

        void OnDestroy() { if (_hp != null) _hp.Died -= OnDied; }

        void OnDied()
        {
            skin.Play("DeathSide",float.PositiveInfinity);
            _actor.Die();
            var col = GetComponent<Collider>(); if (col != null) col.enabled = false;
            var lt = GetComponent<LockOnTarget>(); if (lt != null) Destroy(lt);
            // only Nael's own kills go on the Spell's list
            bool mine = _lastSource != null && D != null && D.Player != null && (_lastSource == D.Player.gameObject || _lastSource.transform.IsChildOf(D.Player.root));
            if (mine)
            {
                FateLedger.KilledLarva();
                StoryUI.Spell($"You have slain a dormant beast, {StoryNames.Larva}.");
            }
            onDeath?.Invoke(this);
        }

        void Update()
        {
            if (Dead || Held && _leap < 0f || D == null || D.Player == null) return;
            if (Dormant.Player.ShadowArts.Unseen && !_winding && !_crouch && _leap < 0f) return;
            Vector3 to = D.Player.position - transform.position; to.y = 0f;
            float dist = to.magnitude;
            // round behind it: the tail answers
            if (!_winding && _leap < 0f && !_crouch && dist < 2.4f && Time.time >= _nextAttack && Vector3.Angle(transform.forward, to) > 80f)
            {
                _winding = _tail = true; _windUntil = Time.time + 0.55f; skin.Play(Vector3.Dot(transform.right, to) > 0f ? "TailSweepR" : "TailSweepL", 1.1f);
            }
            if (to.sqrMagnitude > 0.01f && !_tail)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 300f * Time.deltaTime);

            if (_crouch) { _leap += Time.deltaTime * 2f; if (_leap < 0f) return; _crouch = false; _leap = 0f; skin.Play("LeapAir", 0.6f); }
            if (_leap >= 0f)
            {   // through the air at where he stood: step aside and it lands past him
                _leap += Time.deltaTime / 0.5f; float u = Mathf.Clamp01(_leap);
                transform.position = Vector3.Lerp(_from, _to, u) + Vector3.up * (4f * 1.1f * u * (1f - u));
                if (!_bit && u > 0.35f && dist < 1.25f && Mathf.Abs(D.Player.position.y - transform.position.y) < 1.8f && D.PlayerHealth != null && !D.PlayerHealth.IsDead) { _bit = true; D.CreatureHit(1, gameObject); }
                if (u >= 1f) { _leap = -1f; skin.Play("LeapLand", 0.5f); _nextAttack = Time.time + cooldown * 0.7f; }
                return;
            }
            if (_winding)
            {
                if (Time.time >= _windUntil)
                {
                    _winding = false; if (_tail) { _tail = false; dist -= 0.9f; }
                    _nextAttack = Time.time + cooldown;
                    if (dist <= reach + 0.4f && Mathf.Abs(D.Player.position.y - transform.position.y) < 1.8f && D.PlayerHealth != null && !D.PlayerHealth.IsDead) D.CreatureHit(1, gameObject);
                }
                return;
            }
            if (dist > 2.6f && dist < 5.5f && Time.time >= _nextLeap && Time.time >= _nextAttack && Mathf.Abs(D.Player.position.y - transform.position.y) < 1.2f)
            {
                _nextLeap = Time.time + Random.Range(4f, 7f); _bit = false; _from = transform.position;
                _to = StoryStage.Ground(transform.position + to.normalized * (dist + 0.3f)); _leap = -0.8f; _crouch = true; skin.Play("LeapWindup", 0.5f); return;
            }
            if (dist > reach)
            {
                Vector3 np = transform.position + to.normalized * Mathf.Min(dist - reach * 0.8f, speed * Time.deltaTime);
                np.y = StoryStage.Ground(np).y;
                transform.position = np;
            }
            else if (Time.time >= _nextAttack)
            {
                _winding = true; _windUntil = Time.time + windup;      // a readable lunge
                skin.Play(Random.value < 0.35f ? "Bite" : Random.value < 0.5f ? "ClawL" : "ClawR", windup + .25f);
            }
        }

        public bool CanBeStrangled => canStrangle && !Dead && _hp.Current <= _hp.Max * 0.67f;
    }
}
