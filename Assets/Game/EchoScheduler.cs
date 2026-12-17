using System.Collections.Generic;
using UnityEngine;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    // Turns a voice press into timed reveal + audio events, gated purely on
    // visibility polygons (Core.Visibility) - no Physics2D.Raycast anywhere.
    // At press time SurfaceMemoryGpu.Press() lights every visible interval
    // and reports which mesh chunk it wrote where; each chunk and one audio
    // candidate per visible interval are then queued for their own return
    // time. When one comes due, the player's current visibility polygon
    // decides whether the echo actually got back to them: if not, the chunk
    // is suppressed (live mesh and ledger) and no click plays.
    //
    // A bounced path can never enter either queue: both are built from the
    // press origin's own direct visibility, so findings.txt rule 3 ("a wave
    // that touched one surface and then another must not reveal") holds by
    // construction rather than by a filter.
    //
    // Stage 6 deleted the legacy path this used to keep side by side
    // (useVisibilityGating = false): per-sample reveals from the ray fan's
    // SampleHits, a facing test and a Physics2D.Raycast occlusion probe per
    // reveal, and the CPU SurfaceMemory it drove.
    public class EchoScheduler : MonoBehaviour
    {
        public TuningAsset tuning;
        public RoomBuilder room;
        public WaveSystem waveSystem;
        // Driven directly (Press + SuppressChunk) rather than through its own
        // subscription to the wave event, so this class can read back
        // exactly which mesh vertices each reveal chunk owns.
        public SurfaceMemoryGpu surfaceMemoryGpu;
        public EchoAudio echoAudio;
        public Transform player;

        // A chunk's own mesh address lets Update() suppress precisely the
        // vertices it owns (SurfaceMemoryGpu.SuppressChunk) without touching
        // anything else that press wrote.
        private struct RevealChunk
        {
            public float RevealAt;
            public int SegmentId;
            public float T0, T1;
            public int MeshSlot, VertexStart, VertexCount;
            public SurfaceMemoryGpu.ChunkAddress Address;
        }

        private struct AudioEvent
        {
            public float RevealAt;
            public Vector2 Point;
            public float Distance;
            public int MaterialId;
            public float Reflectivity;
            public int SegmentId;
            public float T; // Point's own parameter along that segment
        }

        private readonly List<RevealChunk> _revealChunks = new List<RevealChunk>();
        private readonly List<AudioEvent> _audioEvents = new List<AudioEvent>();
        private readonly List<VisibleInterval> _scratchIntervals = new List<VisibleInterval>();
        private readonly List<VisibleInterval> _scratchPlayerIntervals = new List<VisibleInterval>();

        // The player's own visibility polygon, recomputed only once the
        // player has moved more than tuning.playerMoveEpsilon since the last
        // computation - this is the RevealAt-time gate (no Physics2D.Raycast,
        // no RevealGate.FacesPlayer), independent of the press-time origin a
        // reveal/audio candidate was scheduled from.
        private Vector2 _playerPolyOrigin;
        private bool _playerPolyValid;

        public void Awake()
        {
            waveSystem.OnVoiceEmitted += OnVoiceEmitted;
        }

        public void OnDestroy()
        {
            waveSystem.OnVoiceEmitted -= OnVoiceEmitted;
        }

        // The ray fan's SampleHits are ignored: everything here works off
        // Visibility.Compute from the press origin.
        private void OnVoiceEmitted(Vector2 origin, WaveSystem.SampleHit[] hits)
        {
            float pressTime = ClockDriver.EchoClock.Now;
            float lifeDistance = WaveMath.LifeDistance(tuning.waveSpeed, tuning.lifeSeconds);

            if (surfaceMemoryGpu != null)
            {
                surfaceMemoryGpu.Press(origin, pressTime);
                foreach (var chunk in surfaceMemoryGpu.LastPressChunks)
                {
                    // Nothing recorded means nothing drawn (out of reach, or a
                    // surface that reflects nothing): nothing to suppress later.
                    if (!chunk.Recorded) continue;
                    _revealChunks.Add(new RevealChunk
                    {
                        RevealAt = chunk.RevealTime,
                        SegmentId = chunk.SegmentId,
                        T0 = chunk.T0,
                        T1 = chunk.T1,
                        MeshSlot = chunk.Slot,
                        VertexStart = chunk.VertexStart,
                        VertexCount = chunk.VertexCount,
                        Address = chunk,
                    });
                }
            }

            // Audio: one candidate per visible interval, at its own closest
            // point to the origin (clamped to [T0,T1], not the whole edge -
            // a pillar partly occluding a wall must not pick a point that
            // sits in the occluded part of it).
            Visibility.Compute(origin.ToCore(), room.Segments, lifeDistance, _scratchIntervals);
            foreach (var interval in _scratchIntervals)
            {
                var segment = room.Segments.All[interval.SegmentId];
                var point = ClosestPointOnInterval(segment, interval.T0, interval.T1, origin);
                float distance = Vector2.Distance(origin, point);
                if (!RevealGate.EchoReachesPlayer(distance, distance, lifeDistance, tuning.bounceKeep)) continue;

                float returnTime = EchoTiming.ReturnTime(distance, distance, tuning.waveSpeed);
                _audioEvents.Add(new AudioEvent
                {
                    RevealAt = pressTime + returnTime,
                    Point = point,
                    Distance = distance,
                    MaterialId = segment.MaterialId,
                    Reflectivity = segment.Reflectivity,
                    SegmentId = interval.SegmentId,
                    T = ParamOn(segment, point),
                });
            }
        }

        private static float ParamOn(Segment segment, Vector2 point)
        {
            var a = segment.A.ToUnity();
            var ab = segment.B.ToUnity() - a;
            float len2 = ab.sqrMagnitude;
            return len2 < 1e-9f ? 0f : Mathf.Clamp01(Vector2.Dot(point - a, ab) / len2);
        }

        private static Vector2 ClosestPointOnInterval(Segment segment, float t0, float t1, Vector2 origin)
        {
            var a = segment.PointAt(t0).ToUnity();
            var b = segment.PointAt(t1).ToUnity();
            var ab = b - a;
            float len2 = ab.sqrMagnitude;
            float t = len2 < 1e-9f ? 0f : Vector2.Dot(origin - a, ab) / len2;
            return a + ab * Mathf.Clamp01(t);
        }

        // No Physics2D anywhere here (Scheduler_RevealsAndPlaysEchoes_WithEveryColliderDisabled):
        // the player's own visibility polygon, recomputed only when they've
        // actually moved, is the entire RevealAt-time gate.
        public void Update()
        {
            float now = ClockDriver.EchoClock.Now;
            RefreshPlayerPolyIfNeeded();

            for (int i = _revealChunks.Count - 1; i >= 0; i--)
            {
                if (_revealChunks[i].RevealAt > now) continue;
                var entry = _revealChunks[i];
                _revealChunks.RemoveAt(i);

                if (surfaceMemoryGpu != null && !SightCheck.Sees(_scratchPlayerIntervals, entry.SegmentId, (entry.T0 + entry.T1) * 0.5f))
                {
                    surfaceMemoryGpu.SuppressChunk(entry.Address);
                }
            }

            for (int i = _audioEvents.Count - 1; i >= 0; i--)
            {
                if (_audioEvents[i].RevealAt > now) continue;
                var entry = _audioEvents[i];
                _audioEvents.RemoveAt(i);

                if (!SightCheck.Sees(_scratchPlayerIntervals, entry.SegmentId, entry.T)) continue;
                if (!RevealGate.PassesReflectivity(entry.Reflectivity)) continue;
                echoAudio.TriggerEcho(entry.Point, bounces: 0, entry.Distance, entry.MaterialId, entry.Reflectivity);
            }
        }

        private void RefreshPlayerPolyIfNeeded()
        {
            var playerPos = (Vector2)player.position;
            if (_playerPolyValid && Vector2.Distance(playerPos, _playerPolyOrigin) <= tuning.playerMoveEpsilon) return;

            float lifeDistance = WaveMath.LifeDistance(tuning.waveSpeed, tuning.lifeSeconds);
            Visibility.Compute(playerPos.ToCore(), room.Segments, SightCheck.PlayerRadius(lifeDistance), _scratchPlayerIntervals);
            _playerPolyOrigin = playerPos;
            _playerPolyValid = true;
        }
    }
}
