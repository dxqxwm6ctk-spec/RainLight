using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Tiny
{
    // Runs the opening: flies the camera along its path over the stormy farm, makes the
    // lightning hit the power pole (sparks, power out), dives down to the tiny hero in
    // the grass, then fades and loads the first level. Tap / any key skips (after 1.5 s).
    public class IntroDirector : MonoBehaviour
    {
        public CinematicPath Path;
        public Camera Cam;
        public CanvasGroup Fade;
        public string NextScene = "TinyStorm";

        [Header("The strike")]
        public float StrikeAt = 11.5f;
        public Transform StrikeTarget;      // top of the power pole
        public ParticleSystem Sparks;
        public AudioSource Zap;
        public PowerOut Power;

        [Header("Title screen")]
        public bool WaitForTitle;           // hold on the first shot until Begin() (the title screen calls it)

        [Header("Timing")]
        public float FadeInSeconds = 2f;
        public float FadeOutSeconds = 1.6f;

        public static bool Finished;         // for automated checks
        public static float CurrentTime;     // seconds into the intro (for checks)
        public float Time01 => Path.Duration > 0 ? _t / Path.Duration : 1f;

        float _t;
        bool _struck, _leaving, _waiting;

        void Start()
        {
            Finished = false;
            CurrentTime = 0f;
            Path.Apply(Cam, 0f);
            _waiting = WaitForTitle;
            if (_waiting) { if (Fade) Fade.alpha = 0f; return; }   // the title shows the farm behind it
            StartCoroutine(FadeTo(0f, FadeInSeconds));
        }

        // The title screen hands over: from black, into the opening shot.
        public void Begin()
        {
            if (!_waiting) return;
            _waiting = false;
            _t = 0f;
            if (Fade) Fade.alpha = 1f;
            StartCoroutine(FadeTo(0f, FadeInSeconds));
        }

        void Update()
        {
            if (_leaving || _waiting) return;
            _t += Time.deltaTime;
            CurrentTime = _t;
            Path.Apply(Cam, _t);

            if (!_struck && _t >= StrikeAt)
            {
                _struck = true;
                if (StrikeTarget) Lightning.Strike(StrikeTarget.position);
                else Lightning.Strike();
                if (Sparks) Sparks.Play();
                if (Zap) Zap.Play();
                if (Power) Power.Trigger();
            }

            if (_t >= Path.Duration) Leave();
            else if (_t > 1.5f && SkipPressed()) Leave();
        }

        static bool SkipPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.anyKey.wasPressedThisFrame) return true;
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) return true;
            var touch = Touchscreen.current;
            return touch != null && touch.primaryTouch.press.wasPressedThisFrame;
        }

        void Leave()
        {
            _leaving = true;
            StartCoroutine(LeaveRoutine());
        }

        IEnumerator LeaveRoutine()
        {
            yield return FadeTo(1f, FadeOutSeconds);
            Finished = true;
            yield return new WaitForSeconds(0.3f);
            SceneManager.LoadScene(NextScene);
        }

        IEnumerator FadeTo(float target, float seconds)
        {
            if (Fade == null) yield break;
            float start = Fade.alpha;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                Fade.alpha = Mathf.SmoothStep(start, target, t / seconds);
                yield return null;
            }
            Fade.alpha = target;
        }
    }
}
