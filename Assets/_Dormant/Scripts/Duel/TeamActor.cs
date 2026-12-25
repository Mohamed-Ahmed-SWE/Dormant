using Dormant.Combat;
using Dormant.Player;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Dormant.Duel
{
    public enum TeamSide { White, Black }

    /// <summary>
    /// A fighter of the Team Battle arena (White against Black). It wears its team colours, holds a rifle and animates with Mixamo clips.
    /// Two ways to be driven:
    ///  - a bot (peerId = -1): while a <see cref="DuelMatch"/> is live it picks the nearest enemy it can see, strafes, backs off or advances,
    ///    and shoots with a random gun from the arsenal (damage, reach and rate follow that gun);
    ///  - a puppet (peerId >= 0): the body of another human player on the LAN, moved by <see cref="NetState"/> messages.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TeamActor : MonoBehaviour
    {
        public TeamSide side;
        public AnimationClip clip;            // standing and shooting
        public AnimationClip moveClip;        // strafing
        public AnimationClip backClip;        // running backwards
        public Transform target;              // used only when there is no match (the showcase)
        public bool shoot = true;
        public float fireInterval = 0.55f;
        public float animOffset;
        public float hitChanceVsPlayer = 0.16f;
        public float hitChanceVsBot = 0.30f;
        public float sightRange = 48f;
        public float moveSpeed = 2.4f;
        public Material tracerMaterial;
        public Material gunMaterial;
        public int peerId = -1;
        public string displayName;
        [SerializeField] LayerMask hitMask = ~0;

        public Health Health { get; private set; }
        public bool Alive => Health != null && !Health.IsDead;
        public bool IsRemote => peerId >= 0;

        static readonly Color WhiteTint = new Color(2.3f, 2.3f, 2.4f, 1f);
        static readonly Color BlackTint = new Color(0.10f, 0.105f, 0.12f, 1f);
        static readonly Color WhiteGlow = new Color(0.20f, 0.20f, 0.23f, 1f);
        static readonly Color BlackGlow = new Color(0.0f, 0.012f, 0.035f, 1f);   // a cold blue hint, so the red cloth of the model does not read as "red team"
        // the Mixamo strafing clip steps to the character's left; flip this if a clip ever turns out mirrored
        const float StrafeSign = 1f;

        enum Mv { Hold, Strafe, Back, Advance }

        PlayableGraph _graph;
        AnimationMixerPlayable _mixer;
        readonly AnimationClipPlayable[] _players = new AnimationClipPlayable[3];
        readonly AnimationClip[] _clips = new AnimationClip[3];
        readonly float[] _weights = { 1f, 0f, 0f };
        Animator _anim;
        Collider _col;
        Transform _muzzle;
        Light _flash;
        LineRenderer _tracer;
        TextMesh _tag;
        DuelMatch.Combatant _victim;
        Vector3 _startPos;
        Quaternion _startRot;
        float _nextShot, _flashEnd, _tracerEnd, _fall = 1f, _deadAt, _moveUntil, _strafeSign = 1f, _targetYaw;
        Vector3 _tracerStart;
        Vector3 _tracerEndPoint;
        float _tracerStartTime;
        Mv _mv = Mv.Hold;
        bool _visible = true;
        GunDefinition _weapon;
        Vector3 _netPos, _netVel;

        static readonly string[] WeaponPool = { "grave_ar", "ember_smg", "ashfang_burst", "shotgun", "scoped_rifle", "tidebreaker_lmg", "hollowpoint_marksman", "ashen_pistol", "gravemaw_auto" };

        void Awake()
        {
            Health = GetComponent<Health>();
            if (Health == null) Health = gameObject.AddComponent<Health>();
            Health.Died += OnDied;               // damage arrives through DuelMatch (100 HP shown as 5 pips, like the player)
            _col = GetComponent<Collider>();
            _startPos = transform.position;
            _startRot = transform.rotation;
            _netPos = transform.position;
            _targetYaw = transform.eulerAngles.y;
        }

        void Start()
        {
            _anim = GetComponent<Animator>();
            ApplyLook();
            if (target != null)
            {
                Vector3 d = target.position - transform.position;
                d.y = 0f;
                if (d.sqrMagnitude > 0.01f) { transform.rotation = Quaternion.LookRotation(d); _startRot = transform.rotation; }
            }
            if (_anim != null) BuildRifle();
            PickWeapon();
            if (_anim != null && clip != null)
            {
                _clips[0] = clip;
                _clips[1] = moveClip != null ? moveClip : clip;
                _clips[2] = backClip != null ? backClip : clip;
                _graph = PlayableGraph.Create("TeamActor");
                var output = AnimationPlayableOutput.Create(_graph, "Pose", _anim);
                _mixer = AnimationMixerPlayable.Create(_graph, 3);
                for (int i = 0; i < 3; i++)
                {
                    _players[i] = AnimationClipPlayable.Create(_graph, _clips[i]);
                    _graph.Connect(_players[i], 0, _mixer, i);
                    _mixer.SetInputWeight(i, _weights[i]);
                }
                output.SetSourcePlayable(_mixer);
                _graph.Play();
            }
            if (IsRemote) BuildTag();
            _nextShot = Time.time + Random.Range(0.1f, fireInterval);
        }

        void OnDestroy()
        {
            if (_graph.IsValid()) _graph.Destroy();
        }

        // ---------------------------------------------------------------------

        void Update()
        {
            if (_flash != null && Time.time > _flashEnd) _flash.enabled = false;
            if (_tracer != null && _tracer.enabled)
            {
                float progress = Mathf.Clamp01((Time.time - _tracerStartTime) / 0.05f);
                float tail = Mathf.Clamp01(progress - 0.20f);
                _tracer.SetPosition(0, Vector3.Lerp(_tracerStart, _tracerEndPoint, tail));
                _tracer.SetPosition(1, Vector3.Lerp(_tracerStart, _tracerEndPoint, progress));
                _tracer.widthMultiplier = 1f - progress;
                if (progress >= 1f) _tracer.enabled = false;
            }

            if (!Alive)
            {
                // fall over backwards, lie there a moment, then vanish until the respawn
                if (_fall < 1f)
                {
                    _fall = Mathf.Min(1f, _fall + Time.deltaTime / 0.8f);   // same heavy topple as the player: slow, then fast
                    transform.rotation = _startRot * Quaternion.Euler(-88f * _fall * _fall, 0f, 0f);
                    transform.position = _startPos + Vector3.up * (0.12f * _fall);
                }
                else if (_visible && Time.time - _deadAt > 1.5f) SetVisible(false);
                UpdateTag();
                return;
            }

            UpdateAnimation();
            UpdateTag();

            if (IsRemote) { MoveRemote(); return; }

            var match = DuelMatch.Instance;
            if (match == null) { ShowcaseFire(); return; }
            if (!match.IsLive) { SetMove(Mv.Hold, 0.5f); return; }

            if (Time.time >= _nextShot)
            {
                float interval = _weapon != null ? Mathf.Max(0.16f, _weapon.fireInterval * 1.7f) : fireInterval;
                _nextShot = Time.time + interval * Random.Range(0.8f, 1.5f);
                _victim = match.NearestVisibleEnemy(this, sightRange);
                if (_victim != null) Fire(match, _victim);
            }
            Think(match);
        }

        // ---------------------------------------------------------------------
        // Bot behaviour: face the enemy, strafe / back off / advance
        // ---------------------------------------------------------------------

        void Think(DuelMatch match)
        {
            var enemy = (_victim != null && _victim.Alive) ? _victim : match.NearestEnemy(this);
            if (enemy == null) return;
            Vector3 toEnemy = enemy.t.position - transform.position;
            toEnemy.y = 0f;
            float dist = toEnemy.magnitude;
            if (dist > 0.01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(toEnemy), 300f * Time.deltaTime);

            bool seen = _victim != null && _victim.Alive;
            if (Time.time >= _moveUntil)
            {
                float r = Random.value;
                if (!seen) SetMove(Mv.Advance, Random.Range(1.2f, 2.2f));
                else if (dist > 26f) SetMove(Mv.Advance, Random.Range(1.0f, 2.0f));
                else if (dist < 7f) SetMove(Mv.Back, Random.Range(0.8f, 1.4f));
                else if (r < 0.40f) SetMove(Mv.Hold, Random.Range(0.8f, 1.8f));
                else if (r < 0.85f) SetMove(Mv.Strafe, Random.Range(0.9f, 2.0f));
                else SetMove(Mv.Back, Random.Range(0.7f, 1.2f));
            }

            Vector3 dir = Vector3.zero;
            float speed = moveSpeed;
            switch (_mv)
            {
                case Mv.Strafe: dir = -transform.right * StrafeSign * _strafeSign; break;
                case Mv.Back: dir = -transform.forward; speed = moveSpeed * 1.3f; break;
                case Mv.Advance: dir = (transform.forward * 0.8f - transform.right * StrafeSign * 0.6f * _strafeSign).normalized; break;
            }
            if (dir != Vector3.zero) Step(dir, speed);
        }

        void SetMove(Mv mv, float seconds)
        {
            _mv = mv;
            _moveUntil = Time.time + seconds;
            if (mv == Mv.Strafe || mv == Mv.Advance) _strafeSign = Random.value < 0.5f ? 1f : -1f;
        }

        /// <summary>One step in a direction unless a wall, cover or another fighter is in the way (then pick something else next frame).</summary>
        void Step(Vector3 dir, float speed)
        {
            float len = speed * Time.deltaTime;
            Vector3 p = transform.position;
            if (Physics.CapsuleCast(p + Vector3.up * 0.45f, p + Vector3.up * 1.5f, 0.32f, dir, out _, len + 0.15f, ~0, QueryTriggerInteraction.Ignore))
            {
                _moveUntil = 0f;
                return;
            }
            Vector3 np = p + dir * len;
            float lim = DuelMatch.Instance != null ? DuelMatch.Instance.arenaHalf : 27f;
            np.x = Mathf.Clamp(np.x, -lim, lim);
            np.z = Mathf.Clamp(np.z, -lim, lim);
            transform.position = np;
        }

        // ---------------------------------------------------------------------
        // Puppet (a human on the LAN)
        // ---------------------------------------------------------------------

        /// <summary>The owner's latest position, facing and velocity.</summary>
        public void NetState(Vector3 pos, float yaw, Vector3 vel, bool alive)
        {
            _netPos = pos;
            _netVel = vel;
            _targetYaw = yaw;
            if (!alive && Alive) NetDie();
            else if (alive && !Alive) ResetForRound(pos, Quaternion.Euler(0f, yaw, 0f));
        }

        public void NetDie()
        {
            if (Alive) Health.TakeDamage(Health.Current, null);
        }

        public void NetShot(Vector3 end) => Tracer(end);

        void MoveRemote()
        {
            float k = 1f - Mathf.Exp(-14f * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, _netPos, k);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, _targetYaw, 0f), k);
            Vector3 local = transform.InverseTransformDirection(new Vector3(_netVel.x, 0f, _netVel.z));
            if (local.magnitude < 0.5f) _mv = Mv.Hold;
            else if (local.z < -Mathf.Abs(local.x)) _mv = Mv.Back;
            else _mv = Mv.Strafe;
        }

        // ---------------------------------------------------------------------
        // Animation blend
        // ---------------------------------------------------------------------

        void UpdateAnimation()
        {
            if (!_graph.IsValid()) return;
            int want = _mv == Mv.Hold ? 0 : _mv == Mv.Back ? 2 : 1;
            float sum = 0f;
            for (int i = 0; i < 3; i++)
            {
                _weights[i] = Mathf.MoveTowards(_weights[i], i == want ? 1f : 0f, Time.deltaTime / 0.18f);
                sum += _weights[i];
            }
            for (int i = 0; i < 3; i++)
            {
                _mixer.SetInputWeight(i, sum > 0.001f ? _weights[i] / sum : (i == 0 ? 1f : 0f));
                if (_clips[i] != null && _clips[i].length > 0.01f && _weights[i] > 0.001f)
                    _players[i].SetTime((Time.time + animOffset) % _clips[i].length);
            }
        }

        // ---------------------------------------------------------------------
        // Shooting
        // ---------------------------------------------------------------------

        void ShowcaseFire()
        {
            if (!shoot || target == null || _muzzle == null || Time.time < _nextShot) return;
            _nextShot = Time.time + fireInterval * Random.Range(0.8f, 1.5f);
            Tracer(target.position + Vector3.up * 1.3f + Random.insideUnitSphere * 1.4f);
        }

        void PickWeapon()
        {
            _weapon = Resources.Load<GunDefinition>("Guns/" + WeaponPool[Random.Range(0, WeaponPool.Length)]);
            if (_weapon != null && _tracer != null)
            {
                // every gun looks different: a thin quick pistol streak, a fat long sniper beam, a short shotgun blast
                Color c = _weapon.accentColor;
                c = new Color(Mathf.Max(c.r, 0.6f) * 1.6f, Mathf.Max(c.g, 0.45f) * 1.6f, Mathf.Max(c.b, 0.3f) * 1.6f, 1f);
                _tracer.startColor = _tracer.endColor = c;
                float w = Mathf.Lerp(0.05f, 0.14f, Mathf.Clamp01(_weapon.damage / 90f));
                if (_weapon.pellets > 1) w = 0.08f;
                _tracer.startWidth = w * 1.8f;
                _tracer.endWidth = w * 0.5f;
                if (_flash != null) { _flash.color = _weapon.accentColor; _flash.intensity = 5f + _weapon.damage * 0.12f; _flash.range = 6f + _weapon.damage * 0.08f; }
            }
        }

        static readonly System.Collections.Generic.Dictionary<string, AudioClip> ShotClips = new System.Collections.Generic.Dictionary<string, AudioClip>();

        /// <summary>The gun's own sound, heard from where the bot stands.</summary>
        void PlayShotSound()
        {
            if (_muzzle == null) return;
            string v = _weapon != null ? _weapon.shotSoundVariant : "pistol";
            if (!ShotClips.TryGetValue(v, out var c) || c == null) { c = PlayerGun.MakeShot(v); ShotClips[v] = c; }
            if (c != null) AudioSource.PlayClipAtPoint(c, _muzzle.position, 0.9f * Dormant.Core.GameSettings.Sfx);
        }

        /// <summary>A bot shot: its gun decides the damage, the reach and how often it hits. Far shots with a short-range gun miss.</summary>
        void Fire(DuelMatch match, DuelMatch.Combatant victim)
        {
            if (_weapon == null) PickWeapon();
            Vector3 chest = victim.t.position + Vector3.up * 1.2f;
            float dist = Vector3.Distance(transform.position, victim.t.position);
            float reach = _weapon != null ? _weapon.range : 60f;
            float chance = (victim.isPlayer ? hitChanceVsPlayer : hitChanceVsBot) * Mathf.Lerp(1.5f, 0.35f, Mathf.Clamp01(dist / Mathf.Max(10f, reach)));
            if (_mv != Mv.Hold) chance *= 0.75f;                        // moving shooters are less accurate
            if (_weapon != null && _weapon.pellets > 1) chance *= dist < _weapon.falloffEnd ? 1.5f : 0.3f;
            bool hit = dist < reach && Random.value < chance;
            Vector3 aim = hit ? chest : chest + Random.insideUnitSphere * 1.6f;
            // walls and other bodies stop the bullet: no hits through cover
            Vector3 end = FirstSolid(aim, victim.t, out bool blocked);
            Tracer(end);
            if (blocked) { Dormant.Audio.SceneAudioDirector.PlayImpact(end); return; }
            if (!hit) return;
            float dmg = _weapon != null ? _weapon.DamageAt(dist) * (_weapon.pellets > 1 ? _weapon.pellets * 0.5f : 1f) : 20f;
            if (Random.value < 0.12f) dmg *= _weapon != null ? _weapon.headshotMultiplier : 2f;
            match.BotHit(this, victim, dmg);
        }

        /// <summary>Where a shot from the muzzle toward aim really stops. blocked = something other than the target got in the way.</summary>
        Vector3 FirstSolid(Vector3 aim, Transform target, out bool blocked)
        {
            blocked = false;
            if (_muzzle == null) return aim;
            Vector3 from = _muzzle.position, d = aim - from;
            float len = d.magnitude;
            if (len < 0.01f) return aim;
            var hits = Physics.RaycastAll(from, d / len, len, hitMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue; RaycastHit first = default; bool any = false;
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(transform)) continue;
                if (h.distance < best) { best = h.distance; first = h; any = true; }
            }
            if (!any) return aim;
            blocked = target == null || !first.collider.transform.IsChildOf(target);
            return first.point;
        }

        void Tracer(Vector3 end)
        {
            if (_muzzle == null) return;
            _flash.enabled = true;
            _flashEnd = Time.time + 0.09f;
            _tracerStart = _muzzle.position;
            _tracerEndPoint = end;
            _tracerStartTime = Time.time;
            _tracer.SetPosition(0, _muzzle.position);
            _tracer.SetPosition(1, _muzzle.position);
            _tracer.enabled = true;
            _tracerEnd = Time.time + 0.05f;
            Vector3 from = _muzzle.position;
            Vector3 delta = end - from;
            float len = delta.magnitude;
            if (len > 0.01f)
            {
                var hits = new RaycastHit[24];
                int count = Physics.RaycastNonAlloc(from, delta / len, hits, len + 0.02f, hitMask, QueryTriggerInteraction.Ignore);
                float nearest = float.MaxValue;
                RaycastHit impactHit = default;
                bool found = false;
                for (int i = 0; i < count; i++)
                {
                    if (hits[i].collider.transform.IsChildOf(transform)) continue;
                    if (hits[i].distance < nearest) { nearest = hits[i].distance; impactHit = hits[i]; found = true; }
                }
                if (found)
                    PlayerGun.SpawnImpact(impactHit.point, impactHit.normal, impactHit.collider.GetComponentInParent<Health>() != null);
            }
            PlayShotSound();
        }

        // ---------------------------------------------------------------------
        // Death / respawn / look
        // ---------------------------------------------------------------------

        void OnDied()
        {
            _fall = 0.001f;
            _deadAt = Time.time;
            _startPos = transform.position;
            // killed in the air (jump, ledge, LAN lag): lay the body on the floor, never mid-air
            float best = float.MaxValue;
            foreach (var hit in Physics.RaycastAll(_startPos + Vector3.up * 0.5f, Vector3.down, 20f, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.collider.transform.IsChildOf(transform) && hit.distance < best) { best = hit.distance; _startPos = hit.point; }
            _startRot = transform.rotation;
            if (_col != null) _col.enabled = false;      // a body on the floor does not block shots or the way
            if (_flash != null) _flash.enabled = false;
            if (_tracer != null) _tracer.enabled = false;
        }

        void SetVisible(bool on)
        {
            _visible = on;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r.name == "Paladin_J_Nordstrom" || r.name == "Paladin_J_Nordstrom_Helmet") continue;   // the baked sword and shield stay hidden
                if (r is LineRenderer) continue;
                r.enabled = on;
            }
        }

        /// <summary>Back on a spawn point, standing, full health (a new life, or the start of a match).</summary>
        public void ResetForRound(Vector3 pos, Quaternion rot)
        {
            transform.SetPositionAndRotation(pos, rot);
            _startPos = pos;
            _startRot = rot;
            _netPos = pos;
            _targetYaw = rot.eulerAngles.y;
            _fall = 1f;
            _victim = null;
            Health.ResetHealth();
            if (_col != null) _col.enabled = true;
            if (!_visible) SetVisible(true);
            PickWeapon();
            SetMove(Mv.Hold, 0.4f);
            _nextShot = Time.time + Random.Range(0.4f, 1.2f);
        }

        /// <summary>Team colours. The FBX part names are shifted: "Paladin_J_Nordstrom" is the baked sword and "..._Helmet" the shield plate.</summary>
        void ApplyLook() => PaintTeam(gameObject, side, true);

        /// <summary>Paints any Paladin body in its team colour (bots, LAN puppets, and the local player too).</summary>
        public static void PaintTeam(GameObject root, TeamSide side, bool hideBakedParts)
        {
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r.name == "Paladin_J_Nordstrom" || r.name == "Paladin_J_Nordstrom_Helmet")
                {
                    if (hideBakedParts) r.enabled = false;
                    continue;
                }
                if (hideBakedParts) r.enabled = true;
                r.updateWhenOffscreen = true;
                var mats = r.materials;
                foreach (var m in mats)
                {
                    if (m == null) continue;
                    if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 0f);
                    if (m.HasProperty("_AlphaClip")) m.SetFloat("_AlphaClip", 0f);
                    m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    m.DisableKeyword("_ALPHATEST_ON");
                    m.renderQueue = 2000;
                    if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.15f);
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.35f);
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", side == TeamSide.White ? WhiteTint : BlackTint);
                    if (m.HasProperty("_EmissionColor"))
                    {
                        m.EnableKeyword("_EMISSION");
                        m.SetColor("_EmissionColor", side == TeamSide.White ? WhiteGlow : BlackGlow);
                    }
                }
                r.materials = mats;
            }
        }

        // ---------------------------------------------------------------------
        // Name tag (puppets only)
        // ---------------------------------------------------------------------

        void BuildTag()
        {
            var go = new GameObject("NameTag");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 2.25f, 0f);
            _tag = go.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _tag.font = font;
            _tag.text = displayName;
            _tag.fontSize = 64;
            _tag.characterSize = 0.045f;
            _tag.anchor = TextAnchor.MiddleCenter;
            _tag.alignment = TextAlignment.Center;
            _tag.color = side == TeamSide.White ? Color.white : new Color(0.7f, 0.62f, 1f);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = font.material;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void UpdateTag()
        {
            if (_tag == null) return;
            bool show = Alive && _visible;
            if (_tag.gameObject.activeSelf != show) _tag.gameObject.SetActive(show);
            var cam = Camera.main;
            if (show && cam != null) _tag.transform.rotation = cam.transform.rotation;
        }

        // ---------------------------------------------------------------------
        // Rifle model
        // ---------------------------------------------------------------------

        /// <summary>A simple rifle from primitives, parented to the right hand (barrel along the index-finger side, like the sword grip).</summary>
        void BuildRifle()
        {
            var hand = _anim.isHuman ? _anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
            if (hand == null) return;

            var old = hand.Find("Rifle");                    // a clone of a bot already carries one
            if (old != null) { old.name = "OldRifle"; Destroy(old.gameObject); }

            var rifle = new GameObject("Rifle").transform;
            rifle.SetParent(hand, false);
            rifle.localPosition = new Vector3(0.0153f, 0.004f, -0.0013f);
            rifle.localRotation = Quaternion.LookRotation(new Vector3(0f, 0f, -1f), new Vector3(0f, -1f, 0f));

            Part(rifle, new Vector3(0f, 0f, 0.15f), new Vector3(0.05f, 0.07f, 0.45f));      // body
            Part(rifle, new Vector3(0f, 0.01f, 0.55f), new Vector3(0.025f, 0.025f, 0.40f)); // barrel
            Part(rifle, new Vector3(0f, -0.01f, -0.15f), new Vector3(0.045f, 0.09f, 0.20f)); // stock
            Part(rifle, new Vector3(0f, -0.09f, 0.10f), new Vector3(0.035f, 0.12f, 0.06f)); // magazine

            _muzzle = new GameObject("Muzzle").transform;
            _muzzle.SetParent(rifle, false);
            _muzzle.localPosition = new Vector3(0f, 0.01f, 0.78f);

            _flash = _muzzle.gameObject.AddComponent<Light>();
            _flash.type = LightType.Point;
            _flash.color = new Color(1f, 0.75f, 0.4f);
            _flash.intensity = 6f;
            _flash.range = 7f;
            _flash.shadows = LightShadows.None;
            _flash.enabled = false;

            _tracer = _muzzle.gameObject.AddComponent<LineRenderer>();
            _tracer.useWorldSpace = true;
            _tracer.positionCount = 2;
            _tracer.startWidth = 0.035f;
            _tracer.endWidth = 0.01f;
            _tracer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (tracerMaterial != null) _tracer.sharedMaterial = tracerMaterial;
            _tracer.enabled = false;
        }

        void Part(Transform parent, Vector3 pos, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var rend = go.GetComponent<Renderer>();
            if (gunMaterial != null) rend.sharedMaterial = gunMaterial;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
