using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using EchoLocation.Game;

namespace EchoLocation.Tests
{
    // A fully revealed closed surface (a wall polygon or a pillar) must
    // render as one seamless ring - no gap at the loop's own start vertex,
    // the seam the old flat-array/distance-heuristic renderer could drop.
    // See SurfaceSampleSet.Loop and SurfaceMemory.RenderLoop.
    public class SurfaceMemoryLoopTests
    {
        private GameObject _roomGo;
        private RoomBuilder _room;
        private GameObject _memGo;
        private SurfaceMemory _mem;
        private TuningAsset _tuning;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _tuning = ScriptableObject.CreateInstance<TuningAsset>();
            _tuning.sampleSpacing = 0.25f;
            _tuning.revealStripeWidthPx = 14f;
            _tuning.revealGradientSteps = 8;
            _tuning.holdSeconds = 4f;
            _tuning.fadeSeconds = 3f;
            _tuning.objectCountMin = 5;
            _tuning.objectCountMax = 8;

            _roomGo = new GameObject("TestRoom", typeof(RoomBuilder));
            _room = _roomGo.GetComponent<RoomBuilder>();
            _room.tuning = _tuning;
            _room.seed = 1;
            _room.spawnObjects = true;
            _room.Build();

            var mat = new Material(Shader.Find("Sprites/Default"));
            _memGo = new GameObject("TestSurfaceMemory", typeof(MeshFilter), typeof(MeshRenderer), typeof(SurfaceMemory));
            _mem = _memGo.GetComponent<SurfaceMemory>();
            _mem.tuning = _tuning;
            _mem.room = _room;
            _mem.material = mat;
            _mem.Initialize();

            DebugSeams.AdvanceClock(0f);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            ClockDriver.EchoClock.Manual = false;
            Object.Destroy(_roomGo);
            Object.Destroy(_memGo);
            Object.Destroy(_tuning);
            yield return null;
        }

        [UnityTest]
        public IEnumerator FullyRevealedPillarLoop_RendersAsAClosedRing()
        {
            int pillarLoopIdx = -1;
            for (int li = 0; li < _room.Samples.Loops.Count; li++)
            {
                var loop = _room.Samples.Loops[li];
                if (_room.Samples.Owner[loop.Start] is CircleCollider2D)
                {
                    pillarLoopIdx = li;
                    break;
                }
            }
            Assert.GreaterOrEqual(pillarLoopIdx, 0, "expected at least one pillar object in this room for the test to be meaningful");

            var pillarLoop = _room.Samples.Loops[pillarLoopIdx];
            for (int i = pillarLoop.Start; i < pillarLoop.Start + pillarLoop.Count; i++)
            {
                _mem.Reveal(i);
            }
            yield return null;

            var mesh = _memGo.GetComponent<MeshFilter>().sharedMesh;
            int vertsPerSample = _tuning.revealGradientSteps + 1;
            Assert.AreEqual(vertsPerSample * (pillarLoop.Count + 1), mesh.vertexCount,
                "a fully revealed closed loop must render as a closed ring - its own first sample duplicated at the end to close the strip");
        }

        [UnityTest]
        public IEnumerator FullyRevealedWallLoop_HasNoGapAtItsOwnStartVertex()
        {
            var wallLoop = _room.Samples.Loops[0]; // walls are always built first
            for (int i = wallLoop.Start; i < wallLoop.Start + wallLoop.Count; i++)
            {
                _mem.Reveal(i);
            }
            yield return null;

            var mesh = _memGo.GetComponent<MeshFilter>().sharedMesh;
            int vertsPerSample = _tuning.revealGradientSteps + 1;
            // A straight wall is now drawn as one line between its two
            // farthest revealed points per edge, not a quad per sample (see
            // SurfaceMemory.SimplifyToSegmentEndpoints) - so the expected
            // point count comes from how many times the normal changes
            // going around the loop (one pair of endpoints per straight
            // edge), not from the raw sample count. The ring-closing
            // duplicate of the loop's own first sample always contributes
            // one more point, since its normal always differs from the
            // loop's last edge.
            int edgeCount = CountNormalTransitions(_room.Samples, wallLoop);
            int expectedPoints = 2 * edgeCount + 1;
            Assert.AreEqual(vertsPerSample * expectedPoints, mesh.vertexCount,
                "a fully revealed wall polygon must render as one seamless closed strip, including the seam at its own start vertex");
        }

        private static int CountNormalTransitions(SurfaceSampleSet samples, SurfaceSampleSet.Loop loop)
        {
            int n = loop.Count;
            int transitions = 0;
            for (int i = 0; i < n; i++)
            {
                var cur = samples.Normals[loop.Start + i];
                var prev = samples.Normals[loop.Start + (i - 1 + n) % n];
                if (cur != prev) transitions++;
            }
            return transitions;
        }
    }
}
