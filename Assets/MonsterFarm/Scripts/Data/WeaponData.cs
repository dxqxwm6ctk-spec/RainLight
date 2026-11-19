using UnityEngine;

namespace MonsterFarm.Data
{
    [CreateAssetMenu(fileName = "WeaponData", menuName = "MonsterFarm/Weapon Data")]
    public class WeaponData : ScriptableObject
    {
        public int damage = 20;
        public float range = 12f;
        public float fireRate = 2f;
        public float projectileSpeed = 15f;
    }
}
