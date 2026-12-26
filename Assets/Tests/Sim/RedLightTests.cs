using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Traffic.Sim;

namespace Traffic.Tests
{
    /// <summary>
    /// Drivers who go through a red light, and what they did to a crossing of two avenues. A town
    /// with avenues and traffic from outside locked at that crossing time after time (cars easing
    /// through one another 10 to 26 times an hour), and the player asked for it to be fixed. Every
    /// lock that was traced began with a driver who had decided to run the red: creeping in and
    /// stopping in the middle for a gap, across the lanes already passed; or still carrying the
    /// decision when the light had long turned green, and crawling in on the green giving way to
    /// everybody.
    /// </summary>
    public class RedLightTests
    {
        private const double Sq = EditableMap.ZoneSquare;

        /// <summary>Two avenues crossing at a light, with drivers of one kind arriving on all four.</summary>
        private static Simulation Crossing(uint seed, double compliance, double aggression, double perMinute)
        {
            var map = new EditableMap();
            RoadType avenue = RoadType.ById("a4");
            Assert.IsNull(map.TryAdd(new Vec(-14 * Sq, 0), new Vec(14 * Sq, 0), avenue, true));
            Assert.IsNull(map.TryAdd(new Vec(0, -14 * Sq), new Vec(0, 14 * Sq), avenue, true));
            World world = map.ToWorld();
            return new Simulation(world, seed)
            {
                ArrivalsPerMinute = perMinute,
                ArrivalDriver = new DriverParams(0.5, 1, 1.4, aggression, 0.5, compliance),
                ArrivalVariation = 0,
            };
        }

        private static int TheLight(Simulation sim)
        {
            return sim.World.Nodes.First(n => n.Controlled).Id;
        }

        [Test]
        public void SomebodyRunningARedWaitsAtTheLineAndThenGoesRightThrough()
        {
            // Nobody here obeys a red light, and nobody is pushy enough to force a way: each waits for a gap.
            Simulation sim = Crossing(3, 0, 0.3, 3);
            int node = TheLight(sim);
            Junction light = sim.Junctions[node];
            var standing = new Dictionary<int, double>();
            var ran = new HashSet<int>();
            double longest = 0;
            int crawling = 0, inside = 0;
            for (int i = 0; i < 30 * 600; i++)
            {
                sim.Step();
                foreach (Car c in sim.Cars)
                {
                    Lane lane = sim.World.Lanes[c.Lane];
                    if (lane.Kind != LaneKind.Connector || lane.Node != node || !c.Junc.Run) continue;
                    if (light.State(lane.FromArm, lane.Turn) == SignalLight.Green) continue;
                    ran.Add(c.Id);
                    // Past the mouth of the crossing: in among the lanes that cross.
                    if (c.S - c.Len / 2 < 1) continue;
                    inside++;
                    if (c.V < 3.4) crawling++;
                    double t;
                    standing.TryGetValue(c.Id, out t);
                    t = c.V < 0.3 ? t + Simulation.Dt : 0;
                    standing[c.Id] = t;
                    longest = Math.Max(longest, t);
                }
            }
            TestContext.WriteLine("ACC red lights: " + ran.Count + " went through on red, the longest any stood in the crossing " + longest.ToString("0.0") + " s, " + (100.0 * crawling / Math.Max(inside, 1)).ToString("0")
                + "% of their time in it under 3.4 m/s; crashes " + sim.Crashes + ", eased through " + sim.Squeezes + ", through " + sim.Passes);
            Assert.Greater(ran.Count, 40, "they do go through on red");
            // They used to creep in at a crawl and stop a meter short of each stretch of the crossing in turn.
            Assert.Less(longest, 8, "one of them stood in the middle of the crossing waiting for a gap");
            Assert.Less(crawling, inside * 0.5, "they crawl across");
            Assert.AreEqual(0, sim.Squeezes);
            Assert.Greater(sim.Passes, 300);
        }

        [Test]
        public void ADecisionToRunTheRedDoesNotOutlastIt()
        {
            // Everybody decides to run the red as they come up to it, and most are still in the queue when it turns green.
            // Then they are not running a red at all, and go as anyone does on a green.
            Simulation sim = Crossing(4, 0, 0.3, 5);
            int node = TheLight(sim);
            Junction light = sim.Junctions[node];
            int onGreen = 0;
            var asIfRed = new Dictionary<int, double>();
            double longest = 0;
            for (int i = 0; i < 30 * 420; i++)
            {
                sim.Step();
                foreach (Car c in sim.Cars)
                {
                    Lane lane = sim.World.Lanes[c.Lane];
                    if (lane.Kind != LaneKind.Connector || lane.Node != node || c.Crashed) continue;
                    if (light.State(lane.FromArm, lane.Turn) != SignalLight.Green) continue;
                    onGreen++;
                    // (For a moment it may be: a driver takes half a second to see that the light has changed.)
                    double t;
                    asIfRed.TryGetValue(c.Id, out t);
                    t = c.Junc.Run ? t + Simulation.Dt : 0;
                    asIfRed[c.Id] = t;
                    longest = Math.Max(longest, t);
                }
            }
            Assert.Greater(onGreen, 2000);
            Assert.Less(longest, 0.2, "going through on a green as if it were a red");
        }

        [Test]
        public void NobodyMovesOverBehindACarStillTurningOutOfTheLane()
        {
            // Found in the same town once its crossing had stopped locking, half an hour into this run of the dice. A car
            // waits in the middle of the crossing to turn left, its tail 3.3 m past the stop line and still square across
            // the way straight on. In the next lane a driver comes up at 40 mph, and the lane beside looks empty: the check
            // on a lane change counted a car on another way through the junction only while its tail was within three
            // meters of the line. They moved over 25 m short of it, saw it once they were in the lane, and hit it at 14 mph.
            World world = AvenueTown();
            var sim = new Simulation(world, 8) { ArrivalsPerMinute = 2, MaxCars = 320, UseRoutes = true, ArrivalBuses = 0.02, ArrivalCampers = 0.04, Growth = true };
            sim.Settle();
            for (int i = 0; i < 30 * 60 * 32; i++) sim.Step();
            TestContext.WriteLine("ACC avenue town, 32 minutes: crashes " + sim.Crashes + ", eased through " + sim.Squeezes + ", drives " + sim.ResidentTrips + ", lost " + sim.ResidentsLost);
            Assert.AreEqual(0, sim.Crashes);
            Assert.AreEqual(0, sim.Squeezes);
            Assert.AreEqual(0, sim.ResidentsLost);
            Assert.Greater(sim.ResidentTrips, 600);
        }

        /// <summary>Nine blocks, an avenue each way through it, two thirds of it homes.</summary>
        private static World AvenueTown()
        {
            var map = new EditableMap();
            RoadType street = RoadType.ById("s2"), avenue = RoadType.ById("a4");
            const int half = 12;
            for (int k = -half; k <= half; k += 8)
            {
                RoadType kind = k == -4 ? avenue : street;
                map.TryAdd(new Vec(-half * Sq - 60, k * Sq), new Vec(half * Sq + 60, k * Sq), kind, true);
                map.TryAdd(new Vec(k * Sq, -half * Sq - 60), new Vec(k * Sq, half * Sq + 60), kind, true);
            }
            map.SetZone(-half + 1, -half + 1, half - 9, half - 1, ZoneKind.Residential);
            map.SetZone(half - 8, -half + 1, half - 1, 0, ZoneKind.Industrial);
            map.SetZone(half - 8, 1, half - 1, half - 1, ZoneKind.Commercial);
            World world = map.ToWorld();
            world.Lots = map.Lots(world.ZonedSquares);
            world.Doors = Driveways.Find(world);
            return world;
        }

        [Test]
        public void ATownWithAvenuesDoesNotLockWhereTheyCross()
        {
            // With traffic from outside and these dice, the crossing of the avenues locked three times in the first four
            // minutes and five times by the tenth.
            World world = AvenueTown();
            var sim = new Simulation(world, 5) { ArrivalsPerMinute = 2, MaxCars = 320, UseRoutes = true, ArrivalBuses = 0.02, ArrivalCampers = 0.04 };
            sim.Settle();
            double longest = 0;
            for (int i = 0; i < 30 * 60 * 12; i++)
            {
                sim.Step();
                foreach (Car c in sim.Cars) longest = Math.Max(longest, c.BoxWait);
            }
            TestContext.WriteLine("ACC avenue town: eased through " + sim.Squeezes + ", crashes " + sim.Crashes + ", longest stand in a junction " + longest.ToString("0") + " s, drives " + sim.ResidentTrips + " at "
                + (sim.ResidentSeconds / sim.ResidentIdeal).ToString("0.00") + " times empty roads, lost " + sim.ResidentsLost);
            Assert.AreEqual(0, sim.Squeezes, "the crossing locked");
            Assert.Less(longest, 40);
            Assert.AreEqual(0, sim.Crashes);
            Assert.AreEqual(0, sim.ResidentsLost);
            Assert.Greater(sim.ResidentTrips, 150);
        }
    }
}
