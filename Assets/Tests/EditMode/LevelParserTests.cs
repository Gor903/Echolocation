using System.Collections.Generic;
using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    public class LevelParserTests
    {
        private const string Minimal = @"
        // comment lines are fine
        {
          ""name"": ""Test"",
          ""room"": [[0,0], [4,0, ""silent""], [4,3], [0,3, 0.5],],   /* trailing comma too */
          ""spawn"": [1, 1],
          ""exit"": [3, 2],
        }";

        [Test]
        public void JsonLite_ReadsCommentsAndTrailingCommas()
        {
            var root = (Dictionary<string, object>)JsonLite.Parse(Minimal);
            Assert.AreEqual("Test", root["name"]);
            Assert.AreEqual(4, ((List<object>)root["room"]).Count);
        }

        [Test]
        public void JsonLite_ReportsLineOfAMissingComma()
        {
            var e = Assert.Throws<JsonParseException>(() => JsonLite.Parse("{\n \"a\": 1\n \"b\": 2\n}"));
            StringAssert.Contains("line 3", e.Message);
        }

        [Test]
        public void Parse_ReadsWallTypesPerCorner()
        {
            var level = LevelParser.Parse(Minimal, "t");
            Assert.AreEqual(new[] { 1f, 0f, 1f, 0.5f }, level.RoomReflectivity);
            Assert.AreEqual(0.8f, level.Exit.Size, 1e-6f);
            Assert.AreEqual(3, level.ThreeStarWaves);
            Assert.AreEqual(6, level.TwoStarWaves);
        }

        [Test]
        public void Parse_ClockwiseRoom_IsTurnedCounterClockwise_KeepingEachWallsType()
        {
            // Same square walked clockwise; the silent wall is (4,0)->(4,3)
            // in both, i.e. the right-hand side.
            const string json = @"{ ""room"": [[0,0], [0,3], [4,3, ""silent""], [4,0]], ""spawn"": [1,1], ""exit"": [3,2] }";
            var level = LevelParser.Parse(json, "cw");
            Assert.Greater(new Polygon(level.Room).SignedArea(), 0f);
            for (int i = 0; i < level.Room.Length; i++)
            {
                var a = level.Room[i];
                var b = level.Room[(i + 1) % level.Room.Length];
                bool rightSide = a.X == 4f && b.X == 4f;
                Assert.AreEqual(rightSide ? 0f : 1f, level.RoomReflectivity[i], $"wall {a.X},{a.Y} -> {b.X},{b.Y}");
            }
        }

        [Test]
        public void Parse_Objects_DefaultSizesAndTypes()
        {
            const string json = @"{ ""room"": [[0,0],[6,0],[6,6],[0,6]], ""spawn"": [1,1], ""exit"": [5,5],
              ""objects"": [
                { ""kind"": ""table"", ""at"": [3, 3] },
                { ""kind"": ""wall"", ""at"": [2, 4], ""size"": [2, 0.2], ""type"": ""silent"" },
                { ""kind"": ""box"", ""points"": [[1,3],[1,2],[2,2]] }
              ] }";
            var level = LevelParser.Parse(json, "o");
            Assert.AreEqual(3, level.Objects.Count);
            Assert.AreEqual(LevelObjectKind.Table, level.Objects[0].Kind);
            Assert.AreEqual(2.5f, level.Objects[0].Points[0].X, 1e-6f);
            Assert.AreEqual(2.7f, level.Objects[0].Points[0].Y, 1e-6f);
            Assert.IsNull(level.Objects[0].Reflectivity);
            Assert.AreEqual(0f, level.Objects[1].Reflectivity);
            Assert.Greater(new Polygon(level.Objects[2].Points).SignedArea(), 0f, "object outlines end up counter-clockwise");
        }

        [Test]
        public void Parse_Errors_NameTheField()
        {
            StringAssert.Contains("\"spawn\" is missing",
                Assert.Throws<LevelFormatException>(() => LevelParser.Parse(@"{ ""room"": [[0,0],[1,0],[1,1]], ""exit"": [0.5,0.5] }", "x")).Message);
            StringAssert.Contains("unknown kind \"sofa\"",
                Assert.Throws<LevelFormatException>(() => LevelParser.Parse(
                    @"{ ""room"": [[0,0],[4,0],[4,4]], ""spawn"": [3,1], ""exit"": [3,2], ""objects"": [{ ""kind"": ""sofa"", ""at"": [1,1] }] }", "x")).Message);
            StringAssert.Contains("wall type",
                Assert.Throws<LevelFormatException>(() => LevelParser.Parse(
                    @"{ ""room"": [[0,0],[4,0,""lava""],[4,4]], ""spawn"": [3,1], ""exit"": [3,2] }", "x")).Message);
        }

        private const string DoorRoom = @"{ ""room"": [[0,0],[2.9,0],[2.9,1],[3.1,1],[3.1,0],[6,0],[6,3],[3.1,3],[3.1,2],[2.9,2],[2.9,3],[0,3]],
              ""spawn"": [1,1.5], ""exit"": [5,1.5], KEYS ""doors"": [ { ""at"": [3, 1.5], ""size"": [0.16, 1.04], DOOR } ] }";

        [Test]
        public void Parse_KeysPlatesAndDoors()
        {
            var keyed = LevelParser.Parse(DoorRoom.Replace("KEYS", @"""keys"": [{ ""id"": ""a"", ""at"": [1, 2.5] }],").Replace("DOOR", @"""key"": ""a"""), "k");
            Assert.AreEqual(1, keyed.Keys.Count);
            Assert.AreEqual("a", keyed.Doors[0].Key);
            Assert.IsTrue(LevelCheck.ExitReachable(keyed, 0.3f));
            Assert.IsFalse(LevelCheck.ExitReachable(keyed, 0.3f, openDoors: false));

            var plated = LevelParser.Parse(DoorRoom.Replace("KEYS", @"""plates"": [{ ""id"": ""p"", ""at"": [1, 0.6], ""seconds"": 4 }],").Replace("DOOR", @"""plate"": ""p"""), "p");
            Assert.AreEqual(4f, plated.Plates[0].Seconds);
            Assert.IsTrue(LevelCheck.ExitReachable(plated, 0.3f));
        }

        [Test]
        public void Parse_DoorErrors()
        {
            StringAssert.Contains("no key with id \"b\"", Assert.Throws<LevelFormatException>(() =>
                LevelParser.Parse(DoorRoom.Replace("KEYS", @"""keys"": [{ ""id"": ""a"", ""at"": [1, 2.5] }],").Replace("DOOR", @"""key"": ""b"""), "x")).Message);
            StringAssert.Contains("either \"key\" or \"plate\"", Assert.Throws<LevelFormatException>(() =>
                LevelParser.Parse(DoorRoom.Replace("KEYS", "").Replace(", DOOR", ""), "x")).Message);
        }

        [Test]
        public void KeyBehindItsOwnDoor_IsUnreachable()
        {
            var level = LevelParser.Parse(DoorRoom.Replace("KEYS", @"""keys"": [{ ""id"": ""a"", ""at"": [5, 2.5] }],").Replace("DOOR", @"""key"": ""a"""), "k");
            CollectionAssert.Contains(LevelCheck.Problems(level, 0.3f), "the player can't walk from the spawn to the exit");
        }

        [Test]
        public void ParkedSegments_DontChangeWhatIsVisible()
        {
            // An open door's edges are parked far away: visibility of every
            // other segment must match a room built with no door at all.
            var level = LevelParser.Parse(DoorRoom.Replace("KEYS", @"""keys"": [{ ""id"": ""a"", ""at"": [1, 2.5] }],").Replace("DOOR", @"""key"": ""a"""), "k");
            var withDoor = RoomSegments.From(new List<SegmentSource>
            {
                new SegmentSource(level.Room, true, level.RoomReflectivity, 0),
                new SegmentSource(level.Doors[0].Points, false, null, 6),
            });
            var parked = new Dictionary<int, (Vec2 a, Vec2 b)>();
            for (int i = level.Room.Length; i < withDoor.All.Count; i++) parked[i] = RoomSegments.ParkedAt(i);
            var open = withDoor.WithMoved(parked);
            var noDoor = RoomSegments.From(new List<SegmentSource> { new SegmentSource(level.Room, true, level.RoomReflectivity, 0) });

            foreach (var origin in new[] { new Vec2(1, 1.5f), new Vec2(2.5f, 1.2f), new Vec2(4.5f, 2.5f) })
            {
                var a = new List<VisibleInterval>();
                var b = new List<VisibleInterval>();
                Visibility.Compute(origin, open, 7.5f, a);
                Visibility.Compute(origin, noDoor, 7.5f, b);
                Assert.AreEqual(b.Count, a.Count, $"from {origin.X},{origin.Y}");
                for (int i = 0; i < a.Count; i++)
                {
                    Assert.AreEqual(b[i].SegmentId, a[i].SegmentId);
                    Assert.AreEqual(b[i].T0, a[i].T0, 1e-4f);
                    Assert.AreEqual(b[i].T1, a[i].T1, 1e-4f);
                }
            }

            // ...and while shut, the door hides the far room.
            var shut = new List<VisibleInterval>();
            Visibility.Compute(new Vec2(1, 1.5f), withDoor, 7.5f, shut);
            Assert.IsFalse(shut.Exists(iv => iv.SegmentId == 5), "the far room's right-hand wall is behind the door");
        }

        [Test]
        public void Stars_CountWaves()
        {
            Assert.AreEqual(3, LevelScore.Stars(1, 2, 4));
            Assert.AreEqual(3, LevelScore.Stars(2, 2, 4));
            Assert.AreEqual(2, LevelScore.Stars(3, 2, 4));
            Assert.AreEqual(2, LevelScore.Stars(4, 2, 4));
            Assert.AreEqual(1, LevelScore.Stars(5, 2, 4));
        }

        [Test]
        public void LevelCheck_FindsAnUnreachableExit()
        {
            // Inner wall cuts the room in two.
            const string json = @"{ ""room"": [[0,0],[6,0],[6,3],[0,3]], ""spawn"": [1,1.5], ""exit"": [5,1.5],
              ""objects"": [ { ""kind"": ""wall"", ""at"": [3, 1.5], ""size"": [0.2, 2.9] } ] }";
            var problems = LevelCheck.Problems(LevelParser.Parse(json, "split"), 0.3f);
            CollectionAssert.Contains(problems, "the player can't walk from the spawn to the exit");
        }
    }
}
