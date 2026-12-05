using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlmostDelivered.Combat
{
    public sealed class ActorHealth : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float maxHealth = 100f;
        private readonly HashSet<object> invulnerabilitySources = new HashSet<object>();
        private static readonly object LegacyInvulnerabilitySource = new object();
        private bool networkReplica;

        public float MaxHealth => maxHealth;
        public float CurrentHealth { get; private set; } = 100f;
        public bool IsDead => CurrentHealth <= 0f;
        public bool IsInvulnerable => invulnerabilitySources.Count > 0;
        public float CurrentShield { get; private set; }
        public event Action<float, float> HealthChanged;
        public event Action<float> ShieldChanged;
        public event Action Died;

        private void Awake()
        {
            CurrentHealth = maxHealth;
        }

        public void SetInvulnerable(bool value) => SetInvulnerable(LegacyInvulnerabilitySource, value);

        public void SetNetworkReplica(bool value) => networkReplica = value;

        public void ApplyNetworkSnapshot(float current, float maximum)
        {
            if (float.IsNaN(current) || float.IsInfinity(current) ||
                float.IsNaN(maximum) || float.IsInfinity(maximum) || maximum <= 0f)
                return;
            var wasDead = IsDead;
            maxHealth = maximum;
            CurrentHealth = Mathf.Clamp(current, 0f, maximum);
            HealthChanged?.Invoke(CurrentHealth, maxHealth);
            if (!wasDead && IsDead) Died?.Invoke();
        }

        public void SetInvulnerable(object source, bool value)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (value) invulnerabilitySources.Add(source);
            else invulnerabilitySources.Remove(source);
        }

        public void SetShield(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value < 0f)
                throw new ArgumentOutOfRangeException(nameof(value));
            CurrentShield = value;
            ShieldChanged?.Invoke(CurrentShield);
        }

        public void ConfigureMaximum(float maximum, bool refill = true, bool preserveRatio = false)
        {
            if (float.IsNaN(maximum) || float.IsInfinity(maximum) || maximum <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(maximum));
            }

            var previousRatio = maxHealth > 0f ? Mathf.Clamp01(CurrentHealth / maxHealth) : 1f;
            maxHealth = maximum;
            CurrentHealth = preserveRatio ? previousRatio * maximum :
                refill ? maximum : Mathf.Min(CurrentHealth, maximum);
            HealthChanged?.Invoke(CurrentHealth, maxHealth);
        }

        public void ApplyDamage(float damage)
        {
            if (float.IsNaN(damage) || float.IsInfinity(damage) || damage < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(damage));
            }

            if (networkReplica || IsDead || IsInvulnerable)
            {
                return;
            }

            if (CurrentShield > 0f)
            {
                var absorbed = Mathf.Min(CurrentShield, damage);
                CurrentShield -= absorbed;
                damage -= absorbed;
                ShieldChanged?.Invoke(CurrentShield);
                if (damage <= 0f) return;
            }

            CurrentHealth = Mathf.Max(0f, CurrentHealth - damage);
            HealthChanged?.Invoke(CurrentHealth, maxHealth);
            if (IsDead)
            {
                Died?.Invoke();
            }
        }

        public float Heal(float amount)
        {
            if (float.IsNaN(amount) || float.IsInfinity(amount) || amount < 0f)
                throw new ArgumentOutOfRangeException(nameof(amount));
            if (IsDead || amount <= 0f) return 0f;
            var previous = CurrentHealth;
            CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
            if (CurrentHealth > previous) HealthChanged?.Invoke(CurrentHealth, maxHealth);
            return CurrentHealth - previous;
        }
    }
}
