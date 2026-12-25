using UnityEngine;

namespace Dormant.Enemies
{
    public enum EnemyType
    {
        DrownedAcolyte,
        BellHound,
        CarapaceScavenger,
        PaleWarden,
        Fragment
    }

    public enum EnemyRank
    {
        Normal,
        Awakened
    }

    public sealed class EnemyPreset
    {
        public readonly int MaxHealth;
        public readonly int Damage;
        public readonly float MoveSpeed;
        public readonly float ChaseSpeed;
        public readonly float DetectionRadius;
        public readonly float AttackRange;
        public readonly float WindUp;
        public readonly float AttackActive;
        public readonly float Recover;
        public readonly float Cooldown;
        public readonly float StaggerTime;
        public readonly float StaggerResist;
        public readonly float AttackLungeDistance;
        public readonly float AttackConeAngle;

        internal EnemyPreset(
            int maxHealth,
            int damage,
            float moveSpeed,
            float chaseSpeed,
            float detectionRadius,
            float attackRange,
            float windUp,
            float attackActive,
            float recover,
            float cooldown,
            float staggerTime,
            float staggerResist,
            float attackLungeDistance,
            float attackConeAngle)
        {
            MaxHealth = maxHealth;
            Damage = damage;
            MoveSpeed = moveSpeed;
            ChaseSpeed = chaseSpeed;
            DetectionRadius = detectionRadius;
            AttackRange = attackRange;
            WindUp = windUp;
            AttackActive = attackActive;
            Recover = recover;
            Cooldown = cooldown;
            StaggerTime = staggerTime;
            StaggerResist = staggerResist;
            AttackLungeDistance = attackLungeDistance;
            AttackConeAngle = attackConeAngle;
        }
    }

    public static class EnemyPresets
    {
        static readonly EnemyPreset DrownedAcolyte = new EnemyPreset(
            45, 1, 1.15f, 2.6f, 11f, 1.8f, 0.9f, 0.26f, 0.9f, 0.85f, 0.55f, 0f, 0f, 105f);

        static readonly EnemyPreset BellHound = new EnemyPreset(
            45, 1, 3.8f, 6.5f, 14f, 2.4f, 0.4f, 0.38f, 0.45f, 0.7f, 0.35f, 0.12f, 3f, 100f);

        static readonly EnemyPreset CarapaceScavenger = new EnemyPreset(
            95, 2, 1.2f, 2.3f, 9f, 2.2f, 1.2f, 0.34f, 1.15f, 1.2f, 0.4f, 0.82f, 0f, 155f);

        // Pale Warden: a ~2.75 m knuckle-walker (1.5x the player). Telegraphed overhead rake, hard to stagger.
        static readonly EnemyPreset PaleWarden = new EnemyPreset(
            220, 2, 1.3f, 3f, 14f, 2.6f, 0.8f, 0.3f, 0.8f, 1.2f, 0.4f, 0.55f, 0.8f, 110f);

        // The Fragment: a ~4.3 m blade-armed hexapod that roams in groups. Its own brain (FragmentBrain) fights;
        // only health, damage cap (2) and detection come from here.
        static readonly EnemyPreset Fragment = new EnemyPreset(
            320, 2, 1.4f, 2.6f, 15f, 4f, 0.8f, 0.3f, 0.8f, 1.2f, 0.4f, 0.75f, 0f, 120f);

        public static EnemyPreset Get(EnemyType type)
        {
            switch (type)
            {
                case EnemyType.Fragment:
                    return Fragment;
                case EnemyType.PaleWarden:
                    return PaleWarden;
                case EnemyType.DrownedAcolyte:
                    return DrownedAcolyte;
                case EnemyType.BellHound:
                    return BellHound;
                case EnemyType.CarapaceScavenger:
                    return CarapaceScavenger;
                default:
                    Debug.LogWarning($"[EnemyPresets] Unknown enemy type '{type}', using DrownedAcolyte.");
                    return DrownedAcolyte;
            }
        }

        public static void Apply(EnemyBrain brain, EnemyType type)
        {
            if (brain == null) return;
            brain.ApplyPreset(type, Get(type));
        }
    }
}
