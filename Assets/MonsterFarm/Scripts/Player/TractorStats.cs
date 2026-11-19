using System;
using UnityEngine;
using MonsterFarm.Core;
using MonsterFarm.UI;

namespace MonsterFarm.Player
{
    public class TractorStats : MonoBehaviour
    {
        public int maxHealth = 250;
        public HealthBar healthBar;

        public int CurrentHealth { get; private set; }
        public event Action<int, int> OnHealthChanged;

        bool isDead;

        void Awake()
        {
            CurrentHealth = maxHealth;
            healthBar?.SetValue(CurrentHealth, maxHealth);
        }

        public void TakeDamage(int amount)
        {
            if (isDead || amount <= 0) return;
            CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
            healthBar?.SetValue(CurrentHealth, maxHealth);
            if (CurrentHealth <= 0)
            {
                isDead = true;
                GameManager.Instance.TriggerDefeat();
            }
        }

        public void SetMaxHealth(int newMax)
        {
            maxHealth = newMax;
            CurrentHealth = maxHealth;
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
            healthBar?.SetValue(CurrentHealth, maxHealth);
        }

        public void ResetHealth()
        {
            isDead = false;
            CurrentHealth = maxHealth;
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
            healthBar?.SetValue(CurrentHealth, maxHealth);
        }
    }
}
