using UnityEngine;

namespace Tiny
{
    // A tall object standing on its base, leaning slightly back. When the player
    // pushes against it for a moment it falls over (gravity-like acceleration and a
    // small bounce) and becomes a bridge. Kinematic, so it never behaves oddly.
    // The transform's origin is the pivot (bottom); colliders/visuals sit above it.
    [RequireComponent(typeof(Rigidbody))]
    public class TopplePlank : MonoBehaviour
    {
        public float StartLean = -3f;      // degrees; negative leans away from the fall
        public float FallTo = 90f;         // degrees from upright toward +X
        public float PushTime = 0.25f;     // seconds of pushing needed
        public float Gravity = 9f;         // angular acceleration scale

        Rigidbody _rb;
        float _angle, _speed, _pushed;
        bool _falling, _down;
        int _bounces;

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.isKinematic = true;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            OnReset();
        }

        void OnCollisionStay(Collision c)
        {
            if (_falling || _down) return;
            var p = c.rigidbody ? c.rigidbody.GetComponent<TinyPlayer>() : null;
            if (p == null || p.Velocity.x < -0.05f || TinyInput.Move < 0.5f) return;
            _pushed += Time.fixedDeltaTime;
            if (_pushed >= PushTime) { _falling = true; _speed = 20f; }
        }

        void OnCollisionExit(Collision c) { if (!_falling) _pushed = 0f; }

        void FixedUpdate()
        {
            if (!_falling) return;
            // Like a falling rod: acceleration grows as it tips further.
            _speed += Gravity * 60f * Mathf.Sin(Mathf.Max(_angle, 2f) * Mathf.Deg2Rad) * Time.fixedDeltaTime;
            _angle += _speed * Time.fixedDeltaTime;
            if (_angle >= FallTo)
            {
                _angle = FallTo;
                if (_bounces < 2 && _speed > 40f)
                {
                    _speed = -_speed * 0.18f;   // small bounce on impact
                    _bounces++;
                    TinySounds.PlankHit(_bounces == 1);
                }
                else { _falling = false; _down = true; _speed = 0f; }
            }
            _rb.MoveRotation(Quaternion.Euler(0f, 0f, -_angle));
        }

        void OnReset()
        {
            _angle = StartLean;
            _speed = 0f;
            _pushed = 0f;
            _falling = false;
            _down = false;
            _bounces = 0;
            transform.rotation = Quaternion.Euler(0f, 0f, -_angle);
            if (_rb) _rb.rotation = transform.rotation;
        }
    }
}
