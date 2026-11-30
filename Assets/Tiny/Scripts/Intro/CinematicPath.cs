using System;
using UnityEngine;

namespace Tiny
{
    // A camera move made of keys (time, position, look-at point, field of view).
    // Positions and look targets follow smooth Catmull-Rom curves; FOV eases between keys.
    public class CinematicPath : MonoBehaviour
    {
        [Serializable]
        public struct Key
        {
            public float Time;
            public Vector3 Position;
            public Vector3 LookAt;
            public float Fov;
            public bool Cut;      // jump straight to this shot at its time (no fly-in)
            public int Track;     // index into Targets to keep framed (look at); -1 = none
            public float TrackHeight;
        }

        public Key[] Keys = Array.Empty<Key>();
        public Transform[] Targets = Array.Empty<Transform>();   // things a shot can follow
        Vector3[] _lastSeen;
        public float Duration => Keys.Length > 0 ? Keys[Keys.Length - 1].Time : 0f;

        public void Apply(Camera cam, float t)
        {
            if (Keys.Length == 0) return;
            Evaluate(t, out var pos, out var look, out var fov);
            cam.transform.position = pos;
            var dir = look - pos;
            if (dir.sqrMagnitude > 1e-8f) cam.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            cam.fieldOfView = fov;
        }

        public void Evaluate(float t, out Vector3 pos, out Vector3 look, out float fov)
        {
            if (t <= Keys[0].Time) { pos = Keys[0].Position; look = Keys[0].LookAt; fov = Keys[0].Fov; return; }
            int last = Keys.Length - 1;
            if (t >= Keys[last].Time) { pos = Keys[last].Position; look = Keys[last].LookAt; fov = Keys[last].Fov; return; }

            int i = 0;
            while (i < last - 1 && t >= Keys[i + 1].Time) i++;
            Key k0 = Keys[Mathf.Max(i - 1, 0)], k1 = Keys[i], k2 = Keys[i + 1], k3 = Keys[Mathf.Min(i + 2, last)];

            // A cut: hold the current shot until the next one starts.
            if (k2.Cut) { pos = k1.Position; look = k1.LookAt; fov = k1.Fov; return; }
            // Don't let curves bend through a cut on either side.
            if (k1.Cut) k0 = k1;
            if (k3.Cut) k3 = k2;

            float u = Mathf.InverseLerp(k1.Time, k2.Time, t);
            float s = u * u * (3f - 2f * u);   // ease in/out per segment
            pos = CatmullRom(k0.Position, k1.Position, k2.Position, k3.Position, s);
            look = CatmullRom(k0.LookAt, k1.LookAt, k2.LookAt, k3.LookAt, s);
            fov = Mathf.Lerp(k1.Fov, k2.Fov, s);

            // Tracking shot: keep the moving subject framed (last known spot if it has vanished).
            if (k1.Track >= 0 && k1.Track == k2.Track && k1.Track < Targets.Length)
            {
                if (_lastSeen == null || _lastSeen.Length != Targets.Length) _lastSeen = new Vector3[Targets.Length];
                var target = Targets[k1.Track];
                if (target && target.gameObject.activeInHierarchy) _lastSeen[k1.Track] = target.position;
                if (_lastSeen[k1.Track] != Vector3.zero || target)
                    look = _lastSeen[k1.Track] + Vector3.up * Mathf.Lerp(k1.TrackHeight, k2.TrackHeight, s);
            }
        }

        static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }
    }
}
