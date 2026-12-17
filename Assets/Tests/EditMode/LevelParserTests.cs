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
