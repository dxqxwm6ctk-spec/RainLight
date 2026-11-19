using System;
using System.Collections.Generic;
using UnityEngine;
using MonsterFarm.Core;
using MonsterFarm.Data;
using MonsterFarm.UI;

namespace MonsterFarm.Enemies
{
    public class Enemy : MonoBehaviour
    {
        public static readonly List<Enemy> ActiveEnemies = new List<Enemy>();

        public EnemyData data;
        public GameObject deathVfxPrefab;
        public HealthBar healthBar;

        public int CurrentHealth { get; private set; }
        public bool IsAlive { get; private set; } = true;
        public bool IsBoss => data != null && data.isBoss;

        public event Action<int, int> OnHealthChanged;
        public event Action<Enemy> OnDeath;

        Vector3 baseScale = Vector3.one;
        float hitPulseTimer;
        const float HitPulseDuration = 0.12f;

        public void Init(EnemyData enemyData)
        {
            data = enemyData;
            CurrentHealth = data.maxHp;
            IsAlive = true;
            transform.localScale = Vector3.one * data.scale;
            baseScale = transform.localScale;
            healthBar?.SetValue(CurrentHealth, data.maxHp);
            if (healthBar != null) healthBar.followTarget = transform;
        }

        void OnEnable()
        {
            if (!ActiveEnemies.Contains(this)) ActiveEnemies.Add(this);
        }

        void OnDisable()
        {
            ActiveEnemies.Remove(this);
        }

        void Update()
        {
            if (hitPulseTimer > 0f)
            {
                hitPulseTimer -= Time.deltaTime;
                float t = Mathf.Clamp01(hitPulseTimer / HitPulseDuration);
                transform.localScale = baseScale * (1f + 0.15f * t);
            }
        }

        public void TakeDamage(int amount)
        {
            if (!IsAlive || amount <= 0) return;
            CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
            hitPulseTimer = HitPulseDuration;
            OnHealthChanged?.Invoke(CurrentHealth, data.maxHp);
            healthBar?.SetValue(CurrentHealth, data.maxHp);
            if (CurrentHealth <= 0) Die();
        }

        void Die()
        {
            if (!IsAlive) return;
            IsAlive = false;
            CoinManager.Instance.AddCoins(data.coinReward);
            if (deathVfxPrefab != null) Instantiate(deathVfxPrefab, transform.position, Quaternion.identity);
            AudioManager.Instance?.Play(IsBoss ? SfxId.BossDeath : SfxId.EnemyDeath);
            OnDeath?.Invoke(this);
            Destroy(gameObject, 0.05f);
        }
    }
}
