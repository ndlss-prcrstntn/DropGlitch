Shader "DropGlitch/PointShell"
{
    Properties
    {
        _Lobe ("Lobe", Range(0, 2)) = 0.4
        _Spin ("Spin", Float) = 0.16
        _Scatter ("Scatter", Range(0, 2)) = 0
        _Grain ("Grain", Range(0, 1)) = 0.15
        _Opacity ("Opacity", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend One One
        ZWrite Off
        ZTest LEqual
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _Lobe;
            float _Spin;
            float _Scatter;
            float _Grain;
            float _Opacity;

            float hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float noise3(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = hash31(i);
                float n100 = hash31(i + float3(1, 0, 0));
                float n010 = hash31(i + float3(0, 1, 0));
                float n110 = hash31(i + float3(1, 1, 0));
                float n001 = hash31(i + float3(0, 0, 1));
                float n101 = hash31(i + float3(1, 0, 1));
                float n011 = hash31(i + float3(0, 1, 1));
                float n111 = hash31(i + float3(1, 1, 1));
                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);
                return lerp(lerp(nx00, nx10, f.y), lerp(nx01, nx11, f.y), f.z);
            }

            float fbm(float3 p)
            {
                float sum = 0.0;
                float amp = 0.5;
                for (int i = 0; i < 4; i++)
                {
                    sum += amp * noise3(p);
                    p = p * 2.03 + 17.1;
                    amp *= 0.5;
                }
                return sum;
            }

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float4 motion : TEXCOORD1;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float rim : TEXCOORD0;
                float face : TEXCOORD1;
                float twinkle : TEXCOORD2;
                float size : PSIZE;
            };

            v2f vert(appdata v)
            {
                float3 p = normalize(v.vertex.xyz);
                float ang = _Time.y * _Spin;
                float s = sin(ang);
                float c = cos(ang);
                p = float3(c * p.x + s * p.z, p.y, -s * p.x + c * p.z);

                float t = _Time.y * 0.13;
                float n = fbm(p * 1.55 + t);
                float n2 = fbm(p * 3.2 - t * 1.6);
                float lobe = (n * 0.72 + n2 * 0.28 - 0.38) * _Lobe * 1.35;
                float shellR = lerp(0.9, 1.08, saturate(v.color.r));
                float3 nrm = normalize(p);
                float fly = smoothstep(0.02, 0.2, _Scatter) * _Scatter * v.motion.z;
                fly *= step(saturate(0.84 - _Scatter * 0.7), v.motion.w);
                float3 pos = nrm * (1.0 + lobe) * shellR + nrm * fly * 1.7;

                float3 viewDir = normalize(ObjSpaceViewDir(float4(pos, 1.0)));
                float facing = saturate(dot(nrm, viewDir));
                float rim = pow(1.0 - facing, 1.7);

                v2f o;
                o.pos = UnityObjectToClipPos(float4(pos, 1.0));
                o.rim = rim;
                o.face = facing;
                o.twinkle = frac(v.motion.w * 17.13 + floor(_Time.y * 8.0) * 0.17);
                o.size = 1.35;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float bright = lerp(0.22, 1.0, saturate(i.rim * 0.85 + 0.15));
                bright *= lerp(0.18, 1.0, smoothstep(0.0, 0.35, i.face));
                float flicker = lerp(0.62, 1.0, i.twinkle);
                bright *= lerp(1.0, flicker, saturate(_Grain));
                bright *= saturate(_Opacity);
                return float4(bright, bright, bright, 1.0);
            }
            ENDCG
        }
    }
    FallBack Off
}
