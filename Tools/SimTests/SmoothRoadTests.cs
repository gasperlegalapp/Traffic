using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Traffic.Sim;
using Traffic.Ui;

namespace Traffic.Tests
{
    /// <summary>
    /// The shape of what the builder lays, where the player found it rough: corners and curves that traffic
    /// crawled round, junctions on the slant, roundabouts that were not round, ramps that wriggled, lanes that
    /// stepped sideways where a road changed width, and a two-way road that could not be divided into its two
    /// directions without a traffic light.
    /// </summary>
    public class SmoothRoadTests
    {
        private const double Sq = EditableMap.ZoneSquare;

        private static Vec P(double x, double y)
        {
            return new Vec(x, y);
        }

        private static RoadType T(string id)
        {
            return RoadType.ById(id);
        }

        private static EditableMap Map(params object[] roads)
        {
            var map = new EditableMap();
            for (int i = 0; i + 4 < roads.Length; i += 5)
            {
                string refused = map.TryAdd(P(Convert.ToDouble(roads[i + 1]) * Sq, Convert.ToDouble(roads[i + 2]) * Sq), P(Convert.ToDouble(roads[i + 3]) * Sq, Convert.ToDouble(roads[i + 4]) * Sq), T((string)roads[i]), true);
                Assert.IsNull(refused, roads[i] + " from " + roads[i + 1] + ", " + roads[i + 2]);
            }
            return map;
        }

        /// <summary>How far the far end of a path lies to one side of where its near end was heading, beyond what its turn accounts for.</summary>
        private static double StepAside(Lane way)
        {
            PathPose from = way.Path.At(0), to = way.Path.At(way.Length);
            double turn = Math.Abs(Math.Atan2(Math.Sin(to.H - from.H), Math.Cos(to.H - from.H)));
            double aside = Math.Abs(-Math.Sin(from.H) * (to.X - from.X) + Math.Cos(from.H) * (to.Y - from.Y));
            return Math.Max(0, aside - way.Length * Math.Tan(turn / 2));
        }

        private static int Crashes(World world, uint seed, double seconds, double perMinute = 8)
        {
            var sim = new Simulation(world, seed) { ArrivalsPerMinute = perMinute, UseRoutes = true };
            for (int i = 0; i < 30 * seconds; i++)
            {
                foreach (Car c in sim.Cars) c.Drv.Compliance = 1;
                sim.Step();
            }
            Assert.Greater(sim.Arrived, seconds / 12, "traffic gets through");
            return sim.Crashes;
        }

        [Test]
        public void ACurveIsDrivenAtTheSpeedItsRadiusAllows()
        {
            // A quarter of a circle 76 m in radius. A lane's line reaches the simulation as short straight steps, and
            // measured from one point to the next it read as a bend of 25 m or less: drivers braked for corners that
            // were not there.
            var map = new EditableMap();
            Vec a = P(0, 0), b = P(5 * Sq, 5 * Sq), mid = P(5 * Sq * (1 - Math.Cos(Math.PI / 4)), 5 * Sq * Math.Sin(Math.PI / 4));
            Assert.IsNull(map.TryAdd(a, b, T("s2"), true, mid));
            World world = map.ToWorld();
            foreach (Lane lane in world.Lanes.Where(l => l.Kind == LaneKind.Road))
            {
                Assert.Greater(lane.Path.MinRadius(), 60, "lane " + lane.Id);
                Assert.Less(lane.Path.MinRadius(), 85, "lane " + lane.Id);
            }
            // A straight lane has no radius at all.
            World straight = Map("s2", -8, 0, 8, 0).ToWorld();
            foreach (Lane lane in straight.Lanes) Assert.Greater(lane.Path.MinRadius(), 5000);
        }

        [Test]
        public void ACornerInAnAvenueBeginsTwoSquaresOut()
        {
            World world = Map("a4p", -8, 0, 0, 0, "a4p", 0, 0, 0, 8).ToWorld();
            Assert.AreEqual(2, world.Nodes.Count, "one road, with no junction at the corner");
            foreach (Lane lane in world.Lanes)
            {
                Assert.Greater(lane.Path.MinRadius(), 2 * Sq - 8, "lane " + lane.Id);
                Assert.Less(lane.Path.MinRadius(), 2 * Sq + 9, "lane " + lane.Id);
            }
            // A 45 degree kink is far gentler, for the same reach.
            World kink = Map("s2", -8, 0, 0, 0, "s2", 0, 0, 6, 6).ToWorld();
            foreach (Lane lane in kink.Lanes) Assert.Greater(lane.Path.MinRadius(), 25, "lane " + lane.Id);
            // And a corner with no room for that still gets what room there is.
            World cramped = Map("s2", -8, 0, 0, 0, "s2", 0, 0, 0, 1).ToWorld();
            Assert.IsNotNull(cramped);
        }

        [Test]
        public void WhereAStreetTurnsIntoAnAvenueTheCornerIsAsWideAsAnyOther()
        {
            World world = Map("s2", -8, 0, 0, 0, "a4p", 0, 0, 0, 8).ToWorld();
            Node bend = world.Nodes.Single(n => n.Arms.Count == 2);
            Assert.AreEqual(Sq, bend.Radius, 0.01);
            foreach (Lane way in world.Lanes.Where(l => l.Kind == LaneKind.Connector)) Assert.Greater(way.Path.TightestTurn(), 9, "it was 5 or 6");
            // Carrying straight on there is no corner, and the place keeps the size it had.
            World on = Map("s2", -8, 0, 0, 0, "a4p", 0, 0, 8, 0).ToWorld();
            Assert.Less(on.Nodes.Single(n => n.Arms.Count == 2).Radius, 14);
        }

        [Test]
        public void RoadsThatCrossOnTheSlantLeaveTheHairpinRoomToTurn()
        {
            World world = Map("s2", -8, 0, 8, 0, "s2", -5, -7, 7, 5).ToWorld();
            Node cross = world.Nodes.Single(n => n.Arms.Count == 4);
            Assert.Greater(cross.Radius, 13.5, "the stop lines stand further back than where roads cross square");
            Assert.Less(cross.Radius, 16);
            double tightest = world.Lanes.Where(l => l.Kind == LaneKind.Connector).Min(l => l.Path.TightestTurn());
            Assert.Greater(tightest, 3.5, "the turn round the sharp corner, which was on 2 m");
            // Roads that cross square are left exactly as they were.
            World square = Map("s2", -8, 0, 8, 0, "s2", 0, -8, 0, 8).ToWorld();
            Assert.AreEqual(12, square.Nodes.Single(n => n.Arms.Count == 4).Radius, 1e-9);
            // The extra room is given up where the next junction is too close for it: such a map built before, and still must.
            EditableMap close = Map("s2", -8, 0, 8, 0, "s2", -6, -4, 2, 4, "s2", -3, -4, 5, 4);
            World tight = close.ToWorld();
            foreach (Node n in tight.Nodes.Where(n => n.Arms.Count == 4)) Assert.Less(n.Radius, 15.5);
            Assert.AreEqual(0, Crashes(world, 5, 240));
        }

        [Test]
        public void ARoundaboutIsRound()
        {
            foreach (string kind in new[] { "s2", "a4p" })
            {
                var map = new EditableMap();
                Assert.IsNull(map.TryAdd(P(-10 * Sq, 0), P(10 * Sq, 0), T(kind), true));
                Assert.IsNull(map.TryAdd(P(0, -10 * Sq), P(0, 10 * Sq), T(kind), true));
                double radius = 3 * Sq;
                Assert.IsNull(map.TryAddRoundabout(P(0, 0), radius, T(kind), true));
                World world = map.ToWorld();
                // Every lane of the ring, and every path that carries on round it through a junction, keeps to the circle.
                // (They were flattened wherever a road joined: a square with its corners rounded.)
                int checkedLanes = 0;
                foreach (Lane lane in world.Lanes)
                {
                    PathPose first = lane.Path.At(0), last = lane.Path.At(lane.Length);
                    bool onRing = Math.Abs(Geo.Hypot(first.X, first.Y) - radius) < 1 && Math.Abs(Geo.Hypot(last.X, last.Y) - radius) < 1;
                    if (!onRing) continue;
                    checkedLanes++;
                    for (double s = 0; s <= lane.Length; s += 1)
                    {
                        PathPose p = lane.Path.At(s);
                        Assert.AreEqual(radius, Geo.Hypot(p.X, p.Y), 0.45, kind + " lane " + lane.Id + " at " + s);
                    }
                }
                Assert.AreEqual(8, checkedLanes, "four stretches of ring and four ways across the junctions between them");
            }
        }

        [Test]
        public void ARampLeavesAndJoinsInOneCurve()
        {
            // A one-way street leaving an avenue at 45 degrees, and one joining a highway.
            foreach (bool merge in new[] { false, true })
            {
                EditableMap map = merge ? Map("h2", -8, 0, 8, 0, "h1", -7, -7, 0, 0) : Map("a4p", -8, 0, 8, 0, "s1", 0, 0, 6, -6);
                World world = map.ToWorld();
                Assert.AreEqual(0, world.Nodes.Count(n => n.Controlled));
                Lane ramp = world.Lanes.Where(l => l.Kind == LaneKind.Road).OrderBy(l => Math.Abs(Math.Abs(l.Path.At(l.Length / 2).H) - Math.PI / 4)).First();
                // It turns one way only, from start to finish: it used to swing out past its own line and back.
                double turned = 0, net = 0;
                for (double s = 2; s + 2 <= ramp.Length; s += 2)
                {
                    double step = ramp.Path.At(s + 2).H - ramp.Path.At(s).H;
                    step = Math.Atan2(Math.Sin(step), Math.Cos(step));
                    turned += Math.Abs(step);
                    net += step;
                }
                Assert.Less(turned - Math.Abs(net), 0.06, merge ? "the ramp joining" : "the ramp leaving");
                Assert.Greater(ramp.Path.MinRadius(), 18);
                // And the move across from the lane beside it is part of the same curve, not a swerve of its own.
                Lane across = world.Lanes.Single(l => l.Kind == LaneKind.Connector && (merge ? l.From == ramp.Id : l.Next == ramp.Id));
                Assert.Greater(across.Path.TightestTurn(), 14, "it was under 10");
            }
        }

        /// <summary>Whether two lines cross: any piece of one with any piece of the other.</summary>
        private static bool Cross(IList<Vec> a, IList<Vec> b)
        {
            for (int i = 0; i + 1 < a.Count; i++)
            {
                for (int k = 0; k + 1 < b.Count; k++)
                {
                    double d1x = a[i + 1].X - a[i].X, d1y = a[i + 1].Y - a[i].Y, d2x = b[k + 1].X - b[k].X, d2y = b[k + 1].Y - b[k].Y;
                    double den = d1x * d2y - d1y * d2x;
                    if (Math.Abs(den) < 1e-12) continue;
                    double t = ((b[k].X - a[i].X) * d2y - (b[k].Y - a[i].Y) * d2x) / den, u = ((b[k].X - a[i].X) * d1y - (b[k].Y - a[i].Y) * d1x) / den;
                    if (t > 0 && t < 1 && u > 0 && u < 1) return true;
                }
            }
            return false;
        }

        [TestCase("h4", "h1", -1)]
        [TestCase("h4", "h1", 1)]
        [TestCase("a1x2", "a1", -1)]
        [TestCase("h2", "h1", 1)]
        public void ARampOffTheOutsideOfABendIsJoinedAndNoLineCrossesIt(string road, string rampKind, int side)
        {
            // A one-way road comes down from the north and turns square, to the east or to the west, and a ramp leaves from
            // the corner at 45 degrees, between where the road came from and where it goes: off the outside of the bend.
            // Both ways on lie to the same side of straight on, so both counted as the same kind of turn, a lane has one
            // path for each kind, and the ramp was given none: nothing led into it, and the road's edge line was painted
            // across its mouth. The player sent a picture: "the line should not be crossing the off ramp".
            EditableMap map = Map(road, 0, 20, 0, 0, road, 0, 0, 20 * side, 0, rampKind, 0, 0, 12 * side, -12);
            World world = map.ToWorld();
            Node corner = world.Nodes.Single(n => n.Arms.Count == 3);
            Assert.IsFalse(corner.Controlled, "a road that forks has no light");
            Lane ramp = world.Lanes.Single(l => l.Kind == LaneKind.Road && Math.Abs(Math.Abs(Math.Cos(l.Path.At(l.Length / 2).H)) - Math.Sqrt(0.5)) < 0.05);
            List<Lane> into = world.Lanes.Where(l => l.Kind == LaneKind.Connector && l.Next == ramp.Id).ToList();
            Assert.AreEqual(1, into.Count, "one lane leads into the ramp");
            // It is the lane on the outside of the bend, which also carries on round it.
            Lane from = world.Lanes[into[0].From];
            int lanes = RoadType.ById(road).Forward;
            Assert.AreEqual(side < 0 ? 0 : lanes - 1, from.Slot);
            Assert.AreEqual(2, world.Lanes.Count(l => l.Kind == LaneKind.Connector && l.From == from.Id));
            Assert.AreEqual(lanes + 1, world.Lanes.Count(l => l.Kind == LaneKind.Connector && l.Node == corner.Id), "every lane of the road still goes round the bend");
            // No line is painted across the way into the ramp, nor across any other way through the junction.
            foreach (Lane way in world.Lanes.Where(l => l.Kind == LaneKind.Connector && l.Node == corner.Id))
            {
                var middle = new List<Vec>();
                for (double s = 1.5; s <= way.Length - 1.5; s += 0.5)
                {
                    PathPose at = way.Path.At(s);
                    middle.Add(P(at.X, at.Y));
                }
                foreach (Marking m in world.Markings) Assert.IsFalse(m.DashOn == 0 && Cross(m.Pts, middle), "a solid line is painted across a way through the junction");
            }
            // And traffic takes it: some of what arrives leaves by the ramp, with no crash.
            var sim = new Simulation(world, 4) { ArrivalsPerMinute = 14 };
            int took = 0;
            var counted = new HashSet<int>();
            for (int i = 0; i < 30 * 240; i++)
            {
                sim.Step();
                foreach (Car c in sim.Cars) if (c.Lane == ramp.Id && counted.Add(c.Id)) took++;
            }
            Assert.Greater(took, 5, "nobody takes the ramp");
            Assert.Greater(sim.Left, 20);
            Assert.AreEqual(0, sim.Crashes);
        }

        [Test]
        public void OneLaneOpensToTwoWithoutSteppingAside()
        {
            // Each pair is a road and the road it carries on as, with nothing picked: the lanes that carry on must run
            // straight. They used to meet leftmost to leftmost, each road centered on its own line, so the lane that
            // carried on stepped half a lane (or two lanes) to the side.
            var pairs = new[]
            {
                new[] { "s1", "s1x2" }, new[] { "s1x2", "s1" }, new[] { "s2", "s1" }, new[] { "h3", "h1" }, new[] { "h2", "h4" },
            };
            foreach (string[] pair in pairs)
            {
                EditableMap map = Map(pair[0], -8, 0, 0, 0, pair[1], 0, 0, 8, 0);
                World world = map.ToWorld();
                Assert.AreEqual(0, world.Nodes.Count(n => n.Controlled));
                List<Lane> ways = world.Lanes.Where(l => l.Kind == LaneKind.Connector).ToList();
                Assert.Greater(ways.Count, 0, pair[0] + " then " + pair[1]);
                foreach (Lane way in ways) Assert.Less(StepAside(way), 0.5, pair[0] + " then " + pair[1]);
                Assert.AreEqual(0, Crashes(world, 3, 150), pair[0] + " then " + pair[1]);
            }
            // Four lanes one way running into an avenue meet its two lanes with the two on their right, and nothing moves over.
            EditableMap into = Map("a4p", -8, 0, 0, 0, "h4", 8, 0, 0, 0);
            foreach (Lane way in into.ToWorld().Lanes.Where(l => l.Kind == LaneKind.Connector)) Assert.Less(StepAside(way), 0.1);
            // Two-way roads of different widths share their yellow line and were never out of step: they are left alone.
            EditableMap both = Map("s2", -8, 0, 0, 0, "a4p", 0, 0, 8, 0);
            Assert.IsFalse(both.Serialize().Contains("LA:") || both.Serialize().Contains("LB:"));
            // A drawing made before any of this is put right when the game opens it, and only once.
            EditableMap old = EditableMap.Parse(Map("s1", -8, 0, 0, 0, "s1x2", 0, 0, 8, 0).Serialize().Replace(",LA:1", ""));
            Assert.IsFalse(old.Serialize().Contains("LA:"));
            Assert.IsTrue(old.TieLoose());
            Assert.IsTrue(old.Serialize().Contains("LA:") || old.Serialize().Contains("LB:"));
            Assert.IsFalse(old.TieLoose());
            foreach (Lane way in old.ToWorld().Lanes.Where(l => l.Kind == LaneKind.Connector)) Assert.Less(StepAside(way), 0.5);
        }

        [Test]
        public void ATwoWayStreetDividesIntoItsTwoDirectionsWithNoIntersection()
        {
            // "I wanted to just tie the lines in": one lane of a two-way street goes off as a one-way road, and the
            // other direction comes in on another. Whichever is drawn first, and with no lane picked for either.
            var orders = new[]
            {
                new object[] { "s2", -8, 0, 0, 0, "s1", 0, 0, 3, -3, "s1", 8, 0, 0, 0 },
                new object[] { "s2", -8, 0, 0, 0, "s1", 8, 0, 0, 0, "s1", 0, 0, 3, -3 },
                new object[] { "s2", -8, 0, 0, 0, "h2", 8, 2, 2, 2, "s1", 0, 0, 8, -2, "h2", 2, 2, 0, 0 },
            };
            foreach (object[] order in orders)
            {
                EditableMap map = Map(order);
                World world = map.ToWorld();
                Assert.AreEqual(0, world.Nodes.Count(n => n.Controlled), "no light and no signs");
                Assert.AreEqual(0, map.Faults().Count);
                Node split = world.Nodes.Single(n => n.Arms.Count == 3);
                // The lane that arrives on the two-way street leads on to the road that leaves, and the road that comes in leads to the lane that sets out.
                List<Lane> ways = world.Lanes.Where(l => l.Kind == LaneKind.Connector && l.Node == split.Id).ToList();
                Assert.AreEqual(2, ways.Count);
                foreach (Lane way in ways) Assert.Less(StepAside(way), 0.6);
                Assert.AreEqual(0, Crashes(world, 2, 200));
            }
            // And the same roads come back together into a two-way street further on.
            EditableMap round = Map("s2", -8, 0, -4, 0, "s1", -4, 0, -2, -2, "s1", -2, -2, 2, -2, "s1", 2, -2, 4, 0, "s2", 4, 0, 8, 0, "s1", 4, 0, 2, 2, "s1", 2, 2, -2, 2, "s1", -2, 2, -4, 0);
            World loop = round.ToWorld();
            Assert.AreEqual(0, loop.Nodes.Count(n => n.Controlled));
            Assert.AreEqual(0, round.Faults().Count);
            Assert.AreEqual(0, Crashes(loop, 4, 300));

            // A one-way street that crosses the end of a two-way street is still an intersection: its traffic carries on past.
            EditableMap tee = Map("s2", -8, 0, 0, 0, "s1", 0, -6, 0, 0, "s1", 0, 0, 0, 6);
            Assert.AreEqual(1, tee.ToWorld().Nodes.Count(n => n.Controlled));
            // And a two-way street with only a road coming in is ringed: its own arriving traffic has no way on.
            EditableMap stranded = Map("s2", -8, 0, 0, 0, "s1", 8, 0, 0, 0);
            Assert.AreEqual(1, stranded.Faults().Count);
            // Joining lanes nobody picked never stops a road being built: with no room for it, the road is built as it was before.
            EditableMap shut = Map("s2", -8, 0, 0, 0, "s1", 0, 0, 3, -3);
            Assert.IsNull(shut.TryAdd(P(8 * Sq, 0), P(0, 0), T("s1"), false));
        }

        /// <summary>Whether the one-way piece between two points of the grid carries traffic from the first to the second.</summary>
        private static bool Runs(EditableMap map, double x0, double y0, double x1, double y1)
        {
            foreach (EditSegment s in map.Segments)
            {
                if (!s.Type.OneWay) continue;
                Vec a = map.Nodes[s.A], b = map.Nodes[s.B];
                if (Math.Abs(a.X - x0 * Sq) < 4 && Math.Abs(a.Y - y0 * Sq) < 4 && Math.Abs(b.X - x1 * Sq) < 4 && Math.Abs(b.Y - y1 * Sq) < 4) return true;
            }
            return false;
        }

        [Test]
        public void ARoadDrawnAwayFromASplitIsTurnedRoundToTakeTheOpenLane()
        {
            // "make the game turn the road around itself at a split": one lane of a two-way street has gone off as a
            // one-way road, and the next road is started at the same point and drawn away from it. As drawn it would
            // leave too, on the lane already taken, with the lane that sets out fed by nothing.
            EditableMap map = Map("s2", -8, 0, 0, 0, "s1", 0, 0, 3, -3);
            Assert.IsFalse(map.TurnedRound, "the first road off takes the lane that arrives, as drawn");
            Assert.IsNull(map.TryAdd(P(0, 0), P(8 * Sq, 0), T("s1"), true));
            Assert.IsTrue(map.TurnedRound);
            Assert.IsTrue(Runs(map, 8, 0, 0, 0), "it brings traffic in");
            World world = map.ToWorld();
            Assert.AreEqual(0, world.Nodes.Count(n => n.Controlled), "no light and no signs");
            Assert.AreEqual(0, map.Faults().Count);
            Assert.AreEqual(0, Crashes(world, 2, 200));
            // It is the same map as if the road had been drawn from its far end.
            Assert.AreEqual(Map("s2", -8, 0, 0, 0, "s1", 0, 0, 3, -3, "s1", 8, 0, 0, 0).Serialize(), map.Serialize());
            Assert.AreEqual(map.Serialize(), EditableMap.Parse(map.Serialize()).Serialize(), "and it reads back");

            // The line it follows is still given from the first point to the second, for whoever is drawing it.
            EditableMap again = Map("s2", -8, 0, 0, 0, "s1", 0, 0, 3, -3);
            Vec[] line;
            List<Vec> meets;
            Assert.IsNull(again.TryAdd(P(0, 0), P(8 * Sq, 0), T("s1"), false, null, 0, out line, out meets));
            Assert.IsTrue(again.TurnedRound);
            Assert.Less(line[0].X, 5);
            Assert.Greater(line[line.Length - 1].X, 8 * Sq - 5);

            // The other way about: the road that comes in is there, and the next is drawn in to the same point.
            EditableMap mirror = Map("s2", -8, 0, 0, 0, "s1", 8, 0, 0, 0);
            Assert.IsNull(mirror.TryAdd(P(3 * Sq, -3 * Sq), P(0, 0), T("s1"), true));
            Assert.IsTrue(mirror.TurnedRound);
            Assert.IsTrue(Runs(mirror, 0, 0, 3, -3), "it takes traffic away");
            Assert.AreEqual(0, mirror.Faults().Count);
            Assert.AreEqual(0, mirror.ToWorld().Nodes.Count(n => n.Controlled));

            // A road of the same kind that leads nowhere yet, met head on, turns with it.
            EditableMap loose = Map("s2", -8, 0, 0, 0, "s1", 8, 0, 0, 0, "s1", 8, -4, 4, -4);
            Assert.IsNull(loose.TryAdd(P(4 * Sq, -4 * Sq), P(0, 0), T("s1"), true));
            Assert.IsTrue(loose.TurnedRound);
            Assert.IsTrue(Runs(loose, 0, 0, 4, -4) && Runs(loose, 4, -4, 8, -4), "the whole road runs away from the split");
            Assert.AreEqual(0, loose.Faults().Count);
            Assert.AreEqual(0, Crashes(loose.ToWorld(), 3, 200));
        }

        [Test]
        public void ARoadIsOnlyTurnedRoundWhereThatIsPlainlyMeant()
        {
            // With a lane open each way, the road runs as drawn: away from the point it leaves, toward it it arrives.
            EditableMap open = Map("s2", -8, 0, 0, 0);
            Assert.IsNull(open.TryAdd(P(0, 0), P(8 * Sq, 0), T("s1"), true));
            Assert.IsFalse(open.TurnedRound);
            Assert.IsTrue(Runs(open, 0, 0, 8, 0));
            // With every lane spoken for both ways, it doubles up on one as before, as drawn.
            EditableMap full = Map("s2", -8, 0, 0, 0, "s1", 0, 0, 3, -3, "s1", 8, 0, 0, 0);
            if (full.TryAdd(P(0, 0), P(3 * Sq, 3 * Sq), T("s1"), true) == null)
            {
                Assert.IsFalse(full.TurnedRound);
                Assert.IsTrue(Runs(full, 0, 0, 3, 3));
            }
            // A one-way road is not a split: two roads may still be drawn away from its end as a fork in the making.
            EditableMap fork = Map("h2", -8, 0, 0, 0, "h1", 0, 0, 8, 2);
            Assert.IsNull(fork.TryAdd(P(0, 0), P(8 * Sq, -2 * Sq), T("h1"), true));
            Assert.IsFalse(fork.TurnedRound);
            // Nor are plain roads touched: a one-way street off a two-way street, an exit from a highway.
            EditableMap plain = Map("s2", -8, 0, 8, 0);
            Assert.IsNull(plain.TryAdd(P(0, 0), P(0, 6 * Sq), T("s1"), true));
            Assert.IsFalse(plain.TurnedRound);
            Assert.IsTrue(Runs(plain, 0, 0, 0, 6));
            // Turning it round must not break what it runs to: here the far end is the start of a road that leads on,
            // and as drawn the two are one road.
            EditableMap on = Map("s2", -8, 0, 0, 0, "s1", 0, 0, 3, -3, "s1", 8, 0, 14, 0, "s2", 14, 0, 14, 6, "s2", 14, 0, 14, -6);
            Assert.IsNull(on.TryAdd(P(0, 0), P(8 * Sq, 0), T("s1"), true));
            Assert.IsFalse(on.TurnedRound, "the road beyond is tied in to a junction and keeps its way");
            Assert.IsTrue(Runs(on, 0, 0, 8, 0));
        }

        [Test]
        public void TheDirectionThatComesInByTunnelIsJoinedWithNoIntersection()
        {
            // The player's own drawing: one lane of the street off as a road by itself, the other direction brought in under it.
            EditableMap map = Map("s2", -8, 0, 0, 0, "s1", 0, 0, 3, -3);
            Assert.IsNull(map.TryAdd(P(8 * Sq, 0), P(0, 0), T("s1"), true, null, -1));
            World world = map.ToWorld();
            Assert.AreEqual(0, world.Nodes.Count(n => n.Controlled), "no light and no signs");
            Assert.AreEqual(0, map.Faults().Count);
            Assert.AreEqual(0, Crashes(world, 2, 200));
            // And drawn away from the split, the tunnel is turned round like any other road.
            EditableMap away = Map("s2", -8, 0, 0, 0, "s1", 0, 0, 3, -3);
            Assert.IsNull(away.TryAdd(P(0, 0), P(8 * Sq, 0), T("s1"), true, null, -1));
            Assert.IsTrue(away.TurnedRound);
            Assert.AreEqual(map.Serialize(), away.Serialize());
        }

        [Test]
        public void TheTowersOfATownStillCarryTrafficOnEverySeedThatOnceCrashed()
        {
            // Seeds on which a left turn once set off across a car that could not stop, or a car changed lanes behind one
            // still in the mouth of the lane. (Found while the curves were being put right: with bends read truly,
            // traffic moves faster and meets these more often.)
            foreach (uint seed in new uint[] { 4, 7 })
            {
                var sim = new Simulation(EditableMapTests.TypedTown().ToWorld(), seed) { UseRoutes = true, ArrivalsPerMinute = 5 };
                for (int i = 0; i < 30 * 600; i++)
                {
                    foreach (Car c in sim.Cars) c.Drv.Compliance = 1;
                    sim.Step();
                }
                Assert.AreEqual(0, sim.Crashes, "seed " + seed);
                Assert.Greater(sim.Arrived, 150);
            }
        }
    }
}
