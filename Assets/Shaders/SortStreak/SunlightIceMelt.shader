Shader "SortStreak/SunlightIceMelt"
{
    Properties
    {
        [PerRendererData] _MainTex ("Ice Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _MeltProgress ("Melt Progress", Range(0, 1)) = 0.0
        [Toggle] _FrostLayer ("Frost Layer", Float) = 0.0
        [Toggle] _OpaqueSurface ("Opaque Surface", Float) = 0.0
        _UvRegion ("UV Region (x,y,w,h)", Vector) = (0, 0, 1, 1)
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
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            float _MeltProgress;
            float _FrostLayer;
            float _OpaqueSurface;
            float4 _UvRegion;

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

            float hash_value(float seed)
            {
                return frac(sin(seed * 127.1 + 311.7) * 43758.5453);
            }

            float edge_noise(float coord)
            {
                float cell = floor(coord);
                float f = frac(coord);
                float blend = f * f * (3.0 - 2.0 * f);
                return lerp(hash_value(cell), hash_value(cell + 1.0), blend);
            }

            float melt_ripple(float hx)
            {
                return (edge_noise(hx * 3.8) - 0.5) * 0.12 + (edge_noise(hx * 8.6 + 3.7) - 0.5) * 0.05;
            }

            float melt_travel(float p)
            {
                float phase = saturate(p);
                return lerp(phase, smoothstep(0.0, 1.0, phase), 0.35);
            }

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
                float4 source = tex2D(_MainTex, i.uv);
                // Convert Unity UV (Y-up) into top-down localUv matching Godot
                float2 regionLocal = saturate((i.uv - _UvRegion.xy) / max(_UvRegion.zw, float2(0.0001, 0.0001)));
                float2 localUv = float2(regionLocal.x, 1.0 - regionLocal.y);

                float progress = melt_travel(_FrostLayer > 0.5 ? (_MeltProgress / 0.30) : _MeltProgress);
                float meltOrder = clamp(0.08 + localUv.y * 0.84 + melt_ripple(localUv.x), 0.016, 0.984);
                float remaining = smoothstep(progress - 0.014, progress + 0.014, meltOrder);
                float wetEdge = (1.0 - smoothstep(0.0, 0.026, abs(meltOrder - progress)))
                    * remaining * smoothstep(0.0, 0.08, progress)
                    * (1.0 - smoothstep(0.85, 1.0, progress));
                float edgeStr = _FrostLayer > 0.5 ? 0.10 : 0.28;
                float3 iceColor = lerp(source.rgb, float3(0.91, 0.98, 1.0), wetEdge * edgeStr);
                float iceAlpha = source.a * remaining;

                if (_FrostLayer < 0.5 && progress > 0.0 && progress < 1.0)
                {
                    float faceDepth = (meltOrder - progress) / 0.84;
                    float faceHeight = 0.10;
                    float facePhase = saturate((faceDepth + faceHeight) / faceHeight);
                    float topFace = smoothstep(-faceHeight - 0.006, -faceHeight + 0.006, faceDepth)
                        * (1.0 - smoothstep(-0.004, 0.006, faceDepth));
                    float rearRim = (1.0 - smoothstep(0.0, 0.012, abs(faceDepth + faceHeight))) * topFace;
                    float frontRim = (1.0 - smoothstep(0.0, 0.012, abs(faceDepth))) * topFace;
                    float lowerLip = smoothstep(-0.003, 0.005, faceDepth)
                        * (1.0 - smoothstep(0.012, 0.025, faceDepth));
                    float surfacePresence = smoothstep(0.0, 0.08, progress)
                        * (1.0 - smoothstep(0.88, 1.0, progress));
                    float silhouette = smoothstep(0.04, 0.45, source.a);

                    float topV = 1.0 - lerp(0.015, 0.10, facePhase);
                    float2 topUv = _UvRegion.xy + float2(localUv.x, topV) * _UvRegion.zw;
                    float3 topCol = lerp(tex2D(_MainTex, topUv).rgb,
                        lerp(float3(0.86, 0.97, 1.0), float3(0.43, 0.79, 0.92), facePhase), 0.55);
                    topCol = lerp(topCol, float3(0.96, 0.995, 1.0), rearRim * 0.85);
                    topCol = lerp(topCol, float3(0.20, 0.62, 0.79), frontRim * 0.65);

                    iceColor = lerp(iceColor, float3(0.21, 0.64, 0.79), lowerLip * surfacePresence * remaining * 0.42);
                    float topAlpha = topFace * silhouette * (_OpaqueSurface > 0.5 ? 1.0 : surfacePresence * 0.88);
                    float combinedAlpha = topAlpha + iceAlpha * (1.0 - topAlpha);
                    iceColor = (topCol * topAlpha + iceColor * iceAlpha * (1.0 - topAlpha)) / max(combinedAlpha, 0.00001);
                    iceAlpha = combinedAlpha;
                }

                if (progress <= 0.0)
                {
                    iceColor = source.rgb;
                    iceAlpha = source.a;
                }
                else if (progress >= 1.0)
                {
                    iceAlpha = 0.0;
                }

                return fixed4(iceColor * i.color.rgb, iceAlpha * i.color.a);
            }
            ENDCG
        }
    }
}
