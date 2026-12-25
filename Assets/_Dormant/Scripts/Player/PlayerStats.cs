using System;
using Dormant.Combat;
using Dormant.Core;
using Dormant.Items;
using UnityEngine;

namespace Dormant.Player
{
    /// <summary>
    /// The five stats (Strength, Dexterity, Vitality, Spirit, Perception), soul shards and leveling.
    /// Combines stats with equipped Memory bonuses and pushes the results to Health and PlayerCombat.
    ///
    /// Formulas (tune here):
    ///   Strength   +1 melee damage per point above 5
    ///   Dexterity  +3% attack speed and +5 stamina per point above 5
    ///   Vitality   +1 health per 2 points above 5
    ///   Spirit     +10 max essence and +5% essence gain per point above 5
    ///   Perception 2% crit chance per point (crits deal 1.5x)
    /// Raising a stat costs soul shards at a campfire: 30 + 15 x (level - 1), where level = total stats - 24.
    /// </summary>
    [RequireComponent(typeof(Health), typeof(PlayerCombat))]
    public class PlayerStats : MonoBehaviour
    {
        [SerializeField] int baseMaxHealth = 7;
        [SerializeField] float baseMaxEssence = 100f;
        [SerializeField] float baseMaxStamina = 100f;

        public event Action Changed;

        public SaveData Data => GameSession.Current;
        public int Level => TotalPoints() - (StatInfo.Count * StatInfo.StartValue - 1);
        public int NextLevelCost => 30 + 15 * (Level - 1);
        public int Shards => Data != null ? Data.soulShards : 0;

        // derived values (for the rune pages)
        public int DamageBonus { get; private set; }
        public float AttackSpeed { get; private set; } = 1f;
        public int MaxHealth { get; private set; }
        public float MaxEssence { get; private set; }
        public float EssenceGain { get; private set; } = 1f;
        public float CritChance { get; private set; }
        public float MaxStamina { get; private set; }

        Health _health;
        PlayerCombat _combat;
        PlayerInventory _inventory;

        void Awake()
        {
            _health = GetComponent<Health>();
            _combat = GetComponent<PlayerCombat>();
            _inventory = GetComponent<PlayerInventory>();
        }

        void Start()
        {
            EnsureStats();
            Recalculate(refillHealth: true);
            // the Aspect's power (Q / RB) and its Flaw's behaviour
            if (GetComponent<AspectAbility>() == null) gameObject.AddComponent<AspectAbility>();
            if (GetComponent<ShadowArts>() == null) gameObject.AddComponent<ShadowArts>();
            // the bottom bar: weapon slot + Q / E / R abilities + the item slot by the health bars
            if (GetComponent<Dormant.UI.ActionBarUI>() == null) gameObject.AddComponent<Dormant.UI.ActionBarUI>();
        }

        void EnsureStats()
        {
            if (Data == null) return;
            if (Data.stats == null || Data.stats.Length != StatInfo.Count)
            {
                var fresh = new int[StatInfo.Count];
                for (int i = 0; i < fresh.Length; i++)
                    fresh[i] = Data.stats != null && i < Data.stats.Length ? Data.stats[i] : StatInfo.StartValue;
                Data.stats = fresh;
            }
        }

        public int Get(StatType stat)
        {
            if (Data == null) return StatInfo.StartValue;
            EnsureStats();
            return Data.stats[(int)stat];
        }

        int TotalPoints()
        {
            int sum = 0;
            for (int i = 0; i < StatInfo.Count; i++) sum += Get((StatType)i);
            return sum;
        }

        // ---- temporary buffs (Titan's Might): count for damage, speed, stamina... but not for Memory requirements ----
        readonly int[] _tempBonus = new int[StatInfo.Count];

        public int TempBonus(StatType stat) => _tempBonus[(int)stat];
        public int Effective(StatType stat) => Get(stat) + _tempBonus[(int)stat];

        public void SetTempBonus(StatType stat, int amount)
        {
            if (_tempBonus[(int)stat] == amount) return;
            _tempBonus[(int)stat] = amount;
            Recalculate(refillHealth: false);
        }

        public bool Meets(StatRequirement r) => Get(r.stat) >= r.value;

        public bool MeetsAll(MemoryDefinition m)
        {
            if (m == null || m.requirements == null) return true;
            foreach (var r in m.requirements) if (!Meets(r)) return false;
            return true;
        }

        // ---------------------------------------------------------------------
        // Shards + leveling
        // ---------------------------------------------------------------------

        public void AddShards(int amount)
        {
            if (Data == null || amount <= 0) return;
            Data.soulShards += amount;
            Changed?.Invoke();
        }

        public bool CanRaise(StatType stat) =>
            Data != null && Get(stat) < StatInfo.MaxValue && Data.soulShards >= NextLevelCost;

        public bool TryRaise(StatType stat)
        {
            if (!CanRaise(stat)) return false;
            Data.soulShards -= NextLevelCost;
            Data.stats[(int)stat]++;
            Recalculate(refillHealth: false);
            return true;
        }

        // ---------------------------------------------------------------------
        // Apply
        // ---------------------------------------------------------------------

        /// <summary>Stats + equipped Memory bonuses -> Health and PlayerCombat.</summary>
        public void Recalculate(bool refillHealth)
        {
            if (Data == null) return;
            int str = Effective(StatType.Strength) - StatInfo.StartValue;
            int dex = Effective(StatType.Dexterity) - StatInfo.StartValue;
            int vit = Effective(StatType.Vitality) - StatInfo.StartValue;
            int spi = Effective(StatType.Spirit) - StatInfo.StartValue;
            int per = Effective(StatType.Perception);

            int gearDamage = 0, gearHealth = 0;
            float gearEssence = 0f;
            if (_inventory != null)
            {
                foreach (var m in _inventory.EquippedMemories())
                {
                    gearDamage += m.bonusDamage;
                    gearHealth += m.bonusMaxHealth;
                    gearEssence += m.essenceGainBonus;
                }
            }

            // the Aspect awakened in the First Nightmare (abilities + Flaw), see AspectCatalog
            var aspect = AspectCatalog.Find(Data.aspect) ?? new AspectInfo();

            DamageBonus = Mathf.Max(0, str) + gearDamage + aspect.damage;
            AttackSpeed = Mathf.Clamp(1f + 0.03f * dex + aspect.attackSpeed, 0.7f, 1.8f);
            MaxHealth = Mathf.Max(1, baseMaxHealth + Mathf.Max(0, vit) / 2 + gearHealth + aspect.maxHealth);
            MaxEssence = baseMaxEssence + 10f * Mathf.Max(0, spi);
            EssenceGain = 1f + 0.05f * Mathf.Max(0, spi) + gearEssence + aspect.essenceGain;
            CritChance = Mathf.Clamp01(0.02f * per + aspect.crit);
            MaxStamina = Mathf.Max(30f, baseMaxStamina + 5f * Mathf.Max(0, dex) + aspect.maxStamina);

            _combat.DamageBonus = DamageBonus;
            _combat.AttackSpeedMultiplier = AttackSpeed;
            _combat.EssenceGainMultiplier = EssenceGain;
            _combat.CritChance = CritChance;
            _combat.SetMaxEssence(MaxEssence);
            _combat.SetMaxStamina(MaxStamina);
            _health.SetMax(MaxHealth, refillHealth);
            Changed?.Invoke();
        }
    }
}
