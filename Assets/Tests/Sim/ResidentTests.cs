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
            // Or the whole town is homes in the middle of each block behind two rows of shops along every street: a home's
            // driveway cannot get past the shops in front of it, and only an alley reaches it.
            if (shopsInFront)
            {
                for (int i = -half + 1; i <= half - 1; i++)
                {
                    for (int j = -half + 1; j <= half - 1; j++)
                    {
                        int a = (i + half) % 8, b = (j + half) % 8;
                        if (a == 0 || b == 0) continue;
                        bool front = a <= 2 || a >= 6 || b <= 2 || b >= 6;
                        map.SetZone(i, j, i, j, front ? ZoneKind.Commercial : ZoneKind.Residential);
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

        [Test]
        public void LotsHaveDrivewaysThatKeepClearOfBuildingsAndOfEachOthersCars()
        {
            // A town with homes behind a row of shops along every street: the shops have driveways, the homes an alley.
            EditableMap map;
            World world = Town(3, out map, false, true);
            List<Door> doors = Driveways.Find(world);
            Assert.AreEqual(world.Lots.Count, doors.Count, "every lot in a town of streets has a door");
            var places = new List<KeyValuePair<int, PathPose>>();
            int with = 0, atTheFront = 0, atTheFrontWith = 0, byAlley = 0, garages = 0, behind = 0, behindWith = 0;
            foreach (Door door in doors)
            {
                Lot lot = world.Lots[door.Lot];
                Lane lane = world.Lanes[door.Lane];
                Assert.GreaterOrEqual(door.S, 6 - 1e-6);
                Assert.LessOrEqual(door.S, lane.Length - 6 + 1e-6);
                // A lot right beside its road: within a square of the lane.
                PathPose on = lane.Path.At(door.S);
                double half = lot.Size * Sq / 2;
                bool front = Math.Max(Math.Abs(on.X - lot.Middle.X), Math.Abs(on.Y - lot.Middle.Y)) < half + Sq;
                if (front) atTheFront++;
                if (!lot.Fronts) behind++;
                if (door.Drive == null)
                {
                    Assert.IsFalse(door.ByAlley);
                    continue;
                }
                with++;
                if (front) atTheFrontWith++;
                if (!lot.Fronts) behindWith++;
                // Only a lot with another across its front is given an alley.
                if (door.ByAlley) Assert.IsFalse(lot.Fronts, "an alley to a lot that is at the road");
                // It starts beside the lane where the car leaves it, heading the way the lane runs.
                Assert.AreEqual(Driveways.Aside, Math.Sqrt((door.Drive[0].X - on.X) * (door.Drive[0].X - on.X) + (door.Drive[0].Y - on.Y) * (door.Drive[0].Y - on.Y)), 0.01);
                Assert.Less(Math.Abs(Math.Atan2(Math.Sin(Driveways.PoseOn(door, 0.1).H - on.H), Math.Cos(Driveways.PoseOn(door, 0.1).H - on.H))), 0.35);
                Assert.Greater(door.Spots.Length, 0);
                if (door.ByAlley) byAlley++;
                if (door.Garage) garages++;
                foreach (double along in door.Spots)
                {
                    PathPose p = Driveways.PoseOn(door, along);
                    Assert.Less(Math.Max(Math.Abs(p.X - lot.Middle.X), Math.Abs(p.Y - lot.Middle.Y)), half + 0.01, "cars park on their own lot");
                    // A garage's one place is where cars go out of sight, not somewhere one stands.
                    if (!door.Garage) places.Add(new KeyValuePair<int, PathPose>(door.Lot, p));
                }
                // Not through anybody else's building: a driveway keeps a car's width clear, and an alley, which is a tight
                // fit between two shops, at least never has the middle of a car inside a wall.
                double clear = door.ByAlley ? 0 : 0.9;
                foreach (Vec[] line in new[] { door.Drive, door.Back, door.Leave })
                {
                    if (line == null) continue;
                    foreach (Vec q in line)
                    {
                        foreach (Lot other in world.Lots)
                        {
                            if (other == lot) continue;
                            double building = other.Size * Sq / 2 * EditableMap.LotFill[(int)other.Kind, other.Size];
                            Assert.IsFalse(Math.Abs(q.X - other.Middle.X) < building + clear && Math.Abs(q.Y - other.Middle.Y) < building + clear, "a driveway through a building");
                        }
                    }
                }
                // The way out of an alley ends beside the lane too, further along it, and heading its way.
                if (door.Leave != null)
                {
                    Assert.IsTrue(door.ByAlley);
                    Assert.Greater(door.OutS, door.S);
                    PathPose joins = lane.Path.At(door.OutS);
                    Vec last = door.Leave[door.Leave.Length - 1];
                    Assert.AreEqual(Driveways.Aside, Math.Sqrt((last.X - joins.X) * (last.X - joins.X) + (last.Y - joins.Y) * (last.Y - joins.Y)), 0.01);
                    PathPose end = Driveways.PoseOn(door.Leave, door.LeaveAt, door.LeaveAt[door.LeaveAt.Length - 1] - 0.1);
                    Assert.Less(Math.Abs(Math.Atan2(Math.Sin(end.H - joins.H), Math.Cos(end.H - joins.H))), 0.35);
                    // It is backed on to from the car's place, and the two lines meet end to end.
                    Assert.AreEqual(door.Back[0].X, door.Leave[0].X, 1e-6);
                    Assert.AreEqual(door.Back[0].Y, door.Leave[0].Y, 1e-6);
                    for (int k = 0; k < door.Spots.Length; k++)
                    {
                        PathPose a = Driveways.PoseOn(door, door.Spots[k]), b = Driveways.PoseOn(door.Back, door.BackAt, door.BackSpots[k]);
                        Assert.AreEqual(a.X, b.X, 0.01);
                        Assert.AreEqual(a.Y, b.Y, 0.01);
                    }
                }
                else Assert.AreEqual(door.S, door.OutS, 1e-9);
            }
            // And no driveway runs through a car parked on another lot's.
            foreach (Door door in doors)
            {
                if (door.Drive == null) continue;
                var lines = new List<KeyValuePair<Vec[], double[]>> { new KeyValuePair<Vec[], double[]>(door.Drive, door.DriveAt) };
                if (door.Leave != null)
                {
                    lines.Add(new KeyValuePair<Vec[], double[]>(door.Back, door.BackAt));
                    lines.Add(new KeyValuePair<Vec[], double[]>(door.Leave, door.LeaveAt));
                }
                foreach (KeyValuePair<Vec[], double[]> line in lines)
                {
                    for (double along = 0; along <= line.Value[line.Value.Length - 1]; along += 1)
                    {
                        PathPose p = Driveways.PoseOn(line.Key, line.Value, along);
                        foreach (KeyValuePair<int, PathPose> place in places)
                        {
                            if (place.Key == door.Lot) continue;
                            Assert.Greater((p.X - place.Value.X) * (p.X - place.Value.X) + (p.Y - place.Value.Y) * (p.Y - place.Value.Y), 1.9 * 1.9, "a driveway through somebody's parked car");
                        }
                    }
                }
            }
            TestContext.WriteLine("ACC driveways: " + with + " of " + doors.Count + "; at the front " + atTheFrontWith + " of " + atTheFront + "; by alley " + byAlley + ", with nowhere to stand " + garages + "; stretches of alley " + world.Alleys.Count);
            TestContext.WriteLine("ACC behind another lot: " + behindWith + " of " + behind + " have a way in");
            Assert.Greater(atTheFrontWith, atTheFront * 0.8, "nearly every lot beside its road has a driveway of its own");
            // With alleys, the lots behind others have a way in too.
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
                PathPose place = Driveways.PoseOn(sim.Doors[r.Home], sim.Doors[r.Home].Spots[r.HomeSpot]);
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
                    if (at == null || at.Leave == null) continue;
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
    }
}
