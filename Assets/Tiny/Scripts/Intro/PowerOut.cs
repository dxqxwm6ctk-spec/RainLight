using System.Collections;
using UnityEngine;

namespace Tiny
{
    // The farm loses power: each light stutters and dies, one after another
    // (windows, porch lamp...), after the lightning hits the pole.
    public class PowerOut : MonoBehaviour
    {
        public Light[] Lights;
        public Renderer[] Glowing;          // window panes etc. that switch to Dark
        public Material Dark;
        public AudioSource Hum;
        public float Stagger = 0.35f;

        public bool IsOut { get; private set; }

        public void Trigger()
        {
            if (IsOut) return;
            IsOut = true;
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            if (Hum) Hum.Stop();
            int n = Mathf.Max(Lights.Length, Glowing.Length);
            for (int i = 0; i < n; i++)
            {
                var light = i < Lights.Length ? Lights[i] : null;
                var glow = i < Glowing.Length ? Glowing[i] : null;
                StartCoroutine(Die(light, glow));
                yield return new WaitForSeconds(Stagger * Random.Range(0.6f, 1.4f));
            }
        }

        IEnumerator Die(Light light, Renderer glow)
        {
            // A flickering lamp sets its own brightness every frame - stop that, or it never dies.
            var flicker = light ? light.GetComponent<LightFlicker>() : null;
            if (flicker) flicker.enabled = false;
            float full = light ? light.intensity : 0f;
            var lit = glow ? glow.sharedMaterial : null;
            for (int k = 0; k < Random.Range(2, 5); k++)
            {
                Set(light, glow, 0.1f * full, Dark);
                yield return new WaitForSeconds(Random.Range(0.04f, 0.12f));
                Set(light, glow, full, lit);
                yield return new WaitForSeconds(Random.Range(0.03f, 0.09f));
            }
            Set(light, glow, 0f, Dark);
            if (light) light.enabled = false;
        }

        static void Set(Light l, Renderer r, float intensity, Material m)
        {
            if (l) l.intensity = intensity;
            if (r && m) r.sharedMaterial = m;
        }
    }
}
