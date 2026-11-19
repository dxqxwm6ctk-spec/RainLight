using UnityEngine;

namespace MonsterFarm.Enemies
{
    // These imported creature meshes have no skeleton/rig (single static mesh, no bones),
    // so true per-limb animation (an actual stepping leg, a swinging arm) isn't achievable
    // without fully rigging and skinning each model -- a separate, much larger undertaking.
    // This drives the whole body with a layered procedural gait instead: a two-beat stride
    // bob, hip sway, a forward/back lean per step, and per-footfall squash-and-stretch, plus
    // a quick lunge-and-recover on every attack tick. It reads as real locomotion at a glance
    // without a rig, and stays cheap (pure transform math, no per-frame mesh writes).
    [RequireComponent(typeof(Enemy))]
    public class CreatureLocomotion : MonoBehaviour
    {
        [Header("Stride")]
        public Transform visualRoot;
        public float bobHeight = 0.06f;
        public float strideSpeed = 7f;
        public float hipSwayAmount = 0.03f;
        public float yawSwayAngle = 7f;
        public float leanAngle = 5f;
        public float squashAmount = 0.06f;

        [Header("Idle")]
        public float idleBobHeight = 0.015f;
        public float idleBobSpeed = 1.6f;

        [Header("Attack lunge")]
        public float lungeDistance = 0.12f;
        public float lungeDuration = 0.22f;

        Enemy enemy;
        EnemyAI ai;
        Vector3 baseLocalPos;
        Quaternion baseLocalRot;
        Vector3 baseLocalScale;
        float cycle;
        float blend; // 0 = idle, 1 = full stride, smoothed
        float lungeT = -1f; // -1 = not lunging

        void Awake()
        {
            enemy = GetComponent<Enemy>();
            ai = GetComponent<EnemyAI>();
            if (visualRoot == null) visualRoot = transform;
            baseLocalPos = visualRoot.localPosition;
            baseLocalRot = visualRoot.localRotation;
            baseLocalScale = visualRoot.localScale;
            if (ai != null) ai.OnAttack += HandleAttack;
        }

        void OnDestroy()
        {
            if (ai != null) ai.OnAttack -= HandleAttack;
        }

        void HandleAttack()
        {
            lungeT = 0f;
        }

        void Update()
        {
            if (!enemy.IsAlive) return;

            bool moving = ai != null && ai.IsMoving;
            blend = Mathf.MoveTowards(blend, moving ? 1f : 0f, Time.deltaTime * 4f);
            cycle += Time.deltaTime * strideSpeed * (0.4f + 0.6f * blend);

            // Two-beat walk bob (down-up-down-up per full stride) plus a lighter idle breathing motion.
            float strideBob = Mathf.Abs(Mathf.Sin(cycle)) * bobHeight;
            float idleBob = Mathf.Sin(Time.time * idleBobSpeed) * idleBobHeight;
            float bob = Mathf.Lerp(idleBob, strideBob, blend);

            float hipSway = Mathf.Sin(cycle) * hipSwayAmount * blend;
            float yawSway = Mathf.Sin(cycle) * yawSwayAngle * blend;
            float lean = Mathf.Abs(Mathf.Cos(cycle)) * leanAngle * blend;

            // Footfall squash: brief compression right as the bob hits its low point each step.
            float footfall = Mathf.Clamp01(1f - Mathf.Abs(Mathf.Sin(cycle))) * blend;
            float squash = footfall * footfall * squashAmount;

            Vector3 pos = baseLocalPos + new Vector3(hipSway, bob, 0f);
            Quaternion rot = baseLocalRot * Quaternion.Euler(lean, 0f, yawSway);
            Vector3 scale = new Vector3(
                baseLocalScale.x * (1f + squash),
                baseLocalScale.y * (1f - squash),
                baseLocalScale.z * (1f + squash));

            // Attack lunge overrides position with a quick forward-and-back thrust.
            if (lungeT >= 0f)
            {
                lungeT += Time.deltaTime;
                float t = lungeT / lungeDuration;
                if (t >= 1f)
                {
                    lungeT = -1f;
                }
                else
                {
                    float curve = Mathf.Sin(t * Mathf.PI); // out and back
                    pos += Vector3.forward * lungeDistance * curve;
                    rot *= Quaternion.Euler(-curve * 10f, 0f, 0f);
                }
            }

            visualRoot.localPosition = pos;
            visualRoot.localRotation = rot;
            visualRoot.localScale = scale;
        }
    }
}
