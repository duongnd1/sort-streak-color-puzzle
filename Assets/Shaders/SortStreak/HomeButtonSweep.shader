Shader "SortStreak/HomeButtonSweep"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _ButtonSize ("Button Size (px)", Vector) = (792, 216, 0, 0)
        _Progress ("Sweep Progress", Float) = -0.25
        _Strength ("Strength", Range(0, 1.5)) = 0.46
        _Envelope ("Envelope", Range(0, 1)) = 0.0
        _Breath ("Breath", Range(0, 1)) = 0.0
        [Toggle] _GlowMode ("Glow Mode", Float) = 0
        _GlowMargin ("Glow Margin", Vector) = (42, 42, 0, 0)
        _RimProgress ("Rim Progress", Range(0, 1)) = 0.0
        _RimEnvelope ("Rim Envelope", Range(0, 1)) = 0.0
        _BorderInsets ("Border Insets (L,T,R,B)", Vector) = (4, 8, 4, 4)
        _BorderRadius ("Border Radius", Float) = 69.0
        _RimGap ("Rim Gap", Float) = 8.0

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha One
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            float4 _ClipRect;

            float4 _ButtonSize;
            float _Progress;
            float _Strength;
            float _Envelope;
            float _Breath;
            float _GlowMode;
            float4 _GlowMargin;
            float _RimProgress;
            float _RimEnvelope;
            float4 _BorderInsets;
            float _BorderRadius;
            float _RimGap;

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
                float4 worldPos : TEXCOORD1;
            };

            static const float PI_VAL = 3.14159265359;

            float rounded_rect_perimeter(float2 pt, float2 innerHalf, float radius)
            {
                float2 absPt = abs(pt);
                float2 cornerOffset = absPt - innerHalf;
                float cornerLen = radius * PI_VAL * 0.5;
                float quarterLen = innerHalf.x + innerHalf.y + cornerLen;
                float quarterDist;
                if (cornerOffset.x <= 0.0)
                {
                    quarterDist = absPt.x;
                }
                else if (cornerOffset.y <= 0.0)
                {
                    quarterDist = innerHalf.x + cornerLen + innerHalf.y - absPt.y;
                }
                else
                {
                    quarterDist = innerHalf.x + radius * atan2(cornerOffset.x, cornerOffset.y);
                }
                float distOnEdge;
                if (pt.x >= 0.0)
                    distOnEdge = pt.y < 0.0 ? quarterDist : (quarterLen * 2.0 - quarterDist);
                else
                    distOnEdge = pt.y >= 0.0 ? (quarterLen * 2.0 + quarterDist) : (quarterLen * 4.0 - quarterDist);
                return distOnEdge / max(quarterLen * 4.0, 0.001);
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.worldPos = v.vertex;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Convert Unity UV (Y-up) to Godot top-down normalized coordinates
                float2 guv = float2(i.uv.x, 1.0 - i.uv.y);
                float4 col;

                if (_GlowMode > 0.5)
                {
                    float2 fullSize = _ButtonSize.xy + _GlowMargin.xy * 2.0;
                    float2 localPixel = guv * fullSize;
                    float2 borderStart = _BorderInsets.xy;
                    float2 borderEnd = _ButtonSize.xy - _BorderInsets.zw;
                    float2 borderHalf = max((borderEnd - borderStart) * 0.5, float2(0.0, 0.0));
                    float2 pt = localPixel - _GlowMargin.xy - (borderStart + borderEnd) * 0.5;
                    float2 glowHalf = borderHalf + float2(_RimGap, _RimGap);
                    float radius = min(_BorderRadius, min(borderHalf.x, borderHalf.y)) + _RimGap;
                    float2 innerHalf = glowHalf - float2(radius, radius);
                    float2 cornerPt = abs(pt) - innerHalf;
                    float distToEdge = length(max(cornerPt, float2(0.0, 0.0)))
                        + min(max(cornerPt.x, cornerPt.y), 0.0) - radius;

                    float outlineDist = distToEdge / 2.8;
                    float haloDist = max(distToEdge, 0.0) / 16.0;
                    float outline = exp(-outlineDist * outlineDist);
                    float halo = exp(-haloDist * haloDist) * smoothstep(-1.5, 4.0, distToEdge);

                    float edgeProgress = rounded_rect_perimeter(pt, innerHalf, radius);
                    float headDist = (frac(edgeProgress - _RimProgress + 0.5) - 0.5) / 0.065;
                    float followDist = (frac(edgeProgress - _RimProgress) - 0.5) / 0.085;
                    float rim = (exp(-headDist * headDist) + exp(-followDist * followDist) * 0.72) * _RimEnvelope;

                    float lowerDist = (pt.y - _ButtonSize.y * 0.50) / 20.0;
                    float centerDist = pt.x / max(_ButtonSize.x * 0.36, 0.001);
                    float lowerGlow = exp(-lowerDist * lowerDist - centerDist * centerDist)
                        * smoothstep(0.0, 5.0, distToEdge);

                    float baseOpacity = ((outline * 0.43 + halo * 0.16) * (0.12 + _Breath * 0.70)
                        + lowerGlow * _Breath * 0.16) * _Strength;
                    float rimOpacity = (outline * 0.52 + halo * 0.17) * rim * _Strength;
                    float opacity = baseOpacity + rimOpacity;
                    float3 lightColor = lerp(float3(1.0, 0.94, 0.62), float3(1.0, 0.99, 0.94),
                        rimOpacity / max(opacity, 0.001));
                    col = float4(lightColor, opacity);
                }
                else
                {
                    float2 pos = guv;
                    float vertical = pos.y - 0.5;
                    float diagonal = pos.x + vertical * 0.27 + vertical * vertical * 0.08;
                    float distToBand = diagonal - _Progress;
                    float coreDist = distToBand / 0.086;
                    float shoulderDist = distToBand / 0.215;
                    float trailDist = (distToBand + 0.12) / 0.29;
                    float echoDist = (distToBand + 0.20) / 0.052;
                    float core = exp(-coreDist * coreDist);
                    float shoulder = exp(-shoulderDist * shoulderDist);
                    float trail = exp(-trailDist * trailDist);
                    float echo = exp(-echoDist * echoDist);
                    float band = saturate(core * 0.58 + shoulder * 0.24 + trail * 0.16 + echo * 0.14);

                    float topFace = 1.0 - smoothstep(0.75, 0.94, pos.y);
                    float sideFade = smoothstep(0.0, 0.03, pos.x) * (1.0 - smoothstep(0.97, 1.0, pos.x));
                    float glowDist = (pos.y - 0.28) / 0.32;
                    float faceGlow = exp(-glowDist * glowDist) * _Breath * 0.16;
                    float mask = tex2D(_MainTex, i.uv).a;
                    float light = (band * _Envelope + faceGlow) * _Strength;
                    col = float4(1.0, 0.97, 0.88, mask * topFace * sideFade * light);
                }

                col *= i.color;
                #ifdef UNITY_UI_CLIP_RECT
                col.a *= UnityGet2DClipping(i.worldPos.xy, _ClipRect);
                #endif
                return col;
            }
            ENDCG
        }
    }
}
