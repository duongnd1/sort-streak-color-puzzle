Shader "SortStreak/LastPotColumnStream"
{
    Properties
    {
        [PerRendererData] _MainTex ("Stream Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _StreamProgress ("Stream Progress", Range(0, 1)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent+20"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha One

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            float _StreamProgress;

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
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Godot UV.y: 0=top, 1=bottom; stream travels bottom (1.1) -> top (-0.1)
                float guvY = 1.0 - i.uv.y;
                float centerY = lerp(1.1, -0.1, _StreamProgress);
                float streamY = (guvY - centerY) / 0.2 + 0.5;
                float inside = step(0.0, streamY) * step(streamY, 1.0);
                float sampleV = 1.0 - saturate(streamY);
                fixed4 tex = tex2D(_MainTex, float2(i.uv.x, sampleV));
                return fixed4(tex.rgb * i.color.rgb, tex.a * i.color.a * inside);
            }
            ENDCG
        }
    }
}
