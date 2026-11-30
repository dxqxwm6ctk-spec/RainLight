using UnityEngine;

namespace Tiny
{
    // A leaf floating on a puddle. Bobs on the ripples; sinks while you stand on it and
    // floats back up when you leave. Stand too long and it goes under - keep moving.
    [RequireComponent(typeof(Rigidbody))]
    public class FloatingLeaf : MonoBehaviour
    {
        public float SinkDepth = 0.9f;       // how far it can be pushed under
        public float SinkSeconds = 1.3f;     // time standing on it until fully under
        public float BobAmount = 0.05f;
        public float Width = 2f;

        Rigidbody _rb;
        Vector3 _rest;
        float _sink, _phase;
        TinyPlayer _player;

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.isKinematic = true;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rest = transform.position;
            _phase = Random.value * 10f;
        }

        void Start() => _player = FindAnyObjectByType<TinyPlayer>();

        void FixedUpdate()
        {
            bool onMe = false;
            if (_player != null && _player.Grounded)
            {
                Vector3 p = _player.transform.position;
                onMe = Mathf.Abs(p.x - transform.position.x) < Width / 2f + 0.1f
                       && p.y > transform.position.y - 0.2f && p.y < transform.position.y + 0.6f;
            }
            _sink = Mathf.MoveTowards(_sink, onMe ? 1f : 0f,
                Time.fixedDeltaTime / (onMe ? SinkSeconds : SinkSeconds * 0.7f));

            float bob = Mathf.Sin(Time.time * 2.1f + _phase) * BobAmount;
            float tilt = Mathf.Sin(Time.time * 1.3f + _phase) * 3f * (1f - _sink);
            _rb.MovePosition(_rest + Vector3.up * (bob - _sink * _sink * SinkDepth));
            _rb.MoveRotation(Quaternion.Euler(0f, 0f, tilt));
        }

        public bool Sinking => _sink > 0.05f;

        void OnReset() { _sink = 0f; }
    }
}
