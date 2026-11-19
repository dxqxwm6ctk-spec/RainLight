using UnityEngine;

namespace MonsterFarm.Data
{
    [CreateAssetMenu(fileName = "EnemyData", menuName = "MonsterFarm/Enemy Data")]
    public class EnemyData : ScriptableObject
    {
        public string displayName = "Basic Monster";
        public int maxHp = 50;
        public float moveSpeed = 1.5f;
        public int damage = 5;
        public float attackRange = 1.5f;
        public float attackInterval = 1f;
        public int coinReward = 10;
        public float scale = 1f;
        public bool isBoss = false;
    }
}
