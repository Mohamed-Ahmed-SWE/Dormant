using System.Collections;
using System.Collections.Generic;
using Dormant.Combat;
using Dormant.Player;
using CameraShake = Dormant.World.CameraShake;
using UnityEngine;

namespace Dormant.Enemies
{
    /// <summary>
    /// What each body can do in a fight, built from what it has: a wolf has legs and jaws, so it bites, pounces, runs past with a snap and springs away;
    /// a scavenger has claws, a shell and a long tail, so it claws, rams and whips whoever stands behind it; a drowned one has two arms and the water in them,
    /// so it thrusts, rushes in and throws. A big body turns the same moves into heavier ones (a giant's pounce shakes the ground).
    /// EnemyBrain decides when (it hunts, circles and waits its turn); this decides which move, plays it, moves the body and lands the hit.
    /// The Pale Warden, the Fragment, the larvae and the Mountain King have brains of their own.
    /// </summary>
    [DefaultExecutionOrder(20), DisallowMultipleComponent]
    public sealed class BeastMoves : MonoBehaviour
    {
        EnemyBrain _brain; EnemyType _type; CharacterController _cc; Health _hp, _player; CharacterController _playerCc; PlayerCombat _combat;
        Transform _jaw, _handL, _handR; readonly List<Transform> _tail = new List<Transform>();
        IEnumerator _run; float _dt; bool _landed; float _size = 1f;
        readonly Dictionary<string, float> _ready = new Dictionary<string, float>(); string _lastMove = "";
        static float _anyBolt;

        /// <summary>The clip the body should show now, how fast, and a number that changes each time it must start again.</summary>
        public string Clip { get; private set; }
        public float ClipSpeed { get; private set; } = 1f;
        public float ClipFrom { get; private set; }
        public int ClipStamp { get; private set; }
        public bool Busy => _run != null;
        public bool Airborne { get; private set; }
        /// <summary>For tests: the move going on now, or the last one.</summary>
        public string MoveName => _lastMove;
        bool Giant => _hp != null && _hp.Max >= 400;

        public static BeastMoves Attach(GameObject g, EnemyType type)
        {
            if (type != EnemyType.BellHound && type != EnemyType.CarapaceScavenger && type != EnemyType.DrownedAcolyte) return null;
            if (g.GetComponent<CharacterController>() == null || g.transform.Find(CreatureVisuals.VisualName + "/CreatureModel") == null) return null;
            var m = g.GetComponent<BeastMoves>(); if (m == null) m = g.AddComponent<BeastMoves>();
            return m.Bind(type) ? m : null;
        }

        bool Bind(EnemyType type)
        {
            _type = type; _brain = GetComponent<EnemyBrain>(); _cc = GetComponent<CharacterController>(); _hp = GetComponent<Health>(); _tail.Clear();
            for (int i = 1; i <= 10; i++) _tail.Add(null);
            foreach (var t in GetComponentsInChildren<Transform>())
            {
                if (t.name == "Jaw") _jaw = t;
                else if (t.name == "Hand.R" || t.name.EndsWith(":RightHand")) _handR = t;
                else if (t.name == "Hand.L" || t.name.EndsWith(":LeftHand")) _handL = t;
                else if (t.name.StartsWith("Tail") && int.TryParse(t.name.Substring(4), out int n) && n >= 1 && n <= 10) _tail[n - 1] = t;
            }
            _tail.RemoveAll(t => t == null);
            return type == EnemyType.BellHound ? _jaw != null : _handR != null;
        }

        // ------------------------------------------------------------------ choosing

        bool Ready(string name) => !_ready.TryGetValue(name, out float t) || Time.time >= t;

        /// <summary>Starts a move that fits where the player is. False when nothing fits and the hunt should go on.</summary>
        public bool Begin(Health player, bool myTurn)
        {
            if (Busy || player == null || !Track(player)) return false;
            Vector3 to = To; float d = to.magnitude, turn = Vector3.Angle(transform.forward, to);
            _size = transform.lossyScale.x * (_type == EnemyType.BellHound ? _cc.height / 1.15f : _type == EnemyType.CarapaceScavenger ? _cc.height / 1.5f : _cc.height / 1.9f);
            float gap = d - _cc.radius * transform.lossyScale.x - (_playerCc != null ? _playerCc.radius : 0.3f);      // skin to skin
            bool swung = _combat != null && _combat.CurrentState == PlayerCombat.State.Attacking && _combat.StateProgress < 0.35f && Vector3.Angle(_player.transform.forward, -to) < 60f;

            // it sees the blow coming: light bodies get out of the way, now and then
            if (swung && gap < 2.4f && !Giant && _type != EnemyType.CarapaceScavenger && Ready("Dodge"))
            {
                Rest("Dodge", 2.6f);
                if (Random.value < (_type == EnemyType.BellHound ? 0.5f : 0.25f)) return Go("Dodge", Random.value < 0.6f ? Hop(transform.right * (Random.value < 0.5f ? 1f : -1f), 2.6f, 0.42f, 0.45f) : Hop(-transform.forward, 3f, 0.48f, 0.6f));
            }

            var can = new List<KeyValuePair<string, float>>();
            void Can(string n, float weight, bool fits) { if (fits && Ready(n)) can.Add(new KeyValuePair<string, float>(n, n == _lastMove ? weight * 0.35f : weight)); }
            switch (_type)
            {
                case EnemyType.BellHound:
                    Can("Bite", 10f, myTurn && gap < 1.1f * _size && turn < 50f);
                    Can("Pounce", 9f, myTurn && gap > 1.8f && gap < 6.5f + _size && turn < 35f);
                    Can("RunBy", 6f, myTurn && gap > 2.5f && gap < 9f && turn < 50f);
                    Can("Slam", 9f, Giant && gap < 2.6f * _size);
                    Can("Howl", 14f, Giant && gap > 1.5f && _hp.Current < _hp.Max * 0.7f);
                    break;
                case EnemyType.CarapaceScavenger:
                    Can("Claw", 10f, myTurn && gap < 1.1f * _size && turn < 60f);
                    Can("Tail", 12f, _tail.Count > 4 && gap < 1.3f * _size && turn > 70f);
                    Can("Tail", 4f, _tail.Count > 4 && myTurn && gap < 1.1f * _size && turn <= 70f);
                    Can("Snap", 7f, myTurn && _jaw != null && gap < 0.9f * _size && turn < 45f);
                    Can("Spring", 9f, myTurn && gap > 1.8f && gap < 5.5f && turn < 35f);
                    Can("Ram", 7f, myTurn && gap > 2.2f && gap < 8f && turn < 30f);
                    break;
                default:
                    Can("Thrust", 10f, myTurn && gap < 1.2f && turn < 45f);
                    Can("Rush", 8f, myTurn && gap > 1.6f && gap < 5f && turn < 40f);
                    Can("Bolt", 6f, gap > 4f && gap < 13f && turn < 35f && Time.time > _anyBolt && Clear());
                    break;
            }
            if (can.Count == 0) return false;
            float sum = 0f; foreach (var c in can) sum += c.Value;
            float pick = Random.value * sum; string move = can[can.Count - 1].Key;
            foreach (var c in can) { pick -= c.Value; if (pick <= 0f) { move = c.Key; break; } }
            switch (move)
            {
                case "Bite": Rest(move, 0.8f); return Go(move, Bite());
                case "Pounce": Rest(move, Giant ? 5f : 4f); return Go(move, Pounce(false));
                case "Slam": Rest(move, 7f); return Go(move, Pounce(true));
                case "RunBy": Rest(move, 6f); return Go(move, RunBy());
                case "Howl": Rest(move, 26f); return Go(move, Howl());
                case "Claw": Rest(move, 1f); return Go(move, Claw());
                case "Snap": Rest(move, 2.5f); return Go(move, Snap());
                case "Spring": Rest(move, 5f); return Go(move, Spring());
                case "Tail": Rest(move, 3.5f); return Go(move, TailWhip());
                case "Ram": Rest(move, 6f); return Go(move, Ram());
                case "Thrust": Rest(move, 1f); return Go(move, Thrust(0f));
                case "Rush": Rest(move, 5f); return Go(move, Rush());
                default: Rest(move, 7f); _anyBolt = Time.time + 1.6f; return Go(move, Bolt());
            }
        }

        /// <summary>After being knocked back a wolf springs out of reach before it comes again.</summary>
        public bool Recoil(Health player)
        {
            if (Busy || Giant || _type != EnemyType.BellHound || !Ready("Recoil") || player == null || !Track(player) || To.magnitude > 3f) return false;
            Rest("Recoil", 3f); return Go("Recoil", Hop(-To.normalized, 3.2f, 0.5f, 0.6f));
        }

        void Rest(string move, float seconds) => _ready[move] = Time.time + seconds * Random.Range(0.85f, 1.25f);
        bool Go(string name, IEnumerator move) { _lastMove = name; _run = move; _landed = false; return true; }
        bool Track(Health player)
        {
            if (_player != player) { _player = player; _playerCc = player.GetComponent<CharacterController>(); _combat = player.GetComponent<PlayerCombat>(); }
            return !_player.IsDead;
        }

        /// <summary>One frame of the move. False once it is over.</summary>
        public bool Tick(float dt)
        {
            _dt = dt; if (_run != null && _player != null && _run.MoveNext()) return true;
            Cancel(); return false;
        }
        public void Cancel() { _run = null; Airborne = false; }

        // ------------------------------------------------------------------ helpers

        Vector3 To { get { var v = _player.transform.position - transform.position; v.y = 0f; return v; } }
        void Show(string clip, float speed = 1f, float from = 0f) { Clip = clip; ClipSpeed = speed; ClipFrom = from; ClipStamp++; }
        void Face(float degrees) { var to = To; if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), degrees * _dt); }
        void Shift(Vector3 by) { if (_cc != null && _cc.enabled) _cc.Move(by); }
        /// <summary>Forward, but not into the player's skin.</summary>
        void Close(float speed) { float room = To.magnitude - _cc.radius * transform.lossyScale.x - 0.45f; if (room > 0f) Shift(transform.forward * Mathf.Min(speed * _dt, room)); }

        bool Clear() => !Physics.Linecast(transform.position + Vector3.up * 1.5f, _player.transform.position + Vector3.up * 1.2f, out var h, ~0, QueryTriggerInteraction.Ignore) || h.collider.GetComponentInParent<Health>() != null;

        /// <summary>Lands the blow once per move, if that part of the body really reaches the player.</summary>
        bool Strike(Vector3 at, float radius, float knock, int extra = 0)
        {
            if (_landed || _playerCc == null) return false;
            Vector3 mid = _player.transform.TransformPoint(_playerCc.center); float half = _playerCc.height * 0.5f - _playerCc.radius;
            Vector3 near = new Vector3(mid.x, Mathf.Clamp(at.y, mid.y - half, mid.y + half), mid.z);
            if ((at - near).magnitude > radius + _playerCc.radius) return false;
            if (!_player.TakeDamage(_brain.CurrentDamage + extra, gameObject)) return false;                    // a roll goes through it
            _landed = true; _player.SetInvulnerable(Giant ? 0.7f : 0.9f);
            CameraShake.Shake(Giant ? 0.16f : 0.08f, 0.18f);
            if (knock > 0f) StartCoroutine(Knock(knock));
            return true;
        }

        IEnumerator Knock(float metres)
        {
            Vector3 dir = To; if (dir.sqrMagnitude < 0.01f) dir = transform.forward; dir.Normalize();
            for (float t = 0f; t < 0.22f; t += Time.deltaTime) { if (_playerCc != null && _playerCc.enabled) _playerCc.Move(dir * (metres / 0.22f * Time.deltaTime)); yield return null; }
        }

        // ------------------------------------------------------------------ the wolf: four legs and a jaw

        IEnumerator Bite()
        {
            float slow = Giant ? 0.75f : 1f; Show("Attack", slow);
            for (float t = 0f; t < 0.9f; t += _dt * slow)
            {
                if (t < 0.3f) Face(260f); else if (t < 0.52f) Close(5f * _size);
                if (t > 0.38f && t < 0.6f) Strike(_jaw.position, 0.42f * _size, Giant ? 1.6f : 0.3f);
                yield return null;
            }
        }

        /// <summary>Crouch, spring in an arc at where the player is going to be, land. A slam is the same straight up and down on the spot, for a body heavy enough.</summary>
        IEnumerator Pounce(bool slam)
        {
            float slow = Giant ? 0.72f : 1f; Show("Leap", slow);
            for (float t = 0f; t < 0.33f; t += _dt * slow) { Face(320f); yield return null; }
            Vector3 way = To, lead = _playerCc != null ? _playerCc.velocity : Vector3.zero; lead.y = 0f; way += Vector3.ClampMagnitude(lead * 0.35f, 2f);
            float far = slam ? Mathf.Min(way.magnitude, 1.5f) : Mathf.Clamp(way.magnitude + 0.4f, 2.5f, 8f + _size), air = 0.55f / slow, high = (slam ? 1.5f : 0.9f) * Mathf.Lerp(1f, _size, 0.5f), was = 0f;
            if (way.sqrMagnitude > 0.01f) { way.Normalize(); transform.rotation = Quaternion.LookRotation(way); } else way = transform.forward;
            Airborne = true;
            for (float t = 0f; t < air; t += _dt)
            {
                float u = Mathf.Clamp01(t / air), y = 4f * high * u * (1f - u);
                Shift(way * (far / air * _dt) + Vector3.up * (y - was)); was = y;
                if (u > 0.25f && !slam) Strike(_jaw.position + Vector3.down * 0.35f * _size, 0.6f * _size, 1.5f);
                yield return null;
            }
            // come down to whatever ground is there
            for (float t = 0f; t < 1.2f && !_cc.isGrounded; t += _dt) { Shift(Vector3.down * (9f * _dt)); yield return null; }
            Airborne = false;
            if (Giant)
            {
                Vector3 at = transform.position + transform.forward * (0.7f * _size);
                Dormant.Story.StoryRocks.Puff(at, 1.3f * _size, 26); CameraShake.Shake(0.2f, 0.35f); Dormant.Audio.SceneAudioDirector.PlayImpact(at);
                Strike(at + Vector3.up * 0.5f, 1.35f * _size, 3f);
            }
            for (float t = 0f; t < (Giant ? 0.7f : 0.35f); t += _dt) yield return null;                       // the opening for the player
        }

        /// <summary>Tears past the player, snapping as it goes, and turns round further on.</summary>
        IEnumerator RunBy()
        {
            Show("Run", 1.25f); Vector3 way = To.normalized, side = Vector3.Cross(Vector3.up, way) * (Random.value < 0.5f ? -1f : 1f);
            Vector3 goal = _player.transform.position + side * (0.55f + 0.45f * _size) + way * (4f + _size); float speed = Giant ? 8.5f : 9.5f;
            for (float t = 0f; t < 1.6f; t += _dt)
            {
                Vector3 go = goal - transform.position; go.y = 0f; if (go.magnitude < 0.6f) break;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(go), 420f * _dt);
                Shift(transform.forward * (speed * _dt)); Strike(_jaw.position, 0.62f * _size, 0.8f);
                yield return null;
            }
            for (float t = 0f; t < 0.45f; t += _dt) { Face(420f); yield return null; }
        }

        IEnumerator Hop(Vector3 way, float far, float air, float high)
        {
            Show(_type == EnemyType.BellHound ? "Leap" : "Walk", 1.5f, _type == EnemyType.BellHound ? 0.3f : 0f); Airborne = true; float was = 0f;
            if (_type != EnemyType.BellHound) high = 0.12f;
            for (float t = 0f; t < air; t += _dt)
            {
                float u = Mathf.Clamp01(t / air), y = 4f * high * u * (1f - u); Face(200f);
                Shift(way * (far / air * _dt * Mathf.Lerp(1.4f, 0.6f, u)) + Vector3.up * (y - was)); was = y; yield return null;
            }
            Airborne = false;
        }

        /// <summary>A giant hurt badly enough calls the pack: all of them run faster for a while.</summary>
        IEnumerator Howl()
        {
            Show("Howl", 1.5f); Dormant.Audio.GameAudio.PlayAt("Howl", transform.position + Vector3.up * 2f, 1f, 90f, 0.78f);
            foreach (var h in Physics.OverlapSphere(transform.position, 30f)) { var b = h.GetComponent<EnemyBrain>(); if (b != null && !b.ExternalControl) { b.Provoke(_player.gameObject); b.Rally(9f); } }
            for (float t = 0f; t < 2.6f; t += _dt) { Face(60f); yield return null; }
        }

        // ------------------------------------------------------------------ the scavenger: claws, shell and tail

        IEnumerator Claw()
        {
            int blows = Random.value < 0.45f ? 2 : 1;
            for (int i = 0; i < blows; i++)
            {
                _landed = false; bool left = i % 2 == 1 && _handL != null; Show(left ? "ClawL" : "Attack", 0.95f); var hand = left ? _handL : _handR;
                for (float t = 0f; t < (i < blows - 1 ? 0.72f : 1f); t += _dt * 0.9f)
                {
                    if (t < 0.28f) Face(200f); else if (t < 0.5f) Close(3.5f);
                    if (t > 0.3f && t < 0.55f) Strike(hand.position, 0.5f * _size, 0.5f);
                    yield return null;
                }
            }
        }

        /// <summary>The tail winds up to one side, then the body spins the other way and the tail comes round at whoever is beside or behind it.</summary>
        IEnumerator TailWhip()
        {
            bool right = Vector3.SignedAngle(transform.forward, To, Vector3.up) >= 0f; Show(right ? "TailSweepR" : "TailSweepL", 1.1f); float dir = right ? -1f : 1f;
            for (float t = 0f; t < 1.15f; t += _dt * 1.1f)
            {
                if (t > 0.42f && t < 0.8f)
                {
                    transform.Rotate(0f, dir * 480f * _dt, 0f);
                    for (int i = 3; i < _tail.Count; i++) if (Strike(_tail[i].position, 0.5f * _size, 2.4f)) break;
                }
                yield return null;
            }
        }

        IEnumerator Snap()
        {
            Show("Bite", 1.15f);
            for (float t = 0f; t < 1.3f; t += _dt * 1.15f) { if (t < 0.5f) Face(160f); else if (t < 0.8f) Close(4f); if (t > 0.6f && t < 0.95f) Strike(_jaw.position, 0.5f * _size, 0.6f); yield return null; }
        }

        /// <summary>Two strong hind legs: it sinks, jumps on the player and lands heavily.</summary>
        IEnumerator Spring()
        {
            Show("LeapWindup", 1.1f); for (float t = 0f; t < 0.62f; t += _dt) { Face(240f); yield return null; }
            Vector3 way = To; float far = Mathf.Clamp(way.magnitude - 0.2f, 1.5f, 6.5f), was = 0f; way = way.sqrMagnitude > 0.01f ? way.normalized : transform.forward; Show("LeapAir"); Airborne = true;
            for (float t = 0f; t < 0.52f; t += _dt)
            {
                float u = Mathf.Clamp01(t / 0.52f), y = 4f * 1.2f * u * (1f - u); Shift(way * (far / 0.52f * _dt) + Vector3.up * (y - was)); was = y;
                if (u > 0.4f) { if (!Strike(_handR.position, 0.5f * _size, 1.4f) && _handL != null) Strike(_handL.position, 0.5f * _size, 1.4f); }
                yield return null;
            }
            for (float t = 0f; t < 1f && !_cc.isGrounded; t += _dt) { Shift(Vector3.down * (9f * _dt)); yield return null; }
            Airborne = false; Show("LeapLand"); Dormant.Story.StoryRocks.Puff(transform.position + transform.forward * 0.5f, 0.9f, 12);
            for (float t = 0f; t < 0.55f; t += _dt) yield return null;
        }

        /// <summary>Backs up, lowers the shell and charges in a straight line: step aside and it goes past.</summary>
        IEnumerator Ram()
        {
            Show("Walk", 0.8f); for (float t = 0f; t < 0.55f; t += _dt) { Face(220f); Shift(-transform.forward * (0.9f * _dt)); yield return null; }
            Show("Run", 1.3f);
            for (float t = 0f; t < 1.15f; t += _dt)
            {
                if (t < 0.35f) Face(50f); Vector3 before = transform.position; Shift(transform.forward * (8f * _dt));
                if (Strike(transform.position + transform.forward * (0.7f * _size) + Vector3.up * 0.6f * _size, 0.55f * _size, 2.8f)) break;
                if (t > 0.2f && _dt > 0f && (transform.position - before).magnitude < 2f * _dt) { CameraShake.Shake(0.08f, 0.2f); break; }          // ran into a wall
                yield return null;
            }
            Show("Idle"); for (float t = 0f; t < 0.7f; t += _dt) yield return null;
        }

        // ------------------------------------------------------------------ the drowned: two arms, and the water in them

        IEnumerator Thrust(float from)
        {
            Show("Attack", 1.25f, from);
            for (float t = from; t < 2f; t += _dt * 1.25f)
            {
                if (t < 1f) Face(150f); else if (t < 1.35f) Close(4.2f);
                if (t > 1.15f && t < 1.5f) { if (!Strike(_handR.position, 0.5f, 0.6f)) Strike(_handL.position, 0.5f, 0.6f); }
                yield return null;
            }
        }

        IEnumerator Rush()
        {
            Show("Run", 1.15f); for (float t = 0f; t < 1.1f && To.magnitude > 2f; t += _dt) { Face(300f); Shift(transform.forward * (5.6f * _dt)); yield return null; }
            var end = Thrust(0.7f); while (end.MoveNext()) yield return null;
        }

        IEnumerator Bolt()
        {
            Show("Attack", 1.1f); bool thrown = false;
            for (float t = 0f; t < 1.95f; t += _dt * 1.1f)
            {
                if (t < 1.15f) Face(140f);
                else if (!thrown) { thrown = true; WaterBolt.Throw((_handL.position + _handR.position) * 0.5f, _player, gameObject, _brain.CurrentDamage); }
                yield return null;
            }
        }
    }

    /// <summary>A slow ball of black water. It flies straight, so walking aside is enough; it bursts on whatever it meets.</summary>
    public sealed class WaterBolt : MonoBehaviour
    {
        Vector3 _go; Health _aim; GameObject _by; int _damage; float _life = 2.6f;

        public static void Throw(Vector3 from, Health aim, GameObject by, int damage)
        {
            var g = new GameObject("WaterBolt"); g.transform.position = from; var b = g.AddComponent<WaterBolt>();
            b._go = (aim.transform.position + Vector3.up * 1.1f - from).normalized * 9.5f; b._aim = aim; b._by = by; b._damage = damage;
            var ps = g.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f); m.startSpeed = 0.35f; m.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.5f); m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.35f, 0.75f, 0.8f, 0.8f), new Color(0.12f, 0.35f, 0.45f, 0.9f)); m.maxParticles = 160;
            var e = ps.emission; e.rateOverTime = 110f; var s = ps.shape; s.shapeType = ParticleSystemShapeType.Sphere; s.radius = 0.1f;
            var z = ps.sizeOverLifetime; z.enabled = true; z.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.15f));
            var r = g.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = Dormant.World.ParticleMaterials.Soft(true); ps.Play();
            var l = g.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(0.4f, 0.85f, 0.9f); l.range = 4f; l.intensity = 2.2f;
            Dormant.Audio.SceneAudioDirector.PlaySlash();
        }

        void Update()
        {
            _life -= Time.deltaTime; Vector3 step = _go * Time.deltaTime; bool burst = _life <= 0f;
            foreach (var h in Physics.SphereCastAll(transform.position, 0.22f, _go.normalized, step.magnitude, ~0, QueryTriggerInteraction.Ignore))
            {
                var who = h.collider.GetComponentInParent<Health>(); if (who != null && who != _aim) continue;            // through its own kind
                if (_by != null && h.collider.transform.IsChildOf(_by.transform)) continue;
                if (who == _aim && _aim != null) { if (_aim.IsInvulnerable) continue; if (_aim.TakeDamage(_damage, _by)) _aim.SetInvulnerable(0.8f); }
                burst = true; break;
            }
            transform.position += step; if (!burst) return;
            Dormant.Story.StoryRocks.Puff(transform.position, 0.5f, 10); Destroy(gameObject);
        }
    }
}
