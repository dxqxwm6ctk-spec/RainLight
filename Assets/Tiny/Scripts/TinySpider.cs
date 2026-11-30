using UnityEngine;

namespace Tiny
{
    // The chase. Hidden in the rafters until the player reaches the tool chest, then
    // drops on a thread behind them, screeches, and runs them down. It follows the real
    // ground (raycasts), keeps the pressure on with rubber-banding, lunges when close,
    // and gives up at the door gap it is too big to fit through.
    public class TinySpider : MonoBehaviour
    {
        public enum State { Hidden, Dropping, Rearing, Chasing, Thwarted }

        [Header("Scene")]
        public TinyPlayer Player;
        public Transform Body;               // visual root, faces +X
        public Transform[] Hips = new Transform[8];
        public Transform[] Knees = new Transform[8];
        public LineRenderer Thread;
        public LightFlicker KillLight;       // switched off when it appears
        public AudioSource Skitter;

        [Header("Beats")]
        public float RevealAtPlayerX = 21.8f;
        public float DropX = 20.2f;
        public float GiveUpAtPlayerX = 44.6f;   // once you're out under the door
        public float StopX = 41.2f;
        public float BodyHeight = 1.0f;

        [Header("Chase")]
        public float BaseSpeed = 3.8f;       // faster than the player (3.2): darkness is never safe
        public float CatchUpSpeed = 4.6f;    // when far behind
        public float LungeSpeed = 5.0f;      // when close
        public float KillDistance = 0.95f;

        [Header("Light")]
        public float LightMargin = 1.3f;     // how far from a lit zone's edge it stops
        public float RecoilSpeed = 6f;

        public bool Blocked { get; private set; }
        float _nextHiss;

        public State Current { get; private set; } = State.Hidden;
        public static TinySpider Instance { get; private set; }
        public float DistanceToPlayer => Player ? Player.transform.position.x - transform.position.x : 99f;

        Vector3 _hiddenPos;
        float _stateTime, _speed, _fallV, _gait;
        float _upper = 50f, _knee = -117f;
        Quaternion[] _hipBase = new Quaternion[8];

        void Awake()
        {
            Instance = this;
            _hiddenPos = transform.position;
            // The builder poses each hip as yaw * pitch(_upper); keep only the yaw as the base.
            for (int i = 0; i < 8; i++) if (Hips[i]) _hipBase[i] = Hips[i].localRotation * Quaternion.Euler(0f, 0f, -_upper);
            OnReset();
        }

        void Update()
        {
            _stateTime += Time.deltaTime;
            bool paused = TinyGame.Instance != null && TinyGame.Instance.Busy && Current != State.Thwarted;

            switch (Current)
            {
                case State.Hidden:
                    if (Player.transform.position.x > RevealAtPlayerX && Player.Grounded && Player.transform.position.y > 1.5f)
                        Enter(State.Dropping);
                    break;

                case State.Dropping:
                {
                    // Accelerating drop on the thread onto whatever is below.
                    float ground = GroundY(DropX) + BodyHeight;
                    var p = transform.position;
                    _fallV += 30f * Time.deltaTime;
                    p.y = Mathf.Max(ground, p.y - _fallV * Time.deltaTime);
                    transform.position = p;
                    if (p.y <= ground + 0.001f)
                    {
                        TinySounds.Screech();
                        TinyCamera.Shake(0.35f, 0.5f);
                        if (KillLight) KillLight.Off = true;
                        Enter(State.Rearing);
                    }
                    break;
                }

                case State.Rearing:
                    Body.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Mathf.Clamp01(_stateTime / 0.45f) * Mathf.PI) * 28f);
                    if (_stateTime > 0.5f)
                    {
                        if (Thread) Thread.enabled = false;
                        TinySounds.ChaseStart();
                        TinyCamera.SetChase(true);
                        Enter(State.Chasing);
                    }
                    break;

                case State.Chasing:
                    if (paused) break;
                    if (Player.transform.position.x > GiveUpAtPlayerX) { GiveUp(); break; }
                    Chase();
                    break;

                case State.Thwarted:
                    // Rear up and claw at the gap.
                    Body.localRotation = Quaternion.Euler(0f, 0f, 22f + Mathf.Sin(_stateTime * 14f) * 6f);
                    break;
            }

            if (Thread && Thread.enabled)
            {
                Thread.SetPosition(0, new Vector3(transform.position.x, 16f, transform.position.z));
                Thread.SetPosition(1, transform.position + Vector3.up * 0.5f);
            }

            float legSpeed = Current == State.Chasing && !paused ? (Blocked && _speed >= 0f ? 1.2f : Mathf.Abs(_speed)) : 0f;
            AnimateLegs(legSpeed);
            if (Skitter) Skitter.volume = Mathf.MoveTowards(Skitter.volume,
                Current == State.Chasing && !paused ? 0.75f : 0f, Time.deltaTime * 3f);
        }

        void Chase()
        {
            var p = transform.position;

            // Light: find the nearest lit zone ahead, and whether we're caught inside one.
            float edge = StopX;
            LightZone inside = null;
            foreach (var z in LightZone.All)
            {
                if (!z.IsLit) continue;
                if (p.x > z.MinX - LightMargin * 0.5f && p.x < z.MaxX) inside = z;
                else if (z.MinX - LightMargin > p.x - 0.01f) edge = Mathf.Min(edge, z.MinX - LightMargin);
            }

            bool wasBlocked = Blocked;
            if (inside != null)
            {
                // Caught by the light: scuttle backwards out of it.
                if (!wasBlocked) { TinySounds.Hiss(); TinyCamera.Shake(0.12f, 0.25f); }
                _speed = -RecoilSpeed;
                p.x = Mathf.Max(p.x - RecoilSpeed * Time.deltaTime, inside.MinX - LightMargin);
                Blocked = true;
            }
            else
            {
                float gap = DistanceToPlayer;
                float goal = gap > 4f ? CatchUpSpeed : gap < 1.8f ? LungeSpeed : BaseSpeed;
                _speed = Mathf.MoveTowards(Mathf.Max(_speed, 0f), goal, 8f * Time.deltaTime);
                p.x = Mathf.Min(p.x + _speed * Time.deltaTime, edge);
                Blocked = p.x >= edge - 0.01f && Player.transform.position.x > edge;
                if (Blocked) _speed = 0f;
            }
            if (Blocked && Time.time > _nextHiss) { TinySounds.Hiss(); _nextHiss = Time.time + Random.Range(1.8f, 2.8f); }
            if (Blocked && !wasBlocked) _nextHiss = Time.time + 1.5f;

            // Follow the ground: snap up onto ledges, fall off edges.
            float ground = GroundY(p.x) + BodyHeight;
            if (p.y > ground + 0.02f) { _fallV += 25f * Time.deltaTime; p.y = Mathf.Max(ground, p.y - _fallV * Time.deltaTime); }
            else { _fallV = 0f; p.y = Mathf.Lerp(p.y, ground, 1f - Mathf.Exp(-20f * Time.deltaTime)); }
            transform.position = p;
            // Held back by light: rear up and sway, front legs pawing. Otherwise run flat.
            var pose = Blocked ? Quaternion.Euler(0f, 0f, 18f + Mathf.Sin(Time.time * 9f) * 5f) : Quaternion.identity;
            Body.localRotation = Quaternion.Slerp(Body.localRotation, pose, 1f - Mathf.Exp(-8f * Time.deltaTime));

            Vector3 pp = Player.transform.position;
            if (pp.x - p.x < KillDistance && Mathf.Abs(pp.y + 0.5f - p.y) < 1.4f && pp.x > p.x - 0.5f)
                TinyGame.Instance.Die();
        }

        void GiveUp()
        {
            TinySounds.Screech();
            TinySounds.ChaseStop();
            TinyCamera.SetChase(false);
            Enter(State.Thwarted);
        }

        float GroundY(float x)
        {
            float best = -50f;
            foreach (var h in Physics.RaycastAll(new Vector3(x, 15f, 0f), Vector3.down, 40f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.GetComponentInParent<TinyPlayer>() != null) continue;
                if (h.point.y > best) best = h.point.y;
            }
            return best;
        }

        // Alternating tetrapod gait: legs 0,2 on one side + 1,3 on the other swing together.
        void AnimateLegs(float speed)
        {
            _gait += speed * Time.deltaTime * 4.2f;
            float idle = Mathf.Sin(Time.time * 2f) * 3f;
            for (int i = 0; i < 8; i++)
            {
                if (!Hips[i] || !Knees[i]) continue;
                int k = i % 4;
                bool groupA = (k % 2 == 0) == (i < 4);
                float phase = _gait + (groupA ? 0f : Mathf.PI);
                float amount = Mathf.Clamp01(speed / 2f);
                float swing = Mathf.Sin(phase) * 24f * amount;
                float lift = Mathf.Max(0f, Mathf.Cos(phase)) * 22f * amount;
                Hips[i].localRotation = Quaternion.AngleAxis(swing, Vector3.up) * _hipBase[i] * Quaternion.Euler(0f, 0f, _upper + lift + idle);
                Knees[i].localRotation = Quaternion.Euler(0f, 0f, _knee - lift * 0.6f);
            }
        }

        void Enter(State s)
        {
            Current = s;
            _stateTime = 0f;
            _fallV = 0f;
            if (s == State.Dropping)
            {
                transform.position = new Vector3(DropX, 14f, 0f);
                if (Thread) Thread.enabled = true;
            }
        }

        void OnReset()
        {
            Current = State.Hidden;
            _stateTime = 0f; _speed = 0f; _fallV = 0f;
            Blocked = false;
            transform.position = _hiddenPos;
            if (Body) Body.localRotation = Quaternion.identity;
            if (Thread) Thread.enabled = false;
            if (KillLight) KillLight.Off = false;
            if (Skitter) Skitter.volume = 0f;
            TinySounds.ChaseStop();
            TinyCamera.SetChase(false);
        }
    }
}
