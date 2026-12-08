using System;
using System.Collections.Generic;

namespace Traffic.Sim
{
    /// <summary>
    /// Where each lot meets the road, and the driveway from there on to the lot. The player asked
    /// for "driveways, and parked cars at the lots". A driveway runs along one side of the lot's
    /// building, in the yard the building leaves, straight out toward the road the lot faces:
    /// a car turns off the road into it, parks nose in, and backs out the way it came. A lot
    /// behind another reaches the road past the side of the one in front, as a flag lot does.
    /// Nothing here is drawn or driven: it is only the lines. Simulation.Settle puts cars on
    /// them, and the lab's ZoneView paves them.
    /// </summary>
    public static class Driveways
    {
        /// <summary>How far to the side of its lane's middle a car is as it leaves the road or comes on to it.</summary>
        public const double Aside = 2.4;
        /// <summary>The radius a car turns on between the road and the driveway, the room one parked car takes along it, and half a car's length.</summary>
        private const double Turn = 5, Pitch = 5.2, HalfCar = 2.25;
        /// <summary>A driveway keeps this far from each end of its lane, and a door with no driveway this far.</summary>
        private const double Clear = 6, ClearPlain = 12;

        private struct Candidate
        {
            public int Lot, Lane;
            public double S, Far;
        }

        private static long Key(int x, int y)
        {
            return ((long)x << 32) ^ (uint)y;
        }

        /// <summary>
        /// A door for every lot that a lane can serve: on the ground, 30 m long or more, not a
        /// highway. Each has a driveway where there is a way for one that passes through nobody
        /// else's building or parked cars; lots nearer the road are given theirs first.
        /// </summary>
        public static List<Door> Find(World world)
        {
            var doors = new List<Door>();
            if (world.Lots.Count == 0) return doors;
            List<Lane> lanes = world.Lanes;
            // Every few meters along every lane a lot could open on to, sorted into squares of ground so that each lot
            // only looks at the road near it.
            const double cell = 40, step = 4;
            var near = new Dictionary<long, List<KeyValuePair<int, double>>>();
            foreach (Lane lane in lanes)
            {
                if (lane.Kind != LaneKind.Road || lane.Peak != 0 || lane.Length < 30 || lane.SpeedLimit > 22) continue;
                if (lane.Connectors == null && !lane.IsExit) continue;
                for (double s = ClearPlain; s <= lane.Length - ClearPlain; s += step)
                {
                    PathPose p = lane.Path.At(s);
                    long key = Key((int)Math.Floor(p.X / cell), (int)Math.Floor(p.Y / cell));
                    List<KeyValuePair<int, double>> list;
                    if (!near.TryGetValue(key, out list)) near[key] = list = new List<KeyValuePair<int, double>>();
                    list.Add(new KeyValuePair<int, double>(lane.Id, s));
                }
            }
            var found = new List<Candidate>();
            for (int i = 0; i < world.Lots.Count; i++)
            {
                Lot lot = world.Lots[i];
                // From the middle of its front, the side that faces its road.
                double half = lot.Size * EditableMap.ZoneSquare / 2;
                var front = new Vec(lot.Middle.X + Math.Cos(lot.Facing) * half, lot.Middle.Y + Math.Sin(lot.Facing) * half);
                double reach = (EditableMap.ZoneReach + 1) * EditableMap.ZoneSquare, best = reach * reach;
                int cx = (int)Math.Floor(front.X / cell), cy = (int)Math.Floor(front.Y / cell), span = (int)Math.Ceiling(reach / cell);
                var pick = new Candidate { Lot = i, Lane = -1 };
                for (int x = cx - span; x <= cx + span; x++)
                {
                    for (int y = cy - span; y <= cy + span; y++)
                    {
                        List<KeyValuePair<int, double>> list;
                        if (!near.TryGetValue(Key(x, y), out list)) continue;
                        foreach (KeyValuePair<int, double> at in list)
                        {
                            PathPose p = lanes[at.Key].Path.At(at.Value);
                            double d = (p.X - front.X) * (p.X - front.X) + (p.Y - front.Y) * (p.Y - front.Y);
                            if (d >= best) continue;
                            best = d;
                            pick.Lane = at.Key;
                            pick.S = at.Value;
                            pick.Far = d;
                        }
                    }
                }
                if (pick.Lane >= 0) found.Add(pick);
            }
            // Nearest the road first: a lot at the front has its driveway before the lot behind it looks for a way past.
            found.Sort((a, b) => a.Far != b.Far ? a.Far.CompareTo(b.Far) : a.Lot.CompareTo(b.Lot));

            // Where the buildings stand, and where cars are parked on the driveways made so far.
            double block = 3 * EditableMap.ZoneSquare;
            var buildings = new Dictionary<long, List<int>>();
            for (int i = 0; i < world.Lots.Count; i++)
            {
                Lot lot = world.Lots[i];
                double reach = BuildingHalf(lot) + 1.2;
                for (int x = (int)Math.Floor((lot.Middle.X - reach) / block); x <= (int)Math.Floor((lot.Middle.X + reach) / block); x++)
                {
                    for (int y = (int)Math.Floor((lot.Middle.Y - reach) / block); y <= (int)Math.Floor((lot.Middle.Y + reach) / block); y++)
                    {
                        List<int> list;
                        if (!buildings.TryGetValue(Key(x, y), out list)) buildings[Key(x, y)] = list = new List<int>();
                        list.Add(i);
                    }
                }
            }
            var parked = new Dictionary<long, List<Vec>>();

            foreach (Candidate c in found)
            {
                Lot lot = world.Lots[c.Lot];
                Lane lane = lanes[c.Lane];
                PathPose p = lane.Path.At(c.S);
                var door = new Door { Lot = c.Lot, Kind = lot.Kind, Lane = c.Lane, S = c.S, At = new Vec(p.X, p.Y), Side = SideOf(p, lot.Middle) };
                // One side of the building or the other: which is tried first is the lot's own choice, so a street is not all alike.
                int first = (lot.Seed & 1) == 0 ? 1 : -1;
                // Beside its own building first. Failing that, down the line between its lot and the next: the gap between
                // two houses is wide enough for a lane down the middle with a car parked each side of it, and that is the
                // way out for a lot with two rows of lots between it and the road, whose own two sides are taken by them.
                bool laid = Lay(world, door, lot, lane, first, false, buildings, parked, block) || Lay(world, door, lot, lane, -first, false, buildings, parked, block)
                    || Lay(world, door, lot, lane, first, true, buildings, parked, block) || Lay(world, door, lot, lane, -first, true, buildings, parked, block);
                doors.Add(door);
            }
            return doors;
        }

        /// <summary>Half the width of the square of ground a lot's building stands on.</summary>
        private static double BuildingHalf(Lot lot)
        {
            return lot.Size * EditableMap.ZoneSquare / 2 * EditableMap.LotFill[(int)lot.Kind, Math.Max(1, Math.Min(lot.Size, 3))];
        }

        /// <summary>Which side of a lane a point lies on, as the lane's traffic sees it: 1 on the right, -1 on the left.</summary>
        private static int SideOf(PathPose p, Vec point)
        {
            double across = -Math.Sin(p.H) * (point.X - p.X) + Math.Cos(p.H) * (point.Y - p.Y);
            return across > 0 ? -1 : 1;
        }

        /// <summary>
        /// Lay a driveway for a lot along one side of its building (edge: 1 or -1), and move the
        /// door to where a car turns off for it. False, with the door as it was, if there is no
        /// room: the line does not meet the lane squarely enough or clear of its ends, there is
        /// nowhere on the lot to park, or the way is through another building or someone's parked cars.
        /// </summary>
        private static bool Lay(World world, Door door, Lot lot, Lane lane, int edge, bool onTheLine, Dictionary<long, List<int>> buildings, Dictionary<long, List<Vec>> parked, double block)
        {
            double half = lot.Size * EditableMap.ZoneSquare / 2, yard = half - BuildingHalf(lot);
            // Close beside the building, which leaves the line between the lots clear; where the yard is too narrow for that,
            // as near the edge of the lot as a car can go. Or on the line itself.
            double inset = onTheLine ? 0 : Math.Max(1.0, Math.Min(2.0, yard - 1.05));
            double ux = Math.Cos(lot.Facing), uy = Math.Sin(lot.Facing), wx = -uy, wy = ux;
            double ax = lot.Middle.X + wx * edge * (half - inset), ay = lot.Middle.Y + wy * edge * (half - inset);
            // Where that line, carried on toward the road, meets the lane.
            double s = door.S, meets = 0;
            bool met = false;
            for (int turn = 0; turn < 5 && !met; turn++)
            {
                PathPose p = lane.Path.At(s);
                double dx = Math.Cos(p.H), dy = Math.Sin(p.H), cross = ux * dy - uy * dx;
                if (Math.Abs(cross) < 0.5) return false;
                meets = -((ax - p.X) * dy - (ay - p.Y) * dx) / cross;
                double along = (ax + ux * meets - p.X) * dx + (ay + uy * meets - p.Y) * dy;
                s += along;
                if (s < 0 || s > lane.Length) return false;
                met = Math.Abs(along) < 0.05;
            }
            if (!met || meets < half || meets > half + (EditableMap.ZoneReach + 1) * EditableMap.ZoneSquare) return false;
            // A car leaves the lane a turn's length before the driveway, and comes back on to it there.
            double leaves = s - Turn;
            if (leaves < Clear || leaves > lane.Length - Clear) return false;
            PathPose from = lane.Path.At(leaves);
            int side = SideOf(lane.Path.At(s), lot.Middle);
            var curb = new Vec(from.X + Math.Sin(from.H) * side * Aside, from.Y - Math.Cos(from.H) * side * Aside);
            // The turn ends on the driveway's line, heading in. Cars park from there back, nose in, as far as the lot goes.
            double turned = meets - (Aside + Turn);
            double nearest = Math.Min(half, turned) - HalfCar - 0.4, deepest = -half + HalfCar + 0.4;
            if (nearest < deepest) return false;
            int places = (int)Math.Floor((nearest - deepest) / Pitch) + 1;
            double last = nearest - (places - 1) * Pitch;

            var line = new List<Vec>();
            var end = new Vec(ax + ux * turned, ay + uy * turned);
            double reach = Math.Sqrt((end.X - curb.X) * (end.X - curb.X) + (end.Y - curb.Y) * (end.Y - curb.Y)) * 0.39;
            var c1 = new Vec(curb.X + Math.Cos(from.H) * reach, curb.Y + Math.Sin(from.H) * reach);
            var c2 = new Vec(end.X + ux * reach, end.Y + uy * reach);
            const int parts = 12;
            for (int i = 0; i <= parts; i++)
            {
                double t = i / (double)parts, k = 1 - t;
                line.Add(new Vec(k * k * k * curb.X + 3 * k * k * t * c1.X + 3 * k * t * t * c2.X + t * t * t * end.X, k * k * k * curb.Y + 3 * k * k * t * c1.Y + 3 * k * t * t * c2.Y + t * t * t * end.Y));
            }
            // Straight in from there, in steps short enough to check what it passes.
            double stop = last - HalfCar - 0.4;
            for (double t = turned - 1.5; t > stop; t -= 1.5) line.Add(new Vec(ax + ux * t, ay + uy * t));
            line.Add(new Vec(ax + ux * stop, ay + uy * stop));

            // Not through anybody else's building, nor through cars parked on a driveway already made.
            foreach (Vec q in line)
            {
                List<int> list;
                if (buildings.TryGetValue(Key((int)Math.Floor(q.X / block), (int)Math.Floor(q.Y / block)), out list))
                {
                    foreach (int other in list)
                    {
                        if (other == door.Lot) continue;
                        Lot o = world.Lots[other];
                        double room = BuildingHalf(o) + 1.1;
                        if (Math.Abs(q.X - o.Middle.X) < room && Math.Abs(q.Y - o.Middle.Y) < room) return false;
                    }
                }
                int px = (int)Math.Floor(q.X / 6), py = (int)Math.Floor(q.Y / 6);
                for (int x = px - 1; x <= px + 1; x++)
                {
                    for (int y = py - 1; y <= py + 1; y++)
                    {
                        List<Vec> cars;
                        if (!parked.TryGetValue(Key(x, y), out cars)) continue;
                        foreach (Vec car in cars) if ((car.X - q.X) * (car.X - q.X) + (car.Y - q.Y) * (car.Y - q.Y) < 1.95 * 1.95) return false;
                    }
                }
            }

            door.S = leaves;
            door.At = new Vec(from.X, from.Y);
            door.Side = side;
            door.Drive = line.ToArray();
            door.DriveAt = new double[line.Count];
            for (int i = 1; i < line.Count; i++) door.DriveAt[i] = door.DriveAt[i - 1] + Math.Sqrt((line[i].X - line[i - 1].X) * (line[i].X - line[i - 1].X) + (line[i].Y - line[i - 1].Y) * (line[i].Y - line[i - 1].Y));
            double turning = door.DriveAt[parts];
            door.Spots = new double[places];
            // The first to come takes the place furthest in.
            for (int k = 0; k < places; k++) door.Spots[k] = turning + (turned - (last + k * Pitch));
            for (double t = nearest + HalfCar; t >= last - HalfCar; t -= 1.5)
            {
                var at = new Vec(ax + ux * t, ay + uy * t);
                long key = Key((int)Math.Floor(at.X / 6), (int)Math.Floor(at.Y / 6));
                List<Vec> cars;
                if (!parked.TryGetValue(key, out cars)) parked[key] = cars = new List<Vec>();
                cars.Add(at);
            }
            return true;
        }

        /// <summary>The place and heading a given distance along a door's driveway, from beside the road.</summary>
        public static PathPose PoseOn(Door door, double along)
        {
            Vec[] line = door.Drive;
            double[] at = door.DriveAt;
            int i = 1;
            while (i < line.Length - 1 && at[i] < along) i++;
            double span = at[i] - at[i - 1], f = span < 1e-9 ? 0 : Math.Max(0, Math.Min(1, (along - at[i - 1]) / span));
            return new PathPose { X = line[i - 1].X + (line[i].X - line[i - 1].X) * f, Y = line[i - 1].Y + (line[i].Y - line[i - 1].Y) * f, H = Math.Atan2(line[i].Y - line[i - 1].Y, line[i].X - line[i - 1].X) };
        }
    }
}
