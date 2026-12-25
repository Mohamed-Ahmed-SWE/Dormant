using System.Collections;
using System.Collections.Generic;
using Dormant.Combat;
using UnityEngine;

namespace Dormant.Story
{
    /// <summary>
    /// The Mountain King hunting (Act 7). It is blind: it goes to the last noise it heard and strikes whatever is there.
    /// Hunt mode (the pilgrim road) only chases. Boss mode (the temple hall) adds health, five eye-cores that break as it
    /// loses health, a leap at distant noises, larvae torn out of the dead, and a roar that brings ice down from the roof.
    /// In its second half it also smells blood: a badly hurt Nael is found even when silent. No hit deals more than 2.
    /// </summary>
    public sealed class KingBrain : MonoBehaviour
    {
        public bool boss;
        public float hearingBonus = 6f;
        public Vector3 arenaCentre;
        public List<Vector3> larvaSpots = new List<Vector3>();
        public System.Action onBroken;          // boss: health gone (it doesn't die - the altar finishes it)

        StoryKing _k; Health _hp;
        Vector3? _target; float _targetAt;
        bool _busy; float _staggerUntil, _nextLarva, _nextRoar, _nextLeap;
        int _coresLeft = 5; bool _broken; float _deafUntil;
        readonly List<GameObject> _eyes = new List<GameObject>();
        readonly List<LarvaBrain> _larvae = new List<LarvaBrain>();
        static StoryDirector D => StoryDirector.Instance;

        public Health Health => _hp;
        public bool Phase2 => boss && _hp != null && _hp.Current <= _hp.Max / 2;
        public bool Broken => _broken;

        public static KingBrain Attach(StoryKing k, bool boss, int hp)
        {
            var b = k.gameObject.AddComponent<KingBrain>();
            b._k = k; b.boss = boss;
            if (boss)
            {
                b._hp = k.gameObject.AddComponent<Health>();
                b._hp.SetMax(hp, true);
                b._hp.Damaged += b.OnHurt;
                var col = k.gameObject.AddComponent<CapsuleCollider>();
                col.center = new Vector3(0f, 2.1f, 0f); col.height = 4.2f; col.radius = 1.3f;
                k.gameObject.AddComponent<LockOnTarget>();
                foreach (var t in k.GetComponentsInChildren<Transform>()) if (t.name == "MilkyEye") b._eyes.Add(t.gameObject);
                b._nextLarva = Time.time + 18f; b._nextRoar = Time.time + 26f; b._nextLeap = Time.time + 6f;
            }
            NoiseSystem.Heard += b.OnNoise;
            return b;
        }

        void OnDestroy() { NoiseSystem.Heard -= OnNoise; if (_hp != null) _hp.Damaged -= OnHurt; }

        void OnNoise(NoiseSystem.Noise n)
        {
            if (_broken || Time.time < _deafUntil) return;
            if ((n.pos - transform.position).magnitude > n.radius + hearingBonus) return;
            _target = n.pos; _targetAt = Time.time;
        }

        void OnHurt(int amount, GameObject src)
        {
            if (_broken) return;
            // one eye-core bursts for every fifth of its health
            int should = Mathf.Clamp(Mathf.CeilToInt(_hp.Current / (float)_hp.Max * 5f), 0, 5);
            while (_coresLeft > should && _coresLeft > 0)
            {
                _coresLeft--;
                if (_coresLeft < _eyes.Count && _eyes[_coresLeft] != null) _eyes[_coresLeft].SetActive(false);
                StoryUI.Flash(new Color(0.9f, 0.9f, 1f, 0.35f), 0.4f);
                Dormant.World.CameraShake.Shake(0.2f, 0.3f);
            }
            if (src != null && D != null && (src == D.Player.gameObject || src.transform.IsChildOf(D.Player.root)))
            { _target = D.Player.position; _targetAt = Time.time; }
            if (_hp.Current <= 1 && !_broken)
            {
                _broken = true;
                StopAllCoroutines(); _busy = false;
                _k.Play("Stagger");
                foreach (var l in _larvae) if (l != null && !l.Dead) l.Health.TakeDamage(9999, null);
                onBroken?.Invoke();
            }
        }

        /// <summary>The bell, or a crash into a pillar: helpless for a few seconds.</summary>
        public void Stagger(float seconds)
        {
            StopAllCoroutines(); _busy = false;
            _staggerUntil = Time.time + seconds;
            _k.Play("Stagger");
        }

        /// <summary>Crawl after the player, beaten, for the walk to the altar.</summary>
        public IEnumerator Follow(Vector3 toward, float speed) => _k.WalkTo(toward, speed);

        void Update()
        {
            if (D == null || D.Player == null || _busy || _broken) return;
            if (Time.time < _staggerUntil) return;
            float speed = boss ? (Phase2 ? 6.2f : 4.9f) : 4.6f; bool unseen = Dormant.Player.ShadowArts.Unseen;
            if (unseen) _target = null;                                          // no sound, no smell: it gropes about

            // the blood rule: below 3 health Nael smells like a wound, silent or not
            if (!unseen && Phase2 && D.PlayerHealth.Current < 3) { _target = D.Player.position; _targetAt = Time.time; }

            if (boss)
            {
                if (Time.time > _nextLarva) { _nextLarva = Time.time + (Phase2 ? 14f : 21f); StartCoroutine(Larvae()); return; }
                if (Time.time > _nextRoar) { _nextRoar = Time.time + (Phase2 ? 14f : 22f); StartCoroutine(Roar()); return; }
            }

            if (boss && !unseen && !_target.HasValue && Time.time >= _deafUntil)
            {
                _target = D.Player.position;
                _targetAt = Time.time;
            }
            if (_target.HasValue)
            {
                Vector3 to = _target.Value - transform.position; to.y = 0f;
                float dist = to.magnitude;
                if (boss && dist > 9f && Time.time > _nextLeap) { _nextLeap = Time.time + (Phase2 ? 5f : 8f); StartCoroutine(Leap(_target.Value)); return; }
                if (dist > 2.4f)
                {
                    Step(to, speed);
                    if (Time.time - _targetAt > 9f) _target = null;           // lost it
                    return;
                }
                _target = null;
                Vector3 p = D.Player.position - transform.position; p.y = 0f;
                if (p.magnitude < 3.4f) StartCoroutine(Claw());
                else StartCoroutine(Sniff());
                return;
            }
            // nothing heard: drift (hunting along the road it keeps loosely to the player; in the hall it prowls)
            Vector3 drift = (boss ? arenaCentre : D.Player.position) - transform.position; drift.y = 0f;
            if (drift.magnitude > (boss ? 4f : 18f)) Step(drift, boss ? 1.4f : 2.2f);
            else if (_k.Anim != null) _k.Anim.SetFloat("MoveZ", 0f);
        }

        void Step(Vector3 dir, float speed)
        {
            if (_k.Anim != null) { _k.Anim.SetFloat("MoveZ", 1f); _k.Anim.SetFloat("LocoRate", Mathf.Clamp(speed / 3f, 0.6f, 1.8f)); }
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), 200f * Time.deltaTime);
            Vector3 np = transform.position + dir.normalized * Mathf.Min(dir.magnitude, speed * Time.deltaTime);
            np.y = StoryStage.Ground(np).y;
            transform.position = np;
        }

        bool PlayerIn(float range, float arcDeg)
        {
            Vector3 p = D.Player.position - transform.position; p.y = 0f;
            return p.magnitude <= range && Vector3.Angle(transform.forward, p) <= arcDeg * 0.5f;
        }

        void Hit(int dmg, GameObject src) { D.CreatureHit(dmg, src); }

        IEnumerator Claw()
        {
            _busy = true;
            if (_k.Anim != null) _k.Anim.SetFloat("MoveZ", 0f);
            // whoever has run round behind it: it spins with all four arms out
            if (boss && !PlayerIn(4.5f, 200f))
            {
                _k.Play("TailSweep", 0.08f);
                yield return new WaitForSeconds(0.2f);
                float side = Vector3.Dot(transform.right, D.Player.position - transform.position) >= 0f ? 1f : -1f;
                for (float t = 0f; t < 0.34f; t += Time.deltaTime) { transform.Rotate(0f, side * 560f * Time.deltaTime, 0f); yield return null; }
                Vector3 back = D.Player.position - transform.position; back.y = 0f;
                if (back.magnitude < 4.4f) { Hit(1, gameObject); StartCoroutine(Shove(back.normalized * 7f)); }
                yield return new WaitForSeconds(0.45f);
                _deafUntil = Time.time + 0.6f; _target = null; _busy = false; yield break;
            }
            yield return _k.Face(D.Player.position, 300f);
            string st = Random.value < 0.5f ? "Rake_L" : "Rake_R";
            if (Phase2 && Random.value < 0.6f) st = "DoubleRake";
            bool heavy = boss && st != "DoubleRake" && Random.value < (Phase2 ? .65f : .35f);
            if (heavy) StoryUI.Bark(StoryNames.Player,"Heavy strike! Dodge!");
            if (st == "DoubleRake") StoryUI.Bark(StoryNames.Player,"Two strikes!");
            if (heavy) st = "OverheadCrush";            // both fists, from above
            _k.Play(st, 0.1f);
            yield return new WaitForSeconds(heavy ? 1f : Phase2 ? .62f : .75f);
            if (PlayerIn(heavy ? 4.3f : 3.8f, 140f)) Hit(heavy ? 2 : 1, gameObject);
            if (heavy) StoryRocks.Puff(transform.position + transform.forward * 2.4f, 2f, 22);
            Dormant.World.CameraShake.Shake(heavy ? 0.32f : 0.15f, 0.25f);
            yield return new WaitForSeconds(st == "DoubleRake" ? 0.85f : 0.7f);
            if (st == "DoubleRake")
            {
                _k.Play("Rake_R",.05f);
                if (PlayerIn(4f, 155f)) Hit(1,gameObject);
            }
            // after a strike it pauses to listen - the cry of the wounded doesn't bring the next blow at once
            _deafUntil = Time.time + (boss ? (Phase2 ? .8f : 1.35f) : 3f);
            _target = null;
            _k.Play("Alert", 0.25f);
            yield return new WaitForSeconds(0.4f);
            _busy = false;
        }

        IEnumerator Shove(Vector3 push)
        {
            if (D.Tpc == null) yield break;
            for (float t = 0f; t < 0.28f; t += Time.deltaTime) { D.Tpc.ForcedHorizontalVelocity = push; yield return null; }
            D.Tpc.ForcedHorizontalVelocity = Vector3.zero;
        }

        IEnumerator Sniff()
        {
            _busy = true;
            if (_k.Anim != null) _k.Anim.SetFloat("MoveZ", 0f);
            _k.Play("Alert", 0.2f);
            yield return new WaitForSeconds(Random.Range(1.2f, 2.2f));
            _busy = false;
        }

        IEnumerator Leap(Vector3 at)
        {
            _busy = true;
            yield return _k.Face(at, 500f);
            _k.Play("Lunge", 0.08f);
            yield return new WaitForSeconds(0.35f);
            Vector3 from = transform.position; at = StoryStage.Ground(at);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.6f)
            {
                transform.position = Vector3.Lerp(from, at, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 3.5f;
                yield return null;
            }
            transform.position = at;
            Dormant.World.CameraShake.Shake(0.35f, 0.4f);
            NoiseRing.Spawn(at, 9f); StoryRocks.Puff(at, 3f, 34);
            Vector3 p = D.Player.position - at; p.y = 0f;
            if (p.magnitude < 3f) Hit(2, gameObject);
            yield return new WaitForSeconds(0.8f);
            _busy = false;
        }

        IEnumerator Roar()
        {
            _busy = true;
            if (_k.Anim != null) _k.Anim.SetFloat("MoveZ", 0f);
            yield return _k.Face(D.Player.position, 300f);
            _k.Play("Alert", 0.1f);
            Dormant.World.CameraShake.Shake(0.4f, 1.2f);
            StoryUI.Bark("", "(a roar that shakes snow and stone from the broken roof)");
            // pushed back, and ice from above
            if (D.Tpc != null)
            {
                Vector3 away = D.Player.position - transform.position; away.y = 0f; away.Normalize();
                for (float t = 0f; t < 0.35f; t += Time.deltaTime) { D.Tpc.ForcedHorizontalVelocity = away * 5f; yield return null; }
                D.Tpc.ForcedHorizontalVelocity = Vector3.zero;
            }
            for (int i = 0; i < 4; i++) StartCoroutine(Icicle(D.Player.position + new Vector3(Random.Range(-3.5f, 3.5f), 0f, Random.Range(-3.5f, 3.5f))));
            yield return new WaitForSeconds(1f);
            _busy = false;
        }

        IEnumerator Icicle(Vector3 at)
        {
            at = StoryStage.Ground(at);
            var shadow = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(shadow.GetComponent<Collider>());
            shadow.transform.SetPositionAndRotation(at + Vector3.up * 0.06f, Quaternion.Euler(90f, 0f, 0f)); shadow.transform.localScale = Vector3.one * 2.4f;
            var dark = new Material(Dormant.World.ParticleMaterials.Soft(false)); dark.SetColor("_BaseColor", new Color(0.01f, 0.01f, 0.03f, 0.85f)); shadow.GetComponent<Renderer>().sharedMaterial = dark; Destroy(dark, 6f);
            var ice = new GameObject("Icicle", typeof(MeshFilter), typeof(MeshRenderer)); ice.GetComponent<MeshFilter>().sharedMesh = IcicleMesh();
            ice.transform.rotation = Quaternion.Euler(Random.Range(-7f, 7f), Random.Range(0f, 360f), Random.Range(-7f, 7f)); ice.transform.localScale = new Vector3(0.4f, Random.Range(0.9f, 1.3f), 0.4f);
            if (_ice == null) { _ice = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.66f, 0.82f, 0.95f) }; _ice.SetFloat("_Smoothness", 0.92f); }
            ice.GetComponent<Renderer>().sharedMaterial = _ice;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 1.1f)
            {
                ice.transform.position = at + Vector3.up * Mathf.Lerp(16f, 0.8f, t * t);
                yield return null;
            }
            Vector3 p = D.Player.position - at; p.y = 0f;
            if (p.magnitude < 1.1f) Hit(1, ice);
            StoryRocks.Puff(at, 0.8f, 12); Dormant.Audio.SceneAudioDirector.PlayImpact(at);
            Destroy(shadow); Destroy(ice, 2f);
        }

        static Mesh _icicle; static Material _ice;
        /// <summary>A ragged spike of ice, point down.</summary>
        static Mesh IcicleMesh()
        {
            if (_icicle != null) return _icicle;
            const int sides = 7, rings = 5; var v = new List<Vector3>(); var t = new List<int>();
            for (int r = 0; r < rings; r++) for (int i = 0; i < sides; i++)
            {
                float a = i / (float)sides * Mathf.PI * 2f, w = Mathf.Lerp(0.03f, 0.5f, r / (rings - 1f)) * (1f + 0.3f * Mathf.Sin(i * 5.1f + r * 2.3f));
                v.Add(new Vector3(Mathf.Cos(a) * w, -0.9f + 1.8f * r / (rings - 1f), Mathf.Sin(a) * w));
            }
            for (int r = 0; r < rings - 1; r++) for (int i = 0; i < sides; i++)
            {
                int a = r * sides + i, b = r * sides + (i + 1) % sides, c = a + sides, d = b + sides;
                t.AddRange(new[] { a, c, b, b, c, d });
            }
            for (int i = 1; i < sides - 1; i++) t.AddRange(new[] { (rings - 1) * sides, (rings - 1) * sides + i + 1, (rings - 1) * sides + i });
            _icicle = new Mesh { name = "Icicle" }; _icicle.SetVertices(v); _icicle.SetTriangles(t, 0); _icicle.RecalculateNormals(); _icicle.RecalculateBounds(); return _icicle;
        }

        IEnumerator Larvae()
        {
            _busy = true;
            if (_k.Anim != null) _k.Anim.SetFloat("MoveZ", 0f);
            _larvae.RemoveAll(l => l == null || l.Dead);
            if (_larvae.Count < 2 && larvaSpots.Count > 0)
            {
                _k.Play("Alert", 0.15f);
                StoryUI.Bark(StoryNames.Player, "(The bones on the floor - they're moving. It's calling them up.)");
                for (int i = 0; i < (Phase2 ? 2 : 1) && _larvae.Count < 2; i++)
                {
                    Vector3 at = larvaSpots[Random.Range(0, larvaSpots.Count)];
                    var body = StoryActor.Spawn(StoryNames.Larva, ActorLook.Slave, StoryStage.Ground(at), Random.Range(0f, 360f));
                    D.Track(body.gameObject);
                    var l = LarvaBrain.Make(body, 55); l.canStrangle = false; l.speed = 3.9f;
                    _larvae.Add(l);
                }
            }
            yield return new WaitForSeconds(1.2f);
            _busy = false;
        }
    }
}
