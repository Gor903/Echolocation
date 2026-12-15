using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using EchoLocation.Core;
using EchoLocation.Game;

namespace EchoLocation.Tests
{
    // Step 2 of the hotel-corridor work: WaveSystem.CastRay must read the
    // real per-edge wall reflectivity instead of the old hardcoded 1.0, with
    // reflectivity 1.0 reproducing the exact old behaviour (regression
    // guard) and reflectivity 0 stopping the wave dead at the touch point.
    public class WaveReflectivityTests
    {
        private GameObject _roomGo;
        private RoomBuilder _room;
        private GameObject _waveGo;
        private WaveSystem _wave;
        private TuningAsset _tuning;

        private const float WaveSpeed = 5f;
        private const float LifeSeconds = 1.5f;
        private const float BounceKeep = 0.6f;
        private const float LifeDistance = WaveSpeed * LifeSeconds;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _tuning = ScriptableObject.CreateInstance<TuningAsset>();
            _tuning.sampleSpacing = 0.25f;
            _tuning.waveSpeed = WaveSpeed;
            _tuning.lifeSeconds = LifeSeconds;
            _tuning.bounceKeep = BounceKeep;

            _roomGo = new GameObject("TestRoom", typeof(RoomBuilder));
            _room = _roomGo.GetComponent<RoomBuilder>();
            _room.tuning = _tuning;
            _room.layout = LayoutKind.HotelCorridor;
            _room.spawnObjects = false;
            _room.Build();

            _waveGo = new GameObject("TestWave", typeof(WaveSystem));
            _wave = _waveGo.GetComponent<WaveSystem>();
            _wave.tuning = _tuning;
            _wave.room = _room;

            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(_roomGo);
            Object.Destroy(_waveGo);
            Object.Destroy(_tuning);
            yield return null;
        }

        private (Vector2[] points, ulong[] segHashes, bool[] isSurfaceHit, float endDistance) CastRay(Vector2 origin, Vector2 direction)
        {
            var method = typeof(WaveSystem).GetMethod("CastRay", BindingFlags.NonPublic | BindingFlags.Instance);
            var result = method.Invoke(_wave, new object[] { origin, direction, LifeDistance, BounceKeep });
            return ((Vector2[], ulong[], bool[], float))result;
        }

        [UnityTest]
        public IEnumerator CastRay_AtFullReflectivity_ProducesAReflectedSegment_MatchingTheOldFormula()
        {
            // Bottom room 0 (cx=0) keeps the default 1.0 far wall. Firing
            // straight down from the room centre at the far wall must still
            // bounce and continue - exactly like before this feature existed.
            var origin = new Vector2(0f, -3.25f);
            var (points, _, isSurfaceHit, endDistance) = CastRay(origin, Vector2.down);

            Assert.AreEqual(3, points.Length, "a full-reflectivity wall must still produce a reflected segment");
            Assert.IsTrue(isSurfaceHit[1], "the first touch must be a real surface hit");
            float hitDistance = Vector2.Distance(origin, points[1]);
            float expectedEnd = WaveMath.ReflectedEndDistance(hitDistance, LifeDistance, BounceKeep);
            Assert.AreEqual(expectedEnd, endDistance, 1e-3f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator CastRay_AtZeroReflectivity_StopsAtTheTouchPoint_NoReflectedSegment()
        {
            // Top room 2 (cx=13.75) carries the 0% feature wall - see
            // HotelLayout.Build's room/top reflectivity assignment order.
            var origin = new Vector2(13.75f, 3.25f);
            var (points, _, isSurfaceHit, endDistance) = CastRay(origin, Vector2.up);

            Assert.AreEqual(2, points.Length, "a fully absorbing wall must leave no reflected segment at all");
            Assert.IsTrue(isSurfaceHit[1], "the direct touch itself must still register");
            float hitDistance = Vector2.Distance(origin, points[1]);
            Assert.AreEqual(hitDistance, endDistance, 1e-3f, "the wave's travel must end exactly at the touch point");
            yield return null;
        }
    }
}
