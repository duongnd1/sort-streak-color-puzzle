Shader "SortStreak/FlowerGroupHalo"
{
    Properties
    {
        [PerRendererData] _MainTex ("Baked Halo Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _HaloStrength ("Halo Strength", Range(0, 2)) = 0.0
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
            float4 _MainTex_ST;
            fixed4 _Color;
            float _HaloStrength;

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
                fixed4 baked = tex2D(_MainTex, i.uv);
                float alpha = clamp(baked.a * _HaloStrength, 0.0, 0.74);
                return fixed4(baked.rgb, alpha * i.color.a);
            }
            ENDCG
        }
    }
}
