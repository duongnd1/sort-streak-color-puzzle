Shader "SortStreak/IceShatter"
{
    Properties
    {
        [PerRendererData] _MainTex ("Ice Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _ShardTex ("Shard Texture", 2D) = "white" {}
        _SparkleTex ("Sparkle Texture", 2D) = "white" {}
        _Clock ("Clock", Float) = 0.0
        _BurstTime ("Burst Time", Float) = 0.05
        _FlashStrength ("Pre-burst Flash", Range(0, 1)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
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

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            float _Clock;
            float _BurstTime;
            float _FlashStrength;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                // Optional per-shard custom streams (x: tiltAngle, y: axisAngle, z: flashBoost, w: mode)
                float4 custom : TEXCOORD1;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float flash : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float4 localPos = v.vertex;
                // Pre-burst jitter matching juice_ice_shatter.gdshader part 6
                if (_Clock < _BurstTime && _BurstTime > 0.0001 && v.custom.w < 0.5)
                {
                    float progress = saturate(_Clock / _BurstTime);
                    float pulse = sin(progress * 3.14159265);
                    float2 jitter = float2(sin(progress * 12.56637), sin(progress * 9.42478)) * 0.015 * pulse;
                    localPos.xy += jitter;
                    o.flash = pulse;
                }
                else
                {
                    o.flash = _FlashStrength;
                }
                o.pos = UnityObjectToClipPos(localPos);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv);
                float3 boost = float3(1.0 + i.flash * 0.24, 1.0 + i.flash * 0.28, 1.0 + i.flash * 0.34);
                return fixed4(tex.rgb * i.color.rgb * boost, tex.a * i.color.a);
            }
            ENDCG
        }
    }
}
