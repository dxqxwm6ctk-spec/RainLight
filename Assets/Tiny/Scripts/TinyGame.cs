using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Tiny
{
    // Death -> fade -> reset puzzle objects -> respawn at the last checkpoint.
    // Also plays the end-of-level fade.
    public class TinyGame : MonoBehaviour
    {
        public static TinyGame Instance { get; private set; }

        public TinyPlayer Player;
        public TinyCamera Cam;
        public Transform Respawn;
        public CanvasGroup Fade;
        public Text EndText;
        public float FadeTime = 0.45f;
        public string NextScene;            // empty = show the end card

        bool _busy;
        public bool Busy => _busy;

        void Awake()
        {
            Instance = this;
            Application.targetFrameRate = 60;
        }

        IEnumerator Start()
        {
            TinyInput.Enabled = false;
            if (Fade) Fade.alpha = 1f;
            if (EndText) EndText.gameObject.SetActive(false);
            Cam?.SnapTo();
            yield return new WaitForSeconds(0.3f);
            yield return FadeTo(0f, 1.2f);
            TinyInput.Enabled = true;
        }

        public void SetCheckpoint(Transform point) => Respawn = point;

        public void Die()
        {
            if (!_busy) StartCoroutine(DieRoutine());
        }

        IEnumerator DieRoutine()
        {
            _busy = true;
            TinyInput.Enabled = false;
            TinySounds.Died();
            yield return new WaitForSeconds(0.15f);
            yield return FadeTo(1f, FadeTime);

            foreach (var r in FindObjectsByType<Resettable>()) r.ResetState();
            Player.Teleport(Respawn.position);
            Cam?.SnapTo();

            yield return new WaitForSeconds(0.2f);
            yield return FadeTo(0f, FadeTime);
            TinyInput.Enabled = true;
            _busy = false;
        }

        public void Finish()
        {
            if (!_busy) StartCoroutine(FinishRoutine());
        }

        IEnumerator FinishRoutine()
        {
            _busy = true;
            TinySounds.Ended();
            yield return new WaitForSeconds(0.6f);
            TinyInput.Enabled = false;
            yield return FadeTo(1f, 2f);
            if (!string.IsNullOrEmpty(NextScene))
            {
                yield return new WaitForSeconds(0.4f);
                UnityEngine.SceneManagement.SceneManager.LoadScene(NextScene);
                yield break;
            }
            if (EndText) EndText.gameObject.SetActive(true);
        }

        IEnumerator FadeTo(float target, float time)
        {
            if (Fade == null) yield break;
            float start = Fade.alpha;
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                Fade.alpha = Mathf.SmoothStep(start, target, t / time);
                yield return null;
            }
            Fade.alpha = target;
        }
    }
}
