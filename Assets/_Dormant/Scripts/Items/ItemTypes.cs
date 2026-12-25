using System;
using System.Collections.Generic;
using UnityEngine;

namespace Dormant.Items
{
    /// <summary>Ranks shared by humans, Aspects and Memories (creatures use their own names for display).</summary>
    public enum Rank { Dormant, Awakened, Ascended, Transcendent, Supreme, Sacred, Divine }

    public enum MemoryType { Weapon, Armor, Charm, Tool }

    /// <summary>Active effect of a Tool Memory used from the hotbar.</summary>
    public enum ToolEffect { None, Lantern, Gun }

    public enum ConsumableEffect { Heal, RestoreEssence }

    /// <summary>The player's five stats. Order matters: it matches SaveData.stats.</summary>
    public enum StatType { Strength, Dexterity, Vitality, Spirit, Perception }

    [Serializable]
    public class StatRequirement
    {
        public StatType stat;
        public int value;
    }

    public static class StatInfo
    {
        public const int Count = 5;
        public const int StartValue = 5;
        public const int MaxValue = 40;

        public static string Short(StatType s) => s switch
        {
            StatType.Strength => "STR",
            StatType.Dexterity => "DEX",
            StatType.Vitality => "VIT",
            StatType.Spirit => "SPI",
            _ => "PER",
        };

        public static string Effect(StatType s) => s switch
        {
            StatType.Strength => "Melee damage. Heavy Memories demand it.",
            StatType.Dexterity => "Attack speed and stamina. Light, quick Memories demand it.",
            StatType.Vitality => "Health: +1 for every 2 points.",
            StatType.Spirit => "Essence capacity and essence gained from hits.",
            _ => "Critical hit chance. Some Tools demand it.",
        };
    }

    [Serializable]
    public class Enchantment
    {
        public string name;
        [TextArea] public string description;
    }

    public static class RankNames
    {
        static readonly string[] Roman = { "", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX" };
        public static string Tier(int tier) => tier >= 1 && tier <= 9 ? Roman[tier] : tier.ToString();
    }
}
