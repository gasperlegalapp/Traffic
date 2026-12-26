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
    /// its people have made a few drives and were not held up much on them. Shops and works followed
    /// ("make shops and works grow next"): one grows once enough people have reached it.
    /// </summary>
    public class GrowthTests
    {
        private const double Sq = EditableMap.ZoneSquare;

        [Test]
        public void AHomeWithABuildingPickedForItStillBuildsUp()
        {
            // The player picks what stands on a lot, and the lot goes on building up all the same: "keep growing even
            // after i pick a building". (At first a picked lot was held as it was picked.)
            EditableMap map;
            ResidentTests.Town(3, out map);
            var kept = new List<long>();
            foreach (Lot lot in map.Built)
            {
                if (lot.Kind != ZoneKind.Residential || lot.Size != 1 || kept.Count >= 6) continue;
                int house = Enumerable.Range(0, Lot.Models(lot.Kind, lot.Size)).First(m => Lot.LevelOf(lot.Kind, lot.Size, m) == 0);
                Assert.IsTrue(map.SetModel(lot.I, lot.J, house));
                kept.Add(EditableMap.ZoneKey(lot.I, lot.J));
            }
            Assert.AreEqual(6, kept.Count);
            World world = map.ToWorld();
            world.Lots = map.Lots(world.ZonedSquares);
            var sim = new Simulation(world, 9) { ArrivalsPerMinute = 0, Growth = true };
            sim.Settle();
            for (int i = 0; i < 30 * 60 * 25; i++) sim.Step();
            int picked = 0, others = 0;
            foreach (Lot lot in world.Lots)
            {
                if (kept.Contains(EditableMap.ZoneKey(lot.I, lot.J)))
                {
                    picked += lot.Level;
                    // What it has built up into is the game's choice for that level, and stands clear of its parking.
                    if (lot.Level > 0) Assert.AreEqual(Footprints.Pick(lot.Kind, lot.Size, lot.Level, lot.Seed), lot.ModelAt(lot.Level));
                }
                else if (lot.Kind == ZoneKind.Residential) others += lot.Level;
            }
            Assert.Greater(picked, 2, "the homes whose houses were picked did not build up");
            Assert.Greater(others, 10);
            Assert.AreEqual(0, sim.Crashes);
        }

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
            Assert.AreEqual(sim.Grown + sim.GrownBusinesses, told.Count, "the game is told of each one");
            Assert.AreEqual(sim.Grown, world.Lots.Where(l => l.Kind == ZoneKind.Residential).Sum(l => l.Level));
            Assert.AreEqual(sim.GrownBusinesses, world.Lots.Where(l => l.Kind != ZoneKind.Residential).Sum(l => l.Level));
            foreach (Lot lot in world.Lots) Assert.LessOrEqual(lot.Level, Footprints.Highest(lot.Kind, lot.Size));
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
            Assert.AreEqual(0, held.GrownBusinesses);
            // Until it does not grow, growth changes nothing in the traffic: the two towns ran alike.
            Assert.AreEqual(plain.ResidentTrips, held.ResidentTrips);
            Assert.AreEqual(plain.Cars.Count, held.Cars.Count);
            for (int i = 0; i < plain.Cars.Count; i++) Assert.AreEqual(plain.Cars[i].X, held.Cars[i].X, 1e-9);
        }

        [Test]
        public void GrowthGoesInStepsAndStopsWhileTheTownIsHeldUp()
        {
            // The cars a level brings come after it was judged, so the town was growing past what its roads carry (the
            // player: "fix the lag so growth doesn't overshoot"). Never more than a share of the town's cars are new at once.
            EditableMap map;
            World world = Homely(out map);
            var sim = new Simulation(world, 9) { ArrivalsPerMinute = 0, Growth = true };
            sim.Settle();
            int most = 0, start = sim.Residents.Count;
            double worst = 0;
            for (int i = 0; i < 30 * 60 * 20; i++)
            {
                sim.Step();
                if (i % 30 != 0) continue;
                int fresh = sim.Newcomers();
                most = Math.Max(most, fresh);
                Assert.LessOrEqual(fresh, Math.Max(sim.GrowLeast, sim.GrowAtOnce * sim.Residents.Count) + 1e-9, "too many new cars at once");
                worst = Math.Max(worst, sim.TownLately);
            }
            TestContext.WriteLine("ACC steps: residents " + start + " then " + sim.Residents.Count + ", homes grew " + sim.Grown + " times, most cars new at once " + most
                + ", the town's drives lately at most " + worst.ToString("0.00") + " times empty roads, " + sim.TownLately.ToString("0.00") + " at the end");
            Assert.Greater(sim.Grown, 20);
            Assert.Greater(most, 4, "it does go in steps of some size");
            Assert.Greater(sim.TownLately, 1.5);
            // A car is new until it has finished a drive: there are none among those that were there from the start.
            Assert.IsTrue(sim.Residents.Take(start).All(r => r.NewUntil == 0));

            // With no limit on how many at once, as it was, the first wave is far bigger.
            World loose = Homely(out map);
            var all = new Simulation(loose, 9) { ArrivalsPerMinute = 0, Growth = true, GrowAtOnce = 0, GrowTownUnder = 0 };
            all.Settle();
            for (int i = 0; i < 30 * 60 * 20; i++) all.Step();
            Assert.AreEqual(0, all.Newcomers());
            Assert.Greater(all.Grown, sim.Grown);

            // And while the town's drives as a whole are held up no home grows, though a shop still can: here the town is
            // never quick enough.
            World slow = Homely(out map);
            var held = new Simulation(slow, 9) { ArrivalsPerMinute = 0, Growth = true, GrowTownUnder = 0.25 };
            held.Settle();
            for (int i = 0; i < 30 * 60 * 20; i++) held.Step();
            Assert.Greater(held.TownLately, 0.25 * held.GrowWhenUnder);
            // (The first few come home before any drive has been finished and counted.)
            Assert.Less(held.Grown, 6);
            Assert.Greater(held.GrownBusinesses, 0);
            Assert.IsTrue(slow.Lots.Where(l => l.Kind == ZoneKind.Residential).All(l => l.Level <= 1));
        }

        [Test]
        public void ShopsAndWorksGrowAsPeopleReachThem()
        {
            // A town that is mostly homes, so that its few shops and works each see plenty of people.
            EditableMap map;
            World world = Homely(out map);
            var sim = new Simulation(world, 9) { ArrivalsPerMinute = 0, Growth = true };
            sim.Settle();
            int shops = world.Lots.Count(l => l.Kind == ZoneKind.Commercial), works = world.Lots.Count(l => l.Kind == ZoneKind.Industrial);
            Assert.Greater(shops, 3);
            Assert.Greater(works, 3);
            var told = new List<int>();
            sim.OnGrowth = lot => told.Add(lot);
            double first = -1;
            for (int i = 0; i < 30 * 60 * 30; i++)
            {
                sim.Step();
                if (first < 0 && sim.GrownBusinesses > 0) first = sim.Time;
            }
            int shopsUp = world.Lots.Count(l => l.Kind == ZoneKind.Commercial && l.Level > 0), worksUp = world.Lots.Count(l => l.Kind == ZoneKind.Industrial && l.Level > 0);
            TestContext.WriteLine("ACC business growth: shops " + shops + " of which grown " + shopsUp + ", works " + works + " of which grown " + worksUp + ", at the top "
                + world.Lots.Count(l => l.Kind != ZoneKind.Residential && l.Level == 2) + "; the first after " + (first / 60).ToString("0.0") + " min; homes grew " + sim.Grown + " times; drives at "
                + (sim.ResidentSeconds / sim.ResidentIdeal).ToString("0.00") + " times empty roads");
            Assert.Greater(shopsUp, shops / 5);
            Assert.Greater(worksUp, works / 5);
            Assert.Less(first, 900);
            Assert.AreEqual(sim.GrownBusinesses, world.Lots.Where(l => l.Kind != ZoneKind.Residential).Sum(l => l.Level));
            Assert.AreEqual(sim.GrownBusinesses, told.Count(lot => world.Lots[lot].Kind != ZoneKind.Residential));
            foreach (Lot lot in world.Lots) Assert.LessOrEqual(lot.Level, Footprints.Highest(lot.Kind, lot.Size));
            // A business keeps no cars of its own however far it has grown.
            for (int d = 0; d < sim.Doors.Count; d++)
            {
                if (sim.Doors[d].Kind != ZoneKind.Residential) Assert.AreEqual(0, sim.Residents.Count(r => r.Home == d));
            }
            // No visitor's car stands inside a building that has grown: the places were laid clear of all it would ever be.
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
        public void ABusinessThatHasGrownDrawsMoreOfTheTown()
        {
            // One business in four at the top and the rest as they started: each of those is picked three times as often.
            EditableMap map;
            World world = Homely(out map);
            var big = new HashSet<int>();
            for (int d = 0, n = 0; d < world.Doors.Count; d++)
            {
                if (world.Doors[d].Kind == ZoneKind.Residential || n++ % 4 != 0) continue;
                world.Lots[world.Doors[d].Lot].Level = 2;
                big.Add(d);
            }
            Assert.Greater(big.Count, 8);
            var sim = new Simulation(world, 4) { ArrivalsPerMinute = 0 };
            sim.Settle();
            var visits = new Dictionary<int, int>();
            var was = new List<ResidentState>();
            for (int i = 0; i < 30 * 60 * 30; i++)
            {
                sim.Step();
                // Each stay away is counted once, as it begins.
                for (int r = 0; r < sim.Residents.Count; r++)
                {
                    Resident one = sim.Residents[r];
                    if (r >= was.Count) was.Add(one.State);
                    if (one.State == ResidentState.Away && was[r] != ResidentState.Away && one.Place >= 0)
                    {
                        int n;
                        visits.TryGetValue(one.Place, out n);
                        visits[one.Place] = n + 1;
                    }
                    was[r] = one.State;
                }
            }
            int others = sim.Doors.Count(d => d.Kind != ZoneKind.Residential) - big.Count, toBig = visits.Where(v => big.Contains(v.Key)).Sum(v => v.Value);
            double eachBig = toBig / (double)big.Count, each = (visits.Values.Sum() - toBig) / (double)others;
            TestContext.WriteLine("ACC draw: " + visits.Values.Sum() + " stays away, " + eachBig.ToString("0.0") + " at each of the " + big.Count + " businesses that have grown, " + each.ToString("0.0") + " at each of the " + others + " others");
            Assert.Greater(visits.Values.Sum(), 300);
            Assert.Greater(eachBig, 2.2 * each);
            Assert.Less(eachBig, 4.0 * each);
            Assert.AreEqual(0, sim.Grown + sim.GrownBusinesses, "nothing grows unless asked");
        }

        /// <summary>A town of nine blocks that is two thirds homes, with works and shops in the last third.</summary>
        private static World Homely(out EditableMap map)
        {
            map = new EditableMap();
            RoadType street = RoadType.ById("s2");
            const int half = 12;
            for (int k = -half; k <= half; k += 8)
            {
                map.TryAdd(new Vec(-half * Sq - 60, k * Sq), new Vec(half * Sq + 60, k * Sq), street, true);
                map.TryAdd(new Vec(k * Sq, -half * Sq - 60), new Vec(k * Sq, half * Sq + 60), street, true);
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
            // A shop's level is kept the same way.
            Lot shop = map.Lots().First(l => l.Kind == ZoneKind.Commercial);
            Assert.IsTrue(map.SetLevel(shop.I, shop.J, 1));
            Assert.AreEqual(1, EditableMap.Parse(map.Serialize()).Lots().Single(l => l.I == shop.I && l.J == shop.J).Level);
            map.SetLevel(shop.I, shop.J, 0);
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
