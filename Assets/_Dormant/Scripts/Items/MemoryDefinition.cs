using System;
using System.Collections.Generic;
using UnityEngine;

namespace Dormant.Items
{
    /// <summary>
    /// A Memory: an item woven into the soul by the Spell and summoned at will.
    /// Create via Assets > Create > Dormant > Memory.
    /// </summary>
    [CreateAssetMenu(menuName = "Dormant/Memory", fileName = "Memory_")]
    public class MemoryDefinition : ScriptableObject
    {
        [Tooltip("Unique id stored in save files. Never change it after release.")]
        public string id;
        public string displayName;
        public Rank rank = Rank.Dormant;
        [Range(1, 9)] public int tier = 1;
        public MemoryType type;
        [TextArea(2, 4)] public string description;
        public List<Enchantment> enchantments = new List<Enchantment>();

        [Header("Requirements to summon (equip / use)")]
        public List<StatRequirement> requirements = new List<StatRequirement>();

        [Header("Stats while equipped")]
        public int bonusDamage;
        public int bonusMaxHealth;
        [Tooltip("0.25 = +25% essence from hits")]
        public float essenceGainBonus;

        [Header("Tool")]
        public ToolEffect toolEffect = ToolEffect.None;
    }
}
