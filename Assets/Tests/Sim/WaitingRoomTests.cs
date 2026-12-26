using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Traffic.Sim;

namespace Traffic.Tests
{
    /// <summary>
    /// The room between a vehicle waiting in an intersection and the traffic going by it. The
    /// place to wait was a meter short of where the two ways come within 2.6 m of each other,
    /// line to line, which leaves two cars 0.7 m apart and was measured for nothing wider: a
    /// school bus waiting to turn left was passed within 0.8 m three times in ten, and once by
    /// another bus with 3 cm between them. The player asked for it to be fixed.
    /// </summary>
    public class WaitingRoomTests
    {
        internal struct Box
        {
            public double X, Y, H, HalfLen, HalfWid;
        }

        /// <summary>A vehicle as it really is, in one piece, or two for a tractor and its trailer.</summary>
        internal static List<Box> Boxes(Car c)
        {
            var list = new List<Box>();
            if (c.Vehicle.Trailer <= 0) list.Add(new Box { X = c.X, Y = c.Y, H = c.H, HalfLen = c.Len / 2, HalfWid = c.Wid / 2 });
            else
            {
                list.Add(new Box { X = c.CabX, Y = c.CabY, H = c.CabH, HalfLen = (c.Len - c.Vehicle.Trailer) / 2, HalfWid = c.Wid / 2 });
                list.Add(new Box { X = c.TowX, Y = c.TowY, H = c.TowH, HalfLen = c.Vehicle.Trailer / 2, HalfWid = c.Wid / 2 });
            }
            return list;
        }

        private static double Extent(Box c, double ax, double ay)
        {
            double fx = Math.Cos(c.H), fy = Math.Sin(c.H);
            return c.HalfLen * Math.Abs(fx * ax + fy * ay) + c.HalfWid * Math.Abs(-fy * ax + fx * ay);
        }

        /// <summary>The gap between two boxes: the widest there is along any of their four axes (a little under the truth when they are corner to corner).</summary>
        internal static double Gap(Box a, Box b)
        {
            double best = double.NegativeInfinity;
            for (int n = 0; n < 4; n++)
            {
                double ang = (n < 2 ? a.H : b.H) + (n % 2 == 1 ? Math.PI / 2 : 0);
                double ax = Math.Cos(ang), ay = Math.Sin(ang);
                best = Math.Max(best, Math.Abs((b.X - a.X) * ax + (b.Y - a.Y) * ay) - Extent(a, ax, ay) - Extent(b, ax, ay));
            }
            return best;
        }

        /// <summary>
        /// Run a crossing of two roads at a light, and note how near each vehicle standing in the
        /// intersection waiting for somebody was passed by one going by at speed: the least gap
        /// of each pass, for waiting vehicles wider than a car and for cars.
        /// </summary>
        private static Simulation Watch(string one, string other, uint seed, int minutes, Simulation like, bool leftTurnsOnly, List<double> wide, List<double> cars)
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(new Vec(-300, 0), new Vec(300, 0), RoadType.ById(one), true));
            Assert.IsNull(map.TryAdd(new Vec(0, -300), new Vec(0, 300), RoadType.ById(other), true));
            World world = map.ToWorld();
            var sim = new Simulation(world, seed) { ArrivalsPerMinute = like.ArrivalsPerMinute, MaxCars = 250, ArrivalBuses = like.ArrivalBuses, ArrivalTrucks = like.ArrivalTrucks, BigTrucks = like.BigTrucks };
            var open = new Dictionary<long, double>();
            var isWide = new Dictionary<long, bool>();
            for (int step = 0; step < 30 * 60 * minutes; step++)
            {
                sim.Step();
                var seen = new HashSet<long>();
                foreach (Car w in sim.Cars)
                {
                    // Standing in the intersection waiting for somebody: on its way through, or with its nose over the stop line.
                    Lane lane = world.Lanes[w.Lane];
                    if (lane.Kind == LaneKind.Road)
                    {
                        if (lane.Connectors == null || w.S + w.Len / 2 < lane.Length + 0.5 || lane.ConnectorFor(w.Turn) < 0) continue;
                        lane = world.Lanes[lane.ConnectorFor(w.Turn)];
                    }
                    if (!world.Nodes[lane.Node].Controlled || (leftTurnsOnly && lane.Turn != Turn.Left) || w.Crashed || w.V > 0.5 || w.StopKind != Binding.Yield) continue;
                    List<Box> mine = null;
                    foreach (Car p in sim.Cars)
                    {
                        if (p == w || p.V < 4 || p.Crashed) continue;
                        if ((p.X - w.X) * (p.X - w.X) + (p.Y - w.Y) * (p.Y - w.Y) > 400) continue;
                        if (mine == null) mine = Boxes(w);
                        double gap = double.MaxValue;
                        foreach (Box x in mine) foreach (Box y in Boxes(p)) gap = Math.Min(gap, Gap(x, y));
                        if (gap > 2.5) continue;
                        long key = w.Id * 100000L + p.Id;
                        seen.Add(key);
                        double was;
                        if (!open.TryGetValue(key, out was) || gap < was) open[key] = gap;
                        isWide[key] = w.Wid > 2;
                    }
                }
                foreach (long key in open.Keys.ToList())
                {
                    if (seen.Contains(key)) continue;
                    (isWide[key] ? wide : cars).Add(open[key]);
                    open.Remove(key);
                }
            }
            return sim;
        }

        [Test]
        public void AWideVehicleWaitingToTurnLeftKeepsItsDistanceFromTheTrafficGoingBy()
        {
            // Two avenues with turning lanes crossing at a light, with plenty of buses and trucks among the traffic.
            var wide = new List<double>();
            var cars = new List<double>();
            int crashes = 0, through = 0;
            var traffic = new Simulation(new World()) { ArrivalsPerMinute = 9, ArrivalBuses = 0.08, ArrivalTrucks = 0.16, BigTrucks = 0.4 };
            foreach (uint seed in new uint[] { 1, 2 })
            {
                Simulation sim = Watch("a4t", "a4t", seed, 6, traffic, true, wide, cars);
                crashes += sim.Crashes;
                through += sim.Left;
            }
            wide.Sort();
            cars.Sort();
            int close = wide.Count(g => g < 0.8);
            TestContext.WriteLine("ACC waiting room: trucks and buses waiting to turn left were passed " + wide.Count + " times, " + close + " of them within 0.8 m, the closest at " + wide[0].ToString("0.00")
                + " m; cars " + cars.Count + " times, " + cars.Count(g => g < 0.8) + " within 0.8 m, the closest at " + cars[0].ToString("0.00") + " m; through " + through + ", crashes " + crashes);
            Assert.AreEqual(0, crashes);
            Assert.Greater(wide.Count, 80, "trucks and buses do wait to turn there");
            // It was one pass in four within 0.8 m, and the closest at 0.4 m.
            Assert.Less(close, wide.Count * 0.03, "a truck or a bus waiting to turn is still passed close");
            Assert.Greater(wide[0], 0.6);
            // A car is as it was, unless it is something wide going by: then it has more room too.
            Assert.Greater(cars[0], 0.6);
            Assert.Greater(through, 500, "and the crossing still passes its traffic");
        }

        [Test]
        public void ALongVehicleComingRoundATurnIsGivenRoomForItsMiddle()
        {
            // An avenue with a turning lane crossing a street, and a great many buses, box trucks and semis. One of them
            // finishing a left turn off the street comes round into the lane beside the turning lane, with its middle
            // well inside the line it is counted on; a car at the head of the turning lane, setting off on its green,
            // used to pull up beside that line, or set off again as soon as the tail had passed the place the two ways
            // cross, and the middle of the bus went by its nose at half a meter.
            var wide = new List<double>();
            var cars = new List<double>();
            int crashes = 0, through = 0;
            var traffic = new Simulation(new World()) { ArrivalsPerMinute = 6, ArrivalBuses = 0.2, ArrivalTrucks = 0.3, BigTrucks = 0.8 };
            foreach (uint seed in new uint[] { 1, 2, 3 })
            {
                Simulation sim = Watch("a4t", "s2", seed, 8, traffic, false, wide, cars);
                crashes += sim.Crashes;
                through += sim.Left;
            }
            cars.Sort();
            int close = cars.Count(g => g < 0.8);
            TestContext.WriteLine("ACC room for a long vehicle: cars standing in the intersection were passed " + cars.Count + " times, " + close + " of them within 0.8 m, the closest at " + cars[0].ToString("0.00")
                + " m; through " + through + ", crashes " + crashes);
            Assert.AreEqual(0, crashes);
            Assert.Greater(cars.Count, 150);
            Assert.AreEqual(0, close, "a car standing in the intersection was passed within 0.8 m");
            Assert.Greater(through, 400, "and the crossing still passes its traffic");
        }
    }
}
