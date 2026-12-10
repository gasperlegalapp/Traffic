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
        public static World Town(int blocks, out EditableMap map, bool avenues = false, bool shopsInFront = false)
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
            // Or the whole town is homes in the middle of each block behind two rows of works along every street: a home
            // has no front on any road, and only an alley reaches it.
            if (shopsInFront)
            {
                for (int i = -half + 1; i <= half - 1; i++)
                {
                    for (int j = -half + 1; j <= half - 1; j++)
                    {
                        int a = (i + half) % 8, b = (j + half) % 8;
                        if (a == 0 || b == 0) continue;
                        bool front = a <= 2 || a >= 6 || b <= 2 || b >= 6;
                        // (Works, not shops: a shop with a yard has a car park in it and stands hard against one side of its
                        // lot, and no alley gets past those.)
                        map.SetZone(i, j, i, j, front ? ZoneKind.Industrial : ZoneKind.Residential);
                    }
                }
            }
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
                // (But for one who is off the map just now, turning round to come back in.)
                Assert.AreEqual(sim.Cars.Count, sim.Residents.Count(r => (r.State == ResidentState.Out || r.State == ResidentState.Back) && r.Car != null && !r.Car.Gone), "a car on the road for each resident who is out, and no other");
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
                Assert.Greater(sim.ResidentTrips, sim.Residents.Count * 0.75);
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
            Assert.Greater(sim.ResidentTrips, 150);
            Assert.AreEqual(0, sim.ResidentsLost);
            Assert.AreEqual(0, sim.Crashes);
        }

        /// <summary>The points along a parked car's length, for asking what it stands on.</summary>
        private static IEnumerable<Vec> Along(PathPose p)
        {
            for (double d = -2.25; d <= 2.26; d += 0.75) yield return new Vec(p.X + Math.Cos(p.H) * d, p.Y + Math.Sin(p.H) * d);
        }

        private static double Away(Vec a, Vec b)
        {
            return Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
        }

        [Test]
        public void DrivewaysAreShortAndStraightAndCarsStandInFrontOfTheBuilding()
        {
            // The player's rules, from looking at a town close in: "driveways... shouldn't be curved when they meet the road.
            // They should be straight"; "we would just have the cars park in the very front of the building... not everything
            // has to have a long driveway going back into the zone"; and no car inside a house, which there was.
            // A town of streets and one with avenues, whose pavement comes right up to the lots.
            foreach (bool avenues in new[] { false, true })
            {
                EditableMap map;
                World world = Town(3, out map, avenues);
                List<Door> doors = Driveways.Find(world);
                Assert.AreEqual(world.Lots.Count, doors.Count, "every lot in a town has a door");
                var places = new List<KeyValuePair<int, PathPose>>();
                int homes = 0, homesWithAll = 0, atFront = 0;
                foreach (Door door in doors)
                {
                    Lot lot = world.Lots[door.Lot];
                    Lane lane = world.Lanes[door.Lane];
                    Assert.GreaterOrEqual(door.S, 6 - 1e-6);
                    Assert.LessOrEqual(door.S, lane.Length - 6 + 1e-6);
                    if (lot.Kind == ZoneKind.Residential) homes++;
                    if (door.Berths == null) continue;
                    Assert.IsFalse(door.ByAlley, "an alley to a lot that is at the road");
                    if (lot.Kind == ZoneKind.Residential && door.Places >= Driveways.Cars(lot)) homesWithAll++;
                    PathPose on = lane.Path.At(door.S);
                    foreach (Paving strip in door.Strips)
                    {
                        // Straight, and square off the road.
                        Assert.AreEqual(2, strip.Line.Length, "a driveway with a bend in it");
                        double dx = strip.Line[1].X - strip.Line[0].X, dy = strip.Line[1].Y - strip.Line[0].Y, length = Math.Sqrt(dx * dx + dy * dy);
                        Assert.Less(Math.Abs(dx / length * Math.Cos(on.H) + dy / length * Math.Sin(on.H)), 0.2, "a driveway that is not square to its road");
                        if (!door.Bays) Assert.Less(length, 9, "a long driveway");
                    }
                    foreach (Berth berth in door.Berths)
                    {
                        // The way in starts beside the lane where the door is, heading as the lane does.
                        Assert.AreEqual(Driveways.Aside, Away(berth.In[0], new Vec(on.X, on.Y)), 0.01);
                        PathPose sets = Driveways.PoseIn(berth, 0.1);
                        Assert.Less(Math.Abs(Math.Atan2(Math.Sin(sets.H - on.H), Math.Cos(sets.H - on.H))), 0.35);
                        PathPose p = Driveways.PoseIn(berth, berth.Stop);
                        places.Add(new KeyValuePair<int, PathPose>(door.Lot, p));
                        if (door.Bays) continue;
                        atFront++;
                        // Nose in, facing the building, in front of it: between the road and its front wall.
                        Assert.Greater(Math.Cos(p.H - (lot.Facing + Math.PI)), 0.99);
                        double x0, y0, x1, y1;
                        lot.Building(out x0, out y0, out x1, out y1);
                        double front = Math.Cos(lot.Facing) > 0.5 ? x1 : Math.Cos(lot.Facing) < -0.5 ? -x0 : Math.Sin(lot.Facing) > 0.5 ? y1 : -y0;
                        double nose = (p.X - 2.25 * Math.Cos(lot.Facing)) * Math.Cos(lot.Facing) + (p.Y - 2.25 * Math.Sin(lot.Facing)) * Math.Sin(lot.Facing);
                        Assert.Greater(nose, front + 0.2, "a car's nose past the front of its building");
                        // It backs out the way it came, waits off the road for a gap, and ends beside the lane where it comes out.
                        Assert.IsNull(berth.Back);
                        Assert.Greater(berth.Hold, berth.BackTo);
                        PathPose held = Driveways.PoseIn(berth, berth.Hold), joins = lane.Path.At(berth.OutS), out_ = Driveways.PoseIn(berth, berth.BackTo);
                        Assert.Greater(lane.Path.Project(held.X, held.Y).D, 4.4, "waiting for a gap out in the road");
                        Assert.AreEqual(Driveways.Aside, Away(new Vec(out_.X, out_.Y), new Vec(joins.X, joins.Y)), 0.01);
                    }
                }
                Assert.Greater(atFront, 100);
                Assert.Greater(homesWithAll, homes * 0.85, "nearly every home has a place for each of its cars");
                // No car stands in a building (its own or anybody's), on a road, or on another car.
                foreach (KeyValuePair<int, PathPose> place in places)
                {
                    foreach (Vec q in Along(place.Value))
                    {
                        foreach (Lot other in world.Lots)
                        {
                            // As it stands, or as anything it may grow into.
                            double x0, y0, x1, y1;
                            other.Envelope(out x0, out y0, out x1, out y1);
                            Assert.IsFalse(q.X > x0 && q.X < x1 && q.Y > y0 && q.Y < y1, "a car parked inside a building");
                        }
                    }
                }
                for (int i = 0; i < places.Count; i++)
                {
                    for (int k = i + 1; k < places.Count; k++)
                    {
                        Assert.Greater(Away(new Vec(places[i].Value.X, places[i].Value.Y), new Vec(places[k].Value.X, places[k].Value.Y)), 1.9, "two cars in one place");
                    }
                }
                foreach (Lane lane in world.Lanes)
                {
                    for (double at = 0; at <= lane.Length; at += 2)
                    {
                        PathPose p = lane.Path.At(at);
                        foreach (KeyValuePair<int, PathPose> place in places)
                        {
                            foreach (Vec q in Along(place.Value)) Assert.Greater(Away(q, new Vec(p.X, p.Y)), 2.4, "a car parked on the road");
                        }
                        // And no building stands on a road, however wide the road.
                        foreach (Lot lot in world.Lots)
                        {
                            double x0, y0, x1, y1;
                            lot.Envelope(out x0, out y0, out x1, out y1);
                            Assert.IsFalse(p.X > x0 - 1.9 && p.X < x1 + 1.9 && p.Y > y0 - 1.9 && p.Y < y1 + 1.9, "a building on a road");
                        }
                    }
                }
                TestContext.WriteLine("ACC driveways" + (avenues ? ", avenues" : "") + ": " + doors.Count(d => d.Berths != null) + " of " + doors.Count + " lots with places, " + places.Count + " places, " + atFront + " at the front; homes with all theirs " + homesWithAll + " of " + homes);
            }
        }

        [Test]
        public void VisitorsParkInTheBaysBehindAShop()
        {
            // The player: "make visitors park in the bays." A shop with a yard has a way round to it down one side of the
            // building; a car drives in, turns into a bay, and to leave backs out into the aisle and drives out forwards.
            EditableMap map;
            World world = Town(3, out map);
            List<Door> doors = Driveways.Find(world);
            int carParks = 0, bays = 0;
            foreach (Door door in doors)
            {
                Lot lot = world.Lots[door.Lot];
                List<Yards.Bay> painted = Yards.Bays(lot);
                if (!door.Bays)
                {
                    continue;
                }
                carParks++;
                Assert.AreEqual(ZoneKind.Commercial, lot.Kind);
                Assert.Greater(painted.Count, 0);
                Assert.AreEqual(painted.Count, door.Places, "a bay nobody can park in");
                Lane lane = world.Lanes[door.Lane];
                foreach (Berth berth in door.Berths)
                {
                    bays++;
                    // It stands in one of the painted bays, as the bay lies.
                    PathPose p = Driveways.PoseIn(berth, berth.Stop);
                    Assert.IsTrue(painted.Any(b => Away(b.At, new Vec(p.X, p.Y)) < 0.05 && Math.Cos(p.H) * b.Hx + Math.Sin(p.H) * b.Hy > 0.99), "a car parked across the lines");
                    // Backing out starts from where it stands and ends on the way out, which runs to the road and ends
                    // beside the lane, heading as the lane does, further on than the way in.
                    PathPose from = Driveways.PoseOn(berth.Back, berth.BackAt, berth.BackFrom), turned = Driveways.PoseOn(berth.Back, berth.BackAt, 0), goes = Driveways.PoseOn(berth.Leave, berth.LeaveAt, berth.LeaveFrom);
                    Assert.Less(Away(new Vec(from.X, from.Y), new Vec(p.X, p.Y)), 0.05);
                    Assert.Less(Away(new Vec(turned.X, turned.Y), new Vec(goes.X, goes.Y)), 0.3);
                    Assert.Greater(Math.Cos(turned.H - goes.H), 0.9, "it backs out facing the way it will go");
                    Assert.Greater(berth.OutS, door.S);
                    PathPose joins = lane.Path.At(berth.OutS), end = Driveways.PoseOn(berth.Leave, berth.LeaveAt, berth.LeaveAt[berth.LeaveAt.Length - 1] - 0.1);
                    Assert.AreEqual(Driveways.Aside, Away(berth.Leave[berth.Leave.Length - 1], new Vec(joins.X, joins.Y)), 0.01);
                    Assert.Less(Math.Abs(Math.Atan2(Math.Sin(end.H - joins.H), Math.Cos(end.H - joins.H))), 0.35);
                    Assert.Less(berth.LeaveHold, berth.LeaveAt[berth.LeaveAt.Length - 1] - 3, "it waits for its gap before it turns out");
                    // The whole way in and out is clear of every building.
                    var way = new List<Vec>();
                    for (double d = 0; d <= berth.Stop; d += 1) { PathPose q = Driveways.PoseIn(berth, d); way.Add(new Vec(q.X, q.Y)); }
                    way.AddRange(berth.Back);
                    for (double d = berth.LeaveFrom; d <= berth.LeaveAt[berth.LeaveAt.Length - 1]; d += 1) { PathPose q = Driveways.PoseOn(berth.Leave, berth.LeaveAt, d); way.Add(new Vec(q.X, q.Y)); }
                    foreach (Vec q in way)
                    {
                        foreach (Lot other in world.Lots)
                        {
                            double x0, y0, x1, y1;
                            other.Building(out x0, out y0, out x1, out y1);
                            Assert.IsFalse(q.X > x0 - 0.5 && q.X < x1 + 0.5 && q.Y > y0 - 0.5 && q.Y < y1 + 0.5, "the way to a bay through a building");
                        }
                    }
                }
            }
            Assert.Greater(carParks, 15);
            Assert.Greater(bays, 200);

            // And they are used: cars come and go, park in bays, and leave forwards.
            var sim = new Simulation(world, 6) { ArrivalsPerMinute = 0, HomeStay = 60, AwayStay = 80 };
            sim.Settle();
            int inBays = 0, forwards = 0;
            var seen = new HashSet<Resident>();
            for (int i = 0; i < 30 * 600; i++)
            {
                sim.Step();
                foreach (Resident r in sim.Residents)
                {
                    if (r.State != ResidentState.Away || r.Place < 0 || !sim.Doors[r.Place].Bays || r.Spot < 0) continue;
                    if (r.Roll == 0 && !r.Leaving && seen.Add(r)) inBays++;
                    if (r.Roll == 2) forwards++;
                }
            }
            TestContext.WriteLine("ACC bays: car parks " + carParks + ", bays " + bays + ", visits that parked in one " + inBays + ", steps driving out forwards " + forwards + ", trips " + sim.ResidentTrips + ", lost " + sim.ResidentsLost + ", crashes " + sim.Crashes);
            Assert.Greater(inBays, 20);
            Assert.Greater(forwards, 500);
            Assert.AreEqual(0, sim.ResidentsLost);
            Assert.AreEqual(0, sim.Crashes);
        }

        [Test]
        public void LotsBehindOthersAreReachedByAlley()
        {
            // A town with homes behind two rows of shops along every street: the homes have no front on any road.
            EditableMap map;
            World world = Town(3, out map, false, true);
            List<Door> doors = Driveways.Find(world);
            int behind = 0, behindWith = 0, byAlley = 0;
            var places = new List<KeyValuePair<int, PathPose>>();
            foreach (Door door in doors)
            {
                Lot lot = world.Lots[door.Lot];
                Lane lane = world.Lanes[door.Lane];
                if (!lot.Fronts) behind++;
                if (door.ByAlley) Assert.IsFalse(lot.Fronts, "an alley to a lot that is at the road");
                if (door.Berths == null) continue;
                if (!lot.Fronts) behindWith++;
                if (!door.ByAlley) continue;
                byAlley++;
                PathPose on = lane.Path.At(door.S);
                foreach (Berth berth in door.Berths)
                {
                    PathPose p = Driveways.PoseIn(berth, berth.Stop);
                    if (!door.Garage) places.Add(new KeyValuePair<int, PathPose>(door.Lot, p));
                    // No way in or out has the middle of a car inside a wall.
                    foreach (Vec[] line in new[] { berth.In, berth.Back, berth.Leave })
                    {
                        if (line == null) continue;
                        foreach (Vec q in line)
                        {
                            foreach (Lot other in world.Lots)
                            {
                                if (other == lot) continue;
                                double x0, y0, x1, y1;
                                other.Building(out x0, out y0, out x1, out y1);
                                Assert.IsFalse(q.X > x0 && q.X < x1 && q.Y > y0 && q.Y < y1, "an alley through a building");
                            }
                        }
                    }
                    if (berth.Leave == null) continue;
                    // The way out ends beside the lane, further along it, heading its way; it is backed on to from the car's place.
                    Assert.Greater(berth.OutS, door.S);
                    PathPose joins = lane.Path.At(berth.OutS);
                    Assert.AreEqual(Driveways.Aside, Away(berth.Leave[berth.Leave.Length - 1], new Vec(joins.X, joins.Y)), 0.01);
                    PathPose from = Driveways.PoseOn(berth.Back, berth.BackAt, berth.BackFrom);
                    Assert.Less(Away(new Vec(from.X, from.Y), new Vec(p.X, p.Y)), 0.05);
                    Assert.AreEqual(berth.Back[0].X, berth.Leave[0].X, 1e-6);
                    Assert.AreEqual(berth.Back[0].Y, berth.Leave[0].Y, 1e-6);
                }
            }
            for (int i = 0; i < places.Count; i++)
            {
                for (int k = i + 1; k < places.Count; k++)
                {
                    Assert.Greater(Away(new Vec(places[i].Value.X, places[i].Value.Y), new Vec(places[k].Value.X, places[k].Value.Y)), 1.9, "two cars in one place");
                }
            }
            TestContext.WriteLine("ACC behind another lot: " + behindWith + " of " + behind + " have a way in, " + byAlley + " by alley; stretches of alley " + world.Alleys.Count);
            Assert.Greater(behind, 20);
            Assert.Greater(behindWith, behind * 0.9);
            Assert.Greater(byAlley, 20);
            Assert.Greater(world.Alleys.Count, 10);
        }

        [Test]
        public void ACarIsSeenOnItsLotOnItsDrivewayAndOnTheRoadAsOneCar()
        {
            EditableMap map;
            World world = Town(3, out map);
            var sim = new Simulation(world, 9) { ArrivalsPerMinute = 0, HomeStay = 120, AwayStay = 80 };
            sim.Settle();
            // To begin with everybody is at home, and every car with a place on its driveway stands in it.
            Assert.Greater(sim.OffRoad.Count, sim.Residents.Count * 0.5);
            foreach (Resident r in sim.Residents)
            {
                if (r.HomeSpot < 0) continue;
                Berth mine = sim.Doors[r.Home].Berths[r.HomeSpot];
                PathPose place = Driveways.PoseIn(mine, mine.Stop);
                Assert.IsTrue(r.Standing.Parked);
                Assert.AreEqual(place.X, r.Standing.X, 1e-6);
                Assert.AreEqual(place.Y, r.Standing.Y, 1e-6);
            }
            var lastOnRoad = new Dictionary<int, Vec>();
            int rolledIn = 0, backedOut = 0, parkedAway = 0;
            var wasRolling = new Dictionary<Resident, int>();
            for (int i = 0; i < 30 * 600; i++)
            {
                sim.Step();
                // Nobody is in two places: each number is on the road, or off it, or out of sight.
                var numbers = new HashSet<int>();
                foreach (Car c in sim.Cars) Assert.IsTrue(numbers.Add(c.Id));
                foreach (Car c in sim.OffRoad) Assert.IsTrue(numbers.Add(c.Id), "a car both on the road and on a lot");
                foreach (Resident r in sim.Residents)
                {
                    bool driving = r.State == ResidentState.Out || r.State == ResidentState.Back;
                    Assert.AreEqual(driving, r.Car != null);
                    if (driving)
                    {
                        Assert.AreEqual(r.Id, r.Car.Id, "the same car every time it goes out");
                        Assert.Less(r.OffAt, 0);
                        lastOnRoad[r.Id] = new Vec(r.Car.X, r.Car.Y);
                        wasRolling.Remove(r);
                        continue;
                    }
                    if (r.OffAt < 0) continue;
                    Assert.AreSame(r.Standing, sim.OffRoad[r.OffAt]);
                    int before;
                    wasRolling.TryGetValue(r, out before);
                    if (r.Roll > 0 && before == 0 && lastOnRoad.ContainsKey(r.Id))
                    {
                        // Just turned in: it carries on from where it left the road.
                        Vec road = lastOnRoad[r.Id];
                        Assert.Less(Math.Sqrt((road.X - r.Standing.X) * (road.X - r.Standing.X) + (road.Y - r.Standing.Y) * (road.Y - r.Standing.Y)), 1.5);
                        lastOnRoad.Remove(r.Id);
                        rolledIn++;
                        if (r.State == ResidentState.Away) parkedAway++;
                    }
                    if (r.Roll < 0 && before >= 0) backedOut++;
                    Assert.AreEqual(r.Roll == 0 && !r.Leaving, r.Standing.Parked);
                    wasRolling[r] = r.Roll == 0 ? 2 : r.Roll;
                }
            }
            TestContext.WriteLine("ACC rolled in " + rolledIn + " backed out " + backedOut + " parked at a business " + parkedAway + " off road now " + sim.OffRoad.Count);
            Assert.Greater(rolledIn, 100);
            Assert.Greater(backedOut, 100);
            Assert.Greater(parkedAway, 30, "visitors park on a business's driveway too");
            Assert.AreEqual(0, sim.ResidentsLost);
            Assert.AreEqual(0, sim.Crashes);
        }

        [Test]
        public void ACarLeavesAnAlleyForwards()
        {
            // Homes behind a row of shops are reached by alley. Their cars come in along it and park, and to leave
            // they back out on to it and drive out the way they are facing: none backs the length of an alley.
            EditableMap map;
            World world = Town(3, out map, false, true);
            var sim = new Simulation(world, 4) { ArrivalsPerMinute = 0, HomeStay = 120, AwayStay = 80 };
            sim.Settle();
            Assert.Greater(sim.Residents.Count(r => sim.Doors[r.Home].ByAlley), 20, "homes on alleys have cars");
            var backed = new Dictionary<Resident, double>();
            var where = new Dictionary<Resident, Vec>();
            int forwards = 0, cameOut = 0, garaged = 0;
            double furthestBack = 0;
            for (int i = 0; i < 30 * 700; i++)
            {
                sim.Step();
                foreach (Resident r in sim.Residents)
                {
                    bool driving = r.State == ResidentState.Out || r.State == ResidentState.Back;
                    Door at = driving || (r.State == ResidentState.Away && r.Place < 0) ? null : sim.Doors[r.State == ResidentState.Home ? r.Home : r.Place];
                    if (driving)
                    {
                        Vec was;
                        if (where.TryGetValue(r, out was))
                        {
                            // Just come out on to the road: where its way out ended.
                            cameOut++;
                            Assert.Less(Math.Sqrt((was.X - r.Car.X) * (was.X - r.Car.X) + (was.Y - r.Car.Y) * (was.Y - r.Car.Y)), 1.0, "it comes on to the road where it was standing");
                            where.Remove(r);
                        }
                        backed.Remove(r);
                        continue;
                    }
                    if (r.OffAt < 0)
                    {
                        if (at != null && at.Garage && r.Roll == 0 && !r.Leaving) garaged++;
                        continue;
                    }
                    if (r.Leaving) where[r] = new Vec(r.Standing.X, r.Standing.Y);
                    if (at == null || r.Spot < 0 || at.Berths[r.Spot].Leave == null) continue;
                    if (r.Roll == -1)
                    {
                        double had;
                        backed.TryGetValue(r, out had);
                        backed[r] = had + 2.5 * Simulation.Dt;
                        furthestBack = Math.Max(furthestBack, backed[r]);
                    }
                    if (r.Roll == 2) forwards++;
                }
            }
            TestContext.WriteLine("ACC alleys: came out " + cameOut + ", steps going out forwards " + forwards + ", furthest backed " + furthestBack.ToString("0.0") + " m, steps in a garage " + garaged + ", lost " + sim.ResidentsLost + ", crashes " + sim.Crashes);
            Assert.Greater(cameOut, 150);
            Assert.Greater(forwards, 1000);
            Assert.Less(furthestBack, 40, "only out of its own place and on to the alley");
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

        [Test]
        public void LotsBesideARoadThatRunsOffTheMapAreNotCutOff()
        {
            // A street in from the edge of the map with homes along both sides of it, and shops on the street it meets. A
            // car pulls out the way its side of the road runs. So the homes on the side that runs toward the edge could
            // only be left off the map, and the homes on the other side only be come home to from off it: in a town that
            // was drawn, 56 homes of 74 never managed a drive there and back, and their people sat at home or were lost.
            // They turn round off the map, out of sight, and come back in by the same road.
            var map = new EditableMap();
            RoadType street = RoadType.ById("s2");
            Assert.IsNull(map.TryAdd(new Vec(-20 * Sq, 0), new Vec(0, 0), street, true));
            Assert.IsNull(map.TryAdd(new Vec(0, -10 * Sq), new Vec(0, 10 * Sq), street, true));
            map.SetZone(-16, 1, -3, 1, ZoneKind.Residential);
            map.SetZone(-16, -1, -3, -1, ZoneKind.Residential);
            map.SetZone(1, -7, 1, 7, ZoneKind.Commercial);
            World world = map.ToWorld();
            world.Lots = map.Lots(world.ZonedSquares);
            // (With nobody turning left across the road, which is the other way out of the same fix: LeftTurnTests. On a road
            // with a median, or one-way, this is still the only way.)
            var sim = new Simulation(world, 2) { ArrivalsPerMinute = 0, HomeStay = 60, AwayStay = 40, LeftTurns = false };
            sim.Settle();
            List<Door> homes = sim.Doors.Where(d => d.Kind == ZoneKind.Residential).ToList(), shops = sim.Doors.Where(d => d.Kind == ZoneKind.Commercial).ToList();
            Assert.Greater(homes.Count, 10);
            Assert.Greater(shops.Count, 5);
            // Both sides of the street have homes, and one side's lane runs off the map.
            Assert.IsTrue(homes.Any(h => world.Lanes[h.Lane].IsExit));
            Assert.IsTrue(homes.Any(h => world.Lanes[h.Lane].IsEntry));
            foreach (Door home in homes)
            {
                Assert.IsTrue(shops.Any(shop => !double.IsInfinity(sim.DriveTime(home, shop))), "a home with no way to any shop");
                Assert.IsTrue(shops.Any(shop => !double.IsInfinity(sim.DriveTime(shop, home))), "a home with no way back to it");
            }
            // What a drive is reckoned to take counts the turning round.
            Door outward = homes.First(h => world.Lanes[h.Lane].IsExit);
            Assert.Greater(shops.Min(shop => sim.DriveTime(outward, shop)), Routes.TurnBackSeconds);
            var went = new HashSet<int>();
            int most = 0;
            for (int i = 0; i < 30 * 600; i++)
            {
                sim.Step();
                for (int r = 0; r < sim.Residents.Count; r++) if (sim.Residents[r].State == ResidentState.Away) went.Add(r);
                most = Math.Max(most, sim.Residents.Count(r => r.ComesBack >= 0));
            }
            TestContext.WriteLine("ACC off the map and back: residents " + sim.Residents.Count + ", reached a shop " + went.Count + ", drives " + sim.ResidentTrips + ", turned round off the map " + sim.TurnedBack
                + " times (most at once " + most + "), lost " + sim.ResidentsLost + ", crashes " + sim.Crashes);
            Assert.AreEqual(sim.Residents.Count, went.Count, "somebody never got to a shop");
            Assert.AreEqual(0, sim.ResidentsLost);
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(sim.TurnedBack, sim.Residents.Count);
            Assert.Greater(sim.ResidentTrips, 3 * sim.Residents.Count);
            // Each car that comes back is the one that went: the same number, on the road once.
            Assert.AreEqual(sim.Cars.Count, sim.Cars.Select(c => c.Id).Distinct().Count());

            // With left turns as well, they mostly turn across the road instead, and still nobody is cut off or lost.
            var both = new Simulation(world, 2) { ArrivalsPerMinute = 0, HomeStay = 60, AwayStay = 40 };
            both.Settle();
            var reached = new HashSet<int>();
            for (int i = 0; i < 30 * 600; i++)
            {
                both.Step();
                for (int r = 0; r < both.Residents.Count; r++) if (both.Residents[r].State == ResidentState.Away) reached.Add(r);
            }
            TestContext.WriteLine("ACC the same with left turns: reached a shop " + reached.Count + " of " + both.Residents.Count + ", drives " + both.ResidentTrips + ", turned across in " + both.LeftTurnsIn
                + " and out " + both.LeftTurnsOut + ", off the map and back " + both.TurnedBack + ", lost " + both.ResidentsLost + ", crashes " + both.Crashes);
            Assert.AreEqual(both.Residents.Count, reached.Count);
            Assert.AreEqual(0, both.ResidentsLost);
            Assert.AreEqual(0, both.Crashes);
            Assert.Greater(both.LeftTurnsIn + both.LeftTurnsOut, 20);
            Assert.Greater(both.ResidentTrips, sim.ResidentTrips);

            // The traffic passing through does not turn round: one edge of the map is not reached from itself that way.
            foreach (int edge in sim.Routes.Exits) Assert.IsFalse(sim.Routes.Connected(edge, edge));
            foreach (Lane lane in world.Lanes) if (lane.IsExit) Assert.GreaterOrEqual(sim.Routes.TurnBack[lane.Id], 0);
            foreach (Lane lane in world.Lanes) if (!lane.IsExit) Assert.AreEqual(-1, sim.Routes.TurnBack[lane.Id]);
        }
    }
}
