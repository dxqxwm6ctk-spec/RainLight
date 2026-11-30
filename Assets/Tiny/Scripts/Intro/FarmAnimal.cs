using UnityEngine;

namespace Tiny
{
    // A farm animal in the intro. Uneasy before the storm breaks (sounds, a slight shiver);
    // when the lightning knocks the power out it startles - a short eased jolt back while its
    // own startle animation plays - turns toward safety and runs: speeding up gradually,
    // following a smooth curve through its waypoints, leaning into turns, with the run cycle
    // sped up or slowed to match its real pace so the feet don't slide. All animation changes
    // are cross-faded. The cow ends inside the barn; the dog slows to a stop and settles.
    public class FarmAnimal : MonoBehaviour
    {
        public PowerOut Trigger;                 // reacts when this goes out
        public float Delay = 0.3f;               // reaction time after the strike

        [Header("Animator states (cross-faded)")]
        public string CalmState = "Calm";
        public string StartleState = "Startle";
        public string RunState = "Run";
        public string EndState = "End";
        public float Blend = 0.25f;

        [Header("Before the strike (dread)")]
        public AudioClip[] UneasyCries;
        public float[] UneasyTimes;              // seconds after the scene starts
        public float UneasyVolume = 1f;
        public float Tremble;                    // degrees of nervous shiver

        [Header("Startle")]
        public float StartleSeconds = 1.2f;
        public float JumpBack = 0.4f;            // metres, eased out over ~0.4 s
        public float RearAngle;                  // optional nose-up tilt (keep small or 0)
        public AudioClip[] Cries;
        public float[] CryTimes;                 // seconds into the startle
        public AudioClip EndCry;
        public float CryVolume = 1f;

        [Header("Run")]
        public Vector3[] Path = new Vector3[0];
        public float Speed = 6f;                 // top speed, m/s
        public float Acceleration = 7f;          // m/s²
        public float NominalRunSpeed = 6f;       // speed the run animation was made for
        public float TurnRate = 160f;            // max degrees per second
        public float LookAhead = 1.6f;           // metres ahead on the path to steer toward
        public float LeanPerTurn = 0.05f;        // body roll (deg) per (deg/s) of turning
        public float MaxLean = 9f;
        public float StopDistance = 2.5f;        // ease to a halt over this distance (if not hiding)
        public bool HideAtEnd;                   // e.g. vanishes inside the barn
        public Light Torch;                      // the farmer's flashlight: clicks on as he sets off

        public enum Phase { Calm, Startle, Run, Done }
        public Phase Current { get; private set; } = Phase.Calm;

        Animator _anim;
        AudioSource _voice, _distantVoice;
        int _cry, _uneasy;
        float _panicAt = -1f, _phaseStart, _sceneStart, _speed, _lean, _pathLength, _travelled;
        Vector3 _startlePos;
        Quaternion _restRot, _yaw;

        void Awake()
        {
            _anim = GetComponentInChildren<Animator>();
            if (_anim) { _anim.applyRootMotion = false; Play(CalmState, 0f); }

            _voice = NewVoice(0.75f, 3f, 60f);
            _distantVoice = NewVoice(0.35f, 10f, 120f);   // dread sounds carry across the farm
            _sceneStart = Time.time;
            _restRot = transform.rotation;
            _yaw = _restRot;
            if (Torch) Torch.enabled = false;
        }

        AudioSource NewVoice(float spatial, float min, float max)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false; s.spatialBlend = spatial; s.minDistance = min; s.maxDistance = max;
            return s;
        }

        void Play(string state, float blend)
        {
            if (_anim == null || string.IsNullOrEmpty(state)) return;
            int hash = Animator.StringToHash(state);
            if (_anim.HasState(0, hash)) _anim.CrossFadeInFixedTime(hash, blend);
        }

        void Update()
        {
            switch (Current)
            {
                case Phase.Calm: UpdateCalm(); break;
                case Phase.Startle: UpdateStartle(); break;
                case Phase.Run: UpdateRun(); break;
            }
        }

        // ---------- before the strike ----------
        void UpdateCalm()
        {
            // Counted from the start of the intro itself (not the scene), so nothing happens
            // while the title screen is up.
            float since = IntroDirector.CurrentTime;
            while (UneasyCries != null && UneasyTimes != null && _uneasy < UneasyCries.Length
                   && _uneasy < UneasyTimes.Length && since >= UneasyTimes[_uneasy])
            {
                if (UneasyCries[_uneasy]) _distantVoice.PlayOneShot(UneasyCries[_uneasy], UneasyVolume);
                _uneasy++;
            }
            if (Tremble > 0f)
            {
                float s = (Mathf.PerlinNoise(Time.time * 6f, 0.5f) - 0.5f) * 2f * Tremble;
                float r = (Mathf.PerlinNoise(0.3f, Time.time * 5f) - 0.5f) * Tremble;
                transform.rotation = _restRot * Quaternion.Euler(r, 0f, s);
            }
            if (Trigger && Trigger.IsOut)
            {
                if (_panicAt < 0f) _panicAt = Time.time + Delay;
                if (Time.time >= _panicAt) BeginStartle();
            }
        }

        // ---------- the startle ----------
        void BeginStartle()
        {
            Current = Phase.Startle;
            _phaseStart = Time.time;
            _startlePos = transform.position;
            _yaw = _restRot;
            _cry = 0;
            _distantVoice.Stop();
            Play(StartleState, 0.12f);   // fast: it's a flinch
        }

        void UpdateStartle()
        {
            float t = Time.time - _phaseStart;
            float u = Mathf.Clamp01(t / StartleSeconds);

            // Eased jolt backwards (fast out, gentle settle), never a robotic slide.
            float j = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.4f), 3f);
            Vector3 back = -(_restRot * Vector3.forward) * JumpBack * j;
            transform.position = _startlePos + back;

            // In the second half, turn smoothly toward the escape route.
            if (Path.Length > 0 && u > 0.45f)
            {
                Vector3 to = Path[0] - transform.position; to.y = 0f;
                if (to.sqrMagnitude > 0.01f)
                {
                    var want = Quaternion.LookRotation(to.normalized, Vector3.up);
                    _yaw = Quaternion.RotateTowards(_yaw, want, TurnRate * 0.8f * Time.deltaTime);
                }
            }
            float rear = RearAngle * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.6f));
            transform.rotation = _yaw * Quaternion.Euler(-rear, 0f, 0f);

            while (Cries != null && CryTimes != null && _cry < Cries.Length && _cry < CryTimes.Length && t >= CryTimes[_cry])
            {
                // A touch of natural variation in pitch on top of the different takes.
                _voice.pitch = Random.Range(0.96f, 1.04f);
                if (Cries[_cry]) _voice.PlayOneShot(Cries[_cry], CryVolume);
                _cry++;
            }

            if (u >= 1f)
            {
                if (Path.Length == 0) { Current = Phase.Done; return; }
                Current = Phase.Run;
                _speed = 0.5f;
                _travelled = Project(transform.position);
                Play(RunState, Blend);
                if (Torch) Torch.enabled = true;
            }
        }

        // ---------- the run ----------
        // Point on the polyline (start → Path[0] → ...) at distance d.
        Vector3 PointAt(float d, Vector3 start)
        {
            Vector3 a = start; float acc = 0f;
            for (int i = 0; i < Path.Length; i++)
            {
                float seg = Vector3.Distance(Flat(a), Flat(Path[i]));
                if (d <= acc + seg) return Vector3.Lerp(Flat(a), Flat(Path[i]), seg > 0f ? (d - acc) / seg : 1f);
                acc += seg; a = Path[i];
            }
            return Flat(Path[Path.Length - 1]);
        }

        Vector3 _runStart;

        // The run starts wherever the startle left it; measure the path from there.
        float Project(Vector3 p)
        {
            _runStart = Flat(p);
            _pathLength = 0f;
            Vector3 prev = _runStart;
            for (int i = 0; i < Path.Length; i++) { _pathLength += Vector3.Distance(prev, Flat(Path[i])); prev = Flat(Path[i]); }
            return 0f;
        }

        void UpdateRun()
        {
            float remaining = _pathLength - _travelled;
            bool stopping = !HideAtEnd && remaining < StopDistance;

            // Speed: accelerate to top speed; ease down near the end if it stops there.
            float target = stopping ? Mathf.Lerp(0f, Speed, Mathf.Clamp01(remaining / StopDistance)) : Speed;
            _speed = Mathf.MoveTowards(_speed, target, Acceleration * Time.deltaTime);

            // Steer toward a point a little ahead on the path: smooth curves, no zigzags.
            Vector3 carrot = PointAt(Mathf.Min(_travelled + LookAhead, _pathLength), _runStart);
            Vector3 to = carrot - Flat(transform.position);
            float turn = 0f;
            if (to.sqrMagnitude > 0.0004f)
            {
                var want = Quaternion.LookRotation(to.normalized, Vector3.up);
                var before = _yaw;
                _yaw = Quaternion.RotateTowards(_yaw, want, TurnRate * Time.deltaTime);
                turn = Vector3.SignedAngle(before * Vector3.forward, _yaw * Vector3.forward, Vector3.up) / Mathf.Max(Time.deltaTime, 1e-4f);
            }

            // Lean into the turn (roll), smoothed.
            float leanGoal = Mathf.Clamp(-turn * LeanPerTurn, -MaxLean, MaxLean) * Mathf.Clamp01(_speed / Speed);
            _lean = Mathf.Lerp(_lean, leanGoal, 1f - Mathf.Exp(-6f * Time.deltaTime));
            transform.rotation = _yaw * Quaternion.Euler(0f, 0f, _lean);

            float step = _speed * Time.deltaTime;
            transform.position += (_yaw * Vector3.forward) * step;
            _travelled += step;

            // Run cycle matches the real pace (no foot sliding).
            if (_anim) _anim.speed = Mathf.Clamp(_speed / Mathf.Max(NominalRunSpeed, 0.1f), 0.45f, 1.35f);

            if (remaining <= 0.05f || (stopping && _speed < 0.15f)) Stop();
        }

        void Stop()
        {
            Current = Phase.Done;
            if (_anim) _anim.speed = 1f;
            if (EndCry) _voice.PlayOneShot(EndCry, CryVolume * 0.8f);
            if (HideAtEnd) { gameObject.SetActive(false); return; }
            transform.rotation = _yaw;
            Play(EndState, 0.4f);
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
