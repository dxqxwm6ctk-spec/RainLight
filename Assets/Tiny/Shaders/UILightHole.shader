// Full-screen night over the title screen with a soft hole of warm light around the firefly.
// _Center / _Radius are in screen pixels (set every frame by TitleScreen). _Reveal lifts the
// darkness while lightning flashes. The falloff matches the design: clear at the centre,
// 35% dark at 30% of the radius, 90% at 62%, nearly black beyond.
Shader "Tiny/UI/LightHole"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Dark ("Night colour", Color) = (0.012, 0.016, 0.03, 0.975)
        _Warm ("Light tint", Color) = (1, 0.73, 0.41, 0.16)
        _Center ("Light centre (px)", Vector) = (960, 540, 0, 0)
        _Radius ("Light radius (px)", Float) = 300
        _Reveal ("Lightning reveal", Range(0, 1)) = 0
        _Blackout ("Blackout", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float4 screen : TEXCOORD0; };

            fixed4 _Dark, _Warm;
            float4 _Center;
            float _Radius, _Reveal, _Blackout;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.screen = ComputeScreenPos(o.pos);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 px = (i.screen.xy / i.screen.w) * _ScreenParams.xy;
                float t = saturate(distance(px, _Center.xy) / max(_Radius, 1.0));
                float a = t < 0.3 ? lerp(0.0, 0.35, t / 0.3)
                        : t < 0.62 ? lerp(0.35, 0.9, (t - 0.3) / 0.32)
                        : lerp(0.9, _Dark.a, (t - 0.62) / 0.38);
                a *= 1.0 - _Reveal;
                // Warm tint inside the pool of light.
                float w = 1.0 - smoothstep(0.0, 0.5, t);
                fixed3 rgb = lerp(_Dark.rgb, _Warm.rgb, w * (1.0 - a));
                a = max(a, _Warm.a * w * (1.0 - _Reveal));
                a = lerp(a, 1.0, _Blackout);
                rgb = lerp(rgb, fixed3(0, 0, 0), _Blackout);
                return fixed4(rgb, a);
            }
            ENDCG
        }
    }
}
