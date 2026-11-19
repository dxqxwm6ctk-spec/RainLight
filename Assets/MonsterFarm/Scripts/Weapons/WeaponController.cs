using UnityEngine;
using MonsterFarm.Core;
using MonsterFarm.Enemies;

namespace MonsterFarm.Weapons
{
    public class WeaponController : MonoBehaviour
    {
        public Transform turret;
        public Transform muzzle;
        public GameObject projectilePrefab;
        public ParticleSystem muzzleFlash;

        public int damage = 20;
        public float range = 12f;
        public float fireRate = 2f;
        public float projectileSpeed = 15f;
        public float turnSpeed = 8f;

        ObjectPool projectilePool;
        Enemy currentTarget;
        float fireTimer;

        void Awake()
        {
            projectilePool = ObjectPool.CreateRuntime(projectilePrefab, 20, transform);
        }

        void Update()
        {
            if (GameManager.Instance == null) return;
            var state = GameManager.Instance.State;
            if (state != GameState.Playing && state != GameState.Boss) return;

            FindTarget();
            AimAtTarget();

            fireTimer -= Time.deltaTime;
            if (currentTarget != null && fireTimer <= 0f)
            {
                Fire();
                fireTimer = 1f / Mathf.Max(0.01f, fireRate);
            }
        }

        void FindTarget()
        {
            if (currentTarget != null && (!currentTarget.IsAlive || Vector3.Distance(currentTarget.transform.position, transform.position) > range))
            {
                currentTarget = null;
            }
            if (currentTarget != null) return;

            float bestDist = float.MaxValue;
            Enemy best = null;
            foreach (var e in Enemy.ActiveEnemies)
            {
                if (e == null || !e.IsAlive) continue;
                float d = Vector3.Distance(e.transform.position, transform.position);
                if (d <= range && d < bestDist)
                {
                    bestDist = d;
                    best = e;
                }
            }
            currentTarget = best;
        }

        void AimAtTarget()
        {
            if (currentTarget == null || turret == null) return;
            Vector3 dir = currentTarget.transform.position - turret.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) return;
            Quaternion targetRot = Quaternion.LookRotation(dir);
            turret.rotation = Quaternion.Slerp(turret.rotation, targetRot, turnSpeed * Time.deltaTime);
        }

        void Fire()
        {
            if (currentTarget == null || muzzle == null) return;
            GameObject obj = projectilePool.Get(muzzle.position, muzzle.rotation);
            var proj = obj.GetComponent<Projectile>();
            proj.Launch(currentTarget, damage, projectileSpeed, projectilePool);
            if (muzzleFlash != null) muzzleFlash.Play();
            AudioManager.Instance?.Play(SfxId.WeaponFire);
        }

        public void SetDamage(int newDamage)
        {
            damage = newDamage;
        }
    }
}
