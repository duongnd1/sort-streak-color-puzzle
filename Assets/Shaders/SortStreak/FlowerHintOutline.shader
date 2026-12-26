Shader "SortStreak/FlowerHintOutline"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _OutlineColor ("Outline Color", Color) = (1, 1, 1, 1)
        _OutlineWidth ("Outline Width (px)", Range(0, 16)) = 6.0
        _GlowColor ("Glow Color", Color) = (1.0, 0.78, 0.05, 0.9)
        _GlowWidth ("Glow Width (px)", Range(0, 32)) = 14.0
        _GlowStrength ("Glow Strength", Range(0, 2)) = 1.0
        _PixelsPerUnit ("Sprite PPU", Float) = 100.0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="False"
            // Outline padding is in sprite-local units. Batched world vertices
            // would make the same fruit change size when its neighbor is lifted.
            "DisableBatching"="True"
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
            #pragma multi_compile_local _ ITEM_RIM
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _MainTex_ST;
            fixed4 _Color;

            fixed4 _OutlineColor;
            float _OutlineWidth;
            fixed4 _GlowColor;
            float _GlowWidth;
            float _GlowStrength;
            float _PixelsPerUnit;

            static const int DIRECTION_COUNT = 24;
            static const float ANTIALIAS_PADDING = 2.0;
            static const float TAU_VAL = 6.28318530718;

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
                float paddingPx = _OutlineWidth + _GlowWidth + ANTIALIAS_PADDING;
                float paddingWorld = paddingPx / max(_PixelsPerUnit, 1.0);
                float4 expanded = v.vertex;
                expanded.xy += (v.uv * 2.0 - 1.0) * paddingWorld;
                o.pos = UnityObjectToClipPos(expanded);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color * _Color;
                return o;
            }

            float in_bounds(float2 uv)
            {
                return step(0.0, uv.x) * step(uv.x, 1.0) * step(0.0, uv.y) * step(uv.y, 1.0);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float padding = _OutlineWidth + _GlowWidth + ANTIALIAS_PADDING;
                float2 texel = _MainTex_TexelSize.xy;
                float2 paddingUv = texel * padding;
                float2 srcUv = i.uv * (float2(1.0, 1.0) + paddingUv * 2.0) - paddingUv;
                float4 texelCol = tex2D(_MainTex, srcUv) * in_bounds(srcUv);
                float3 baseRgb = texelCol.rgb * i.color.rgb;
                float srcAlpha = texelCol.a;

                float outlineMask = srcAlpha;
                #if defined(ITEM_RIM)
                // Eight taps for resting and moving items. Reserve the glow for hints.
                float3 edgeRgb = texelCol.rgb;
                [unroll]
                for (int k = 0; k < 8; k++)
                {
                    float angle = TAU_VAL * k / 8.0;
                    float2 uv = srcUv + float2(cos(angle), sin(angle)) * texel * _OutlineWidth;
                    float4 sampleColor = tex2D(_MainTex, uv) * in_bounds(uv);
                    if (sampleColor.a > outlineMask) edgeRgb = sampleColor.rgb;
                    outlineMask = max(outlineMask, sampleColor.a);
                }
                // Special event sprites use their own edge color instead of the fruit palette.
                float3 rim = lerp(edgeRgb * 0.62, _OutlineColor.rgb, _OutlineColor.a) * i.color.rgb;
                float3 rgb = lerp(rim, baseRgb, srcAlpha / max(outlineMask, 0.00001));
                return fixed4(rgb, outlineMask * i.color.a);
                #else
                float glowInnerMask = 0.0;
                float glowOuterMask = 0.0;
                float outerRadius = _OutlineWidth + _GlowWidth;

                [unroll]
                for (int d = 0; d < DIRECTION_COUNT; d++)
                {
                    float angle = TAU_VAL * (float)d / (float)DIRECTION_COUNT;
                    float2 dir = float2(cos(angle), sin(angle));
                    float2 halfOutlineUv = srcUv + dir * texel * _OutlineWidth * 0.5;
                    float2 outlineUv = srcUv + dir * texel * _OutlineWidth;
                    float2 glowInnerUv = srcUv + dir * texel * (_OutlineWidth + _GlowWidth * 0.5);
                    float2 glowOuterUv = srcUv + dir * texel * outerRadius;

                    outlineMask = max(outlineMask, tex2D(_MainTex, halfOutlineUv).a * in_bounds(halfOutlineUv));
                    outlineMask = max(outlineMask, tex2D(_MainTex, outlineUv).a * in_bounds(outlineUv));
                    glowInnerMask = max(glowInnerMask, tex2D(_MainTex, glowInnerUv).a * in_bounds(glowInnerUv));
                    glowOuterMask = max(glowOuterMask, tex2D(_MainTex, glowOuterUv).a * in_bounds(glowOuterUv));
                }

                float glowMask = max(glowInnerMask, glowOuterMask * 0.35);
                float outlineAlpha = saturate(outlineMask - srcAlpha) * _OutlineColor.a;
                float glowAlpha = saturate(glowMask - max(srcAlpha, outlineMask)) * _GlowColor.a * _GlowStrength;

                float3 glowRgb = _GlowColor.rgb * i.color.rgb;
                float3 outlineRgb = _OutlineColor.rgb * i.color.rgb;

                float3 premul = glowRgb * glowAlpha;
                float resAlpha = glowAlpha;

                premul = outlineRgb * outlineAlpha + premul * (1.0 - outlineAlpha);
                resAlpha = outlineAlpha + resAlpha * (1.0 - outlineAlpha);

                premul = baseRgb * srcAlpha + premul * (1.0 - srcAlpha);
                resAlpha = srcAlpha + resAlpha * (1.0 - srcAlpha);

                float3 resRgb = premul / max(resAlpha, 0.00001);
                return fixed4(resRgb, resAlpha * i.color.a);
                #endif
            }
            ENDCG
        }
    }
}
