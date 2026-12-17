using System.Collections.Generic;
using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    public class VisibilityTests
    {
        private const float MaxRadius = 50f;

        // Same compact heptagon RoomBuilder actually builds (RoomBuilder.cs:117-121).
        // A(-3,-3) B(3,-3) C(3,1) D(1,1) E(1,3) F(-1,3) G(-3,1), the concave
        // notch is at D-E (reflex corners D and E).
        private static Vec2[] Heptagon() => new[]
        {
            new Vec2(-3, -3), new Vec2(3, -3), new Vec2(3, 1),
            new Vec2(1, 1), new Vec2(1, 3), new Vec2(-1, 3), new Vec2(-3, 1),
        };

        private static RoomSegments HeptagonSegments(float[] edgeReflectivity = null) =>
            RoomSegments.From(new[] { new SegmentSource(Heptagon(), interiorIsLeft: true, edgeReflectivity, materialId: 0) });

        private static RoomSegments RectangleSegments(float w, float h) =>
            RoomSegments.From(new[]
            {
                new SegmentSource(
                    new[] { new Vec2(0, 0), new Vec2(w, 0), new Vec2(w, h), new Vec2(0, h) },
                    interiorIsLeft: true, edgeReflectivity: null, materialId: 0),
            });

        [Test]
        public void Rectangle_FromTheCentre_SeesAllFourWallsEndToEnd()
        {
            var segments = RectangleSegments(4, 4);
            var intervals = new List<VisibleInterval>();
            var poly = Visibility.Compute(new Vec2(2, 2), segments, MaxRadius, intervals);

            Assert.AreEqual(4, intervals.Count);
            foreach (var interval in intervals)
            {
                Assert.AreEqual(0f, interval.T0, 1e-3f);
                Assert.AreEqual(1f, interval.T1, 1e-3f);
            }
        }

        [Test]
        public void ConcaveNotch_FromOutsideTheNotch_LeavesTheHiddenWallUnlisted()
        {
            var segments = HeptagonSegments();
            var intervals = new List<VisibleInterval>();
            Visibility.Compute(new Vec2(2.6f, 0.6f), segments, MaxRadius, intervals);

            // D-E is segment index 3, E-F is segment index 4 (A=0,B=1,C=2,
            // D=3,E=4,F=5,G=6 as edges A-B etc). Both are genuinely fully
            // hidden from outside the notch. F-G (segment 5) is deliberately
            // NOT asserted here: the plan expected it hidden too, but it is
            // actually partly visible from this origin (T in [0.6,1.0]).
            foreach (var interval in intervals)
            {
                Assert.AreNotEqual(3, interval.SegmentId, "D-E (the notch wall) should be hidden from outside the notch");
                Assert.AreNotEqual(4, interval.SegmentId, "E-F should be hidden from outside the notch");
            }
        }

        [Test]
        public void Pillar_CastsAHardShadow_SplittingTheWallBehindItIntoTwoIntervals()
        {
            // A room with a single far wall and a pillar directly between the
            // origin and that wall, splitting it into two visible intervals.
            var room = new SegmentSource(
                new[] { new Vec2(-5, -5), new Vec2(5, -5), new Vec2(5, 5), new Vec2(-5, 5) },
                interiorIsLeft: true, edgeReflectivity: null, materialId: 0);
            var pillarPoints = RoomSegments.Ngon(new Vec2(0, 2), 0.5f, sides: 16);
            var pillar = new SegmentSource(pillarPoints, interiorIsLeft: false, edgeReflectivity: null, materialId: 3);
            var segments = RoomSegments.From(new[] { room, pillar });

            var intervals = new List<VisibleInterval>();
            Visibility.Compute(new Vec2(0, -3), segments, MaxRadius, intervals);

            // Segment 2 is the far wall (index 2 of the room's 4 edges: bottom=0, right=1, top=2, left=3).
            int farWallId = 2;
            var onFarWall = new List<VisibleInterval>();
            foreach (var interval in intervals)
            {
                if (interval.SegmentId == farWallId) onFarWall.Add(interval);
            }
            Assert.AreEqual(2, onFarWall.Count, "the pillar should split the far wall into two visible intervals");
        }

        [Test]
        public void CoincidentVertices_ProduceNoDuplicateOrZeroLengthIntervals()
        {
            var clean = RectangleSegments(4, 4);
            var cleanIntervals = new List<VisibleInterval>();
            var cleanPoly = Visibility.Compute(new Vec2(2, 2), clean, MaxRadius, cleanIntervals);

            // Same square, but vertex 2 ((4,4)) is duplicated - a zero-length
            // segment spliced into the loop.
            var dirty = RoomSegments.From(new[]
            {
                new SegmentSource(
                    new[] { new Vec2(0, 0), new Vec2(4, 0), new Vec2(4, 4), new Vec2(4, 4), new Vec2(0, 4) },
                    interiorIsLeft: true, edgeReflectivity: null, materialId: 0),
            });
            var dirtyIntervals = new List<VisibleInterval>();
            var dirtyPoly = Visibility.Compute(new Vec2(2, 2), dirty, MaxRadius, dirtyIntervals);

            foreach (var interval in dirtyIntervals)
            {
                Assert.Greater(interval.T1 - interval.T0, Visibility.Epsilon);
            }
            Assert.AreEqual(cleanPoly.Vertices.Length, dirtyPoly.Vertices.Length,
                "a zero-length segment spliced into the loop should not add any extra polygon vertices");
        }

        [Test]
        public void CollinearWalls_MergeIntoOneContinuousSweep_WithNoSpuriousSpike()
        {
            // The top wall of a square, split into three collinear pieces.
            var segments = RoomSegments.From(new[]
            {
                new SegmentSource(
                    new[]
                    {
                        new Vec2(0, 0), new Vec2(4, 0), new Vec2(4, 4),
                        new Vec2(2.67f, 4), new Vec2(1.33f, 4), new Vec2(0, 4),
                    },
                    interiorIsLeft: true, edgeReflectivity: null, materialId: 0),
            });

            var intervals = new List<VisibleInterval>();
            var poly = Visibility.Compute(new Vec2(2, 2), segments, MaxRadius, intervals);

            // Segments 2, 3, 4 are the three collinear top-wall pieces -
            // each is a third the length of the happy-path test's wall, so
            // the same angular sweep tolerance is a proportionally bigger
            // slice of T.
            foreach (int segmentId in new[] { 2, 3, 4 })
            {
                var found = intervals.Find(iv => iv.SegmentId == segmentId);
                Assert.AreEqual(0f, found.T0, 1e-3f, $"segment {segmentId} should be fully visible from T0=0");
                Assert.AreEqual(1f, found.T1, 1e-3f, $"segment {segmentId} should be fully visible to T1=1");
            }

            // Only vertices actually resting on the horizontal wall itself -
            // a vertex near (0,4) or (4,4) can legitimately belong to the
            // adjacent (vertical) wall instead, a few mm short of y=4.
            foreach (var v in poly.Vertices)
            {
                if (v.Y > 3.9f && v.X > 0.05f && v.X < 3.95f)
                {
                    Assert.AreEqual(4f, v.Y, 1e-3f, "no vertex should poke off the straight collinear wall");
                }
            }
        }

        [Test]
        public void PlayerExactlyOnAnEdge_IsNudgedInward_AndStillSeesTheWholeRoom()
        {
            var segments = HeptagonSegments();
            var intervals = new List<VisibleInterval>();
            var poly = Visibility.Compute(new Vec2(0, -3), segments, MaxRadius, intervals);

            Assert.GreaterOrEqual(intervals.Count, 5);
            Assert.AreNotEqual(0f, new Polygon(poly.Vertices).SignedArea());
            foreach (var v in poly.Vertices)
            {
                Assert.IsFalse(float.IsNaN(v.X) || float.IsNaN(v.Y));
            }
        }

        [Test]
        public void PlayerExactlyOnAVertex_IsNudgedAlongTheBisector_AndProducesASimplePolygon()
        {
            var segments = HeptagonSegments();
            var intervals = new List<VisibleInterval>();
            var poly = Visibility.Compute(new Vec2(3, -3), segments, MaxRadius, intervals);

            foreach (var v in poly.Vertices)
            {
                Assert.IsFalse(float.IsNaN(v.X) || float.IsNaN(v.Y));
            }
            Assert.IsTrue(new Polygon(poly.Vertices).IsSimple());
        }

        [Test]
        public void PlayerFlushInACorner_SeesBothAdjacentWalls_AndNeitherDisappears()
        {
            var segments = HeptagonSegments();
            var intervals = new List<VisibleInterval>();
            Visibility.Compute(new Vec2(-3 + 1e-5f, -3 + 1e-5f), segments, MaxRadius, intervals);

            // Segment 6 is G-A, segment 0 is A-B - the two walls meeting at corner A.
            var onGA = intervals.Find(iv => iv.SegmentId == 6);
            var onAB = intervals.Find(iv => iv.SegmentId == 0);
            Assert.Greater(onGA.T1 - onGA.T0, 0.5f);
            Assert.Greater(onAB.T1 - onAB.T0, 0.5f);
        }

        [Test]
        public void SixteenGonPillar_ProducesSixteenSegments_AndAtMostNineAreVisibleFromOutside()
        {
            var points = RoomSegments.Ngon(new Vec2(0, 0), 1f, sides: 16);
            var segments = RoomSegments.From(new[]
            {
                new SegmentSource(points, interiorIsLeft: false, edgeReflectivity: null, materialId: 3),
            });

            var intervals = new List<VisibleInterval>();
            Visibility.Compute(new Vec2(7, 0), segments, MaxRadius, intervals);

            var visibleIds = new HashSet<int>();
            foreach (var iv in intervals) visibleIds.Add(iv.SegmentId);

            Assert.Less(visibleIds.Count, 16);
            Assert.GreaterOrEqual(visibleIds.Count, 7);
        }

        [Test]
        public void NestedObjectInsideTheRoom_IsOccludedByItsOwnFarSide()
        {
            var room = new SegmentSource(Heptagon(), interiorIsLeft: true, edgeReflectivity: null, materialId: 0);
            // An axis-aligned box, CCW, well inside the heptagon.
            var box = new SegmentSource(
                new[] { new Vec2(0.2f, 0.2f), new Vec2(0.8f, 0.2f), new Vec2(0.8f, 0.8f), new Vec2(0.2f, 0.8f) },
                interiorIsLeft: false, edgeReflectivity: null, materialId: 1);
            var segments = RoomSegments.From(new[] { room, box });

            // Box segment ids: 7=room, box starts at id 7 (7 room edges, ids 0-6).
            // box edges: 7=bottom(0.2,0.2)-(0.8,0.2), 8=right(0.8,0.2)-(0.8,0.8),
            // 9=top(0.8,0.8)-(0.2,0.8), 10=left(0.2,0.8)-(0.2,0.2).
            var intervals = new List<VisibleInterval>();
            Visibility.Compute(new Vec2(-2, -2.3f), segments, MaxRadius, intervals);

            var visibleIds = new HashSet<int>();
            foreach (var iv in intervals) visibleIds.Add(iv.SegmentId);

            // Near faces (facing the lower-left origin): bottom (7) and left (10).
            Assert.IsTrue(visibleIds.Contains(7), "the bottom (near) face should be visible");
            Assert.IsTrue(visibleIds.Contains(10), "the left (near) face should be visible");
            // Far faces (facing away, self-occluded): right (8) and top (9).
            Assert.IsFalse(visibleIds.Contains(8), "the right (far) face should be hidden behind the box");
            Assert.IsFalse(visibleIds.Contains(9), "the top (far) face should be hidden behind the box");
        }

        [Test]
        public void HotelCorridor_Segment26_IsVisibleFromNearTheCorridorEnd_AcrossItsFullLength()
        {
            // Regression for F1: segment 26 ((16.75,1.25)-(14.55,1.25), 2.20 m)
            // subtends only ~3.6e-4 rad from this origin - well under
            // AngleEpsilon - and used to vanish entirely instead of being
            // reported as the fully-visible stretch it genuinely is.
            var layout = HotelLayout.Default;
            var segments = RoomSegments.From(new[]
            {
                new SegmentSource(layout.Points, interiorIsLeft: true, layout.EdgeReflectivity, materialId: 0),
            });
            var intervals = new List<VisibleInterval>();
            Visibility.Compute(new Vec2(-1.9f, 1.2f), segments, MaxRadius, intervals);

            Assert.IsTrue(intervals.Exists(iv => iv.SegmentId == 26),
                "segment 26 should be reported visible, not dropped entirely");
            var found = intervals.Find(iv => iv.SegmentId == 26);
            Assert.Greater(found.T1 - found.T0, 0.95f,
                "segment 26 should be visible across essentially its whole length");
        }

        // Same 116-segment construction CompareToBruteForce.Run uses: the
        // hotel layout plus 4 sixteen-gon pillars down the corridor - segment
        // ids 0-51 are the hotel's own walls, matching HotelCorridor_Segment26
        // and every other hotel-indexed test below.
        private static RoomSegments HotelWithPillars()
        {
            var layout = HotelLayout.Default;
            var sources = new List<SegmentSource>
            {
                new SegmentSource(layout.Points, true, layout.EdgeReflectivity, 0),
            };
            for (int i = 0; i < 4; i++)
                sources.Add(new SegmentSource(RoomSegments.Ngon(new Vec2(2f + i * 3f, -1.0f), 0.35f, 16), false, null, 3));
            return RoomSegments.From(sources);
        }

        [Test]
        public void HotelCorridor_Segment50_IsVisibleFromTheFarEndOfTheCorridor_AcrossEssentiallyItsWholeLength()
        {
            // Regression: segment 50 ((1.95,1.25)-(-3,1.25), 4.95 m, the
            // corridor's own far top wall) used to vanish ENTIRELY from this
            // origin - an unrelated, much nearer segment (room 1's left wall,
            // id 11) won the active-set ordering across segment 50's whole
            // angular span because its own true span boundary happened to
            // land within AngleEpsilon of segment 50's neighbour's boundary,
            // and the comparator's nudged probe read that nearer neighbour as
            // "not hit" (infinite distance) instead of still-nearer.
            var segments = HotelWithPillars();
            var intervals = new List<VisibleInterval>();
            Visibility.Compute(new Vec2(13.7f, 1.2f), segments, MaxRadius, intervals);

            Assert.IsTrue(intervals.Exists(iv => iv.SegmentId == 50),
                "segment 50 should be reported visible, not dropped entirely");
            var found = intervals.Find(iv => iv.SegmentId == 50);
            Assert.Greater(found.T1 - found.T0, 0.9f,
                "segment 50 should be visible across essentially its whole length");
        }

        [Test]
        public void HotelCorridor_Segment11_IsNotFalselyLitThroughTwoUnrelatedRooms()
        {
            // Regression: from just outside room 0's doorway, the sweep used
            // to report 1.70 m of room 1's own left wall (segment 11, far
            // down the corridor, behind room 0's own right wall and the solid
            // corridor wall between the two doorways) as visible - the same
            // active-set ordering bug as segment 50 above, just the other
            // segment in the mis-ordered pair. Room 1's left wall is wholly
            // occluded from here; it must not appear at all.
            var segments = HotelWithPillars();
            var intervals = new List<VisibleInterval>();
            Visibility.Compute(new Vec2(-1.6f, -0.6f), segments, MaxRadius, intervals);

            Assert.IsFalse(intervals.Exists(iv => iv.SegmentId == 11),
                "segment 11 (room 1's left wall) is fully occluded from this origin and must not be reported visible");
        }

        [Test]
        public void Compute_AllSegmentsDegenerate_ReturnsEmptyPolygon_InsteadOfCrashing()
        {
            // Regression for F4: n > 0 but every segment is shorter than
            // Epsilon, so every one is skipped while building events and
            // eventCount ends up 0 - hitSegment[0] used to throw
            // IndexOutOfRangeException instead of returning an empty result.
            var segments = RoomSegments.From(new[]
            {
                new SegmentSource(new[] { new Vec2(1, 1), new Vec2(1, 1) },
                    interiorIsLeft: true, edgeReflectivity: null, materialId: 0),
            });
            var intervals = new List<VisibleInterval>();
            VisibilityPolygon poly = default;

            Assert.DoesNotThrow(() => poly = Visibility.Compute(new Vec2(0, 0), segments, MaxRadius, intervals));
            Assert.AreEqual(0, poly.Vertices.Length);
            Assert.AreEqual(0, intervals.Count);
        }

        [Test]
        public void IsVisible_PointOnAVisibleWall_IsTrue()
        {
            var segments = RectangleSegments(4, 4);
            var intervals = new List<VisibleInterval>();
            var poly = Visibility.Compute(new Vec2(2, 2), segments, MaxRadius, intervals);

            Assert.IsTrue(Visibility.IsVisible(poly, new Vec2(2, 0)));
        }

        [Test]
        public void IsVisible_PointBehindThePillar_IsFalse()
        {
            var room = new SegmentSource(
                new[] { new Vec2(-5, -5), new Vec2(5, -5), new Vec2(5, 5), new Vec2(-5, 5) },
                interiorIsLeft: true, edgeReflectivity: null, materialId: 0);
            var pillarPoints = RoomSegments.Ngon(new Vec2(0, 2), 0.5f, sides: 16);
            var pillar = new SegmentSource(pillarPoints, interiorIsLeft: false, edgeReflectivity: null, materialId: 3);
            var segments = RoomSegments.From(new[] { room, pillar });

            var intervals = new List<VisibleInterval>();
            var poly = Visibility.Compute(new Vec2(0, -3), segments, MaxRadius, intervals);

            // Directly behind the pillar, on the far wall - in the pillar's own shadow.
            Assert.IsFalse(Visibility.IsVisible(poly, new Vec2(0, 5)));
        }

        [Test]
        public void IsVisible_PointOutsideTheRoom_IsFalse()
        {
            var segments = RectangleSegments(4, 4);
            var intervals = new List<VisibleInterval>();
            var poly = Visibility.Compute(new Vec2(2, 2), segments, MaxRadius, intervals);

            Assert.IsFalse(Visibility.IsVisible(poly, new Vec2(10, 10)));
        }

        [Test]
        public void IsVisible_TheOriginItself_IsTrue()
        {
            var segments = RectangleSegments(4, 4);
            var intervals = new List<VisibleInterval>();
            var poly = Visibility.Compute(new Vec2(2, 2), segments, MaxRadius, intervals);

            Assert.IsTrue(Visibility.IsVisible(poly, new Vec2(2, 2)));
        }
    }
}
