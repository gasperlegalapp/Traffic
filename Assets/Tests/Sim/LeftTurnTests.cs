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
    }
}
