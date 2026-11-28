Shader "DropGlitch/BassGlitch"
{
    Properties
    {
        _MainTex ("Video", 2D) = "white" {}
        _Bass ("Bass", Range(0, 1)) = 0
        _LowMid ("Low Mid", Range(0, 1)) = 0
        _HighMid ("High Mid", Range(0, 1)) = 0
        _Treble ("Treble", Range(0, 1)) = 0
        _Kick ("Kick Hit", Range(0, 1)) = 0
        _Sensitivity ("Sensitivity", Range(0.2, 4)) = 1.35
        _RgbAmount ("RGB Split", Range(0, 0.12)) = 0.034
        _SliceAmount ("Slice", Range(0, 0.35)) = 0.09
        _NoiseAmount ("Noise", Range(0, 0.5)) = 0.12
        _Smear ("Smear", Range(0, 0.2)) = 0.04
        _MeltAmount ("Melt", Range(0, 0.55)) = 0.32
        _InvertAmount ("Invert", Range(0, 1)) = 0.55
        _WaveAmount ("Treble Wave", Range(0, 0.05)) = 0.014
        _DarkenAmount ("Darken", Range(0, 0.7)) = 0.38
        _ContrastAmount ("Contrast", Range(0, 1.2)) = 0.65
        _FxMelt ("FX Melt", Range(0, 1)) = 1
        _FxRgb ("FX RGB", Range(0, 1)) = 1
        _FxSlice ("FX Slice", Range(0, 1)) = 1
        _FxInvert ("FX Invert", Range(0, 1)) = 1
        _FxGrade ("FX Grade", Range(0, 1)) = 1
        _FxNoise ("FX Noise", Range(0, 1)) = 1
        _FxWave ("FX Wave", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Bass, _LowMid, _HighMid, _Treble, _Kick;
            float _Sensitivity, _RgbAmount, _SliceAmount;
            float _NoiseAmount, _Smear, _MeltAmount;
            float _InvertAmount, _WaveAmount;
            float _DarkenAmount, _ContrastAmount;
            float _FxMelt, _FxRgb, _FxSlice, _FxInvert, _FxGrade, _FxNoise, _FxWave;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float bass = saturate(_Bass * _Sensitivity);
                float lowMid = saturate(_LowMid * _Sensitivity);
                float highMid = saturate(_HighMid * _Sensitivity);
                float treble = saturate(_Treble * _Sensitivity);
                float kick = saturate(max(lowMid * 0.75, _Kick));
                float hard = pow(kick, 1.55) * 0.9;
                float melt = saturate(pow(bass, 0.9)) * _FxMelt;

                float meltAmt = _MeltAmount * _FxMelt;
                float rgbAmt = _RgbAmount * _FxRgb;
                float sliceAmt = _SliceAmount * _FxSlice;
                float invertAmt = _InvertAmount * _FxInvert;
                float waveAmt = _WaveAmount * _FxWave;
                float noiseAmt = _NoiseAmount * _FxNoise;
                float darkAmt = _DarkenAmount * _FxGrade;
                float contrastAmt = _ContrastAmount * _FxGrade;
                float smearAmt = _Smear * max(_FxMelt, _FxSlice);

                float2 uv = i.uv;
                float2 centered = uv - 0.5;
                float radial = length(centered);

                uv.x += sin(uv.y * 55.0 + _Time.y * 12.0) * waveAmt * treble;
                uv.y += sin(uv.x * 40.0 - _Time.y * 9.0) * waveAmt * 0.45 * treble;

                float dripNoise = hash21(float2(floor(i.uv.x * 18.0), 0.37));
                float dripWave = sin(i.uv.x * 22.0 + _Time.y * 2.2 + dripNoise * 6.28) * 0.5 + 0.5;
                float drip = (0.35 + 0.65 * dripNoise) * (0.35 + 0.65 * dripWave);
                float gravity = pow(saturate(uv.y), 1.15);
                float meltPush = drip * gravity * melt * meltAmt;
                uv.y = saturate(uv.y - meltPush);
                uv.x = saturate(uv.x + (dripWave - 0.5) * melt * meltAmt * 0.28 * gravity);
                uv.y -= sin(uv.x * 14.0 + _Time.y * 3.0) * melt * meltAmt * 0.1 * gravity;

                float sliceLine = floor(uv.y * (10.0 + kick * 18.0));
                float sliceRand = hash21(float2(sliceLine, floor(_Time.y * 16.0)));
                float sliceOn = step(0.78 - kick * 0.3, sliceRand) * _FxSlice;
                uv.x += (sliceRand - 0.5) * sliceAmt * kick * sliceOn * 0.75;

                float2 smearDir = float2((hash21(float2(floor(_Time.y * 5.0), 1.7)) - 0.5) * 0.5, melt * 0.4);
                float2 uvSmear = saturate(uv + smearDir * smearAmt * (hard + melt * 0.6));
                uv = saturate(uv);

                float shift = rgbAmt * 0.55 * (kick * 0.5 + hard * 0.45 + treble * 0.35 + melt * 0.2);
                float3 baseCol;
                baseCol.r = tex2D(_MainTex, uv + float2(shift, 0)).r;
                baseCol.g = tex2D(_MainTex, uv).g;
                baseCol.b = tex2D(_MainTex, uv - float2(shift, 0)).b;

                float3 meltTrail = 0;
                meltTrail += tex2D(_MainTex, saturate(uv + float2(0, 0.018 * melt))).rgb;
                meltTrail += tex2D(_MainTex, saturate(uv + float2(0, 0.040 * melt))).rgb;
                meltTrail += tex2D(_MainTex, saturate(uv + float2(0, 0.070 * melt))).rgb;
                meltTrail += tex2D(_MainTex, saturate(uv + float2(0, 0.110 * melt))).rgb;
                meltTrail /= 4.0;

                float3 smearCol = tex2D(_MainTex, uvSmear).rgb;
                float3 col = lerp(baseCol, smearCol, (hard * 0.28 + melt * 0.15) * max(_FxMelt, _FxSlice));
                col = lerp(col, meltTrail, melt * 0.55);

                float scramble = hard * hard * 0.25 * _FxSlice;
                col = lerp(col, col.gbr, scramble * step(0.65, hash21(float2(floor(_Time.y * 11.0), 9.0))));

                float3 invDark = (1.0 - col) * 0.32;
                float blotch = hash21(floor(i.uv * float2(5.0, 4.0)) + floor(_Time.y * 5.0));
                float blotchMask = smoothstep(0.78, 0.95, blotch) * hard * smoothstep(0.1, 0.3, radial);
                col = lerp(col, invDark, blotchMask * invertAmt * 0.45);

                float dripInv = melt * smoothstep(0.35, 0.9, i.uv.y);
                col = lerp(col, invDark, dripInv * invertAmt * 0.2);

                float chPick = step(0.5, hash21(float2(floor(_Time.y * 5.0), 2.7)));
                float chInvAmt = treble * invertAmt * 0.22;
                col.r = lerp(col.r, (1.0 - col.r) * 0.4, chInvAmt * (1.0 - chPick));
                col.b = lerp(col.b, (1.0 - col.b) * 0.4, chInvAmt * chPick);

                float edge = smoothstep(0.25, 0.72, radial);
                float darkDrive = saturate(bass * 0.55 + hard * 0.7 + melt * 0.35);
                float darken = 1.0 - darkDrive * darkAmt * (0.55 + 0.45 * edge);
                col *= darken;

                float contrastDrive = saturate(bass * 0.45 + hard * 0.55 + highMid * 0.35);
                float contrast = 1.0 + contrastDrive * contrastAmt;
                float3 mid = float3(0.18, 0.12, 0.14);
                col = (col - mid) * contrast + mid;
                col = max(col - hard * 0.06 * _FxGrade, 0.0);

                float grain = hash21(uv * float2(1400.0, 900.0) + _Time.yz);
                col = lerp(col, col * (0.78 + grain * 0.28), noiseAmt * (kick * 0.55 + treble * 0.4));
                col *= 1.0 - 0.1 * kick * _FxNoise * (0.5 + 0.5 * sin(uv.y * 1000.0 + _Time.y * 40.0));

                float luma = dot(col, float3(0.299, 0.587, 0.114));
                col = lerp(luma.xxx, col, 1.0 + (highMid * 0.28 + bass * 0.12) * _FxGrade);

                float3 clean = tex2D(_MainTex, i.uv).rgb;
                float fxLive = max(max(max(_FxMelt, _FxRgb), max(_FxSlice, _FxInvert)), max(max(_FxGrade, _FxNoise), _FxWave));
                float mixAmt = saturate(
                    0.12 +
                    kick * 0.36 +
                    hard * 0.20 +
                    melt * 0.52 +
                    highMid * 0.24 +
                    treble * 0.14 +
                    lowMid * 0.12) * fxLive;
                col = lerp(clean, col, mixAmt);

                return fixed4(saturate(col), 1);
            }
            ENDCG
        }
    }
    FallBack Off
}
