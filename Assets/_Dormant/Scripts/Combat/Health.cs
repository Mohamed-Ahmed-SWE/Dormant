using System;
using UnityEngine;

namespace Dormant.Combat
{
    /// <summary>
    /// Shared health for the player, enemies and bosses.
    /// </summary>
    public class Health : MonoBehaviour
    {
        [SerializeField] int maxHealth = 5;

        public int Max => maxHealth;
        public int Current { get; private set; }
        public bool IsDead => Current <= 0;
        public bool IsInvulnerable => Time.time < _invulnerableUntil;
        public Func<int, GameObject, int> DamageFilter { get; set; }

        /// <summary>(amount, source)</summary>
        public event Action<int, GameObject> Damaged;
        public event Action Died;
        public event Action Changed;

        float _invulnerableUntil;

        void Awake() => Current = maxHealth;

        public void SetMax(int value, bool refill = true)
        {
            maxHealth = Mathf.Max(1, value);
            if (refill) Current = maxHealth;
            else Current = Mathf.Min(Current, maxHealth);
            Changed?.Invoke();
        }

        public void SetInvulnerable(float seconds) =>
            _invulnerableUntil = Mathf.Max(_invulnerableUntil, Time.time + seconds);

        /// <returns>true if the damage landed.</returns>
        public bool TakeDamage(int amount, GameObject source)
        {
            if (IsDead || IsInvulnerable || amount <= 0) return false;
            if (DamageFilter != null) amount = Mathf.Max(0, DamageFilter(amount, source));
            if (amount <= 0) return false;
            Current = Mathf.Max(0, Current - amount);
            Damaged?.Invoke(amount, source);
            Dormant.UI.CreatureBars.Hurt(this, source);
            Changed?.Invoke();
            if (Current == 0) Died?.Invoke();
            return true;
        }

        public void Heal(int amount)
        {
            if (IsDead || amount <= 0) return;
            Current = Mathf.Min(maxHealth, Current + amount);
            Changed?.Invoke();
        }

        public void ResetHealth()
        {
            Current = maxHealth;
            _invulnerableUntil = 0f;
            Changed?.Invoke();
        }
    }
}
