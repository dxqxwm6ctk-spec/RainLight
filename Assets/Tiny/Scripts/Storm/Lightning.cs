using System.Collections;
using UnityEngine;

namespace Tiny
{
    // Storm lightning: a random double/triple flash every few seconds, thunder after a
    // distance-dependent delay. Strike() forces a big close one (used for story beats).
    public class Lightning : MonoBehaviour
    {
        public static Lightning Instance { get; private set; }

        public Light Sky;                    // directional "storm sky" light
        public float FlashIntensity = 3.2f;
        public Color FlashAmbient = new Color(0.55f, 0.6f, 0.75f);
        public Vector2 Interval = new Vector2(6f, 12f);
        public AudioClip Thunder;
        public AudioClip[] ExtraThunder;     // optional recordings; one is picked at random
        public AudioSource Source;

        [Header("Visible bolts (optional)")]
        public Material BoltCore;
        public Material BoltHalo;
        public float BoltWidth = 0.3f;
        public bool DistantBolts;            // random bolts far off across the sky
        public Vector2 DistantX = new Vector2(-160f, 160f);
        public Vector2 DistantZ = new Vector2(90f, 190f);
        public Light ImpactLight;            // moved to the strike point for the close one

        public static int Strikes;           // for automated tests
        public static int Bolts;
        public static bool Hold;             // the title screen runs its own strikes; pause the random ones
        public static float FlashLevel;      // 0..1, how lit the sky is right now (the title screen reads it)

        int _lastExtra = -1;
        float _baseIntensity;
        Color _baseAmbient;
        Coroutine _flash;

        void Awake()
        {
            Instance = this;
            _baseIntensity = Sky.intensity;
            _baseAmbient = RenderSettings.ambientLight;
        }

        IEnumerator Start()
        {
            yield return new WaitForSeconds(2.5f);
            while (true)
            {
                while (Hold) yield return null;
                float strength = Random.Range(0.25f, 0.7f);
                float delay = Random.Range(0.8f, 3f);
                Flash(strength, delay);
                if (DistantBolts && BoltCore && Random.value < 0.75f)
                {
                    // Far away cloud-to-ground bolt; the further, the later the thunder.
                    var ground = new Vector3(Random.Range(DistantX.x, DistantX.y), 0f, Random.Range(DistantZ.x, DistantZ.y));
                    var top = ground + new Vector3(Random.Range(-25f, 25f), Random.Range(70f, 95f), Random.Range(-10f, 10f));
                    LightningBolt.Spawn(transform, BoltCore, BoltHalo, top, ground, BoltWidth * 4f);
                    Bolts++;
                }
                yield return new WaitForSeconds(Random.Range(Interval.x, Interval.y));
            }
        }

        // A big close strike: brightest flash, thunder almost at once, camera jolt.
        public static void Strike()
        {
            if (Instance == null) return;
            Instance.Flash(1f, 0.15f);
            TinyCamera.Shake(0.3f, 0.6f);
        }

        // A close strike that visibly hits a point (e.g. the power pole).
        public static void Strike(Vector3 target)
        {
            if (Instance == null) return;
            Strike();
            var me = Instance;
            if (!me.BoltCore) return;
            var top = target + new Vector3(Random.Range(-12f, 12f), 55f, Random.Range(5f, 20f));
            if (me.ImpactLight) me.ImpactLight.transform.position = target + Vector3.up * 0.5f;
            LightningBolt.Spawn(me.transform, me.BoltCore, me.BoltHalo, top, target, me.BoltWidth, me.ImpactLight);
            Bolts++;
        }

        // A strike chosen by the title screen: flash, a bolt down to groundPoint, thunder after a delay.
        public void TitleStrike(Vector3 groundPoint, float strength, float thunderDelay)
        {
            Flash(strength, thunderDelay);
            if (!BoltCore) return;
            var top = groundPoint + new Vector3(Random.Range(-20f, 20f), Random.Range(60f, 90f), Random.Range(-8f, 8f));
            LightningBolt.Spawn(transform, BoltCore, BoltHalo, top, groundPoint, BoltWidth * Mathf.Lerp(4f, 1.5f, strength));
            Bolts++;
        }

        void Flash(float strength, float thunderDelay)
        {
            if (_flash != null) StopCoroutine(_flash);
            _flash = StartCoroutine(FlashRoutine(strength, thunderDelay));
        }

        IEnumerator FlashRoutine(float strength, float thunderDelay)
        {
            Strikes++;
            StartCoroutine(ThunderAfter(strength, thunderDelay));
            int pulses = Random.Range(2, 4);
            for (int i = 0; i < pulses; i++)
            {
                Set(strength * Random.Range(0.6f, 1f));
                yield return new WaitForSeconds(Random.Range(0.04f, 0.09f));
                Set(strength * 0.1f);
                yield return new WaitForSeconds(Random.Range(0.05f, 0.14f));
            }
            Set(strength);
            // Afterglow fades out.
            for (float t = 0f; t < 0.35f; t += Time.deltaTime)
            {
                Set(strength * (1f - t / 0.35f));
                yield return null;
            }
            Set(0f);
        }

        IEnumerator ThunderAfter(float strength, float thunderDelay)
        {
            yield return new WaitForSeconds(Mathf.Max(0f, thunderDelay));
            // The close strike gets the close take; distant flashes cycle through the other takes,
            // never the same one twice in a row.
            var clip = Thunder;
            if (strength < 0.95f && ExtraThunder != null && ExtraThunder.Length > 0)
            {
                _lastExtra = (_lastExtra + 1 + (ExtraThunder.Length > 2 ? Random.Range(0, ExtraThunder.Length - 1) : 0)) % ExtraThunder.Length;
                clip = ExtraThunder[_lastExtra];
            }
            if (Source && clip)
            {
                Source.pitch = strength < 0.95f ? Random.Range(0.92f, 1.04f) : 1f;   // farther = a touch lower, varied
                Source.PlayOneShot(clip, Mathf.Lerp(0.5f, 1f, strength));
            }
        }

        void Set(float k)
        {
            FlashLevel = k;
            Sky.intensity = Mathf.Lerp(_baseIntensity, FlashIntensity, k);
            RenderSettings.ambientLight = Color.Lerp(_baseAmbient, FlashAmbient, k);
        }
    }
}
