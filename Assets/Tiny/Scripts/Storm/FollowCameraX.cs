using UnityEngine;

namespace Tiny
{
    // Keeps an effect (rain, ground splashes) centred on the camera along X.
    public class FollowCameraX : MonoBehaviour
    {
        Transform _cam;
        float _offset;

        void Start()
        {
            _cam = Camera.main ? Camera.main.transform : null;
            if (_cam) _offset = transform.position.x - _cam.position.x;
        }

        void LateUpdate()
        {
            if (_cam == null) return;
            var p = transform.position;
            p.x = _cam.position.x + _offset;
            transform.position = p;
        }
    }
}
