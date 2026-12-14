using System;
using NUnit.Framework;
using Traffic.Sim;

namespace Traffic.Tests
{
    /// <summary>
    /// A long vehicle swings wide on a left turn. It lies along the line from its tail to its
    /// nose, which with both ends on its path put all of the difference into its middle
    /// cutting the inside of the turn, where the traffic coming the other way stands waiting.
    /// The player asked for long vehicles to swing wide: on a left turn the whole vehicle is
    /// now moved part of the way back out, its nose outside its path. Not on a right turn,
    /// where the outside is the lane coming the other way on the street being turned into.
    /// </summary>
    public class SwingWideTests
    {
        private struct Seen
        {
            /// <summary>How far the vehicle's middle was from its path at the most, and how far its nose was then.</summary>
            public double Middle, Nose;
            /// <summary>Whether the nose was then on the right of its path: the outside of a turn to the left.</summary>
            public bool NoseRight;
            /// <summary>The furthest apart the back of the tractor and the front of its trailer ever were.</summary>
            public double Apart;
            public double OnTheStraight;
        }

        /// <summary>How far a point is from a lane's line, and on which side of it.</summary>
        private static double Off(Lane lane, double x, double y, ref bool right)
        {
            double best = double.MaxValue;
            for (double s = 0; s <= lane.Length; s += 0.02)
            {
                PathPose p = lane.Path.At(s);
                double d = Math.Sqrt((x - p.X) * (x - p.X) + (y - p.Y) * (y - p.Y));
                if (d >= best) continue;
                best = d;
                right = Math.Cos(p.H) * (y - p.Y) - Math.Sin(p.H) * (x - p.X) < 0;
            }
            return best;
        }

        /// <summary>One vehicle alone through a crossing of two streets with stop signs all round, turning one way.</summary>
        private static Seen Drive(VehicleKind kind, Turn turn)
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(new Vec(-200, 0), new Vec(200, 0), RoadType.ById("s2"), true));
            Assert.IsNull(map.TryAdd(new Vec(0, -200), new Vec(0, 200), RoadType.ById("s2"), true));
            World world = map.ToWorld();
            var sim = new Simulation(world, 3) { ArrivalsPerMinute = 0 };
            Lane from = null;
            foreach (Lane l in world.Lanes)
                if (l.Kind == LaneKind.Road && l.Connectors != null && l.ConnectorFor(turn) >= 0 && (from == null || l.Path.At(0).X < from.Path.At(0).X)) from = l;
            Assert.IsNotNull(from);
            Car car = sim.AddCar(from.Id, from.Length - 60, 8, DriverParams.Normal, turn, kind);
            var seen = new Seen();
            for (int step = 0; step < 30 * 60 && sim.Cars.Contains(car); step++)
            {
                sim.Step();
                Lane lane = world.Lanes[car.Lane];
                PathPose p = lane.Path.At(car.S);
                double middle = Math.Sqrt((car.X - p.X) * (car.X - p.X) + (car.Y - p.Y) * (car.Y - p.Y));
                if (car.Vehicle.Trailer > 0)
                {
                    double cab = (car.Len - car.Vehicle.Trailer) / 2, tow = car.Vehicle.Trailer / 2;
                    double bx = car.CabX - Math.Cos(car.CabH) * cab, by = car.CabY - Math.Sin(car.CabH) * cab;
                    double fx = car.TowX + Math.Cos(car.TowH) * tow, fy = car.TowY + Math.Sin(car.TowH) * tow;
                    seen.Apart = Math.Max(seen.Apart, Math.Sqrt((bx - fx) * (bx - fx) + (by - fy) * (by - fy)));
                }
                if (lane.Kind == LaneKind.Road && car.S < lane.Length - 30 && lane.Id == from.Id) seen.OnTheStraight = Math.Max(seen.OnTheStraight, middle);
                if (lane.Kind != LaneKind.Connector || middle <= seen.Middle) continue;
                seen.Middle = middle;
                double half = car.Len / 2;
                double nx = car.X + Math.Cos(car.H) * half, ny = car.Y + Math.Sin(car.H) * half;
                bool right = false, r = false;
                double nose = Off(lane, nx, ny, ref right);
                if (lane.Next >= 0)
                {
                    double beyond = Off(world.Lanes[lane.Next], nx, ny, ref r);
                    if (beyond < nose) { nose = beyond; right = r; }
                }
                seen.Nose = nose;
                seen.NoseRight = right;
            }
            return seen;
        }

        [TestCase(VehicleKind.SchoolBus)]
        [TestCase(VehicleKind.BoxTruck)]
        public void ALongVehicleSwingsWideOnALeftTurnAndNotOnARightTurn(VehicleKind kind)
        {
            Seen left = Drive(kind, Turn.Left);
            Seen right = Drive(kind, Turn.Right);
            TestContext.WriteLine("ACC swing wide, " + kind + ": on a left turn its middle is " + left.Middle.ToString("0.00") + " m inside its line and its nose " + left.Nose.ToString("0.00")
                + " m outside; on a right turn " + right.Middle.ToString("0.00") + " m and " + right.Nose.ToString("0.00") + " m");
            // On the road before the turn it is on its line.
            Assert.Less(left.OnTheStraight, 0.005);
            // On a left turn the nose is outside the line it is counted on, by two thirds of what the middle is inside
            // (the vehicle is moved 0.4 of the way back out, which leaves the middle 0.6 of the way in).
            Assert.Greater(left.Nose, 0.08, "the nose does not swing wide on a left turn");
            Assert.IsTrue(left.NoseRight, "the nose swings to the inside of a left turn");
            Assert.Greater(left.Nose, left.Middle * 0.5);
            Assert.Less(left.Nose, left.Middle * 0.7);
            // On a right turn the ends are on the line, and the middle cuts in toward the curb as it always did. (The
            // nose is a few centimeters off even so: round a tight turn the line from tail to nose is shorter than the
            // vehicle, which sticks out past each end of it.)
            Assert.Less(right.Nose, 0.1, "the nose swings out on a right turn, toward the lane coming the other way");
            Assert.Greater(right.Middle, 0.15);
        }

        [Test]
        public void ADeliveryTruckKeepsItsEndsOnItsLineOnARightTurn()
        {
            // A delivery truck is short enough to be set down on its middle, and was: round a tight right turn that put
            // its front corner half a meter out past its line, over toward the middle of the street it was turning
            // into, where whoever is coming out of that street is. On a right turn it now lies from tail to nose, like
            // a long vehicle, and on a left turn it is as it was. A car is as it was on both.
            Seen right = Drive(VehicleKind.Truck, Turn.Right);
            Seen left = Drive(VehicleKind.Truck, Turn.Left);
            Seen car = Drive(VehicleKind.Car, Turn.Right);
            TestContext.WriteLine("ACC truck on a right turn: its middle " + right.Middle.ToString("0.00") + " m inside its line and its nose " + right.Nose.ToString("0.00")
                + " m off it; on a left turn its middle " + left.Middle.ToString("0.00") + " m off its line; a car on a right turn " + car.Middle.ToString("0.00") + " m");
            Assert.Less(right.OnTheStraight, 0.005);
            Assert.Greater(right.Middle, 0.15, "the truck's middle does not cut in toward the curb");
            Assert.Less(right.Nose, 0.1, "the truck's nose is off its line on a right turn");
            Assert.Less(left.Middle, 0.005, "the truck is not on its middle on a left turn");
            Assert.Less(car.Middle, 0.005, "a car is not on its middle on a right turn");
        }

        /// <summary>
        /// A truck finishing a right turn off an avenue into a street, as something long sets out of that street on a
        /// left turn, in the lane beside the one the truck is coming into: the least there ever was between them.
        /// </summary>
        private static double PassTurningIn(VehicleKind longOne, double truckBack, double longBack, out int crashes)
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(new Vec(-200, 0), new Vec(200, 0), RoadType.ById("a4t"), true));
            Assert.IsNull(map.TryAdd(new Vec(0, -200), new Vec(0, 200), RoadType.ById("s2"), true));
            World world = map.ToWorld();
            var sim = new Simulation(world, 1) { ArrivalsPerMinute = 0 };
            int node = -1;
            foreach (Node n in world.Nodes) if (n.Controlled) node = n.Id;
            Lane south = null, west = null;
            foreach (Lane l in world.Lanes)
            {
                if (l.Kind != LaneKind.Road || l.Connectors == null || l.Node != node) continue;
                PathPose end = l.Path.At(l.Length);
                // Out of the street from the north, to turn left; and along the avenue from the east in its outside lane, to turn right into the street.
                if (Math.Sin(end.H) < -0.9 && l.ConnectorFor(Turn.Left) >= 0) south = l;
                if (Math.Cos(end.H) < -0.9 && l.ConnectorFor(Turn.Right) >= 0 && (west == null || end.Y > west.Path.At(west.Length).Y)) west = l;
            }
            Assert.IsNotNull(south);
            Assert.IsNotNull(west);
            // The street has the green, and keeps it: the truck turns right on red, after its stop.
            Junction light = sim.Junctions[node];
            int green = -1;
            for (int p = 0; p < light.PhaseCount && green < 0; p++)
            {
                light.SetPhase(p, -300 + p);
                if (light.State(south.Arm, Turn.Left) == SignalLight.Green) green = p;
            }
            Assert.GreaterOrEqual(green, 0);
            light.SetPhase(green, -100);
            light.Hold = true;
            VehicleSpec spec = VehicleSpec.Of(longOne);
            Car big = sim.AddCar(south.Id, south.Length - spec.Len / 2 - longBack, 3, DriverParams.Normal, Turn.Left, longOne);
            Car truck = sim.AddCar(west.Id, west.Length - 2.5 - truckBack, 3, DriverParams.Normal, Turn.Right, VehicleKind.Truck);
            double least = double.MaxValue;
            for (int step = 0; step < 30 * 40 && sim.Cars.Contains(big) && sim.Cars.Contains(truck); step++)
            {
                sim.Step();
                foreach (WaitingRoomTests.Box x in WaitingRoomTests.Boxes(big))
                    foreach (WaitingRoomTests.Box y in WaitingRoomTests.Boxes(truck)) least = Math.Min(least, WaitingRoomTests.Gap(x, y));
            }
            crashes = sim.Crashes;
            return least;
        }

        [Test]
        public void ATruckTurningRightIntoAStreetKeepsClearOfSomethingLongSettingOutOfIt()
        {
            // The player asked for it to be fixed: a truck finishing its right turn passed the trailer of a semi that was
            // setting out on a left turn from the lane beside, with half a meter between them.
            double least = double.MaxValue;
            string worst = "";
            foreach (VehicleKind kind in new[] { VehicleKind.Semi, VehicleKind.SchoolBus, VehicleKind.BoxTruck })
                for (double truckBack = 0; truckBack <= 12; truckBack += 2)
                    for (double longBack = 0; longBack <= 16; longBack += 2)
                    {
                        int crashes;
                        double gap = PassTurningIn(kind, truckBack, longBack, out crashes);
                        Assert.AreEqual(0, crashes);
                        if (gap >= least) continue;
                        least = gap;
                        worst = "a " + kind + " " + longBack + " m back and the truck " + truckBack + " m back";
                    }
            TestContext.WriteLine("ACC truck turning right into a street past something long setting out of it: the least between them " + least.ToString("0.00") + " m (" + worst + ")");
            Assert.Greater(least, 0.75, worst);
        }

        /// <summary>
        /// Two vehicles sent into left turns facing each other, where two avenues of one lane each way cross at a
        /// light: the least there ever was between them. Their ways do not cross, so neither waits for the other.
        /// </summary>
        private static double PassTurningLeft(VehicleKind one, VehicleKind other, double behind, out int crashes)
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(new Vec(-200, 0), new Vec(200, 0), RoadType.ById("a2"), true));
            Assert.IsNull(map.TryAdd(new Vec(0, -200), new Vec(0, 200), RoadType.ById("a2"), true));
            World world = map.ToWorld();
            var sim = new Simulation(world, 1) { ArrivalsPerMinute = 0 };
            int node = -1;
            foreach (Node n in world.Nodes) if (n.Controlled) node = n.Id;
            Lane east = null, west = null;
            foreach (Lane l in world.Lanes)
            {
                if (l.Kind != LaneKind.Road || l.Connectors == null || l.Node != node || l.ConnectorFor(Turn.Left) < 0) continue;
                double heading = Math.Cos(l.Path.At(l.Length).H);
                if (heading > 0.9) east = l;
                if (heading < -0.9) west = l;
            }
            Assert.IsNotNull(east);
            Assert.IsNotNull(west);
            // Their light has been green for as long as anybody remembers.
            Junction light = sim.Junctions[node];
            int green = -1;
            for (int p = 0; p < light.PhaseCount && green < 0; p++)
            {
                light.SetPhase(p, -300 + p);
                if (light.State(east.Arm, Turn.Left) == SignalLight.Green) green = p;
            }
            Assert.GreaterOrEqual(green, 0);
            light.SetPhase(green, -100);
            Car a = sim.AddCar(east.Id, east.Length - 25, 5, DriverParams.Normal, Turn.Left, one);
            Car b = sim.AddCar(west.Id, west.Length - 25 - behind, 5, DriverParams.Normal, Turn.Left, other);
            double least = double.MaxValue;
            for (int step = 0; step < 30 * 40 && sim.Cars.Contains(a) && sim.Cars.Contains(b); step++)
            {
                sim.Step();
                foreach (WaitingRoomTests.Box x in WaitingRoomTests.Boxes(a))
                    foreach (WaitingRoomTests.Box y in WaitingRoomTests.Boxes(b)) least = Math.Min(least, WaitingRoomTests.Gap(x, y));
            }
            crashes = sim.Crashes;
            return least;
        }

        [Test]
        public void TwoLongVehiclesTurningLeftPastEachOtherDoNotSwingWideIntoEachOther()
        {
            // The outside of each one's turn is the other's. With both swinging wide two buses passed with a third of a
            // meter between them, where they had had two thirds before long vehicles swung wide at all. The player
            // asked for it to be fixed: each holds its swing in while the other comes by.
            var kinds = new[] { VehicleKind.SchoolBus, VehicleKind.BoxTruck, VehicleKind.Semi };
            double least = double.MaxValue;
            string worst = "";
            foreach (VehicleKind one in kinds)
                foreach (VehicleKind other in kinds)
                    for (double behind = -6; behind <= 6; behind += 2)
                    {
                        int crashes;
                        double gap = PassTurningLeft(one, other, behind, out crashes);
                        Assert.AreEqual(0, crashes);
                        if (gap >= least) continue;
                        least = gap;
                        worst = one + " and " + other + ", one " + behind + " m behind the other";
                    }
            TestContext.WriteLine("ACC long vehicles turning left past each other: the least between them " + least.ToString("0.00") + " m (" + worst + ")");
            Assert.Greater(least, 0.6, worst);
            // A truck or a car on the facing turn is given room as well.
            foreach (VehicleKind small in new[] { VehicleKind.Truck, VehicleKind.Car })
                for (double behind = -6; behind <= 6; behind += 2)
                {
                    int crashes;
                    double gap = PassTurningLeft(VehicleKind.SchoolBus, small, behind, out crashes);
                    Assert.AreEqual(0, crashes);
                    Assert.Greater(gap, 0.6, "a bus and a " + small + ", one " + behind + " m behind the other");
                }
        }

        [Test]
        public void ASemiSwingsWideWithItsTractorAndTrailerStillJoined()
        {
            Seen left = Drive(VehicleKind.Semi, Turn.Left);
            Seen right = Drive(VehicleKind.Semi, Turn.Right);
            TestContext.WriteLine("ACC swing wide, semi: tractor and trailer at most " + left.Apart.ToString("0.00") + " m apart on a left turn and " + right.Apart.ToString("0.00") + " m on a right turn");
            // Both are moved by the same amount, so they are no further apart than the tight right turn already had
            // them (each lies along a line a little shorter than itself).
            Assert.Less(left.Apart, 0.15);
            Assert.Less(right.Apart, 0.25);
        }
    }
}
