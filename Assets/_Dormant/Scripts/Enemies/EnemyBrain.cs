using System.Collections.Generic;
using System.Reflection;
using Dormant.Combat;
using Dormant.World;
using UnityEngine;
using UnityEngine.AI;

namespace Dormant.Enemies
{
    public enum EnemyState
    {
        Idle,
        Patrol,
        Chase,
        WindUp,
        Attack,
        Recover,
        Staggered,
        Dead
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(Health), typeof(SoulShardReward))]
    public sealed class EnemyBrain : MonoBehaviour
    {
        [Header("Type")]
        [SerializeField] EnemyType enemyType = EnemyType.DrownedAcolyte;
        [SerializeField] EnemyRank enemyRank = EnemyRank.Normal;
        [SerializeField] bool useTypeDefaults = true;

        [Header("Detection and movement")]
        [SerializeField, Min(0f)] float moveSpeed = 1.15f;
        [SerializeField, Min(0f)] float chaseSpeed = 2.2f;
        [SerializeField, Min(0f)] float detectionRadius = 10f;
        [SerializeField, Range(0f, 360f)] float fieldOfViewAngle = 120f;
        [SerializeField, Min(0f)] float loseRadius = 14f;
        [SerializeField, Min(0f)] float loseTime = 2f;
        [SerializeField, Min(0f)] float patrolRadius = 0f;
        [SerializeField, Min(0f)] float patrolWaitTime = 1.5f;
        [SerializeField, Min(1f)] float turnSpeed = 540f;

        [Header("Combat")]
        [SerializeField, Min(1)] int maxHealth = 30;
        [SerializeField, Min(1)] int damage = 1;
        [SerializeField, Min(0.1f)] float attackRange = 1.8f;
        [SerializeField, Range(1f, 360f)] float attackConeAngle = 105f;
        [SerializeField, Min(0f)] float windUp = 0.9f;
        [SerializeField, Min(0.01f)] float attackActive = 0.26f;
        [SerializeField, Min(0f)] float recover = 0.9f;
        [SerializeField, Min(0f)] float cooldown = 0.85f;
        [SerializeField, Min(0f)] float attackLungeDistance;

        [Header("Hit reaction")]
        [SerializeField, Min(0f)] float staggerTime = 0.55f;
        [SerializeField, Range(0f, 1f)] float staggerResist;
        [SerializeField] Color flashColor = new Color(1f, 0.72f, 0.34f, 1f);
        [SerializeField, Min(0f)] float destroyDelay = 14f;

        public EnemyType Type => enemyType;
        public EnemyRank Rank => enemyRank;
        public EnemyState State => _state;
        public int CurrentDamage => _effectiveDamage;
        public int EffectiveMaxHealth => _effectiveMaxHealth;
        public float PatrolRadius => patrolRadius;

        const float PlayerSearchInterval = 0.5f;
        const float DestinationInterval = 0.2f;
        const float AttackHitFraction = 0.32f;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int SpeedHash = Animator.StringToHash("Speed");
        static readonly int AttackHash = Animator.StringToHash("Attack");
        static readonly int HitHash = Animator.StringToHash("Hit");
        static readonly int DieHash = Animator.StringToHash("Die");
        static readonly int WindUpHash = Animator.StringToHash("WindUp");
        static readonly FieldInfo SoulRewardField = typeof(SoulShardReward).GetField(
            "shards", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly Collider[] AttackOverlaps = new Collider[32];

        Health _health;
        NavMeshAgent _agent;
        CharacterController _characterController;
        float _fallSpeed;
        Animator _animator;
        GameObject _playerObject;
        Health _playerHealth;
        Renderer[] _renderers;
        Collider[] _colliders;
        MaterialPropertyBlock[] _originalPropertyBlocks;
        MaterialPropertyBlock _flashBlock;
        readonly HashSet<int> _floatAnimatorParameters = new HashSet<int>();
        readonly HashSet<int> _triggerAnimatorParameters = new HashSet<int>();

        Vector3 _spawnPosition;
        Vector3 _patrolDestination;
        Vector3 _lastKnownPlayerPosition;
        Vector3 _lungeDirection;
        Quaternion _spawnRotation;
        EnemyState _state = EnemyState.Idle;
        float _stateTimer;
        float _nextPlayerSearch;
        float _nextDestinationUpdate;
        float _patrolWaitUntil;
        float _lostPlayerAt = -1f;
        float _attackReadyAt;
        float _lungeProgress;
        float _baseSoulReward;
        int _effectiveDamage;
        int _effectiveMaxHealth;
        bool _initialized;
        bool _attackHit;
        bool _hasSoulReward;
        bool _flashing;

        public void ConfigureFromSpawnPoint(EnemyType type, EnemyRank rank, float radius)
        {
            enemyType = type;
            enemyRank = rank;
            patrolRadius = Mathf.Max(0f, radius);
            if (_initialized) ApplyConfiguration();
        }

        bool _hunting;
        int _healthOverride;
        /// <summary>Sent after the player: it knows where he is and does not give up.</summary>
        public void Provoke(GameObject target)
        {
            if (target == null) return;
            _hunting = true; _nextPlayerSearch = 0f; FindPlayerIfNeeded();
            _lastKnownPlayerPosition = target.transform.position; _lostPlayerAt = -1f;
            if (_state == EnemyState.Idle || _state == EnemyState.Patrol) EnterState(EnemyState.Chase);
        }
        /// <summary>This one's own maximum health, whatever its kind usually has.</summary>
        public void SetHealth(int max) { _healthOverride = Mathf.Max(1, max); if (_initialized) ApplyRankConfiguration(); }

        public void ApplyPreset(EnemyType type, EnemyPreset preset)
        {
            if (preset == null) return;

            enemyType = type;
            if (useTypeDefaults) CopyPreset(preset);
            if (_initialized) ApplyRankConfiguration();
        }

        public void ConfigureForBoss(int healthMultiplier, float damageMultiplier, float sizeMultiplier, float bossStaggerResist)
        {
            if (!_initialized) return;

            _effectiveMaxHealth = Mathf.Max(1, _effectiveMaxHealth * Mathf.Max(1, healthMultiplier));
            _effectiveDamage = Mathf.Max(1, Mathf.RoundToInt(_effectiveDamage * Mathf.Max(1f, damageMultiplier)));
            staggerResist = Mathf.Clamp01(bossStaggerResist);
            _health.SetMax(_effectiveMaxHealth, true);
            transform.localScale *= Mathf.Max(1f, sizeMultiplier);
            attackRange *= Mathf.Max(1f, sizeMultiplier);              // a bigger body reaches further
        }

        void CopyPreset(EnemyPreset preset)
        {
            maxHealth = preset.MaxHealth;
            damage = preset.Damage;
            moveSpeed = preset.MoveSpeed;
            chaseSpeed = preset.ChaseSpeed;
            detectionRadius = preset.DetectionRadius;
            attackRange = preset.AttackRange;
            windUp = preset.WindUp;
            attackActive = preset.AttackActive;
            recover = preset.Recover;
            cooldown = preset.Cooldown;
            staggerTime = preset.StaggerTime;
            staggerResist = preset.StaggerResist;
            attackLungeDistance = preset.AttackLungeDistance;
            attackConeAngle = preset.AttackConeAngle;
        }

        // ---- Frost (Glacier's Frost Nova): slows movement and attack timing ----
        float _slowFactor = 1f, _slowUntil;
        /// <summary>1 = normal speed, 0.35 = moving and attacking at 35% speed.</summary>
        public float SlowFactor => Time.time < _slowUntil ? _slowFactor : 1f;
        public bool IsSlowed => Time.time < _slowUntil;
        float LocalDeltaTime => Time.deltaTime * SlowFactor;

        public void ApplySlow(float factor, float seconds)
        {
            _slowFactor = Mathf.Clamp(factor, 0.05f, 1f);
            _slowUntil = Mathf.Max(_slowUntil, Time.time + seconds);
        }

        void Awake()
        {
            _health = GetComponent<Health>();
            // every creature (and boss) can be locked on to; the aim point scales with the body
            if (GetComponent<LockOnTarget>() == null) gameObject.AddComponent<LockOnTarget>();
            _agent = GetComponent<NavMeshAgent>();
            _characterController = GetComponent<CharacterController>();
            _animator = GetComponentInChildren<Animator>(true);
            _spawnPosition = transform.position;
            _spawnRotation = transform.rotation;
            _renderers = GetComponentsInChildren<Renderer>(true);
            _colliders = GetComponentsInChildren<Collider>(true);
            _flashBlock = new MaterialPropertyBlock();
            CacheOriginalPropertyBlocks();
            CacheAnimatorParameters();
            CacheSoulReward();

            _health.Damaged += OnDamaged;
            _health.Died += OnDied;
            if (_agent != null) _agent.updateRotation = false;

            _initialized = true;
        }

        void Start()
        {
            BodyRoom.On(gameObject);
            if (!ExternalControl) _moves = BeastMoves.Attach(gameObject, enemyType);
            ApplyConfiguration();
            _state = patrolRadius > 0f ? EnemyState.Patrol : EnemyState.Idle;
            if (_state == EnemyState.Patrol) SelectPatrolDestination();
        }

        void Update()
        {
            if (_state == EnemyState.Dead) return;
            if (ExternalControl) return;

            FindPlayerIfNeeded();
            switch (_state)
            {
                case EnemyState.Idle:
                case EnemyState.Patrol:
                    TickIdleOrPatrol();
                    break;
                case EnemyState.Chase:
                    TickChase();
                    break;
                case EnemyState.WindUp:
                    TickWindUp();
                    break;
                case EnemyState.Attack:
                    TickAttack();
                    break;
                case EnemyState.Recover:
                    TickRecover();
                    break;
                case EnemyState.Staggered:
                    TickStaggered();
                    break;
            }

            ApplyGravity();
            UpdateAnimatorSpeed();
        }

        /// <summary>Keeps the creature on the ground: it falls onto the terrain and follows slopes instead of hovering at its spawn height.</summary>
        void ApplyGravity()
        {
            if (_characterController == null || !_characterController.enabled || CanUseAgent() || _special && _moves.Airborne) return;
            if (_characterController.isGrounded) _fallSpeed = -3f;
            else _fallSpeed = Mathf.Max(_fallSpeed - 28f * Time.deltaTime, -30f);
            _characterController.Move(new Vector3(0f, _fallSpeed * Time.deltaTime, 0f));
        }

        void ApplyConfiguration()
        {
            if (useTypeDefaults)
                CopyPreset(EnemyPresets.Get(enemyType));

            ApplyRankConfiguration();
        }

        void ApplyRankConfiguration()
        {
            float rankMultiplier = enemyRank == EnemyRank.Awakened ? 2f : 1f;
            _effectiveMaxHealth = _healthOverride > 0 ? _healthOverride : Mathf.Max(1, Mathf.RoundToInt(maxHealth * rankMultiplier));
            _effectiveDamage = Mathf.Max(1, Mathf.RoundToInt(damage * rankMultiplier));
            _health.SetMax(_effectiveMaxHealth, true);
            transform.localScale = _spawnScale * (enemyRank == EnemyRank.Awakened ? 1.15f : 1f);
            ApplySoulRewardRank(rankMultiplier);
        }

        Vector3 _spawnScale;

        void CacheOriginalPropertyBlocks()
        {
            _spawnScale = transform.localScale;
            _originalPropertyBlocks = new MaterialPropertyBlock[_renderers.Length];
            for (int i = 0; i < _renderers.Length; i++)
            {
                _originalPropertyBlocks[i] = new MaterialPropertyBlock();
                _renderers[i].GetPropertyBlock(_originalPropertyBlocks[i]);
            }
        }

        /// <summary>
        /// Call after the visual is built when the enemy is assembled in code (CreatureVisuals.CreateEnemy):
        /// Awake ran before the model existed, so it found no Animator / renderers to flash.
        /// </summary>
        /// <summary>When true another component (e.g. PaleWardenBrain) drives movement, attacks and hit reactions;
        /// this brain only keeps health, rank, soul reward, slow, death and despawn.</summary>
        public bool ExternalControl { get; set; }

        /// <summary>Seconds between death and the body being removed (long death animations raise it).</summary>
        public float DestroyDelay { get => destroyDelay; set => destroyDelay = Mathf.Max(0f, value); }

        public void RefreshVisualCache()
        {
            _animator = GetComponentInChildren<Animator>(true);
            _renderers = GetComponentsInChildren<Renderer>(true);
            _colliders = GetComponentsInChildren<Collider>(true);
            CacheOriginalPropertyBlocks();
            CacheAnimatorParameters();
        }

        void CacheAnimatorParameters()
        {
            _floatAnimatorParameters.Clear();
            _triggerAnimatorParameters.Clear();
            if (_animator == null || _animator.runtimeAnimatorController == null) return;
            foreach (var parameter in _animator.parameters)
            {
                if (parameter.type == AnimatorControllerParameterType.Float)
                    _floatAnimatorParameters.Add(parameter.nameHash);
                else if (parameter.type == AnimatorControllerParameterType.Trigger)
                    _triggerAnimatorParameters.Add(parameter.nameHash);
            }
        }

        void CacheSoulReward()
        {
            var reward = GetComponent<SoulShardReward>();
            if (reward == null || SoulRewardField == null) return;

            object value = SoulRewardField.GetValue(reward);
            if (value is int amount)
            {
                _baseSoulReward = amount;
                _hasSoulReward = true;
            }
        }

        void ApplySoulRewardRank(float multiplier)
        {
            if (!_hasSoulReward) return;
            var reward = GetComponent<SoulShardReward>();
            if (reward != null)
                SoulRewardField.SetValue(reward, Mathf.RoundToInt(_baseSoulReward * multiplier));
        }

        void FindPlayerIfNeeded()
        {
            if (Dormant.Player.ShadowArts.Unseen) { _playerObject = null; _playerHealth = null; return; }        // he is gone: look for him
            if (_playerObject != null && _playerHealth != null && !_playerHealth.IsDead) return;
            if (Time.time < _nextPlayerSearch) return;

            _nextPlayerSearch = Time.time + PlayerSearchInterval;
            // More than one object can carry the Player tag (the prefab root and the body under it):
            // use the one that actually has Health, or the enemy never finds anyone to attack.
            _playerObject = null;
            _playerHealth = null;
            foreach (var tagged in GameObject.FindGameObjectsWithTag("Player"))
            {
                var h = tagged.GetComponent<Health>();
                if (h == null) h = tagged.GetComponentInChildren<Health>();
                if (h == null) continue;
                _playerObject = h.gameObject;
                _playerHealth = h;
                break;
            }
        }

        void TickIdleOrPatrol()
        {
            if (CanSeePlayer())
            {
                EnterState(EnemyState.Chase);
                return;
            }

            if (patrolRadius <= 0f)
            {
                StopAgent();
                SetAnimatorSpeed(0f);
                return;
            }

            if (_state == EnemyState.Idle)
            {
                StopAgent();
                if (Time.time >= _patrolWaitUntil)
                {
                    SelectPatrolDestination();
                    EnterState(EnemyState.Patrol);
                }
                return;
            }

            if (HorizontalDistance(transform.position, _patrolDestination) <= 0.45f)
            {
                _patrolWaitUntil = Time.time + patrolWaitTime;
                EnterState(EnemyState.Idle);
                return;
            }

            MoveToward(_patrolDestination, moveSpeed, 0.35f);
        }

        BeastMoves _moves; bool _special; float _rallyUntil;
        /// <summary>The pack leader has called: this one runs faster and waits less for a while.</summary>
        public void Rally(float seconds) => _rallyUntil = Time.time + seconds;
        float Zeal => Time.time < _rallyUntil ? 1.3f : 1f;

        // ---- fighting as a pack: two strike, the others circle and wait their turn ----
        static readonly System.Collections.Generic.List<EnemyBrain> Fighting = new System.Collections.Generic.List<EnemyBrain>();
        const int StrikersAtOnce = 2;
        float _circleSide = 1f, _circleSwapAt;

        void OnEnable() { if (!Fighting.Contains(this)) Fighting.Add(this); }
        void OnDisable() => Fighting.Remove(this);

        bool Striking => !ExternalControl && (_state == EnemyState.WindUp || _state == EnemyState.Attack);

        /// <summary>True when this one may go in: a big one always may, a small one only while fewer than two others are striking or nearer.</summary>
        bool MyTurn()
        {
            if (_playerObject == null || _effectiveMaxHealth >= 400) return true;
            Vector3 p = _playerObject.transform.position; float mine = HorizontalDistance(transform.position, p) + (Time.time < _attackReadyAt ? 3f : 0f); int ahead = 0;
            foreach (var o in Fighting)
            {
                if (o == null || o == this || o.ExternalControl || o._state == EnemyState.Dead || o._state == EnemyState.Idle || o._state == EnemyState.Patrol) continue;
                float d = HorizontalDistance(o.transform.position, p) + (Time.time < o._attackReadyAt ? 3f : 0f); if (d > 9f) continue;
                if (o.Striking || d < mine) ahead++;
            }
            return ahead < StrikersAtOnce;
        }

        /// <summary>Room between bodies, so a pack spreads round the player instead of piling into one heap.</summary>
        Vector3 Apart()
        {
            Vector3 sum = Vector3.zero; float own = Girth;
            foreach (var o in Fighting)
            {
                if (o == null || o == this || o._state == EnemyState.Dead) continue;
                Vector3 d = transform.position - o.transform.position; d.y = 0f; float room = own + o.Girth + 0.7f, m = d.magnitude;
                if (m < room) sum += (m > 0.05f ? d / m : transform.right) * (1f - m / room);
            }
            return sum;
        }

        float Girth => _characterController != null ? _characterController.radius * transform.lossyScale.x : 0.5f;

        /// <summary>Waiting its turn: walks a ring round the player, facing him, and changes direction now and then.</summary>
        void Circle()
        {
            Vector3 p = _playerObject.transform.position, off = transform.position - p; off.y = 0f;
            float ring = attackRange + 2.2f, dist = Mathf.Max(0.1f, off.magnitude);
            if (Time.time >= _circleSwapAt) { _circleSwapAt = Time.time + Random.Range(2f, 4.5f); _circleSide = Random.value < 0.5f ? -1f : 1f; }
            Vector3 round = Vector3.Cross(Vector3.up, off / dist) * _circleSide, go = round * 0.7f + off / dist * Mathf.Clamp(ring - dist, -1f, 1f) + Apart() * 1.5f;
            float speed = (enemyType == EnemyType.BellHound ? 3.7f : Mathf.Min(chaseSpeed * 0.6f, 2.4f)) * SlowFactor * Zeal;      // wolves trot round, the others walk
            Vector3 step = Vector3.ClampMagnitude(go, 1f) * speed;
            if (CanUseAgent()) { StopAgent(); _agent.Move(step * Time.deltaTime); }
            else if (_characterController != null && _characterController.enabled) _characterController.Move(step * Time.deltaTime);
            FaceDirection(dist < ring + 1f ? Vector3.Slerp(-off, step, 0.55f) : step);
            SetAnimatorSpeed(step.magnitude);
        }

        void TickChase()
        {
            if (CanSeePlayer())
            {
                _lastKnownPlayerPosition = _playerObject.transform.position;
                _lostPlayerAt = -1f;
            }
            else if (_playerObject != null && _playerHealth != null && !_playerHealth.IsDead &&
                     HorizontalDistance(transform.position, _playerObject.transform.position) <= loseRadius)
            {
                _lastKnownPlayerPosition = _playerObject.transform.position;
                _lostPlayerAt = -1f;
            }
            else
            {
                if (_lostPlayerAt < 0f) _lostPlayerAt = Time.time;
                if (Time.time - _lostPlayerAt >= loseTime)
                {
                    ReturnToPatrol();
                    return;
                }
            }

            Vector3 toPlayer = _lastKnownPlayerPosition - transform.position;
            toPlayer.y = 0f;
            if (_moves != null && _playerHealth != null && _lostPlayerAt < 0f && Time.time >= _attackReadyAt - 0.35f && _moves.Begin(_playerHealth, Time.time >= _attackReadyAt && MyTurn()))
            {
                _special = true; StopAgent(); EnterState(EnemyState.Attack); return;
            }
            if (_playerObject != null && _lostPlayerAt < 0f && toPlayer.sqrMagnitude < (attackRange + 3.5f) * (attackRange + 3.5f) && (!MyTurn() || _moves != null && Time.time < _attackReadyAt)) { Circle(); return; }
            if (_moves == null && toPlayer.sqrMagnitude <= attackRange * attackRange &&
                Time.time >= _attackReadyAt &&
                Vector3.Angle(transform.forward, toPlayer) <= attackConeAngle * 0.5f)
            {
                EnterState(EnemyState.WindUp);
                SetAnimatorTrigger(WindUpHash);
                SetFlash(true);
                return;
            }

            if (_lostPlayerAt >= 0f && HorizontalDistance(transform.position, _lastKnownPlayerPosition) <= 0.5f)
            {
                StopAgent();
                return;
            }

            MoveToward(_lastKnownPlayerPosition, chaseSpeed * Zeal, Mathf.Max(0.1f, attackRange * 0.75f));
        }

        void TickWindUp()
        {
            FacePosition(_lastKnownPlayerPosition);
            _stateTimer += LocalDeltaTime;
            if (_stateTimer >= windUp)
            {
                SetFlash(false);
                _attackHit = false;
                _lungeProgress = 0f;
                _lungeDirection = transform.forward;
                EnterState(EnemyState.Attack);
                SetAnimatorTrigger(AttackHash);
            }
        }

        void TickAttack()
        {
            if (_special)
            {
                if (_moves.Tick(LocalDeltaTime)) return;
                _special = false; _attackReadyAt = Time.time + cooldown * Random.Range(0.6f, 1.3f) / Zeal;
                EnterState(EnemyState.Chase); return;
            }
            _stateTimer += LocalDeltaTime;
            float duration = Mathf.Max(0.01f, attackActive);
            float progress = Mathf.Clamp01(_stateTimer / duration);

            if (!_attackHit && progress >= AttackHitFraction)
                PerformAttackHit();

            float newLungeProgress = attackLungeDistance * progress;
            float step = newLungeProgress - _lungeProgress;
            if (step > 0f) MoveLunge(_lungeDirection * step);
            _lungeProgress = newLungeProgress;

            if (_stateTimer >= duration)
                EnterState(EnemyState.Recover);
        }

        void TickRecover()
        {
            _stateTimer += LocalDeltaTime;
            if (_stateTimer < recover) return;

            _attackReadyAt = Time.time + cooldown;
            if (HasPlayerWithinLoseRadius())
                EnterState(EnemyState.Chase);
            else
            {
                if (_lostPlayerAt < 0f) _lostPlayerAt = Time.time;
                EnterState(EnemyState.Chase);
            }
        }

        void TickStaggered()
        {
            _stateTimer += LocalDeltaTime;
            if (_stateTimer < staggerTime) return;
            if (_moves != null && _moves.Recoil(_playerHealth)) { _special = true; EnterState(EnemyState.Attack); return; }

            if (HasPlayerWithinLoseRadius())
                EnterState(EnemyState.Chase);
            else
            {
                if (_lostPlayerAt < 0f) _lostPlayerAt = Time.time;
                EnterState(EnemyState.Chase);
            }
        }

        bool CanSeePlayer()
        {
            if (_playerObject == null || _playerHealth == null || _playerHealth.IsDead) return false;

            Vector3 toPlayer = _playerObject.transform.position - transform.position;
            float distance = toPlayer.magnitude;
            if (_hunting) { _lastKnownPlayerPosition = _playerObject.transform.position; _lostPlayerAt = -1f; return true; }
            if (distance > detectionRadius) return false;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude < 0.001f) return true;
            if (Vector3.Angle(transform.forward, toPlayer) > fieldOfViewAngle * 0.5f) return false;

            _lastKnownPlayerPosition = _playerObject.transform.position;
            _lostPlayerAt = -1f;
            return true;
        }

        bool HasPlayerWithinLoseRadius()
        {
            return _playerObject != null && _playerHealth != null && !_playerHealth.IsDead &&
                   HorizontalDistance(transform.position, _playerObject.transform.position) <= loseRadius;
        }

        void PerformAttackHit()
        {
            _attackHit = true;
            if (_playerObject == null || _playerHealth == null || _playerHealth.IsDead) return;

            Vector3 origin = transform.position + Vector3.up * 0.9f;
            Vector3 queryCentre = origin + transform.forward * (attackRange * 0.45f);
            float queryRadius = Mathf.Max(0.4f, attackRange * 0.72f);
            int count = Physics.OverlapSphereNonAlloc(
                queryCentre, queryRadius, AttackOverlaps, ~0, QueryTriggerInteraction.Ignore);

            float minDot = Mathf.Cos(attackConeAngle * 0.5f * Mathf.Deg2Rad);
            for (int i = 0; i < count; i++)
            {
                Collider hit = AttackOverlaps[i];
                if (hit == null) continue;

                Health target = hit.GetComponentInParent<Health>();
                if (target != _playerHealth) continue;

                Vector3 direction = hit.bounds.center - origin;
                direction.y = 0f;
                float distance = direction.magnitude;
                if (distance > attackRange || distance < 0.001f) continue;
                if (Vector3.Dot(transform.forward, direction / distance) < minDot) continue;

                if (target.TakeDamage(_effectiveDamage, gameObject)) target.SetInvulnerable(0.5f);      // a breath between blows: two bites never land as one
                return;
            }
        }

        void MoveToward(Vector3 destination, float speed, float stoppingDistance)
        {
            Vector3 direction = destination - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude <= stoppingDistance * stoppingDistance)
            {
                StopAgent();
                SetAnimatorSpeed(0f);
                return;
            }

            FaceDirection(direction);
            if (CanUseAgent())
            {
                _agent.isStopped = false;
                _agent.speed = speed * SlowFactor;
                if (Time.time >= _nextDestinationUpdate)
                {
                    _agent.SetDestination(destination);
                    _nextDestinationUpdate = Time.time + DestinationInterval;
                }
                SetAnimatorSpeed(_agent.velocity.magnitude);
                return;
            }

            Vector3 movement = Vector3.ClampMagnitude(direction.normalized + Apart() * 1.2f, 1f) * (speed * SlowFactor * Time.deltaTime);
            if (_characterController != null && _characterController.enabled) _characterController.Move(movement);   // collides with props and slides along them
            else transform.position += movement;
            SetAnimatorSpeed(speed);
        }

        void MoveLunge(Vector3 displacement)
        {
            if (CanUseAgent())
            {
                _agent.isStopped = false;
                _agent.Move(displacement);
            }
            else if (_characterController != null && _characterController.enabled)
            {
                _characterController.Move(displacement);
            }
            else
            {
                transform.position += displacement;
            }
        }

        bool CanUseAgent()
        {
            return _agent != null && _agent.enabled && _agent.isOnNavMesh;
        }

        void StopAgent()
        {
            if (!CanUseAgent() || _agent.isStopped) return;
            _agent.isStopped = true;
            _agent.ResetPath();
        }

        void FacePosition(Vector3 position)
        {
            Vector3 direction = position - transform.position;
            direction.y = 0f;
            FaceDirection(direction);
        }

        void FaceDirection(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude <= 0.001f) return;

            Quaternion target = Quaternion.LookRotation(direction.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation, target, turnSpeed * Time.deltaTime);
        }

        void SelectPatrolDestination()
        {
            Vector2 offset = Random.insideUnitCircle * patrolRadius;
            _patrolDestination = _spawnPosition + new Vector3(offset.x, 0f, offset.y);
            _patrolDestination.y = _spawnPosition.y;
        }

        void ReturnToPatrol()
        {
            _lostPlayerAt = -1f;
            _attackReadyAt = Time.time;
            SetFlash(false);
            if (patrolRadius <= 0f)
            {
                EnterState(EnemyState.Idle);
                FaceDirection(_spawnRotation * Vector3.forward);
                return;
            }

            if (HorizontalDistance(transform.position, _spawnPosition) <= 0.5f)
            {
                EnterState(EnemyState.Idle);
                _patrolWaitUntil = Time.time + patrolWaitTime;
                return;
            }

            _patrolDestination = _spawnPosition;
            EnterState(EnemyState.Patrol);
        }

        void EnterState(EnemyState next)
        {
            if (_state == next) return;
            _state = next;
            _stateTimer = 0f;

            if (next != EnemyState.Patrol && next != EnemyState.Chase && next != EnemyState.Attack)
                StopAgent();

            if (next == EnemyState.Staggered || next == EnemyState.Dead)
                SetAnimatorSpeed(0f);
        }

        void OnDamaged(int amount, GameObject source)
        {
            if (_state == EnemyState.Dead || _health.IsDead) return;
            Dormant.Audio.SceneAudioDirector.PlayImpact(source != null ? source.transform.position : transform.position);
            var hud = FindAnyObjectByType<Dormant.UI.PlayerHUD>();
            if (hud != null) hud.ShowRune($"[ -{amount} ]", 0.8f);
            if (ExternalControl) return;                     // the external brain handles flinch / stagger
            if (_special && _moves.Airborne) return;       // nothing stops a body in the air
            if (Random.value < staggerResist) return;      // shrugged it off: keep the wind-up / attack animation going

            SetAnimatorTrigger(HitHash);
            SetFlash(false);
            if (_special) { _moves.Cancel(); _special = false; }
            EnterState(EnemyState.Staggered);
        }

        void OnDied()
        {
            if (_state == EnemyState.Dead) return;

            EnterState(EnemyState.Dead);
            SetFlash(false);
            StopAgent();
            Dormant.Audio.SceneAudioDirector.PlayImpact(transform.position);
            foreach (Collider col in _colliders)
                if (col != null) col.enabled = false;

            SetAnimatorTrigger(DieHash);
            enabled = false;
            if (!ExternalControl) CorpseSettle.Attach(gameObject, 1.6f);
            Destroy(gameObject, destroyDelay);
        }

        void SetFlash(bool enabled)
        {
            if (_renderers == null || _flashing == enabled) return;

            _flashing = enabled;
            for (int i = 0; i < _renderers.Length; i++)
            {
                Renderer renderer = _renderers[i];
                if (renderer == null) continue;

                if (enabled)
                {
                    renderer.GetPropertyBlock(_flashBlock);
                    Color tint = enemyRank == EnemyRank.Awakened
                        ? Color.Lerp(flashColor, new Color(1f, 0.38f, 0.34f, 1f), 0.42f)
                        : flashColor;
                    _flashBlock.SetColor(BaseColorId, tint);
                    renderer.SetPropertyBlock(_flashBlock);
                }
                else
                {
                    renderer.SetPropertyBlock(_originalPropertyBlocks[i]);
                }
            }
        }

        void SetAnimatorSpeed(float speed)
        {
            if (_animator != null && _floatAnimatorParameters.Contains(SpeedHash))
                _animator.SetFloat(SpeedHash, speed);
        }

        void SetAnimatorTrigger(int hash)
        {
            if (_animator != null && _triggerAnimatorParameters.Contains(hash))
                _animator.SetTrigger(hash);
        }

        void UpdateAnimatorSpeed()
        {
            if (_state == EnemyState.Staggered || _state == EnemyState.Dead ||
                _state == EnemyState.WindUp || _state == EnemyState.Attack ||
                _state == EnemyState.Recover)
            {
                SetAnimatorSpeed(0f);
                return;
            }

            if (CanUseAgent())
                SetAnimatorSpeed(_agent.velocity.magnitude);
        }

        static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        void OnDestroy()
        {
            if (_health == null) return;
            _health.Damaged -= OnDamaged;
            _health.Died -= OnDied;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 0.75f, 1f, 0.8f);
            Gizmos.DrawWireSphere(transform.position, detectionRadius);
            Gizmos.color = new Color(1f, 0.7f, 0.2f, 0.8f);
            Gizmos.DrawWireSphere(transform.position, loseRadius);
            Gizmos.color = new Color(1f, 0.25f, 0.2f, 0.9f);
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.9f, attackRange);

            Vector3 forward = transform.forward;
            Quaternion left = Quaternion.Euler(0f, -attackConeAngle * 0.5f, 0f);
            Quaternion right = Quaternion.Euler(0f, attackConeAngle * 0.5f, 0f);
            Gizmos.DrawLine(transform.position + Vector3.up * 0.9f,
                transform.position + Vector3.up * 0.9f + left * forward * attackRange);
            Gizmos.DrawLine(transform.position + Vector3.up * 0.9f,
                transform.position + Vector3.up * 0.9f + right * forward * attackRange);
        }
    }
}
