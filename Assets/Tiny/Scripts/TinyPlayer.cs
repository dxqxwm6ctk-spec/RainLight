using UnityEngine;

namespace Tiny
{
    // Side-on (2.5D) rigidbody controller: run, jump (coyote time + jump buffer,
    // variable height), push loose objects just by walking into them.
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public class TinyPlayer : MonoBehaviour
    {
        [Header("Run")]
        public float MoveSpeed = 3.2f;
        public float GroundAccel = 35f;
        public float AirAccel = 14f;
        public float PushSpeed = 1.5f;    // slower while shoving something heavy

        [Header("Jump")]
        public float JumpHeight = 1.35f;
        public float FallGravityMultiplier = 2.0f;
        public float LowJumpGravityMultiplier = 2.1f;
        public float CoyoteTime = 0.1f;
        public float JumpBuffer = 0.12f;

        [Header("Ground check")]
        public LayerMask GroundMask = ~0;
        public float GroundProbe = 0.08f;

        [Header("Visual")]
        public Transform Visual;          // turned to face the run direction, leaned while running

        public bool Grounded { get; private set; }
        public Vector3 Velocity => _rb.linearVelocity;

        Rigidbody _rb;
        CapsuleCollider _col;
        float _lastGrounded = -10f;
        float _lastJumpPress = -10f;
        bool _jumping;
        float _facing = 1f;
        float _pushingUntil;
        Pushable _pushTarget;
        float _prevVy, _stepTimer;

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _col = GetComponent<CapsuleCollider>();
            _rb.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        }

        void Update()
        {
            if (TinyInput.JumpPressed) _lastJumpPress = Time.time;
            UpdateVisual();
        }

        void FixedUpdate()
        {
            bool wasGrounded = Grounded;
            Grounded = CheckGround();
            if (Grounded) { _lastGrounded = Time.time; if (_rb.linearVelocity.y <= 0.01f) _jumping = false; }
            if (Grounded && !wasGrounded && _prevVy < -2f) TinySounds.Landed(-_prevVy);

            var v = _rb.linearVelocity;

            // Horizontal: accelerate toward the target speed.
            // Pushing: if we're against a pushable and walking toward it, move it at push speed.
            float input = TinyInput.Move;
            bool pushing = false;
            if (_pushTarget != null && Time.time < _pushingUntil && Grounded && Mathf.Abs(input) > 0.1f)
            {
                float side = Mathf.Sign(_pushTarget.transform.position.x - transform.position.x);
                if (Mathf.Sign(input) == side)
                {
                    pushing = true;
                    if (Mathf.Abs(_pushTarget.TryMove(input * PushSpeed * Time.fixedDeltaTime)) > 1e-4f)
                        TinySounds.Pushing();
                }
            }
            float speed = pushing ? PushSpeed : MoveSpeed;
            float target = input * speed;
            float accel = Grounded ? GroundAccel : AirAccel;
            v.x = Mathf.MoveTowards(v.x, target, accel * Time.fixedDeltaTime);
            if (Mathf.Abs(target) > 0.05f) _facing = Mathf.Sign(target);

            // Jump with coyote time and buffering.
            bool canJump = Time.time - _lastGrounded <= CoyoteTime && !_jumping;
            if (canJump && Time.time - _lastJumpPress <= JumpBuffer)
            {
                v.y = Mathf.Sqrt(2f * -Physics.gravity.y * JumpHeight);
                _jumping = true;
                TinySounds.Jumped();
                _lastJumpPress = -10f;
                _lastGrounded = -10f;
            }

            // Snappier arc: heavier when falling, and when the button is released early.
            if (v.y < 0f)
                v.y += Physics.gravity.y * (FallGravityMultiplier - 1f) * Time.fixedDeltaTime;
            else if (v.y > 0f && !TinyInput.JumpHeld)
                v.y += Physics.gravity.y * (LowJumpGravityMultiplier - 1f) * Time.fixedDeltaTime;

            _rb.linearVelocity = v;
            _prevVy = v.y;

            // Footsteps: cadence follows running speed.
            float vx = Mathf.Abs(v.x);
            if (Grounded && vx > 0.4f)
            {
                _stepTimer -= Time.fixedDeltaTime;
                if (_stepTimer <= 0f)
                {
                    TinySounds.Step();
                    _stepTimer = Mathf.Clamp(0.27f * MoveSpeed / vx, 0.22f, 0.55f);
                }
            }
            else _stepTimer = 0.05f;
        }

        void OnCollisionStay(Collision c)
        {
            var push = c.collider.GetComponentInParent<Pushable>();
            if (push == null) return;
            foreach (var contact in c.contacts)
                if (Mathf.Abs(contact.normal.x) > 0.7f)
                {
                    _pushTarget = push;
                    _pushingUntil = Time.time + 0.1f;
                    return;
                }
        }

        bool CheckGround()
        {
            float r = _col.radius * 0.9f;
            Vector3 origin = transform.position + _col.center + Vector3.down * (_col.height * 0.5f - _col.radius - 0.02f);
            // Ignore our own collider.
            var hits = Physics.SphereCastAll(origin, r, Vector3.down, GroundProbe + 0.04f, GroundMask, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
                if (h.collider != _col && h.normal.y > 0.55f) return true;
            return false;
        }

        void UpdateVisual()
        {
            if (Visual == null) return;
            float yaw = _facing > 0 ? 90f : -90f;
            float lean = Grounded ? Mathf.Clamp(-_rb.linearVelocity.x * 3f, -10f, 10f) : 0f;
            var goal = Quaternion.Euler(0f, 0f, lean) * Quaternion.Euler(0f, yaw, 0f);
            Visual.rotation = Quaternion.Slerp(Visual.rotation, goal, 1f - Mathf.Exp(-14f * Time.deltaTime));
        }

        public void Teleport(Vector3 position)
        {
            _rb.position = position;
            transform.position = position;
            _rb.linearVelocity = Vector3.zero;
            _jumping = false;
        }
    }
}
