using System.Collections.Generic;
using UnityEngine;

namespace Tiny
{
    // All game audio in one place: one-shots from a small pool of sources, plus the
    // ambience loops and the can-scrape loop. Other scripts just call TinySounds.X().
    public class TinySounds : MonoBehaviour
    {
        public static TinySounds Instance { get; private set; }

        [Header("Player")]
        public AudioClip[] Steps;
        public AudioClip Jump, Land;
        [Header("World")]
        public AudioClip Scrape, Clang, WoodThud;
        [Header("Ambience")]
        public AudioClip Rain, Drone;
        [Header("Moments")]
        public AudioClip Death, EndSwell;
        [Header("Spider")]
        public AudioClip Screeching, ChaseMusic;
        [Header("Light")]
        public AudioClip SwitchClick;
        [Header("Water")]
        public AudioClip SplashClip;
        [Range(0, 1)] public float ChaseVolume = 0.7f;

        [Range(0, 1)] public float RainVolume = 0.22f;
        [Range(0, 1)] public float DroneVolume = 0.25f;

        // For automated tests: how many times each clip has played.
        public static readonly Dictionary<string, int> PlayCounts = new Dictionary<string, int>();

        readonly List<AudioSource> _pool = new List<AudioSource>();
        AudioSource _scrape, _rain, _drone, _chase;
        float _chaseGoal;
        int _lastStep = -1;
        float _scrapeGoal;

        void Awake()
        {
            Instance = this;
            PlayCounts.Clear();
            for (int i = 0; i < 8; i++) _pool.Add(NewSource(false));
            _scrape = NewSource(true); _scrape.clip = Scrape; _scrape.volume = 0f;
            _rain = NewSource(true); _rain.clip = Rain; _rain.volume = RainVolume;
            _drone = NewSource(true); _drone.clip = Drone; _drone.volume = DroneVolume;
            _chase = NewSource(true); _chase.clip = ChaseMusic; _chase.volume = 0f;
        }

        void Start()
        {
            if (Rain) { _rain.Play(); Count(Rain); }
            if (Drone) { _drone.Play(); Count(Drone); }
            if (Scrape) _scrape.Play();
        }

        void Update()
        {
            // Smooth the scrape loop in and out so starting/stopping a push never clicks.
            _scrape.volume = Mathf.MoveTowards(_scrape.volume, _scrapeGoal, Time.deltaTime * 4f);
            _scrapeGoal = 0f;

            // Chase music: hits fast, lets go slowly. Drone ducks under it.
            float rate = _chaseGoal > _chase.volume ? 3f : 0.6f;
            _chase.volume = Mathf.MoveTowards(_chase.volume, _chaseGoal, Time.deltaTime * rate);
            if (_chase.volume <= 0f && _chase.isPlaying) _chase.Stop();
        }

        AudioSource NewSource(bool loop)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 0f;
            return s;
        }

        void Play(AudioClip clip, float volume, float pitchJitter = 0.05f, float pitch = 1f)
        {
            if (clip == null) return;
            var src = _pool.Find(s => !s.isPlaying) ?? _pool[0];
            src.pitch = pitch + Random.Range(-pitchJitter, pitchJitter);
            src.PlayOneShot(clip, volume);
            Count(clip);
        }

        static void Count(AudioClip clip)
        {
            PlayCounts.TryGetValue(clip.name, out int n);
            PlayCounts[clip.name] = n + 1;
        }

        // ---------- calls from gameplay ----------
        public static void Step()
        {
            var me = Instance;
            if (me == null || me.Steps == null || me.Steps.Length == 0) return;
            int i;
            do i = Random.Range(0, me.Steps.Length); while (me.Steps.Length > 1 && i == me._lastStep);
            me._lastStep = i;
            me.Play(me.Steps[i], 0.55f, 0.08f);
        }

        public static void Jumped() => Instance?.Play(Instance.Jump, 0.35f);
        public static void Landed(float impact) => Instance?.Play(Instance.Land, Mathf.Clamp01(impact / 8f) * 0.9f);
        public static void Pushing()
        {
            if (Instance == null) return;
            if (Instance._scrape.volume < 0.01f && Instance.Scrape) Count(Instance.Scrape);   // count push starts
            Instance._scrapeGoal = 0.6f;
        }
        public static void PlankHit(bool first)
        {
            if (Instance == null) return;
            Instance.Play(Instance.WoodThud, first ? 0.9f : 0.4f, 0.02f);
            if (first) Instance.Play(Instance.Clang, 0.8f, 0.02f);
        }
        public static void Died() => Instance?.Play(Instance.Death, 0.8f, 0f);
        public static void Screech() => Instance?.Play(Instance.Screeching, 0.9f, 0.04f);
        // Lower, quieter version: the spider held back by light.
        public static void Hiss() => Instance?.Play(Instance.Screeching, 0.4f, 0.05f, 0.7f);
        public static void Click() => Instance?.Play(Instance.SwitchClick, 0.9f, 0.03f);
        public static void Splash() => Instance?.Play(Instance.SplashClip, 0.9f, 0.08f);

        public static void ChaseStart()
        {
            var me = Instance;
            if (me == null || me.ChaseMusic == null) return;
            if (!me._chase.isPlaying) { me._chase.time = 0f; me._chase.Play(); Count(me.ChaseMusic); }
            me._chaseGoal = me.ChaseVolume;
        }

        public static void ChaseStop() { if (Instance) Instance._chaseGoal = 0f; }
        public static void Ended()
        {
            if (Instance == null) return;
            Instance.Play(Instance.EndSwell, 0.8f, 0f);
            Instance.StartCoroutine(Instance.FadeAmbience());
        }

        System.Collections.IEnumerator FadeAmbience()
        {
            for (float t = 0; t < 3f; t += Time.deltaTime)
            {
                _rain.volume = Mathf.Lerp(RainVolume, 0.08f, t / 3f);
                _drone.volume = Mathf.Lerp(DroneVolume, 0f, t / 3f);
                yield return null;
            }
        }
    }
}
