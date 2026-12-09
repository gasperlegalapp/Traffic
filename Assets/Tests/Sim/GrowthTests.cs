using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Traffic.Sim;

namespace Traffic.Tests
{
    /// <summary>
    /// Homes that build up while the traffic runs. The player asked for the zones to "build up even
    /// more, like the apartment buildings", over time. The rule: a home is given its next level once
    /// its people have made a few drives and were not held up much on them.
    /// </summary>
    public class GrowthTests
    {
        private const double Sq = EditableMap.ZoneSquare;

        [Test]
        public void HomesGrowWhereTheirPeopleGetAboutAndBringMoreCars()
        {
            EditableMap map;
            World world = ResidentTests.Town(3, out map);
            var sim = new Simulation(world, 9) { ArrivalsPerMinute = 0, Growth = true };
            sim.Settle();
            int homes = world.Lots.Count(l => l.Kind == ZoneKind.Residential), before = sim.Residents.Count;
            Assert.IsTrue(world.Lots.All(l => l.Level == 0));
            var told = new List<int>();
            sim.OnGrowth = lot => told.Add(lot);
            double first = -1;
            for (int i = 0; i < 30 * 60 * 25; i++)
            {
                sim.Step();
                if (first < 0 && sim.Grown > 0) first = sim.Time;
            }
            TestContext.WriteLine("ACC growth: homes " + homes + ", grew " + sim.Grown + " times, the first after " + (first / 60).ToString("0.0") + " min; residents " + before + " then " + sim.Residents.Count
                + "; level 1: " + world.Lots.Count(l => l.Level == 1) + ", level 2: " + world.Lots.Count(l => l.Level == 2) + "; drives at " + (sim.ResidentSeconds / sim.ResidentIdeal).ToString("0.00") + " times empty roads");
            // In a quiet town most homes have grown a level within the half hour, the first within ten minutes.
            Assert.Greater(sim.Grown, homes / 2);
            Assert.Less(first, 600);
            Assert.AreEqual(sim.Grown, told.Count, "the game is told of each one");
            Assert.AreEqual(sim.Grown, world.Lots.Sum(l => l.Level));
            foreach (int lot in told) Assert.AreEqual(ZoneKind.Residential, world.Lots[lot].Kind);
            foreach (Lot lot in world.Lots) Assert.LessOrEqual(lot.Level, Footprints.Highest(lot.Kind, lot.Size));
            Assert.IsTrue(world.Lots.Where(l => l.Kind != ZoneKind.Residential).All(l => l.Level == 0), "shops and works do not grow yet");
            // Every home keeps the cars its level gives it, each resident's place at home is its own, and it is one of the
            // places that are in use.
            for (int d = 0; d < sim.Doors.Count; d++)
            {
                Door door = sim.Doors[d];
                Lot lot = world.Lots[door.Lot];
                if (lot.Kind != ZoneKind.Residential) continue;
                List<Resident> live = sim.Residents.Where(r => r.Home == d).ToList();
                Assert.AreEqual(Driveways.Cars(lot), live.Count);
                var places = live.Where(r => r.HomeSpot >= 0).Select(r => r.HomeSpot).ToList();
                Assert.AreEqual(places.Count, places.Distinct().Count());
                Assert.IsTrue(places.All(p => p < Driveways.Open(lot, door)));
            }
            Assert.Greater(sim.Residents.Count, before + sim.Grown / 2);
            // No car stands inside a building, grown or not: the places were laid clear of all it would ever be.
            foreach (Car c in sim.OffRoad)
            {
                if (!c.Parked) continue;
                foreach (Lot lot in world.Lots)
                {
                    double[] at = Footprints.At(lot.Kind, lot.Size, lot.Level, lot.Seed);
                    double ux = Math.Cos(lot.Facing), uy = Math.Sin(lot.Facing), unit = lot.Unit;
                    for (double along = -2.25; along <= 2.26; along += 0.75)
                    {
                        double x = c.X + Math.Cos(c.H) * along - lot.Stand.X, y = c.Y + Math.Sin(c.H) * along - lot.Stand.Y;
                        double t = (x * ux + y * uy) / unit, a = (-x * uy + y * ux) / unit;
                        Assert.IsFalse(t > at[0] && t < at[1] && a > at[2] && a < at[3], "a car parked inside a building that has grown");
                    }
                }
            }
            Assert.AreEqual(0, sim.Crashes);
            Assert.AreEqual(0, sim.ResidentsLost);
        }

        [Test]
        public void NothingGrowsUnlessAskedOrWhereDrivesAreHeldUp()
        {
            // Off unless asked for: the same town, the same dice, and nothing grows.
            EditableMap map;
            World world = ResidentTests.Town(3, out map);
            var plain = new Simulation(world, 9) { ArrivalsPerMinute = 0 };
            plain.Settle();
            for (int i = 0; i < 30 * 60 * 12; i++) plain.Step();
            Assert.AreEqual(0, plain.Grown);
            Assert.IsTrue(world.Lots.All(l => l.Level == 0));
            Assert.Greater(plain.ResidentTrips, 100);

            // And asked for, a home whose people are held up does not grow. Here nobody could be quick enough: a drive
            // always takes longer than it would on empty roads with no stops.
            World slow = ResidentTests.Town(3, out map);
            var held = new Simulation(slow, 9) { ArrivalsPerMinute = 0, Growth = true, GrowWhenUnder = 1.0 };
            held.Settle();
            for (int i = 0; i < 30 * 60 * 12; i++) held.Step();
            Assert.AreEqual(0, held.Grown);
            // Until it does not grow, growth changes nothing in the traffic: the two towns ran alike.
            Assert.AreEqual(plain.ResidentTrips, held.ResidentTrips);
            Assert.AreEqual(plain.Cars.Count, held.Cars.Count);
            for (int i = 0; i < plain.Cars.Count; i++) Assert.AreEqual(plain.Cars[i].X, held.Cars[i].X, 1e-9);
        }

        [Test]
        public void HowBuiltUpAHomeIsStaysWithTheDrawing()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(new Vec(-20 * Sq, 0), new Vec(20 * Sq, 0), RoadType.ById("s2"), true));
            map.SetZone(-4, 1, 4, 3, ZoneKind.Residential);
            List<Lot> lots = map.Lots();
            string plain = map.Serialize();
            Lot home = lots[2];
            // The game records a home that has grown, and it is still so when the lots are next worked out, when another
            // zone is placed, and when the drawing is saved and read back.
            Assert.IsTrue(map.SetLevel(home.I, home.J, 2));
            Assert.IsFalse(map.SetLevel(99, 99, 1));
            Assert.AreEqual(2, map.Lots().Single(l => l.I == home.I && l.J == home.J).Level);
            map.SetZone(8, 1, 9, 3, ZoneKind.Commercial);
            Assert.AreEqual(2, map.Lots().Single(l => l.I == home.I && l.J == home.J).Level);
            EditableMap read = EditableMap.Parse(map.Serialize());
            Lot again = read.Lots().Single(l => l.I == home.I && l.J == home.J);
            Assert.AreEqual(2, again.Level);
            Assert.AreEqual(home.Seed, again.Seed);
            Assert.AreEqual(1, read.Lots().Count(l => l.Level > 0));
            // A level a lot of that kind cannot have is brought down to the highest it can.
            Assert.IsTrue(map.SetLevel(home.I, home.J, 9));
            Assert.AreEqual(Footprints.Highest(ZoneKind.Residential, home.Size), map.Lots().Single(l => l.I == home.I && l.J == home.J).Level);
            // A drawing in which nothing has grown saves exactly as it did before there was growth.
            map.SetLevel(home.I, home.J, 0);
            map.SetZone(8, 1, 9, 3, ZoneKind.None);
            map.Lots();
            Assert.AreEqual(plain, map.Serialize());
            // And a home that has grown keeps more cars, and has a place open for each where there is room across its front.
            map.SetLevel(home.I, home.J, 2);
            World world = map.ToWorld();
            world.Lots = map.Lots(world.ZonedSquares);
            world.Doors = Driveways.Find(world);
            int index = world.Lots.FindIndex(l => l.I == home.I && l.J == home.J);
            Door door = world.Doors.Single(d => d.Lot == index);
            Assert.Greater(Driveways.Cars(world.Lots[index]), 1);
            Assert.AreEqual(Math.Min(door.Places, Driveways.Cars(world.Lots[index])), Driveways.Open(world.Lots[index], door));
            Lot house = world.Lots.First(l => l.Level == 0 && l.Size == 1);
            Assert.AreEqual(1, Driveways.Cars(house));
            Assert.AreEqual(1, Driveways.Open(house, world.Doors.Single(d => world.Lots[d.Lot] == house)));
        }
    }
}
