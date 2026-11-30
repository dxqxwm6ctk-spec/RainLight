using UnityEngine;

namespace Tiny
{
    // Raindrops hitting a wet surface: jump the ripple normal map to a new random spot a dozen
    // times a second. Each jump shows a fresh scatter of rings, which reads as constant
    // pattering - sliding the texture smoothly would look like the water was flowing.
    public class RippleShimmer : MonoBehaviour
    {
        public float Rate = 14f;
        Renderer _r;
        MaterialPropertyBlock _mpb;
        Vector4 _st;
        float _next;
        static readonly int BaseMapST = Shader.PropertyToID("_BaseMap_ST");

        void Start()
        {
            _r = GetComponent<Renderer>();
            _mpb = new MaterialPropertyBlock();
            var m = _r.sharedMaterial;
            Vector2 s = m ? m.GetTextureScale("_BaseMap") : Vector2.one;
            _st = new Vector4(s.x, s.y, 0f, 0f);
        }

        void Update()
        {
            if (Time.time < _next || _r == null) return;
            _next = Time.time + 1f / Rate;
            _st.z = Random.value; _st.w = Random.value;
            _r.GetPropertyBlock(_mpb);
            _mpb.SetVector(BaseMapST, _st);
            _r.SetPropertyBlock(_mpb);
        }
    }
}
