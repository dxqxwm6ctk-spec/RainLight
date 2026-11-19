using UnityEngine;

namespace MonsterFarm.Player
{
    // Smooth third-person follow camera. Uses SmoothDamp (not Lerp) specifically
    // to avoid the jitter/overshoot Lerp-based follow cams are prone to.
    public class CameraController : MonoBehaviour
    {
        public Transform target;
        public Vector3 offset = new Vector3(0f, 9f, -7f);
        public float followSmoothTime = 0.18f;
        public float lookAtHeightOffset = 1f;

        Vector3 velocity;

        void LateUpdate()
        {
            if (target == null) return;
            Vector3 desired = target.position + offset;
            transform.position = Vector3.SmoothDamp(transform.position, desired, ref velocity, followSmoothTime);
            transform.LookAt(target.position + Vector3.up * lookAtHeightOffset);
        }
    }
}
