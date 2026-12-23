Shader "SortStreak/SunlightRays"
{
    Properties
    {
        [PerRendererData] _MainTex ("Dummy", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _HaloBackTex ("Halo Back Texture", 2D) = "black" {}
        _HaloMainTex ("Halo Main Texture", 2D) = "black" {}
        _HaloUpperTex ("Halo Upper Texture", 2D) = "black" {}
        _HaloRadialTex ("Halo Radial Texture", 2D) = "black" {}
        _AreaSize ("Area Size", Vector) = (720, 1560, 0, 0)
        _DrawRect ("Draw Rect (x,y,w,h)", Vector) = (0, 0, 720, 1560)
        _Clock ("Clock", Float) = 0.0
        _Envelope ("Envelope", Range(0, 1)) = 1.0
        _RevealDuration ("Reveal Duration", Float) = 0.68
        _FadeStart ("Fade Start", Float) = 2.52
        _FadeEnd ("Fade End", Float) = 3.40
        [Toggle] _LightEnabled ("Light Enabled", Float) = 1.0
        _DropCount ("Water Drop Count", Int) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent+50"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _HaloBackTex;
            sampler2D _HaloMainTex;
            sampler2D _HaloUpperTex;
            sampler2D _HaloRadialTex;
            fixed4 _Color;
            float4 _AreaSize;
            float4 _DrawRect;
            float _Clock;
            float _Envelope;
            float _RevealDuration;
            float _FadeStart;
            float _FadeEnd;
            float _LightEnabled;
            int _DropCount;
            float4 _DropBoxes[32];
            float _DropOpacities[32];

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            float light_arrival(float2 pt)
            {
                float distancePhase = pow(saturate((pt.y + 16.0) / 1024.0), 0.72);
                float rayDir = (pt.x - 154.0) / max(pt.y + 220.0, 220.0);
                float rayWave = 0.5 + 0.32 * sin(rayDir * 9.0 + 0.7) + 0.18 * sin(rayDir * 19.0 + 0.5);
                float onset = 0.035 + distancePhase * 0.36 + rayWave * 0.08;
                float phase = saturate(_Clock / max(_RevealDuration, 0.00001));
                return smoothstep(onset, onset + 0.34 + distancePhase * 0.16, phase);
            }

            float4 composite_over(float4 bg, float4 fg)
            {
                float op = fg.a + bg.a * (1.0 - fg.a);
                float3 col = fg.rgb * fg.a + bg.rgb * bg.a * (1.0 - fg.a);
                return float4(col / max(op, 0.00001), op);
            }

            float4 collected_halo(float2 pt, int layer, float lightWeight)
            {
                float2 anchor = float2(256.0, -96.0);
                float2 imageSize = float2(640.0, 600.0) * 1.12;
                float2 texOrigin = float2(0.5, 0.0);
                float rot = radians(-1.1);
                float rotRate = radians(4.05);
                float opScale = 0.50;

                if (layer == 1)
                {
                    anchor = float2(270.0, -73.0);
                    imageSize = float2(640.0, 900.0);
                    rot = 0.0;
                    rotRate = radians(2.85);
                    opScale = 0.78;
                }
                else if (layer == 2)
                {
                    anchor = float2(284.0, -81.0);
                    imageSize = float2(640.0, 330.0);
                    rot = radians(1.4);
                    rotRate = radians(-4.95);
                    opScale = 0.72;
                }
                else if (layer == 3)
                {
                    anchor = float2(270.0, -73.0);
                    imageSize = float2(969.0, 964.0) * 1.50;
                    texOrigin = float2(0.530764, 0.530660);
                    rot = 0.0;
                    rotRate = radians(-3.65);
                    opScale = 0.55;
                }

                rot += rotRate * _Clock;
                float2 offset = pt * 0.75 - anchor;
                float c = cos(rot);
                float s = sin(rot);
                float2 localPt = float2(c * offset.x - s * offset.y, s * offset.x + c * offset.y);
                float2 haloUv = localPt / imageSize + texOrigin;
                if (haloUv.x < 0.0 || haloUv.x > 1.0 || haloUv.y < 0.0 || haloUv.y > 1.0)
                    return float4(0.0, 0.0, 0.0, 0.0);

                // Flip V for Unity Texture2D sampling
                float2 sampleUv = float2(haloUv.x, 1.0 - haloUv.y);
                float4 halo = float4(0.0, 0.0, 0.0, 0.0);
                if (layer == 0) halo = tex2D(_HaloBackTex, sampleUv);
                else if (layer == 1) halo = tex2D(_HaloMainTex, sampleUv);
                else if (layer == 2) halo = tex2D(_HaloUpperTex, sampleUv);
                else
                {
                    halo = tex2D(_HaloRadialTex, sampleUv);
                    float srcOp = saturate(halo.a);
                    float coreAtten = lerp(0.62, 1.0, smoothstep(30.0, 170.0, length(localPt)));
                    halo.a = pow(srcOp, 1.30) * coreAtten;
                    float edgeFade = smoothstep(0.0, 0.04, haloUv.x)
                        * (1.0 - smoothstep(0.96, 1.0, haloUv.x))
                        * smoothstep(0.0, 0.04, haloUv.y)
                        * (1.0 - smoothstep(0.96, 1.0, haloUv.y));
                    halo.a *= edgeFade;
                }
                halo.rgb *= float3(1.0, 0.941176, 0.8);
                halo.a *= lightWeight * opScale;
                return halo;
            }

            float3 spectral_color(float phase)
            {
                float p = saturate(phase) * 6.0;
                if (p < 1.0) return lerp(float3(0.55, 0.16, 1.0), float3(0.16, 0.37, 1.0), p);
                if (p < 2.0) return lerp(float3(0.16, 0.37, 1.0), float3(0.06, 0.86, 1.0), p - 1.0);
                if (p < 3.0) return lerp(float3(0.06, 0.86, 1.0), float3(0.14, 0.90, 0.32), p - 2.0);
                if (p < 4.0) return lerp(float3(0.14, 0.90, 0.32), float3(1.0, 0.91, 0.08), p - 3.0);
                if (p < 5.0) return lerp(float3(1.0, 0.91, 0.08), float3(1.0, 0.48, 0.09), p - 4.0);
                return lerp(float3(1.0, 0.48, 0.09), float3(1.0, 0.18, 0.26), p - 5.0);
            }

            float4 optical_accents(float2 pt)
            {
                float tail = 1.0 - smoothstep(_FadeStart, _FadeEnd, _Clock);
                if (tail <= 0.0 || _Clock <= 0.0)
                    return float4(0.0, 0.0, 0.0, 0.0);

                float fade = smoothstep(0.48, 1.14, _Clock) * tail;
                float sourceFade = smoothstep(0.0, 0.20, _Clock) * tail;

                float2 rainbowPt = (pt - float2(510.0, 850.0)) / 1.15 + float2(510.0, 850.0);
                float2 rainbowOffset = rainbowPt - float2(190.0 + sin(_Clock * 0.6) * 4.0, 245.0);
                float rainbowDist = length(rainbowOffset);
                float rainbowAngle = atan2(rainbowOffset.y, rainbowOffset.x);
                float rainbowRadius = 710.0 + sin(_Clock * 0.4) * 3.0;
                float rainbowBand = (rainbowDist - rainbowRadius) / 21.0;
                float rainbowAlpha = exp(-0.5 * rainbowBand * rainbowBand)
                    * smoothstep(0.1, 0.34, rainbowAngle)
                    * (1.0 - smoothstep(1.06, 1.29, rainbowAngle)) * fade * 0.22;
                float rainbowPhase = (rainbowDist - rainbowRadius + 31.0) / 62.0;
                float4 result = float4(spectral_color(rainbowPhase), rainbowAlpha);

                float travel = smoothstep(0.7, 4.9, _Clock);
                float2 source = float2(154.0 + travel * 8.0, -16.0 + travel * 4.0);
                float2 opticalCenter = float2(342.0 + travel * 44.0, 640.0 + travel * 62.0);
                float axisPos[4] = { 0.50, 0.80, 1.11, 1.48 };
                float ghostRadii[4] = { 20.0, 35.0, 68.0, 108.0 };
                float ghostStr[4] = { 0.45, 0.38, 0.39, 0.35 };

                [unroll]
                for (int idx = 0; idx < 4; idx++)
                {
                    float2 center = source + (opticalCenter - source) * axisPos[idx];
                    float radius = ghostRadii[idx] * (1.0 + sin(_Clock * 0.75 + (float)idx * 0.7) * 0.045);
                    float2 local = pt - center;
                    float radialPos = length(local) / radius;
                    if (radialPos > 1.4) continue;

                    float localAngle = atan2(local.y, local.x);
                    float rimDir = _Clock * 0.18 + (float)idx * 0.72;
                    float rimVar = 0.75 + 0.25 * cos(localAngle - rimDir);
                    float edgeDist = (radialPos - 0.94) / 0.075;
                    float innerDist = (radialPos - 0.76) / 0.085;
                    float ghostEdge = exp(-0.5 * edgeDist * edgeDist) * rimVar;
                    float ghostFill = (1.0 - smoothstep(0.38, 1.06, radialPos)) * 0.52;
                    float innerRefl = exp(-0.5 * innerDist * innerDist) * 0.12;
                    float pulse = 0.93 + 0.07 * sin(_Clock + (float)idx * 1.4);
                    float op = (ghostFill + ghostEdge + innerRefl) * ghostStr[idx] * fade * pulse;

                    float3 edgeTint = float3(1.0, 0.98, 0.94);
                    float3 fillTint = float3(1.0, 0.99, 0.96);
                    if (idx == 1) { edgeTint = float3(1.0, 0.97, 0.91); fillTint = float3(1.0, 0.99, 0.95); }
                    else if (idx == 2) { edgeTint = float3(1.0, 0.985, 0.96); fillTint = float3(1.0, 0.995, 0.98); }
                    else if (idx == 3) { edgeTint = float3(1.0, 0.97, 0.955); fillTint = float3(1.0, 0.99, 0.97); }

                    float edgeMix = smoothstep(0.78, 0.98, radialPos) * 0.65;
                    float3 dispersion = spectral_color((radialPos - 0.78) / 0.36);
                    float3 edgeCol = edgeTint * 0.92 + dispersion * 0.08;
                    result = composite_over(result, float4(lerp(fillTint, edgeCol, edgeMix), op));
                }

                float srcRadius = distance(pt, source);
                float srcSpread = lerp(0.72, 1.0, smoothstep(0.0, 0.32, _Clock));
                float wideSrc = srcRadius / (94.0 * srcSpread);
                float coreSrc = srcRadius / 23.0;
                float srcAlpha = (exp(-0.5 * wideSrc * wideSrc) * 0.20 + exp(-0.5 * coreSrc * coreSrc) * 0.37) * sourceFade;
                return composite_over(result, float4(1.0, 0.99, 0.95, srcAlpha));
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 guv = float2(i.uv.x, 1.0 - i.uv.y);
                float2 screenPt = _DrawRect.xy + guv * _DrawRect.zw;
                float2 pt = screenPt / max(_AreaSize.x / 720.0, 0.00001);
                float4 result = float4(0.0, 0.0, 0.0, 0.0);

                if (_LightEnabled > 0.5 && _Clock > 0.0 && _Clock < _FadeEnd)
                {
                    float lightWeight = light_arrival(pt) * _Envelope;
                    if (lightWeight > 0.0)
                    {
                        [unroll]
                        for (int layer = 0; layer < 4; layer++)
                            result = composite_over(result, collected_halo(pt, layer, lightWeight));
                    }
                    result = composite_over(result, optical_accents(pt));
                }

                int count = min(_DropCount, 32);
                for (int d = 0; d < count; d++)
                {
                    float4 box = _DropBoxes[d];
                    float2 dropLocal = (screenPt - box.xy) / max(box.zw, float2(0.001, 0.001));
                    if (abs(dropLocal.x) > 1.1 || abs(dropLocal.y) > 1.1) continue;
                    float taper = lerp(0.32, 1.0, smoothstep(-1.0, 0.25, dropLocal.y));
                    float shape = 1.0 - smoothstep(0.84, 1.04, length(float2(dropLocal.x / taper, dropLocal.y)));
                    float hl = 1.0 - smoothstep(0.18, 0.6, length((dropLocal - float2(-0.22, 0.05)) / float2(0.6, 1.0)));
                    float3 waterCol = lerp(float3(0.70, 0.87, 1.0), float3(0.97, 0.99, 1.0), hl * 0.9);
                    result = composite_over(result, float4(waterCol, shape * _DropOpacities[d]));
                }

                return fixed4(result.rgb * i.color.rgb, result.a * i.color.a);
            }
            ENDCG
        }
    }
}
