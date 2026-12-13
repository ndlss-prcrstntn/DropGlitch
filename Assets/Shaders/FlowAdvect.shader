Shader "DropGlitch/FlowAdvect"
{
    Properties
    {
        _MainTex ("Density", 2D) = "black" {}
        _Force ("Force", Range(0, 2)) = 0.42
        _Turb ("Turbulence", Range(0, 2)) = 0.7
        _Melt ("Melt", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" }
        ZTest Always
        ZWrite Off
        Cull Off
        Blend Off

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Force;
            float _Turb;
            float _Melt;

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float noise2(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1, 0));
                float c = hash21(i + float2(0, 1));
                float d = hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float2 curl(float2 p)
            {
                float e = 0.08;
                float n1 = noise2(p + float2(0.0, e));
                float n2 = noise2(p - float2(0.0, e));
                float n3 = noise2(p + float2(e, 0.0));
                float n4 = noise2(p - float2(e, 0.0));
                return float2(n1 - n2, n4 - n3);
            }

            float seeds(float2 uv, float t)
            {
                float sum = 0.0;
                for (int i = 0; i < 3; i++)
                {
                    float fi = float(i);
                    float2 center = float2(
                        0.5 + sin(t * (0.17 + fi * 0.05) + fi * 2.1) * 0.28,
                        0.5 + cos(t * (0.13 + fi * 0.04) + fi * 1.3) * 0.26);
                    float2 d = uv - center;
                    sum += exp(-dot(d, d) * lerp(18.0, 7.0, saturate(_Force)));
                }
                return sum;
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
                float2 uv = i.uv;
                float t = _Time.y;
                float scale = lerp(2.1, 5.4, saturate(_Turb));
                float2 flow = curl(uv * scale + t * 0.07);
                flow += curl(uv * (scale * 2.1) - t * 0.15 + 4.2) * (0.45 * _Turb);
                flow.y -= _Melt * pow(saturate(1.0 - uv.y), 1.15) * 1.4;
                float2 vel = flow * (0.0035 + 0.011 * _Turb);
                float2 suv = saturate(uv - vel);

                float d = tex2D(_MainTex, suv).r;
                float2 px = _MainTex_TexelSize.xy;
                float bleed = tex2D(_MainTex, saturate(suv + float2(px.x, 0))).r;
                bleed += tex2D(_MainTex, saturate(suv - float2(px.x, 0))).r;
                bleed += tex2D(_MainTex, saturate(suv + float2(0, px.y))).r;
                bleed += tex2D(_MainTex, saturate(suv - float2(0, px.y))).r;
                d = max(d, bleed * 0.2);
                d *= lerp(0.978, 0.945, saturate(_Turb));
                d += seeds(uv, t) * saturate(_Force) * 0.085;
                d = saturate(d);
                return fixed4(d, d, d, 1);
            }
            ENDCG
        }
    }
    FallBack Off
}
