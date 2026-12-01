using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Tiny
{
    // Draws one lightning strike: a jagged main channel (midpoint displacement) from the
    // sky to a target, with thinner forks branching off. Each line has a bright core and a
    // soft halo. It flashes 2-3 times (re-strikes) and fades - like the real thing.
    public class LightningBolt : MonoBehaviour
    {
        public Material Core;           // additive, bright
        public Material Halo;           // additive, faint and wide
        public float CoreWidth = 0.18f;
        public float HaloWidth = 1.4f;
        public int Detail = 6;          // subdivisions: 2^Detail segments
        public float Jaggedness = 0.16f;
        public Light ImpactLight;

        readonly List<LineRenderer> _lines = new List<LineRenderer>();

        public static LightningBolt Spawn(Transform parent, Material core, Material halo, Vector3 from, Vector3 to,
                                          float width, Light impactLight = null)
        {
            var go = new GameObject("Bolt");
            go.transform.SetParent(parent, false);
            var b = go.AddComponent<LightningBolt>();
            b.Core = core; b.Halo = halo;
            b.CoreWidth = width; b.HaloWidth = width * 3f;   // bloom does the rest of the glow
            b.ImpactLight = impactLight;
            b.StartCoroutine(b.Run(from, to));
            return b;
        }

        // A bolt frozen at full brightness, for stills made in the editor (no coroutines there).
        public static LightningBolt SpawnStill(Transform parent, Material core, Material halo, Vector3 from, Vector3 to, float width)
        {
            var go = new GameObject("BoltStill");
            go.transform.SetParent(parent, false);
            var b = go.AddComponent<LightningBolt>();
            b.Core = core; b.Halo = halo;
            b.CoreWidth = width; b.HaloWidth = width * 3f;
            b.Build(from, to, 1f);
            b.SetAlpha(1f);
            return b;
        }

        IEnumerator Run(Vector3 from, Vector3 to)
        {
            float full = ImpactLight ? ImpactLight.intensity : 0f;
            int strokes = Random.Range(2, 4);
            for (int s = 0; s < strokes; s++)
            {
                Build(from, to, s == 0 ? 1f : 0.35f);   // re-strikes follow almost the same path
                SetAlpha(1f);
                if (ImpactLight) { ImpactLight.enabled = true; ImpactLight.intensity = full; }
                yield return new WaitForSeconds(Random.Range(0.05f, 0.09f));
                SetAlpha(0.15f);
                if (ImpactLight) ImpactLight.intensity = full * 0.1f;
                yield return new WaitForSeconds(Random.Range(0.04f, 0.1f));
            }
            for (float t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                float a = 1f - t / 0.3f;
                SetAlpha(a);
                if (ImpactLight) ImpactLight.intensity = full * a;
                yield return null;
            }
            if (ImpactLight) { ImpactLight.intensity = full; ImpactLight.enabled = false; }
            Destroy(gameObject);
        }

        // ---------- geometry ----------
        Random.State _seedState;
        bool _seeded;

        void Build(Vector3 from, Vector3 to, float variation)
        {
            if (!_seeded) { _seedState = Random.state; _seeded = true; }
            else
            {
                // Keep the same overall shape, just shimmer it a little.
                var keep = Random.state;
                Random.state = _seedState;
                _seedState = keep;
            }
            foreach (var l in _lines) Destroy(l.gameObject);
            _lines.Clear();

            var main = Channel(from, to, Detail, Jaggedness, variation);
            AddLine(main, CoreWidth, HaloWidth, 1f);

            // Forks: start at random points on the upper 70% of the channel, head down and out.
            int forks = Random.Range(3, 7);
            float length = Vector3.Distance(from, to);
            for (int i = 0; i < forks; i++)
            {
                int at = Random.Range(2, (int)(main.Count * 0.7f));
                Vector3 start = main[at];
                Vector3 dir = (to - from).normalized;
                Vector3 side = Vector3.Cross(dir, Random.onUnitSphere).normalized;
                Vector3 end = start + (dir * Random.Range(0.15f, 0.35f) + side * Random.Range(0.1f, 0.3f)) * length;
                var fork = Channel(start, end, Detail - 2, Jaggedness * 1.2f, variation);
                AddLine(fork, CoreWidth * 0.45f, HaloWidth * 0.4f, 0.7f);

                // Sometimes a fork forks again.
                if (Random.value < 0.4f && fork.Count > 4)
                {
                    Vector3 s2 = fork[fork.Count / 2];
                    Vector3 e2 = s2 + (dir * 0.12f + Vector3.Cross(dir, side) * Random.Range(-0.15f, 0.15f)) * length;
                    AddLine(Channel(s2, e2, Detail - 3, Jaggedness * 1.3f, variation), CoreWidth * 0.25f, HaloWidth * 0.2f, 0.5f);
                }
            }
        }

        static List<Vector3> Channel(Vector3 a, Vector3 b, int detail, float jag, float variation)
        {
            var pts = new List<Vector3> { a, b };
            float offset = Vector3.Distance(a, b) * jag;
            for (int g = 0; g < Mathf.Max(1, detail); g++)
            {
                var next = new List<Vector3>(pts.Count * 2);
                for (int i = 0; i < pts.Count - 1; i++)
                {
                    Vector3 p = pts[i], q = pts[i + 1];
                    Vector3 mid = (p + q) * 0.5f;
                    Vector3 d = (q - p).normalized;
                    Vector3 perp = Vector3.Cross(d, Random.onUnitSphere).normalized;
                    next.Add(p);
                    next.Add(mid + perp * Random.Range(-offset, offset) * Mathf.Lerp(0.6f, 1f, variation));
                }
                next.Add(pts[pts.Count - 1]);
                pts = next;
                offset *= 0.52f;
            }
            return pts;
        }

        void AddLine(List<Vector3> pts, float core, float halo, float strength)
        {
            _lines.Add(Line(pts, Core, core, strength, "Core"));
            if (Halo) _lines.Add(Line(pts, Halo, halo, strength * 0.5f, "Halo"));
        }

        LineRenderer Line(List<Vector3> pts, Material m, float width, float strength, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = pts.Count;
            lr.SetPositions(pts.ToArray());
            lr.sharedMaterial = m;
            lr.widthCurve = new AnimationCurve(new Keyframe(0f, width * 0.6f), new Keyframe(0.5f, width), new Keyframe(1f, width * 0.8f));
            lr.numCapVertices = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            var c = new Color(1f, 1f, 1f, strength);
            lr.startColor = lr.endColor = c;
            return lr;
        }

        void SetAlpha(float a)
        {
            foreach (var l in _lines)
            {
                if (!l) continue;
                var c = l.startColor; c.a = Mathf.Clamp01(a) * (l.name == "Halo" ? 0.5f : 1f);
                l.startColor = l.endColor = c;
            }
        }
    }
}
