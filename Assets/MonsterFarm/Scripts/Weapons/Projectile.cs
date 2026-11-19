using UnityEngine;
using MonsterFarm.Core;
using MonsterFarm.Enemies;

namespace MonsterFarm.Weapons
{
    // Homes toward a cached target point rather than relying on a physics trigger --
    // simpler, cheaper on mobile, and immune to fast-projectile tunneling issues.
    public class Projectile : MonoBehaviour
    {
        public GameObject hitVfxPrefab;
        public float maxLifetime = 3f;
        public float hitDistance = 0.4f;

        Enemy target;
        int damage;
        float speed;
        Vector3 lastKnownPos;
        float life;
        ObjectPool pool;

        public void Launch(Enemy targetEnemy, int dmg, float projSpeed, ObjectPool sourcePool)
        {
            target = targetEnemy;
            damage = dmg;
            speed = projSpeed;
            pool = sourcePool;
            lastKnownPos = targetEnemy.transform.position + Vector3.up * 0.8f;
            life = 0f;
        }

        void Update()
        {
            life += Time.deltaTime;
            if (target != null && target.IsAlive)
            {
                lastKnownPos = target.transform.position + Vector3.up * 0.8f;
            }

            Vector3 toTarget = lastKnownPos - transform.position;
            float dist = toTarget.magnitude;

            if (dist <= hitDistance || life >= maxLifetime)
            {
                if (dist <= hitDistance && target != null && target.IsAlive)
                {
                    target.TakeDamage(damage);
                    if (hitVfxPrefab != null) Instantiate(hitVfxPrefab, transform.position, Quaternion.identity);
                    AudioManager.Instance?.Play(SfxId.EnemyHit);
                }
                ReturnToPool();
                return;
            }

            Vector3 dir = toTarget.normalized;
            transform.position += dir * speed * Time.deltaTime;
            transform.forward = dir;
        }

        void ReturnToPool()
        {
            target = null;
            if (pool != null) pool.Release(gameObject);
            else gameObject.SetActive(false);
        }
    }
}
