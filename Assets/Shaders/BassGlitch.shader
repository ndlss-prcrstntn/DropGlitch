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
        _RgbHue0 ("RGB Hue 0", Range(0, 1)) = 0
        _RgbHue1 ("RGB Hue 1", Range(0, 1)) = 0.66
        _RgbSolid ("RGB Solid", Range(0, 1)) = 0
        _RgbMono ("RGB Mono", Range(0, 1)) = 0
        _RgbLevel ("RGB Level", Range(0, 1)) = 0.5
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
        _CutWhite ("Cut White", Range(0, 1)) = 0
        _CutBlack ("Cut Black", Range(0, 1)) = 0
        _CutThreshold ("Cut Threshold", Range(0.5, 0.98)) = 0.77
        _CutBlackLevel ("Cut Black Level", Range(0.02, 0.5)) = 0.23
        _Hold ("Hold", Range(0, 1)) = 0
        _Paper ("Paper", Color) = (0, 0, 0, 1)
        _Bleed ("Bleed", Vector) = (0, 0, 0, 0)
        _ImageInset ("Image Inset", Range(0, 0.45)) = 0
        _MarginOnly ("Margin Only", Range(0, 1)) = 0
        _CanvasBleed ("Canvas Bleed", Range(0, 0.45)) = 0.22
        _Opacity ("Opacity", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" }
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Bass, _LowMid, _HighMid, _Treble, _Kick;
            float _Sensitivity, _RgbAmount, _SliceAmount;
            float _RgbHue0, _RgbHue1, _RgbSolid, _RgbMono, _RgbLevel;
            float _NoiseAmount, _Smear, _MeltAmount;
            float _InvertAmount, _WaveAmount;
            float _DarkenAmount, _ContrastAmount;
            float _FxMelt, _FxRgb, _FxSlice, _FxInvert, _FxGrade, _FxNoise, _FxWave;
            float _CutWhite;
            float _CutBlack;
            float _CutThreshold;
            float _CutBlackLevel;
            float _Hold;
            float4 _Paper;
            float4 _Bleed;
            float _ImageInset;
            float _MarginOnly;
            float _CanvasBleed;
            float _Opacity;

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

            float3 Perceptual(float3 c)
            {
                c = max(c, 0.0);
            #if defined(UNITY_COLORSPACE_GAMMA)
                return c;
            #else
                return max(1.055 * pow(c, 0.416666667) - 0.055, 0.0);
            #endif
            }

            float3 FromPerceptual(float3 c)
            {
                c = saturate(c);
            #if defined(UNITY_COLORSPACE_GAMMA)
                return c;
            #else
                float3 lo = c / 12.92;
                float3 hi = pow(max((c + 0.055) / 1.055, 0.0), 2.4);
                return lerp(lo, hi, step(0.04045, c));
            #endif
            }

            float Inside(float2 u)
            {
                float2 a = step(float2(0.0, 0.0), u) * step(u, float2(1.0, 1.0));
                return a.x * a.y;
            }

            // Clamp repeats the border and makes melt look cut off.
            // With bleed, samples outside the picture are empty so the drip can leave the rect.
            float3 SampleImage(float2 u, float bleeding)
            {
                float3 c = tex2D(_MainTex, saturate(u)).rgb;
                return c * lerp(1.0, Inside(u), bleeding);
            }

            float2 ClampUv(float2 u, float bleeding)
            {
                return lerp(saturate(u), u, bleeding);
            }

            // Neutral paper only. Threshold is how close to the extreme the pixel must be:
            // white at or above it, black at or below its complement. Saturated color stays.
            float CutKey(float3 c)
            {
                c = Perceptual(c);
                float mn = min(c.r, min(c.g, c.b));
                float mx = max(c.r, max(c.g, c.b));
                float luma = dot(c, float3(0.299, 0.587, 0.114));
                float neutral = step(mx - mn, 0.16);
                float white = step(_CutThreshold, luma) * _CutWhite;
                float black = step(luma, _CutBlackLevel) * _CutBlack;
                return neutral * max(white, black);
            }

            float2 PictureUv(float2 canvasUv)
            {
                float2 span = max(1.0 - 2.0 * _CanvasBleed, 0.01);
                return (canvasUv - _CanvasBleed) / span;
            }

            float3 HueRgb(float h)
            {
                float r = abs(h * 6.0 - 3.0) - 1.0;
                float g = 2.0 - abs(h * 6.0 - 2.0);
                float b = 2.0 - abs(h * 6.0 - 4.0);
                return saturate(float3(r, g, b));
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
                float drive = saturate(_Kick);
                float bleeding = step(0.001, max(_Bleed.x, _Bleed.y));
                float fxAny = max(max(max(_FxMelt, _FxRgb), max(_FxSlice, _FxInvert)), max(max(_FxGrade, _FxNoise), _FxWave));
                // Canvas already contains the drips. Copy it, including the clear margin.
                if (bleeding < 0.5 && fxAny < 0.5)
                {
                    // The composite already keyed the picture. Cutting again
                    // deletes highlight whites the блики layer just made.
                    float4 src = tex2D(_MainTex, i.uv);
                    float2 inPic = step(_ImageInset, i.uv) * step(i.uv, 1.0 - _ImageInset);
                    src.a *= lerp(1.0, 1.0 - inPic.x * inPic.y, _MarginOnly);
                    src.a *= saturate(_Opacity);
                    return src;
                }
                float2 span = max(1.0 - 2.0 * _Bleed.xy, 0.01);
                float2 uv = lerp(i.uv, (i.uv - _Bleed.xy) / span, bleeding);
                float2 home = uv;
                float hit = pow(drive, 0.75);

                if (_FxMelt > 0.5)
                {
                    // Bottom falls, top stays. A bias at the top walks the whole picture off the frame.
                    float amt = pow(drive, 0.9) * _MeltAmount;
                    float dripNoise = hash21(float2(floor(home.x * 18.0), 0.37));
                    float dripWave = sin(home.x * 22.0 + _Time.y * 2.2 + dripNoise * 6.28) * 0.5 + 0.5;
                    float drip = (0.35 + 0.65 * dripNoise) * (0.35 + 0.65 * dripWave);
                    float gravity = pow(saturate(1.0 - home.y), 1.2);
                    float push = drip * gravity * amt;
                    uv.y -= push;
                    uv.x += (dripWave - 0.5) * amt * 0.05 * gravity;
                }
                else if (_FxSlice > 0.5)
                {
                    float sliceLine = floor(home.y * lerp(10.0, 24.0, hit));
                    float sliceRand = hash21(float2(sliceLine, floor(_Time.y * 12.0)));
                    float sliceOn = step(0.55, sliceRand);
                    uv.x += (sliceRand - 0.5) * _SliceAmount * hit * sliceOn * 2.0;
                }

                float3 clean = SampleImage(home, bleeding);
                float3 col = clean;
                if (_FxMelt > 0.5)
                    col = SampleImage(uv, bleeding);
                else if (_FxRgb > 0.5)
                {
                    if (_RgbMono > 0.5)
                    {
                        // 0 is solid white, 1 is solid black. The cut sits a hair
                        // outside both ends so neither leaves a leftover pixel.
                        // Any open interval is the whole frame. A partial mix never gets there.
                        float luma = dot(Perceptual(clean), float3(0.299, 0.587, 0.114));
                        float cut = lerp(-0.001, 1.001, saturate(_RgbLevel));
                        float on = step(cut, luma);
                        float3 bw = FromPerceptual(float3(on, on, on));
                        col = lerp(clean, bw, step(0.001, hit));
                    }
                    else
                    {
                        float shift = _RgbAmount * hit;
                        float3 plus = SampleImage(home + float2(shift, 0.0), bleeding);
                        float3 minus = SampleImage(home - float2(shift, 0.0), bleeding);
                        float3 w = float3(0.299, 0.587, 0.114);
                        float lp = dot(Perceptual(plus), w);
                        float lm = dot(Perceptual(minus), w);
                        float lc = dot(Perceptual(clean), w);
                        float gx = saturate(PictureUv(i.uv).x);
                        float hp = _RgbSolid > 0.5 ? _RgbHue0 : lerp(_RgbHue0, _RgbHue1, gx);
                        float hm = _RgbSolid > 0.5 ? _RgbHue0 : lerp(_RgbHue1, _RgbHue0, gx);
                        col = clean
                            + (lp - lc) * FromPerceptual(HueRgb(hp)) * 2.2
                            + (lm - lc) * FromPerceptual(HueRgb(hm)) * 2.2;
                    }
                }
                else if (_FxSlice > 0.5)
                {
                    col = SampleImage(uv, bleeding);
                }
                else if (_FxInvert > 0.5)
                {
                    // Whole picture, the moment the interval is open. A partial mix just goes grey.
                    col = FromPerceptual(1.0 - Perceptual(clean));
                }
                else if (_FxGrade > 0.5)
                {
                    float3 p = Perceptual(clean);
                    float contrast = 1.0 + _ContrastAmount * hit;
                    col = FromPerceptual(saturate((p - 0.5) * contrast + 0.5));
                }
                else if (_FxNoise > 0.5)
                {
                    float grain = hash21(home * float2(1700.0, 1100.0) + _Time.yz);
                    float3 p = Perceptual(clean) + (grain - 0.5) * (0.15 + 0.7 * hit);
                    col = FromPerceptual(saturate(p));
                }
                else if (_FxWave > 0.5)
                {
                    // The cut has already removed paper. What is left still has light and dark:
                    // light surfaces catch the lamp, shadows only sink a little. No sparks.
                    float3 p = Perceptual(clean);
                    float luma = dot(p, float3(0.299, 0.587, 0.114));
                    float sky = lerp(0.7, 1.0, saturate(PictureUv(i.uv).y));
                    float lit = smoothstep(0.18, 0.72, luma) * hit * sky;
                    float dim = smoothstep(0.4, 0.0, luma) * hit;
                    p = lerp(p, float3(1.0, 1.0, 1.0), saturate(lit) * 0.92);
                    p *= lerp(1.0, 0.78, dim);
                    col = FromPerceptual(p);
                }

                if (_FxInvert < 0.5)
                {
                    float keep = step(hash21(floor(home * _MainTex_TexelSize.zw)), _Hold);
                    col = lerp(col, clean, keep);
                }
                col = saturate(col);
                float cover = lerp(1.0, max(Inside(home), Inside(uv)), bleeding);
                // Dissolve the last sliver so a drip that reaches the canvas edge doesn't end in a ruler line.
                float rim = min(min(i.uv.x, i.uv.y), min(1.0 - i.uv.x, 1.0 - i.uv.y));
                cover *= lerp(1.0, smoothstep(0.0, 0.04, rim), bleeding);

                // The threshold keys the source once, before an effect repaints it.
                // Later passes keep those holes and do not cut highlight whites again.
                // A moved pixel is keyed by the color that arrived, so paper does not drip.
                float key = 0.0;
                if (bleeding > 0.5)
                {
                    float3 src = _FxMelt > 0.5 || _FxSlice > 0.5 ? col : clean;
                    key = CutKey(src);
                }
                float incomingA = tex2D(_MainTex, saturate(home)).a;
                float srcA = lerp(incomingA, 1.0, bleeding);
                col = lerp(col, _Paper.rgb, key);
                return float4(col, cover * (1.0 - key) * srcA * saturate(_Opacity));
            }
            ENDCG
        }
    }
    FallBack Off
}
