using UnityEngine;
using MonsterFarm.Core;

namespace MonsterFarm.Enemies
{
    // Deliberately simple and reliable: idle -> chase player -> attack in range -> die.
    // No wandering, no navmesh -- the arena is open and this is cheap on mobile.
    [RequireComponent(typeof(Enemy))]
    public class EnemyAI : MonoBehaviour
    {
        Enemy enemy;
        float attackTimer;

        public bool IsMoving { get; private set; }
        public bool IsInAttackRange { get; private set; }
        public event System.Action OnAttack;

        void Awake()
        {
            enemy = GetComponent<Enemy>();
        }

        void Update()
        {
            if (!enemy.IsAlive || GameManager.Instance == null) { IsMoving = false; IsInAttackRange = false; return; }
            var gs = GameManager.Instance.State;
            if (gs != GameState.Playing && gs != GameState.Boss) { IsMoving = false; IsInAttackRange = false; return; }

            Transform playerT = GameManager.Instance.PlayerTransform;
            if (playerT == null) { IsMoving = false; IsInAttackRange = false; return; }

            Vector3 toPlayer = playerT.position - transform.position;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;

            if (dist > 0.05f)
            {
                Quaternion look = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, look, 8f * Time.deltaTime);
            }

            if (dist <= enemy.data.attackRange)
            {
                IsMoving = false;
                IsInAttackRange = true;
                attackTimer -= Time.deltaTime;
                if (attackTimer <= 0f)
                {
                    attackTimer = Mathf.Max(0.2f, enemy.data.attackInterval);
                    GameManager.Instance.PlayerStats.TakeDamage(enemy.data.damage);
                    OnAttack?.Invoke();
                }
            }
            else
            {
                IsMoving = true;
                IsInAttackRange = false;
                transform.position += toPlayer.normalized * enemy.data.moveSpeed * Time.deltaTime;
            }
        }
    }
}
