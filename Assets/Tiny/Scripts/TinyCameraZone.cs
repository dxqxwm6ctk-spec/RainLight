using UnityEngine;

namespace Tiny
{
    /// <summary>
    /// Trigger volume that smoothly adjusts TinyCamera framing (zoom closer in tight aisles,
    /// pull wider in large halls, and optional pitch tilt) while the player is inside.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class TinyCameraZone : MonoBehaviour
    {
        [Tooltip("Positive = zoom closer toward player; negative = pull wider.")]
        public float ZoomIn = 1.6f;
        [Tooltip("Added pitch angle in degrees (positive looks slightly steeper down).")]
        public float PitchOffset = 0f;
        [Tooltip("Optional Z target shift when inside this zone.")]
        public float DepthOffset = 0f;

        void Reset()
        {
            var c = GetComponent<BoxCollider>();
            if (c) c.isTrigger = true;
        }

        void OnTriggerEnter(Collider other)
        {
            if (other.GetComponentInParent<TinyPlayer>() == null) return;
            TinyCamera.SetZone(this);
        }

        void OnTriggerExit(Collider other)
        {
            if (other.GetComponentInParent<TinyPlayer>() == null) return;
            TinyCamera.ClearZone(this);
        }
    }
}
