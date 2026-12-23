Shader "SortStreak/TutorialFocusMask"
{
    Properties
    {
        [PerRendererData] _MainTex ("Dummy", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _PotTex ("Pot Hole Texture", 2D) = "black" {}
        [Toggle] _PotEnabled ("Pot Hole Enabled", Float) = 0
        _PotUvX ("Pot UV Matrix Row X", Vector) = (0, 0, 0, 0)
        _PotUvY ("Pot UV Matrix Row Y", Vector) = (0, 0, 0, 0)
        _PotRegion ("Pot UV Region", Vector) = (0, 0, 1, 1)
        [Toggle] _PotFlipH ("Pot Flip H", Float) = 0
        [Toggle] _PotFlipV ("Pot Flip V", Float) = 0
        _CapsuleRect ("Target Capsule (x,y,w,h)", Vector) = (0, 0, 0, 0)
        _SourceCapsuleRect ("Source Capsule (x,y,w,h)", Vector) = (0, 0, 0, 0)
        _MaskSize ("Mask Size (px)", Vector) = (1080, 1920, 0, 0)
        _DimAlpha ("Dim Alpha", Range(0, 1)) = 0.65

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
            "Queue"="Transparent+80"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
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
            #include "UnityCG.cginc"

            sampler2D _PotTex;
            fixed4 _Color;
            float _PotEnabled;
            float4 _PotUvX;
            float4 _PotUvY;
            float4 _PotRegion;
            float _PotFlipH;
            float _PotFlipV;
            float4 _CapsuleRect;
            float4 _SourceCapsuleRect;
            float4 _MaskSize;
            float _DimAlpha;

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

            float capsule_alpha(float2 pt, float4 rect)
            {
                if (rect.z <= 0.0 || rect.w <= 0.0) return 0.0;
                float radius = min(rect.z, rect.w) * 0.5;
                float2 offset = pt - rect.xy - rect.zw * 0.5;
                offset.y -= clamp(offset.y, -rect.w * 0.5 + radius, rect.w * 0.5 - radius);
                float distToEdge = length(offset) - radius;
                float edgeWidth = max(fwidth(distToEdge), 0.5);
                return 1.0 - smoothstep(-edgeWidth, edgeWidth, distToEdge);
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 guv = float2(i.uv.x, 1.0 - i.uv.y);
                float2 pt = guv * _MaskSize.xy;
                float potHole = 0.0;
                if (_PotEnabled > 0.5)
                {
                    float2 potUv = float2(dot(_PotUvX.xyz, float3(pt, 1.0)), dot(_PotUvY.xyz, float3(pt, 1.0)));
                    float inside = step(0.0, potUv.x) * step(potUv.x, 1.0) * step(0.0, potUv.y) * step(potUv.y, 1.0);
                    if (_PotFlipH > 0.5) potUv.x = 1.0 - potUv.x;
                    if (_PotFlipV > 0.5) potUv.y = 1.0 - potUv.y;
                    float2 sampleUv = _PotRegion.xy + float2(potUv.x, 1.0 - potUv.y) * _PotRegion.zw;
                    potHole = tex2D(_PotTex, sampleUv).a * inside;
                }
                float capsuleHole = capsule_alpha(pt, _CapsuleRect);
                float srcHole = capsule_alpha(pt, _SourceCapsuleRect);
                float finalAlpha = _DimAlpha * (1.0 - max(potHole, max(capsuleHole, srcHole))) * i.color.a;
                return fixed4(0.0, 0.0, 0.0, finalAlpha);
            }
            ENDCG
        }
    }
}
