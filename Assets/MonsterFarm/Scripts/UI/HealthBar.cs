using UnityEngine;
using UnityEngine.UI;

namespace MonsterFarm.UI
{
    // World-space billboard health bar used above the tractor and each enemy.
    public class HealthBar : MonoBehaviour
    {
        public Image fillImage;
        public Transform followTarget;
        public Vector3 worldOffset = new Vector3(0, 2.2f, 0);
        Camera cam;

        void Awake()
        {
            cam = Camera.main;
        }

        void LateUpdate()
        {
            if (followTarget == null) return;
            transform.position = followTarget.position + worldOffset;
            if (cam != null) transform.forward = cam.transform.forward;
        }

        public void SetValue(float current, float max)
        {
            if (fillImage == null) return;
            fillImage.fillAmount = max > 0 ? Mathf.Clamp01(current / max) : 0f;
        }
    }
}
