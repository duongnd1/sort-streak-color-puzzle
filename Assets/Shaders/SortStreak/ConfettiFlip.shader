Shader "SortStreak/ConfettiFlip"
{
    Properties
    {
        _MainTex ("Confetti 3x3 Atlas", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _HFrames ("Horizontal Frames", Float) = 3.0
        _VFrames ("Vertical Frames", Float) = 3.0
        _FlipSpeedMin ("Flip Speed Min (rad/s)", Float) = 1.2
        _FlipSpeedMax ("Flip Speed Max (rad/s)", Float) = 3.2
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent+40"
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
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _Color;
            float _HFrames;
            float _VFrames;
            float _FlipSpeedMin;
            float _FlipSpeedMax;

            static const float TAU_VAL = 6.28318530718;

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                // Unity ParticleSystem Custom Vertex Streams:
                // TEXCOORD0: UV (xy) + UV2 (zw) so TEXCOORD1 starts cleanly on a float4 boundary
                float4 uv : TEXCOORD0;
                // TEXCOORD1: Particle Center (xyz) + StableRandom.x (w)
                float4 centerAndSeed : TEXCOORD1;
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
                float seed = v.centerAndSeed.w;

                // 3x3 atlas cell selection matching confetti_flip.gdshader
                float total = max(_HFrames * _VFrames, 1.0);
                float frame = clamp(floor(seed * total), 0.0, total - 1.0);
                float colIdx = fmod(frame, _HFrames);
                float rowIdx = floor((frame + 0.5) / _HFrames);
                float2 cellUv = v.uv.xy / float2(_HFrames, _VFrames);
                // Top-to-bottom row order in Unity V
                cellUv += float2(colIdx / _HFrames, (_VFrames - 1.0 - rowIdx) / _VFrames);

                // Arbitrary-axis 3D orthographic flip around particle center
                float3 center = v.centerAndSeed.xyz;
                float2 rel = v.vertex.xy - center.xy;

                float phi = frac(seed * 5.31) * TAU_VAL;
                float2 axis = float2(cos(phi), sin(phi));
                float2 perp = float2(-axis.y, axis.x);
                float rx = frac(seed * 7.13);
                float k = cos(_Time.y * lerp(_FlipSpeedMin, _FlipSpeedMax, rx) + seed * TAU_VAL);

                float along = dot(rel, axis);
                float across = dot(rel, perp) * k;
                float4 flippedPos = v.vertex;
                flippedPos.xy = center.xy + axis * along + perp * across;

                o.pos = UnityObjectToClipPos(flippedPos);
                o.uv = cellUv;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                return tex2D(_MainTex, i.uv) * i.color;
            }
            ENDCG
        }
    }
}
