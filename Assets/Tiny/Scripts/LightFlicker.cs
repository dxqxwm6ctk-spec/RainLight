using UnityEngine;

namespace Tiny
{
    // Uneven flicker for an old bulb: mostly steady, with short dips.
    [RequireComponent(typeof(Light))]
    public class LightFlicker : MonoBehaviour
    {
        public float DipChancePerSecond = 0.8f;
        public float DipDepth = 0.75f;
        public AudioSource Buzz;          // optional hum that drops out with the light
        public bool Off;                  // dead bulb: no light, no hum
        float _buzzBase;

        Light _light;
        float _base;
        float _dip;

        void Awake()
        {
            _light = GetComponent<Light>();
            _base = _light.intensity;
            if (Buzz) _buzzBase = Buzz.volume;
        }

        void Update()
        {
            if (Off)
            {
                _light.intensity = 0f;
                if (Buzz) Buzz.volume = 0f;
                return;
            }
            if (Random.value < DipChancePerSecond * Time.deltaTime) _dip = Random.Range(0.3f, 1f) * DipDepth;
            _dip = Mathf.MoveTowards(_dip, 0f, Time.deltaTime * 4f);
            float noise = (Mathf.PerlinNoise(Time.time * 7f, 0.3f) - 0.5f) * 0.1f;
            _light.intensity = _base * (1f - _dip + noise);
            if (Buzz) Buzz.volume = _buzzBase * (1f - _dip);
        }
    }
}
