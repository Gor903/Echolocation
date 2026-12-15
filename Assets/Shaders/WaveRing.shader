// Stage 3 of the visibility-polygon refactor (WaveRendererGpu): draws the
// thin ring band entirely in the fragment shader instead of walking rings
// on the CPU every frame - see the plan's §5 for the exact formula.
Shader "EchoLocation/WaveRing"
{
    Properties
    {
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        Lighting Off
        Fog { Mode Off }
        BlendOp Add
        Blend One One

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 uv0 : TEXCOORD0; // xy = wave source S/S', z = tPress, w = strengthScale
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 world : TEXCOORD0;
                float2 src : TEXCOORD1;
                float tPress : TEXCOORD2;
                float strengthScale : TEXCOORD3;
            };

            float _EchoTime;
            float _WaveSpeed;
            float _RingSpacingWorld;
            float _HalfWidthWorld;
            float _LifeDistance;
            float _FadeStart;
            float4 _RingStrengths; // 1.0, 0.6, 0.35, 0.18
            float4 _RingColor;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = v.vertex.xy;
                o.src = v.uv0.xy;
                o.tPress = v.uv0.z;
                o.strengthScale = v.uv0.w;
                return o;
            }

            // Mirrors WaveMath.DistanceFalloff exactly: full strength until
            // fadeStart of the life distance, then a linear ramp to zero.
            float DistanceFalloff(float travelled, float life, float fadeStart)
            {
                if (travelled <= 0) return 1;
                if (travelled >= life) return 0;
                float t = travelled / life;
                if (t <= fadeStart) return 1;
                return 1 - (t - fadeStart) / (1 - fadeStart);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float d = distance(i.world, i.src);
                float front = _WaveSpeed * (_EchoTime - i.tPress);

                float a = 0;
                float halfWidth = max(_HalfWidthWorld, 1e-5);
                [unroll]
                for (int r = 0; r < 4; r++)
                {
                    float ringFront = front - r * _RingSpacingWorld;
                    float band = saturate(1 - abs(d - ringFront) / halfWidth);
                    a = max(a, _RingStrengths[r] * band);
                }

                a *= DistanceFalloff(front, _LifeDistance, _FadeStart) * i.strengthScale;
                clip(a - 0.003);

                return float4(_RingColor.rgb * a, a);
            }
            ENDCG
        }
    }
}
