Shader "DropGlitch/PointScatter"
{
    Properties
    {
        _MainTex ("Image", 2D) = "white" {}
        _Scatter ("Scatter", Range(0, 2)) = 0
        _Hold ("Hold", Range(0, 1)) = 0
        _Extrude ("Extrude Light", Range(-2, 2)) = 0
        _ExtrudeDark ("Extrude Dark", Range(-2, 2)) = 0
        _ExtrudeScale ("Extrude Scale", Float) = 1
        _ExtrudeSplit ("Extrude Split Light", Range(-2, 2)) = 0
        _ExtrudeSplitDark ("Extrude Split Dark", Range(-2, 2)) = 0
        _Bleed ("Bleed", Vector) = (0, 0, 0, 0)
        _CutWhite ("Cut White", Range(0, 1)) = 0
        _CutBlack ("Cut Black", Range(0, 1)) = 0
        _CutThreshold ("Cut Threshold", Range(0.5, 0.98)) = 0.77
        _CutBlackLevel ("Cut Black Level", Range(0.02, 0.5)) = 0.23
        _Melt ("Melt", Range(0, 1)) = 0
        _MeltHold ("Melt Hold", Range(0, 1)) = 0
        _Free ("Free Flight", Range(0, 1)) = 0
        _FreeTime ("Free Time", Float) = 0
        _FreeRate ("Free Rate", Float) = 1
        _FreeReturn ("Free Return", Range(0, 1)) = 0.4
        _Flight ("Flight", Float) = 0
        _Snap ("Snap", Range(0, 1)) = 0
        _SnapTime ("Snap Time", Float) = 0
        _SnapRate ("Snap Rate", Float) = 1
        _SnapReach ("Snap Reach", Float) = 1
        _SnapDir ("Snap Dir", Vector) = (1, 0, 0, 0)
        _SnapReturn ("Snap Return", Range(0, 1)) = 1
        _SnapEdge ("Snap Edge", Range(0, 1)) = 0
        _SnapHold ("Snap Hold", Range(0, 1)) = 0
        _Opacity ("Opacity", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite On
        ZTest LEqual
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Scatter;
            float _Hold;
            float _Extrude;
            float _ExtrudeDark;
            float _ExtrudeScale;
            float _ExtrudeSplit;
            float _ExtrudeSplitDark;
            float4 _Bleed;
            float _CutWhite;
            float _CutBlack;
            float _CutThreshold;
            float _CutBlackLevel;
            float _Melt;
            float _MeltHold;
            float _MeltPre;
            float _MeltHoldPre;
            float _MeltMid;
            float _MeltHoldMid;
            float _MeltPost;
            float _MeltHoldPost;
            float _SlicePre;
            float _SliceMid;
            float _SlicePost;
            float _PointsFirst;
            float _Free;
            float _FreeTime;
            float _FreeRate;
            float _FreeReturn;
            float _Flight;
            float _FlightHist[32];
            float _Snap;
            float _SnapTime;
            float _SnapRate;
            float _SnapReach;
            float4 _SnapDir;
            float _SnapReturn;
            float _SnapEdge;
            float _SnapHold;
            float _Opacity;
            float4 _SnapTexel;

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

            // 1 while this texel is still part of the picture.
            float Solid(float2 uv)
            {
                if (uv.x <= 0.0 || uv.y <= 0.0 || uv.x >= 1.0 || uv.y >= 1.0)
                    return 0.0;
                float2 s = uv * (1.0 - 2.0 * _Bleed.xy) + _Bleed.xy;
                float4 tex = tex2Dlod(_MainTex, float4(s, 0.0, 0.0));
                if (tex.a < 0.0625)
                    return 0.0;
                float luma = dot(tex.rgb, float3(0.299, 0.587, 0.114));
                if (luma < 0.031)
                    return 0.0;
                if (CutKey(tex.rgb) > 0.5)
                    return 0.0;
                return 1.0;
            }

            // How far the picture continues in the wind, in UV units.
            // The whole windward outline is zero, not only the furthest tip.
            float ContourGap(float2 uv, float2 wind, float pixel, float limit)
            {
                float prev = 0.0;
                float d = pixel;
                [loop]
                for (int i = 0; i < 12; i++)
                {
                    if (d > limit)
                        return limit;
                    if (Solid(uv + wind * d) < 0.5)
                    {
                        float lo = prev;
                        float hi = d;
                        [loop]
                        for (int j = 0; j < 5; j++)
                        {
                            float mid = (lo + hi) * 0.5;
                            if (Solid(uv + wind * mid) < 0.5)
                                hi = mid;
                            else
                                lo = mid;
                        }
                        return lo;
                    }
                    prev = d;
                    d *= 2.0;
                }
                return limit;
            }

            // Same drip as the picture: the bottom falls, the top stays. Local -Y is down.
            float2 MeltShift(float2 uv, float melt, float hold)
            {
                float amt = pow(saturate(melt), 0.9) * 0.32;
                float dripNoise = hash21(float2(floor(uv.x * 18.0), 0.37));
                float dripWave = sin(uv.x * 22.0 + _Time.y * 2.2 + dripNoise * 6.28) * 0.5 + 0.5;
                float drip = (0.35 + 0.65 * dripNoise) * (0.35 + 0.65 * dripWave);
                float gravity = pow(saturate(1.0 - uv.y), 1.2);
                float push = drip * gravity * amt;
                float2 shift;
                shift.x = (dripWave - 0.5) * amt * 0.05 * gravity;
                shift.y = -push;
                float keep = step(hash21(floor(uv * float2(480.0, 270.0))), hold);
                return shift * (1.0 - keep);
            }

            // Fullscreen slices gather a band from the side. The grain moves the other way
            // so it lands where that color is drawn.
            float2 SliceShift(float2 uv, float drive)
            {
                float hit = pow(saturate(drive), 0.75);
                float sliceLine = floor(uv.y * lerp(10.0, 24.0, hit));
                float sliceRand = hash21(float2(sliceLine, floor(_Time.y * 12.0)));
                float sliceOn = step(0.55, sliceRand);
                float slide = (sliceRand - 0.5) * 0.14 * hit * sliceOn * 2.0;
                return float2(-slide, 0.0);
            }

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 motion : TEXCOORD1;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float fade : TEXCOORD1;
                float size : PSIZE;
            };

            v2f vert(appdata v)
            {
                // A light hit used to shove every point by ~15–20% of the frame,
                // so the picture popped larger the moment the layer woke up.
                // Fourth power stays put until the band is actually loud.
                float s = saturate(_Scatter);
                float travel = s * s * s * s;
                float fly = step(_Hold, v.motion.w);
                // Shade comes from the source pixel. Sampling the composited frame
                // here collapsed every point onto one depth.
                float luma = saturate(v.color.r);
                float2 audio = v.motion.xy * (travel * v.motion.z * fly);
                // Straight out. Сила caps the distance. The band sets the pace, and a
                // little pace remains under the gate. Возвр is how long the grain takes to fade.
                float2 away = v.vertex.xy;
                float2 randDir = v.motion.xy;
                float awayLen = length(away);
                float2 outward = awayLen > 0.02 ? away / awayLen : randDir;
                float2 dir = normalize(lerp(outward, randDir, 0.15));
                float flyReach = max(_FreeRate, 0.0);
                float coin = hash21(v.uv * float2(91.7, 53.1));
                float life = lerp(3.2, 0.28, saturate(_FreeReturn));
                float age01 = frac(_FreeTime / max(life, 1e-3) + coin);
                float age = age01 * life;
                float agoStep = clamp(age / 0.12, 0.0, 31.0);
                int ago0 = (int)agoStep;
                int ago1 = min(ago0 + 1, 31);
                float ago = lerp(_FlightHist[ago0], _FlightHist[ago1], frac(agoStep));
                float traveled = max(0.0, _Flight - ago);
                float dist = min(flyReach, traveled);
                float lifeFade = saturate(1.0 - age01);
                float2 loose = dir * dist * step(0.001, flyReach) * fly;
                float2 flight = lerp(audio, loose, step(0.5, _Free));
                // Each grain rides the wind out to its own distance, then comes home.
                float snapOn = step(0.5, _Snap);
                float2 wind = _SnapDir.xy;
                wind /= max(length(wind), 1e-4);
                float reach = lerp(0.2, 1.0, v.motion.w) * _SnapReach;
                // Each grain keeps its own clock, so they do not vanish on the same beat.
                float die = hash21(v.uv * float2(311.7, 127.1));
                float tempo = lerp(0.35, 1.85, hash21(v.uv * float2(19.2, 73.4) + die));
                float cycle = frac(_SnapTime * _SnapRate * 0.65 * tempo + die);
                float phase = cycle;
                // Depth into the picture from the outline the wind blows toward.
                // At the end of Край only that whole contour moves.
                float texelX = max(_SnapTexel.x, 1e-5);
                float texelY = max(_SnapTexel.y, 1e-5);
                float pixel = max(abs(wind.x) * texelX + abs(wind.y) * texelY, 1e-5);
                float cut = saturate(_SnapEdge);
                float band = lerp(1.5, pixel * 2.2, cut);
                float fade = max(1e-4, lerp(0.0, max(pixel * 1.5, band * 0.28), cut));
                float gap = cut < 0.001 ? 0.0 : ContourGap(v.uv, wind, pixel, band);
                float belt = 1.0 - smoothstep(max(0.0, band - fade), band, gap);
                reach *= belt;
                // On: out and back on the same path. Off: straight out, then home in one frame.
                float tripOut = phase;
                float tripBack = sin(phase * 3.14159265);
                float trip = lerp(tripOut, tripBack, step(0.5, _SnapReturn));
                trip *= smoothstep(0.0, 0.04, _SnapRate);
                float2 gust = float2(-wind.y, wind.x);
                float flutter = sin(phase * 9.0 + v.motion.w * 12.0);
                float kept = step(_SnapHold, v.motion.w);
                float2 dust = (wind * (reach * trip) + gust * flutter * 0.045 * trip * belt) * snapOn * kept;
                // Layers above the grains are the pose they launch from.
                // Layers below shove them after that flight.
                float2 pre = MeltShift(v.uv, _MeltPre, _MeltHoldPre) + SliceShift(v.uv, _SlicePre);
                float2 mid = MeltShift(v.uv, _MeltMid, _MeltHoldMid) + SliceShift(v.uv, _SliceMid);
                float2 post = MeltShift(v.uv, _MeltPost, _MeltHoldPost) + SliceShift(v.uv, _SlicePost);
                float2 flat = v.vertex.xy + pre;
                if (_PointsFirst > 0.5)
                    flat += flight + mid + dust;
                else
                    flat += dust + mid + flight;
                flat += post;
                // Convex relief: one shade is flat near the middle and falls back at the rim.
                // Positive amounts come toward the camera, negative amounts sink inward.
                // Split keeps that bulge in the lower half and turns the upper half inside out.
                float radial = saturate(length(v.uv - 0.5) / 0.7071);
                float rim = smoothstep(0.18, 1.0, radial);
                float shade = luma * _Extrude + (1.0 - luma) * _ExtrudeDark;
                float split = luma * _ExtrudeSplit + (1.0 - luma) * _ExtrudeSplitDark;
                float inTop = step(0.5, v.uv.y);
                float halfV = lerp(v.uv.y, v.uv.y - 0.5, inTop) * 2.0;
                float2 halfC = float2(v.uv.x - 0.5, halfV - 0.5);
                float halfRadial = saturate(length(halfC) / 0.7071);
                float halfRim = smoothstep(0.18, 1.0, halfRadial);
                float halfSign = lerp(1.0, -1.0, inTop);
                float relief = shade * (1.0 - rim) + split * halfSign * (1.0 - halfRim);
                float z = -relief * _ExtrudeScale * 0.9;

                v2f o;
                o.pos = UnityObjectToClipPos(float4(flat, z, 1.0));
                o.uv = v.uv;
                o.fade = lerp(1.0, lifeFade, step(0.5, _Free) * fly);
                o.size = 1.0;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv * (1.0 - 2.0 * _Bleed.xy) + _Bleed.xy;
                fixed4 col = tex2D(_MainTex, uv);
                col.a *= i.fade * saturate(_Opacity);
                clip(col.a - 0.04);
                clip(0.5 - CutKey(col.rgb));
                return col;
            }
            ENDCG
        }
    }
    FallBack Off
}
