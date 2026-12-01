using UnityEngine;
using UnityEngine.InputSystem;

namespace Tiny
{
    // Cinematic 2.5D follow camera OR over-the-shoulder Third-Person camera (when ThirdPerson = true).
    public class TinyCamera : MonoBehaviour
    {
        public TinyPlayer Target;
        public Vector3 Offset = new Vector3(0f, 1.78f, -7.8f);
        public float LookAhead = 1.35f;
        public float Smooth = 3.6f;
        public float VerticalSmooth = 2.6f;
        public float MinX = -100f, MaxX = 100f;

        [Header("Cinematic 2.5D Framing")]
        public float DepthFollow = 0.65f;       // tracks Z in depth-enabled levels
        public float BasePitch = 6.5f;
        public float TiltYawScale = 1.25f;      // gentle yaw toward run direction
        public float TiltRollScale = 0.65f;     // subtle lean roll on sprint
        public float TiltPitchScale = 0.75f;    // subtle pitch tracking climb/jump

        [Header("Third-Person Mode (PUBG style)")]
        public bool ThirdPerson;
        public float ThirdPersonDistance = 2.85f;
        public float ThirdPersonHeight = 1.18f;
        public float ThirdPersonPitch = 11f;
        public float ThirdPersonYaw = 90f;
        public float ShoulderOffset = 0.42f;    // PUBG right-shoulder camera offset
        public float OrbitSensitivity = 0.18f;
        public bool LockCursorOnClick = true;

        [Header("Chase framing")]
        public float ChasePullBack = 3f;     // camera moves back so the threat stays in shot
        public float ChaseShiftBack = -1.2f; // and centres a little behind the player

        public static TinyCamera Instance { get; private set; }

        float _ahead, _chase, _chaseGoal;
        float _shakeAmount, _shakeTime, _shakeLength;
        float _zoneZoom, _zonePitch, _zoneDepth;
        TinyCameraZone _activeZone;
        Vector3 _base;
        Quaternion _rot;
        int _orbitTouchId = -1;
        Vector2 _lastOrbitTouch;

        void Awake()
        {
            Instance = this;
            _rot = transform.rotation;
        }

        public static void Shake(float amount, float seconds)
        {
            if (Instance == null) return;
            Instance._shakeAmount = amount;
            Instance._shakeTime = Instance._shakeLength = seconds;
        }

        public static void SetChase(bool on) { if (Instance) Instance._chaseGoal = on ? 1f : 0f; }

        public static void SetZone(TinyCameraZone z) { if (Instance) Instance._activeZone = z; }
        public static void ClearZone(TinyCameraZone z) { if (Instance && Instance._activeZone == z) Instance._activeZone = null; }

        void LateUpdate()
        {
            if (Target == null) return;
            float dt = Time.deltaTime;
            var vel = Target.Velocity;
            float vx = vel.x;
            float aheadGoal = Mathf.Abs(vx) > 0.3f ? Mathf.Sign(vx) * LookAhead : _ahead;
            _ahead = Mathf.Lerp(_ahead, aheadGoal, 1f - Mathf.Exp(-1.6f * dt));
            _chase = Mathf.MoveTowards(_chase, _chaseGoal, dt * 1.2f);

            float goalZoom = _activeZone ? _activeZone.ZoomIn : 0f;
            float goalPitch = _activeZone ? _activeZone.PitchOffset : 0f;
            float goalZoneZ = _activeZone ? _activeZone.DepthOffset : 0f;
            float zk = 1f - Mathf.Exp(-2.2f * dt);
            _zoneZoom = Mathf.Lerp(_zoneZoom, goalZoom, zk);
            _zonePitch = Mathf.Lerp(_zonePitch, goalPitch, zk);
            _zoneDepth = Mathf.Lerp(_zoneDepth, goalZoneZ, zk);

            if (ThirdPerson)
            {
                UpdateThirdPerson(dt);
                return;
            }

            float depthTrack = Target.AllowDepth ? Target.transform.position.z * DepthFollow : 0f;
            Vector3 goal = new Vector3(Target.transform.position.x, Target.transform.position.y, depthTrack + _zoneDepth)
                           + Offset
                           + Vector3.right * Mathf.Lerp(_ahead, ChaseShiftBack, _chase)
                           + Vector3.back * (ChasePullBack * _chase - _zoneZoom);
            goal.x = Mathf.Clamp(goal.x, MinX, MaxX);

            if (_base == Vector3.zero) _base = transform.position;
            _base.x = Mathf.Lerp(_base.x, goal.x, 1f - Mathf.Exp(-Smooth * dt));
            _base.y = Mathf.Lerp(_base.y, goal.y, 1f - Mathf.Exp(-VerticalSmooth * dt));
            _base.z = Mathf.Lerp(_base.z, goal.z, 1f - Mathf.Exp(-2.4f * dt));

            // Subtle cinematic camera tilt tracking the ghost's motion.
            float speedRatioX = Mathf.Clamp(vx / Mathf.Max(Target.MoveSpeed, 0.1f), -1f, 1f);
            float speedRatioY = Mathf.Clamp(vel.y / 6f, -1f, 1f);
            float pitch = BasePitch + _zonePitch - speedRatioY * TiltPitchScale;
            float yaw = speedRatioX * TiltYawScale;
            float roll = -speedRatioX * TiltRollScale;
            var goalRot = Quaternion.Euler(pitch, yaw, roll);
            _rot = Quaternion.Slerp(_rot, goalRot, 1f - Mathf.Exp(-3.2f * dt));
            transform.rotation = _rot;

            Vector3 shake = Vector3.zero;
            if (_shakeTime > 0f)
            {
                _shakeTime -= dt;
                float k = _shakeAmount * (_shakeTime / _shakeLength);
                shake = new Vector3(Random.Range(-k, k), Random.Range(-k, k), 0f);
            }
            transform.position = _base + shake;
        }

        void OnDisable()
        {
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        void UpdateThirdPerson(float dt)
        {
            if (TinyInput.Enabled) ReadOrbitInput(dt);

            float pitch = Mathf.Clamp(ThirdPersonPitch + _zonePitch, -18f, 48f);
            float dist = Mathf.Max(1.6f, ThirdPersonDistance - _zoneZoom);
            Quaternion goalRot = Quaternion.Euler(pitch, ThirdPersonYaw, 0f);
            Vector3 headPivot = Target.transform.position + Vector3.up * ThirdPersonHeight;
            Vector3 shoulderPivot = headPivot + (goalRot * Vector3.right) * ShoulderOffset;
            Vector3 back = goalRot * Vector3.back;
            Vector3 desired = shoulderPivot + back * dist;

            // Keep camera inside walls/crates cleanly via SphereCast from center headPivot.
            Vector3 toCam = desired - headPivot;
            float maxRay = toCam.magnitude;
            Vector3 rayDir = maxRay > 1e-4f ? toCam / maxRay : back;
            float clipped = maxRay;
            foreach (var h in Physics.SphereCastAll(headPivot, 0.2f, rayDir, maxRay, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.GetComponentInParent<TinyPlayer>() != null) continue;
                clipped = Mathf.Min(clipped, Mathf.Max(0.65f, h.distance - 0.1f));
            }
            Vector3 goalPos = headPivot + rayDir * clipped;

            if (_base == Vector3.zero) _base = desired;
            _base = Vector3.Lerp(_base, goalPos, 1f - Mathf.Exp(-14f * dt));
            _rot = Quaternion.Slerp(_rot, goalRot, 1f - Mathf.Exp(-16f * dt));

            Vector3 shake = Vector3.zero;
            if (_shakeTime > 0f)
            {
                _shakeTime -= dt;
                float k = _shakeAmount * (_shakeTime / _shakeLength);
                shake = new Vector3(Random.Range(-k, k), Random.Range(-k, k), 0f);
            }
            transform.position = _base + shake;
            transform.rotation = _rot;
        }

        void ReadOrbitInput(float dt)
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.qKey.isPressed) ThirdPersonYaw -= 115f * dt;
                if (kb.eKey.isPressed) ThirdPersonYaw += 115f * dt;
                if (kb.escapeKey.wasPressedThisFrame && Cursor.lockState == CursorLockMode.Locked)
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
            }
            var pad = Gamepad.current;
            if (pad != null)
            {
                Vector2 rs = pad.rightStick.ReadValue();
                if (rs.sqrMagnitude > 0.04f)
                {
                    ThirdPersonYaw += rs.x * 145f * dt;
                    ThirdPersonPitch = Mathf.Clamp(ThirdPersonPitch - rs.y * 95f * dt, -18f, 48f);
                }
            }
            var mouse = Mouse.current;
            var ts = Touchscreen.current;
            if (mouse != null && ts == null)
            {
                if (LockCursorOnClick && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
                bool freeLook = Cursor.lockState == CursorLockMode.Locked || mouse.rightButton.isPressed || mouse.leftButton.isPressed;
                if (freeLook)
                {
                    Vector2 d = mouse.delta.ReadValue();
                    ThirdPersonYaw += d.x * OrbitSensitivity;
                    ThirdPersonPitch = Mathf.Clamp(ThirdPersonPitch - d.y * OrbitSensitivity * 0.75f, -18f, 48f);
                }
            }
            if (ts != null)
            {
                bool active = false;
                foreach (var t in ts.touches)
                {
                    if (!t.press.isPressed) continue;
                    int id = t.touchId.ReadValue();
                    Vector2 p = t.position.ReadValue();
                    if (t.press.wasPressedThisFrame && _orbitTouchId < 0)
                    {
                        bool onJumpCorner = p.x > Screen.width * 0.72f && p.y < Screen.height * 0.45f;
                        if (p.x > Screen.width * 0.45f && !onJumpCorner)
                        {
                            _orbitTouchId = id;
                            _lastOrbitTouch = p;
                        }
                    }
                    if (id == _orbitTouchId)
                    {
                        active = true;
                        Vector2 d = p - _lastOrbitTouch;
                        _lastOrbitTouch = p;
                        ThirdPersonYaw += d.x * OrbitSensitivity * 1.35f;
                        ThirdPersonPitch = Mathf.Clamp(ThirdPersonPitch - d.y * OrbitSensitivity * 0.9f, -18f, 48f);
                    }
                }
                if (!active) _orbitTouchId = -1;
            }
        }

        public void SnapTo()
        {
            if (Target == null) return;
            if (ThirdPerson)
            {
                Quaternion q = Quaternion.Euler(ThirdPersonPitch, ThirdPersonYaw, 0f);
                Vector3 pivot = Target.transform.position + Vector3.up * ThirdPersonHeight + (q * Vector3.right) * ShoulderOffset;
                _base = pivot + (q * Vector3.back) * ThirdPersonDistance;
                _rot = q;
                transform.position = _base;
                transform.rotation = _rot;
                return;
            }
            _chase = _chaseGoal;
            float depthTrack = Target.AllowDepth ? Target.transform.position.z * DepthFollow : 0f;
            _base = new Vector3(Target.transform.position.x, Target.transform.position.y, depthTrack)
                    + Offset + Vector3.back * (ChasePullBack * _chase);
            _base.x = Mathf.Clamp(_base.x, MinX, MaxX);
            transform.position = _base;
            _rot = Quaternion.Euler(BasePitch, 0f, 0f);
            transform.rotation = _rot;
        }
    }
}
