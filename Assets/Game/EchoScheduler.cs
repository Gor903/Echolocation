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
        }

        private readonly List<Pending> _pending = new List<Pending>();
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
                });
            }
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

            // Option (b): reflections may modulate a reveal a direct path
            // already earned (gated above on facing + line of sight), never
            // create one on their own - a destructive interference node can
            // still suppress this reveal entirely below the configured floor.
            if (!RevealGate.PassesInterference(entry.InterferenceGain, tuning.interferenceRevealFloor)) return;

            surfaceMemory.Reveal(entry.SampleIndex, entry.InterferenceGain);
            echoAudio.TriggerEcho(samplePos, entry.Bounces, toPlayer, room.Samples.MaterialId[entry.SampleIndex], entry.InterferenceGain);
        }
    }
}
