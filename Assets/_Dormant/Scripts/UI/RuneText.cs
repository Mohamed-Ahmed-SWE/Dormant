using System.Collections.Generic;
using System.Text;
using Dormant.Items;
using Dormant.Player;
using UnityEngine;

namespace Dormant.UI
{
    /// <summary>
    /// Builds the Spell's rune descriptions (rich text) for Memories, items and Echoes.
    /// Shared by the Memories screen and the rune pages so both read the same way.
    /// </summary>
    public static class RuneText
    {
        public const string Gold = "#A580CA";
        public const string Muted = "#8C78AA";
        public const string Good = "#8FCB8F";
        public const string Bad = "#D97A6C";

        static string K(string key) => $"<color={Gold}>{key}:</color>";

        public static string Memory(MemoryDefinition m, PlayerStats stats, PlayerInventory inv)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"{K("Memory")} [{m.displayName}].");
            sb.AppendLine($"{K("Memory Rank")} {m.rank}.");
            sb.AppendLine($"{K("Memory Tier")} {RankNames.Tier(m.tier)}.");
            sb.AppendLine($"{K("Memory Type")} {m.type}.");
            sb.AppendLine($"{K("Memory Description")} [{m.description}]");

            if (m.enchantments != null && m.enchantments.Count > 0)
            {
                var names = new List<string>();
                foreach (var e in m.enchantments) names.Add($"[{e.name}]");
                sb.AppendLine($"{K("Memory Enchantments")} {string.Join(", ", names)}.");
                foreach (var e in m.enchantments)
                    sb.AppendLine($"<size=24><color={Muted}>   {e.name}: {e.description}</color></size>");
            }

            sb.AppendLine();
            sb.AppendLine($"{K("Requirements")} {Requirements(m, stats)}");

            var bonus = new List<string>();
            if (m.bonusDamage != 0) bonus.Add($"+{m.bonusDamage} damage");
            if (m.bonusMaxHealth != 0) bonus.Add($"+{m.bonusMaxHealth} health");
            if (m.essenceGainBonus != 0) bonus.Add($"+{Mathf.RoundToInt(m.essenceGainBonus * 100)}% essence");
            if (m.toolEffect != ToolEffect.None) bonus.Add($"use: {m.toolEffect}");
            sb.AppendLine($"{K("Effects")} {(bonus.Count == 0 ? "—" : string.Join(", ", bonus))}.");

            if (inv != null)
            {
                string state = inv.IsEquipped(m.id) ? "Summoned (equipped)"
                    : m.type == MemoryType.Tool ? (inv.HotbarSlotOf(m.id) >= 0 ? $"On hotbar slot {inv.HotbarSlotOf(m.id) + 1}" : "Not on the hotbar")
                    : "Resting in your soul";
                sb.AppendLine($"<size=24><color={Muted}>{state}</color></size>");
            }
            return sb.ToString();
        }

        public static string Requirements(MemoryDefinition m, PlayerStats stats)
        {
            if (m.requirements == null || m.requirements.Count == 0) return "—";
            var parts = new List<string>();
            foreach (var r in m.requirements)
            {
                bool ok = stats == null || stats.Meets(r);
                string have = stats != null ? $" ({stats.Get(r.stat)})" : "";
                parts.Add($"<color={(ok ? Good : Bad)}>{r.stat} {r.value}{have}</color>");
            }
            return string.Join(",  ", parts);
        }

        public static string Consumable(ConsumableDefinition c, int count)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"{K("Item")} [{c.displayName}] ×{count}.");
            sb.AppendLine($"{K("Description")} [{c.description}]");
            string effect = c.effect == ConsumableEffect.Heal ? $"Restores {c.amount} health." : $"Restores {c.amount} essence.";
            sb.AppendLine($"{K("Effect")} {effect}");
            sb.AppendLine($"{K("Carry limit")} {c.maxStack}.");
            return sb.ToString();
        }

        public static string Echo(EchoDefinition e)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"{K("Echo")} [{e.displayName}].");
            sb.AppendLine($"{K("Echo Rank")} {e.rank}.");
            sb.AppendLine($"{K("Echo Class")} {e.creatureClass}.");
            sb.AppendLine($"{K("Echo Description")} [{e.description}]");
            return sb.ToString();
        }
    }
}
