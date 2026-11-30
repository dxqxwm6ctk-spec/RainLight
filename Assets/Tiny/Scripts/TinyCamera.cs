using UnityEngine;

namespace Tiny
{
    // Side-on follow camera with a little look-ahead in the run direction.
    public class TinyCamera : MonoBehaviour
    {
        public TinyPlayer Target;
        public Vector3 Offset = new Vector3(0f, 1.8f, -9f);
        public float LookAhead = 1.4f;
        public float Smooth = 3.5f;
        public float VerticalSmooth = 2.5f;
        public float MinX = -100f, MaxX = 100f;

        [Header("Chase framing")]
        public float ChasePullBack = 3f;     // camera moves back so the threat stays in shot
        public float ChaseShiftBack = -1.2f; // and centres a little behind the player

        public static TinyCamera Instance { get; private set; }

        float _ahead, _chase, _chaseGoal;
        float _shakeAmount, _shakeTime, _shakeLength;
        Vector3 _base;

        void Awake() => Instance = this;

        public static void Shake(float amount, float seconds)
        {
            if (Instance == null) return;
            Instance._shakeAmount = amount;
            Instance._shakeTime = Instance._shakeLength = seconds;
        }

        public static void SetChase(bool on) { if (Instance) Instance._chaseGoal = on ? 1f : 0f; }

        void LateUpdate()
        {
            if (Target == null) return;
            float vx = Target.Velocity.x;
            float aheadGoal = Mathf.Abs(vx) > 0.3f ? Mathf.Sign(vx) * LookAhead : _ahead;
            _ahead = Mathf.Lerp(_ahead, aheadGoal, 1f - Mathf.Exp(-1.5f * Time.deltaTime));
            _chase = Mathf.MoveTowards(_chase, _chaseGoal, Time.deltaTime * 1.2f);

            Vector3 goal = Target.transform.position + Offset + Vector3.right * Mathf.Lerp(_ahead, ChaseShiftBack, _chase)
                           + Vector3.back * (ChasePullBack * _chase);
            goal.x = Mathf.Clamp(goal.x, MinX, MaxX);

            if (_base == Vector3.zero) _base = transform.position;
            _base.x = Mathf.Lerp(_base.x, goal.x, 1f - Mathf.Exp(-Smooth * Time.deltaTime));
            _base.y = Mathf.Lerp(_base.y, goal.y, 1f - Mathf.Exp(-VerticalSmooth * Time.deltaTime));
            _base.z = Mathf.Lerp(_base.z, goal.z, 1f - Mathf.Exp(-2f * Time.deltaTime));

            Vector3 shake = Vector3.zero;
            if (_shakeTime > 0f)
            {
                _shakeTime -= Time.deltaTime;
                float k = _shakeAmount * (_shakeTime / _shakeLength);
                shake = new Vector3(Random.Range(-k, k), Random.Range(-k, k), 0f);
            }
            transform.position = _base + shake;
        }

        public void SnapTo()
        {
            if (Target == null) return;
            _chase = _chaseGoal;
            _base = Target.transform.position + Offset + Vector3.back * (ChasePullBack * _chase);
            _base.x = Mathf.Clamp(_base.x, MinX, MaxX);
            transform.position = _base;
        }
    }
}
