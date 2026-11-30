using System.Collections.Generic;
using UnityEngine;

namespace Tiny
{
    // A stretch of the level (MinX..MaxX) that counts as "in the light" while its
    // light is on. The spider will not enter a lit zone.
    [RequireComponent(typeof(Light))]
    public class LightZone : MonoBehaviour
    {
        public static readonly List<LightZone> All = new List<LightZone>();

        public float MinX, MaxX;
        public float FullIntensity;                        // set by the builder; 0 = use the light's value
        [Range(0, 1)] public float LitThreshold = 0.35f;   // fraction of full brightness that still counts

        Light _light;

        void Awake()
        {
            _light = GetComponent<Light>();
            if (FullIntensity <= 0f) FullIntensity = Mathf.Max(_light.intensity, 0.01f);
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public bool IsLit => _light != null && _light.enabled && _light.intensity >= FullIntensity * LitThreshold;
        public bool Contains(float x) => x >= MinX && x <= MaxX;

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.85f, 0.4f, 0.25f);
            Gizmos.DrawCube(new Vector3((MinX + MaxX) / 2f, 1.5f, 0f), new Vector3(MaxX - MinX, 3f, 2f));
        }
    }
}
