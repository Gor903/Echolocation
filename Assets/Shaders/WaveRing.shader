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
            float _RingMinAlpha;      // WaveMath.RingLifeAlpha's minAlpha
            float _RingEndWidthScale; // WaveMath.RingWidthScale's endWidthScale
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

            // Mirrors WaveMath.RingLifeAlpha: the same fade, but landing on
            // _RingMinAlpha at the end of life instead of 0 - the ring stays
            // visible for its whole life, then is gone.
            float RingLifeAlpha(float travelled, float life, float fadeStart, float minAlpha)
            {
                if (travelled < 0 || travelled > life) return 0;
                float m = saturate(minAlpha);
                return m + (1 - m) * DistanceFalloff(travelled, life, fadeStart);
            }

            // Mirrors WaveMath.RingWidthScale.
            float RingWidthScale(float travelled, float life, float endWidthScale)
            {
                if (life <= 0) return 1;
                float t = saturate(travelled / life);
                return 1 + (saturate(endWidthScale) - 1) * t;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float d = distance(i.world, i.src);
                float front = _WaveSpeed * (_EchoTime - i.tPress);
                float a = 0;
                float halfWidth = max(_HalfWidthWorld * RingWidthScale(front, _LifeDistance, _RingEndWidthScale), 1e-5);
                // findings.txt: the ring must read as one unbroken line. A
                // band narrower than a pixel is sampled at pixel centres
                // that can sit up to half a pixel off the circle, so its
                // brightness beaded between ~1/3 and full along the ring
                // and looked dashed. Never let the band's footprint drop
                // below one screen pixel (fwidth(d) = world size of a
                // pixel along the ring's normal), and keep the total
                // energy of a thinner line by scaling its strength down
                // instead of letting it break up.
                float pixel = max(fwidth(d), 1e-5);
                float drawHalf = max(halfWidth, pixel);
                float thin = saturate(halfWidth / drawHalf);
                [unroll]
                for (int r = 0; r < 4; r++)
                {
                    float ringFront = front - r * _RingSpacingWorld;
                    if (ringFront < 0) continue;
                    float band = saturate(1 - abs(d - ringFront) / drawHalf);
                    a = max(a, _RingStrengths[r] * band);
                }
                a *= thin * RingLifeAlpha(front, _LifeDistance, _FadeStart, _RingMinAlpha) * i.strengthScale;
                clip(a - 0.003);
                return float4(_RingColor.rgb * a, a);
            }
            ENDCG
        }
    }
}
