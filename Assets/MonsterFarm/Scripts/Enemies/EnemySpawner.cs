using UnityEngine;
using MonsterFarm.Core;
using MonsterFarm.Data;

namespace MonsterFarm.Enemies
{
    public class EnemySpawner : MonoBehaviour
    {
        public enum EnemyType { Basic, Fast, Tank, Boss }

        public ArenaBounds bounds;

        public GameObject basicPrefab;
        public GameObject fastPrefab;
        public GameObject tankPrefab;
        public GameObject bossPrefab;

        public EnemyData basicData;
        public EnemyData fastData;
        public EnemyData tankData;
        public EnemyData bossData;

        public Enemy Spawn(EnemyType type)
        {
            GameObject prefab;
            EnemyData data;
            switch (type)
            {
                case EnemyType.Fast: prefab = fastPrefab; data = fastData; break;
                case EnemyType.Tank: prefab = tankPrefab; data = tankData; break;
                case EnemyType.Boss: prefab = bossPrefab; data = bossData; break;
                default: prefab = basicPrefab; data = basicData; break;
            }

            Vector3 pos = bounds != null ? bounds.RandomEdgePoint(type == EnemyType.Boss ? 5f : 3f) : Vector3.zero;
            Vector3 lookDir = -pos.normalized;
            if (lookDir.sqrMagnitude < 0.0001f) lookDir = Vector3.forward;

            GameObject obj = Instantiate(prefab, pos, Quaternion.LookRotation(lookDir));
            Enemy enemy = obj.GetComponent<Enemy>();
            enemy.Init(data);
            return enemy;
        }
    }
}
