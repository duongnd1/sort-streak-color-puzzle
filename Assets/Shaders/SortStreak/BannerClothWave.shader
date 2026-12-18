Shader "SortStreak/BannerClothWave"
{
    Properties
    {
        [PerRendererData] _MainTex ("Banner Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Elapsed ("Elapsed Time", Float) = -1.0
        _ClothOrigin ("Cloth Origin", Vector) = (0, 0, 0, 0)
        _ClothScale ("Cloth Scale", Vector) = (1, 1, 0, 0)
        _HalfWidth ("Half Width", Float) = 505.75
        _UnfoldDuration ("Unfold Duration", Float) = 0.38
        _EdgeDelay ("Edge Delay", Float) = 0.18
        _SettleTime ("Settle Time", Float) = 0.78
        [Toggle] _TitleSurface ("Title Surface", Float) = 0.0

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
        Blend SrcAlpha OneMinusSrcAlpha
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

            float _Elapsed;
            float4 _ClothOrigin;
            float4 _ClothScale;
            float _HalfWidth;
            float _UnfoldDuration;
            float _EdgeDelay;
            float _SettleTime;
            float _TitleSurface;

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

            float unfold_progress(float dist)
            {
                return smoothstep(0.0, max(_UnfoldDuration, 0.0001), _Elapsed - _EdgeDelay * dist);
            }

            float2 cloth_center(float horizontal)
            {
                float dist = abs(horizontal) / max(_HalfWidth, 0.001);
                float spread = 0.0;
                [unroll]
                for (int section = 0; section < 6; section++)
                {
                    float sectionDist = dist * ((float)section + 0.5) / 6.0;
                    spread += lerp(0.055, 1.0, unfold_progress(sectionDist)) / 6.0;
                }
                float progress = unfold_progress(dist);
                float life = 1.0 - smoothstep(0.48, max(_SettleTime, 0.49), _Elapsed);
                float curl = -82.0 * pow(dist, 1.8) * (1.0 - progress);
                float wave = 32.0 * dist * sin(3.14159265 * progress)
                    * sin(dist * 3.14159265 - _Elapsed * 6.2831853);
                wave *= smoothstep(0.0, 0.16, _Elapsed);
                float follow = 10.0 * dist * dist * progress * life
                    * sin(_Elapsed * 5.6548668 - dist * 2.0420352);
                // Invert Y offset for Unity Y-up coordinates
                return float2(horizontal * spread, -(curl + wave + follow));
            }

            v2f vert(appdata v)
            {
                v2f o;
                float4 localPos = v.vertex;
                float4 col = v.color * _Color;

                if (_TitleSurface > 0.5)
                {
                    col.a *= smoothstep(0.26, 0.46, _Elapsed);
                }

                if (_Elapsed >= 0.0 && _Elapsed < _SettleTime)
                {
                    float2 scale = max(abs(_ClothScale.xy), float2(0.0001, 0.0001));
                    float2 pt = (localPos.xy - _ClothOrigin.xy) / scale;
                    float2 center = cloth_center(pt.x);
                    float2 tangent = cloth_center(pt.x + 2.0) - cloth_center(pt.x - 2.0);
                    float angle = clamp(atan2(tangent.y, tangent.x), -0.85, 0.85);
                    float thickness = lerp(0.5, 1.0, unfold_progress(abs(pt.x) / max(_HalfWidth, 0.001)));
                    float2 normal = float2(-sin(angle), cos(angle));
                    localPos.xy = _ClothOrigin.xy + (center + normal * pt.y * thickness) * scale;
                }

                o.worldPos = localPos;
                o.pos = UnityObjectToClipPos(localPos);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = col;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 col = tex2D(_MainTex, i.uv) * i.color;
                #ifdef UNITY_UI_CLIP_RECT
                col.a *= UnityGet2DClipping(i.worldPos.xy, _ClipRect);
                #endif
                return col;
            }
            ENDCG
        }
    }
}
