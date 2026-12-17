// Stage 2's SurfaceMemoryGpu strip (Assets/Game/SurfaceMemoryGpu.cs): the
// echo's own hard reach cutoff (D5) and hold/fade curve (MemoryCurve), both
// evaluated per fragment instead of per CPU-side sample point. _TrailMode=0
// is the live, 4-slot reveal ring; _TrailMode=1 (SurfaceTrail.mat, same
// shader) renders the persistent, flat-brightness trail from the same mesh
// layout. BlendOp Max keeps overlapping strips from one press reading
// brighter than a single one (see the architect plan's risk table).
Shader "EchoLocation/SurfaceReveal"
{
    Properties
    {
        _TrailMode ("Trail Mode (0 = live, 1 = trail)", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        Lighting Off
        Fog { Mode Off }
        BlendOp Max
        Blend One One

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _TrailMode;

            // Set once per frame by SurfaceMemoryGpu.Update() via
            // Shader.SetGlobalFloat - not material properties, so every
            // slot (live ring + trail) reads the same frame's values.
            float _EchoTime;
            float _WaveSpeed;
            float _LifeDistance;
            float _BounceKeep;
            float _HoldSeconds;
            float _FadeSeconds;
            float _StripeWidthPx;
            float _WorldPerPixel;
            float _GradientDecay;
            float _TrailFloor;
            float _TrailFadeSeconds;
            // No-echo (red) walls: lit only by a press made close to them.
            // Last 4 presses: xy = press point, z = press time.
            float4 _NearPress[4];
            float _NearFull;
            float _NearRadius;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float4 uv0 : TEXCOORD0;
                float4 uv1 : TEXCOORD1;
            };

            struct v2f
            {
                float4 clipPos : SV_POSITION;
                float4 color : TEXCOORD0;
                float2 wallPos : TEXCOORD1;
                float2 src : TEXCOORD2;
                float tPress : TEXCOORD3;
                float refl : TEXCOORD4;
                float crossT : TEXCOORD5;
                float nearFlag : TEXCOORD6;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float2 world = v.vertex.xy + v.uv0.zw * (_StripeWidthPx * _WorldPerPixel * v.uv0.x);
                o.clipPos = UnityObjectToClipPos(float4(world, 0, 1));
                o.wallPos = v.vertex.xy;
                o.src = v.uv1.xy;
                o.tPress = v.uv1.z;
                o.refl = v.uv1.w;
                o.crossT = v.uv0.x;
                o.nearFlag = v.uv0.y;
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float crossFalloff = exp(-_GradientDecay * i.crossT) * step(i.crossT, 0.999);
                // A no-echo wall (uv0.y = 1, SurfaceMemoryGpu.BuildNoEchoMesh)
                // never answers the wave from afar: only a press made close
                // to it (full within _NearFull, none past _NearRadius) lights
                // it, as the wave touches it, then holds and fades. No trail.
                if (i.nearFlag > 0.5)
                {
                    float best = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        float pd = distance(i.wallPos, _NearPress[k].xy);
                        float closeness = 1 - saturate((pd - _NearFull) / max(_NearRadius - _NearFull, 0.001));
                        float nAge = _EchoTime - (_NearPress[k].z + pd / _WaveSpeed);
                        float nm = (nAge <= _HoldSeconds) ? 1 : saturate(1 - (nAge - _HoldSeconds) / _FadeSeconds);
                        best = max(best, closeness * nm * step(0, nAge));
                    }
                    float na = i.color.a * best * crossFalloff;
                    clip(na - 0.002);
                    return fixed4(i.color.rgb * na, na);
                }
                float d = distance(i.wallPos, i.src);
                // Beyond echo reach (SurfaceMemoryGpu.EchoReachRadius) no
                // echo comes back, so the wall gets no bright echo glow -
                // but it still lights at the dim trail level the moment the
                // outgoing wave touches each point (d / speed, one way), so
                // it sweeps in with the wave instead of popping in chunk by
                // chunk later (Gor, 17 Dec). The trail is drawn with each
                // chunk as its own source (d = 0), so it is never "far".
                float far = step(_LifeDistance * _BounceKeep / (1 + _BounceKeep), d) * (1 - _TrailMode);
                float revealTime = i.tPress + lerp(2, 1, far) * d / _WaveSpeed;
                float age = _EchoTime - revealTime;
                clip(age);
                float m = (age <= _HoldSeconds) ? 1 : saturate(1 - (age - _HoldSeconds) / _FadeSeconds);
                float trailAge = age - (_HoldSeconds + _FadeSeconds);
                float trailFade = saturate(1 - trailAge / max(_TrailFadeSeconds, 0.001));
                // A far wall's touch light matches the trail exactly (floor
                // level for hold+fade, then the trail's own fade), so the
                // trail quad that later takes over draws the same value.
                float farAge = _EchoTime - revealTime;
                float farFade = saturate(1 - (farAge - (_HoldSeconds + _FadeSeconds)) / max(_TrailFadeSeconds, 0.001));
                m = lerp(m, _TrailFloor * trailFade, _TrailMode);
                m = lerp(m, _TrailFloor * farFade, far);
                float a = i.color.a * i.refl * m * crossFalloff;
                clip(a - 0.002);
                return fixed4(i.color.rgb * a, a);
            }
            ENDCG
        }
    }
}
