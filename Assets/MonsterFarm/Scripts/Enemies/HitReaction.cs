using UnityEngine;

namespace MonsterFarm.Enemies
{
    // Reads on top of CreatureLocomotion/AI movement each frame (LateUpdate, after both have
    // run) so it never fights either for control: a short knockback push away from the player
    // that snaps back, a backward flinch tilt on the visual root, and a per-instance material
    // flash (instanced via .materials so it never bleeds into other enemies sharing the asset).
    [RequireComponent(typeof(Enemy))]
    public class HitReaction : MonoBehaviour
    {
        public Renderer flashRenderer;
        public Transform visualRoot;
        public Color flashColor = new Color(1f, 0.95f, 0.85f);
        public float flashDuration = 0.1f;
        public float knockbackDistance = 0.3f;
        public float knockbackDuration = 0.22f;
        public float recoilTiltAngle = 14f;

        Enemy enemy;
        Material[] instancedMats;
        Color[] baseColors;
        string[] colorProps;
        float flashTimer;

        float knockTimer = -1f;
        Vector3 knockDir;
        Vector3 lastKnockOffset;

        void Awake()
        {
            enemy = GetComponent<Enemy>();
            enemy.OnHealthChanged += HandleHit;

            if (flashRenderer != null)
            {
                var mats = flashRenderer.materials; // instances per-slot copies
                instancedMats = mats;
                baseColors = new Color[mats.Length];
                colorProps = new string[mats.Length];
                for (int i = 0; i < mats.Length; i++)
                {
                    string prop = mats[i].HasProperty("_BaseColor") ? "_BaseColor" : (mats[i].HasProperty("_Color") ? "_Color" : null);
                    colorProps[i] = prop;
                    baseColors[i] = prop != null ? mats[i].GetColor(prop) : Color.white;
                }
                flashRenderer.materials = mats;
            }
        }

        void OnDestroy()
        {
            if (enemy != null) enemy.OnHealthChanged -= HandleHit;
            if (instancedMats != null)
                foreach (var m in instancedMats) if (m != null) Destroy(m);
        }

        void HandleHit(int current, int max)
        {
            flashTimer = flashDuration;

            var player = MonsterFarm.Core.GameManager.Instance != null ? MonsterFarm.Core.GameManager.Instance.PlayerTransform : null;
            Vector3 away = player != null ? transform.position - player.position : -transform.forward;
            away.y = 0f;
            knockDir = away.sqrMagnitude > 0.0001f ? away.normalized : -transform.forward;
            knockTimer = 0f;
        }

        void Update()
        {
            if (flashTimer > 0f)
            {
                flashTimer -= Time.deltaTime;
                float t = Mathf.Clamp01(flashTimer / flashDuration);
                for (int i = 0; i < instancedMats.Length; i++)
                {
                    if (colorProps[i] == null) continue;
                    instancedMats[i].SetColor(colorProps[i], Color.Lerp(baseColors[i], flashColor, t));
                }
            }
        }

        void LateUpdate()
        {
            if (!enemy.IsAlive)
            {
                knockTimer = -1f;
                return;
            }

            // Remove last frame's knockback offset before computing the new one, so it never accumulates.
            if (lastKnockOffset != Vector3.zero)
            {
                transform.position -= lastKnockOffset;
                lastKnockOffset = Vector3.zero;
            }

            if (knockTimer >= 0f)
            {
                knockTimer += Time.deltaTime;
                float t = knockTimer / knockbackDuration;
                if (t >= 1f)
                {
                    knockTimer = -1f;
                }
                else
                {
                    float curve = Mathf.Sin(t * Mathf.PI); // push out, then snap back
                    Vector3 offset = knockDir * knockbackDistance * curve;
                    transform.position += offset;
                    lastKnockOffset = offset;

                    if (visualRoot != null)
                    {
                        visualRoot.localRotation *= Quaternion.Euler(-recoilTiltAngle * curve, 0f, 0f);
                    }
                }
            }
        }
    }
}
