using System;
using UnityEngine;
using MonsterFarm.Player;
using MonsterFarm.Weapons;

namespace MonsterFarm.Core
{
    // Two flat upgrade tracks (weapon damage, tractor HP), three tiers each.
    // Small fixed table -- a ScriptableObject per tier would be ceremony without benefit here.
    public class UpgradeManager : MonoBehaviour
    {
        [Header("Weapon Damage Tiers")]
        public int[] weaponDamageTiers = { 20, 30, 45 };
        public int[] weaponUpgradeCosts = { 100, 200 };

        [Header("Tractor HP Tiers")]
        public int[] tractorHpTiers = { 250, 350, 500 };
        public int[] tractorUpgradeCosts = { 100, 200 };

        public int WeaponLevel { get; private set; }
        public int TractorLevel { get; private set; }

        public event Action OnUpgradesChanged;

        WeaponController weapon;
        TractorStats tractor;

        public void Init(WeaponController weaponRef, TractorStats tractorRef)
        {
            weapon = weaponRef;
            tractor = tractorRef;
            ApplyCurrentLevels();
        }

        public int CurrentWeaponDamage => weaponDamageTiers[WeaponLevel];
        public int NextWeaponDamage => WeaponLevel < weaponDamageTiers.Length - 1 ? weaponDamageTiers[WeaponLevel + 1] : CurrentWeaponDamage;
        public int WeaponUpgradeCost => WeaponLevel < weaponUpgradeCosts.Length ? weaponUpgradeCosts[WeaponLevel] : -1;
        public bool WeaponMaxed => WeaponLevel >= weaponDamageTiers.Length - 1;

        public int CurrentTractorHp => tractorHpTiers[TractorLevel];
        public int NextTractorHp => TractorLevel < tractorHpTiers.Length - 1 ? tractorHpTiers[TractorLevel + 1] : CurrentTractorHp;
        public int TractorUpgradeCost => TractorLevel < tractorUpgradeCosts.Length ? tractorUpgradeCosts[TractorLevel] : -1;
        public bool TractorMaxed => TractorLevel >= tractorHpTiers.Length - 1;

        public bool TryUpgradeWeapon()
        {
            if (WeaponMaxed || !CoinManager.Instance.TrySpend(WeaponUpgradeCost)) return false;
            WeaponLevel++;
            ApplyCurrentLevels();
            OnUpgradesChanged?.Invoke();
            return true;
        }

        public bool TryUpgradeTractor()
        {
            if (TractorMaxed || !CoinManager.Instance.TrySpend(TractorUpgradeCost)) return false;
            TractorLevel++;
            ApplyCurrentLevels();
            OnUpgradesChanged?.Invoke();
            return true;
        }

        void ApplyCurrentLevels()
        {
            if (weapon != null) weapon.SetDamage(CurrentWeaponDamage);
            if (tractor != null) tractor.SetMaxHealth(CurrentTractorHp);
        }
    }
}
