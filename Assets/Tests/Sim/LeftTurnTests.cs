using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Traffic.Sim;

namespace Traffic.Tests
{
    /// <summary>
    /// Turning left across the road, into a driveway and out of one. The player asked for it: a car
    /// could only come to a door along the door's own side of the road and leave the way that side
    /// runs, and went round the block for anything else.
    /// </summary>
    public class LeftTurnTests
    {
        private const double Sq = EditableMap.ZoneSquare;

        /// <summary>A street with homes along both sides of one half and shops along both sides of the other, and a street across each end.</summary>
        private static World Street(string kind, out EditableMap map)
        {
            map = new EditableMap();
            RoadType street = RoadType.ById("s2");
            Assert.IsNull(map.TryAdd(new Vec(-22 * Sq, 0), new Vec(22 * Sq, 0), RoadType.ById(kind), true));
            Assert.IsNull(map.TryAdd(new Vec(-14 * Sq, -8 * Sq), new Vec(-14 * Sq, 8 * Sq), street, true));
            Assert.IsNull(map.TryAdd(new Vec(14 * Sq, -8 * Sq), new Vec(14 * Sq, 8 * Sq), street, true));
            foreach (int j in new[] { -2, 2 })
            {
                map.SetZone(-12, j, -2, j, ZoneKind.Residential);
                map.SetZone(2, j, 12, j, ZoneKind.Commercial);
            }
            // (On an avenue the lots stand a square further back, so the same squares are tried a row nearer too.)
            foreach (int j in new[] { -1, 1 })
            {
                map.SetZone(-12, j, -2, j, ZoneKind.Residential);
                map.SetZone(2, j, 12, j, ZoneKind.Commercial);
            }
            World world = map.ToWorld();
            world.Lots = map.Lots(world.ZonedSquares);
            world.Doors = Driveways.Find(world);
            return world;
        }

        private static double Apart(Vec a, double x, double y)
        {
            return Math.Sqrt((a.X - x) * (a.X - x) + (a.Y - y) * (a.Y - y));
        }

        [Test]
        public void EveryPlaceOnAnUndividedRoadHasAWayInFromOverTheRoad()
        {
            EditableMap map;
            World world = Street("s2", out map);
            int doors = 0, across = 0, ways = 0, waysOut = 0;
            foreach (Door door in world.Doors)
            {
                Lane own = world.Lanes[door.Lane];
                // Only the doors on the street itself are looked at.
                if (Math.Abs(door.At.Y) > 6) continue;
                doors++;
                if (door.Across < 0) continue;
                across++;
                Lane over = world.Lanes[door.Across];
                // The lane over the road runs the other way, beside this one.
                PathPose here = own.Path.At(door.S), there = over.Path.At(door.AcrossS);
                Assert.Less(Math.Cos(there.H - here.H), -0.9);
                Assert.AreEqual(0, over.Slot);
                Assert.IsNotNull(door.Facing);
                CollectionAssert.Contains(door.Facing, door.Lane);
                if (door.Berths == null) continue;
                foreach (Berth berth in door.Berths)
                {
                    Assert.IsNotNull(berth.Cross, "a door has a way across for every place or for none");
                    ways++;
                    // It leaves the middle of the lane over the road heading the way that lane runs...
                    PathPose from = over.Path.At(berth.CrossS);
                    Assert.Less(Apart(berth.Cross[0], from.X, from.Y), 0.05);
                    double hx = berth.Cross[1].X - berth.Cross[0].X, hy = berth.Cross[1].Y - berth.Cross[0].Y, h = Math.Sqrt(hx * hx + hy * hy);
                    Assert.Greater((hx * Math.Cos(from.H) + hy * Math.Sin(from.H)) / h, 0.95);
                    // ...turns to the left...
                    Vec last = berth.Cross[berth.Cross.Length - 1], before = berth.Cross[berth.Cross.Length - 2];
                    double ex = last.X - before.X, ey = last.Y - before.Y;
                    Assert.Greater(Math.Cos(from.H) * ey - Math.Sin(from.H) * ex, 0, "it turns left");
                    // ...and ends where the place's own way in has turned off the road, square into the lot.
                    PathPose joins = Driveways.PoseIn(berth, berth.Turned);
                    Assert.Less(Apart(last, joins.X, joins.Y), 0.05);
                    Assert.Greater((ex * Math.Cos(joins.H) + ey * Math.Sin(joins.H)) / Math.Sqrt(ex * ex + ey * ey), 0.98);
                    // No sharper than a car turns, and not a long way round.
                    double length = berth.CrossAt[berth.CrossAt.Length - 1];
                    Assert.Greater(length, 8);
                    Assert.Less(length, 22);
                    if (berth.Leave == null) continue;
                    // A place that is left forwards has a way out across the road too, ending in that lane and heading along it.
                    Assert.IsNotNull(berth.CrossOut);
                    waysOut++;
                    PathPose into = over.Path.At(berth.CrossOutS);
                    Vec end = berth.CrossOut[berth.CrossOut.Length - 1], prev = berth.CrossOut[berth.CrossOut.Length - 2];
                    Assert.Less(Apart(end, into.X, into.Y), 0.05);
                    double ox = end.X - prev.X, oy = end.Y - prev.Y;
                    Assert.Greater((ox * Math.Cos(into.H) + oy * Math.Sin(into.H)) / Math.Sqrt(ox * ox + oy * oy), 0.95);
                }
            }
            TestContext.WriteLine("ACC ways across: doors on the street " + doors + ", with a way across " + across + ", ways in " + ways + ", ways out forwards " + waysOut);
            Assert.Greater(doors, 20);
            Assert.Greater(across, doors * 0.85, "all but the ones hard by a junction");
            Assert.Greater(ways, 20);
        }

        [Test]
        public void NobodyTurnsAcrossAMedianOrOnAOneWayStreet()
        {
            EditableMap map;
            // An avenue with grass down the middle: its doors are come to on their own side only.
            World divided = Street("a4", out map);
            Assert.IsTrue(divided.Lanes.Any(l => l.Divided));
            foreach (Door door in divided.Doors) if (divided.Lanes[door.Lane].Divided) Assert.AreEqual(-1, door.Across);
            Assert.Greater(divided.Doors.Count(d => divided.Lanes[d.Lane].Divided), 8);
            // The same avenue with a lane for turning down the middle: they are.
            World paved = Street("a4t", out map);
            int onAvenue = paved.Doors.Count(d => Math.Abs(d.At.Y) < 12 && paved.Lanes[d.Lane].SpeedLimit > 14);
            int acrossIt = paved.Doors.Count(d => Math.Abs(d.At.Y) < 12 && paved.Lanes[d.Lane].SpeedLimit > 14 && d.Across >= 0);
            Assert.Greater(onAvenue, 8);
            Assert.Greater(acrossIt, onAvenue * 0.7);
            // And a one-way street has no other side to come from.
            World oneWay = Street("s1", out map);
            foreach (Door door in oneWay.Doors) if (Math.Abs(door.At.Y) < 6) Assert.AreEqual(-1, door.Across);
        }

        /// <summary>Where a resident's car is to look at: on the road, or on a lot. False while it is out of sight.</summary>
        private static bool Seen(Resident r, out double x, out double y)
        {
            x = y = 0;
            Car car = r.Car != null && !r.Car.Gone ? r.Car : r.OffAt >= 0 ? r.Standing : null;
            if (car == null) return false;
            x = car.X;
            y = car.Y;
            return true;
        }

        [Test]
        public void ResidentsTurnAcrossTheRoadAndTheirDrivesAreShorter()
        {
            double[] each = new double[2];
            for (int pass = 0; pass < 2; pass++)
            {
                EditableMap map;
                World world = Street("s2", out map);
                var sim = new Simulation(world, 3) { ArrivalsPerMinute = 1, HomeStay = 90, AwayStay = 60, UseRoutes = true, LeftTurns = pass == 0 };
                sim.Settle();
                var was = new Dictionary<int, Vec>();
                double jump = 0;
                int crossings = 0, seenByTheLaneCrossed = 0;
                for (int i = 0; i < 30 * 900; i++)
                {
                    sim.Step();
                    for (int k = 0; k < sim.Residents.Count; k++)
                    {
                        // A car is never in one place and then somewhere else: on the lot, turning across, and on the road it is one car.
                        double x, y;
                        if (!Seen(sim.Residents[k], out x, out y))
                        {
                            was.Remove(k);
                            continue;
                        }
                        Vec before;
                        if (was.TryGetValue(k, out before)) jump = Math.Max(jump, Apart(before, x, y));
                        was[k] = new Vec(x, y);
                    }
                    foreach (Car c in sim.Cars)
                    {
                        if (c.CrossLine == null) continue;
                        crossings++;
                        // Coming out across the road it is in the lane it is making for, standing, for those behind to see.
                        Assert.AreEqual(0, c.V);
                        Assert.AreEqual(LaneKind.Road, world.Lanes[c.Lane].Kind);
                        if (c.GhostLane >= 0) seenByTheLaneCrossed++;
                    }
                }
                each[pass] = sim.ResidentSeconds / Math.Max(sim.ResidentTrips, 1);
                TestContext.WriteLine("ACC left turns " + (pass == 0 ? "on" : "off") + ": drives " + sim.ResidentTrips + " taking " + each[pass].ToString("0") + " s each, turned in across "
                    + sim.LeftTurnsIn + ", out across " + sim.LeftTurnsOut + ", gave it up " + sim.LeftTurnsGivenUp + ", off the map and back " + sim.TurnedBack + ", lost " + sim.ResidentsLost
                    + ", crashes " + sim.Crashes + ", furthest a car moved in one step " + jump.ToString("0.00") + " m");
                Assert.AreEqual(0, sim.Crashes);
                Assert.AreEqual(0, sim.ResidentsLost);
                Assert.Less(jump, 1.6, "a car jumped from one place to another");
                if (pass == 0)
                {
                    Assert.Greater(sim.LeftTurnsIn, 30);
                    Assert.Greater(sim.LeftTurnsOut, 30);
                    Assert.Greater(crossings, 100);
                    Assert.Greater(seenByTheLaneCrossed, 50);
                }
                else
                {
                    // Switched off, nobody does.
                    Assert.AreEqual(0, sim.LeftTurnsIn + sim.LeftTurnsOut + sim.LeftTurnsGivenUp);
                    Assert.AreEqual(0, crossings);
                }
            }
            Assert.Less(each[0], each[1] * 0.85, "turning across the road saves the trip round");
        }

        [Test]
        public void ADriverWithNoGapToTurnAcrossWaitsInTheLaneAndThenGivesItUp()
        {
            // The same street with a stream of traffic along it from both ends: gaps are few.
            EditableMap map;
            World world = Street("s2", out map);
            var sim = new Simulation(world, 6) { ArrivalsPerMinute = 9, HomeStay = 90, AwayStay = 60, UseRoutes = true };
            sim.Settle();
            double longest = 0;
            int waiting = 0;
            var waited = new Dictionary<int, double>();
            for (int i = 0; i < 30 * 900; i++)
            {
                sim.Step();
                foreach (Car c in sim.Cars)
                {
                    double before;
                    waited.TryGetValue(c.Id, out before);
                    waited[c.Id] = c.AcrossWait;
                    if (c.AcrossWait <= before) continue;
                    // Still waiting: standing in a lane of the road, not in a junction, with its left signal on if it signals at all.
                    waiting++;
                    longest = Math.Max(longest, c.AcrossWait);
                    Assert.AreEqual(LaneKind.Road, world.Lanes[c.Lane].Kind);
                    Assert.Less(c.V, 0.6);
                    if (c.Signals) Assert.AreEqual(-1, c.Blinker);
                }
            }
            TestContext.WriteLine("ACC no gap: turned in across " + sim.LeftTurnsIn + ", out across " + sim.LeftTurnsOut + ", gave it up " + sim.LeftTurnsGivenUp + ", longest wait in the road "
                + longest.ToString("0") + " s, drives " + sim.ResidentTrips + ", lost " + sim.ResidentsLost + ", crashes " + sim.Crashes);
            Assert.Greater(waiting, 200, "somebody stood waiting for a gap");
            Assert.Greater(sim.LeftTurnsGivenUp, 0, "and somebody gave it up");
            // (A driver once stood four minutes on a road that runs off the map, where the way round is out and back in.)
            Assert.Less(longest, Simulation.LeftInPatience + 5, "nobody waits for ever where there is a way round");
            Assert.AreEqual(0, sim.Crashes);
            Assert.Greater(sim.ResidentTrips, 20);
        }

        /// <summary>An avenue with a lane for turning down its middle, homes and shops along it, and streets across it every so many squares.</summary>
        private static World Avenue(int block, out EditableMap map, bool wide = true)
        {
            map = new EditableMap();
            // Two lanes each way and the lane down the middle, or one each way and the middle.
            RoadType street = RoadType.ById("s2"), avenue = wide ? RoadType.ById("a4t") : RoadType.With(RoadType.ById("a2p"), 1, 1, RoadType.TurnLane);
            Assert.IsNull(map.TryAdd(new Vec(-20 * Sq, 0), new Vec(20 * Sq, 0), avenue, true));
            for (int i = -16; i <= 16; i += block) Assert.IsNull(map.TryAdd(new Vec(i * Sq, -8 * Sq), new Vec(i * Sq, 8 * Sq), street, true));
            foreach (int j in new[] { -2, -1, 1, 2 })
            {
                map.SetZone(-15, j, -1, j, ZoneKind.Residential);
                map.SetZone(1, j, 15, j, ZoneKind.Commercial);
            }
            World world = map.ToWorld();
            world.Lots = map.Lots(world.ZonedSquares);
            world.Doors = Driveways.Find(world);
            return world;
        }

        [Test]
        public void TheLaneDownTheMiddleHasAWayInToEveryPlace()
        {
            EditableMap map;
            // (One lane each way and the middle: beside five lanes a lot has no room for places in sight.)
            World world = Avenue(16, out map, false);
            int doors = 0, ways = 0, withBay = 0, facingBay = 0;
            foreach (Door door in world.Doors)
            {
                if (door.Across < 0 || !world.Lanes[door.Lane].Middle) continue;
                doors++;
                Lane over = world.Lanes[door.Across];
                Assert.IsTrue(door.Middle);
                Assert.IsTrue(over.Middle);
                // Between the two left-turn lanes, one at each end, the middle is nobody's.
                Assert.Less(door.MidLo, door.MidHi);
                if (door.Bay >= 0)
                {
                    withBay++;
                    Assert.Less(world.Lanes[door.Bay].Slot, 0);
                    Assert.Greater(door.BayAt, door.MidHi);
                }
                if (door.BayOpp >= 0)
                {
                    facingBay++;
                    Assert.Less(door.BayOppAt, door.MidLo);
                }
                if (door.Berths == null) continue;
                foreach (Berth berth in door.Berths)
                {
                    Assert.IsNotNull(berth.Mid, "every place has a way in from the middle of the road");
                    ways++;
                    // It sets off from the middle of the road, a lane to the left of the lane beside it, heading the way that lane runs...
                    PathPose from = over.Path.At(berth.MidS);
                    double mx = from.X - Math.Sin(from.H) * NetworkBuilder.LaneW, my = from.Y + Math.Cos(from.H) * NetworkBuilder.LaneW;
                    Assert.Less(Apart(berth.Mid[0], mx, my), 0.05);
                    double hx = berth.Mid[1].X - berth.Mid[0].X, hy = berth.Mid[1].Y - berth.Mid[0].Y, h = Math.Sqrt(hx * hx + hy * hy);
                    Assert.Greater((hx * Math.Cos(from.H) + hy * Math.Sin(from.H)) / h, 0.95);
                    // ...and ends where the way in from the lane itself ends, a lane's width less far round.
                    Vec last = berth.Mid[berth.Mid.Length - 1], other = berth.Cross[berth.Cross.Length - 1];
                    Assert.Less(Apart(last, other.X, other.Y), 0.05);
                    Assert.Less(berth.MidAt[berth.MidAt.Length - 1], berth.CrossAt[berth.CrossAt.Length - 1] - 2);
                }
            }
            TestContext.WriteLine("ACC the middle: doors " + doors + ", ways in from the middle " + ways + ", with a left-turn lane ahead " + withBay + ", with one facing " + facingBay);
            Assert.Greater(doors, 12);
            Assert.Greater(ways, 40);
            Assert.Greater(withBay, 6);
            Assert.Greater(facingBay, 6);
        }

        /// <summary>
        /// Runs an avenue with a lane down its middle and says how long cars stood in a lane of
        /// the road waiting to turn across it, and how long in the middle; and checks that a car
        /// in the middle is where it should be.
        /// </summary>
        private static void RunAvenue(int block, uint seed, bool middle, out double inLane, out double inMiddle, out int facing, out Simulation sim, bool wide = true, double rate = 3, bool outs = true)
        {
            EditableMap map;
            World world = Avenue(block, out map, wide);
            sim = new Simulation(world, seed) { ArrivalsPerMinute = rate, HomeStay = 90, AwayStay = 60, UseRoutes = true, MiddleWaits = middle, MiddleOuts = outs };
            sim.Settle();
            inLane = inMiddle = 0;
            facing = 0;
            var waited = new Dictionary<int, double>();
            var was = new Dictionary<int, Vec>();
            double jump = 0;
            for (int i = 0; i < 30 * 900; i++)
            {
                sim.Step();
                for (int k = 0; k < sim.Residents.Count; k++)
                {
                    double x, y;
                    if (!Seen(sim.Residents[k], out x, out y))
                    {
                        was.Remove(k);
                        continue;
                    }
                    Vec before;
                    if (was.TryGetValue(k, out before)) jump = Math.Max(jump, Apart(before, x, y));
                    was[k] = new Vec(x, y);
                }
                foreach (Car c in sim.Cars)
                {
                    if (c.Mid)
                    {
                        Assert.IsTrue(middle, "nobody is in the middle with it switched off");
                        Lane lane = world.Lanes[c.Lane];
                        Assert.IsTrue(lane.Middle);
                        Assert.AreEqual(0, lane.Slot);
                        // Once it has pulled over it is a lane's width to the left of the lane it left, and stays there.
                        if (c.S > c.MidFrom + c.MidSlide) Assert.AreEqual(-NetworkBuilder.LaneW, c.Lat, 0.01);
                        Assert.LessOrEqual(c.S, c.MidTo + 4.5, "it does not run on past where it turns off");
                        if (c.MidOpp >= 0 && c.V < 0.3) facing++;
                        if (c.MidOut)
                        {
                            // Come out of a driveway as far as the middle: it stands there, and nowhere else.
                            Assert.IsTrue(outs);
                            Assert.AreEqual(0, c.V, 1e-9);
                            Assert.AreEqual(c.MidTo, c.S, 1e-9);
                        }
                    }
                    double had;
                    waited.TryGetValue(c.Id, out had);
                    waited[c.Id] = c.AcrossWait;
                    if (c.AcrossWait <= had) continue;
                    if (c.Mid || world.Lanes[c.Lane].Slot < 0) inMiddle += Simulation.Dt;
                    else inLane += Simulation.Dt;
                }
            }
            TestContext.WriteLine("ACC avenue of " + (wide ? "five" : "three") + " lanes, blocks of " + block + " squares, the middle " + (middle ? "used" : "not used") + ": turned in across " + sim.LeftTurnsIn + " (" + sim.LeftTurnsFromMiddle
                + " from the middle), gave it up " + sim.LeftTurnsGivenUp + ", stood waiting in a lane " + inLane.ToString("0") + " s and in the middle " + inMiddle.ToString("0")
                + " s, drives " + sim.ResidentTrips + " taking " + (sim.ResidentSeconds / Math.Max(sim.ResidentTrips, 1)).ToString("0") + " s, left the map " + sim.Left + ", crashes " + sim.Crashes
                + ", furthest a car moved in one step " + jump.ToString("0.00") + " m");
            Assert.AreEqual(0, sim.Crashes);
            Assert.Less(jump, 1.6, "a car jumped from one place to another");
        }

        [Test]
        public void OnALongBlockCarsWaitInTheLaneDownTheMiddleNotInTheirOwn()
        {
            double lane, mid, laneOff, midOff;
            int facing;
            Simulation on, off;
            RunAvenue(16, 4, true, out lane, out mid, out facing, out on);
            RunAvenue(16, 4, false, out laneOff, out midOff, out facing, out off);
            Assert.Greater(on.LeftTurnsFromMiddle, on.LeftTurnsIn * 0.6, "most turns across the avenue are made from the middle");
            Assert.Greater(mid, 30, "and the waiting is done there");
            Assert.Less(lane, laneOff * 0.5, "not in a lane of the road, holding up whoever is behind");
        }

        [Test]
        public void WithOneLaneEachWayTheMiddleKeepsTheRoadOpenBehindACarThatIsTurning()
        {
            // One lane each way: a car standing in its lane to turn holds up everybody behind it. Its lots have places in
            // sight, so here the cars are also seen turning in from the middle (the check on cars jumping about covers that).
            double lane, mid, laneOff, midOff;
            int facing;
            Simulation on, off;
            RunAvenue(8, 4, true, out lane, out mid, out facing, out on, false, 1.5);
            RunAvenue(8, 4, false, out laneOff, out midOff, out facing, out off, false, 1.5);
            Assert.Greater(on.LeftTurnsFromMiddle, 8);
            Assert.Greater(on.LeftTurnsFromMiddle, on.LeftTurnsIn * 0.3);
            Assert.Less(lane, laneOff * 0.7);
        }

        [Test]
        public void NobodyComesOutAcrossTheRoadThroughTheQueueInTheLeftTurnLane()
        {
            // A car coming out of a driveway across the road looked at the lanes on its own side and at the lane it was
            // making for, and not at the left-turn lane between them: it drove through the queue for the light.
            EditableMap map;
            World world = Avenue(8, out map, false);
            var sim = new Simulation(world, 2) { ArrivalsPerMinute = 0, HomeStay = 20, AwayStay = 20, UseRoutes = true };
            sim.Settle();
            int queued = 0, through = 0, beside = 0;
            for (int i = 0; i < 30 * 240; i++)
            {
                // Every left-turn lane of the avenue is kept full, nose to tail, back to where it starts.
                if (i % 150 == 0)
                {
                    foreach (Lane lane in world.Lanes)
                    {
                        if (lane.Kind != LaneKind.Road || lane.Slot >= 0 || !lane.Middle) continue;
                        Car last = sim.Cars.Where(c => c.Lane == lane.Id).OrderBy(c => c.S).FirstOrDefault();
                        for (double at = (last != null ? last.S : lane.Length - 3) - 6.5; at > 2.5; at -= 6.5)
                        {
                            // (Not on top of somebody who is already crossing there.)
                            PathPose put = lane.Path.At(at);
                            if (sim.Cars.Any(c => c.CrossLine != null && Apart(new Vec(c.X, c.Y), put.X, put.Y) < 12)) continue;
                            sim.AddCar(lane.Id, at, 0, null, Turn.Left);
                            queued++;
                        }
                    }
                }
                sim.Step();
                foreach (Car c in sim.Cars)
                {
                    if (c.CrossLine == null || c.CrossFrom < 0) continue;
                    Door door = sim.Doors[c.CrossFrom];
                    if (door.Bay < 0) continue;
                    Projection on = world.Lanes[door.Bay].Path.Project(c.X, c.Y);
                    if (on.S <= 0 || on.S >= world.Lanes[door.Bay].Length) continue;
                    beside++;
                    // Where it crosses that lane, nobody is standing in it.
                    if (on.D < 1.5 && sim.Cars.Any(q => q.Lane == door.Bay && Math.Abs(q.S - on.S) < q.Len / 2 + 0.8)) through++;
                }
            }
            TestContext.WriteLine("ACC queue in the left-turn lane: cars put in it " + queued + ", came out across " + sim.LeftTurnsOut + ", steps a car was crossing beside that lane " + beside
                + ", through somebody standing in it " + through + ", crashes " + sim.Crashes);
            Assert.Greater(queued, 20);
            Assert.Greater(sim.LeftTurnsOut, 5, "somebody came out across the road");
            Assert.AreEqual(0, through, "a car drove through the queue");
            Assert.AreEqual(0, sim.Crashes);
        }

        [Test]
        public void ACarComesOutAcrossTheRoadInTwoGoesByWayOfTheMiddle()
        {
            // One lane each way and the lane down the middle, with traffic along it: coming out to the left needed a gap
            // both ways at once, and mostly was given up. To the middle it needs one on its own side only.
            double lane, mid;
            int facing;
            Simulation on, off;
            RunAvenue(8, 4, true, out lane, out mid, out facing, out on, false, 3);
            RunAvenue(8, 4, true, out lane, out mid, out facing, out off, false, 3, false);
            TestContext.WriteLine("ACC out by the middle: came out across " + on.LeftTurnsOut + " (" + on.LeftTurnsOutByMiddle + " by the middle), gave it up " + on.LeftOutsGivenUp
                + "; without, came out across " + off.LeftTurnsOut + ", gave it up " + off.LeftOutsGivenUp);
            Assert.AreEqual(0, off.LeftTurnsOutByMiddle);
            Assert.Greater(on.LeftTurnsOutByMiddle, 10);
            // (Two runs of ten minutes and a few dozen cars each: the run without has come out at 15 and at 23 for the
            // same road with other dice, so this is held loosely and the share that give up, below, is the measure.)
            Assert.Greater(on.LeftTurnsOut, off.LeftTurnsOut * 1.25, "many more get out across the road");
            // Of those who set out to, far fewer give it up. (More try, since more drives are made, so the count alone says little.)
            double gaveUp = on.LeftOutsGivenUp / (double)(on.LeftTurnsOut + on.LeftOutsGivenUp), gaveUpBefore = off.LeftOutsGivenUp / (double)(off.LeftTurnsOut + off.LeftOutsGivenUp);
            Assert.Less(gaveUp, gaveUpBefore * 0.75);
        }

        [Test]
        public void TheWayOutToTheMiddleEndsInTheMiddleHeadingAlongIt()
        {
            EditableMap map;
            World world = Avenue(16, out map, false);
            int ways = 0;
            foreach (Door door in world.Doors)
            {
                if (door.Across < 0 || !door.Middle || door.Berths == null) continue;
                Lane over = world.Lanes[door.Across];
                foreach (Berth berth in door.Berths)
                {
                    if (berth.CrossOut == null) continue;
                    Assert.IsNotNull(berth.MidOut, "a place left forwards across the road has a way out to the middle too");
                    ways++;
                    // It sets out from where the way out across the road does...
                    Assert.Less(Apart(berth.MidOut[0], berth.CrossOut[0].X, berth.CrossOut[0].Y), 0.05);
                    // ...and ends a lane to the left of the lane beside the middle, heading the way that lane runs.
                    PathPose into = over.Path.At(berth.MidOutS);
                    Vec end = berth.MidOut[berth.MidOut.Length - 1], prev = berth.MidOut[berth.MidOut.Length - 2];
                    Assert.Less(Apart(end, into.X - Math.Sin(into.H) * NetworkBuilder.LaneW, into.Y + Math.Cos(into.H) * NetworkBuilder.LaneW), 0.05);
                    double ox = end.X - prev.X, oy = end.Y - prev.Y;
                    Assert.Greater((ox * Math.Cos(into.H) + oy * Math.Sin(into.H)) / Math.Sqrt(ox * ox + oy * oy), 0.95);
                    Assert.Less(berth.MidOutAt[berth.MidOutAt.Length - 1], berth.CrossOutAt[berth.CrossOutAt.Length - 1] - 2);
                }
            }
            TestContext.WriteLine("ACC ways out to the middle: " + ways);
            Assert.Greater(ways, 10);
        }

        [Test]
        public void OnAShortBlockACarMayWaitInTheLeftTurnLaneOfTheTrafficComingTheOtherWay()
        {
            // Blocks of 400 ft: all but a few meters of the middle is one left-turn lane or the other.
            double lane, mid, laneOff, midOff;
            int facing, none;
            Simulation on, off;
            RunAvenue(8, 4, true, out lane, out mid, out facing, out on);
            RunAvenue(8, 4, false, out laneOff, out midOff, out none, out off);
            Assert.Greater(on.LeftTurnsFromMiddle, on.LeftTurnsIn * 0.4);
            Assert.Greater(facing, 30, "somebody stood in the left-turn lane that faces them");
            Assert.Less(lane, laneOff * 0.75);
        }
    }
}
