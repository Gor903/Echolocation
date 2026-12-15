using System.Collections.Generic;
using UnityEngine;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    // Turns the wave's reduced sample hits into timed reveal + audio events:
    // for each, the return time per EchoTiming, gated on line-of-sight to the
    // player at the moment it would fire. A due-list scanned once a frame,
    // capped per frame rather than a literal heap - simple and, at the scale
    // of a few hundred pending points per wave, cheap enough.
    public class EchoScheduler : MonoBehaviour
    {
        public TuningAsset tuning;
        public RoomBuilder room;
        public WaveSystem waveSystem;
        public SurfaceMemory surfaceMemory;
        public EchoAudio echoAudio;
        public Transform player;

        private struct Pending
        {
            public float RevealAt;
            public int SampleIndex;
            public int Bounces;
            public float Outbound;
            public float InterferenceGain;
            public float Reflectivity;
        }

        // One per wall edge, not one per sample: the audio side collapses an
        // entire wall's worth of reveals down to the single point closest to
        // the player (the perpendicular foot) - physically that point's
        // straight-line round trip is also the shortest/first-arriving path
        // off that wall, so it doubles as "the one echo you'd actually hear
        // first" rather than an arbitrary pick.
        private struct PendingWallEcho
        {
            public float RevealAt;
            public Vector2 Point;
            public Vector2 Normal;
            public float Distance;
            public int MaterialId;
            public float InterferenceGain;
            public float Reflectivity;
        }

        private readonly List<Pending> _pending = new List<Pending>();
        private readonly List<PendingWallEcho> _pendingWallEcho = new List<PendingWallEcho>();
        public int BackfaceCulledCount { get; private set; }
        public int LineCastsIssuedThisFrame { get; private set; }

        public void Awake()
        {
            waveSystem.OnVoiceEmitted += OnVoiceEmitted;
        }

        public void OnDestroy()
        {
            waveSystem.OnVoiceEmitted -= OnVoiceEmitted;
        }

        private void OnVoiceEmitted(Vector2 origin, WaveSystem.SampleHit[] hits)
        {
            float pressTime = ClockDriver.EchoClock.Now;
            float lifeDistance = WaveMath.LifeDistance(tuning.waveSpeed, tuning.lifeSeconds);
            foreach (var hit in hits)
            {
                // findings.txt rule 3: an echo that reflected off another
                // surface first does not register at all. Bounces == 0
                // covers both allowed shapes - a direct touch, and a touch
                // that returns straight to the player (the return leg is
                // the LOS probe in TryReveal, not a cast ray) - and also
                // first-order corner diffraction, whose fan is re-seeded
                // from the voice origin with BaseBounces == 0.
                if (!RevealGate.IsDirectEcho(hit.Bounces)) continue;

                var samplePos = room.Samples.Positions[hit.SampleIndex];
                float straightReturn = Vector2.Distance(samplePos, origin);
                // A direct touch alone isn't enough - the return leg costs
                // the same bounceKeep cut as any other reflection (see
                // docs/ECHO-WAVE-LIFECYCLE.md's echo-return physics): if
                // what's left of the travel budget after that cut can't
                // cover the straight line back, the echo never arrives, so
                // this sample is never even scheduled.
                if (!RevealGate.EchoReachesPlayer(hit.Outbound, straightReturn, lifeDistance, tuning.bounceKeep)) continue;
                float returnTime = EchoTiming.ReturnTime(hit.Outbound, straightReturn, tuning.waveSpeed);
                _pending.Add(new Pending
                {
                    RevealAt = pressTime + returnTime,
                    SampleIndex = hit.SampleIndex,
                    Bounces = hit.Bounces,
                    Outbound = hit.Outbound,
                    InterferenceGain = hit.InterferenceGain,
                    Reflectivity = room.Samples.Reflectivity[hit.SampleIndex],
                });
            }

            // Audio, scheduled separately from the dense per-sample visual
            // reveal above: one candidate per wall or object edge, at that
            // edge's own closest point to the voice origin (a pillar's
            // circle has no edges, so it contributes one candidate at its
            // silhouette point closest to the origin instead) - not one
            // echo per sample along it.
            AddPolygonEchoCandidates(room.RoomPolygon, ccwInteriorIsLeft: true, materialId: 0,
                origin, pressTime, lifeDistance, hits, room.WallEdgeReflectivity);

            var objectSources = room.ObjectEchoSources;
            for (int s = 0; s < objectSources.Count; s++)
            {
                var source = objectSources[s];
                if (source.IsCircle)
                {
                    AddCircleEchoCandidate(source.Center, source.Radius, source.MaterialId,
                        origin, pressTime, lifeDistance, hits);
                }
                else
                {
                    AddPolygonEchoCandidates(source.Polygon, ccwInteriorIsLeft: false, source.MaterialId,
                        origin, pressTime, lifeDistance, hits);
                }
            }
        }

        // edgeReflectivity null (object polygons) falls back to the
        // material table (EchoAudio.ReflectivityOf) - the same table every
        // object edge already used before this field existed. The room
        // polygon's own call always passes room.WallEdgeReflectivity, so a
        // wall edge's audio reflectivity can never disagree with its visual
        // one (RoomBuilder.ReflectivityAt / WaveSystem).
        private void AddPolygonEchoCandidates(Polygon poly, bool ccwInteriorIsLeft, int materialId,
            Vector2 origin, float pressTime, float lifeDistance, WaveSystem.SampleHit[] hits,
            IReadOnlyList<float> edgeReflectivity = null)
        {
            for (int i = 0; i < poly.Count; i++)
            {
                var point = poly.ClosestPointOnEdge(i, origin.ToCore()).ToUnity();
                float distance = Vector2.Distance(origin, point);
                if (!RevealGate.EchoReachesPlayer(distance, distance, lifeDistance, tuning.bounceKeep)) continue;

                var normal = SurfaceSampling.EdgeNormal(poly[i], poly[i + 1], ccwInteriorIsLeft).ToUnity();
                float returnTime = EchoTiming.ReturnTime(distance, distance, tuning.waveSpeed);
                float reflectivity = edgeReflectivity != null ? edgeReflectivity[i] : EchoAudio.ReflectivityOf(materialId);
                _pendingWallEcho.Add(new PendingWallEcho
                {
                    RevealAt = pressTime + returnTime,
                    Point = point,
                    Normal = normal,
                    Distance = distance,
                    MaterialId = materialId,
                    InterferenceGain = NearestInterferenceGain(point, hits),
                    Reflectivity = reflectivity,
                });
            }
        }

        private void AddCircleEchoCandidate(Vector2 center, float radius, int materialId,
            Vector2 origin, float pressTime, float lifeDistance, WaveSystem.SampleHit[] hits)
        {
            var toOrigin = origin - center;
            // Degenerate only if the voice origin sits exactly on the
            // pillar's centre (never true for the player, who can't stand
            // inside its collider) - an arbitrary outward direction still
            // keeps this well-defined rather than producing a NaN point.
            var normal = toOrigin.sqrMagnitude > 1e-6f ? toOrigin.normalized : Vector2.up;
            var point = center + normal * radius;
            float distance = Vector2.Distance(origin, point);
            if (!RevealGate.EchoReachesPlayer(distance, distance, lifeDistance, tuning.bounceKeep)) return;

            float returnTime = EchoTiming.ReturnTime(distance, distance, tuning.waveSpeed);
            _pendingWallEcho.Add(new PendingWallEcho
            {
                RevealAt = pressTime + returnTime,
                Point = point,
                Normal = normal,
                Distance = distance,
                MaterialId = materialId,
                InterferenceGain = NearestInterferenceGain(point, hits),
                Reflectivity = EchoAudio.ReflectivityOf(materialId),
            });
        }

        // The per-edge echo point is a geometric closest-point-on-edge, not
        // necessarily an exact sample index, so its interference gain is
        // looked up from the nearest sample this wave actually touched
        // (the same samples SurfaceMemory reveals) instead of an
        // independently invented value. 1f (no effect) if hits is empty -
        // matches WaveSystem's own "1.0 everywhere a gain wasn't computed"
        // default.
        private float NearestInterferenceGain(Vector2 point, WaveSystem.SampleHit[] hits)
        {
            float bestSqrDist = float.MaxValue;
            float gain = 1f;
            for (int i = 0; i < hits.Length; i++)
            {
                float sqrDist = (room.Samples.Positions[hits[i].SampleIndex] - point).sqrMagnitude;
                if (sqrDist < bestSqrDist)
                {
                    bestSqrDist = sqrDist;
                    gain = hits[i].InterferenceGain;
                }
            }
            return gain;
        }

        public void Update()
        {
            LineCastsIssuedThisFrame = 0;
            float now = ClockDriver.EchoClock.Now;

            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                if (_pending[i].RevealAt > now) continue;
                var entry = _pending[i];
                _pending.RemoveAt(i);
                TryReveal(entry);
                if (LineCastsIssuedThisFrame >= tuning.maxLineCastsPerFrame) break;
            }

            for (int i = _pendingWallEcho.Count - 1; i >= 0; i--)
            {
                if (_pendingWallEcho[i].RevealAt > now) continue;
                var entry = _pendingWallEcho[i];
                _pendingWallEcho.RemoveAt(i);
                TryPlayWallEcho(entry);
                if (LineCastsIssuedThisFrame >= tuning.maxLineCastsPerFrame) break;
            }
        }

        private void TryReveal(Pending entry)
        {
            var samplePos = room.Samples.Positions[entry.SampleIndex];
            var normal = room.Samples.Normals[entry.SampleIndex];
            var playerPos = (Vector2)player.position;

            if (!RevealGate.FacesPlayer(normal.ToCore(), samplePos.ToCore(), playerPos.ToCore()))
            {
                BackfaceCulledCount++;
                return;
            }

            float toPlayer = Vector2.Distance(playerPos, samplePos);
            float probeLength = RevealGate.OcclusionProbeLength(toPlayer);
            if (probeLength > 0f)
            {
                LineCastsIssuedThisFrame++;
                var dir = (samplePos - playerPos) / toPlayer;
                // No collider-identity exemption: every room wall shares one
                // EdgeCollider2D, so exempting "the sample's own collider"
                // silently let wall-occludes-wall echoes through.
                if (Physics2D.Raycast(playerPos, dir, probeLength, Layers.SurfacesMask).collider != null) return;
            }

            // A separate gate from PassesInterference below: a fully (or
            // near-fully) absorbing wall must never reveal at all, no matter
            // how clean the line of sight is.
            if (!RevealGate.PassesReflectivity(entry.Reflectivity)) return;

            // Option (b): reflections may modulate a reveal a direct path
            // already earned (gated above on facing + line of sight), never
            // create one on their own - a destructive interference node can
            // still suppress this reveal entirely below the configured floor.
            if (!RevealGate.PassesInterference(entry.InterferenceGain, tuning.interferenceRevealFloor)) return;

            surfaceMemory.Reveal(entry.SampleIndex, entry.InterferenceGain * entry.Reflectivity);
        }

        // Audio-only counterpart of TryReveal: same facing/occlusion gates,
        // but against the one perpendicular point computed for this wall
        // edge rather than a dense sample - re-checked here (not just at
        // schedule time) since the player may have moved by the time this
        // fires.
        private void TryPlayWallEcho(PendingWallEcho entry)
        {
            var playerPos = (Vector2)player.position;

            if (!RevealGate.FacesPlayer(entry.Normal.ToCore(), entry.Point.ToCore(), playerPos.ToCore()))
            {
                BackfaceCulledCount++;
                return;
            }

            float toPlayer = Vector2.Distance(playerPos, entry.Point);
            float probeLength = RevealGate.OcclusionProbeLength(toPlayer);
            if (probeLength > 0f)
            {
                LineCastsIssuedThisFrame++;
                var dir = (entry.Point - playerPos) / toPlayer;
                if (Physics2D.Raycast(playerPos, dir, probeLength, Layers.SurfacesMask).collider != null) return;
            }

            // bounces: 0 is correct here, not a leftover placeholder - this
            // point is always a direct geometric closest-point, and the
            // dense per-sample path above only ever schedules Bounces == 0
            // entries too (RevealGate.IsDirectEcho gate in OnVoiceEmitted),
            // so "direct echo" is the only case either path ever represents.
            echoAudio.TriggerEcho(entry.Point, bounces: 0, toPlayer, entry.MaterialId, entry.Reflectivity, entry.InterferenceGain);
        }
    }
}
