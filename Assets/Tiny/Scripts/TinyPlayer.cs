using UnityEngine;

namespace Tiny
{
    // Side-on (2.5D) rigidbody controller: run, jump (coyote time + jump buffer,
    // variable height), push loose objects just by walking into them.
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public class TinyPlayer : MonoBehaviour
    {
        [Header("Run & Crouch")]
        public float MoveSpeed = 3.5f;
        public float SprintSpeed = 4.6f;
        public float CrouchSpeed = 1.9f;
        public float GroundAccel = 35f;
        public float AirAccel = 14f;
        public float PushSpeed = 1.55f;   // slower while pushing/pulling something heavy

        [Header("Jump")]
        public float JumpHeight = 1.35f;
        public float FallGravityMultiplier = 2.0f;
        public float LowJumpGravityMultiplier = 2.1f;
        public float CoyoteTime = 0.1f;
        public float JumpBuffer = 0.12f;

        [Header("Ground check")]
        public LayerMask GroundMask = ~0;
        public float GroundProbe = 0.08f;

        [Header("Depth & Third-Person")]
        public bool AllowDepth;
        public bool ThirdPerson;
        public float MinZ = -3.2f, MaxZ = 3.2f;

        [Header("Visual")]
        public Transform Visual;          // turned to face the run direction, leaned while running

        public bool Grounded { get; private set; }
        public bool IsPushing { get; private set; }
        public bool IsPulling { get; private set; }
        public bool IsGrabbing { get; private set; }
        public bool IsCrouching { get; private set; }
        public bool IsToppling { get; private set; }
        public bool IsRepairing { get; private set; }
        public float ToppleProgress { get; private set; }
        public float DesiredWorldMoveX { get; private set; }
        public Vector3 Velocity => _rb.linearVelocity;

        [Header("Held Tool Visuals (mounted in HandR)")]
        public GameObject HeldDrillVisual;
        public GameObject HeldFuelVisual;
        public GameObject HeldFuseVisual;

        readonly System.Collections.Generic.List<TinyToolKind> _tools = new System.Collections.Generic.List<TinyToolKind>();

        Rigidbody _rb;
        CapsuleCollider _col;
        float _lastGrounded = -10f;
        float _lastJumpPress = -10f;
        bool _jumping;
        float _facing = 1f;
        float _facingYaw = 90f;
        float _pushingUntil;
        Pushable _pushTarget;
        float _toppleUntil;
        TopplePlank _toppleTarget;
        float _prevVy, _stepTimer;
        float _baseColHeight = 1f;
        Vector3 _baseColCenter = new Vector3(0f, 0.5f, 0f);

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _col = GetComponent<CapsuleCollider>();
            _baseColHeight = _col.height;
            _baseColCenter = _col.center;
            _rb.constraints = AllowDepth
                ? RigidbodyConstraints.FreezeRotation
                : (RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation);
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            TinyInput.DepthMode = AllowDepth;
        }

        void OnEnable() => TinyInput.DepthMode = AllowDepth;

        void Update()
        {
            if (TinyInput.JumpPressed) _lastJumpPress = Time.time;
            UpdateVisual();
        }

        void FixedUpdate()
        {
            if (IsRepairing)
            {
                _rb.linearVelocity = new Vector3(0f, _rb.linearVelocity.y, 0f);
                return;
            }

            bool wasGrounded = Grounded;
            Grounded = CheckGround();
            if (Grounded) { _lastGrounded = Time.time; if (_rb.linearVelocity.y <= 0.01f) _jumping = false; }
            if (Grounded && !wasGrounded && _prevVy < -2f) TinySounds.Landed(-_prevVy);

            var v = _rb.linearVelocity;

            // Horizontal + optional depth: accelerate toward target speed.
            float inputX = TinyInput.Move;
            float inputZ = AllowDepth ? TinyInput.Depth : 0f;
            Vector2 moveIn = new Vector2(inputX, inputZ);
            if (moveIn.sqrMagnitude > 1f) moveIn.Normalize();

            Vector2 worldMove = moveIn;
            if (ThirdPerson && AllowDepth)
            {
                var cam = TinyCamera.Instance ? TinyCamera.Instance.transform : Camera.main ? Camera.main.transform : null;
                if (cam != null)
                {
                    Vector3 fwd = cam.forward; fwd.y = 0f;
                    Vector3 right = cam.right; right.y = 0f;
                    if (fwd.sqrMagnitude > 1e-4f && right.sqrMagnitude > 1e-4f)
                    {
                        fwd.Normalize(); right.Normalize();
                        Vector3 wm = right * moveIn.x + fwd * moveIn.y;
                        worldMove = new Vector2(wm.x, wm.z);
                    }
                }
            }

            bool crouching = Grounded && TinyInput.CrouchHeld;
            IsCrouching = crouching;
            float goalH = crouching ? _baseColHeight * 0.64f : _baseColHeight;
            _col.height = Mathf.MoveTowards(_col.height, goalH, Time.fixedDeltaTime * 4f);
            _col.center = new Vector3(_baseColCenter.x, _col.height * 0.5f, _baseColCenter.z);

            DesiredWorldMoveX = worldMove.x;
            bool pushing = false;
            bool pulling = false;
            bool grabbing = false;
            bool toppling = false;
            float toppleProgress = 0f;
            float accel = Grounded ? GroundAccel : AirAccel;
            float baseSpeed = crouching ? CrouchSpeed : (TinyInput.SprintHeld ? SprintSpeed : MoveSpeed);

            // Check standing TopplePlank (screwdriver / iron beam / wood bridge): grab it first, then shove!
            if (_toppleTarget != null && Time.time < _toppleUntil && _toppleTarget.IsStanding && Grounded && worldMove.x > 0.35f)
            {
                toppling = true;
                grabbing = true;
                pushing = true;
                toppleProgress = _toppleTarget.PushProgress;
                _facing = 1f;
                _facingYaw = 90f;
            }

            // Grab / Push / Pull crates (F / Ctrl / Gamepad West / Touch Grab button).
            Pushable grabCrate = null;
            if (!toppling && TinyInput.GrabHeld && Grounded)
                grabCrate = (_pushTarget != null && Time.time < _pushingUntil) ? _pushTarget : FindGrabbableCrate();

            if (grabCrate != null)
            {
                grabbing = true;
                Vector3 toCrate = grabCrate.transform.position - transform.position;
                toCrate.y = 0f;
                if (!AllowDepth) toCrate.z = 0f;
                if (toCrate.sqrMagnitude > 1e-4f)
                {
                    _facingYaw = Mathf.Atan2(toCrate.x, toCrate.z) * Mathf.Rad2Deg;
                    if (!AllowDepth) _facing = Mathf.Sign(toCrate.x);
                }

                if (worldMove.sqrMagnitude > 0.02f && toCrate.sqrMagnitude > 1e-4f)
                {
                    Vector2 crateDir = new Vector2(toCrate.x, toCrate.z).normalized;
                    float toward = Vector2.Dot(worldMove.normalized, crateDir);
                    Vector3 rawDelta = AllowDepth
                        ? new Vector3(worldMove.x, 0f, worldMove.y) * (PushSpeed * Time.fixedDeltaTime)
                        : new Vector3(worldMove.x * PushSpeed * Time.fixedDeltaTime, 0f, 0f);

                    if (toward >= 0f)
                    {
                        pushing = true;
                        if (grabCrate.TryMoveVec(rawDelta).sqrMagnitude > 1e-8f)
                            TinySounds.Pushing();
                        v.x = Mathf.MoveTowards(v.x, worldMove.x * PushSpeed, accel * Time.fixedDeltaTime);
                        v.z = AllowDepth ? Mathf.MoveTowards(v.z, worldMove.y * PushSpeed, accel * Time.fixedDeltaTime) : 0f;
                    }
                    else
                    {
                        pulling = true;
                        Vector3 safeDelta = ClampSweep(_rb, rawDelta);
                        Vector3 crateMoved = grabCrate.TryMoveVec(safeDelta);
                        if (crateMoved.sqrMagnitude > 1e-8f)
                            TinySounds.Pushing();
                        v.x = crateMoved.x / Time.fixedDeltaTime;
                        v.z = AllowDepth ? (crateMoved.z / Time.fixedDeltaTime) : 0f;
                    }
                }
                else
                {
                    v.x = Mathf.MoveTowards(v.x, 0f, accel * Time.fixedDeltaTime);
                    v.z = 0f;
                }
            }
            else
            {
                if (!toppling && _pushTarget != null && Time.time < _pushingUntil && Grounded && worldMove.sqrMagnitude > 0.02f)
                {
                    Vector3 toTarget = _pushTarget.transform.position - transform.position;
                    Vector2 pushDir = AllowDepth
                        ? new Vector2(toTarget.x, toTarget.z).normalized
                        : new Vector2(Mathf.Sign(toTarget.x), 0f);
                    if (Vector2.Dot(worldMove.normalized, pushDir) > 0.35f)
                    {
                        pushing = true;
                        Vector3 delta = AllowDepth
                            ? new Vector3(worldMove.x, 0f, worldMove.y) * (PushSpeed * Time.fixedDeltaTime)
                            : new Vector3(worldMove.x * PushSpeed * Time.fixedDeltaTime, 0f, 0f);
                        if (_pushTarget.TryMoveVec(delta).sqrMagnitude > 1e-8f)
                            TinySounds.Pushing();
                    }
                }

                float speed = pushing ? PushSpeed : baseSpeed;
                v.x = Mathf.MoveTowards(v.x, worldMove.x * speed, accel * Time.fixedDeltaTime);
                v.z = AllowDepth ? Mathf.MoveTowards(v.z, worldMove.y * speed, accel * Time.fixedDeltaTime) : 0f;
                if (!toppling)
                {
                    if (AllowDepth)
                    {
                        if (worldMove.sqrMagnitude > 0.02f)
                            _facingYaw = Mathf.Atan2(worldMove.x, worldMove.y) * Mathf.Rad2Deg;
                    }
                    else if (Mathf.Abs(worldMove.x) > 0.05f)
                    {
                        _facing = Mathf.Sign(worldMove.x);
                        _facingYaw = _facing > 0f ? 90f : -90f;
                    }
                }
            }

            if (AllowDepth)
            {
                if (transform.position.z < MinZ && v.z < 0f) v.z = 0f;
                if (transform.position.z > MaxZ && v.z > 0f) v.z = 0f;
            }
            IsPushing = pushing;
            IsPulling = pulling;
            IsGrabbing = grabbing;
            IsToppling = toppling;
            ToppleProgress = toppleProgress;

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

            // Footsteps: cadence follows horizontal running speed.
            float vHoriz = new Vector2(v.x, v.z).magnitude;
            if (Grounded && vHoriz > 0.4f)
            {
                _stepTimer -= Time.fixedDeltaTime;
                if (_stepTimer <= 0f)
                {
                    TinySounds.Step();
                    _stepTimer = Mathf.Clamp(0.27f * MoveSpeed / vHoriz, 0.22f, 0.55f);
                }
            }
            else _stepTimer = 0.05f;
        }

        Pushable FindGrabbableCrate()
        {
            Vector3 center = transform.position + Vector3.up * 0.5f;
            Pushable best = null;
            float bestDist = float.MaxValue;
            foreach (var col in Physics.OverlapSphere(center, 0.95f, ~0, QueryTriggerInteraction.Ignore))
            {
                var p = col.GetComponentInParent<Pushable>();
                if (p == null) continue;
                float d = (col.ClosestPoint(center) - center).sqrMagnitude;
                if (d < bestDist) { bestDist = d; best = p; }
            }
            return best;
        }

        static Vector3 ClampSweep(Rigidbody rb, Vector3 delta)
        {
            float dist = delta.magnitude;
            if (dist < 1e-5f) return Vector3.zero;
            Vector3 dir = delta / dist;
            foreach (var h in rb.SweepTestAll(dir, dist + 0.02f, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.GetComponentInParent<Pushable>() != null) continue;
                if (Mathf.Abs(h.normal.y) > 0.7f) continue;
                dist = Mathf.Min(dist, Mathf.Max(0f, h.distance - 0.02f));
            }
            return dir * dist;
        }

        void OnCollisionStay(Collision c)
        {
            var tp = c.collider.GetComponentInParent<TopplePlank>();
            if (tp != null && tp.IsStanding)
            {
                foreach (var contact in c.contacts)
                    if (contact.normal.x < -0.5f)
                    {
                        _toppleTarget = tp;
                        _toppleUntil = Time.time + 0.12f;
                        break;
                    }
            }

            var push = c.collider.GetComponentInParent<Pushable>();
            if (push == null) return;
            foreach (var contact in c.contacts)
                if (Mathf.Abs(contact.normal.x) > 0.6f || (AllowDepth && Mathf.Abs(contact.normal.z) > 0.6f))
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
            float speedHoriz = new Vector2(_rb.linearVelocity.x, _rb.linearVelocity.z).magnitude;
            float forwardTilt = Grounded ? Mathf.Clamp(speedHoriz * 1.2f, 0f, 4f) : 0f;
            var goal = Quaternion.Euler(0f, _facingYaw, 0f) * Quaternion.Euler(forwardTilt, 0f, 0f);
            Visual.rotation = Quaternion.Slerp(Visual.rotation, goal, 1f - Mathf.Exp(-14f * Time.deltaTime));
            Visual.localPosition = Vector3.zero;
        }

        public void Teleport(Vector3 position)
        {
            _rb.position = position;
            transform.position = position;
            _rb.linearVelocity = Vector3.zero;
            _jumping = false;
            IsRepairing = false;
        }

        public bool HasTool(TinyToolKind kind) => _tools.Contains(kind);

        public void CollectTool(TinyToolKind kind, string displayName = "")
        {
            if (kind == TinyToolKind.None || _tools.Contains(kind)) return;
            _tools.Add(kind);
            RefreshHeldVisuals();
            TinyToolHud.SetHeldBadge(_tools);
        }

        public void RemoveTool(TinyToolKind kind)
        {
            if (_tools.Remove(kind))
            {
                RefreshHeldVisuals();
                TinyToolHud.SetHeldBadge(_tools);
            }
        }

        public void BeginRepair(Vector3 stationPos, float duration, TinyToolKind usedTool)
        {
            if (!IsRepairing) StartCoroutine(RepairRoutine(stationPos, duration, usedTool));
        }

        System.Collections.IEnumerator RepairRoutine(Vector3 stationPos, float duration, TinyToolKind usedTool)
        {
            IsRepairing = true;
            Vector3 to = stationPos - transform.position;
            to.y = 0f;
            if (!AllowDepth) to.z = 0f;
            if (to.sqrMagnitude > 1e-4f)
            {
                _facingYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                if (!AllowDepth) _facing = Mathf.Sign(to.x);
            }
            yield return new WaitForSeconds(duration);
            IsRepairing = false;
            if (usedTool == TinyToolKind.FuelCan || usedTool == TinyToolKind.Fuse)
                RemoveTool(usedTool);
        }

        void RefreshHeldVisuals()
        {
            bool showDrill = _tools.Contains(TinyToolKind.Drill);
            bool showFuel = !showDrill && _tools.Contains(TinyToolKind.FuelCan);
            bool showFuse = !showDrill && !showFuel && _tools.Contains(TinyToolKind.Fuse);
            if (HeldDrillVisual) HeldDrillVisual.SetActive(showDrill);
            if (HeldFuelVisual) HeldFuelVisual.SetActive(showFuel);
            if (HeldFuseVisual) HeldFuseVisual.SetActive(showFuse);
        }
    }
}
