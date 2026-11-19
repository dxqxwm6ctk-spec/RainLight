using UnityEngine;

namespace MonsterFarm.Enemies
{
    // Cosmetic-only idle bob that telegraphs the boss as a bigger threat.
    // Hit reactions and death VFX are handled generically by Enemy.cs.
    [RequireComponent(typeof(Enemy))]
    public class BossController : MonoBehaviour
    {
        public Transform visualRoot;
        public float bobHeight = 0.15f;
        public float bobSpeed = 1.5f;

        Enemy enemy;
        Vector3 baseLocalPos;

        void Awake()
        {
            enemy = GetComponent<Enemy>();
            if (visualRoot == null) visualRoot = transform;
            baseLocalPos = visualRoot.localPosition;
        }

        void Update()
        {
            if (enemy != null && !enemy.IsAlive) return;
            float y = Mathf.Sin(Time.time * bobSpeed) * bobHeight;
            visualRoot.localPosition = baseLocalPos + Vector3.up * y;
        }
    }
}
