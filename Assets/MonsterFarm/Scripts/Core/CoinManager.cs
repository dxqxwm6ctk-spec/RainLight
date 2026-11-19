using System;
using UnityEngine;

namespace MonsterFarm.Core
{
    public class CoinManager : MonoBehaviour
    {
        public static CoinManager Instance { get; private set; }

        [SerializeField] int startingCoins = 500;
        public int Coins { get; private set; }
        public event Action<int> OnCoinsChanged;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Coins = startingCoins;
        }

        public void AddCoins(int amount)
        {
            if (amount <= 0) return;
            Coins += amount;
            OnCoinsChanged?.Invoke(Coins);
        }

        public bool TrySpend(int amount)
        {
            if (amount <= 0 || Coins < amount) return false;
            Coins -= amount;
            OnCoinsChanged?.Invoke(Coins);
            return true;
        }
    }
}
