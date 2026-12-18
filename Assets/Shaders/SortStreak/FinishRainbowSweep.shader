Shader "SortStreak/FinishRainbowSweep"
{
    Properties
    {
        [PerRendererData] _MainTex ("Rainbow Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _SweepProgress ("Sweep Progress", Range(-1, 2)) = -1.0
        _SweepStrength ("Sweep Strength", Range(0, 1)) = 0.32
        _SweepWidth ("Sweep Width", Range(0.01, 0.5)) = 0.14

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
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            float4 _ClipRect;
            float _SweepProgress;
            float _SweepStrength;
            float _SweepWidth;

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
                fixed4 rainbow = tex2D(_MainTex, i.uv);
                float guvY = 1.0 - i.uv.y;
                float band = 0.0;
                if (_SweepProgress >= 0.0 && _SweepProgress <= 1.0)
                {
                    float center = lerp(-0.3, 1.3, _SweepProgress);
                    float dist = abs(i.uv.x + (guvY - 0.5) * 0.24 - center);
                    band = 1.0 - smoothstep(0.0, _SweepWidth, dist);
                }
                fixed4 outCol = fixed4(lerp(rainbow.rgb, fixed3(1, 1, 1), band * _SweepStrength), rainbow.a) * i.color;
                #ifdef UNITY_UI_CLIP_RECT
                outCol.a *= UnityGet2DClipping(i.worldPos.xy, _ClipRect);
                #endif
                return outCol;
            }
            ENDCG
        }
    }
}
