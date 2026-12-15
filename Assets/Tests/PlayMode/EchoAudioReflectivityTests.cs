using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using EchoLocation.Game;

namespace EchoLocation.Tests
{
    // Step 2 of the hotel-corridor work: TriggerEcho now takes reflectivity
    // explicitly from the caller instead of deriving it only from
    // materialId, so a wall's audio volume can never disagree with its
    // real per-edge reflectivity (HotelLayout's 0%-100% feature walls).
    public class EchoAudioReflectivityTests
    {
        [Test]
        public void ReflectivityOf_ReturnsTheExistingTableValues_ForEveryMaterialId()
        {
            // index 0 = wall (1.0, the "no layout value supplied" fallback);
            // 1..5 = Box, Table, Pillar, Chair, Shelf - untouched by this step.
            Assert.AreEqual(1.0f, EchoAudio.ReflectivityOf(0), 1e-5f);
            Assert.AreEqual(0.8f, EchoAudio.ReflectivityOf(1), 1e-5f);
            Assert.AreEqual(0.7f, EchoAudio.ReflectivityOf(2), 1e-5f);
            Assert.AreEqual(0.9f, EchoAudio.ReflectivityOf(3), 1e-5f);
            Assert.AreEqual(0.5f, EchoAudio.ReflectivityOf(4), 1e-5f);
            Assert.AreEqual(0.6f, EchoAudio.ReflectivityOf(5), 1e-5f);
        }

        [UnityTest]
        public IEnumerator TriggerEcho_ZeroReflectivity_NeverPlays_FullReflectivity_PlaysAtTheSameDistance()
        {
            var tuning = ScriptableObject.CreateInstance<TuningAsset>();
            tuning.lifeSeconds = 5f; // waveSpeed stays default 2 -> life=10, comfortably more than distance=3

            // EchoAudio.Awake() reads tuning immediately on AddComponent -
            // build inactive, wire it, then activate (same seam as
            // ReflectivityRevealTests).
            var go = new GameObject("TestAudio");
            go.SetActive(false);
            var audio = go.AddComponent<EchoAudio>();
            audio.tuning = tuning;
            go.SetActive(true);
            yield return null;

            audio.TriggerEcho(Vector2.zero, bounces: 0, distance: 3f, materialId: 0, reflectivity: 0f);
            Assert.AreEqual(0, audio.EventsPlayed, "a fully absorbing wall must never produce an audible echo");

            audio.TriggerEcho(Vector2.zero, bounces: 0, distance: 3f, materialId: 0, reflectivity: 1f);
            Assert.AreEqual(1, audio.EventsPlayed, "a fully reflective wall at the same distance must still play");

            Object.Destroy(go);
            Object.Destroy(tuning);
        }
    }
}
