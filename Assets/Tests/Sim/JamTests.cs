using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Traffic.Sim;

namespace Traffic.Tests
{
    /// <summary>
    /// A big intersection jammed solid: a five-lane avenue crossing an avenue with a median, with
    /// more traffic arriving than can get through. It was found by drawing towns and running them
    /// (Tools/ResidentBench scenes): cars creeping through the middle nudged each other at walking
    /// pace, six fender benders in ten minutes, and the player asked for that to be fixed.
    /// </summary>
    public class JamTests
    {
        private const double Sq = EditableMap.ZoneSquare;

        private static Vec At(double i, double j)
        {
            return new Vec(i * Sq, j * Sq);
        }

        private static Simulation Jam(uint seed)
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(At(-18, 0), At(18, 0), RoadType.ById("a4t"), true));
            Assert.IsNull(map.TryAdd(At(0, -14), At(0, 14), RoadType.ById("a4b"), true));
            foreach (int n in new[] { -10, 10 })
            {
                Assert.IsNull(map.TryAdd(At(n, -14), At(n, 14), RoadType.ById("s2"), true));
                Assert.IsNull(map.TryAdd(At(-18, n), At(18, n), RoadType.ById("s2"), true));
            }
            map.SetZone(-17, -13, -7, 13, ZoneKind.Residential);
            map.SetZone(-6, -13, 6, 13, ZoneKind.Commercial);
            map.SetZone(7, -13, 17, 13, ZoneKind.Industrial);
            World world = map.ToWorld();
            world.Lots = map.Lots(world.ZonedSquares);
            world.Doors = Driveways.Find(world);
            var sim = new Simulation(world, seed) { ArrivalsPerMinute = 4, MaxCars = 400, HomeStay = 150, AwayStay = 100, ArrivalBuses = 0.02, ArrivalCampers = 0.04, UseRoutes = true };
            sim.Settle();
            return sim;
        }

        [Test]
        public void AJammedCrossingOfTwoAvenuesNeitherBumpsNorLocks()
        {
            // This run of the dice had all six of the fender benders.
            Simulation sim = Jam(11);
            double longest = 0, cars = 0;
            int steps = 30 * 600, lastMinutes = 0;
            for (int i = 0; i < steps; i++)
            {
                sim.Step();
                cars += sim.Cars.Count;
                foreach (Car c in sim.Cars) longest = Math.Max(longest, c.BoxWait);
                if (i == steps - 30 * 180) lastMinutes = sim.Arrived;
            }
            TestContext.WriteLine("ACC jam: crashes " + sim.Crashes + ", eased through " + sim.Squeezes + ", through " + sim.Arrived + " (" + (sim.Arrived - lastMinutes) + " in the last three minutes), longest stand in a junction " + longest.ToString("0") + " s, on the road " + (cars / steps).ToString("0"));
            Assert.Greater(cars / steps, 120, "it is jammed");
            Assert.AreEqual(0, sim.Crashes, "cars creeping through a jammed intersection bumped each other");
            // And it does not lock instead: with the bumps gone, four cars once stood in a ring for five minutes, each in the
            // next one's way. One that has stood boxed in for forty seconds eases through; that is rare, and traffic keeps moving.
            // (It was rarer still once drivers running a red stopped standing in the middle of the crossing, which is what
            // began most of those rings: RedLightTests. Six runs of this crossing then had none, and nobody stood over 21 s.)
            Assert.Less(longest, 60, "somebody stood in the intersection for a minute");
            Assert.Greater(sim.Arrived, 400);
            Assert.Greater(sim.Arrived - lastMinutes, 110, "the flow fell away toward the end");
            Assert.LessOrEqual(sim.Squeezes, 2);
            // Nor do the people who live here give up on a turn and drive off the map. In the wrong lane for a turn, with
            // nothing their own lane allows that leads home (straight on is the edge of the map), they used to go straight
            // on: one drive in six ended that way here, mostly where the left-turn lane was full or come upon too fast.
            // Now they stop short of the solid line and wait for a gap into the lane they need.
            TestContext.WriteLine("ACC jam, residents: drives " + sim.ResidentTrips + ", lost " + sim.ResidentsLost);
            Assert.LessOrEqual(sim.ResidentsLost, 1, "residents drove off the map");
            Assert.Greater(sim.ResidentTrips, 40);
        }

        [Test]
        public void ACarHeldInAnIntersectionStandsStill()
        {
            // The cause of the bumps: a car told to hold for one further into the stretch their paths share was given a
            // stopping place 0.2 m on from wherever it was, so it crept on at about 0.15 m/s into the car it was holding for.
            // Nobody who is standing in a jammed intersection waiting on another now moves at all, short of easing through.
            Simulation sim = Jam(11);
            int holding = 0;
            double worst = 0, after2 = 0;
            var held = new Dictionary<int, int>();
            for (int i = 0; i < 30 * 420; i++)
            {
                sim.Step();
                var now = new HashSet<int>();
                foreach (Car c in sim.Cars)
                {
                    if (c.Squeezing || c.Crashed || sim.World.Lanes[c.Lane].Kind != LaneKind.Connector) continue;
                    // Told to hold right where it is (or, as it once was, a hand's breadth on from wherever it is).
                    if (c.StopKind != Binding.Yield || Math.Abs(c.StopDist) > 0.25) continue;
                    now.Add(c.Id);
                    int steps;
                    held.TryGetValue(c.Id, out steps);
                    held[c.Id] = ++steps;
                    // It comes to rest gently from whatever crawl it was at: five seconds on it is not to be moving.
                    if (steps == 60) after2 = Math.Max(after2, c.V);
                    if (steps < 150) continue;
                    holding++;
                    worst = Math.Max(worst, c.V);
                }
                foreach (int id in held.Keys.Where(id => !now.Contains(id)).ToList()) held.Remove(id);
            }
            TestContext.WriteLine("ACC hold: steps held five seconds or more " + holding + ", fastest then " + worst.ToString("0.0000") + " m/s; fastest two seconds in " + after2.ToString("0.000"));
            Assert.Greater(holding, 10, "cars do hold in the middle of this one");
            Assert.Less(worst, 0.02, "a car holding for another crept forward");
        }
    }
}
