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
        public float TryMove(float dx)
        {
            if (Mathf.Abs(dx) < 1e-5f) return 0f;
            var dir = new Vector3(Mathf.Sign(dx), 0f, 0f);
            float dist = Mathf.Abs(dx);
            foreach (var hit in _rb.SweepTestAll(dir, dist + Skin, QueryTriggerInteraction.Ignore))
            {
                if (hit.rigidbody != null && hit.rigidbody.GetComponent<TinyPlayer>() != null) continue;
                if (Mathf.Abs(hit.normal.x) < 0.5f) continue;   // the floor underneath
                dist = Mathf.Min(dist, Mathf.Max(0f, hit.distance - Skin));
            }
            _rb.MovePosition(_rb.position + dir * dist);
            return dist * dir.x;
        }
    }
}
