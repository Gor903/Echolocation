using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using EchoLocation.Core;
using EchoLocation.Game;

namespace EchoLocation.Tests
{
    // Step 2 of the hotel-corridor work: RoomBuilder must expose a per-edge
    // reflectivity array and resolve it back from a wall collider + point,
    // while the default SingleRoom layout stays byte-for-byte identical
    // (every entry 1f - multiply-by-one everywhere it's used downstream).
    public class RoomBuilderReflectivityTests
    {
        private static TuningAsset NewTuning()
        {
            var tuning = ScriptableObject.CreateInstance<TuningAsset>();
            tuning.objectCountMax = 8;
            return tuning;
        }

        [Test]
        public void SingleRoom_WallEdgeReflectivity_IsAllOnes()
        {
            var tuning = NewTuning();
            var go = new GameObject("R", typeof(RoomBuilder));
            var room = go.GetComponent<RoomBuilder>();
            room.tuning = tuning;
            room.spawnObjects = false;
            room.Build();

            Assert.AreEqual(7, room.WallEdgeReflectivity.Count, "the heptagon has 7 edges");
            foreach (var r in room.WallEdgeReflectivity)
            {
                Assert.AreEqual(1f, r, 1e-6f);
            }

            Object.Destroy(go);
            Object.Destroy(tuning);
        }

        [Test]
        public void HotelCorridor_WallEdgeReflectivity_HasExactlyFiveEntriesBelowOne()
        {
            var tuning = NewTuning();
            var go = new GameObject("R", typeof(RoomBuilder));
            var room = go.GetComponent<RoomBuilder>();
            room.tuning = tuning;
            room.layout = LayoutKind.HotelCorridor;
            room.spawnObjects = false;
            room.Build();

            int belowOne = 0;
            foreach (var r in room.WallEdgeReflectivity)
            {
                if (r < 1f - 1e-5f) belowOne++;
            }
            Assert.AreEqual(5, belowOne);
            CollectionAssert.AreEqual(HotelLayout.Default.EdgeReflectivity, (float[])new System.Collections.Generic.List<float>(room.WallEdgeReflectivity).ToArray());

            Object.Destroy(go);
            Object.Destroy(tuning);
        }

        // Review-found bug: IsInsideAnyDoorZone only rejected a candidate by
        // its bare center point, ignoring the object's own footprint radius -
        // so an object could land just outside the door-zone rectangle while
        // its collider still physically overlapped the doorway. Deliberately
        // does NOT destroy spawned objects (unlike GameplayTests' door-
        // passability test) so this checks the placement filter itself.
        [UnityTest]
        public System.Collections.IEnumerator HotelCorridor_Seed1_NoSpawnedObjectFootprintOverlapsADoorZone()
        {
            var tuning = NewTuning();
            var go = new GameObject("R", typeof(RoomBuilder));
            var room = go.GetComponent<RoomBuilder>();
            room.tuning = tuning;
            room.layout = LayoutKind.HotelCorridor;
            room.seed = 1;
            room.Build();
            yield return null;

            var doorZones = HotelLayout.DoorZones(HotelLayoutSpec.Default);

            foreach (var spawned in room.SpawnedObjects)
            {
                var collider = spawned.GetComponent<Collider2D>();
                Assert.IsNotNull(collider, $"{spawned.name} has no Collider2D");
                var bounds = collider.bounds;

                foreach (var zone in doorZones)
                {
                    bool overlaps = bounds.min.x <= zone.XMax && bounds.max.x >= zone.XMin
                        && bounds.min.y <= zone.YMax && bounds.max.y >= zone.YMin;
                    Assert.IsFalse(overlaps,
                        $"{spawned.name} at {spawned.transform.position} (bounds {bounds.min}-{bounds.max}) " +
                        $"overlaps door zone x[{zone.XMin},{zone.XMax}] y[{zone.YMin},{zone.YMax}]");
                }
            }

            Object.Destroy(go);
            Object.Destroy(tuning);
        }
    }
}
