using System.Collections;
using UnityEngine;

namespace Tiny
{
    // Water gushing from the gutter in bursts. A thin drip warns you it's coming;
    // get caught in the full stream and you're washed away.
    [RequireComponent(typeof(Collider))]
    public class PulsingHazard : MonoBehaviour
    {
        public static PulsingHazard Instance { get; private set; }

        public float OnSeconds = 2.2f;
        public float OffSeconds = 1.8f;
        public float WarnSeconds = 0.6f;
        public Transform Stream;             // scaled on/off
        public Transform Drip;               // thin warning trickle
        public ParticleSystem Splash;
        public AudioSource Pour;

        public bool IsOn { get; private set; }
        public float TimeUntilOn { get; private set; }

        float _streamWidth, _pourVolume;
        bool _playerInside;

        void Awake()
        {
            Instance = this;
            GetComponent<Collider>().isTrigger = true;
            if (Stream) _streamWidth = Stream.localScale.x;
            if (Pour) _pourVolume = Pour.volume;
        }

        IEnumerator Start()
        {
            SetState(false, false);
            while (true)
            {
                // Off, then a warning trickle, then the gush.
                for (float t = OffSeconds; t > 0f; t -= Time.deltaTime)
                {
                    TimeUntilOn = t;
                    SetState(false, t < WarnSeconds);
                    yield return null;
                }
                TimeUntilOn = 0f;
                SetState(true, false);
                if (_playerInside) TinyGame.Instance?.Die();
                yield return new WaitForSeconds(OnSeconds);
                TimeUntilOn = OffSeconds;
            }
        }

        void SetState(bool on, bool warn)
        {
            IsOn = on;
            if (Stream)
            {
                var s = Stream.localScale;
                s.x = s.z = on ? _streamWidth : 0.001f;
                Stream.localScale = s;
            }
            if (Drip) Drip.gameObject.SetActive(warn || on);
            if (Splash)
            {
                var e = Splash.emission;
                e.enabled = on;
            }
            if (Pour) Pour.volume = on ? _pourVolume : (warn ? _pourVolume * 0.15f : 0f);
        }

        void OnTriggerEnter(Collider other)
        {
            if (other.GetComponentInParent<TinyPlayer>() == null) return;
            _playerInside = true;
            if (IsOn) { TinySounds.Splash(); TinyGame.Instance?.Die(); }
        }

        void OnTriggerExit(Collider other)
        {
            if (other.GetComponentInParent<TinyPlayer>() != null) _playerInside = false;
        }
    }
}
