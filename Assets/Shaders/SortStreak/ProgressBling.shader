Shader "SortStreak/ProgressBling"
{
    Properties
    {
        [PerRendererData] _MainTex ("Mask Texture", 2D) = "white" {}
        _ColorTex ("Rotating Color Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Angle ("Rotation Angle (rad)", Float) = 0.0
        _ColorCenter ("Color Center (local px)", Vector) = (0, 0, 0, 0)
        _ColorSize ("Color Texture Size (px)", Float) = 1264.0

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
            sampler2D _ColorTex;
            fixed4 _Color;
            float4 _ClipRect;

            float _Angle;
            float4 _ColorCenter;
            float _ColorSize;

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
                float4 localPos : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.localPos = v.vertex;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = i.localPos.xy - _ColorCenter.xy;
                float c = cos(_Angle);
                float s = sin(_Angle);
                float sz = max(_ColorSize, 1.0);
                float2 colorUv = float2(c * p.x + s * p.y, -s * p.x + c * p.y) / sz + 0.5;
                fixed4 selected = tex2D(_ColorTex, colorUv);
                fixed4 mask = tex2D(_MainTex, i.uv);
                fixed4 outCol = fixed4(selected.rgb, mask.a * selected.a) * i.color;
                #ifdef UNITY_UI_CLIP_RECT
                outCol.a *= UnityGet2DClipping(i.localPos.xy, _ClipRect);
                #endif
                return outCol;
            }
            ENDCG
        }
    }
}
