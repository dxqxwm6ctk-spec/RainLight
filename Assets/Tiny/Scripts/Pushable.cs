using UnityEngine;

namespace Tiny
{
    // Something heavy the player can shove along the ground. Moved by script (kinematic)
    // so pushing feels identical every time instead of depending on friction.
    [RequireComponent(typeof(Rigidbody))]
    public class Pushable : MonoBehaviour
    {
        const float Skin = 0.01f;
        Rigidbody _rb;

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.isKinematic = true;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
        }

        // Moves along X by up to dx, stopping at walls. Returns how far it actually moved.
        public float TryMove(float dx) => TryMoveVec(new Vector3(dx, 0f, 0f)).x;

        // Moves along XZ by delta, stopping at walls. Returns actual displacement.
        public Vector3 TryMoveVec(Vector3 delta)
        {
            float mag = new Vector2(delta.x, delta.z).magnitude;
            if (mag < 1e-5f) return Vector3.zero;
            var dir = new Vector3(delta.x / mag, 0f, delta.z / mag);
            float dist = mag;
            foreach (var hit in _rb.SweepTestAll(dir, dist + Skin, QueryTriggerInteraction.Ignore))
            {
                if (hit.rigidbody != null && hit.rigidbody.GetComponent<TinyPlayer>() != null) continue;
                if (Mathf.Abs(hit.normal.y) > 0.7f) continue;   // floor underneath
                dist = Mathf.Min(dist, Mathf.Max(0f, hit.distance - Skin));
            }
            Vector3 moved = dir * dist;
            _rb.MovePosition(_rb.position + moved);
            return moved;
        }
    }
}
