Shader "SortStreak/FinishRiseSweep"
{
    Properties
    {
        [PerRendererData] _MainTex ("Mask Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _SweepOffset ("Sweep Offset", Float) = 0.0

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
            float _SweepOffset;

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

            float GradientAlpha(float x)
            {
                if (x < 0.2) return lerp(0.0, 0.055, x / 0.2);
                if (x < 0.43) return lerp(0.055, 0.27, (x - 0.2) / 0.23);
                if (x < 0.5) return lerp(0.27, 0.8, (x - 0.43) / 0.07);
                if (x < 0.57) return lerp(0.8, 0.27, (x - 0.5) / 0.07);
                if (x < 0.8) return lerp(0.27, 0.055, (x - 0.57) / 0.23);
                return lerp(0.055, 0.0, (x - 0.8) / 0.2);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Exact 1:1 port of Godot finish_rise_sweep.gdshader (flip V for Godot top-down UV)
                float2 guv = float2(i.uv.x, 1.0 - i.uv.y);
                float2 p = float2(5.926, 4.25) + guv * float2(78.5641, 81.5276);
                float2 relative = p - float2(-177.986328, -284.052338) - float2(_SweepOffset, _SweepOffset);
                float2 local = float2(relative.x + relative.y, -relative.x + relative.y) * 0.707106781;
                float inside = step(0.0, local.x) * step(local.x, 256.0) * step(0.0, local.y) * step(local.y, 150.0);
                float maskAlpha = tex2D(_MainTex, i.uv).a;
                float alpha = maskAlpha * inside * GradientAlpha(saturate(local.x / 256.0));
                fixed4 outCol = fixed4(1.0, 252.0 / 255.0, 235.0 / 255.0, alpha) * i.color;
                #ifdef UNITY_UI_CLIP_RECT
                outCol.a *= UnityGet2DClipping(i.worldPos.xy, _ClipRect);
                #endif
                return outCol;
            }
            ENDCG
        }
    }
}
