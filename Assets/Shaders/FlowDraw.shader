Shader "DropGlitch/FlowDraw"
{
    Properties
    {
        _MainTex ("Density", 2D) = "black" {}
        _Gain ("Gain", Range(0, 3)) = 1
        _Opacity ("Opacity", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend One One
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Gain;
            float _Opacity;

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata_img v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float d = tex2D(_MainTex, i.uv).r;
                float haze = smoothstep(0.012, 0.2, d);
                float body = smoothstep(0.16, 0.62, d);
                float core = smoothstep(0.48, 0.92, d);
                float v = haze * 0.28 + body * 0.62 + core;
                float grain = lerp(0.78, 1.0, hash21(i.uv * _ScreenParams.xy + floor(_Time.y * 12.0)));
                v *= lerp(0.92, grain, 0.65);
                v *= _Gain * saturate(_Opacity);
                return fixed4(v, v, v, 1);
            }
            ENDCG
        }
    }
    FallBack Off
}
