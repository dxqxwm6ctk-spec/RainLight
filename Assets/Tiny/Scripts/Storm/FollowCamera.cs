using UnityEngine;

namespace Tiny
{
    // Keeps an effect (e.g. rain) above the camera on X and Z, for scenes where the
    // camera roams freely (the farm intro). Y stays where it was placed.
    public class FollowCamera : MonoBehaviour
    {
        public Vector3 Offset = new Vector3(0f, 0f, 6f);
        public bool KeepY;                 // ground effects (splashes) stay on the ground
        Transform _cam;

        void Start() => _cam = Camera.main ? Camera.main.transform : null;

        void LateUpdate()
        {
            if (_cam == null) return;
            var forward = _cam.forward; forward.y = 0f;
            Vector3 ahead = forward.sqrMagnitude > 1e-4f ? forward.normalized * Offset.z : Vector3.zero;
            var p = transform.position;
            p.x = _cam.position.x + ahead.x;
            p.z = _cam.position.z + ahead.z;
            if (!KeepY) p.y = _cam.position.y + Offset.y;
            transform.position = p;
        }
    }
}
