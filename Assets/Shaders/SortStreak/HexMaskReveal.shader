Shader "SortStreak/HexMaskReveal"
{
    Properties
    {
        [PerRendererData] _MainTex ("Picture Texture", 2D) = "white" {}
        _MaskTex ("Hex Mask Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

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
            "CanUseSpriteAtlas"="False"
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
            float4 _MainTex_TexelSize;
            sampler2D _MaskTex;
            float4 _MaskTex_TexelSize;
            fixed4 _Color;
            float4 _ClipRect;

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
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float rectAr = _MaskTex_TexelSize.z / max(_MaskTex_TexelSize.w, 1.0);
                float texAr = _MainTex_TexelSize.z / max(_MainTex_TexelSize.w, 1.0);
                float2 scale = (texAr > rectAr) ? float2(rectAr / texAr, 1.0) : float2(1.0, texAr / rectAr);
                float2 sampleUv = (i.uv - float2(0.5, 0.5)) * scale + float2(0.5, 0.5);

                fixed4 c = tex2D(_MainTex, sampleUv);
                fixed maskA = tex2D(_MaskTex, i.uv).a;
                fixed4 outCol = fixed4(c.rgb * i.color.rgb, c.a * i.color.a * maskA);

                #ifdef UNITY_UI_CLIP_RECT
                outCol.a *= UnityGet2DClipping(i.worldPos.xy, _ClipRect);
                #endif
                return outCol;
            }
            ENDCG
        }
    }
}
