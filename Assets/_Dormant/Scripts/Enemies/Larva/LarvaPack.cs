using System.Collections.Generic;
using UnityEngine;

namespace Dormant.Enemies
{
    /// <summary>
    /// Group coordination for Mountain King's Larvae: one committed attacker at a time, never two leaps at once,
    /// a minimum gap between attack starts. The others keep stalking and flanking (MountainKingLarvaBrain).
    /// </summary>
    public static class LarvaPack
    {
        public const int MaxCommitted = 1;
        public const float MinGap = 0.6f;

        static readonly HashSet<MountainKingLarvaBrain> Committed = new HashSet<MountainKingLarvaBrain>();
        public static readonly List<MountainKingLarvaBrain> All = new List<MountainKingLarvaBrain>();
        static float _lastStart = -99f;
        static bool _leaping;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Committed.Clear(); All.Clear(); _lastStart = -99f; _leaping = false; _primary = null; _primaryUntil = 0f; }

        public static bool TryCommit(MountainKingLarvaBrain who, bool leap)
        {
            Committed.RemoveWhere(b => b == null || b.IsDead || !b.isActiveAndEnabled);
            if (Committed.Contains(who)) return true;
            if (Committed.Count >= MaxCommitted || Time.time - _lastStart < MinGap) return false;
            if (leap && _leaping) return false;
            Committed.Add(who); _lastStart = Time.time; if (leap) _leaping = true;
            return true;
        }

        public static void Release(MountainKingLarvaBrain who, bool leap)
        {
            Committed.Remove(who); if (leap) _leaping = false;
        }

        public static int CommittedCount => Committed.Count;

        // one primary attacker among the larvae near the player; the role rotates every 4-6 s so the flankers stay a threat
        static MountainKingLarvaBrain _primary; static float _primaryUntil;
        public const float FightRadius = 12f;

        public static bool IsPrimary(MountainKingLarvaBrain who, Vector3 player)
        {
            bool valid = _primary != null && !_primary.IsDead && _primary.isActiveAndEnabled && Flat(_primary.transform.position - player) < FightRadius;
            if (!valid || Time.time > _primaryUntil)
            {
                var near = new List<MountainKingLarvaBrain>();
                foreach (var b in All) if (b != null && !b.IsDead && b.isActiveAndEnabled && Flat(b.transform.position - player) < FightRadius) near.Add(b);
                if (near.Count == 0) return true;
                MountainKingLarvaBrain pick = null;
                if (valid && near.Count > 1) { do pick = near[Random.Range(0, near.Count)]; while (pick == _primary); }   // rotate
                else { float best = float.MaxValue; foreach (var b in near) { float d = Flat(b.transform.position - player); if (d < best) { best = d; pick = b; } } }
                if (_primary != null && Committed.Contains(_primary) && pick != _primary) pick = _primary;       // never mid-attack
                _primary = pick; _primaryUntil = Time.time + Random.Range(4f, 6f);
            }
            return who == _primary || Flat(who.transform.position - player) >= FightRadius;
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }
    }
}
