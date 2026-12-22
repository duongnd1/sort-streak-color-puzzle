Shader "SortStreak/RopeDeformAA"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _SegmentCount ("Segment Count", Int) = 0
        _WeightBlend ("Weight Blend", Range(0, 1)) = 0.0
        _SampleUvBounds ("Sample UV Bounds (minU,minV,maxU,maxV)", Vector) = (0, 0, 1, 1)
        _UnrollProgress ("Unroll Progress", Range(0, 1)) = 1.0
        _SmoothSpanV ("Smooth Single Span V", Range(0, 1)) = 0.0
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

            // Unity array uniforms must be float4[N]: x = height (Godot Y-down or local Y), y = dx offset
            float4 _Controls[17];
            int _SegmentCount;
            float _WeightBlend;
            float4 _FixedControls[4];
            float4 _SampleUvBounds;
            float _UnrollProgress;
            float _SmoothSpanV;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                // uv2.x carries the Godot-convention vertical height along the rope (top -> bottom)
                float2 uv2 : TEXCOORD1;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float normY : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float4 localPos = v.vertex;

                if (_SegmentCount > 0)
                {
                    float height = v.uv2.x;
                    float dx = 0.0;
                    if (height <= _Controls[0].x)
                    {
                        int low = 0;
                        int high = 3;
                        [unroll]
                        for (int step = 0; step < 2; step++)
                        {
                            if (high - low > 1)
                            {
                                int mid = (low + high) / 2;
                                if (_FixedControls[mid].x <= height)
                                    low = mid;
                                else
                                    high = mid;
                            }
                        }
                        float denom = max(_FixedControls[low + 1].x - _FixedControls[low].x, 0.001);
                        float w = saturate((height - _FixedControls[low].x) / denom);
                        dx = lerp(_FixedControls[low].y, _FixedControls[low + 1].y, w);
                    }
                    else
                    {
                        int low = 0;
                        int high = min(_SegmentCount, 16);
                        [unroll]
                        for (int step = 0; step < 4; step++)
                        {
                            if (high - low > 1)
                            {
                                int mid = (low + high) / 2;
                                if (_Controls[mid].x <= height)
                                    low = mid;
                                else
                                    high = mid;
                            }
                        }
                        float denom = max(_Controls[low + 1].x - _Controls[low].x, 0.001);
                        float w = saturate((height - _Controls[low].x) / denom);
                        w = lerp(w, smoothstep(0.0, 1.0, w), _WeightBlend);
                        dx = _Controls[low].y * (1.0 - w) + _Controls[low + 1].y * w;
                    }
                    localPos.x += dx;
                }

                o.pos = UnityObjectToClipPos(localPos);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.normY = v.uv2.y;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                if (i.normY > _UnrollProgress)
                    return fixed4(0, 0, 0, 0);
                const int TAPS = 4;
                float2 du = ddx(i.uv) / (float)TAPS;
                float2 baseUv = i.uv - du * ((float)TAPS - 1.0) * 0.5;
                float4 acc = float4(0.0, 0.0, 0.0, 0.0);
                [unroll]
                for (int s = 0; s < TAPS; s++)
                {
                    float2 rawUv = baseUv + du * (float)s;
                    float vSample = _SmoothSpanV > 0.5 ? saturate(rawUv.y) : frac(rawUv.y);
                    float2 suv = float2(
                        lerp(_SampleUvBounds.x, _SampleUvBounds.z, saturate(rawUv.x)),
                        lerp(_SampleUvBounds.y, _SampleUvBounds.w, vSample));
                    float4 sc = tex2D(_MainTex, suv);
                    acc += float4(sc.rgb * sc.a, sc.a);
                }
                acc /= (float)TAPS;
                float3 rgb = acc.a > 0.00001 ? (acc.rgb / acc.a) : float3(1.0, 1.0, 1.0);
                // Subtle continuous satin sheen for smooth single-span ribbons (zero periodic bands)
                if (_SmoothSpanV > 0.5)
                {
                    float sheen = 1.0 + 0.03 * sin(i.normY * 3.14159265);
                    rgb = saturate(rgb * sheen);
                }
                return fixed4(rgb, acc.a) * i.color;
            }
            ENDCG
        }
    }
}
