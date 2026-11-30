using System.Collections;
using UnityEngine;

namespace Tiny
{
    // A floor button the player steps on. It lights a bulb for a short while, then the
    // bulb flickers and dies - a warning that the dark (and the spider) is coming back.
    [RequireComponent(typeof(Collider))]
    public class LightSwitch : MonoBehaviour
    {
        public Light Bulb;                 // carries a LightZone
        public Renderer BulbRenderer;
        public Material BulbOn, BulbOff;
        public Transform Cap;              // pressed down while lit
        public AudioSource Hum;
        public float OnSeconds = 1.0f;
        public float FlickerSeconds = 0.7f;

        public static int TimesUsed;       // for automated tests
        public bool IsOn { get; private set; }

        float _full, _humVolume;
        Vector3 _capUp;
        Coroutine _run;

        void Awake()
        {
            GetComponent<Collider>().isTrigger = true;
            _full = Bulb.intensity;
            if (Hum) _humVolume = Hum.volume;
            if (Cap) _capUp = Cap.localPosition;
            SetLight(0f);
        }

        void OnTriggerEnter(Collider other)
        {
            if (IsOn || other.GetComponentInParent<TinyPlayer>() == null) return;
            _run = StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            IsOn = true;
            TimesUsed++;
            TinySounds.Click();
            if (Cap) Cap.localPosition = _capUp + Vector3.down * 0.05f;
            SetLight(1f);
            yield return new WaitForSeconds(OnSeconds);

            // Dying bulb: stutters, each dip a little longer.
            for (float t = 0f; t < FlickerSeconds; )
            {
                float off = Random.Range(0.04f, 0.06f + t * 0.15f);
                SetLight(Random.Range(0.05f, 0.25f));
                yield return new WaitForSeconds(off);
                t += off;
                float on = Random.Range(0.03f, 0.1f);
                SetLight(Random.Range(0.6f, 1f));
                yield return new WaitForSeconds(on);
                t += on;
            }
            SetLight(0f);
            if (Cap) Cap.localPosition = _capUp;
            yield return new WaitForSeconds(0.5f);
            IsOn = false;
        }

        void SetLight(float k)
        {
            Bulb.enabled = k > 0f;
            Bulb.intensity = _full * k;
            if (BulbRenderer) BulbRenderer.sharedMaterial = k > 0.5f ? BulbOn : BulbOff;
            if (Hum) Hum.volume = _humVolume * k;
        }

        void OnReset()
        {
            if (_run != null) StopCoroutine(_run);
            IsOn = false;
            if (Cap) Cap.localPosition = _capUp;
            SetLight(0f);
        }
    }
}
