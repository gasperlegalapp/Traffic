using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Traffic.Sim;

namespace Traffic.Tests
{
    /// <summary>Cars that live somewhere: out from a home to a business, a stay there, and back.</summary>
    public class ResidentTests
    {
        private const double Sq = EditableMap.ZoneSquare;

        /// <summary>
        /// A town of streets every eight squares, so many blocks each way, with homes in the west,
        /// shops in the east and works between. Blocks counts the streets less one, each way.
        /// </summary>
        public static World Town(int blocks, out EditableMap map, bool avenues = false)
        {
            map = new EditableMap();
            RoadType street = RoadType.ById("s2"), avenue = RoadType.ById("a4");
            int half = blocks * 4;
            for (int k = -half; k <= half; k += 8)
            {
                // With avenues, every third road is one: four lanes, and a light where two cross.
                RoadType kind = avenues && (k + half) / 8 % 3 == 1 ? avenue : street;
                Assert.IsNull(map.TryAdd(new Vec(-half * Sq - 60, k * Sq), new Vec(half * Sq + 60, k * Sq), kind, true));
                Assert.IsNull(map.TryAdd(new Vec(k * Sq, -half * Sq - 60), new Vec(k * Sq, half * Sq + 60), kind, true));
            }
            // Thirds of the town, west to east: homes, works, shops.
            int third = Math.Max(2 * half / 3, 1);
            map.SetZone(-half + 1, -half + 1, -half + third, half - 1, ZoneKind.Residential);
            map.SetZone(-half + third + 1, -half + 1, half - third - 1, half - 1, ZoneKind.Industrial);
            map.SetZone(half - third, -half + 1, half - 1, half - 1, ZoneKind.Commercial);
            World world = map.ToWorld();
            world.Lots = map.Lots(world.ZonedSquares);
            return world;
        }

        [Test]
        public void ResidentsDriveOutToABusinessAndComeHomeAgain()
        {
            EditableMap map;
            World world = Town(3, out map);
            var sim = new Simulation(world, 5) { ArrivalsPerMinute = 0, HomeStay = 200, AwayStay = 120 };
            sim.Settle();
            Assert.Greater(sim.Residents.Count, 20, "homes have cars");
            Assert.IsTrue(sim.Doors.Any(d => d.Kind == ZoneKind.Commercial) && sim.Doors.Any(d => d.Kind == ZoneKind.Industrial));
            var seenAway = new HashSet<Resident>();
            var cameHome = new HashSet<Resident>();
            int most = 0;
            for (int i = 0; i < 30 * 1200; i++)
            {
                foreach (Car c in sim.Cars) c.Drv.Compliance = 1;
                sim.Step();
                most = Math.Max(most, sim.Cars.Count);
                Assert.AreEqual(sim.Cars.Count, sim.Residents.Count(r => r.State == ResidentState.Out || r.State == ResidentState.Back), "a car on the road for each resident who is out, and no other");
                foreach (Resident r in sim.Residents)
                {
                    if (r.State == ResidentState.Away)
                    {
                        seenAway.Add(r);
                        Assert.AreNotEqual(ZoneKind.Residential, sim.Doors[r.Place].Kind);
                    }
                    if (r.State == ResidentState.Home && seenAway.Contains(r)) cameHome.Add(r);
                }
            }
            TestContext.WriteLine("ACC residents " + sim.Residents.Count + " doors " + sim.Doors.Count + " trips " + sim.ResidentTrips + " lost " + sim.ResidentsLost
                + " ratio " + (sim.ResidentSeconds / sim.ResidentIdeal).ToString("0.00") + " most cars " + most + " crashes " + sim.Crashes + " bumps " + sim.Bumps);
            Assert.Greater(cameHome.Count, sim.Residents.Count * 0.9, "nearly everyone has been out and back in twenty minutes");
            Assert.AreEqual(0, sim.Crashes);
            Assert.AreEqual(0, sim.ResidentsLost, "nobody goes astray");
            Assert.Less(sim.ResidentSeconds / sim.ResidentIdeal, 3.6, "and the drives take no longer than a town of stop signs makes them");
            // Every car on the road is somebody's, since nothing comes in from the edge.
            Assert.IsTrue(sim.Cars.All(c => c.Resident >= 0));
        }

        [Test]
        public void ResidentsShareTheRoadWithTrafficPassingThrough()
        {
            EditableMap map;
            World world = Town(3, out map);
            foreach (uint seed in new uint[] { 1, 2, 3 })
            {
                var sim = new Simulation(world, seed) { ArrivalsPerMinute = 4, UseRoutes = true, HomeStay = 240, AwayStay = 150 };
                sim.Settle();
                for (int i = 0; i < 30 * 900; i++)
                {
                    foreach (Car c in sim.Cars) c.Drv.Compliance = 1;
                    sim.Step();
                }
                TestContext.WriteLine("ACC seed " + seed + " trips " + sim.ResidentTrips + " lost " + sim.ResidentsLost + " through " + sim.Arrived + " crashes " + sim.Crashes);
                Assert.AreEqual(0, sim.Crashes, "seed " + seed);
                Assert.Greater(sim.ResidentTrips, sim.Residents.Count);
                Assert.Greater(sim.Arrived, 20);
                Assert.LessOrEqual(sim.ResidentsLost, 1);
            }
        }

        [Test]
        public void OnAvenuesResidentsGetIntoTheLaneForTheirTurnAndNoneLeavesTheMap()
        {
            // Four lanes, and blocks short enough that a driver who needs the other lane has to drop back and tuck in
            // behind whoever is alongside. They used to keep pace side by side for the whole block and give the turn up,
            // and near the edge of the map that took one car in fourteen off it.
            EditableMap map;
            World world = Town(6, out map, true);
            var sim = new Simulation(world, 7) { ArrivalsPerMinute = 0, MaxCars = 1000, HomeStay = 420, AwayStay = 300 };
            Assert.IsFalse(sim.DropBack, "off unless asked for: older traffic is as it was");
            sim.Settle();
            Assert.IsTrue(sim.DropBack);
            for (int i = 0; i < 30 * 600; i++) sim.Step();
            TestContext.WriteLine("ACC avenues: residents " + sim.Residents.Count + " trips " + sim.ResidentTrips + " lost " + sim.ResidentsLost + " crashes " + sim.Crashes + " tables " + sim.Routes.LaneTables);
            Assert.Greater(sim.ResidentTrips, 300);
            Assert.AreEqual(0, sim.ResidentsLost);
            Assert.AreEqual(0, sim.Crashes);
        }

        [Test]
        public void ALotWithNowhereToGoKeepsItsCarsAtHome()
        {
            // Homes on a street with no business anywhere: there are cars, and nobody sets out.
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(new Vec(-300, 0), new Vec(300, 0), RoadType.ById("s2"), true));
            map.SetZone(-6, 1, 6, 3, ZoneKind.Residential);
            World world = map.ToWorld();
            world.Lots = map.Lots(world.ZonedSquares);
            var sim = new Simulation(world, 1) { ArrivalsPerMinute = 0 };
            sim.Settle();
            Assert.Greater(sim.Residents.Count, 0);
            // With no business anywhere, nobody sets out.
            for (int i = 0; i < 30 * 120; i++) sim.Step();
            Assert.AreEqual(0, sim.Cars.Count);
            Assert.AreEqual(0, sim.ResidentTrips);
        }
    }
}
