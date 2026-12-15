using System.Collections.Generic;

namespace EchoLocation.Core
{
    // Phase B of the wave: no raycasts, just walking each ray's already-cast
    // polyline at the distance one ring of the front has reached this frame,
    // and connecting the result in emission order into drawable runs.
    public static class WaveFront
    {
        public readonly struct RunPoint
        {
            public readonly Vec2 Position;
            public readonly float Alpha;
            // 1 while still expanding; ramps to 0 over the same window Alpha
            // fades over, once travelled runs past lifeDistance. Drives the
            // line thinning out as it disappears, without moving Position -
            // moving the position itself back toward the origin reads as the
            // wave reversing and travelling back inward, not fading away.
            public readonly float Size;

            public RunPoint(Vec2 position, float alpha, float size)
            {
                Position = position;
                Alpha = alpha;
                Size = size;
            }
        }

        public static List<RunPoint[]> BuildRuns(RayPath[] paths, int[] order, float frontDistance,
            int ring, float ringSpacingWorld, float lifeDistance, float maxSegment, int maxBounces = 2,
            float visualLifeDistance = -1f, float fadeStart = 0.6f, float bounceKeep = 0.6f)
        {
            float travelled = frontDistance - ring * ringSpacingWorld;
            // visualLifeDistance <= 0 is the sentinel for "no extension" (same
            // window as the physical lifeDistance - today's exact behaviour).
            float effectiveLife = visualLifeDistance > 0f ? visualLifeDistance : lifeDistance;
            // Anchor the fade-start point to the physical lifeDistance (where
            // the geometry actually freezes), not to effectiveLife. Otherwise
            // a big visual-life extension (slow reveal round trip) pushes the
            // fade-start fraction past the freeze point entirely, leaving the
            // frozen ring stuck at full opacity for the whole extension
            // before any fade begins - reads as "freezes, then pops out"
            // instead of a progressive disappear.
            float effectiveFadeStart = effectiveLife > 0f ? System.Math.Min(1f, fadeStart * lifeDistance / effectiveLife) : fadeStart;
            // Each ring's own physical cap is shifted back by its own ring
            // spacing, so travelled == ringCap at the exact same front for
            // every ring (front == lifeDistance) - the whole stack freezes
            // together, each ring landing a clean ringSpacingWorld behind
            // the one in front of it, instead of every ring collapsing onto
            // ring 0's frozen position (the old bug: this used to clamp to
            // a single shared lifeDistance regardless of ring).
            float ringCap = lifeDistance - ring * ringSpacingWorld;
            float evalDistance = travelled > ringCap ? ringCap : travelled;
            // Line-width shrink factor for the same frozen window: 1 while
            // still expanding, ramping to 0 by effectiveLife. sizeStart =
            // lifeDistance/effectiveLife keeps it continuous at the freeze
            // point (no sudden thinning the instant it stops expanding).
            // Driven by frontDistance (shared by the whole stack), not this
            // ring's own travelled - see the alpha comment below for why.
            // This is the direct-ray (bounces == 0) curve only - a bounced
            // ray gets its own continuation below, anchored at its bounce
            // point instead of restarting from 1 there.
            float sizeStart = effectiveLife > 0f ? System.Math.Min(1f, lifeDistance / effectiveLife) : 1f;

            var runs = new List<RunPoint[]>();
            var current = new List<RunPoint>();

            void Flush()
            {
                if (current.Count > 1)
                {
                    runs.Add(current.ToArray());
                }
                current = new List<RunPoint>();
            }

            RunPoint? prev = null;
            foreach (int idx in order)
            {
                var path = paths[idx];
                bool ok = path.TryEvaluate(evalDistance, out var pos, out var bounces);
                // Driven by frontDistance - the wave's shared age - not each
                // ring's own travelled: the distance-falloff term is the
                // same for every ring at a given instant, only RingStrength
                // tells them apart, so the whole stack dims and vanishes in
                // lockstep instead of trailing rings outliving (or - as the
                // old per-ring check could, once a trailing ring also froze
                // at the shared lifeDistance point - duplicating onto) ring 0.
                //
                // A ray that has already bounced keeps no invisible-tail
                // extension (Phase 7 only applies to direct, zero-bounce
                // rays - see docs/ECHO-WAVE-LIFECYCLE.md phase 1): its own
                // fade window ends exactly at its own truncated budget
                // (path.FadeEndDistance), not the wave-level effectiveLife.
                float pathFadeEnd = bounces == 0 ? effectiveLife : path.FadeEndDistance;
                bool outsideLifeWindow = frontDistance > pathFadeEnd;
                bool drawn = ok && !outsideLifeWindow
                    && WaveMath.IsDrawn(bounces, maxBounces, evalDistance, lifeDistance);

                if (!drawn)
                {
                    // A ray that has genuinely ended (ok=false because
                    // travelled ran past its own TotalDistance) or has
                    // fallen outside its own fade window is a real stop -
                    // flush. One that's merely past the drawn-bounce cap
                    // (ok=true, still inside the window), or a fan ray whose
                    // vertex the front hasn't reached yet (ok=false because
                    // travelled is still before its own prefix distance, not
                    // after its end) is most likely the far side of a
                    // virtual-source handoff at a corner: skip it without
                    // resetting prev, so the next drawable point's own
                    // maxSegment check decides whether to bridge the seam or
                    // break - not an unconditional split.
                    bool notYetStarted = travelled < path.CumulativeDistance[0] - 1e-5f;
                    if ((!ok && !notYetStarted) || outsideLifeWindow)
                    {
                        Flush();
                        prev = null;
                    }
                    continue;
                }

                if (prev.HasValue && Vec2.Distance(prev.Value.Position, pos) > maxSegment)
                {
                    Flush();
                }

                float distanceTerm;
                float sizeScale;
                if (bounces == 0)
                {
                    distanceTerm = WaveMath.DistanceFalloff(frontDistance, effectiveLife, effectiveFadeStart);
                    sizeScale = WaveMath.DistanceFalloff(frontDistance, effectiveLife, sizeStart);
                }
                else
                {
                    // A bounced ray must not restart its fade from full
                    // brightness/width at the bounce point, nor jump to
                    // whatever the direct-ray curve's formula would give it
                    // there (those are two different curves evaluated at the
                    // same point - they don't generally agree). Anchor to
                    // the actual value the direct-ray curve had reached right
                    // at the bounce (segmentStart), then ramp that down to 0
                    // by this path's own truncated end - continuous on both
                    // sides, and still reaches exactly 0 at FadeEndDistance.
                    float segmentStart = path.CumulativeDistance[bounces - path.BaseBounces];
                    float atBounce = WaveMath.DistanceFalloff(segmentStart, effectiveLife, effectiveFadeStart);
                    float span = pathFadeEnd - segmentStart;
                    float remainingFrac = span > 0f ? System.Math.Max(0f, (pathFadeEnd - frontDistance) / span) : 0f;
                    distanceTerm = atBounce * remainingFrac;
                    // Size is always exactly 1 at the bounce (the direct-ray
                    // size curve never starts shrinking before lifeDistance,
                    // and a bounce always happens well inside that budget),
                    // so no atBounce anchor is needed here - just the same
                    // ramp to 0 by FadeEndDistance, so the line visibly
                    // thins out as it fades instead of staying full width
                    // until it vanishes.
                    sizeScale = remainingFrac;
                }

                float alpha = WaveMath.RingStrength(ring) * WaveMath.BounceAttenuation(bounces, bounceKeep)
                    * distanceTerm * path.StrengthMultiplier;
                var rp = new RunPoint(pos, alpha, sizeScale);
                current.Add(rp);
                prev = rp;
            }

            Flush();
            return runs;
        }
    }
}
