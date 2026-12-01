using UnityEngine;

namespace Tiny
{
    // Keeps the storm feeling alive and coherent: wind comes in gusts, and each gust
    // slants the rain, makes it heavier, and pushes the rain and wind sounds up together.
    public class WeatherSystem : MonoBehaviour
    {
        public ParticleSystem Rain;
        public AudioSource RainSound;
        public AudioSource WindSound;

        [Header("Rain")]
        public float BaseRate = 1500f;
        public Vector2 RateRange = new Vector2(0.65f, 1.35f);    // × BaseRate, calm → gust
        public Vector2 Slant = new Vector2(-1f, -6f);            // sideways speed, calm → gust

        [Header("Sound")]
        public Vector2 RainVolume = new Vector2(0.14f, 0.34f);
        public Vector2 WindVolume = new Vector2(0.08f, 0.32f);
        [Range(0f, 1f)] public float TitleDuck = 0.4f;   // gentler rain while on the title screen

        [Header("Gusts")]
        public float GustSpeed = 0.13f;      // how quickly the wind changes

        public float Gust { get; private set; }   // 0 calm .. 1 strongest

        float _seed, _duck = 1f;

        void Awake() => _seed = Random.value * 100f;

        void Start()
        {
            if (TitleScreen.Instance != null) _duck = TitleDuck;
            if (RainSound) RainSound.volume = RainVolume.x * _duck;
            if (WindSound) WindSound.volume = WindVolume.x * _duck;
        }

        void Update()
        {
            // Slow swell plus sharper bursts on top.
            float t = Time.time * GustSpeed + _seed;
            float swell = Mathf.PerlinNoise(t, 0.3f);
            float burst = Mathf.Pow(Mathf.PerlinNoise(t * 3.1f, 7.7f), 3f);
            float target = Mathf.Clamp01(swell * 0.75f + burst * 0.9f);
            Gust = Mathf.Lerp(Gust, target, 1f - Mathf.Exp(-2.5f * Time.deltaTime));

            if (Rain)
            {
                var em = Rain.emission;
                em.rateOverTime = BaseRate * Mathf.Lerp(RateRange.x, RateRange.y, Gust);
                var vel = Rain.velocityOverLifetime;
                vel.x = new ParticleSystem.MinMaxCurve(Mathf.Lerp(Slant.x, Slant.y, Gust));
            }

            float duckGoal = (TitleScreen.Instance != null && TitleScreen.Instance.Current != TitleScreen.Stage.Done) ? TitleDuck : 1f;
            _duck = Mathf.MoveTowards(_duck, duckGoal, Time.deltaTime * 0.6f);

            if (RainSound) RainSound.volume = Mathf.Lerp(RainVolume.x, RainVolume.y, Gust) * _duck;
            if (WindSound) WindSound.volume = Mathf.Lerp(WindVolume.x, WindVolume.y, Gust * Gust) * _duck;
        }
    }
}
