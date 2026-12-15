using NUnit.Framework;
using UnityEngine;
using EchoLocation.Game;

namespace EchoLocation.Tests
{
    // Plain NUnit tests, no scene needed - SurfaceSampleSet is pure data.
    // Lives in the PlayMode assembly (not EditMode) because it's part of
    // EchoLocation.Game, which the EditMode test assembly doesn't reference.
    public class SurfaceSampleSetTests
    {
        [Test]
        public void BeginEndLoop_RecordsStartCountAndClosedFlag()
        {
            var set = new SurfaceSampleSet();
            set.Add(Vector2.zero, Vector2.up, null, 0);
            set.Add(Vector2.right, Vector2.up, null, 0);

            set.BeginLoop();
            set.Add(Vector2.one, Vector2.up, null, 0);
            set.Add(Vector2.one * 2, Vector2.up, null, 0);
            set.Add(Vector2.one * 3, Vector2.up, null, 0);
            set.EndLoop(closed: true);

            Assert.AreEqual(1, set.Loops.Count);
            Assert.AreEqual(2, set.Loops[0].Start);
            Assert.AreEqual(3, set.Loops[0].Count);
            Assert.IsTrue(set.Loops[0].Closed);
        }

        [Test]
        public void MultipleLoops_PartitionTheArray_WithNoOverlapOrGap()
        {
            var set = new SurfaceSampleSet();

            set.BeginLoop();
            for (int i = 0; i < 4; i++) set.Add(new Vector2(i, 0), Vector2.up, null, 0);
            set.EndLoop(closed: true);

            set.BeginLoop();
            for (int i = 0; i < 6; i++) set.Add(new Vector2(i, 1), Vector2.up, null, 1);
            set.EndLoop(closed: false);

            Assert.AreEqual(2, set.Loops.Count);
            Assert.AreEqual(0, set.Loops[0].Start);
            Assert.AreEqual(4, set.Loops[0].Count);
            Assert.IsTrue(set.Loops[0].Closed);
            Assert.AreEqual(4, set.Loops[1].Start);
            Assert.AreEqual(6, set.Loops[1].Count);
            Assert.IsFalse(set.Loops[1].Closed);
            Assert.AreEqual(set.Count, set.Loops[0].Count + set.Loops[1].Count);
        }

        [Test]
        public void Add_DefaultsReflectivityToOne_UnlessGivenExplicitly()
        {
            var set = new SurfaceSampleSet();
            set.Add(Vector2.zero, Vector2.up, null, 0);
            set.Add(Vector2.right, Vector2.up, null, 0, 0.4f);

            Assert.AreEqual(1f, set.Reflectivity[0], 1e-6f);
            Assert.AreEqual(0.4f, set.Reflectivity[1], 1e-6f);
        }
    }
}
