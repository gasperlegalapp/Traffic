using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Traffic.Sim;

namespace Traffic.Tests
{
    public class EditableMapTests
    {
        private static Vec P(double x, double y)
        {
            return new Vec(x, y);
        }

        /// <summary>Two roads crossing at the origin.</summary>
        private static EditableMap Cross(int lanes = 2, int mph = 40)
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-200, 0), P(200, 0), lanes, mph, true));
            Assert.IsNull(map.TryAdd(P(0, -200), P(0, 200), lanes, mph, true));
            return map;
        }

        [Test]
        public void DrawingAcrossARoadMakesAnIntersection()
        {
            EditableMap map = Cross();
            Assert.AreEqual(5, map.Nodes.Count, "four ends and the crossing");
            Assert.AreEqual(4, map.Segments.Count);
            World world = map.ToWorld();
            Node crossing = world.Nodes.Single(n => n.Arms.Count == 4);
            Assert.AreEqual(JunctionMode.Signal, crossing.DefaultMode);
            Assert.AreEqual(4, world.Entries.Count, "each open road end brings traffic in");
        }

        [Test]
        public void QuietStreetsGetStopSignsAndFasterRoadsGetALight()
        {
            Assert.AreEqual(JunctionMode.AllWay, Cross(2, 25).ToWorld().Nodes.Single(n => n.Arms.Count == 4).DefaultMode);
            Assert.AreEqual(JunctionMode.Signal, Cross(4, 40).ToWorld().Nodes.Single(n => n.Arms.Count == 4).DefaultMode);
        }

        [Test]
        public void DrawingFromTheMiddleOfARoadSplitsIt()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-200, 0), P(200, 0), 2, 40, true));
            Assert.IsNull(map.TryAdd(P(0, 3), P(0, 180), 2, 40, true)); // starts a few meters off the road: snaps onto it
            Assert.AreEqual(4, map.Nodes.Count);
            Assert.AreEqual(3, map.Segments.Count);
            Assert.AreEqual(1, map.ToWorld().Nodes.Count(n => n.Arms.Count == 3));
        }

        [Test]
        public void EndsSnapTogetherSoRoadsJoinUp()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(0, 0), P(150, 0), 2, 25, true));
            Assert.IsNull(map.TryAdd(P(154, 4), P(150, 160), 2, 25, true)); // starts near the first road's end
            Assert.AreEqual(3, map.Nodes.Count);
            World world = map.ToWorld();
            Assert.AreEqual(2, world.Nodes.Count, "the two stretches are one road, from one open end to the other");
            Assert.AreEqual(2, world.Lanes.Count(l => l.Kind == LaneKind.Road));
        }

        [Test]
        public void RefusesRoadsThatAreTooShortTooSharpOrDoubled()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(0, 0), P(200, 0), 2, 40, true));
            Assert.IsNotNull(map.TryAdd(P(300, 300), P(304, 300), 2, 40, true), "too short");
            Assert.IsNotNull(map.TryAdd(P(0, 0), P(200, 30), 2, 40, true), "too sharp an angle with the first road");
            Assert.IsNotNull(map.TryAdd(P(0, 0), P(200, 0), 2, 40, true), "already there");
            Assert.AreEqual(1, map.Segments.Count, "refused roads leave the map unchanged");
            Assert.AreEqual(2, map.Nodes.Count);
        }

        [Test]
        public void PreviewingDoesNotChangeTheMap()
        {
            EditableMap map = Cross();
            string before = map.Serialize();
            Assert.IsNull(map.TryAdd(P(200, 0), P(200, 200), 2, 40, false));
            Assert.AreEqual(before, map.Serialize());
        }

        [Test]
        public void BulldozingARoadRemovesItAndAnyPointLeftUnused()
        {
            EditableMap map = Cross();
            Assert.IsTrue(map.RemoveNear(P(100, 2)));
            Assert.AreEqual(3, map.Segments.Count);
            Assert.AreEqual(4, map.Nodes.Count);
            Assert.IsFalse(map.RemoveNear(P(500, 500)));
            map.ToWorld();
        }

        [Test]
        public void SavesAndLoads()
        {
            EditableMap map = Cross(4, 55);
            EditableMap loaded = EditableMap.Parse(map.Serialize());
            Assert.AreEqual(map.Serialize(), loaded.Serialize());
            Assert.AreEqual(0, EditableMap.Parse("nonsense").Segments.Count);
            Assert.AreEqual(0, EditableMap.Parse("").Segments.Count);
        }

        [Test]
        public void ACurveIsPartOfACircleThroughThePointGiven()
        {
            var map = new EditableMap();
            // Half a circle centered on (100, 100): from the south-west, round by the south-east, to the north-east.
            Assert.IsNull(map.TryAdd(P(0, 0), P(200, 200), 2, 40, true, P(200, 0)));
            Assert.AreEqual(1, map.Segments.Count);
            Assert.IsTrue(map.Segments[0].Curved);
            World world = map.ToWorld();
            double radius = Math.Sqrt(2) * 100, furthest = 0;
            foreach (Lane lane in world.Lanes.Where(l => l.Kind == LaneKind.Road))
            {
                for (double d = 0; d <= lane.Length; d += 5)
                {
                    PathPose at = lane.Path.At(d);
                    // Each lane keeps half a lane's width from the middle of the road, all the way round.
                    Assert.AreEqual(radius, Geo.Hypot(at.X - 100, at.Y - 100), NetworkBuilder.LaneW / 2 + 0.3);
                    furthest = Math.Max(furthest, (at.X - at.Y) / Math.Sqrt(2));
                }
            }
            Assert.Greater(furthest, 130, "the road should reach the point it was pulled through");
        }

        [Test]
        public void APointOnTheLineJustMakesAStraightRoad()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(0, 0), P(200, 0), 2, 40, true, P(100, 0.3)));
            Assert.IsFalse(map.Segments[0].Curved);
        }

        [Test]
        public void ACurveThatCrossesARoadMakesAnIntersectionAndStaysCurved()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-250, 60), P(250, 60), 2, 40, true));
            Assert.IsNull(map.TryAdd(P(-200, -150), P(200, -150), 2, 40, true, P(0, 150))); // an arch that crosses the road twice
            Assert.AreEqual(6, map.Nodes.Count, "four road ends and the two places they cross");
            Assert.AreEqual(6, map.Segments.Count);
            Assert.AreEqual(3, map.Segments.Count(s => s.Curved));
            World world = map.ToWorld();
            Assert.AreEqual(2, world.Nodes.Count(n => n.Arms.Count == 4));
        }

        [Test]
        public void DrawingFromTheMiddleOfACurveSplitsItIntoTwoCurves()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(0, 0), P(300, 300), 2, 25, true, P(300, 0)));
            Vec onCurve = EditableMap.CurvePoint(P(0, 0), P(300, 0), P(300, 300), 0.5);
            Assert.IsNull(map.TryAdd(onCurve, P(onCurve.X + 120, onCurve.Y - 120), 2, 25, true));
            Assert.AreEqual(3, map.Segments.Count);
            Assert.AreEqual(2, map.Segments.Count(s => s.Curved));
            Assert.AreEqual(1, map.ToWorld().Nodes.Count(n => n.Arms.Count == 3));
            // Both halves still lie on the circle the whole curve was drawn on.
            foreach (EditSegment s in map.Segments.Where(s => s.Curved))
            {
                foreach (Vec pt in map.Trace(s)) Assert.AreEqual(150 * Math.Sqrt(2), Geo.Hypot(pt.X - 150, pt.Y - 150), 0.5);
            }
        }

        [Test]
        public void RefusesACurveThatIsTooTight()
        {
            var map = new EditableMap();
            StringAssert.StartsWith("That curve is too tight", map.TryAdd(P(0, 0), P(40, 0), 2, 25, true, P(20, 20)));
            Assert.AreEqual(0, map.Segments.Count);
        }

        [Test]
        public void RefusesACurveThatGoesNearlyAllTheWayRound()
        {
            var map = new EditableMap();
            Assert.IsNotNull(map.TryAdd(P(0, 0), P(50, 0), 2, 25, true, P(25, 200)));
            Assert.AreEqual(0, map.Segments.Count);
        }

        [Test]
        public void SavesAndLoadsCurves()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(0, 0), P(200, 200), 4, 55, true, P(200, 0)));
            EditableMap loaded = EditableMap.Parse(map.Serialize());
            Assert.AreEqual(map.Serialize(), loaded.Serialize());
            Assert.IsTrue(loaded.Segments[0].Curved);
        }

        [Test]
        public void StillLoadsACurveSavedBeforeCurvesBecameRound()
        {
            // The older kind of curve bent toward a corner point, here (200, 0), and passed halfway to it.
            EditableMap loaded = EditableMap.Parse("0.0,0.0;200.0,200.0;|0,1,4,55,200.0,0.0;");
            Assert.AreEqual(1, loaded.Segments.Count);
            Assert.IsTrue(loaded.Segments[0].Curved);
            Assert.AreEqual(150, loaded.Segments[0].Mid.X, 0.01);
            Assert.AreEqual(50, loaded.Segments[0].Mid.Y, 0.01);
        }

        /// <summary>A drawn map made mostly of curves: a winding main road, a loop off it, and a curved one-way cut-through.</summary>
        public static EditableMap CurvyTown()
        {
            var map = new EditableMap();
            Action<Vec, Vec, int, int, Vec?> add = (p, q, lanes, mph, c) => Assert.IsNull(map.TryAdd(p, q, lanes, mph, true, c), "from " + p.X + "," + p.Y + " to " + q.X + "," + q.Y);
            // The main road winds across the map in two bends.
            Vec west = P(-350, -80), middle = P(-60, 40), east = P(350, -40);
            Vec bendOne = P(-200, 80), bendTwo = P(130, -60);
            add(west, middle, 4, 40, bendOne);
            add(middle, east, 4, 40, bendTwo);
            // A street loops north from the middle of it and comes back down further east.
            Vec top = P(60, 300), corner = P(300, 120), loopBend = P(230, 265);
            add(middle, top, 2, 25, P(40, 150));
            add(top, corner, 2, 25, loopBend);
            add(corner, EditableMap.CurvePoint(middle, bendTwo, east, 0.7), 2, 25, null);
            // A curved road comes in from the south-west and joins the first bend.
            add(P(-250, -300), EditableMap.CurvePoint(west, bendOne, middle, 0.45), 2, 40, P(-165, -125));
            // A one-way street leaves the loop, crosses the main road and runs off the map to the south.
            add(EditableMap.CurvePoint(top, loopBend, corner, 0.45), P(140, -300), 1, 25, P(115, 0));
            return map;
        }

        [Test]
        public void ACurvyTownBuildsAndCarriesTraffic()
        {
            EditableMap map = CurvyTown();
            Assert.Greater(map.Segments.Count(s => s.Curved), 6);
            World world = map.ToWorld();
            Assert.GreaterOrEqual(world.Nodes.Count(n => n.Controlled), 4);
            var sim = new Simulation(world, 4);
            sim.ArrivalsPerMinute = 5;
            Action obey = () =>
            {
                foreach (Car c in sim.Cars) c.Drv.Compliance = 1;
            };
            Grid.Run(sim, 300, obey);
            int leftByHalfway = sim.Left;
            Grid.Run(sim, 300, obey);
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(leftByHalfway, 30);
            Assert.Greater(sim.Left - leftByHalfway, 30);
        }

        // ---------------------------------------------------------------- road types

        private static RoadType T(string id)
        {
            return RoadType.ById(id);
        }

        [TestCase("a4", 0)]
        [TestCase("a4p", 0)]
        [TestCase("a4", 90)]
        public void ATwoWayRoadChangesWidthAtOnePlaceOnBothSides(string wide, int turn)
        {
            // A street that carries on as an avenue, straight on or round a corner. Toward the street the avenue's outer lane
            // ended 70 m short of it, and away from it the outer lane began at the corner: the player sent a picture of it
            // and asked "why is it doing this?? the weird different merges for each lane".
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(turn == 0 ? P(-300, 0) : P(0, -300), P(0, 0), T("s2"), true));
            Assert.IsNull(map.TryAdd(P(0, 0), P(400, 0), T(wide), true));
            World world = map.ToWorld();
            double ends = double.NaN, starts = double.NaN, innerEnds = double.NaN, innerStarts = double.NaN;
            foreach (Lane lane in world.Lanes)
            {
                if (lane.Kind != LaneKind.Road || lane.SpeedLimit < 15) continue;
                PathPose first = lane.Path.At(0), last = lane.Path.At(lane.Length);
                bool toStreet = last.X < first.X;
                if (lane.Slot == 1 && toStreet) ends = last.X;
                if (lane.Slot == 1 && !toStreet) starts = first.X;
                if (lane.Slot == 0 && toStreet) innerEnds = last.X;
                if (lane.Slot == 0 && !toStreet) innerStarts = first.X;
            }
            TestContext.WriteLine("ACC width: the outer lane toward the street ends at " + ends.ToString("0.0") + " m, the outer lane away from it starts at " + starts.ToString("0.0")
                + "; the inner lanes at " + innerEnds.ToString("0.0") + " and " + innerStarts.ToString("0.0"));
            // The outer lanes end and begin at the same place, some 70 m out, and the inner lanes run right to the corner.
            Assert.AreEqual(ends, starts, 3, "the two sides change width at different places");
            Assert.Greater(starts, 55);
            Assert.Less(starts, 85);
            Assert.Less(innerEnds, 30);
            Assert.Less(innerStarts, 30);
            // And traffic runs through it.
            var sim = new Simulation(world, 4) { ArrivalsPerMinute = 10 };
            for (int i = 0; i < 30 * 240; i++) sim.Step();
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(sim.Left, 40);
        }

        [Test]
        public void EveryRoadTypeBuildsWithItsLanesCenteredOnTheLineDrawn()
        {
            foreach (RoadType type in RoadType.All)
            {
                var map = new EditableMap();
                Assert.IsNull(map.TryAdd(P(-150, 0), P(150, 0), type, true), type.Name);
                World world = map.ToWorld();
                var lanes = world.Lanes.Where(l => l.Kind == LaneKind.Road).ToList();
                Assert.AreEqual(type.Lanes, lanes.Count, type.Name);
                // Eastbound lanes lie south of the line and westbound lanes north, or all around it when one-way.
                double lowest = lanes.Min(l => l.Path.At(l.Length / 2).Y), highest = lanes.Max(l => l.Path.At(l.Length / 2).Y);
                Assert.AreEqual(0, (lowest + highest) / 2, 0.01, type.Name + " is not centered");
                Assert.AreEqual(type.Width - NetworkBuilder.LaneW, highest - lowest, 0.01, type.Name + " is not as wide as it says");
                Assert.AreEqual(type.OneWay ? 0 : type.Backward, lanes.Count(l => Math.Cos(l.Path.At(l.Length / 2).H) < 0), type.Name);
                Assert.AreEqual(type.Median > 0 && !type.OneWay ? 1 : 0, world.Medians.Count, type.Name);
            }
        }

        [Test]
        public void CostIsLengthTimesThePriceOfEachRoad()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(0, 0), P(200, 0), T("a4"), true));
            Assert.IsNull(map.TryAdd(P(200, 0), P(200, 100), T("s2"), true));
            Assert.AreEqual(200 * 6 + 100 * 2, map.Cost(), 0.5);
            double length;
            Assert.AreEqual(300, EditableMap.CostOf(P(0, 0), P(0, 100), T("h1"), null, out length), 0.5);
            Assert.AreEqual(100, length, 0.01);
        }

        [Test]
        public void AFastRoadNeedsAWiderCurveThanASlowOne()
        {
            // A quarter circle of radius 40 m: fine for a street, too tight for a highway.
            var map = new EditableMap();
            Vec mid = P(40 - 40 * Math.Cos(Math.PI / 4), 40 * Math.Sin(Math.PI / 4));
            Assert.IsNull(map.TryAdd(P(0, 0), P(40, 40), T("s2"), false, mid));
            Assert.IsNotNull(map.TryAdd(P(0, 0), P(40, 40), T("h2"), false, mid));
        }

        [Test]
        public void SavesAndLoadsRoadTypesAndStillLoadsPlainRoads()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(0, 0), P(200, 0), T("a4"), true));
            Assert.IsNull(map.TryAdd(P(200, 0), P(300, 200), T("h3"), true, P(290, 80)));
            Assert.IsNull(map.TryAdd(P(0, 0), P(0, 200), 2, 25, true));
            EditableMap loaded = EditableMap.Parse(map.Serialize());
            Assert.AreEqual(map.Serialize(), loaded.Serialize());
            Assert.AreEqual("a4", loaded.Segments[0].Type.Id);
            Assert.AreEqual(3, loaded.Segments[1].Type.Forward);
            Assert.IsTrue(loaded.Segments[1].Curved);
            Assert.AreEqual(25, loaded.Segments[2].Mph);
        }

        /// <summary>A town drawn with the listed road types: a divided avenue, streets, a one-way pair and a curved highway.</summary>
        public static EditableMap TypedTown()
        {
            var map = new EditableMap();
            Action<Vec, Vec, string, Vec?> add = (p, q, id, via) => Assert.IsNull(map.TryAdd(p, q, T(id), true, via), id + " from " + p.X + "," + p.Y + " to " + q.X + "," + q.Y);
            add(P(-380, 0), P(380, 0), "a4", null);             // a wide divided avenue across the middle
            add(P(-200, -280), P(-200, 280), "a2", null);       // a divided avenue crossing it
            add(P(120, -280), P(120, 280), "s2", null);         // a street crossing it
            add(P(-200, 160), P(120, 160), "s2", null);         // a street joining the two, north of the avenue
            add(P(120, -160), P(-200, -160), "a1x2", null);     // two lanes one-way, westbound, south of it
            add(P(-380, 250), P(-200, 280), "h2", P(-290, 285)); // a curved one-way highway arriving from the north-west
            add(P(120, 280), P(380, 200), "s1", P(260, 270));   // a one-way street curving away to the east
            return map;
        }

        [TestCase(2u)]
        [TestCase(7u)]
        public void TrafficRunsOnATownOfEveryKindOfRoad(uint seed)
        {
            EditableMap map = TypedTown();
            World world = map.ToWorld();
            Assert.GreaterOrEqual(world.Nodes.Count(n => n.Controlled), 5);
            Assert.GreaterOrEqual(world.Medians.Count, 2, "the avenues should have medians");
            foreach (Lane lane in world.Lanes)
            {
                // (A lane that ends before the junction, where its road narrows, hands its traffic to the lane beside it.)
                if (lane.Kind != LaneKind.Road || lane.IsExit || lane.MergeSide != 0) continue;
                Assert.IsTrue(lane.Connectors != null && lane.Connectors.Any(c => c >= 0), "lane " + lane.Id + " leads nowhere");
            }
            var sim = new Simulation(world, seed);
            sim.ArrivalsPerMinute = 5;
            Action obey = () =>
            {
                foreach (Car c in sim.Cars) c.Drv.Compliance = 1;
            };
            Grid.Run(sim, 300, obey);
            int leftByHalfway = sim.Left;
            Grid.Run(sim, 300, obey);
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(leftByHalfway, 40);
            Assert.Greater(sim.Left - leftByHalfway, 40);
        }

        // ---------------------------------------------------------------- merges and exits

        /// <summary>A two-lane highway running east, with a ramp curving in from the south-west and another peeling off to the south-east.</summary>
        public static EditableMap HighwayWithRamps(string road = "h2", string ramp = "h1")
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-420, 0), P(420, 0), T(road), true));
            // The on-ramp arrives almost alongside; the off-ramp leaves the same way.
            Assert.IsNull(map.TryAdd(P(-380, -150), P(-150, 0), T(ramp), true, P(-250, -45)), "on-ramp");
            Assert.IsNull(map.TryAdd(P(150, 0), P(380, -150), T(ramp), true, P(250, -45)), "off-ramp");
            return map;
        }

        [Test]
        public void AOneWayRoadJoiningAlongsideMakesAMergeNotAnIntersection()
        {
            World world = HighwayWithRamps().ToWorld();
            Assert.AreEqual(0, world.Nodes.Count(n => n.Controlled), "a merge has no lights or stop signs");
            Assert.AreEqual(2, world.Nodes.Count(n => n.Arms.Count == 3));
            // Past the merge the highway has the two lanes it was drawn with, and no more: the game adds no lane the
            // player did not ask for. (It used to add one for 150 m, and the player took that for the game building
            // two lanes when one was picked.) The ramp's traffic moves into the outside lane, giving way.
            Node merge = world.Nodes.First(n => n.Arms.Count == 3 && n.Pos.X < 0);
            var leaving = world.Lanes.Where(l => l.Kind == LaneKind.Road && Math.Abs(l.Path.At(0).X - (merge.Pos.X + NetworkBuilder.FreeRadius)) < 1.5 && Math.Abs(l.Path.At(0).Y) < 12).ToList();
            Assert.AreEqual(2, leaving.Count, "the two through lanes, and nothing added");
            Lane outside = leaving.OrderBy(l => l.Path.At(0).Y).First();
            Assert.AreEqual(2, outside.Preds.Count, "the outside lane is fed by the lane behind it and by the ramp");
            Lane rampConn = outside.Preds.Select(c => world.Lanes[c]).Single(c => world.Lanes[c.From].Path.At(0).Y < -50);
            Assert.IsTrue(rampConn.GiveWay, "the ramp gives way");
            // The ramp comes in beside the highway's lanes, not into the middle of them.
            Lane ramp = world.Lanes[rampConn.From];
            PathPose end = ramp.Path.At(ramp.Length);
            // It is on a circle that brings it round into the outside lane by the far side of the junction, so it arrives
            // to the right of that lane and still turning toward it. (It used to arrive a whole lane out and almost
            // alongside, and traffic swerved the rest of the way.)
            Assert.Less(end.Y, outside.Path.At(0).Y - 1.5, "the ramp arrives to the right of the outside lane");
            Assert.Less(Math.Abs(end.H), 0.8, "heading in, but not across");
            Assert.Greater(rampConn.Path.TightestTurn(), 14, "and the way across is a curve a car takes without swerving");
        }

        [Test]
        public void TrafficMergesInAndExitsWithoutCrashing()
        {
            foreach (string road in new[] { "h2", "h3", "a4" })
            {
                var sim = new Simulation(HighwayWithRamps(road).ToWorld(), 5);
                sim.ArrivalsPerMinute = 7;
                var seenOnOffRamp = new System.Collections.Generic.HashSet<int>();
                Action watch = () =>
                {
                    foreach (Car c in sim.Cars)
                    {
                        c.Drv.Compliance = 1;
                        if (c.X > 260 && c.Y < -40) seenOnOffRamp.Add(c.Id);
                    }
                };
                Grid.Run(sim, 300, watch);
                int leftByHalfway = sim.Left;
                Grid.Run(sim, 300, watch);
                Assert.AreEqual(0, sim.Crashes, road);
                Assert.Greater(leftByHalfway, 60, road);
                Assert.Greater(sim.Left - leftByHalfway, 60, road);
                Assert.Greater(seenOnOffRamp.Count, 8, road + ": some traffic should take the exit");
            }
        }

        [Test]
        public void ARoadRunningInAgainstTheFlowIsRefusedAndATwoWayRoadCannotMerge()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-420, 0), P(420, 0), T("h2"), true));
            // Running in against the traffic.
            Assert.IsNotNull(map.TryAdd(P(380, -150), P(150, 0), T("h1"), true, P(250, -45)));
            // A two-way road cannot merge at all.
            Assert.IsNotNull(map.TryAdd(P(-380, -150), P(-150, 0), T("s2"), true, P(-250, -45)));
            Assert.AreEqual(1, map.Segments.Count);
        }

        [Test]
        public void ARoadCanJoinFromTheLeftAndItsTrafficGivesWay()
        {
            // An eastbound highway, and a one-lane road that comes down from the north to join it on its left.
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-420, 0), P(420, 0), T("h2"), true));
            Assert.IsNull(map.TryAdd(P(-380, 150), P(-150, 0), T("h1"), true, P(-250, 45)));
            Assert.AreEqual(0, map.Faults().Count);
            World world = map.ToWorld();
            Assert.AreEqual(0, world.Nodes.Count(n => n.Controlled), "no light: the roads just come together");
            Node join = world.Nodes.Single(n => n.Arms.Count == 3);
            var paths = world.Lanes.Where(l => l.Kind == LaneKind.Connector && l.Node == join.Id).ToList();
            Assert.AreEqual(3, paths.Count);
            Lane fromSide = paths.Single(c => world.Lanes[c.From].Path.At(0).Y > 50);
            Assert.IsTrue(fromSide.GiveWay, "the road joining gives way");
            Assert.AreEqual(0, paths.Count(c => c != fromSide && c.GiveWay), "and the highway does not");
            Lane leftLane = world.Lanes.Where(l => l.Kind == LaneKind.Road && l.Path.At(0).X > join.Pos.X && l.Preds.Count > 0).OrderByDescending(l => l.Path.At(0).Y).First();
            Assert.AreEqual(leftLane.Id, fromSide.Next, "it comes into the left lane, the one on its own side");

            var sim = new Simulation(world, 2);
            sim.ArrivalsPerMinute = 26;
            Grid.Run(sim, 420);
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(sim.Left, 80);
        }

        [Test]
        public void ASteepJoinIsStillAnIntersection()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-300, 0), P(300, 0), T("a4"), true));
            Assert.IsNull(map.TryAdd(P(0, -250), P(0, 0), T("s1"), true));
            Assert.AreEqual(1, map.ToWorld().Nodes.Count(n => n.Controlled));
        }

        // ---------------------------------------------------------------- roundabouts

        /// <summary>Two streets crossing, with a roundabout dropped on the crossing.</summary>
        public static EditableMap CrossroadsRoundabout(string road = "s2", double radius = 28)
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-300, 0), P(300, 0), T(road), true));
            Assert.IsNull(map.TryAdd(P(0, -300), P(0, 300), T(road), true));
            Assert.IsNull(map.TryAddRoundabout(P(0, 0), radius, T(road), true));
            return map;
        }

        [Test]
        public void ARoundaboutCutsTheRoadsThatCrossItAndJoinsThemToARing()
        {
            EditableMap map = CrossroadsRoundabout();
            Assert.AreEqual(4, map.Segments.Count(s => s.Ring));
            Assert.AreEqual(4, map.Segments.Count(s => !s.Ring), "the four roads outside; the crossing inside is gone");
            foreach (EditSegment s in map.Segments.Where(s => s.Ring))
            {
                Assert.IsTrue(s.Type.OneWay);
                // Counter-clockwise, as traffic that drives on the right goes round.
                Vec a = map.Nodes[s.A], b = map.Nodes[s.B];
                Assert.Greater(a.X * b.Y - a.Y * b.X, 0);
                foreach (Vec pt in map.Trace(s)) Assert.AreEqual(28, Geo.Hypot(pt.X, pt.Y), 0.05);
            }
            World world = map.ToWorld();
            Assert.AreEqual(0, world.Nodes.Count(n => n.Controlled), "no lights or stop signs on a roundabout");
            Assert.AreEqual(4, world.Nodes.Count(n => n.Arms.Count == 3));
            EditableMap loaded = EditableMap.Parse(map.Serialize());
            Assert.AreEqual(map.Serialize(), loaded.Serialize());
            Assert.AreEqual(4, loaded.Segments.Count(s => s.Ring));
        }

        [Test]
        public void ARoundaboutOnOpenGroundIsAClosedRingARoadCanJoinLater()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAddRoundabout(P(0, 0), 40, T("a2"), true));
            Assert.GreaterOrEqual(map.Segments.Count, 3);
            Assert.IsTrue(map.Segments.All(s => s.Ring));
            Assert.IsNull(map.TryAdd(P(300, 0), P(40, 0), T("a2"), true));
            Assert.AreEqual(1, map.Segments.Count(s => !s.Ring));
            Assert.AreEqual(0, map.ToWorld().Nodes.Count(n => n.Controlled));
            Assert.IsNotNull(map.TryAddRoundabout(P(0, 0), 5, T("s2"), false), "too small");
            Assert.IsNotNull(map.TryAddRoundabout(P(30, 30), 40, T("s2"), false), "on top of another");
        }

        [TestCase("s2", 28.0)]
        [TestCase("a2", 40.0)]
        [TestCase("a4", 45.0)]
        public void TrafficGoesRoundARoundaboutGivingWayToThoseOnIt(string road, double radius)
        {
            var sim = new Simulation(CrossroadsRoundabout(road, radius).ToWorld(), 3);
            sim.ArrivalsPerMinute = 5;
            double longestStop = 0;
            var stopped = new System.Collections.Generic.Dictionary<int, double>();
            Action watch = () =>
            {
                foreach (Car c in sim.Cars)
                {
                    c.Drv.Compliance = 1;
                    double t;
                    stopped.TryGetValue(c.Id, out t);
                    t = c.V < 0.1 ? t + Simulation.Dt : 0;
                    stopped[c.Id] = t;
                    longestStop = Math.Max(longestStop, t);
                }
            };
            Grid.Run(sim, 300, watch);
            int leftByHalfway = sim.Left;
            Grid.Run(sim, 300, watch);
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(leftByHalfway, 40);
            Assert.Greater(sim.Left - leftByHalfway, 40);
            // Four avenues into one lane of ring is a busy roundabout: waits of a minute and a half to two minutes
            // come and go with the luck of the arrivals (106 to 127 s over three runs, with or without drivers keeping right).
            Assert.Less(longestStop, 150, "a vehicle sat still for two and a half minutes");
        }

        // ---------------------------------------------------------------- bridges and tunnels

        /// <summary>An avenue running east-west, with a street carried over it on a bridge and another taken under it in a tunnel.</summary>
        public static EditableMap OverAndUnder()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-350, 0), P(350, 0), T("a4"), true));
            Assert.IsNull(map.TryAdd(P(-150, -200), P(-150, 200), T("s2"), true, null, 1), "bridge");
            Assert.IsNull(map.TryAdd(P(150, -200), P(150, 200), T("s2"), true, null, -1), "tunnel");
            return map;
        }

        [Test]
        public void ABridgeOrTunnelCrossesARoadWithoutMeetingIt()
        {
            EditableMap map = OverAndUnder();
            Assert.AreEqual(3, map.Segments.Count, "nothing was cut");
            World world = map.ToWorld();
            Assert.AreEqual(0, world.Nodes.Count(n => n.Arms.Count > 2), "no intersections");
            Lane up = world.Lanes.First(l => l.Kind == LaneKind.Road && l.Peak > 0), down = world.Lanes.First(l => l.Kind == LaneKind.Road && l.Peak < 0);
            Assert.AreEqual(5, up.HeightAt(up.Length / 2), 0.01);
            Assert.AreEqual(-5, down.HeightAt(down.Length / 2), 0.01);
            Assert.AreEqual(0, up.HeightAt(0), 0.01);
            Assert.AreEqual(5, up.HeightAt(45), 0.01, "level after a 40 m ramp");
            Assert.IsTrue(world.Surfaces.Any(s => s.Heights != null && s.Heights.Max() > 4.9));
            Assert.IsTrue(world.Surfaces.Any(s => s.Heights != null && s.Heights.Min() < -4.9));
            EditableMap loaded = EditableMap.Parse(map.Serialize());
            Assert.AreEqual(map.Serialize(), loaded.Serialize());
            Assert.AreEqual(1, loaded.Segments.Count(s => s.Level == 1));
            Assert.AreEqual(1, loaded.Segments.Count(s => s.Level == -1));
        }

        [Test]
        public void HeightHasRules()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-350, 0), P(350, 0), T("a4"), true));
            // Too short to get up and down again.
            StringAssert.StartsWith("Too short to climb", map.TryAdd(P(0, -40), P(0, 40), T("s2"), true, null, 1));
            // Crossing while still on the ramp, too near the ground.
            StringAssert.StartsWith("Not enough room", map.TryAdd(P(0, -10), P(0, 200), T("s2"), true, null, 1));
            // A higher bridge needs a longer run.
            Assert.IsNotNull(map.TryAdd(P(0, -100), P(0, 100), T("s2"), true, null, 3));
            Assert.IsNull(map.TryAdd(P(0, -130), P(0, 130), T("s2"), true, null, 3));
            // Nothing may join a bridge part-way along.
            StringAssert.Contains("only join a bridge or tunnel at its ends", map.TryAdd(P(200, 60), P(0, 60), T("s2"), true));
            // A second bridge over the same spot must be a level higher or lower than the first.
            Assert.IsNotNull(map.TryAdd(P(-130, 10), P(130, 10), T("s2"), true, null, 3));
            Assert.IsNull(map.TryAdd(P(-130, 10), P(130, 10), T("s2"), false, null, 2));
            // A bridge costs more than the same road on the ground, and a tunnel more again.
            double length;
            Assert.AreEqual(2 * 200 * 2, EditableMap.CostOf(P(0, 0), P(0, 200), T("s2"), null, out length, 1), 0.5);
            Assert.AreEqual(3 * 200 * 2, EditableMap.CostOf(P(0, 0), P(0, 200), T("s2"), null, out length, -1), 0.5);
        }

        [Test]
        public void TrafficPassesOverAndUnderWithoutCrashing()
        {
            var sim = new Simulation(OverAndUnder().ToWorld(), 4);
            sim.ArrivalsPerMinute = 6;
            bool sawOver = false, sawUnder = false;
            Action watch = () =>
            {
                foreach (Car c in sim.Cars)
                {
                    c.Drv.Compliance = 1;
                    if (c.Height > 4) sawOver = true;
                    if (c.Height < -4) sawUnder = true;
                }
            };
            Grid.Run(sim, 300, watch);
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(sim.Left, 80);
            Assert.IsTrue(sawOver && sawUnder);
        }

        // ---------------------------------------------------------------- routes

        [Test]
        public void RoutesKnowWhichEdgesOfTheMapCanReachWhichOthers()
        {
            // A highway running east with an exit but no way on: the side road can be reached, but nothing can come from it.
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-420, 0), P(420, 0), T("h2"), true));
            Assert.IsNull(map.TryAdd(P(150, 0), P(380, -150), T("h1"), true, P(250, -45)));
            World world = map.ToWorld();
            int west = world.Nodes.First(n => n.Terminal && n.Pos.X < -400).Id, east = world.Nodes.First(n => n.Terminal && n.Pos.X > 400).Id, side = world.Nodes.First(n => n.Terminal && n.Pos.Y < -100).Id;
            var routes = new Routes(world);
            Assert.IsTrue(routes.Connected(west, east));
            Assert.IsTrue(routes.Connected(west, side));
            Assert.IsFalse(routes.Connected(east, west), "the highway is one-way");
            Assert.IsFalse(routes.Connected(side, east), "the ramp only leads away");
            Assert.AreEqual(840 / 29.1, routes.Best(west, east), 1.5, "seconds along the highway at 65 mph");
        }

        [TestCase(1u)]
        [TestCase(2u)]
        public void DriversWithSomewhereToGoGetThere(uint seed)
        {
            var sim = new Simulation(TypedTown().ToWorld(), seed);
            sim.UseRoutes = true;
            sim.ArrivalsPerMinute = 5;
            Action obey = () =>
            {
                foreach (Car c in sim.Cars) c.Drv.Compliance = 1;
            };
            Grid.Run(sim, 600, obey);
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(sim.Arrived, 150);
            // A few miss a turn they could not get over for in time, and on this map of one-way roads cannot get back.
            Assert.Less(sim.Strays, sim.Arrived / 8, "nearly everyone should leave where they meant to");
            Assert.Greater(sim.TripSeconds, sim.TripIdeal, "a real drive is never quicker than an empty road");
        }

        [Test]
        public void TrafficFollowsTheDemandItIsGiven()
        {
            World world = CrossroadsRoundabout().ToWorld();
            int west = world.Nodes.First(n => n.Terminal && n.Pos.X < -200).Id, north = world.Nodes.First(n => n.Terminal && n.Pos.Y > 200).Id;
            var sim = new Simulation(world, 6);
            sim.UseRoutes = true;
            sim.Demand.Add(new Trip { From = west, To = north, Weight = 1 });
            sim.ArrivalsPerMinute = 8;
            int elsewhere = 0;
            Action watch = () =>
            {
                foreach (Car c in sim.Cars) if (c.Dest != north) elsewhere++;
            };
            Grid.Run(sim, 240, watch);
            Assert.AreEqual(0, elsewhere, "only the west to north trip was asked for");
            Assert.Greater(sim.Arrived, 15);
            Assert.AreEqual(0, sim.Strays);
        }

        [Test]
        public void ARoadCanBeReplacedWithAnotherKind()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-200, 0), P(200, 0), T("s2"), true));
            Assert.IsNull(map.TryAdd(P(0, -200), P(0, 0), T("s2"), true));
            double before = map.Cost();
            // Widen the western half of the main road into an avenue with two lanes each way.
            Assert.IsNull(map.TryReplace(P(-100, 0), T("a4"), true));
            Assert.AreEqual(1, map.Segments.Count(s => s.Type.Id == "a4"));
            Assert.AreEqual(before + 200 * (6 - 2), map.Cost(), 0.5);
            Assert.AreEqual(4, map.ToWorld().Lanes.Count(l => l.Kind == LaneKind.Road && l.SpeedLimit > 15));
            Assert.IsNotNull(map.TryReplace(P(-100, 0), T("a4"), true), "already that kind");
            Assert.IsNotNull(map.TryReplace(P(300, 300), T("a4"), true), "no road there");
            // A tight curve cannot become a highway.
            Assert.IsNull(map.TryAdd(P(200, 0), P(240, 40), T("s2"), true, P(228.3, 11.7)));
            Assert.IsNotNull(map.TryReplace(P(228, 12), T("h2"), true));
        }

        // ---------------------------------------------------------------- flowing curves, moving, reshaping

        private static double Heading(Vec from, Vec to)
        {
            return Math.Atan2(to.Y - from.Y, to.X - from.X);
        }

        private static double Apart(double a, double b)
        {
            return Math.Abs(Math.Atan2(Math.Sin(a - b), Math.Cos(a - b)));
        }

        [Test]
        public void ABendLeavesTheWayItIsPointedAndArrivesWhereItSays()
        {
            // Setting off east and ending up to the north-east: a quarter of a circle of radius 100, turning left.
            Vec via;
            Assert.IsTrue(EditableMap.Bend(P(0, 0), 0, P(100, 100), out via));
            Assert.AreEqual(70.71, via.X, 0.01);
            Assert.AreEqual(29.29, via.Y, 0.01);
            Assert.AreEqual(100, EditableMap.CurveRadius(P(0, 0), via, P(100, 100)), 0.01);
            Assert.AreEqual(Math.PI / 2, EditableMap.BendArrives(P(0, 0), 0, P(100, 100)), 1e-9);

            // Whatever the direction and wherever the end, the curve sets off the way it was pointed.
            var rng = new Random(5);
            for (int i = 0; i < 200; i++)
            {
                Vec from = P(rng.NextDouble() * 400 - 200, rng.NextDouble() * 400 - 200), to = P(rng.NextDouble() * 400 - 200, rng.NextDouble() * 400 - 200);
                double heading = rng.NextDouble() * 2 * Math.PI;
                if (Apart(Heading(from, to), heading) > 2 || !EditableMap.Bend(from, heading, to, out via)) continue;
                Vec[] trace = EditableMap.Trace(from, to, true, via, 400);
                Assert.Less(Apart(Heading(trace[0], trace[1]), heading), 0.02, "sets off as pointed");
                Assert.Less(Apart(Heading(trace[399], trace[400]), EditableMap.BendArrives(from, heading, to)), 0.02, "arrives as promised");
            }

            Assert.IsFalse(EditableMap.Bend(P(0, 0), 0, P(100, 0), out via), "dead ahead is a straight road");
            Assert.IsFalse(EditableMap.Bend(P(0, 0), 0, P(-100, 0), out via), "dead behind cannot be reached");
        }

        [Test]
        public void CurvesDrawnOneAfterAnotherFlowWithoutACorner()
        {
            // A road that sets off east and winds its way north-east, each piece carrying on from the last.
            var map = new EditableMap();
            Vec at = P(-250, -150);
            double heading = 0;
            foreach (Vec next in new[] { P(-130, -110), P(-40, -10), P(90, 20), P(170, 120), P(260, 150) })
            {
                Vec via;
                bool curved = EditableMap.Bend(at, heading, next, out via);
                Assert.IsNull(map.TryAdd(at, next, T("s2"), true, curved ? via : (Vec?)null));
                heading = EditableMap.BendArrives(at, heading, next);
                at = next;
            }
            Assert.AreEqual(5, map.Segments.Count);
            Assert.AreEqual(5, map.Segments.Count(s => s.Curved));
            // Where one piece meets the next they point the same way.
            for (int i = 0; i + 1 < map.Segments.Count; i++)
            {
                Vec[] a = map.Trace(map.Segments[i]), b = map.Trace(map.Segments[i + 1]);
                Assert.Less(Apart(Heading(a[a.Length - 2], a[a.Length - 1]), Heading(b[0], b[1])), 0.12, "pieces " + i + " and " + (i + 1));
            }
            // The end of the road knows which way it is going, so the next piece can carry on from it.
            double flow;
            Assert.IsTrue(map.FlowAt(P(262, 151), out flow));
            Assert.Less(Apart(flow, heading), 0.06);
            Assert.IsFalse(map.FlowAt(P(-40, -10), out flow), "two roads meet there, so there is no one way on");
            Assert.IsFalse(map.FlowAt(P(0, 200), out flow), "open ground");

            var sim = new Simulation(map.ToWorld(), 3);
            sim.ArrivalsPerMinute = 8;
            Grid.Run(sim, 240);
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(sim.Left, 15);
        }

        [Test]
        public void ARoadKnowsWhichWayItRunsWhereANewOneStarts()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-200, 0), P(200, 0), T("s2"), true));
            Assert.IsNull(map.TryAdd(P(0, 0), P(0, 200), T("s2"), true));
            Assert.AreEqual(0, map.HeadingsAt(P(300, 300)).Count);
            Assert.AreEqual(2, map.HeadingsAt(P(100, 4)).Count, "both ways along the road");
            Assert.AreEqual(3, map.HeadingsAt(P(2, 2)).Count, "each road at the junction");
            Assert.IsTrue(map.HeadingsAt(P(100, 4)).Any(h => Apart(h, 0) < 0.01));
            Assert.IsTrue(map.HeadingsAt(P(2, 2)).Any(h => Apart(h, Math.PI / 2) < 0.01));
        }

        [Test]
        public void APointCanBeMovedAndItsRoadsFollow()
        {
            EditableMap map = Cross(2, 25);
            int middle = map.NodeAt(P(3, 3), 10);
            Assert.GreaterOrEqual(middle, 0);
            Assert.AreEqual(-1, map.NodeAt(P(80, 80), 10));
            double before = map.Cost();

            Assert.IsNull(map.TryMove(middle, P(40, 30), false), "trying it changes nothing");
            Assert.AreEqual(0, map.Nodes[middle].X, 1e-9);
            Assert.IsNull(map.TryMove(middle, P(40, 30), true));
            Assert.AreEqual(40, map.Nodes[middle].X, 1e-9);
            Assert.AreEqual(4, map.Segments.Count);
            Assert.Greater(map.Cost(), before, "the roads are longer now");
            Assert.AreEqual(1, map.ToWorld().Nodes.Count(n => n.Arms.Count == 4));

            // It cannot be moved so far that a road becomes too short, onto another point, or out of a level's building area.
            Assert.IsNotNull(map.TryMove(middle, P(180, 0), true));
            Assert.IsNotNull(map.TryMove(middle, P(198, 3), true));
            map.Bound = 150;
            Assert.IsNotNull(map.TryMove(middle, P(0, 160), true));
            map.Bound = 0;
            Assert.AreEqual(40, map.Nodes[middle].X, 1e-9, "a refused move leaves everything where it was");
        }

        [Test]
        public void MovingDoesNotJoinOrCrossRoads()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-200, 0), P(200, 0), T("s2"), true));
            Assert.IsNull(map.TryAdd(P(-100, 60), P(100, 160), T("s2"), true));
            int end = map.NodeAt(P(-100, 60), 5);
            Assert.IsNotNull(map.TryMove(end, P(-100, 4), true), "onto the other road");
            Assert.IsNotNull(map.TryMove(end, P(-100, -80), true), "across the other road");
            Assert.IsNull(map.TryMove(end, P(-140, 90), true));
            // Roads that came with a level stay where they are.
            map.AddLocked(P(-200, -150), P(200, -150), T("s2"));
            Assert.IsNotNull(map.TryMove(map.NodeAt(P(200, -150), 5), P(200, -200), true));
        }

        [Test]
        public void ACurveKeepsItsShapeWhenItsEndIsMoved()
        {
            var map = new EditableMap();
            Vec via;
            Assert.IsTrue(EditableMap.Bend(P(0, 0), 0, P(100, 100), out via));
            Assert.IsNull(map.TryAdd(P(0, 0), P(100, 100), T("s2"), true, via));
            double turn = EditableMap.CurveTurn(P(0, 0), via, P(100, 100));
            // Pull the far end out to twice the distance, and round to the north.
            Assert.IsNull(map.TryMove(map.NodeAt(P(100, 100), 5), P(0, 283), true));
            EditSegment s = map.Segments[0];
            Assert.IsTrue(s.Curved);
            Assert.AreEqual(turn, EditableMap.CurveTurn(map.Nodes[s.A], s.Mid, map.Nodes[s.B]), 1e-6, "still a quarter turn");
            Assert.AreEqual(200, EditableMap.CurveRadius(map.Nodes[s.A], s.Mid, map.Nodes[s.B]), 0.5, "twice the size");
        }

        [Test]
        public void ARoadCanBeBentAndStraightenedAgain()
        {
            EditableMap map = Cross(2, 25);
            Vec on;
            int east = map.NearestSegment(P(100, 0), 5, out on);
            Assert.IsFalse(map.Segments[east].Curved);
            Assert.IsNull(map.TryBend(east, P(100, 40), true));
            Assert.IsTrue(map.Segments[east].Curved);
            Vec[] trace = map.Trace(map.Segments[east]);
            Assert.IsTrue(trace.Any(v => Math.Abs(v.X - 100) < 4 && Math.Abs(v.Y - 40) < 1), "it passes through the point it was pulled to");
            Assert.AreEqual(4, map.Segments.Count);
            map.ToWorld();

            Assert.IsNotNull(map.TryBend(east, P(100, 190), true), "too far round, or too tight");
            Assert.IsTrue(map.Segments[east].Curved);
            Assert.IsNull(map.TryBend(east, P(100, 1), true), "pulled back into line it is straight again");
            Assert.IsFalse(map.Segments[east].Curved);

            // Bending one road across another is refused: crossing is what drawing is for.
            Assert.IsNull(map.TryAdd(P(40, 60), P(160, 60), T("s2"), true));
            Assert.IsNotNull(map.TryBend(east, P(100, 90), true));
        }

        // ---------------------------------------------------------------- pieces that make one road

        [Test]
        public void ARoadCanBeDrawnInShortPiecesAndIsStillOneRoad()
        {
            // Nine pieces of about 80 ft each, wandering a little: far shorter than a stretch used to have to be.
            var map = new EditableMap();
            var points = new[] { P(-110, 0), P(-86, 3), P(-62, 2), P(-37, 7), P(-12, 9), P(13, 6), P(37, 9), P(62, 15), P(86, 16), P(110, 22) };
            for (int i = 0; i + 1 < points.Length; i++) Assert.IsNull(map.TryAdd(points[i], points[i + 1], T("s2"), true), "piece " + i);
            Assert.AreEqual(9, map.Segments.Count);
            World world = map.ToWorld();
            Assert.AreEqual(2, world.Nodes.Count, "only its two ends are points of the network");
            Assert.AreEqual(2, world.Lanes.Count(l => l.Kind == LaneKind.Road), "one lane each way, the whole length");
            Assert.Greater(world.Lanes.First(l => l.Kind == LaneKind.Road).Length, 200);
            Assert.AreEqual(0, map.SharpCorners().Count);

            var sim = new Simulation(world, 2);
            sim.ArrivalsPerMinute = 10;
            Grid.Run(sim, 180);
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(sim.Left, 15);
        }

        /// <summary>How near the lanes of a road come to a point, and the tightest any of them turns.</summary>
        private static void Corner(World world, Vec at, out double nearest, out double tightest)
        {
            nearest = double.PositiveInfinity;
            tightest = double.PositiveInfinity;
            foreach (Lane lane in world.Lanes)
            {
                for (double d = 0; d <= lane.Length; d += 1) nearest = Math.Min(nearest, Geo.Hypot(lane.Path.At(d).X - at.X, lane.Path.At(d).Y - at.Y));
                for (double d = 4; d + 4 <= lane.Length; d += 1) tightest = Math.Min(tightest, Geo.Circumradius(lane.Path.At(d - 4).Point, lane.Path.At(d).Point, lane.Path.At(d + 4).Point));
            }
        }

        [Test]
        public void StraightStreetsMeetInACornerOneSquareAcross()
        {
            // Two straight stretches of a street: the corner of a city block. Not a sweeping curve, which the player
            // turned down, and not the 5 m they then had, at which traffic all but stopped: the curve starts one
            // square of the grid (50 ft) before the corner and ends one square after it.
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-150, 0), P(0, 0), T("s2"), true));
            Assert.IsNull(map.TryAdd(P(0, 0), P(0, 150), T("s2"), true));
            World world = map.ToWorld();
            Assert.AreEqual(2, world.Nodes.Count, "still one road, with no junction at the corner");
            double nearest, tightest;
            Corner(world, P(0, 0), out nearest, out tightest);
            Assert.Less(nearest, 6.5, "the road stays close to the corner the player drew");
            Assert.Greater(tightest, 11, "and its lanes turn on a curve traffic takes without crawling");
            Assert.Less(tightest, 19);
            // The radius the simulation slows for is the same: it was once read as a third of it, from the joints of the line.
            foreach (Lane lane in world.Lanes) Assert.Greater(lane.Path.MinRadius(), 11, "lane " + lane.Id);
            // The road is straight until a square from the corner.
            foreach (Lane lane in world.Lanes)
            {
                for (double d = 0; d <= lane.Length; d += 2)
                {
                    PathPose at = lane.Path.At(d);
                    if (at.X < -EditableMap.ZoneSquare - 0.5) Assert.Less(Math.Abs(Math.Abs(at.Y) - NetworkBuilder.LaneW / 2), 0.05, "straight along the first stretch");
                    if (at.Y > EditableMap.ZoneSquare + 0.5) Assert.Less(Math.Abs(Math.Abs(at.X) - NetworkBuilder.LaneW / 2), 0.05, "straight along the second");
                }
            }

            // Traffic gets round it.
            var sim = new Simulation(world, 3);
            sim.ArrivalsPerMinute = 12;
            Grid.Run(sim, 180);
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(sim.Left, 15);
        }

        [Test]
        public void AHighwayCornerIsSweptRound()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-200, 0), P(0, 0), T("h2"), true));
            Assert.IsNull(map.TryAdd(P(0, 0), P(0, 200), T("h2"), true));
            double nearest, tightest;
            Corner(map.ToWorld(), P(0, 0), out nearest, out tightest);
            Assert.Greater(nearest, 20, "the road cuts the corner");
            Assert.Greater(tightest, 60, "nowhere tighter than a highway may turn");
        }

        [Test]
        public void ASlightChangeOfDirectionStillGetsACurve()
        {
            // A kink of a few degrees is eased over a length, not turned in a couple of meters.
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-150, 0), P(0, 0), T("s2"), true));
            Assert.IsNull(map.TryAdd(P(0, 0), P(150, 50), T("s2"), true));
            double nearest, tightest;
            Corner(map.ToWorld(), P(0, 0), out nearest, out tightest);
            Assert.Greater(tightest, 22, "as gentle as a street's curves");
        }

        [Test]
        public void ACornerWithNoRoomToRoundItIsABendNotARefusal()
        {
            // A street turns a square corner with very little either side of it.
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(0, 0), P(18, 0), T("s2"), true), "a short stretch on its own is fine");
            Assert.IsNull(map.TryAdd(P(18, 0), P(18, 18), T("s2"), true), "and so is a square corner on to another");
            Assert.AreEqual(0, map.SharpCorners().Count);
            // A wide avenue making two square corners 50 ft apart has no room to round either. It used to be refused as
            // too sharp a corner, which the player kept running into once pieces could be short. Now the pieces are
            // simply roads that meet in a bend there, as a street and an avenue would.
            var wide = new EditableMap();
            Assert.IsNull(wide.TryAdd(P(0, 0), P(60, 0), T("a4"), true));
            Assert.IsNull(wide.TryAdd(P(60, 0), P(60, 15), T("a4"), true));
            Assert.IsNull(wide.TryAdd(P(60, 15), P(120, 15), T("a4"), true));
            Assert.AreEqual(0, wide.SharpCorners().Count);
            World zigzag = wide.ToWorld();
            Assert.AreEqual(2, zigzag.Nodes.Count(n => n.Arms.Count == 2), "two bends");
            Assert.IsTrue(zigzag.Nodes.All(n => !n.Controlled));
            // A highway is swept round where there is room, and where there is not it bends too. Traffic slows for it.
            var fast = new EditableMap();
            Assert.IsNull(fast.TryAdd(P(-400, 0), P(45, 0), T("h2"), true));
            Assert.IsNull(fast.TryAdd(P(45, 0), P(45, 400), T("h2"), true));
            var sim = new Simulation(fast.ToWorld(), 3);
            sim.ArrivalsPerMinute = 14;
            Grid.Run(sim, 300, () => { foreach (Car c in sim.Cars) c.Drv.Compliance = 1; });
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(sim.Left, 60);
        }

        [Test]
        public void MovingAPointMayMakeACornerSharp()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-100, 0), P(0, 0), T("h2"), true));
            Assert.IsNull(map.TryAdd(P(0, 0), P(100, 20), T("h2"), true));
            int far = map.NodeAt(P(100, 20), 5);
            Assert.IsNull(map.TryMove(far, P(10, 25), true), "a highway turning most of a square corner in 90 ft: a bend, where it used to be refused");
            Assert.AreEqual(1, map.ToWorld().Nodes.Count(n => n.Arms.Count == 2));
            Assert.IsNull(map.TryMove(far, P(20, 30), true), "with a little more there is just room to sweep round");
            Assert.AreEqual(0, map.ToWorld().Nodes.Count(n => n.Arms.Count == 2), "and it is one road again");
            Assert.IsNull(map.TryMove(far, P(90, 60), true));

            // A street's corner can be pulled almost anywhere.
            var street = new EditableMap();
            Assert.IsNull(street.TryAdd(P(-100, 0), P(0, 0), T("s2"), true));
            Assert.IsNull(street.TryAdd(P(0, 0), P(100, 20), T("s2"), true));
            Assert.IsNull(street.TryMove(street.NodeAt(P(100, 20), 5), P(3, 16), true));
        }

        /// <summary>A block: four straight stretches of one kind of road, joined corner to corner.</summary>
        private static EditableMap Block(string type, double halfWide = 160, double halfHigh = 90)
        {
            var map = new EditableMap();
            var c = new[] { P(-halfWide, -halfHigh), P(halfWide, -halfHigh), P(halfWide, halfHigh), P(-halfWide, halfHigh) };
            for (int i = 0; i < 4; i++) Assert.IsNull(map.TryAdd(c[i], c[(i + 1) % 4], T(type), true));
            return map;
        }

        /// <summary>How far outside the lanes of the roads the pavement of a bend reaches, at most.</summary>
        private static double BendOverhang(World world)
        {
            double most = 0;
            foreach (Node node in world.Nodes)
            {
                if (node.Arms.Count != 2) continue;
                foreach (Vec p in node.Box)
                {
                    double nearest = double.PositiveInfinity;
                    foreach (Lane lane in world.Lanes) nearest = Math.Min(nearest, lane.Path.Project(p.X, p.Y).D);
                    most = Math.Max(most, nearest - NetworkBuilder.LaneW / 2);
                }
            }
            return most;
        }

        [Test]
        public void TheCornersOfAClosedLoopAreAllCornersWithNoPavementSpilling()
        {
            // A loop with no junction on it needs one point to begin and end at. That one is a bend, and its
            // pavement follows its lanes round like the rest, with no lump sticking out past the edge lines.
            World world = Block("a2p").ToWorld();
            Assert.AreEqual(1, world.Nodes.Count);
            Assert.Less(BendOverhang(world), 0.6, "the pavement of the bend stays under its lanes");
            foreach (Vec corner in new[] { P(-160, -90), P(160, -90), P(160, 90), P(-160, 90) })
            {
                double nearest = double.PositiveInfinity;
                foreach (Lane lane in world.Lanes) nearest = Math.Min(nearest, lane.Path.Project(corner.X, corner.Y).D);
                Assert.Less(nearest, 13, "every corner is a corner: an avenue's begins two squares out");
                Assert.Greater(nearest, 5.5, "and none is the hairpin it was");
            }
            var sim = new Simulation(world, 4);
            for (int i = 0; i < 6; i++) sim.Spawn(DriverParams.Normal, 0);
            Grid.Run(sim, 120);
            Assert.AreEqual(0, sim.Crashes);
        }

        [Test]
        public void WhereOneKindOfRoadTurnsIntoAnotherThePavementFollowsTheLanes()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-120, 0), P(0, 0), T("s2"), true));
            Assert.IsNull(map.TryAdd(P(0, 0), P(0, 120), T("a2p"), true));
            World world = map.ToWorld();
            Assert.AreEqual(3, world.Nodes.Count, "a bend where the two kinds meet");
            Assert.Less(BendOverhang(world), 0.6);
        }

        [Test]
        public void ARoadCanBeDrawnAcrossTheCornerOfABlock()
        {
            // Across a square corner a road meets one side at more of a slant than the other: down to 30 degrees is allowed.
            EditableMap map = Block("a2p");
            Assert.IsNull(map.TryAdd(P(20, -200), P(260, 120), T("a4"), true), "53 degrees to one side, 37 to the other");
            World world = map.ToWorld();
            Assert.AreEqual(2, world.Nodes.Count(n => n.Controlled), "an intersection on each side it crosses");
            string refused = Block("a2p").TryAdd(P(60, -200), P(200, 200), T("a4"), true);
            Assert.IsNotNull(refused, "19 degrees to a side is too much of a slant");
            StringAssert.Contains("squarely", refused);

            var sim = new Simulation(world, 6);
            sim.ArrivalsPerMinute = 14;
            Grid.Run(sim, 180, () => { foreach (Car c in sim.Cars) c.Drv.Compliance = 1; });
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(sim.Left, 20);
        }

        [TestCase("a4", "a4", 35)]
        [TestCase("a4", "a2p", 32)]
        [TestCase("a2p", "a2p", 40)]
        public void RoadsThatCrossAtASlantNeverHaveGreenTogether(string one, string other, double degrees)
        {
            // Under 45 degrees the two roads used to be taken for one street, and their lights went green together.
            var map = new EditableMap();
            double a = degrees * Math.PI / 180;
            Assert.IsNull(map.TryAdd(P(-300, 0), P(300, 0), T(one), true));
            Assert.IsNull(map.TryAdd(P(-Math.Cos(a) * 300, -Math.Sin(a) * 300), P(Math.Cos(a) * 300, Math.Sin(a) * 300), T(other), true));
            World world = map.ToWorld();
            Node node = world.Nodes.Single(n => n.Controlled);
            foreach (Approach x in node.Arms)
            {
                foreach (Approach y in node.Arms)
                {
                    bool sameRoad = Math.Abs(Math.Cos(x.Angle - y.Angle)) > 0.99;
                    Assert.AreEqual(sameRoad, x.Street == y.Street, "the two ends of a road share a green, and the roads take turns");
                }
            }
            var sim = new Simulation(world, 3);
            sim.ArrivalsPerMinute = 14;
            Grid.Run(sim, 180, () => { foreach (Car c in sim.Cars) c.Drv.Compliance = 1; });
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(sim.Left, 40);
        }

        [Test]
        public void ARoadThatJoinsAtASlantWaitsForTheRoadItJoins()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-300, 0), P(300, 0), T("a4"), true));
            Assert.IsNull(map.TryAdd(P(0, 0), P(240, 170), T("a2p"), true), "35 degrees");
            Node node = map.ToWorld().Nodes.Single(n => n.Controlled);
            Assert.AreEqual(3, node.Arms.Count);
            Approach stem = node.Arms.Single(x => Math.Abs(Math.Sin(x.Angle)) > 0.3);
            foreach (Approach x in node.Arms) if (x != stem) Assert.AreNotEqual(stem.Street, x.Street);
        }

        // ---------------------------------------------------------------- signs, lights and speed limits

        /// <summary>An avenue running east and west, crossed by a street running north and south, with the control asked for from the street.</summary>
        private static EditableMap SignedCrossing(Control control, string main = "a2p", string side = "s2")
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-350, 0), P(350, 0), T(main), true));
            Assert.IsNull(map.TryAdd(P(0, -300), P(0, 300), T(side), true));
            Assert.IsNull(map.TrySetControl(P(2, -100), control, true));
            return map;
        }

        /// <summary>Send one car alone up to the crossing, from the south on the street or from the west on the avenue: the slowest it goes in the last 30 m before the line.</summary>
        private static double SlowestAtTheLine(World world, bool onStreet)
        {
            Node node = world.Nodes.Single(n => n.Arms.Count == 4);
            var sim = new Simulation(world, 1);
            sim.ArrivalsPerMinute = 0;
            Lane lane = world.Lanes.First(l => l.Kind == LaneKind.Road && l.Node == node.Id && (onStreet ? l.Path.At(0).Y < -100 : l.Path.At(0).X < -100));
            Car car = sim.AddCar(lane.Id, lane.Length - 150, 8, DriverParams.Normal, Turn.Straight);
            double slowest = double.PositiveInfinity;
            for (int step = 0; step < 30 * 60 && car.Lane == lane.Id; step++)
            {
                sim.Step();
                if (car.Lane == lane.Id && lane.Length - car.S < 30) slowest = Math.Min(slowest, car.V);
            }
            Assert.AreNotEqual(lane.Id, car.Lane, "the car gets through");
            return slowest;
        }

        [Test]
        public void AStopSignMeansStopAndAYieldSignMeansSlow()
        {
            // Ohio Revised Code 4511.43: stop at the line for a stop sign; for a yield sign slow down, and stop only if need be.
            World stop = SignedCrossing(Control.Stop).ToWorld();
            Node node = stop.Nodes.Single(n => n.Arms.Count == 4);
            Assert.AreEqual(JunctionMode.Signs, node.DefaultMode);
            foreach (Approach arm in node.Arms) Assert.AreEqual(Math.Abs(Math.Sin(arm.Angle)) > 0.5 ? Sign.Stop : Sign.None, arm.Sign, "stop signs on the street, none on the avenue");
            Assert.Less(SlowestAtTheLine(stop, true), 0.5, "the street's traffic stops, with nobody else about");
            Assert.Greater(SlowestAtTheLine(stop, false), 12, "the avenue's does not slow at all");

            World yield = SignedCrossing(Control.Yield).ToWorld();
            double slowest = SlowestAtTheLine(yield, true);
            Assert.Greater(slowest, 3, "at a yield sign, with nothing coming, nobody stops");
            Assert.Less(slowest, 8, "but they slow down for it");

            World none = SignedCrossing(Control.NoSigns).ToWorld();
            Assert.Less(SlowestAtTheLine(none, false), 8, "with no signs at all everyone comes up slowly, the avenue too");
            Assert.Greater(SlowestAtTheLine(none, false), 3);
        }

        [TestCase(Control.Stop)]
        [TestCase(Control.Yield)]
        [TestCase(Control.NoSigns)]
        [TestCase(Control.RightOfWay)]
        public void TrafficSortsItselfOutBySigns(Control control)
        {
            World world = SignedCrossing(control, "a4").ToWorld();
            var sim = new Simulation(world, 5);
            sim.ArrivalsPerMinute = 5;
            Grid.Run(sim, 240, () => { foreach (Car c in sim.Cars) c.Drv.Compliance = 1; });
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(sim.Left, 60);
        }

        [Test]
        public void WithNoSignsTheDriverOnTheLeftGivesWay()
        {
            // Two cars reach an intersection with no signs at the same moment (Ohio Revised Code 4511.41):
            // one from the south, one from the east, which is on the first one's right.
            World world = SignedCrossing(Control.NoSigns, "s2").ToWorld();
            Node node = world.Nodes.Single(n => n.Arms.Count == 4);
            var sim = new Simulation(world, 1);
            sim.ArrivalsPerMinute = 0;
            Lane fromSouth = world.Lanes.First(l => l.Kind == LaneKind.Road && l.Node == node.Id && l.Path.At(0).Y < -100);
            Lane fromEast = world.Lanes.First(l => l.Kind == LaneKind.Road && l.Node == node.Id && l.Path.At(0).X > 100);
            Car left = sim.AddCar(fromSouth.Id, fromSouth.Length - 60, 8, DriverParams.Normal, Turn.Straight);
            Car right = sim.AddCar(fromEast.Id, fromEast.Length - 60, 8, DriverParams.Normal, Turn.Straight);
            double leftIn = -1, rightIn = -1;
            for (int step = 0; step < 30 * 40; step++)
            {
                sim.Step();
                if (leftIn < 0 && left.Lane != fromSouth.Id) leftIn = sim.Time;
                if (rightIn < 0 && right.Lane != fromEast.Id) rightIn = sim.Time;
            }
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(rightIn, 0);
            Assert.Greater(leftIn, rightIn, "the car on the right goes first");
        }

        [Test]
        public void TheControlAskedForIsSeenFromEachStreetAndIsSaved()
        {
            EditableMap map = SignedCrossing(Control.Stop);
            Control control;
            bool automatic;
            Assert.IsTrue(map.ControlAt(P(2, -100), out control, out automatic));
            Assert.AreEqual(Control.Stop, control);
            Assert.IsFalse(automatic);
            Assert.IsTrue(map.ControlAt(P(-2, 100), out control, out automatic), "the same street, coming the other way");
            Assert.AreEqual(Control.Stop, control);
            Assert.IsFalse(map.ControlAt(P(2, 100), out control, out automatic), "the lane beside it has left the intersection behind");
            Assert.IsTrue(map.ControlAt(P(-100, -2), out control, out automatic));
            Assert.AreEqual(Control.RightOfWay, control, "from the avenue it is the cross street that stops");

            EditableMap loaded = EditableMap.Parse(map.Serialize());
            Assert.AreEqual(map.Serialize(), loaded.Serialize());
            Assert.AreEqual(JunctionMode.Signs, loaded.ToWorld().Nodes.Single(n => n.Arms.Count == 4).DefaultMode);

            // The other choices, each as the network sees it.
            Assert.AreEqual(JunctionMode.AllWay, SignedCrossing(Control.AllWayStop).ToWorld().Nodes.Single(n => n.Arms.Count == 4).DefaultMode);
            Assert.AreEqual(JunctionMode.Signal, SignedCrossing(Control.Light).ToWorld().Nodes.Single(n => n.Arms.Count == 4).DefaultMode);
            Assert.AreEqual(JunctionMode.ProtectedLeft, SignedCrossing(Control.LightWithArrows).ToWorld().Nodes.Single(n => n.Arms.Count == 4).DefaultMode);
            EditableMap back = SignedCrossing(Control.Stop);
            Assert.IsNull(back.TrySetControl(P(-100, -2), Control.Automatic, true));
            Assert.IsTrue(back.ControlAt(P(2, -100), out control, out automatic));
            Assert.IsTrue(automatic);
            Assert.AreEqual(Control.Light, control, "left to the game, a 40 mph avenue gets a light");

            // A road that is not on its way to an intersection has nothing to set.
            var plain = new EditableMap();
            Assert.IsNull(plain.TryAdd(P(0, 0), P(200, 0), T("s2"), true));
            Assert.IsNotNull(plain.TrySetControl(P(100, -2), Control.Stop, true));
        }

        [Test]
        public void ARoadCanBePostedWithASpeedLimit()
        {
            // The limits are the ones in Ohio Revised Code 4511.21(B).
            CollectionAssert.AreEqual(new[] { 15, 20, 25, 35, 50, 55, 60, 65, 70 }, EditableMap.SpeedLimits);
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-300, 0), P(0, 0), T("a2p"), true));
            Assert.IsNull(map.TryAdd(P(0, 0), P(300, 60), T("a2p"), true), "a second piece of the same road");
            bool posted;
            Assert.AreEqual(40, map.SpeedAt(P(-100, 2), out posted));
            Assert.IsFalse(posted);
            Assert.IsNotNull(map.TrySetSpeed(P(-100, 2), 45, true), "45 is not one of the limits the law sets out");
            Assert.IsNull(map.TrySetSpeed(P(-100, 2), 55, true));
            Assert.AreEqual(55, map.SpeedAt(P(200, 42), out posted), "the whole road, from end to end");
            Assert.IsTrue(posted);
            World world = map.ToWorld();
            Assert.AreEqual(2, world.Nodes.Count, "still one road");
            foreach (Lane lane in world.Lanes) Assert.AreEqual(55 * 0.44704, lane.SpeedLimit, 0.01);

            // It is saved, and a piece drawn on from the road comes under the same limit.
            EditableMap loaded = EditableMap.Parse(map.Serialize());
            Assert.AreEqual(map.Serialize(), loaded.Serialize());
            Assert.IsNull(loaded.TryAdd(P(300, 60), P(500, 60), T("a2p"), true));
            Assert.AreEqual(55, loaded.SpeedAt(P(400, 62), out posted));
            Assert.AreEqual(2, loaded.ToWorld().Nodes.Count);

            // Taking the sign down goes back to the usual limit for the kind of road.
            Assert.IsNull(map.TrySetSpeed(P(-100, 2), 0, true));
            Assert.AreEqual(40, map.SpeedAt(P(-100, 2), out posted));
            Assert.IsFalse(posted);
        }

        [Test]
        public void ASlowAvenueMeetingAStreetGetsStopSignsLeftToTheGame()
        {
            // Left to the game, an intersection gets stop signs all round where nothing faster than 25 mph meets.
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-300, 0), P(300, 0), T("a2p"), true));
            Assert.IsNull(map.TryAdd(P(0, -300), P(0, 300), T("s2"), true));
            Assert.AreEqual(JunctionMode.Signal, map.ToWorld().Nodes.Single(n => n.Arms.Count == 4).DefaultMode);
            Assert.IsNull(map.TrySetSpeed(P(-100, 2), 25, true));
            Assert.IsNull(map.TrySetSpeed(P(100, 2), 25, true));
            Assert.AreEqual(JunctionMode.AllWay, map.ToWorld().Nodes.Single(n => n.Arms.Count == 4).DefaultMode);
        }

        [Test]
        public void OneWayStreetsThatCrossMakeAnIntersection()
        {
            // A grid of one-way streets: where two cross they need a light or signs. (They were once taken for a
            // fork, since both run "nearly the same way" by the measure used for roads that part and come together.)
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-300, 0), P(300, 0), T("a1"), true));
            Assert.IsNull(map.TryAdd(P(0, -300), P(0, 300), T("a1"), true));
            Assert.IsNull(map.TryAdd(P(-300, 120), P(300, 120), T("s1"), true));
            World world = map.ToWorld();
            Assert.AreEqual(2, world.Nodes.Count(n => n.Controlled));
            Assert.AreEqual(0, map.Faults().Count);
            var sim = new Simulation(world, 2);
            sim.ArrivalsPerMinute = 10;
            Grid.Run(sim, 180, () => { foreach (Car c in sim.Cars) c.Drv.Compliance = 1; });
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(sim.Left, 40);
        }

        [Test]
        public void ALeftTurnOnRedIsAllowedFromOneOneWayStreetIntoAnother()
        {
            // Ohio Revised Code 4511.13(C)(1)(b): after stopping, a right turn on red, or a left from a one-way street into a one-way street.
            foreach (bool oneWayAhead in new[] { true, false })
            {
                var map = new EditableMap();
                Assert.IsNull(map.TryAdd(P(-300, 0), P(300, 0), T("a1"), true), "one way, eastbound");
                Assert.IsNull(map.TryAdd(P(0, -300), P(0, 300), T(oneWayAhead ? "a1" : "a2p"), true), "northbound, or two-way");
                World world = map.ToWorld();
                Node node = world.Nodes.Single(n => n.Arms.Count == 4);
                Assert.AreEqual(JunctionMode.Signal, node.DefaultMode);
                var sim = new Simulation(world, 1);
                sim.ArrivalsPerMinute = 0;
                Lane east = world.Lanes.First(l => l.Kind == LaneKind.Road && l.Node == node.Id && l.Path.At(0).X < -100);
                // Hold the light green for the cross street, so the eastbound car faces a red for as long as it likes.
                Junction jn = sim.Junctions[node.Id];
                jn.ShowGreen(1 - node.Arms[east.Arm].Street, false, sim.Time);
                jn.Hold = true;
                Car car = sim.AddCar(east.Id, east.Length - 80, 10, DriverParams.Normal, Turn.Left);
                bool stopped = false;
                for (int step = 0; step < 30 * 40; step++)
                {
                    car.Drv.Compliance = 1;
                    sim.Step();
                    if (car.Lane == east.Id && car.V < 0.2) stopped = true;
                }
                Assert.IsTrue(stopped, "it stops for the red first");
                Assert.AreEqual(oneWayAhead, car.Lane != east.Id, oneWayAhead ? "then turns left into the one-way street" : "and waits, since the street ahead is two-way");
            }
        }

        [Test]
        public void ARoadLandingTooCloseBesideACornerGoesThroughTheCorner()
        {
            // 17 m along a side from the corner there is no room for a junction and the corner both.
            EditableMap map = Block("s2");
            Vec[] line;
            List<Vec> meets;
            Assert.IsNull(map.TryAdd(P(-60, 0), P(-143, 90), T("s2"), true, null, 0, out line, out meets));
            Assert.Less(Geo.Hypot(line[line.Length - 1].X + 160, line[line.Length - 1].Y - 90), 0.5, "it ends at the corner, which is told to whoever draws it");
            World world = map.ToWorld();
            Assert.AreEqual(1, world.Nodes.Count(n => n.Controlled));
            Assert.AreEqual(3, world.Nodes.First(n => n.Controlled).Arms.Count);

            // Where it cannot go through the corner either (it would run in beside the other side), it says so plainly.
            string refused = Block("s2").TryAdd(P(-143, 0), P(-143, 90), T("s2"), true);
            Assert.IsNotNull(refused);
            StringAssert.Contains("room", refused);
            // A little further along there is room.
            Assert.IsNull(Block("s2").TryAdd(P(-135, 0), P(-135, 90), T("s2"), true));
        }

        [Test]
        public void ARoadDrawnOverOneThatIsThereOnlyAddsWhatIsNew()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(0, 0), P(100, 0), T("s2"), true));
            Assert.IsNull(map.TryAdd(P(-100, 0), P(200, 0), T("s2"), true), "the stretch in the middle is already there");
            Assert.AreEqual(3, map.Segments.Count);
            Assert.AreEqual(2, map.ToWorld().Nodes.Count, "one road from end to end");
            Assert.IsNotNull(map.TryAdd(P(0, 0), P(100, 0), T("s2"), true), "nothing new in that");
        }

        [Test]
        public void ARoadCannotBeLaidOnTopOfAnother()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-200, 0), P(200, 0), T("a4"), true));
            // Drawn along the avenue, half on its pavement: its ends land on the avenue, and there is nothing new to build.
            Assert.IsNotNull(map.TryAdd(P(-150, 10), P(150, 10), T("s2"), true));
            // A long curve that starts and ends well clear but sags on to the avenue in the middle.
            string refused = map.TryAdd(P(-150, 40), P(150, 40), T("s2"), true, P(0, 9));
            Assert.IsNotNull(refused, "their pavement would overlap for a hundred meters");
            StringAssert.Contains("alongside", refused);
            Assert.AreEqual(1, map.Segments.Count);
            Assert.IsNull(map.TryAdd(P(-150, 40), P(150, 40), T("s2"), true), "with a gap between them it is just another road");
            Assert.IsNull(map.TryAdd(P(-40, 120), P(30, -120), T("s2"), true), "and a road across both is fine");
        }

        [Test]
        public void ARoadThatEndsOnTheEdgeOfAWideRoadJoinsIt()
        {
            // The end of the street is 11 m from the middle of the avenue: clear of its center, but on its pavement.
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-200, 0), P(200, 0), T("a4"), true));
            Assert.IsNull(map.TryAdd(P(0, 150), P(0, 11), T("s2"), true));
            World world = map.ToWorld();
            Assert.AreEqual(1, world.Nodes.Count(n => n.Arms.Count == 3), "a junction, not a road end lying on the avenue");
            // And an avenue drawn past the open end of a street takes that end in.
            var other = new EditableMap();
            Assert.IsNull(other.TryAdd(P(0, 150), P(0, 11), T("s2"), true));
            Assert.IsNull(other.TryAdd(P(-200, 0), P(200, 0), T("a4"), true));
            Assert.AreEqual(1, other.ToWorld().Nodes.Count(n => n.Arms.Count == 3));
        }

        [Test]
        public void AnAvenueThatBecomesAStreetLosesItsLaneBeforeTheyMeet()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-300, 0), P(0, 0), T("a4"), true));
            Assert.IsNull(map.TryAdd(P(0, 0), P(300, 0), T("s2"), true));
            World world = map.ToWorld();
            Node bend = world.Nodes.First(n => n.Arms.Count == 2);
            foreach (Approach arm in bend.Arms) Assert.AreEqual(1, arm.Inbound.Count, "one lane arrives from each side: the avenue's outside lane has ended");
            Assert.AreEqual(1, world.Lanes.Count(l => l.Kind == LaneKind.Road && l.MergeSide != 0), "and its traffic moves over, as at any lane drop");

            var sim = new Simulation(world, 9);
            sim.ArrivalsPerMinute = 20;
            Grid.Run(sim, 240);
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(sim.Left, 60);
        }

        [Test]
        public void RoadsDrawnAtRandomAlwaysBuildAndCarryTraffic()
        {
            // Whatever is accepted while drawing must make a network that can be built, with nothing lying
            // on top of anything else, and traffic must get through it.
            string[] kinds = { "s2", "s2", "a2p", "a4", "a2" };
            int built = 0;
            for (int seed = 1; seed <= 4; seed++)
            {
                var rng = new Random(seed);
                var map = new EditableMap();
                for (int i = 0; i < 30; i++)
                {
                    double x = Math.Round((rng.NextDouble() * 2 - 1) * 400), y = Math.Round((rng.NextDouble() * 2 - 1) * 400);
                    double len = 120 + rng.NextDouble() * 400;
                    int style = rng.Next(4);
                    double way = style == 0 ? 0 : style == 1 ? Math.PI / 2 : rng.NextDouble() * Math.PI * 2;
                    Vec p = map.JoinPoint(P(x, y)), q = map.JoinPoint(P(x + Math.Cos(way) * len, y + Math.Sin(way) * len));
                    if (map.TryAdd(p, q, T(kinds[rng.Next(kinds.Length)]), true) == null) built++;
                }
                World world = map.ToWorld();
                foreach (Node a in world.Nodes)
                {
                    foreach (Node b in world.Nodes)
                    {
                        if (a.Id >= b.Id || a.Arms.Count < 2 || b.Arms.Count < 2) continue;
                        Assert.GreaterOrEqual(Geo.Hypot(a.Pos.X - b.Pos.X, a.Pos.Y - b.Pos.Y), a.Radius + b.Radius, "no junction lies inside another");
                    }
                }
                var sim = new Simulation(world, (uint)seed);
                sim.ArrivalsPerMinute = 20;
                Grid.Run(sim, 90, () => { foreach (Car c in sim.Cars) c.Drv.Compliance = 1; });
                Assert.Greater(sim.Left, 100, "traffic gets through map " + seed);
                Assert.LessOrEqual(sim.Crashes, 2, "and does not pile up in map " + seed);
            }
            Assert.Greater(built, 70, "most of what is drawn can be built");
        }

        [Test]
        public void PiecesOnlyMakeOneRoadWhenTheyAreTheSameKindRunningTheSameWay()
        {
            // Two-way pieces drawn toward each other still carry on as one road.
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-150, 0), P(0, 0), T("s2"), true));
            Assert.IsNull(map.TryAdd(P(150, 10), P(0, 0), T("s2"), true));
            Assert.AreEqual(2, map.ToWorld().Nodes.Count);

            // A street that becomes an avenue changes at a point of its own.
            var change = new EditableMap();
            Assert.IsNull(change.TryAdd(P(-150, 0), P(0, 0), T("s2"), true));
            Assert.IsNull(change.TryAdd(P(0, 0), P(150, 10), T("a2p"), true));
            Assert.AreEqual(1, change.ToWorld().Nodes.Count(n => n.Arms.Count == 2));

            // One-way pieces carry on only if traffic runs the same way through.
            var oneWay = new EditableMap();
            Assert.IsNull(oneWay.TryAdd(P(-150, 0), P(0, 0), T("s1"), true));
            Assert.IsNull(oneWay.TryAdd(P(0, 0), P(150, 10), T("s1"), true));
            World through = oneWay.ToWorld();
            Assert.AreEqual(2, through.Nodes.Count);
            Assert.AreEqual(1, through.Entries.Count, "traffic comes in at the end it was drawn from");
            Assert.AreEqual(0, oneWay.Faults().Count);
            var headOn = new EditableMap();
            Assert.IsNull(headOn.TryAdd(P(-150, 0), P(0, 0), T("s1"), true));
            Assert.IsNull(headOn.TryAdd(P(150, 10), P(0, 0), T("s1"), true));
            Assert.AreEqual(3, headOn.ToWorld().Nodes.Count);
            Assert.AreEqual(1, headOn.Faults().Count, "two one-way roads running into each other");
        }

        [Test]
        public void ARingOfPiecesWithNoJunctionStillBuildsAndCarriesTraffic()
        {
            // A closed circuit: no road end anywhere, and no junction either.
            var map = new EditableMap();
            var corners = new[] { P(-120, -80), P(120, -80), P(120, 80), P(-120, 80) };
            for (int i = 0; i < 4; i++) Assert.IsNull(map.TryAdd(corners[i], corners[(i + 1) % 4], T("s2"), true), "side " + i);
            World world = map.ToWorld();
            Assert.AreEqual(1, world.Nodes.Count, "one point for the road to begin and end at");
            var sim = new Simulation(world, 6);
            for (int i = 0; i < 8; i++) sim.Spawn(DriverParams.Normal, 0.3, VehicleKind.Car);
            Assert.Greater(sim.Cars.Count, 4);
            Grid.Run(sim, 180);
            Assert.AreEqual(0, sim.Crashes);
            Assert.IsTrue(sim.Cars.All(c => c.V > 2), "everyone is still going round");

            // A loop that leaves a road and comes back to it at the same junction.
            var lollipop = new EditableMap();
            Assert.IsNull(lollipop.TryAdd(P(0, -200), P(0, 0), T("s2"), true));
            Assert.IsNull(lollipop.TryAdd(P(0, 0), P(90, 90), T("s2"), true));
            Assert.IsNull(lollipop.TryAdd(P(90, 90), P(0, 180), T("s2"), true));
            Assert.IsNull(lollipop.TryAdd(P(0, 180), P(-90, 90), T("s2"), true));
            Assert.IsNull(lollipop.TryAdd(P(-90, 90), P(0, 0), T("s2"), true));
            World loop = lollipop.ToWorld();
            Assert.AreEqual(2, loop.Nodes.Count);
            var round = new Simulation(loop, 3);
            round.ArrivalsPerMinute = 6;
            Grid.Run(round, 240);
            Assert.AreEqual(0, round.Crashes);
            Assert.Greater(round.Left, 6, "traffic goes round the loop and back out the way it came");
        }

        // ---------------------------------------------------------------- extra lanes

        private static int RoadLanes(World world)
        {
            return world.Lanes.Count(l => l.Kind == LaneKind.Road);
        }

        [Test]
        public void ALaneCanBeAddedAlongPartOfARoad()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-200, 0), P(200, 0), T("s2"), true));
            double before = map.Cost();
            // On the south side, which is the right of the traffic heading east, from 100 m in to 220 m in.
            Assert.IsNull(map.TryAddLane(P(-100, -5), P(20, -5), false), "trying it changes nothing");
            Assert.AreEqual(0, map.Segments[0].Extras.Count);
            Assert.IsNull(map.TryAddLane(P(-100, -5), P(20, -5), true));
            Assert.AreEqual(1, map.Segments[0].Extras.Count);
            Assert.IsTrue(map.Segments[0].Extras[0].Forward);
            Assert.AreEqual(before + 120 * 1, map.Cost(), 1, "a lane of a street is half the price of the street");

            World world = map.ToWorld();
            Assert.AreEqual(3, RoadLanes(world));
            Lane extra = world.Lanes.Single(l => l.Kind == LaneKind.Road && l.Slot == 1);
            Assert.AreEqual(120, extra.Length, 3);
            Assert.Greater(Math.Cos(extra.Path.At(10).H), 0.9, "it runs east, with the traffic on that side");
            Assert.Less(extra.Path.At(10).Y, -4, "outside the lane that was there");
            Assert.IsNull(extra.Connectors, "it starts and ends by itself, joined to nothing");
            Assert.AreEqual(1, extra.Lefts.Count, "traffic moves over into it and back from the lane beside it");

            // The line shown before it is built runs where the lane then does.
            Vec[] shown = map.LaneLine(P(-100, -5), P(20, -5));
            Assert.AreEqual(extra.Path.At(60).Y, shown[shown.Length / 2].Y, 0.3);

            // The other side of the same road, the other way.
            Assert.IsNull(map.TryAddLane(P(150, 6), P(60, 6), true));
            Assert.AreEqual(4, RoadLanes(map.ToWorld()));
            Assert.AreEqual(2, map.Segments[0].Extras.Count);

            Assert.IsNotNull(map.TryAddLane(P(150, -5), P(160, -5), true), "too short");
            Assert.IsNotNull(map.TryAddLane(P(-100, -5), P(-100, 300), true), "not on a road at the far end");
            Assert.IsNotNull(map.TryAddLane(P(0, 300), P(50, 300), true), "not on a road at all");
        }

        [Test]
        public void ThePointerPicksOutTheLaneItIsOver()
        {
            // An avenue with two lanes each way and a median, drawn as two pieces.
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-200, 0), P(0, 0), T("a4"), true));
            Assert.IsNull(map.TryAdd(P(0, 0), P(200, 0), T("a4"), true));
            Vec[] inner = map.LaneUnder(P(50, -3)), outer = map.LaneUnder(P(50, -7)), other = map.LaneUnder(P(50, 7));
            Assert.AreEqual(-(1.5 + 0.5 * NetworkBuilder.LaneW), inner[inner.Length / 2].Y, 0.01, "the eastbound lane next to the median");
            Assert.AreEqual(-(1.5 + 1.5 * NetworkBuilder.LaneW), outer[outer.Length / 2].Y, 0.01, "the eastbound outside lane");
            Assert.AreEqual(1.5 + 1.5 * NetworkBuilder.LaneW, other[other.Length / 2].Y, 0.01, "the westbound outside lane");
            Assert.Less(inner[0].X, -190, "the whole road, not just the piece the pointer is on");
            Assert.Greater(inner[inner.Length - 1].X, 190);
            Assert.Greater(other[0].X, 190, "and each runs the way its traffic does");
            Assert.IsNull(map.LaneUnder(P(50, 80)));

            // A one-way road lies across its line: the left lane is left of it.
            var oneWay = new EditableMap();
            Assert.IsNull(oneWay.TryAdd(P(-200, 0), P(200, 0), T("h2"), true));
            Assert.AreEqual(NetworkBuilder.LaneW / 2, oneWay.LaneUnder(P(0, 2))[5].Y, 0.01);
            Assert.AreEqual(-NetworkBuilder.LaneW / 2, oneWay.LaneUnder(P(0, -2))[5].Y, 0.01);
            // An added lane is picked out by itself.
            Assert.IsNull(oneWay.TryAddLane(P(-50, -3), P(50, -3), true));
            Vec[] added = oneWay.LaneUnder(P(0, -5.5));
            Assert.AreEqual(-1.5 * NetworkBuilder.LaneW, added[2].Y, 0.01);
            Assert.AreEqual(100, added[added.Length - 1].X - added[0].X, 1);
            Assert.IsNull(oneWay.ExtraLaneAt(P(0, 5.5)), "the far side of a one-way road is not the added lane");
        }

        [Test]
        public void ALaneRunningToAJunctionBecomesALaneOfIt()
        {
            EditableMap map = Cross(2, 40);
            World plain = map.ToWorld();
            // Along the last 80 m of the western arm, eastbound: a lane to turn from at the light.
            Assert.IsNull(map.TryAddLane(P(-80, -5), P(-6, -5), true));
            World world = map.ToWorld();
            Assert.AreEqual(RoadLanes(plain) + 1, RoadLanes(world));
            Node crossing = world.Nodes.Single(n => n.Arms.Count == 4);
            Assert.AreEqual(5, crossing.Arms.Sum(a => a.Inbound.Count), "five lanes now arrive at the light");

            var sim = new Simulation(world, 5);
            sim.ArrivalsPerMinute = 14;
            Grid.Run(sim, 300);
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(sim.Left, 30);
        }

        [Test]
        public void TrafficUsesAnAddedLaneAndGetsBackOutOfIt()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-400, 0), P(400, 0), T("s1"), true));
            Assert.IsNull(map.TryAddLane(P(-150, -3), P(150, -3), true));
            World world = map.ToWorld();
            Lane extra = world.Lanes.Single(l => l.Kind == LaneKind.Road && l.Slot == 1);
            var sim = new Simulation(world, 9);
            sim.ArrivalsPerMinute = 22;
            int inIt = 0;
            Grid.Run(sim, 400, () =>
            {
                foreach (Car c in sim.Cars) if (c.Lane == extra.Id) inIt++;
            });
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(sim.Left, 60, "nobody is left stuck at the end of the lane");
            Assert.Greater(inIt, 0, "and some did use it");
        }

        [Test]
        public void ALaneCarriesOnAcrossThePiecesOfARoadAndComesOffInOne()
        {
            // A road in three pieces, the middle one drawn the other way round.
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-200, 0), P(-60, 0), T("s2"), true));
            Assert.IsNull(map.TryAdd(P(60, 10), P(-60, 0), T("s2"), true));
            Assert.IsNull(map.TryAdd(P(60, 10), P(200, 10), T("s2"), true));
            Assert.IsNull(map.TryAddLane(P(-150, -5), P(150, 5), true));
            Assert.AreEqual(3, map.Segments.Count(s => s.Extras.Count == 1));
            World world = map.ToWorld();
            Assert.AreEqual(3, RoadLanes(world), "one lane, not three end to end");
            Assert.AreEqual(300, world.Lanes.Single(l => l.Kind == LaneKind.Road && l.Slot == 1).Length, 8);

            Assert.IsNotNull(map.ExtraLaneAt(P(0, -2.5)), "the pointer over the added lane finds it");
            Assert.IsNull(map.ExtraLaneAt(P(0, 6)), "but not from the other side of the road");
            Assert.IsNotNull(map.TryRemoveLane(P(0, 9), true));
            Assert.IsNull(map.TryRemoveLane(P(0, -2.5), true));
            Assert.AreEqual(0, map.Segments.Sum(s => s.Extras.Count), "all three parts go together");
        }

        [Test]
        public void ExtraLanesSurviveSavingSplittingAndReplacing()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-200, 0), P(200, 0), T("s2"), true));
            Assert.IsNull(map.TryAddLane(P(-100, -5), P(100, -5), true));
            Assert.IsNull(map.TryAddLane(P(120, 5), P(40, 5), true));
            EditableMap loaded = EditableMap.Parse(map.Serialize());
            Assert.AreEqual(map.Serialize(), loaded.Serialize());
            Assert.AreEqual(2, loaded.Segments[0].Extras.Count);

            // A road drawn to the middle cuts the lane in two parts that are still one lane on the ground... until the junction divides them.
            Assert.IsNull(map.TryAdd(P(0, 0), P(0, 200), T("s2"), true));
            Assert.AreEqual(3, map.Segments.Sum(s => s.Extras.Count), "the south lane is on both halves, the north lane on one");
            World world = map.ToWorld();
            Assert.AreEqual(6 + 3, RoadLanes(world));
            double south = world.Lanes.Where(l => l.Kind == LaneKind.Road && l.Slot == 1 && l.Path.At(1).Y < 0).Sum(l => l.Length);
            Assert.AreEqual(200 - 2 * world.Nodes.Single(n => n.Arms.Count == 3).Radius, south, 6);

            // Made one-way, a road keeps only the lane on the side its traffic is on.
            Assert.IsNull(map.TryReplace(P(100, 0), T("s1"), true));
            EditSegment east = map.Segments.Single(s => s.Type.Id == "s1");
            Assert.IsTrue(east.Extras.All(x => x.Forward));
        }

        [Test]
        public void ALaneAddedUpToAnExitIsForTheExitAlone()
        {
            // A two-lane highway with a ramp peeling off, and a third lane added over the 200 m before the ramp.
            EditableMap map = HighwayWithRamps();
            World before = map.ToWorld();
            Assert.IsNull(map.TryAddLane(P(-50, -5), P(145, -5), true));
            World world = map.ToWorld();
            Node exit = world.Nodes.First(n => n.Arms.Count == 3 && n.Pos.X > 0);
            var arriving = world.Lanes.Where(l => l.Kind == LaneKind.Road && l.Node == exit.Id).OrderByDescending(l => l.Path.At(l.Length).Y).ToList();
            Assert.AreEqual(3, arriving.Count, "the two highway lanes and the added one");
            Assert.IsTrue(arriving[0].Allows(Turn.Straight) && !arriving[0].Allows(Turn.Right), "the inside lane goes on");
            Assert.IsTrue(arriving[1].Allows(Turn.Straight) && !arriving[1].Allows(Turn.Right), "so does the old outside lane, which no longer exits");
            Assert.IsTrue(arriving[2].Allows(Turn.Right) && !arriving[2].Allows(Turn.Straight), "the added lane leads only to the ramp");
            // Before the lane was added the outside lane did both.
            Node old = before.Nodes.First(n => n.Arms.Count == 3 && n.Pos.X > 0);
            Assert.IsTrue(before.Lanes.Any(l => l.Kind == LaneKind.Road && l.Node == old.Id && l.Allows(Turn.Straight) && l.Allows(Turn.Right)));

            var sim = new Simulation(world, 4);
            sim.ArrivalsPerMinute = 26;
            int offRamp = 0;
            Grid.Run(sim, 420, () =>
            {
                foreach (Car c in sim.Cars) if (c.X > 300 && c.Y < -60) offRamp = Math.Max(offRamp, 1);
            });
            Assert.AreEqual(0, sim.Crashes);
            Assert.AreEqual(1, offRamp, "traffic still takes the exit");
            Assert.Greater(sim.Left, 80);
        }

        [Test]
        public void ALaneAddedFromAMergeIsTheRampsLaneCarryingOn()
        {
            EditableMap map = HighwayWithRamps();
            // From the merge at x = -150 on for 250 m: well past where the ramp's lane used to end.
            Assert.IsNull(map.TryAddLane(P(-145, -5), P(100, -5), true));
            World world = map.ToWorld();
            Node merge = world.Nodes.First(n => n.Arms.Count == 3 && n.Pos.X < 0);
            var leaving = world.Lanes.Where(l => l.Kind == LaneKind.Road && Math.Abs(l.Path.At(0).X - (merge.Pos.X + NetworkBuilder.FreeRadius)) < 1.5 && Math.Abs(l.Path.At(0).Y) < 12).ToList();
            Assert.AreEqual(3, leaving.Count, "still one lane from the ramp, not two");
            Lane added = leaving.OrderBy(l => l.Path.At(0).Y).First();
            Assert.Greater(added.Length, 220, "and it now runs as far as the lane that was added");
            Assert.AreEqual(1, added.Preds.Count);

            var sim = new Simulation(world, 8);
            sim.ArrivalsPerMinute = 26;
            Grid.Run(sim, 420);
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(sim.Left, 80);
        }

        // ---------------------------------------------------------------- one lane more, one lane fewer

        [Test]
        public void ARoadCanGainOrLoseASingleLaneOnOneSide()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-200, 0), P(0, 0), T("s2"), true));
            Assert.IsNull(map.TryAdd(P(200, 10), P(0, 0), T("s2"), true)); // the second piece is drawn the other way round
            double before = map.Cost();
            // One more lane for the traffic heading east, which keeps to the south side.
            Assert.IsNull(map.TryChangeLanes(P(-100, -3), 1, false), "trying it changes nothing");
            Assert.AreEqual("s2", map.Segments[0].Type.Id);
            Assert.IsNull(map.TryChangeLanes(P(-100, -3), 1, true));
            Assert.IsTrue(map.Segments.All(s => s.Type.Forward + s.Type.Backward == 3), "both pieces change: it is one road");
            World world = map.ToWorld();
            Assert.AreEqual(2, world.Nodes.Count, "and still one road");
            var lanes = world.Lanes.Where(l => l.Kind == LaneKind.Road).ToList();
            Assert.AreEqual(2, lanes.Count(l => Math.Cos(l.Path.At(50).H) > 0), "two lanes east");
            Assert.AreEqual(1, lanes.Count(l => Math.Cos(l.Path.At(50).H) < 0), "one lane west");
            Assert.AreEqual(before * 1.5, map.Cost(), 1, "a third lane costs half as much again");

            // It saves and loads as what it is.
            EditableMap loaded = EditableMap.Parse(map.Serialize());
            Assert.AreEqual(map.Serialize(), loaded.Serialize());
            Assert.AreEqual(3, loaded.Segments[0].Type.Lanes);
            StringAssert.Contains("2 lanes one way and 1 the other", loaded.Segments[0].Type.Name);

            // Take the westbound lane away and it is a one-way road, two lanes east.
            Assert.IsNull(map.TryChangeLanes(P(100, 9), -1, true));
            Assert.IsTrue(map.Segments.All(s => s.Type.OneWay && s.Type.Forward == 2));
            World oneWay = map.ToWorld();
            Assert.AreEqual(2, oneWay.Lanes.Count(l => l.Kind == LaneKind.Road));
            Assert.IsTrue(oneWay.Lanes.Where(l => l.Kind == LaneKind.Road).All(l => Math.Cos(l.Path.At(50).H) > 0));
            Assert.AreEqual(1, oneWay.Entries.Count);
            // Down to one lane, and no further.
            Assert.IsNull(map.TryChangeLanes(P(-100, 0), -1, true));
            Assert.AreEqual("s1", map.Segments[0].Type.Id, "which is one of the roads on the toolbar");
            Assert.IsNotNull(map.TryChangeLanes(P(-100, 0), -1, true));
            // Up to four each way, and no further.
            for (int i = 0; i < 3; i++) Assert.IsNull(map.TryChangeLanes(P(-100, 0), 1, true));
            Assert.IsNotNull(map.TryChangeLanes(P(-100, 0), 1, true));
        }

        [Test]
        public void TheWestboundSideCanBeTheOneLeftStanding()
        {
            // Remove the eastbound lane of a street drawn west to east: what is left runs west.
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-200, 0), P(200, 0), T("s2"), true));
            Assert.IsNull(map.TryAddLane(P(100, 4), P(-50, 4), true)); // an added lane on the westbound side
            Assert.IsNull(map.TryChangeLanes(P(0, -2), -1, true));
            EditSegment s = map.Segments[0];
            Assert.IsTrue(s.Type.OneWay);
            Assert.AreEqual(200, map.Nodes[s.A].X, 1e-9, "it now runs from its east end to its west");
            Assert.AreEqual(1, s.Extras.Count, "and keeps the lane added on that side");
            World world = map.ToWorld();
            Assert.IsTrue(world.Lanes.Where(l => l.Kind == LaneKind.Road).All(l => Math.Cos(l.Path.At(l.Length / 2).H) < 0));
            Assert.AreEqual(2, world.Lanes.Count(l => l.Kind == LaneKind.Road));
        }

        [Test]
        public void AnAddedLaneCanBeLengthenedAndAGapFilled()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-300, 0), P(300, 0), T("s2"), true));
            Assert.IsNull(map.TryAddLane(P(-200, -5), P(-80, -5), true));
            Assert.IsNull(map.TryAddLane(P(-60, -5), P(60, -5), true));
            Assert.AreEqual(2, map.Segments[0].Extras.Count);
            // A short stretch across the gap between them, far shorter than a lane may be by itself, joins them into one.
            Assert.IsNull(map.TryAddLane(P(-85, -5), P(-55, -5), true));
            Assert.AreEqual(1, map.Segments[0].Extras.Count);
            // And a short stretch on the end makes it longer.
            Assert.IsNull(map.TryAddLane(P(55, -5), P(75, -5), true));
            Assert.AreEqual(1, map.Segments[0].Extras.Count);
            Lane lane = map.ToWorld().Lanes.Single(l => l.Kind == LaneKind.Road && l.Slot == 1);
            Assert.AreEqual(275, lane.Length, 3);
            Assert.IsNotNull(map.TryAddLane(P(150, -5), P(160, -5), true), "by itself it is still too short");
        }

        // ---------------------------------------------------------------- what each lane may do at a light

        [Test]
        public void ALaneCanBeToldWhichWaysItMayGo()
        {
            // Two avenues with two lanes each way, crossing.
            EditableMap map = Cross(4, 40);
            bool[] exist, may;
            // Eastbound, the lane next to the middle of the road, picked well back from the light.
            Vec inner = P(-120, -1.8), outer = P(-120, -5.5);
            Assert.IsTrue(map.LaneTurns(inner, out exist, out may));
            Assert.IsTrue(exist[0] && exist[1] && exist[2], "left, straight on and right are all there to take");
            Assert.IsTrue(may[0] && may[1] && !may[2], "as worked out: left and straight on from the inside lane");
            Assert.IsTrue(map.LaneTurns(outer, out exist, out may));
            Assert.IsTrue(!may[0] && may[1] && may[2], "straight on and right from the outside lane");
            Assert.IsFalse(map.LaneTurns(P(150, -1.8), out exist, out may), "a lane on its way out of the map leads to no intersection");

            // Make the inside lane a lane for turning left and nothing else.
            Assert.IsNull(map.TrySetTurn(inner, Turn.Straight, false, false), "trying it changes nothing");
            Assert.IsTrue(map.LaneTurns(inner, out exist, out may) && may[1]);
            Assert.IsNull(map.TrySetTurn(inner, Turn.Straight, false, true));
            Assert.IsTrue(map.LaneTurns(inner, out exist, out may));
            Assert.IsTrue(may[0] && !may[1] && !may[2]);
            Assert.IsTrue(map.LaneTurns(outer, out exist, out may));
            Assert.IsTrue(!may[0] && may[1] && may[2], "the lane beside it is left as it was");
            Assert.IsNotNull(map.TrySetTurn(inner, Turn.Left, false, true), "a lane has to lead somewhere");

            // It is kept when the drawing is saved, and when the road is cut by another.
            EditableMap loaded = EditableMap.Parse(map.Serialize());
            Assert.AreEqual(map.Serialize(), loaded.Serialize());
            Assert.IsTrue(loaded.LaneTurns(inner, out exist, out may) && may[0] && !may[1]);
            Assert.IsNull(map.TryAdd(P(-140, 0), P(-140, 150), T("s2"), true));
            Assert.IsTrue(map.LaneTurns(P(-60, -1.8), out exist, out may) && may[0] && !may[1], "the part still leading to the light keeps it");

            // Traffic follows it: everyone who goes straight on from the west does so from the outside lane.
            World world = Cross(4, 40).ToWorld();
            EditableMap ruled = Cross(4, 40);
            Assert.IsNull(ruled.TrySetTurn(inner, Turn.Straight, false, true));
            world = ruled.ToWorld();
            Node light = world.Nodes.Single(n => n.Arms.Count == 4);
            Lane turnLane = world.Lanes.Single(l => l.Kind == LaneKind.Road && l.Node == light.Id && Math.Abs(l.Path.At(l.Length).Y + 1.83) < 0.3 && l.Path.At(l.Length).X < 0);
            var sim = new Simulation(world, 4);
            sim.ArrivalsPerMinute = 16;
            int wrong = 0, turned = 0;
            Grid.Run(sim, 400, () =>
            {
                foreach (Car c in sim.Cars)
                {
                    c.Drv.Compliance = 1;
                    Lane on = world.Lanes[c.Lane];
                    if (on.Kind != LaneKind.Connector || on.From != turnLane.Id) continue;
                    if (on.Turn == Turn.Left) turned++;
                    else wrong++;
                }
            });
            Assert.AreEqual(0, wrong, "nobody goes straight on from the left-turn lane");
            Assert.Greater(turned, 0, "and it is used for turning left");
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(sim.Left, 40);
        }

        // ---------------------------------------------------------------- a turning lane down the middle

        [Test]
        public void ARoadCanHaveATurningLaneDownItsMiddle()
        {
            // Two lanes each way and a lane between them: five lanes across. A street crosses it.
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-250, 0), P(250, 0), T("a4t"), true));
            Assert.IsNull(map.TryAdd(P(0, -200), P(0, 200), T("s2"), true));
            Assert.AreEqual(5 * NetworkBuilder.LaneW, T("a4t").Width, 1e-9);
            StringAssert.Contains("turning lane", T("a4t").Name);
            World world = map.ToWorld();
            Assert.AreEqual(0, world.Medians.Count, "the middle is pavement, not grass");
            Node light = world.Nodes.Single(n => n.Arms.Count == 4);

            // Arriving from the west: two lanes that go on, and between the directions a lane that only turns left.
            var arriving = world.Lanes.Where(l => l.Kind == LaneKind.Road && l.Node == light.Id && l.Path.At(0).X < -20).OrderByDescending(l => l.Path.At(l.Length).Y).ToList();
            Assert.AreEqual(3, arriving.Count);
            Lane turning = arriving[0];
            Assert.AreEqual(0, turning.Path.At(turning.Length).Y, 0.05, "it lies along the middle of the road");
            Assert.IsTrue(turning.Allows(Turn.Left) && !turning.Allows(Turn.Straight) && !turning.Allows(Turn.Right));
            Assert.Less(turning.Length, 90, "and it is only there on the way up to the light");
            Assert.IsNull(turning.Preds.Count > 0 ? "fed" : null, "nothing leads into it but the lane beside it");
            Assert.IsTrue(arriving.Skip(1).All(l => !l.Allows(Turn.Left)), "the other lanes no longer turn left");
            Assert.IsTrue(arriving.Skip(1).Any(l => l.Allows(Turn.Straight)));
            // The same from the east, in the same lane down the middle: the two do not overlap.
            Lane fromEast = world.Lanes.Single(l => l.Kind == LaneKind.Road && l.Node == light.Id && l.Path.At(0).X > 20 && Math.Abs(l.Path.At(l.Length).Y) < 0.05);
            Assert.Greater(fromEast.Path.At(0).X, turning.Path.At(turning.Length).X);

            var sim = new Simulation(world, 6);
            sim.ArrivalsPerMinute = 18;
            int used = 0;
            Grid.Run(sim, 420, () =>
            {
                foreach (Car c in sim.Cars)
                {
                    c.Drv.Compliance = 1;
                    if (c.Lane == turning.Id) used++;
                }
            });
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(used, 0, "traffic turning left waits in it");
            Assert.Greater(sim.Left, 60);

            // It saves and loads, and on a road with no junction to turn at there is simply nothing in it.
            EditableMap loaded = EditableMap.Parse(map.Serialize());
            Assert.AreEqual(map.Serialize(), loaded.Serialize());
            var alone = new EditableMap();
            Assert.IsNull(alone.TryAdd(P(-250, 0), P(250, 0), T("a4t"), true));
            Assert.AreEqual(4, alone.ToWorld().Lanes.Count(l => l.Kind == LaneKind.Road));
        }

        [Test]
        public void ATurningLaneCanBePutInAndTakenOut()
        {
            // A plain two-lane street meeting a side street.
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-250, 0), P(250, 0), T("s2"), true));
            Assert.IsNull(map.TryAdd(P(0, 0), P(0, 200), T("s2"), true));
            Assert.IsTrue(map.CouldHaveMiddleLane(P(-100, 1)));
            Assert.IsFalse(map.MiddleLaneAt(P(-100, 0.2)));
            Assert.IsNull(map.TrySetMiddleLane(P(-100, 1), true, false), "trying it changes nothing");
            Assert.AreEqual("s2", map.Segments[0].Type.Id);
            Assert.IsNull(map.TrySetMiddleLane(P(-100, 1), true, true));
            EditSegment west = map.Segments.Single(s => map.Nodes[s.A].X < -200 || map.Nodes[s.B].X < -200);
            Assert.IsTrue(west.Type.CenterLane);
            Assert.AreEqual("G0-1-1-t", west.Type.Id);
            Assert.IsFalse(map.Segments.Single(s => map.Nodes[s.A].X > 200 || map.Nodes[s.B].X > 200).Type.CenterLane, "only as far as the junction: the far side is another road");
            // Eastbound traffic turns left into the side street from it; westbound traffic on this stretch has no left to take.
            World world = map.ToWorld();
            Assert.AreEqual(1, world.Lanes.Count(l => l.Kind == LaneKind.Road && l.Slot == -1));

            // The pointer over the middle finds that lane, as a lane of its own.
            Assert.IsTrue(map.MiddleLaneAt(P(-100, 0.5)));
            Assert.IsFalse(map.MiddleLaneAt(P(-100, 3)));
            Vec[] lane = map.LaneUnder(P(-100, 0.5));
            Assert.AreEqual(0, lane[lane.Length / 2].Y, 0.01);
            // Adding a lane to one side keeps it; taking it out leaves the lanes either side.
            Assert.IsNull(map.TryChangeLanes(P(-100, -4), 1, true));
            Assert.AreEqual("G0-2-1-t", west.Type.Id == "G0-2-1-t" ? "G0-2-1-t" : map.Segments.First(s => s.Type.CenterLane).Type.Id);
            Assert.IsNull(map.TrySetMiddleLane(P(-100, 0.5), false, true));
            Assert.AreEqual(0, map.Segments.Count(s => s.Type.CenterLane));
            Assert.AreEqual(1, map.Segments.Count(s => s.Type.Lanes == 3));
            // A one-way road has no middle.
            var oneWay = new EditableMap();
            Assert.IsNull(oneWay.TryAdd(P(-250, 0), P(250, 0), T("h2"), true));
            Assert.IsFalse(oneWay.CouldHaveMiddleLane(P(0, 0)));
            Assert.IsNotNull(oneWay.TrySetMiddleLane(P(0, 0), true, true));
        }

        private static List<Lane> RoadLanes(EditableMap map)
        {
            return map.ToWorld().Lanes.Where(l => l.Kind == LaneKind.Road).ToList();
        }

        private static bool Eastbound(Lane lane)
        {
            return lane.Path.At(lane.Length).X > lane.Path.At(0).X;
        }

        [Test]
        public void TheToolbarOffersEveryRoadThePlayerAskedFor()
        {
            // A street and an avenue each: one lane one-way, two lanes one-way, one lane each way and two lanes each way.
            // What lies between the two directions is chosen from a list, for the whole class: a line, a turning lane, grass or trees.
            foreach (int group in new[] { RoadType.Street, RoadType.Avenue })
            {
                List<RoadType> some = RoadType.Toolbar.Where(t => t.Group == group).ToList();
                Assert.AreEqual(4, some.Count);
                Assert.AreEqual(1, some.Count(t => t.OneWay && t.Forward == 1), "a single lane, one-way");
                Assert.AreEqual(1, some.Count(t => t.OneWay && t.Forward == 2), "two lanes, both the same way");
                Assert.AreEqual(1, some.Count(t => t.Forward == 1 && t.Backward == 1));
                Assert.AreEqual(1, some.Count(t => t.Forward == 2 && t.Backward == 2));
            }
            Assert.AreEqual(4, RoadType.ToolbarMiddles.Length);
            for (int tile = 0; tile < RoadType.Toolbar.Length; tile++)
            {
                RoadType plain = RoadType.Toolbar[tile];
                for (int middle = 0; middle < RoadType.ToolbarMiddles.Length; middle++)
                {
                    RoadType made = RoadType.Offered(tile, middle);
                    Assert.AreEqual(plain.Forward, made.Forward);
                    Assert.AreEqual(plain.Backward, made.Backward);
                    Assert.AreEqual(plain.Group, made.Group);
                    // Only a two-way street or avenue takes the choice; a one-way road has no middle, and a highway keeps its median.
                    if (plain.OneWay || plain.Group == RoadType.Highway) Assert.AreSame(plain, made);
                    else Assert.AreEqual(RoadType.ToolbarMiddles[middle], made.Middle, plain.Id);
                    // Whatever it is, it can be drawn, crossed, built, saved and read back.
                    var drawn = new EditableMap();
                    Assert.IsNull(drawn.TryAdd(P(-300, 0), P(300, 0), made, true), made.Id);
                    Assert.IsNull(drawn.TryAdd(P(0, -250), P(0, 250), T("s2"), true), made.Id);
                    World laid = drawn.ToWorld();
                    Assert.AreEqual(made.Middle == RoadType.Trees, laid.Medians.Count > 0 && laid.Medians.All(m => m.Planted), made.Id);
                    Assert.AreEqual(made.Middle == RoadType.Grass || made.Middle == RoadType.Trees, laid.Medians.Count > 0, made.Id);
                    Assert.AreEqual(drawn.Serialize(), EditableMap.Parse(drawn.Serialize()).Serialize(), made.Id);
                    Assert.AreSame(made, RoadType.ById(made.Id));
                }
            }
            // A highway: one to four lanes one-way, and two lanes each way.
            List<RoadType> highways = RoadType.Toolbar.Where(t => t.Group == RoadType.Highway).ToList();
            for (int lanes = 1; lanes <= 4; lanes++) Assert.AreEqual(1, highways.Count(t => t.OneWay && t.Forward == lanes));
            Assert.AreEqual(1, highways.Count(t => t.Forward == 2 && t.Backward == 2));
            Assert.AreEqual(5, highways.Count);
            // Each of them can be drawn, crossed by a street, built, saved and read back.
            foreach (RoadType type in RoadType.Toolbar)
            {
                var map = new EditableMap();
                Assert.IsNull(map.TryAdd(P(-300, 0), P(300, 0), type, true), type.Id);
                Assert.IsNull(map.TryAdd(P(0, -250), P(0, 250), T("s2"), true), type.Id);
                World world = map.ToWorld();
                Assert.AreEqual(type.Lanes * 2 + 4, world.Lanes.Count(l => l.Kind == LaneKind.Road && l.Slot >= 0), type.Id);
                Assert.AreEqual(map.Serialize(), EditableMap.Parse(map.Serialize()).Serialize(), type.Id);
                Assert.IsTrue(RoadType.All.Contains(type));
            }
            // The roads that left the toolbar still load from older drawings.
            Assert.IsNotNull(RoadType.ById("a2"));
            Assert.IsNotNull(RoadType.ById("a4b"));
        }

        [Test]
        public void ARoadBuiltOnFromOneLaneCarriesThatLaneOn()
        {
            // Two lanes one-way, carrying on as one lane. Left to itself the left lane carries on and the right one ends.
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-300, 0), P(0, 0), T("a1x2"), true));
            Assert.IsNull(map.TryAdd(P(0, 0), P(300, 0), T("a1"), true));
            Func<EditableMap, Lane> carriesOn = m => m.ToWorld().Lanes.Single(l => l.Kind == LaneKind.Road && l.Path.At(0).X < -200 && l.Connectors != null);
            Assert.AreEqual(0, map.LaneTieAt(P(0, 0)));
            Assert.AreEqual(0, carriesOn(map).Slot);
            // Built on from the right lane, it is the right lane that carries on, and the left one that ends and moves over.
            Assert.IsTrue(map.SetLaneTie(P(0, 0), 1));
            Assert.AreEqual(1, map.LaneTieAt(P(0, 0)));
            World world = map.ToWorld();
            Assert.AreEqual(1, carriesOn(map).Slot);
            Lane ends = world.Lanes.Single(l => l.Kind == LaneKind.Road && l.Path.At(0).X < -200 && l.Connectors == null);
            Assert.AreEqual(0, ends.Slot);
            Assert.AreEqual(1, ends.MergeSide, "it merges to its right");
            Assert.Less(ends.Length, 280, "ending before the two roads meet");
            // It is kept when the map is saved, copied and when the wider road is cut by another.
            EditableMap loaded = EditableMap.Parse(map.Serialize());
            Assert.AreEqual(1, loaded.LaneTieAt(P(0, 0)));
            Assert.AreEqual(1, map.Clone().LaneTieAt(P(0, 0)));
            // Traffic gets through, the left lane's cars moving over in good time.
            var sim = new Simulation(world, 4);
            sim.ArrivalsPerMinute = 10;
            Grid.Run(sim, 240, () => { foreach (Car c in sim.Cars) c.Drv.Compliance = 1; });
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(sim.Left, 40);

            // The other way about: one lane carrying on as two. The lane it leads into starts where they meet, and the other a little way on.
            var wider = new EditableMap();
            Assert.IsNull(wider.TryAdd(P(-300, 0), P(0, 0), T("a1"), true));
            Assert.IsNull(wider.TryAdd(P(0, 0), P(300, 0), T("a1x2"), true));
            foreach (int tie in new[] { 0, 1 })
            {
                Assert.IsTrue(wider.SetLaneTie(P(0, 0), tie));
                World w = wider.ToWorld();
                List<Lane> two = w.Lanes.Where(l => l.Kind == LaneKind.Road && l.Path.At(l.Length).X > 200).ToList();
                Assert.AreEqual(2, two.Count);
                Lane fed = two.Single(l => l.Preds.Count > 0), gained = two.Single(l => l.Preds.Count == 0);
                Assert.AreEqual(tie, fed.Slot, "the lane the single lane leads into");
                Assert.AreEqual(1 - tie, gained.Slot);
                Assert.Less(gained.Path.At(0).X, 20, "the new lane starts with its road: the road is the width it was drawn, from end to end");
                var run = new Simulation(w, 5);
                run.ArrivalsPerMinute = 10;
                bool used = false;
                Grid.Run(run, 200, () => { foreach (Car c in run.Cars) { c.Drv.Compliance = 1; used |= c.Lane == gained.Id; } });
                Assert.AreEqual(0, run.Crashes);
                Assert.Greater(run.Left, 30);
                Assert.IsTrue(used, "traffic spreads into the new lane");
            }
        }

        [Test]
        public void ARoadBuiltOnFromALaneStartsWhereThatLaneIs()
        {
            // Two lanes each way, stopping in open ground. A one-lane one-way road is built on from the outer of the two lanes that leave.
            var map = new EditableMap { Bound = 500 };
            Assert.IsNull(map.TryAdd(P(-500, 0), P(0, 0), T("s4"), true));
            Vec[] line;
            List<Vec> meets;
            Assert.IsNull(map.TryAdd(P(0, 0), P(500, -120), T("s1"), true, null, 0, out line, out meets, 1));
            // It starts beside the point the wide road ends at, where the outer lane is: not at the middle of the road.
            double outerLane = -NetworkBuilder.LaneW * 1.5;
            Assert.AreEqual(0, line[0].X, 0.01);
            Assert.AreEqual(outerLane, line[0].Y, 0.01);
            World world = map.ToWorld();
            Assert.IsTrue(world.Nodes.All(n => !n.Controlled), "no light: the lane simply carries on");
            Func<World, List<Lane>> eastbound = w => w.Lanes.Where(l => l.Kind == LaneKind.Road && l.Path.At(0).X < -400 && Math.Abs(l.Path.At(0).Y) < 9 && l.Path.At(0).Y < 0).OrderBy(l => l.Slot).ToList();
            List<Lane> east = eastbound(world);
            Assert.AreEqual(2, east.Count);
            Assert.IsNull(east[0].Connectors, "the inner lane, which nothing has been built on from, ends before the join");
            Assert.Less(east[0].Length, 480);
            Lane on = world.Lanes[world.Lanes[east[1].Connectors.First(c => c >= 0)].Next];
            double slope = Math.Atan2(-120, 500);
            Assert.AreEqual(outerLane + NetworkBuilder.FreeRadius * Math.Sin(slope), on.Path.At(0).Y, 0.3, "the new road sets off from the end of the outer lane");
            Assert.AreEqual(NetworkBuilder.FreeRadius * Math.Cos(slope), on.Path.At(0).X, 0.3);
            // The pavement of the lane left over still runs to the end of the road, for building on from later.
            Strip pavement = world.Surfaces.First(sf => sf.Right.Any(v => v.X < -400 && v.Y < -1));
            Assert.Less(pavement.Right.Where(v => v.X > -30).Max(v => v.Y), -NetworkBuilder.LaneW * 2 + 0.3);
            // That lane still has its arrow, and the two lanes that set out have their rings; the lane built on from has none.
            List<EditableMap.LaneEnd> open = map.LaneEnds().Where(e => Math.Abs(e.Node.X) < 1).ToList();
            Assert.AreEqual(3, open.Count);
            Assert.AreEqual(0, open.Single(e => e.Leaving).Lane);
            Assert.AreEqual(2, open.Count(e => !e.Leaving));
            Assert.IsFalse(map.Faults().Any(f => Math.Abs(f.At.X) < 1), "a road half built on is not marked as a mistake");

            // A second road from the inner lane makes a fork: each lane goes its own way, however close together the two roads set off.
            Assert.IsNull(map.TryAdd(P(0, 0), P(500, -40), T("s1"), true, null, 0, out line, out meets, 0));
            Assert.AreEqual(-NetworkBuilder.LaneW / 2, line[0].Y, 0.01);
            world = map.ToWorld();
            Assert.IsTrue(world.Nodes.All(n => !n.Controlled));
            east = eastbound(world);
            List<int> roads = east.Select(l => world.Lanes[world.Lanes[l.Connectors.Single(c => c >= 0)].Next].Road).ToList();
            Assert.AreEqual(2, roads.Distinct().Count(), "each lane leads on to a road of its own");
            Assert.IsFalse(map.LaneEnds().Any(e => Math.Abs(e.Node.X) < 1 && e.Leaving));

            // And a road brought in to the inner of the two lanes that set out.
            Assert.IsNull(map.TryAdd(P(500, 150), P(0, 0), T("s1"), true, null, 0, out line, out meets, -1, 0));
            Assert.AreEqual(NetworkBuilder.LaneW / 2, line[line.Length - 1].Y, 0.01, "it ends where that lane starts");
            world = map.ToWorld();
            Assert.IsTrue(world.Nodes.All(n => !n.Controlled));
            Lane arriving = world.Lanes.Single(l => l.Kind == LaneKind.Road && l.Path.At(0).X > 400 && l.Path.At(0).Y > 100);
            Lane fed = world.Lanes[world.Lanes[arriving.Connectors.Single(c => c >= 0)].Next];
            Assert.AreEqual(0, fed.Slot, "into the lane next to the middle of the road");
            Assert.Greater(fed.Path.At(0).Y, 0);
            Assert.AreEqual(1, map.LaneEnds().Count(e => Math.Abs(e.Node.X) < 1), "only the outer lane that sets out is still open");
            // It is all kept when the map is saved and read back, or copied.
            Assert.AreEqual(map.Serialize(), EditableMap.Parse(map.Serialize()).Serialize());
            Assert.AreEqual(1, EditableMap.Parse(map.Serialize()).LaneEnds().Count(e => Math.Abs(e.Node.X) < 1));
            Assert.AreEqual(1, map.Clone().LaneEnds().Count(e => Math.Abs(e.Node.X) < 1));

            // Traffic drives it: in at the west and out along the two roads, and in along the third and out at the west.
            var sim = new Simulation(world, 6);
            sim.ArrivalsPerMinute = 8;
            Grid.Run(sim, 400, () => { foreach (Car c in sim.Cars) c.Drv.Compliance = 1; });
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(sim.Left, 40);

            // Taking one of the roads away gives its lane its arrow back.
            Assert.IsTrue(map.RemoveNear(P(250, -20)));
            Assert.AreEqual(0, map.LaneEnds().Single(e => Math.Abs(e.Node.X) < 1 && e.Leaving).Lane);
            Assert.DoesNotThrow(() => map.ToWorld());
            // And taking away the road they were all built on from leaves plain road ends, with nothing remembered.
            Assert.IsTrue(map.RemoveNear(P(-250, 0)));
            Assert.IsFalse(map.Serialize().Contains("LA:") || map.Serialize().Contains("LB:"));
        }

        [Test]
        public void RoadsThatPartAtAFewDegreesLeaveNoSpikeOfPavement()
        {
            // An avenue with a turning lane, and a road built on from each of the lanes that leave its end, one of them
            // setting off only a few degrees from straight on. The corner between two edges that run nearly side by side
            // was once drawn out to the far-off point where they would meet: the player saw it as a white line right across the avenue.
            foreach (double rise in new[] { 5.0, 14, 30, -14 })
            {
                var map = new EditableMap { Bound = 600 };
                Vec[] line;
                List<Vec> meets;
                Assert.IsNull(map.TryAdd(P(-300, 0), P(0, 0), RoadType.With(T("a4p"), 2, 2, RoadType.TurnLane), true));
                Assert.IsNull(map.TryAdd(P(0, 0), P(200, rise), T("a1"), true, null, 0, out line, out meets, 0));
                Assert.IsNull(map.TryAdd(P(0, 0), P(160, -60), T("a1"), true, null, 0, out line, out meets, 1));
                Node join = map.ToWorld().Nodes.Single(n => n.Arms.Count == 3);
                foreach (Vec v in join.Box) Assert.Less(Geo.Hypot(v.X - join.Pos.X, v.Y - join.Pos.Y), 25, "pavement at " + v.X + ", " + v.Y + " with a rise of " + rise);
                foreach (Vec[] corner in join.Corners) foreach (Vec v in corner) Assert.Less(Geo.Hypot(v.X - join.Pos.X, v.Y - join.Pos.Y), 25, "curb with a rise of " + rise);
            }
        }

        [Test]
        public void ShortPiecesCanBeBuiltOneAfterAnother()
        {
            // Two lanes one way; a piece 12 m long built on from the left lane; two lanes built on from that, 48 m long; and
            // a 12 m piece from the right lane of those. The player wants to work this finely. It used to be refused twice
            // over: the end of a short piece fell back on the point it started from, and the junctions were "too close together".
            var map = new EditableMap { Bound = 300 };
            Vec[] line;
            List<Vec> meets;
            Assert.IsNull(map.TryAdd(P(-300, 0), P(0, 0), T("a1x2"), true));
            Assert.IsNull(map.TryAdd(P(0, 0), P(12, 0), T("a1"), true, null, 0, out line, out meets, 0), "a 12 m piece");
            Assert.AreEqual(12, map.Nodes[map.Segments[1].B].X, 0.01, "it ends where it was drawn to");
            Assert.IsNull(map.TryAdd(P(12, 0), P(60, -8), T("a1x2"), true, null, 0, out line, out meets, 0), "two lanes built on from it");
            Assert.IsNull(map.TryAdd(P(60, -8), P(72, -10), T("a1"), true, null, 0, out line, out meets, 1), "and another short piece");
            Assert.IsNull(map.TryAdd(P(72, -10), P(300, -40), T("a1"), true), "carried on to the edge");
            Assert.IsNotNull(map.TryAdd(P(200, 200), P(203, 200), T("a1"), true), "but not a piece shorter than a car");
            World world = map.ToWorld();
            Assert.IsTrue(world.Nodes.All(n => !n.Controlled));
            foreach (Lane lane in world.Lanes) Assert.Greater(lane.Length, 1, "no lane of no length");
            var sim = new Simulation(world, 3);
            sim.ArrivalsPerMinute = 12;
            Grid.Run(sim, 300, () => { foreach (Car c in sim.Cars) c.Drv.Compliance = 1; });
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(sim.Left, 30, "traffic drives through the short pieces");
            // An intersection with a light still keeps its room: a road cannot cross 10 m from another crossing.
            var cross = new EditableMap();
            Assert.IsNull(cross.TryAdd(P(-200, 0), P(200, 0), T("a4p"), true));
            Assert.IsNull(cross.TryAdd(P(0, -200), P(0, 200), T("a4p"), true));
            cross.TryAdd(P(30, -200), P(30, 200), T("a4p"), true);
            foreach (Node a in cross.ToWorld().Nodes) foreach (Node b in cross.ToWorld().Nodes) if (a.Id != b.Id && a.Controlled && b.Controlled) Assert.Greater(Geo.Hypot(a.Pos.X - b.Pos.X, a.Pos.Y - b.Pos.Y), 30);
        }

        [Test]
        public void ARoadHasOnlyTheLanesItWasDrawnWith()
        {
            // One lane one-way, with another one-lane road brought in alongside and one taken off. Whatever joins it, it stays one lane.
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-500, 0), P(500, 0), T("a1"), true));
            Assert.IsNull(map.TryAdd(P(-300, -120), P(-100, 0), T("a1"), true));
            Assert.IsNull(map.TryAdd(P(150, 0), P(350, -120), T("a1"), true));
            World world = map.ToWorld();
            Assert.IsTrue(world.Nodes.All(n => !n.Controlled));
            foreach (double x in new[] { -400.0, -60, 0, 100, 300 })
            {
                Assert.AreEqual(1, world.Lanes.Count(l => l.Kind == LaneKind.Road && Math.Abs(l.Path.At(l.Length / 2).Y) < 3 && l.Path.At(0).X < x && l.Path.At(l.Length).X > x), "lanes of the road at " + x);
            }
            var sim = new Simulation(world, 2);
            sim.ArrivalsPerMinute = 10;
            Grid.Run(sim, 400, () => { foreach (Car c in sim.Cars) c.Drv.Compliance = 1; });
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(sim.Left, 30);
        }

        [Test]
        public void ARoadThatStopsIsPaintedToItsEnd()
        {
            // A two-way street stopping short of the edge of the map: traffic turns round at the end of it, across the yellow line.
            var map = new EditableMap { Bound = 400 };
            Assert.IsNull(map.TryAdd(P(-400, 0), P(100, 0), T("s4"), true));
            World world = map.ToWorld();
            Node end = world.Nodes.Single(n => n.DeadEnd);
            Assert.Greater(world.Lanes.Count(l => l.Kind == LaneKind.Connector && l.Node == end.Id), 0, "vehicles turn round there");
            // The edge lines, the yellow lines and the lane lines all reach the end of the pavement.
            Assert.AreEqual(2, world.Markings.Count(m => m.Yellow && m.Pts.Max(v => v.X) > 99.5));
            Assert.AreEqual(2, world.Markings.Count(m => !m.Yellow && m.DashOn == 0 && m.Pts.Max(v => v.X) > 99.5));
            Assert.AreEqual(2, world.Markings.Count(m => m.DashOn > 0 && m.Pts.Max(v => v.X) > 99.5));
            Assert.AreEqual(100, end.Box.Max(v => v.X), 0.01, "and the pavement stops where the road was drawn to");
            // A one-way road's lanes run right to its end: nothing turns round there, so no room is kept for it.
            var oneWay = new EditableMap { Bound = 400 };
            Assert.IsNull(oneWay.TryAdd(P(-400, 0), P(100, 0), T("s1x2"), true));
            World one = oneWay.ToWorld();
            foreach (Lane lane in one.Lanes.Where(l => l.Kind == LaneKind.Road)) Assert.AreEqual(100, lane.Path.At(lane.Length).X, 0.01);
        }

        [Test]
        public void EveryLaneAtAnOpenRoadEndCanBeFound()
        {
            // Two lanes each way with a median, ending in open ground at the east. Two lanes leave there, on the south side; two set out, on the north.
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-300, 0), P(100, 0), T("a4"), true));
            List<EditableMap.LaneEnd> east = map.LaneEnds().Where(e => e.Node.X > 0).ToList();
            Assert.AreEqual(4, east.Count);
            List<EditableMap.LaneEnd> leave = east.Where(e => e.Leaving).OrderBy(e => e.Lane).ToList(), setOut = east.Where(e => !e.Leaving).OrderBy(e => e.Lane).ToList();
            Assert.AreEqual(2, leave.Count);
            Assert.AreEqual(-(1.5 + NetworkBuilder.LaneW / 2), leave[0].At.Y, 0.01, "the lane next to the median");
            Assert.AreEqual(-(1.5 + NetworkBuilder.LaneW * 1.5), leave[1].At.Y, 0.01);
            Assert.AreEqual(0, Math.Sin(leave[0].Heading), 1e-6);
            Assert.Greater(Math.Cos(leave[0].Heading), 0.99, "heading east, out of the road");
            Assert.AreEqual(1.5 + NetworkBuilder.LaneW / 2, setOut[0].At.Y, 0.01);
            Assert.Less(Math.Cos(setOut[0].Heading), -0.99, "heading west, into it");
            Assert.AreEqual(2, leave[0].Lanes);
            // They agree with the lanes the network builds.
            World world = map.ToWorld();
            foreach (EditableMap.LaneEnd end in leave) Assert.IsTrue(world.Lanes.Any(l => l.Kind == LaneKind.Road && Math.Abs(l.Path.At(l.Length / 2).Y - end.At.Y) < 0.05));
            // On the edge of a map with an edge, a road end is where traffic comes and goes, not somewhere to build on from.
            map.Bound = 300;
            Assert.IsTrue(map.LaneEnds().All(e => e.Node.X > 0));
            // A one-way road sits across its line: both its lanes leave from its far end.
            var oneWay = new EditableMap();
            Assert.IsNull(oneWay.TryAdd(P(-200, 0), P(0, 0), T("a1x2"), true));
            List<EditableMap.LaneEnd> far = oneWay.LaneEnds().Where(e => e.Node.X > -100).OrderBy(e => e.Lane).ToList();
            Assert.IsTrue(far.Count == 2 && far.All(e => e.Leaving));
            Assert.AreEqual(NetworkBuilder.LaneW / 2, far[0].At.Y, 0.01, "the left lane is on the left");
            Assert.AreEqual(-NetworkBuilder.LaneW / 2, far[1].At.Y, 0.01);
            // And partway along, the lane under a point.
            Vec at;
            double heading;
            int lane, lanes;
            Assert.IsTrue(oneWay.LaneAt(P(-100, -1.5), out at, out heading, out lane, out lanes));
            Assert.AreEqual(1, lane);
            Assert.AreEqual(2, lanes);
            Assert.AreEqual(-NetworkBuilder.LaneW / 2, at.Y, 0.01);
            Assert.IsTrue(map.LaneAt(P(0, 4), out at, out heading, out lane, out lanes));
            Assert.Less(Math.Cos(heading), -0.99, "north of the median the traffic runs west");
            Assert.IsFalse(map.LaneAt(P(0, 150), out at, out heading, out lane, out lanes));
        }

        [Test]
        public void ALaneCanBeTurnedRound()
        {
            // A one-way street with a single lane, drawn west to east. Turned round it runs east to west, where it lay.
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-200, 0), P(200, 0), T("s1"), true));
            Assert.IsTrue(map.CouldReverseLane(P(0, 0)));
            Assert.IsTrue(Eastbound(RoadLanes(map).Single()));
            Assert.IsNull(map.TryReverseLane(P(0, 0), false), "trying it changes nothing");
            Assert.IsTrue(Eastbound(RoadLanes(map).Single()));
            Assert.IsNull(map.TryReverseLane(P(0, 0), true));
            Lane only = RoadLanes(map).Single();
            Assert.IsFalse(Eastbound(only));
            Assert.AreEqual(0, only.Path.At(only.Length / 2).Y, 0.01, "in the same place");
            Assert.AreEqual("s1", map.Segments[0].Type.Id);
            Assert.IsNull(map.TryReverseLane(P(0, 0), true));
            Assert.IsTrue(Eastbound(RoadLanes(map).Single()), "and back again");

            // Two lanes one way: turn one round and it is a two-way street, on the same pavement.
            var two = new EditableMap();
            Assert.IsNull(two.TryAdd(P(-200, 0), P(200, 0), T("a1x2"), true));
            Assert.IsNull(two.TryReverseLane(P(0, 1.5), true));
            Assert.AreEqual(1, two.Segments[0].Type.Forward);
            Assert.AreEqual(1, two.Segments[0].Type.Backward);
            List<Lane> lanes = RoadLanes(two);
            Assert.AreEqual(2, lanes.Count);
            Lane east = lanes.Single(Eastbound), west = lanes.Single(l => !Eastbound(l));
            Assert.AreEqual(-NetworkBuilder.LaneW / 2, east.Path.At(east.Length / 2).Y, 0.01, "traffic keeps to the right");
            Assert.AreEqual(NetworkBuilder.LaneW / 2, west.Path.At(west.Length / 2).Y, 0.01);

            // And a two-way street gives up a lane to become one-way, either way round.
            Assert.IsNull(two.TryReverseLane(P(0, 2), true));
            Assert.IsTrue(two.Segments[0].Type.OneWay);
            lanes = RoadLanes(two);
            Assert.AreEqual(2, lanes.Count);
            Assert.IsTrue(lanes.All(Eastbound), "the westbound lane was the one turned round");
            Assert.AreEqual(NetworkBuilder.LaneW / 2, lanes.Max(l => l.Path.At(l.Length / 2).Y), 0.01, "still on the same pavement");
            Assert.IsNull(two.TryReverseLane(P(0, 1.5), true));
            Assert.IsNull(two.TryReverseLane(P(0, -2), true));
            lanes = RoadLanes(two);
            Assert.IsTrue(lanes.Count == 2 && lanes.All(l => !Eastbound(l)), "the eastbound lane turned round leaves both going west");

            // On a wider road one lane changes sides: two each way becomes three and one, and the median stays.
            var wide = new EditableMap();
            Assert.IsNull(wide.TryAdd(P(-200, 0), P(200, 0), T("a4"), true));
            Assert.IsNull(wide.TryReverseLane(P(0, 4), true));
            Assert.AreEqual(3, wide.Segments[0].Type.Forward);
            Assert.AreEqual(1, wide.Segments[0].Type.Backward);
            Assert.Greater(wide.Segments[0].Type.Median, 0);
            Assert.AreEqual(3, RoadLanes(wide).Count(Eastbound));
            Assert.AreEqual(wide.Serialize(), EditableMap.Parse(wide.Serialize()).Serialize());
            // No more than four lanes one way.
            Assert.IsNull(wide.TryChangeLanes(P(0, -4), 1, true));
            StringAssert.Contains("up to", wide.TryReverseLane(P(0, 4), true));

            // Not the lane down the middle, not an added lane, and not a roundabout's ring.
            var middle = new EditableMap();
            Assert.IsNull(middle.TryAdd(P(-250, 0), P(250, 0), T("a4t"), true));
            Assert.IsFalse(middle.CouldReverseLane(P(0, 0.3)));
            Assert.IsNotNull(middle.TryReverseLane(P(0, 0.3), true));
            Assert.IsNull(middle.TryAddLane(P(-100, -11), P(60, -11), true));
            Vec[] added = middle.AddedLanes().Single();
            Assert.IsFalse(middle.CouldReverseLane(added[added.Length / 2]));
            Assert.IsNotNull(middle.TryReverseLane(added[added.Length / 2], true));
            EditableMap ring = CrossroadsRoundabout("s2", 28);
            Assert.IsFalse(ring.CouldReverseLane(P(19.8, 19.8)));
            StringAssert.Contains("roundabout", ring.TryReverseLane(P(19.8, 19.8), true));

            // In a grid of one-way streets, turning one street round leaves a grid that still builds and has no dead spots it did not have.
            var grid = new EditableMap();
            for (int i = -1; i <= 1; i++)
            {
                Assert.IsNull(grid.TryAdd(P(-200, i * 100), P(200, i * 100), T("s1"), true));
                Assert.IsNull(grid.TryAdd(P(i * 100, -200), P(i * 100, 200), T("s1"), true));
            }
            Assert.IsNull(grid.TryReverseLane(P(50, 0), true), "one block of the middle street");
            World built = grid.ToWorld();
            Assert.IsTrue(built.Lanes.Any(l => l.Kind == LaneKind.Road && !Eastbound(l) && Math.Abs(l.Path.At(l.Length / 2).Y) < 1 && Math.Abs(l.Path.At(l.Length / 2).X - 50) < 40));
        }

        [Test]
        public void AnAddedLaneCanBeMadeLongerOrShorterFromEitherEnd()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-300, 0), P(300, 0), T("s2"), true));
            // A lane along the south side, where the traffic runs east, from 100 m west of the middle to 60 m east of it.
            Assert.IsNull(map.TryAddLane(P(-100, -5), P(60, -5), true));
            Vec[] lane = map.AddedLanes().Single();
            Assert.AreEqual(-100, lane[0].X, 1, "it runs the way its traffic does");
            Assert.AreEqual(60, lane[lane.Length - 1].X, 1);
            Assert.Less(lane[0].Y, -NetworkBuilder.LaneW, "outside the eastbound lane");
            double before = map.Cost();

            // Its far end slid on east: the lane is longer, and costs more.
            Vec on = lane[lane.Length / 2];
            Assert.IsNull(map.TryMoveLaneEnd(on, false, P(150, -8), false), "trying it changes nothing");
            Assert.AreEqual(60, map.AddedLanes().Single().Last().X, 1);
            Assert.IsNull(map.TryMoveLaneEnd(on, false, P(150, -8), true));
            lane = map.AddedLanes().Single();
            Assert.AreEqual(-100, lane[0].X, 1);
            Assert.AreEqual(150, lane[lane.Length - 1].X, 1);
            Assert.Greater(map.Cost(), before);

            // Its near end slid east as well: shorter, from the other end.
            on = lane[lane.Length / 2];
            Assert.IsNull(map.TryMoveLaneEnd(on, true, P(20, 3), true), "anywhere near the road will do: it goes to the nearest place along it");
            lane = map.AddedLanes().Single();
            Assert.AreEqual(20, lane[0].X, 1);
            Assert.AreEqual(150, lane[lane.Length - 1].X, 1);
            Assert.Less(lane[0].Y, -NetworkBuilder.LaneW, "still on the side it was on");

            // Not shorter than a lane can be, and not off the road.
            on = lane[lane.Length / 2];
            string saved = map.Serialize();
            StringAssert.Contains("short", map.TryMoveLaneEnd(on, true, P(140, -5), true));
            Assert.IsNotNull(map.TryMoveLaneEnd(on, true, P(20, -200), true));
            Assert.IsNotNull(map.TryMoveLaneEnd(P(0, 5), true, P(20, -5), true), "there is no added lane on the other side");
            Assert.AreEqual(saved, map.Serialize());
            Assert.DoesNotThrow(() => map.ToWorld());

            // A lane that runs on from one piece of a road to the next is one lane, with two ends.
            var chain = new EditableMap();
            Assert.IsNull(chain.TryAdd(P(-300, 0), P(0, 0), T("s2"), true));
            Assert.IsNull(chain.TryAdd(P(0, 0), P(300, 60), T("s2"), true));
            Assert.IsNull(chain.TryAddLane(P(-150, -5), P(150, 24), true));
            Vec[] both = chain.AddedLanes().Single();
            Assert.Less(both[0].X, -140);
            Assert.Greater(both[both.Length - 1].X, 140);
            Assert.IsNull(chain.TryMoveLaneEnd(both[both.Length / 2], false, P(220, 38), true));
            Assert.Greater(chain.AddedLanes().Single().Last().X, 210);
        }

        [Test]
        public void AMedianMakesWayForLeftTurnLanes()
        {
            // A divided avenue, two lanes each way, crossed by a street: the grass stops short of the
            // crossing on each side, and a lane for turning left takes its place there.
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-250, 0), P(250, 0), T("a4b"), true));
            Assert.IsNull(map.TryAdd(P(0, -200), P(0, 200), T("s2"), true));
            Assert.AreEqual(5 * NetworkBuilder.LaneW, T("a4b").Width, 1e-9);
            StringAssert.Contains("median and left-turn lanes", T("a4b").Name);
            World world = map.ToWorld();
            Node light = world.Nodes.Single(n => n.Arms.Count == 4);
            Assert.AreEqual(2, world.Medians.Count, "a median each side of the crossing");
            foreach (Strip median in world.Medians)
            {
                double near = median.Left.Min(q => Math.Abs(q.X)), far = median.Left.Max(q => Math.Abs(q.X));
                Assert.Greater(near, 85, "it stops before the road widens for the turning lane");
                Assert.Less(near, 125);
                Assert.Greater(far, 225, "and runs all the way out to the edge of the map, where nobody turns");
                Assert.AreEqual(NetworkBuilder.LaneW - 0.6, Math.Abs(median.Left[0].Y - median.Right[0].Y), 0.01, "a lane wide, less the paint");
            }

            // Arriving from the west: two lanes that go on, and in the gap where the median was a lane that only turns left.
            var arriving = world.Lanes.Where(l => l.Kind == LaneKind.Road && l.Node == light.Id && l.Path.At(0).X < -20).OrderByDescending(l => l.Path.At(l.Length).Y).ToList();
            Assert.AreEqual(3, arriving.Count);
            Lane turning = arriving[0];
            Assert.AreEqual(-1, turning.Slot);
            Assert.AreEqual(0, turning.Path.At(turning.Length).Y, 0.05, "it lies along the middle of the road");
            Assert.IsTrue(turning.Allows(Turn.Left) && !turning.Allows(Turn.Straight) && !turning.Allows(Turn.Right));
            Assert.Less(turning.Length, 90);
            Assert.IsTrue(arriving.Skip(1).All(l => !l.Allows(Turn.Left)), "the other lanes no longer turn left");
            // No median lies where the turning lane does.
            foreach (Strip median in world.Medians) Assert.IsFalse(median.Left.Any(q => Math.Abs(q.X) < Math.Abs(turning.Path.At(0).X) + 10));

            var sim = new Simulation(world, 6);
            sim.ArrivalsPerMinute = 18;
            int used = 0;
            Grid.Run(sim, 420, () =>
            {
                foreach (Car c in sim.Cars)
                {
                    c.Drv.Compliance = 1;
                    if (c.Lane == turning.Id) used++;
                }
            });
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(used, 0, "traffic turning left waits in it");
            Assert.Greater(sim.Left, 60);

            // It saves and loads; and with no junction to turn at, the median simply runs the whole way.
            EditableMap loaded = EditableMap.Parse(map.Serialize());
            Assert.AreEqual(map.Serialize(), loaded.Serialize());
            var alone = new EditableMap();
            Assert.IsNull(alone.TryAdd(P(-250, 0), P(250, 0), T("a4b"), true));
            World plain = alone.ToWorld();
            Assert.AreEqual(4, plain.Lanes.Count(l => l.Kind == LaneKind.Road));
            Assert.AreEqual(1, plain.Medians.Count);
        }

        [Test]
        public void LeftTurnLanesGoInAndOutOfAMedian()
        {
            // An avenue with a plain median, and a side street off it.
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-250, 0), P(250, 0), T("a4"), true));
            Assert.IsNull(map.TryAdd(P(0, 0), P(0, 200), T("s2"), true));
            Assert.IsTrue(map.MedianAt(P(-100, 4)));
            Assert.IsTrue(map.CouldHaveMiddleLane(P(-100, 4)));
            Assert.IsFalse(map.MiddleLaneAt(P(-100, 0.2)), "a plain median is not a lane");
            Assert.IsNull(map.TrySetMiddleLane(P(-100, 4), true, false), "trying it changes nothing");
            Assert.IsTrue(map.Segments.All(s => !s.Type.Bays));
            Assert.IsNull(map.TrySetMiddleLane(P(-100, 4), true, true));
            EditSegment west = map.Segments.Single(s => map.Nodes[s.A].X < -200 || map.Nodes[s.B].X < -200);
            Assert.AreEqual("a4b", west.Type.Id, "the median stays, and makes way for the turning lanes");
            Assert.IsFalse(map.CouldHaveMiddleLane(P(-100, 4)), "it has them now");
            Assert.IsFalse(map.Segments.Single(s => map.Nodes[s.A].X > 200 || map.Nodes[s.B].X > 200).Type.Bays, "only as far as the junction");
            // Eastbound traffic turns left into the side street from the gap in the median.
            World world = map.ToWorld();
            Assert.AreEqual(1, world.Lanes.Count(l => l.Kind == LaneKind.Road && l.Slot == -1));
            // The pointer over the median finds it, and taking the turning lanes out leaves the median as it was.
            Assert.IsTrue(map.MiddleLaneAt(P(-100, 0.5)));
            Assert.IsNull(map.TrySetMiddleLane(P(-100, 0.5), false, true));
            Assert.AreEqual("a4", west.Type.Id == "a4" ? "a4" : map.Segments.First(s => map.Nodes[s.A].X < -200 || map.Nodes[s.B].X < -200).Type.Id);
            // A road that is not on the toolbar's list gets them too, and is saved under a code of its own.
            Assert.IsNull(map.TryChangeLanes(P(-100, -5), 1, true));
            Assert.IsNull(map.TrySetMiddleLane(P(-100, 4), true, true));
            EditSegment wide = map.Segments.First(s => map.Nodes[s.A].X < -200 || map.Nodes[s.B].X < -200);
            Assert.IsTrue(wide.Type.Bays);
            Assert.AreEqual(5, wide.Type.Lanes);
            StringAssert.EndsWith("-b", wide.Type.Id);
            Assert.AreEqual(map.Serialize(), EditableMap.Parse(map.Serialize()).Serialize());
            Assert.DoesNotThrow(() => map.ToWorld());
        }

        // ---------------------------------------------------------------- forks, and roads coming together

        /// <summary>A two-lane one-way road that splits into two single lanes, which go their own ways and come back together.</summary>
        public static EditableMap SplitAndRejoin(string wide = "a1x2", string narrow = "a1")
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-320, 0), P(-110, 0), T(wide), true));
            Assert.IsNull(map.TryAdd(P(-110, 0), P(0, 46), T(narrow), true), "the left branch out");
            Assert.IsNull(map.TryAdd(P(-110, 0), P(0, -46), T(narrow), true), "the right branch out");
            Assert.IsNull(map.TryAdd(P(0, 46), P(110, 0), T(narrow), true), "the left branch back");
            Assert.IsNull(map.TryAdd(P(0, -46), P(110, 0), T(narrow), true), "the right branch back");
            Assert.IsNull(map.TryAdd(P(110, 0), P(320, 0), T(wide), true));
            return map;
        }

        [Test]
        public void ATwoLaneRoadSplitsIntoTwoLanesThatGoTheirOwnWaysAndComeBack()
        {
            EditableMap map = SplitAndRejoin();
            Assert.AreEqual(0, map.Faults().Count);
            World world = map.ToWorld();
            Assert.AreEqual(0, world.Nodes.Count(n => n.Controlled), "no light and no stop sign: the lanes just part and close up");
            Node fork = world.Nodes.Single(n => n.Arms.Count == 3 && n.Pos.X < 0), join = world.Nodes.Single(n => n.Arms.Count == 3 && n.Pos.X > 0);

            // At the fork the left lane can only take the left branch and the right lane the right one.
            var arriving = world.Lanes.Where(l => l.Kind == LaneKind.Road && l.Node == fork.Id).OrderByDescending(l => l.Path.At(l.Length).Y).ToList();
            Assert.AreEqual(2, arriving.Count);
            foreach (Lane lane in arriving)
            {
                var ways = Enumerable.Range(0, Lane.Turns).Where(t => lane.Connectors[t] >= 0).ToList();
                Assert.AreEqual(1, ways.Count, "each lane has one way to go");
                Lane onto = world.Lanes[world.Lanes[lane.Connectors[ways[0]]].Next];
                Assert.AreEqual(lane == arriving[0], onto.Path.At(onto.Length / 2).Y > 0, "and it is the branch on its own side");
            }
            // Where they come back, each branch has a lane of the wide road to itself.
            var feeding = world.Lanes.Where(l => l.Kind == LaneKind.Connector && l.Node == join.Id).ToList();
            Assert.AreEqual(2, feeding.Count);
            Assert.AreNotEqual(feeding[0].Next, feeding[1].Next);
            foreach (Lane c in feeding)
            {
                Lane from = world.Lanes[c.From], onto = world.Lanes[c.Next];
                Assert.AreEqual(from.Path.At(from.Length - 30).Y > 0, onto.Path.At(5).Y > 0, "the left branch feeds the left lane");
            }

            var sim = new Simulation(world, 4);
            sim.ArrivalsPerMinute = 24;
            int left = 0, right = 0;
            Grid.Run(sim, 400, () =>
            {
                foreach (Car c in sim.Cars)
                {
                    if (Math.Abs(c.X) < 20 && c.Y > 30) left++;
                    if (Math.Abs(c.X) < 20 && c.Y < -30) right++;
                }
            });
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(left, 0, "traffic uses the left branch");
            Assert.Greater(right, 0, "and the right one");
            Assert.Greater(sim.Left, 80);
        }

        [Test]
        public void OneLaneCanForkIntoTwoRoadsAndRoadsMayPartNarrowly()
        {
            // One lane in, two roads out only 28 degrees apart: closer than roads may meet at an intersection.
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-300, 0), P(0, 0), T("h1"), true));
            Assert.IsNull(map.TryAdd(P(0, 0), P(290, 72), T("h1"), true));
            Assert.IsNull(map.TryAdd(P(0, 0), P(290, -72), T("h1"), true));
            World world = map.ToWorld();
            Assert.AreEqual(0, world.Nodes.Count(n => n.Controlled));
            Lane arriving = world.Lanes.Single(l => l.Kind == LaneKind.Road && l.Node == world.Nodes.Single(n => n.Arms.Count == 3).Id);
            Assert.AreEqual(2, Enumerable.Range(0, Lane.Turns).Count(t => arriving.Connectors[t] >= 0), "the one lane serves both roads");
            // Two lanes parting into two roads only a few degrees apart was refused. It is each lane carrying on as a road
            // of its own, which needs no room to part in: they are joined lane for lane, with nothing picked.
            var tight = new EditableMap();
            Assert.IsNull(tight.TryAdd(P(-300, 0), P(0, 0), T("a1x2"), true));
            Assert.IsNull(tight.TryAdd(P(0, 0), P(300, 15), T("a1"), true));
            Assert.IsNull(tight.TryAdd(P(0, 0), P(300, -15), T("a1"), true));
            World parted = tight.ToWorld();
            Assert.AreEqual(0, parted.Nodes.Count(n => n.Controlled));
            var onward = new HashSet<int>();
            foreach (Lane lane in parted.Lanes.Where(l => l.Kind == LaneKind.Road && l.Connectors != null))
            {
                int[] ways = lane.Connectors.Where(c => c >= 0).ToArray();
                Assert.AreEqual(1, ways.Length, "each lane has the one way on");
                Assert.IsTrue(onward.Add(parted.Lanes[parted.Lanes[ways[0]].Next].Road), "and a road to itself");
                // The left lane takes the road on the left, so the two never cross.
                PathPose end = parted.Lanes[parted.Lanes[ways[0]].Next].Path.At(250);
                Assert.AreEqual(lane.Slot == 0 ? 1 : -1, Math.Sign(end.Y), "lane in slot " + lane.Slot);
            }
            Assert.AreEqual(2, onward.Count);

            var sim = new Simulation(world, 6);
            sim.ArrivalsPerMinute = 16;
            Grid.Run(sim, 300);
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(sim.Left, 40);
        }

        [Test]
        public void RoadsMayBeBroughtTogetherBeforeTheRoadTheyFeedIsDrawn()
        {
            // Two one-way roads arriving at one point 30 degrees apart, with nothing leaving yet: allowed, and flagged until it is finished.
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-300, 80), P(0, 0), T("a1"), true));
            Assert.IsNull(map.TryAdd(P(-300, -80), P(0, 0), T("a1"), true));
            Assert.AreEqual(1, map.Faults().Count, "their traffic has nowhere to go yet");
            map.ToWorld();
            Assert.IsNull(map.TryAdd(P(0, 0), P(300, 0), T("a1x2"), true));
            Assert.AreEqual(0, map.Faults().Count);
            Assert.AreEqual(0, map.ToWorld().Nodes.Count(n => n.Controlled));
        }

        [Test]
        public void TwoWayRoadsThatMeetAtAnAngleAreStillAnIntersection()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-300, 0), P(0, 0), T("a2p"), true));
            Assert.IsNull(map.TryAdd(P(0, 0), P(250, 130), T("a2p"), true));
            Assert.IsNull(map.TryAdd(P(0, 0), P(250, -130), T("a2p"), true));
            Assert.AreEqual(1, map.ToWorld().Nodes.Count(n => n.Controlled), "a light, as before");
            // And two-way roads still may not meet as closely as a fork may.
            Assert.IsNotNull(map.TryAdd(P(0, 0), P(300, -40), T("a2p"), true));
        }

        // ---------------------------------------------------------------- the edge of the map, and dead ends

        [Test]
        public void ARoadThatStopsShortOfTheEdgeJustEndsAndTrafficTurnsRoundThere()
        {
            var map = new EditableMap { Bound = 300 };
            Assert.IsNull(map.TryAdd(P(-300, 0), P(120, 0), T("s2"), true));
            Assert.IsNotNull(map.TryAdd(P(0, 0), P(0, 400), T("s2"), false), "nothing can be built beyond the edge");
            World world = map.ToWorld();
            Assert.AreEqual(1, world.Entries.Count, "traffic comes in only where the road reaches the edge");
            Node end = world.Nodes.Single(n => n.DeadEnd);
            Assert.IsFalse(end.Terminal);
            Assert.AreEqual(120, end.Pos.X, 0.01);
            Lane arriving = world.Lanes.Single(l => l.Kind == LaneKind.Road && l.Node == end.Id);
            Assert.IsTrue(arriving.Allows(Turn.Straight), "the way on is round the turning place");
            Lane round = world.Lanes[arriving.Connectors[(int)Turn.Straight]];
            // It turns within the road: no wider than the road is, and not far past where the lanes stop.
            double furthest = 0, widest = 0;
            for (double d = 0; d <= round.Length; d += 0.5)
            {
                furthest = Math.Max(furthest, round.Path.At(d).X);
                widest = Math.Max(widest, Math.Abs(round.Path.At(d).Y));
            }
            Assert.Less(widest, NetworkBuilder.LaneW, "across the double yellow line and back, not out onto the grass");
            Assert.Less(furthest, 120.5, "and no further than the end of the road");
            Assert.AreEqual(4, end.Box.Count, "the pavement just stops, square");
            Assert.AreEqual(120, end.Box[1].X, 0.6);

            var sim = new Simulation(world, 3);
            sim.ArrivalsPerMinute = 8;
            int roundIt = 0;
            Grid.Run(sim, 300, () =>
            {
                foreach (Car c in sim.Cars) if (c.Lane == round.Id) roundIt++;
            });
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(roundIt, 0, "cars go round");
            Assert.Greater(sim.Left, 10, "and leave the way they came");

            // With no edge to the map, an open road end is still where traffic comes and goes.
            map.Bound = 0;
            World open = map.ToWorld();
            Assert.AreEqual(2, open.Entries.Count);
            Assert.AreEqual(0, open.Nodes.Count(n => n.DeadEnd));
        }

        [Test]
        public void AWideRoadAndAShortStubCanBothBeDeadEnds()
        {
            var map = new EditableMap { Bound = 300 };
            Assert.IsNull(map.TryAdd(P(-300, 0), P(150, 0), T("a4"), true));
            // A stub too short to give up any room: its traffic turns just beyond its end.
            Assert.IsNull(map.TryAdd(P(0, 0), P(0, 40), T("s2"), true));
            World world = map.ToWorld();
            Assert.AreEqual(2, world.Nodes.Count(n => n.DeadEnd));
            Node wide = world.Nodes.Single(n => n.DeadEnd && n.Pos.X > 100);
            Assert.AreEqual(2, world.Lanes.Count(l => l.Kind == LaneKind.Connector && l.Node == wide.Id), "each lane has its own way round");
            var sim = new Simulation(world, 5);
            sim.ArrivalsPerMinute = 14;
            // There is a light where the stub meets the avenue: have everyone obey it, so that any crash is the dead ends' doing.
            Grid.Run(sim, 400, () =>
            {
                foreach (Car c in sim.Cars) c.Drv.Compliance = 1;
            });
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(sim.Left, 20);
        }

        [Test]
        public void AOneWayRoadThatStopsIsUnfinishedNotAMistake()
        {
            var map = new EditableMap { Bound = 300 };
            Assert.IsNull(map.TryAdd(P(-300, 0), P(100, 0), T("s1"), true));
            // It is unfinished, which is not a mistake: nothing is ringed, its lane has an arrow to build on from, and
            // meanwhile its traffic just leaves at the end. (The player did not want unfinished roads marked as wrong.)
            Assert.AreEqual(0, map.Faults().Count);
            Assert.AreEqual(1, map.LaneEnds().Count(e => e.Leaving));
            World stops = map.ToWorld();
            Assert.IsTrue(stops.Lanes.Single(l => l.Kind == LaneKind.Road).IsExit);
            // Run on to the edge it is a through road, and nothing is wrong.
            Assert.IsNull(map.TryAdd(P(100, 0), P(300, 40), T("s1"), true));
            Assert.AreEqual(0, map.Faults().Count);
            // A two-way dead end is no fault at all.
            Assert.IsNull(map.TryAdd(P(0, 0), P(0, 150), T("s2"), true));
            Assert.AreEqual(0, map.Faults().Count);
        }

        // ---------------------------------------------------------------- levels

        /// <summary>One way of solving each level, in order.</summary>
        private static void Solve(int level, EditableMap map)
        {
            Action<Vec, Vec, string, Vec?, int> add = (p, q, id, via, height) => Assert.IsNull(map.TryAdd(p, q, T(id), true, via, height), "level " + level + ": " + id + " from " + p.X + "," + p.Y + " to " + q.X + "," + q.Y);
            switch (level)
            {
                case 0:
                    add(P(-260, 0), P(260, 60), "s2", null, 0);
                    break;
                case 1:
                    add(P(-260, 0), P(260, 0), "s2", null, 0);
                    add(P(0, -260), P(0, 260), "s2", null, 0);
                    Assert.IsNull(map.TryAddRoundabout(P(0, 0), 30, T("s2"), true));
                    break;
                case 2:
                    // Mill Road carries on north. A ramp leaves the highway alongside it and curves down to
                    // Mill Road; another leaves the end of Mill Road and curves up to run in alongside the highway.
                    add(P(0, -260), P(0, 20), "s2", null, 0);
                    add(P(-220, 130), P(0, -60), "s1", P(-75, 76), 0);
                    add(P(0, 20), P(220, 130), "s1", P(97, 101), 0);
                    break;
                case 3:
                    add(P(-60, -260), P(60, 260), "s2", null, 1);
                    break;
                case 4:
                    // One bridge over the river, a street each side of it, and the two side roads run up to those.
                    add(P(-260, 40), P(-80, 10), "s2", null, 0);
                    add(P(-80, 10), P(80, -10), "s2", null, 1);
                    add(P(80, -10), P(260, -30), "s2", null, 0);
                    add(P(-120, -260), P(-120, 16.7), "s2", null, 0);
                    add(P(130, 260), P(130, -15.6), "s2", null, 0);
                    break;
                case 5:
                    // Up to the market and down again.
                    add(P(-260, 0), P(0, 120), "s2", null, 0);
                    add(P(0, 120), P(260, 0), "s2", null, 0);
                    break;
            }
        }

        [Test]
        public void EveryLevelStartsUnsolvedAndCanBeSolvedWithinItsBudget()
        {
            for (int i = 0; i < Levels.All.Length; i++)
            {
                Level level = Levels.All[i];
                EditableMap map = level.Start();
                Assert.AreEqual(0, map.Cost(), 0.01, level.Name + ": its own roads are free");
                Assert.IsTrue(map.Segments.All(s => s.Locked));
                var missing = new System.Collections.Generic.List<string>();
                Assert.Less(level.Connected(map.ToWorld(), missing), level.RouteCount, level.Name + " should not start solved");
                Assert.Greater(missing.Count, 0);
                // The level's own roads cannot be bulldozed, or built outside the area.
                Assert.IsFalse(map.RemoveNear(map.Nodes[map.Segments[0].A]));
                Assert.IsNotNull(map.TryAdd(P(level.Half + 40, 100), P(level.Half + 40, 200), T("s2"), false));

                Solve(i, map);
                World world = map.ToWorld();
                Assert.AreEqual(level.RouteCount, level.Connected(world), level.Name + ": every route should be joined up");
                Assert.LessOrEqual(map.Cost(), level.Budget, level.Name + ": the worked solution should be affordable");
                Assert.AreEqual(level.RouteCount, level.DemandFor(world).Count);
                // What the player built can be cleared; the level's own roads stay.
                EditableMap again = EditableMap.Parse(map.Serialize());
                again.Clear();
                Assert.IsTrue(again.Segments.Count > 0 && again.Segments.All(s => s.Locked), level.Name);
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void ASolvedLevelCarriesItsTrafficToTheEnd(int index)
        {
            Level level = Levels.All[index];
            EditableMap map = level.Start();
            Solve(index, map);
            World world = map.ToWorld();
            var sim = new Simulation(world, 11) { UseRoutes = true, ArrivalsPerMinute = level.Arrivals };
            sim.Demand = level.DemandFor(world);
            Action obey = () =>
            {
                foreach (Car c in sim.Cars) c.Drv.Compliance = 1;
            };
            Assert.AreEqual(0, level.Stars(sim, map.Cost(), world), "no stars before any traffic has run");
            for (int minutes = 0; minutes < 12 && sim.Arrived < level.TripsToFinish; minutes++) Grid.Run(sim, 60, obey);
            Assert.AreEqual(0, sim.Crashes, level.Name);
            Assert.GreaterOrEqual(sim.Arrived, level.TripsToFinish, level.Name + ": not enough journeys finished in twelve minutes");
            Assert.GreaterOrEqual(level.Stars(sim, map.Cost(), world), 1, level.Name);
            TestContext.WriteLine(level.Name + ": cost " + map.Cost().ToString("F0") + " of " + level.Budget + ", slowdown " + (sim.TripSeconds / sim.TripIdeal).ToString("F2") + ", stars " + level.Stars(sim, map.Cost(), world) + ", time " + sim.Time.ToString("F0") + ", strays " + sim.Strays);
        }

        [Test]
        public void ARoadCrossesWaterOnlyOnABridge()
        {
            // A river running north and south, 40 m wide, and a lake off to the east.
            var map = new EditableMap();
            map.Waters.Add(EditableMap.River(new[] { P(0, -400), P(0, 400) }, 40));
            map.Waters.Add(EditableMap.Lake(P(250, 150), 60));
            Assert.IsTrue(map.OverWater(P(5, 100)));
            Assert.IsTrue(map.OverWater(P(250, 150)));
            Assert.IsFalse(map.OverWater(P(60, 100)));

            // On the ground: refused, with the reason, whether it crosses the water or only ends in it.
            Assert.AreEqual(EditableMap.InWater, map.TryAdd(P(-150, 0), P(150, 0), T("s2"), true));
            Assert.AreEqual(EditableMap.InWater, map.TryAdd(P(-150, 60), P(-5, 60), T("s2"), true));
            Assert.AreEqual(EditableMap.InWater, map.TryAdd(P(150, 150), P(350, 150), T("s2"), true), "nor across the lake");
            Assert.AreEqual(0, map.Segments.Count);
            // Alongside it, on dry land, is fine: but not with an edge of the road in the water.
            Assert.IsNull(map.TryAdd(P(-60, -200), P(-60, 200), T("s2"), true));
            Assert.AreEqual(EditableMap.InWater, map.TryAdd(P(22, -200), P(22, 200), T("s2"), true));

            // As a bridge it may cross, if it is long enough to be up before the water and down after it.
            Assert.AreEqual(1, map.LevelOver(P(-150, 0), P(150, 0), T("s2"), null, 0), "a road drawn across water is taken for a bridge");
            Assert.AreEqual(0, map.LevelOver(P(-150, 0), P(-90, 0), T("s2"), null, 0), "and one that stays on land is not");
            Assert.AreEqual(2, map.LevelOver(P(-150, 0), P(150, 0), T("s2"), null, 2), "a height that was asked for is kept");
            Assert.AreEqual(EditableMap.RampInWater, map.TryAdd(P(-30, 100), P(80, 100), T("s2"), true, null, 1), "started too near the bank: still climbing when it reaches the water");
            Assert.IsNull(map.TryAdd(P(-150, 0), P(150, 0), T("s2"), true, null, 1));
            // A tunnel under it too.
            Assert.IsNull(map.TryAdd(P(-200, -150), P(200, -150), T("s2"), true, null, -1));
            World world = map.ToWorld();
            Assert.AreEqual(2, world.Waters.Count);
            // A road that is there cannot be dragged into the water, nor widened into it.
            Assert.IsNull(map.TryAdd(P(60, 250), P(60, 380), T("s2"), true));
            int node = map.NodeAt(P(60, 250), 5);
            Assert.AreEqual(EditableMap.InWater, map.TryMove(node, P(5, 250), true));
            // Water is not part of what is saved: it comes with the level.
            Assert.AreEqual(0, EditableMap.Parse(map.Serialize()).Waters.Count);
            // The shape cuts into triangles that cover it: as many as its corners less two.
            Vec[] lake = map.Waters[1];
            Assert.AreEqual((lake.Length - 2) * 3, Geo.Triangulate(lake).Count);
            Vec[] river = map.Waters[0];
            Assert.AreEqual((river.Length - 2) * 3, Geo.Triangulate(river).Count);
        }

        [Test]
        public void ThePenTurnsARoadAcrossWaterIntoABridge()
        {
            Level level = Levels.All[4];
            EditableMap map = level.Start();
            Assert.AreEqual(1, map.Waters.Count);
            Assert.AreEqual(EditableMap.InWater, map.TryAdd(P(-200, 100), P(200, 100), T("s2"), false));
            // Its own roads do not stand in the water.
            foreach (EditSegment s in map.Segments) foreach (Vec q in map.Trace(s)) Assert.IsFalse(map.OverWater(q));
        }

        /// <summary>A small drawn town: roads at odd angles, every lane count, a one-way street, quiet and fast roads.</summary>
        private static EditableMap Town()
        {
            var map = new EditableMap();
            Action<Vec, Vec, int, int> add = (p, q, lanes, mph) => Assert.IsNull(map.TryAdd(p, q, lanes, mph, true), "from " + p.X + "," + p.Y + " to " + q.X + "," + q.Y);
            add(P(-320, 0), P(320, 20), 4, 40);          // main road, slightly off level
            add(P(-150, -260), P(-120, 260), 2, 40);     // crosses the main road
            add(P(140, -250), P(100, 250), 2, 25);       // crosses it at a slant
            add(P(-135, 150), P(108, 160), 2, 25);       // joins the two side roads north of the main road
            add(P(-140, -150), P(128, -140), 1, 25);     // one-way street joining them south of it
            add(P(108, 160), P(300, 250), 2, 25);        // carries on from an existing intersection
            return map;
        }

        [Test]
        public void ADrawnTownBuildsWithSensibleIntersections()
        {
            World world = Town().ToWorld();
            Assert.GreaterOrEqual(world.Nodes.Count(n => n.Controlled), 6);
            Assert.GreaterOrEqual(world.Entries.Count, 6);
            foreach (Lane lane in world.Lanes)
            {
                if (lane.Kind != LaneKind.Road || lane.IsExit) continue;
                Assert.IsTrue(lane.Connectors != null && lane.Connectors.Any(c => c >= 0), "lane " + lane.Id + " leads nowhere");
            }
        }

        [TestCase(3u)]
        [TestCase(8u)]
        public void TrafficRunsOnADrawnTownWithoutCrashingOrSeizingUp(uint seed)
        {
            var sim = new Simulation(Town().ToWorld(), seed);
            sim.ArrivalsPerMinute = 5;
            double longestStop = 0;
            var stopped = new System.Collections.Generic.Dictionary<int, double>();
            Action watch = () =>
            {
                foreach (Car c in sim.Cars)
                {
                    c.Drv.Compliance = 1; // everyone obeys the lights here; running reds causes crashes of its own
                    double t;
                    stopped.TryGetValue(c.Id, out t);
                    t = c.V < 0.1 ? t + Simulation.Dt : 0;
                    stopped[c.Id] = t;
                    longestStop = Math.Max(longestStop, t);
                }
            };
            Grid.Run(sim, 300, watch);
            int leftByHalfway = sim.Left;
            Grid.Run(sim, 300, watch);
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(leftByHalfway, 40);
            Assert.Greater(sim.Left - leftByHalfway, 40);
            // The four-way stop where the side streets meet backs up at this traffic level; a long wait is fine, a standstill is not.
            Assert.Less(longestStop, 300, "a vehicle sat still for five minutes");
        }
    }
}
