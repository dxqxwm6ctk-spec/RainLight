using UnityEngine;

namespace MonsterFarm.Player
{
    // Spins around the local axle axis (X) at a rate derived from actual distance travelled
    // each frame, so the wheel visually rolls at the correct speed rather than an arbitrary
    // fixed rate -- and naturally stops the instant the tractor stops.
    public class WheelSpin : MonoBehaviour
    {
        public float wheelRadius = 0.3f;
        public Transform trackTarget;

        Vector3 lastPos;

        void Awake()
        {
            if (trackTarget == null) trackTarget = transform.root;
            lastPos = trackTarget.position;
        }

        void Update()
        {
            Vector3 pos = trackTarget.position;
            float dist = Vector3.Distance(pos, lastPos);
            lastPos = pos;
            if (dist <= 0f || wheelRadius <= 0f) return;

            float angleDeg = (dist / (2f * Mathf.PI * wheelRadius)) * 360f;
            transform.Rotate(Vector3.right, angleDeg, Space.Self);
        }
    }
}
