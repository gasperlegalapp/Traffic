using System;
using System.Collections.Generic;

namespace Traffic.Sim
{
    /// <summary>A strip of pavement off the road that belongs to no one lot: a stretch of alley, or the mouth where one meets the road.</summary>
    public sealed class Alley
    {
        public Vec[] Line;
        /// <summary>For a mouth: the lane it opens on to and the side of that lane it is on (see Door.Side). -1 for a stretch away from any road.</summary>
        public int Lane = -1, Side = 1;
    }

    /// <summary>
    /// Where each lot meets the road, and the driveway from there on to the lot. The player asked
    /// for "driveways, and parked cars at the lots", and then to "add back alleys for the deep lots".
    /// A driveway runs along one side of the lot's building, in the yard the building leaves,
    /// straight out toward the road the lot faces: a car turns off the road into it, parks nose
    /// in, and backs out the way it came. A lot behind another reaches the road past the side of
    /// the one in front, as a flag lot does. A lot with no such way (one in the middle of a deep
    /// block, or behind two rows of shops) is reached by an alley: a lane along the lines between
    /// lots, from a road to a corner of the lot, which the lots along it share. A car comes in
    /// along the alley, turns on to its lot and parks beside the building; to leave it backs out
    /// into the alley facing the way it came and drives out forwards.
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
        /// <summary>Two cars' middles this close are in each other's way: a car's width, and a little.</summary>
        private const double Width = 1.95;
        private const double Sq = EditableMap.ZoneSquare;
        /// <summary>An alley is at most this many squares long, from its lot to where it runs out to the road.</summary>
        private const int Longest = 10;

        private struct Candidate
        {
            public int Lot, Lane;
            public double S, Far;
        }

        private static long Key(int x, int y)
        {
            return ((long)x << 32) ^ (uint)y;
        }

        /// <summary>Places on the ground, kept so that it is quick to ask whether any is close to a point.</summary>
        private sealed class Points
        {
            private readonly Dictionary<long, List<Vec>> cells = new Dictionary<long, List<Vec>>();
            public int Count;

            public void Add(Vec p)
            {
                long key = Key((int)Math.Floor(p.X / 6), (int)Math.Floor(p.Y / 6));
                List<Vec> list;
                if (!cells.TryGetValue(key, out list)) cells[key] = list = new List<Vec>();
                list.Add(p);
                Count++;
            }

            public bool Near(Vec q, double within)
            {
                if (Count == 0) return false;
                int px = (int)Math.Floor(q.X / 6), py = (int)Math.Floor(q.Y / 6);
                for (int x = px - 1; x <= px + 1; x++)
                {
                    for (int y = py - 1; y <= py + 1; y++)
                    {
                        List<Vec> list;
                        if (!cells.TryGetValue(Key(x, y), out list)) continue;
                        foreach (Vec p in list) if ((p.X - q.X) * (p.X - q.X) + (p.Y - q.Y) * (p.Y - q.Y) < within * within) return true;
                    }
                }
                return false;
            }
        }

        /// <summary>What does not change while driveways are being laid: the lanes near each place, where the buildings stand, which lot each square is part of and which squares a road lies on.</summary>
        private sealed class Ground
        {
            public World World;
            public const double Cell = 40;
            public readonly Dictionary<long, List<KeyValuePair<int, double>>> Near = new Dictionary<long, List<KeyValuePair<int, double>>>();
            public readonly List<Candidate> Found = new List<Candidate>();
            public readonly Dictionary<long, List<int>> Buildings = new Dictionary<long, List<int>>();
            public readonly Dictionary<long, int> LotOf = new Dictionary<long, int>();
            public readonly HashSet<long> Paved = new HashSet<long>();
            public readonly double Block = 3 * Sq;

            public Ground(World world)
            {
                World = world;
                List<Lane> lanes = world.Lanes;
                // Every few meters along every lane a lot could open on to, sorted into squares of ground so that each lot
                // only looks at the road near it. And the squares of the grid any lane at all lies on.
                foreach (Lane lane in lanes)
                {
                    for (double s = 0; s <= lane.Length; s += 3)
                    {
                        PathPose p = lane.Path.At(s);
                        Paved.Add(Key((int)Math.Round(p.X / Sq), (int)Math.Round(p.Y / Sq)));
                    }
                    if (lane.Kind != LaneKind.Road || lane.Peak != 0 || lane.Length < 30 || lane.SpeedLimit > 22) continue;
                    if (lane.Connectors == null && !lane.IsExit) continue;
                    for (double s = ClearPlain; s <= lane.Length - ClearPlain; s += 4)
                    {
                        PathPose p = lane.Path.At(s);
                        long key = Key((int)Math.Floor(p.X / Cell), (int)Math.Floor(p.Y / Cell));
                        List<KeyValuePair<int, double>> list;
                        if (!Near.TryGetValue(key, out list)) Near[key] = list = new List<KeyValuePair<int, double>>();
                        list.Add(new KeyValuePair<int, double>(lane.Id, s));
                    }
                }
                for (int i = 0; i < world.Lots.Count; i++)
                {
                    Lot lot = world.Lots[i];
                    // All of its squares, the yard behind the building included: no alley runs through a lot.
                    int i0, j0, i1, j1;
                    lot.Squares(out i0, out j0, out i1, out j1);
                    for (int x = i0; x <= i1; x++) for (int y = j0; y <= j1; y++) LotOf[Key(x, y)] = i;
                    // From the middle of its front, the side that faces its road.
                    double half = lot.Size * Sq / 2;
                    var front = new Vec(lot.Middle.X + Math.Cos(lot.Facing) * half, lot.Middle.Y + Math.Sin(lot.Facing) * half);
                    var pick = new Candidate { Lot = i, Lane = -1 };
                    double far;
                    if (Nearest(front, (EditableMap.ZoneReach + 1) * Sq, out pick.Lane, out pick.S, out far))
                    {
                        pick.Far = far * far;
                        Found.Add(pick);
                    }
                    double reach = BuildingHalf(lot) + 1.2;
                    for (int x = (int)Math.Floor((lot.Middle.X - reach) / Block); x <= (int)Math.Floor((lot.Middle.X + reach) / Block); x++)
                    {
                        for (int y = (int)Math.Floor((lot.Middle.Y - reach) / Block); y <= (int)Math.Floor((lot.Middle.Y + reach) / Block); y++)
                        {
                            List<int> list;
                            if (!Buildings.TryGetValue(Key(x, y), out list)) Buildings[Key(x, y)] = list = new List<int>();
                            list.Add(i);
                        }
                    }
                }
                // Nearest the road first: a lot at the front has its driveway before the lot behind it looks for a way past.
                Found.Sort((a, b) => a.Far != b.Far ? a.Far.CompareTo(b.Far) : a.Lot.CompareTo(b.Lot));
            }

            /// <summary>The place on a lane a lot could open on to that is nearest a point, within reach.</summary>
            public bool Nearest(Vec at, double reach, out int lane, out double s, out double far)
            {
                lane = -1;
                s = 0;
                double best = reach * reach;
                int cx = (int)Math.Floor(at.X / Cell), cy = (int)Math.Floor(at.Y / Cell), span = (int)Math.Ceiling(reach / Cell);
                for (int x = cx - span; x <= cx + span; x++)
                {
                    for (int y = cy - span; y <= cy + span; y++)
                    {
                        List<KeyValuePair<int, double>> list;
                        if (!Near.TryGetValue(Key(x, y), out list)) continue;
                        foreach (KeyValuePair<int, double> one in list)
                        {
                            PathPose p = World.Lanes[one.Key].Path.At(one.Value);
                            double d = (p.X - at.X) * (p.X - at.X) + (p.Y - at.Y) * (p.Y - at.Y);
                            if (d >= best) continue;
                            best = d;
                            lane = one.Key;
                            s = one.Value;
                        }
                    }
                }
                far = Math.Sqrt(best);
                return lane >= 0;
            }

            /// <summary>Every lane a lot could open on to that comes within reach of a point, each with the place along it that is nearest.</summary>
            public List<KeyValuePair<int, double>> LanesNear(Vec at, double reach)
            {
                var best = new Dictionary<int, double>();
                var where = new Dictionary<int, double>();
                int cx = (int)Math.Floor(at.X / Cell), cy = (int)Math.Floor(at.Y / Cell), span = (int)Math.Ceiling(reach / Cell);
                for (int x = cx - span; x <= cx + span; x++)
                {
                    for (int y = cy - span; y <= cy + span; y++)
                    {
                        List<KeyValuePair<int, double>> list;
                        if (!Near.TryGetValue(Key(x, y), out list)) continue;
                        foreach (KeyValuePair<int, double> one in list)
                        {
                            PathPose p = World.Lanes[one.Key].Path.At(one.Value);
                            double d = (p.X - at.X) * (p.X - at.X) + (p.Y - at.Y) * (p.Y - at.Y), had;
                            if (d > reach * reach || (best.TryGetValue(one.Key, out had) && had <= d)) continue;
                            best[one.Key] = d;
                            where[one.Key] = one.Value;
                        }
                    }
                }
                var found = new List<KeyValuePair<int, double>>(where);
                found.Sort((a, b) => a.Key.CompareTo(b.Key));
                return found;
            }

            /// <summary>Whether a car at a point would be in a building: any but the one on a given lot.</summary>
            public bool InBuilding(Vec q, int but, double clear = 1.1)
            {
                List<int> list;
                if (!Buildings.TryGetValue(Key((int)Math.Floor(q.X / Block), (int)Math.Floor(q.Y / Block)), out list)) return false;
                foreach (int other in list)
                {
                    if (other == but) continue;
                    Lot o = World.Lots[other];
                    double room = BuildingHalf(o) + clear;
                    if (Math.Abs(q.X - o.Middle.X) < room && Math.Abs(q.Y - o.Middle.Y) < room) return true;
                }
                return false;
            }
        }

        /// <summary>Where an alley runs out to a road: the lane, where a car leaves it to come in and joins it going out, and the curves between.</summary>
        public sealed class Mouth
        {
            public int Lane, Side;
            public double In, Out;
            public Vec At;
            /// <summary>From beside the lane in to the alley's line, and from the alley's line out to beside the lane.</summary>
            public List<Vec> Entering, Leaving;
            /// <summary>How far in from the corner the alley was reckoned from the curves end: less than nothing if they end further in than that corner.</summary>
            public double Turned;
        }

        /// <summary>
        /// A door for every lot that a lane can serve: on the ground, 30 m long or more, not a
        /// highway. Each has a driveway where there is a way for one that passes through nobody
        /// else's building or parked cars; lots nearer the road are given theirs first, and
        /// those left without are given an alley where one can be found. The alleys, for
        /// paving, are put in World.Alleys.
        /// </summary>
        public static List<Door> Find(World world)
        {
            world.Alleys = new List<Alley>();
            if (world.Lots.Count == 0) return new List<Door>();
            var ground = new Ground(world);
            // Once without alleys, to see which lots are left with no way out and where their alleys would best run.
            // Then again with those lines kept clear, so that nobody parks across them.
            var first = new Plan(ground, null);
            first.LayAll();
            Points lines = first.AlleyLines();
            if (lines.Count == 0) return first.Doors;
            var second = new Plan(ground, lines);
            second.LayAll();
            second.LayAlleys(first.Planned);
            world.Alleys = second.Alleys;
            return second.Doors;
        }

        /// <summary>Half the width of the square of ground a lot's building stands on.</summary>
        private static double BuildingHalf(Lot lot)
        {
            return lot.Size * Sq / 2 * EditableMap.LotFill[(int)lot.Kind, Math.Max(1, Math.Min(lot.Size, 3))];
        }

        /// <summary>Which side of a lane a point lies on, as the lane's traffic sees it: 1 on the right, -1 on the left.</summary>
        private static int SideOf(PathPose p, Vec point)
        {
            double across = -Math.Sin(p.H) * (point.X - p.X) + Math.Cos(p.H) * (point.Y - p.Y);
            return across > 0 ? -1 : 1;
        }

        /// <summary>A curve from one place and heading to another, as a car turns: both ends included.</summary>
        private static List<Vec> Curve(Vec from, double fx, double fy, Vec to, double tx, double ty, int parts = 12)
        {
            double reach = Math.Sqrt((to.X - from.X) * (to.X - from.X) + (to.Y - from.Y) * (to.Y - from.Y)) * 0.39;
            var c1 = new Vec(from.X + fx * reach, from.Y + fy * reach);
            var c2 = new Vec(to.X - tx * reach, to.Y - ty * reach);
            var line = new List<Vec>();
            for (int i = 0; i <= parts; i++)
            {
                double t = i / (double)parts, k = 1 - t;
                line.Add(new Vec(k * k * k * from.X + 3 * k * k * t * c1.X + 3 * k * t * t * c2.X + t * t * t * to.X, k * k * k * from.Y + 3 * k * k * t * c1.Y + 3 * k * t * t * c2.Y + t * t * t * to.Y));
            }
            return line;
        }

        private static double[] Measure(IList<Vec> line)
        {
            var at = new double[line.Count];
            for (int i = 1; i < line.Count; i++) at[i] = at[i - 1] + Math.Sqrt((line[i].X - line[i - 1].X) * (line[i].X - line[i - 1].X) + (line[i].Y - line[i - 1].Y) * (line[i].Y - line[i - 1].Y));
            return at;
        }

        /// <summary>Add a straight stretch to a line in steps short enough to check what it passes. The line's last point is where it starts.</summary>
        private static void Straight(List<Vec> line, Vec to)
        {
            Vec from = line[line.Count - 1];
            double length = Math.Sqrt((to.X - from.X) * (to.X - from.X) + (to.Y - from.Y) * (to.Y - from.Y));
            int steps = Math.Max(1, (int)Math.Ceiling(length / 1.5));
            for (int i = 1; i <= steps; i++) line.Add(new Vec(from.X + (to.X - from.X) * i / steps, from.Y + (to.Y - from.Y) * i / steps));
        }

        /// <summary>One go at laying every lot its door and driveway.</summary>
        private sealed class Plan
        {
            private readonly Ground ground;
            private readonly World world;
            /// <summary>Lines to be kept clear for alleys, or null on the first go.</summary>
            private readonly Points lines;
            /// <summary>Where cars park on the driveways laid so far, and on the lots reached by alley.</summary>
            private readonly Points parked = new Points(), parkedDeep = new Points();
            /// <summary>The alleys laid so far.</summary>
            private readonly Points laidAlleys = new Points();
            public readonly List<Door> Doors = new List<Door>();
            public readonly List<Alley> Alleys = new List<Alley>();
            private readonly List<int> without = new List<int>();
            private readonly Dictionary<long, bool> open = new Dictionary<long, bool>();
            private readonly Dictionary<long, Mouth> mouths = new Dictionary<long, Mouth>();
            private readonly HashSet<long> pavedEdges = new HashSet<long>();
            private readonly HashSet<long> pavedMouths = new HashSet<long>();
            /// <summary>The stretches of alley and the ways out to the road that some lot before has taken.</summary>
            private readonly HashSet<long> usedEdges = new HashSet<long>(), usedMouths = new HashSet<long>();
            /// <summary>The way AlleyLines found for each lot it found one for.</summary>
            public readonly Dictionary<int, Way> Planned = new Dictionary<int, Way>();

            public Plan(Ground ground, Points lines)
            {
                this.ground = ground;
                world = ground.World;
                this.lines = lines;
            }

            public void LayAll()
            {
                foreach (Candidate c in ground.Found)
                {
                    Lot lot = world.Lots[c.Lot];
                    Lane lane = world.Lanes[c.Lane];
                    PathPose p = lane.Path.At(c.S);
                    var door = new Door { Lot = c.Lot, Kind = lot.Kind, Lane = c.Lane, S = c.S, OutS = c.S, At = new Vec(p.X, p.Y), Side = SideOf(p, lot.Middle) };
                    // One side of the building or the other: which is tried first is the lot's own choice, so a street is not all alike.
                    int first = (lot.Seed & 1) == 0 ? 1 : -1;
                    // Beside its own building, on one side or the other. A lot with two rows of lots between it and the road finds
                    // both taken by them, and is reached by an alley instead. (It used to be given a driveway down the line
                    // between two lots, where its cars then stood in the way of any alley to the lots behind it.)
                    bool laid = Lay(door, lot, lane, first, false) || Lay(door, lot, lane, -first, false);
                    // Only a lot with another across its front looks for an alley. One at the road that has no room for a
                    // driveway (a corner lot, whose driveway would come out too near the intersection) keeps a plain door at
                    // the curb: now that a lot runs back from the road as one piece, an alley to it would cut through the
                    // yards of the whole block.
                    if (!laid && !lot.Fronts) without.Add(Doors.Count);
                    Doors.Add(door);
                }
            }

            /// <summary>
            /// Lay a driveway for a lot along one side of its building (edge: 1 or -1), and move the
            /// door to where a car turns off for it. False, with the door as it was, if there is no
            /// room: the line does not meet the lane squarely enough or clear of its ends, there is
            /// nowhere on the lot to park, or the way is through another building or someone's parked cars.
            /// </summary>
            private bool Lay(Door door, Lot lot, Lane lane, int edge, bool onTheLine)
            {
                double half = lot.Size * Sq / 2, yard = half - BuildingHalf(lot);
                // Close beside the building, which leaves the line between the lots clear; where the yard is too narrow for that,
                // as near the edge of the lot as a car can go. Or on the line itself.
                double inset = onTheLine ? 0 : Math.Max(1.0, Math.Min(2.0, yard - 1.05));
                double ux = Math.Cos(lot.Facing), uy = Math.Sin(lot.Facing), wx = -uy, wy = ux;
                double ax = lot.Middle.X + wx * edge * (half - inset), ay = lot.Middle.Y + wy * edge * (half - inset);
                // Where that line, carried on toward the road, meets the lane.
                double s, meets;
                if (!Meet(lane, door.S, ax, ay, ux, uy, out s, out meets)) return false;
                if (meets < half || meets > half + (EditableMap.ZoneReach + 1) * Sq) return false;
                // A car leaves the lane a turn's length before the driveway, and comes back on to it there.
                double leaves = s - Turn;
                if (leaves < Clear || leaves > lane.Length - Clear) return false;
                PathPose from = lane.Path.At(leaves);
                int side = SideOf(lane.Path.At(s), lot.Middle);
                var curb = new Vec(from.X + Math.Sin(from.H) * side * Aside, from.Y - Math.Cos(from.H) * side * Aside);
                // The turn ends on the driveway's line, heading in. Cars park from there back, nose in, as far as the lot goes.
                double turned = meets - (Aside + Turn);
                double nearest = Math.Min(half, turned) - HalfCar - 0.4, deepest = -half + HalfCar + 0.4;
                // Not across a line kept for an alley: a driveway that runs in to one stops short of it.
                if (lines != null)
                {
                    // (Looked for a meter at a time, and then to the quarter meter.)
                    for (double t = Math.Min(turned, half); t >= -half; t -= 1)
                    {
                        if (!lines.Near(new Vec(ax + ux * t, ay + uy * t), Width)) continue;
                        while (t < Math.Min(turned, half) && lines.Near(new Vec(ax + ux * (t + 0.25), ay + uy * (t + 0.25)), Width)) t += 0.25;
                        deepest = Math.Max(deepest, t + 0.9 + HalfCar);
                        break;
                    }
                }
                if (nearest < deepest) return false;
                int places = (int)Math.Floor((nearest - deepest) / Pitch) + 1;
                double last = nearest - (places - 1) * Pitch;

                var end = new Vec(ax + ux * turned, ay + uy * turned);
                List<Vec> line = Curve(curb, Math.Cos(from.H), Math.Sin(from.H), end, -ux, -uy);
                int curved = line.Count - 1;
                // Straight in from there.
                double stop = last - HalfCar - 0.4;
                Straight(line, new Vec(ax + ux * stop, ay + uy * stop));

                // Not through anybody else's building, nor through cars parked on a driveway already made. (It may cross the
                // mouth of an alley beside it: nobody stands there. Only where cars park is kept off an alley's line, above.)
                foreach (Vec q in line)
                {
                    if (ground.InBuilding(q, door.Lot) || parked.Near(q, Width)) return false;
                }

                door.S = door.OutS = leaves;
                door.At = new Vec(from.X, from.Y);
                door.Side = side;
                door.Drive = line.ToArray();
                door.DriveAt = Measure(line);
                double turning = door.DriveAt[curved];
                door.Spots = new double[places];
                // The first to come takes the place furthest in.
                for (int k = 0; k < places; k++) door.Spots[k] = turning + (turned - (last + k * Pitch));
                for (double t = nearest + HalfCar; t >= last - HalfCar; t -= 1.5) parked.Add(new Vec(ax + ux * t, ay + uy * t));
                return true;
            }

            /// <summary>Where a straight line from a point meets a lane, starting the search near a place along it: how far along the lane, and how far along the line. False if it does not meet it squarely, or not at all.</summary>
            private static bool Meet(Lane lane, double near, double ax, double ay, double ux, double uy, out double s, out double meets)
            {
                s = near;
                meets = 0;
                for (int turn = 0; turn < 5; turn++)
                {
                    PathPose p = lane.Path.At(s);
                    double dx = Math.Cos(p.H), dy = Math.Sin(p.H), cross = ux * dy - uy * dx;
                    if (Math.Abs(cross) < 0.5) return false;
                    meets = -((ax - p.X) * dy - (ay - p.Y) * dx) / cross;
                    double along = (ax + ux * meets - p.X) * dx + (ay + uy * meets - p.Y) * dy;
                    s += along;
                    if (s < 0 || s > lane.Length) return false;
                    if (Math.Abs(along) < 0.05) return true;
                }
                return false;
            }

            // ------------------------------------------------------------ alleys

            // The corners of the grid's squares are numbered so that corner (a, b) is the north-east corner of square (a, b).
            private static Vec Corner(int a, int b)
            {
                return new Vec((a + 0.5) * Sq, (b + 0.5) * Sq);
            }

            private static readonly int[] StepX = { 1, 0, -1, 0 }, StepY = { 0, 1, 0, -1 };

            /// <summary>
            /// Whether an alley can run along the edge of the grid from a corner one square on a
            /// given way: it lies between two lots, or along the edge of one, not through the
            /// middle of a lot, not on a road, and not where cars are parked on a driveway.
            /// </summary>
            private bool Open(int a, int b, int way)
            {
                long key = (Key(a, b) << 2) ^ way;
                bool yes;
                if (open.TryGetValue(key, out yes)) return yes;
                // The two squares the edge lies between.
                int x1, y1, x2, y2;
                if (way == 0) { x1 = x2 = a + 1; y1 = b; y2 = b + 1; }
                else if (way == 2) { x1 = x2 = a; y1 = b; y2 = b + 1; }
                else if (way == 1) { y1 = y2 = b + 1; x1 = a; x2 = a + 1; }
                else { y1 = y2 = b; x1 = a; x2 = a + 1; }
                int one, other;
                if (!ground.LotOf.TryGetValue(Key(x1, y1), out one)) one = -1;
                if (!ground.LotOf.TryGetValue(Key(x2, y2), out other)) other = -1;
                yes = (one >= 0 || other >= 0) && one != other && !ground.Paved.Contains(Key(x1, y1)) && !ground.Paved.Contains(Key(x2, y2));
                if (yes && lines != null)
                {
                    Vec from = Corner(a, b), to = Corner(a + StepX[way], b + StepY[way]);
                    for (int i = 0; i <= 8 && yes; i++)
                    {
                        if (parked.Near(new Vec(from.X + (to.X - from.X) * i / 8, from.Y + (to.Y - from.Y) * i / 8), Width)) yes = false;
                    }
                }
                open[key] = yes;
                return yes;
            }

            /// <summary>
            /// Where an alley carried straight on from a corner, a given way, would run out on to
            /// a road, if it would within a square and a half: with room on the lane for a car to
            /// turn off into it and another to pull out of it, and nothing in the way. Null if not.
            /// </summary>
            private Mouth MouthAt(int a, int b, int way, int forLot, bool atItsOwnCorner)
            {
                long key = (Key(a, b) << 2) ^ way;
                Mouth mouth;
                if (!mouths.TryGetValue(key, out mouth))
                {
                    mouth = MakeMouth(a, b, way);
                    mouths[key] = mouth;
                }
                if (mouth == null) return null;
                // From the lot's own corner there has to be room to turn in from the alley after turning in from the road.
                if (atItsOwnCorner && mouth.Turned < 3.5) return null;
                return mouth;
            }

            private Mouth MakeMouth(int a, int b, int way)
            {
                Vec at = Corner(a, b);
                double ux = StepX[way], uy = StepY[way];
                // The first lane the alley's line comes to: the one beside the curb, on a road with more than one. (The lane
                // nearest a point a little way out was once taken, which on an avenue was the inside lane, and cars pulling
                // out were set down in the path of the lane beside the curb.)
                int id = -1;
                double s = 0, meets = double.MaxValue;
                foreach (KeyValuePair<int, double> one in ground.LanesNear(new Vec(at.X + ux * 0.5 * Sq, at.Y + uy * 0.5 * Sq), 1.7 * Sq))
                {
                    double along, far;
                    if (!Meet(world.Lanes[one.Key], one.Value, at.X, at.Y, ux, uy, out along, out far) || far < 0.5 || far >= meets) continue;
                    id = one.Key;
                    s = along;
                    meets = far;
                }
                if (id < 0 || meets > 1.7 * Sq) return null;
                Lane lane = world.Lanes[id];
                if (s - Turn < Clear || s + Turn > lane.Length - Clear) return null;
                PathPose into = lane.Path.At(s - Turn), onto = lane.Path.At(s + Turn);
                int side = SideOf(lane.Path.At(s), new Vec(at.X - ux * Sq, at.Y - uy * Sq));
                var mouth = new Mouth { Lane = id, Side = side, In = s - Turn, Out = s + Turn, At = new Vec(into.X, into.Y), Turned = meets - (Aside + Turn) };
                var curbIn = new Vec(into.X + Math.Sin(into.H) * side * Aside, into.Y - Math.Cos(into.H) * side * Aside);
                var curbOut = new Vec(onto.X + Math.Sin(onto.H) * side * Aside, onto.Y - Math.Cos(onto.H) * side * Aside);
                var end = new Vec(at.X + ux * mouth.Turned, at.Y + uy * mouth.Turned);
                mouth.Entering = Curve(curbIn, Math.Cos(into.H), Math.Sin(into.H), end, -ux, -uy);
                mouth.Leaving = Curve(end, ux, uy, curbOut, Math.Cos(onto.H), Math.Sin(onto.H));
                foreach (Vec q in mouth.Entering) if (ground.InBuilding(q, -1, 0.8)) return null;
                foreach (Vec q in mouth.Leaving) if (ground.InBuilding(q, -1, 0.8)) return null;
                if (lines != null)
                {
                    foreach (Vec q in mouth.Entering) if (parked.Near(q, Width)) return null;
                    foreach (Vec q in mouth.Leaving) if (parked.Near(q, Width)) return null;
                }
                return mouth;
            }

            /// <summary>A way from the road to a lot: the corners of the grid an alley passes, from where it runs out to the road to a corner of the lot, and where it meets the road.</summary>
            public sealed class Way
            {
                public List<long> Corners = new List<long>();
                public Mouth Mouth;
                /// <summary>The way the alley runs out to the road from its first corner.</summary>
                public int Out;
            }

            /// <summary>One edge of the grid, whichever way along it: from its western or southern corner.</summary>
            private static long EdgeKey(int a, int b, int way)
            {
                if (way == 2) { a--; way = 0; }
                else if (way == 3) { b--; way = 1; }
                return (Key(a, b) << 2) ^ way;
            }

            /// <summary>What a new stretch of alley and a new way out to the road count for, against using ones that are there: lots share an alley where they can, so that a street is not all openings.</summary>
            private const int NewEdge = 4, OldEdge = 1, NewMouth = 10, OldMouth = 1;

            /// <summary>
            /// The best alley from a lot to a road: from a corner of the lot along open edges of
            /// the grid, and straight out, by the way that lays least new alley and opens fewest
            /// new ways out. Null if there is none.
            /// </summary>
            private Way Route(Lot lot, int index)
            {
                var from = new Dictionary<long, long>();
                var cost = new Dictionary<long, int>();
                var deep = new Dictionary<long, int>();
                var cameBy = new Dictionary<long, int>();
                var xs = new Dictionary<long, int>();
                var ys = new Dictionary<long, int>();
                var done = new HashSet<long>();
                var queue = new SortedSet<long>();
                var order = new Dictionary<long, long>();
                long turn = 0;
                Action<long, int> push = (key, c) =>
                {
                    long was;
                    if (order.TryGetValue(key, out was)) queue.Remove(was);
                    // Cheapest first, and first found first among equals. (A corner's place in the line holds its number in what is left of the bits.)
                    long place = ((long)c << 40) | (turn++ & 0xFFFFFFFFFFL);
                    order[key] = place;
                    queue.Add(place);
                    cost[key] = c;
                };
                var byPlace = new Dictionary<long, long>();
                foreach (int a in new[] { lot.I - 1, lot.I - 1 + lot.Size })
                {
                    foreach (int b in new[] { lot.J - 1, lot.J - 1 + lot.Size })
                    {
                        long key = Key(a, b);
                        from[key] = key;
                        deep[key] = 0;
                        cameBy[key] = -1;
                        xs[key] = a;
                        ys[key] = b;
                        push(key, 0);
                        byPlace[order[key]] = key;
                    }
                }
                Way best = null;
                int bestCost = int.MaxValue;
                while (queue.Count > 0)
                {
                    long place = queue.Min;
                    queue.Remove(place);
                    long at = byPlace[place];
                    if (cost[at] >= bestCost) break;
                    done.Add(at);
                    int a = xs[at], b = ys[at], came = cameBy[at];
                    for (int way = 0; way < 4; way++)
                    {
                        // Out to the road straight on from the way it has been running, or any way from the lot's own corner.
                        if (came >= 0 && way != came) continue;
                        Mouth mouth = MouthAt(a, b, way, index, came < 0);
                        if (mouth == null) continue;
                        int total = cost[at] + (usedMouths.Contains((at << 2) ^ way) ? OldMouth : NewMouth);
                        if (total >= bestCost) continue;
                        bestCost = total;
                        best = new Way { Mouth = mouth, Out = way };
                        for (long c = at; ; c = from[c])
                        {
                            best.Corners.Add(c);
                            if (from[c] == c) break;
                        }
                    }
                    if (deep[at] >= Longest) continue;
                    for (int way = 0; way < 4; way++)
                    {
                        long next = Key(a + StepX[way], b + StepY[way]);
                        if (done.Contains(next) || !Open(a, b, way)) continue;
                        int total = cost[at] + (usedEdges.Contains(EdgeKey(a, b, way)) ? OldEdge : NewEdge);
                        int had;
                        if (cost.TryGetValue(next, out had) && had <= total) continue;
                        from[next] = at;
                        deep[next] = deep[at] + 1;
                        cameBy[next] = way;
                        xs[next] = a + StepX[way];
                        ys[next] = b + StepY[way];
                        push(next, total);
                        byPlace[order[next]] = next;
                    }
                }
                return best;
            }

            /// <summary>Count a way's stretches and its way out as there, for the lots that look for a way after it.</summary>
            private void Use(Way way)
            {
                usedMouths.Add((way.Corners[0] << 2) ^ way.Out);
                for (int i = 1; i < way.Corners.Count; i++)
                {
                    int a = (int)(way.Corners[i - 1] >> 32), b = (int)(uint)way.Corners[i - 1], c = (int)(way.Corners[i] >> 32), d = (int)(uint)way.Corners[i];
                    usedEdges.Add(EdgeKey(a, b, c > a ? 0 : c < a ? 2 : d > b ? 1 : 3));
                }
            }

            private static Vec CornerOf(long key)
            {
                return Corner((int)(key >> 32), (int)(uint)key);
            }

            /// <summary>The middle line of a way's alley, from where the curve off the road ends to the lot's corner, its corners rounded.</summary>
            private static List<Vec> AlleyLine(Way way)
            {
                Vec first = CornerOf(way.Corners[0]);
                var turns = new List<Vec> { new Vec(first.X + StepX[way.Out] * way.Mouth.Turned, first.Y + StepY[way.Out] * way.Mouth.Turned) };
                // The first corner is only a point on the way, unless the curve ended short of it and the alley turns there.
                for (int i = way.Mouth.Turned > 0 ? 0 : 1; i < way.Corners.Count; i++) turns.Add(CornerOf(way.Corners[i]));
                var line = new List<Vec> { turns[0] };
                for (int i = 1; i < turns.Count; i++)
                {
                    Vec to = turns[i];
                    bool bends = false;
                    if (i + 1 < turns.Count)
                    {
                        Vec before = turns[i - 1], after = turns[i + 1];
                        bends = Math.Abs((to.X - before.X) * (after.Y - to.Y) - (to.Y - before.Y) * (after.X - to.X)) > 1;
                    }
                    if (!bends)
                    {
                        Straight(line, to);
                        continue;
                    }
                    // Round the corner: stop short of it, and curve to as far beyond.
                    Vec a = turns[i - 1], c = turns[i + 1];
                    double inLen = Math.Sqrt((to.X - a.X) * (to.X - a.X) + (to.Y - a.Y) * (to.Y - a.Y)), outLen = Math.Sqrt((c.X - to.X) * (c.X - to.X) + (c.Y - to.Y) * (c.Y - to.Y));
                    double r = Math.Min(3, Math.Min(inLen, outLen) * 0.45);
                    double ix = (to.X - a.X) / inLen, iy = (to.Y - a.Y) / inLen, ox = (c.X - to.X) / outLen, oy = (c.Y - to.Y) / outLen;
                    var short_ = new Vec(to.X - ix * r, to.Y - iy * r);
                    var beyond = new Vec(to.X + ox * r, to.Y + oy * r);
                    Straight(line, short_);
                    List<Vec> round = Curve(short_, ix, iy, beyond, ox, oy, 5);
                    for (int k = 1; k < round.Count; k++) line.Add(round[k]);
                    turns[i] = beyond;
                }
                return line;
            }

            /// <summary>The lines the alleys would run along for the lots this go left without a driveway, to be kept clear on the next.</summary>
            public Points AlleyLines()
            {
                var kept = new Points();
                foreach (int index in without)
                {
                    Door door = Doors[index];
                    Way way = Route(world.Lots[door.Lot], door.Lot);
                    if (way == null) continue;
                    Planned[door.Lot] = way;
                    Use(way);
                    foreach (Vec q in way.Mouth.Entering) kept.Add(q);
                    foreach (Vec q in way.Mouth.Leaving) kept.Add(q);
                    List<Vec> alley = AlleyLine(way);
                    foreach (Vec q in alley) kept.Add(q);
                    // And a little beyond the lot's corner, where its cars back out to turn round.
                    Vec corner = alley[alley.Count - 1], before = alley[alley.Count - 2];
                    double ax = corner.X - before.X, ay = corner.Y - before.Y, al = Math.Sqrt(ax * ax + ay * ay);
                    for (double d = 1.5; d <= 7.5; d += 1.5) kept.Add(new Vec(corner.X + ax / al * d, corner.Y + ay / al * d));
                }
                return kept;
            }

            /// <summary>Give each lot that was left without a driveway its alley, if there is a way for one.</summary>
            public void LayAlleys(Dictionary<int, Way> planned)
            {
                // Those whose alley was planned take it, in the order it was planned in, so the lines kept clear are the lines
                // used. Then whoever else was left without, by whatever way there is.
                var later = new List<int>();
                foreach (int index in without)
                {
                    Door door = Doors[index];
                    Way way;
                    if (!planned.TryGetValue(door.Lot, out way) || !LayByAlley(door, world.Lots[door.Lot], way)) later.Add(index);
                    else Use(way);
                }
                foreach (int index in later)
                {
                    Door door = Doors[index];
                    Lot lot = world.Lots[door.Lot];
                    Way way = Route(lot, door.Lot);
                    if (way != null && LayByAlley(door, lot, way)) Use(way);
                }
            }

            private bool LayByAlley(Door door, Lot lot, Way way)
            {
                Mouth mouth = way.Mouth;
                List<Vec> alley = AlleyLine(way);
                Vec corner = CornerOf(way.Corners[way.Corners.Count - 1]);
                // The way the alley is running as it reaches the lot's corner.
                Vec before = alley[alley.Count - 2];
                double ax = corner.X - before.X, ay = corner.Y - before.Y, al = Math.Sqrt(ax * ax + ay * ay);
                ax /= al;
                ay /= al;
                double half = lot.Size * Sq / 2, yard = half - BuildingHalf(lot), inset = Math.Max(1.0, Math.Min(2.0, yard - 1.05));
                double ux = Math.Cos(lot.Facing), uy = Math.Sin(lot.Facing), wx = -uy, wy = ux;
                // Which corner of the lot it is: to which side, and at the front or the back.
                int cw = (corner.X - lot.Middle.X) * wx + (corner.Y - lot.Middle.Y) * wy > 0 ? 1 : -1, cu = (corner.X - lot.Middle.X) * ux + (corner.Y - lot.Middle.Y) * uy > 0 ? 1 : -1;
                bool alongside = Math.Abs(ax * ux + ay * uy) > 0.5;
                // Cars park beside the building on that side, in from that end of the lot.
                double side = cw * (half - inset), inX = -cu * ux, inY = -cu * uy;
                Func<double, Vec> onLot = t => new Vec(lot.Middle.X + wx * side + ux * t, lot.Middle.Y + wy * side + uy * t);
                double begins = cu * (half - 4.0);
                // It leaves the alley a little before the corner and curves on to that line.
                var turnsOff = new Vec(corner.X - ax * 3, corner.Y - ay * 3);
                int cut = alley.Count - 1;
                while (cut > 0 && (alley[cut].X - corner.X) * ax + (alley[cut].Y - corner.Y) * ay > -3) cut--;
                var line = new List<Vec>(mouth.Entering);
                for (int i = 1; i <= cut; i++) line.Add(alley[i]);
                Straight(line, turnsOff);
                int onAlley = line.Count - 1;
                List<Vec> onto = Curve(turnsOff, ax, ay, onLot(begins), inX, inY, 8);
                for (int i = 1; i < onto.Count; i++) line.Add(onto[i]);
                int onLine = line.Count - 1;

                // The alley itself must be clear: of buildings, and of cars parked since it was planned. An alley between two
                // shops is a tight fit, and where it turns on to a lot it cuts the corner of the yard next door: a car may brush
                // a wall there, but its middle is never inside one.
                for (int i = 0; i <= onLine; i++)
                {
                    if (ground.InBuilding(line[i], door.Lot, i <= onAlley ? 0.8 : 0.1) || parked.Near(line[i], Width) || parkedDeep.Near(line[i], Width)) return false;
                }

                // Places to park, from that end in: as many as do not stand in an alley or on somebody else's place.
                var spots = new List<double>();
                for (int k = 0; ; k++)
                {
                    double t = cu * (half - 4.0 - HalfCar - 0.3 - k * Pitch);
                    // Not right up to the far end of the lot: an alley may run along it, or the next lot's cars turn in there.
                    if (cu * t < -(half - HalfCar - 2.6)) break;
                    bool clear = true;
                    for (double d = -HalfCar; d <= HalfCar + 0.01 && clear; d += 1.125)
                    {
                        Vec q = onLot(t + cu * d);
                        if (laidAlleys.Near(q, Width) || (lines != null && lines.Near(q, Width)) || parked.Near(q, Width) || parkedDeep.Near(q, Width)) clear = false;
                    }
                    if (!clear) break;
                    spots.Add(Math.Abs(begins - t));
                }
                // With nowhere to stand, the car goes in out of sight where its line begins, as into a garage.
                bool garage = spots.Count == 0;
                double furthest = garage ? 1.0 : spots[spots.Count - 1] + HalfCar + 0.4;
                Straight(line, onLot(begins - cu * furthest));

                door.Lane = mouth.Lane;
                door.S = mouth.In;
                door.OutS = mouth.In;
                door.At = mouth.At;
                door.Side = mouth.Side;
                door.Drive = line.ToArray();
                door.DriveAt = Measure(line);
                door.ByAlley = true;
                door.Garage = garage;
                door.PavedFrom = door.DriveAt[onAlley];
                double reached = door.DriveAt[onLine];
                door.Spots = new double[garage ? 1 : spots.Count];
                // The first to come takes the place furthest in.
                if (garage) door.Spots[0] = reached + 0.5;
                else for (int k = 0; k < spots.Count; k++) door.Spots[k] = reached + spots[spots.Count - 1 - k];

                // The way out. Where the alley runs across the end of the lot, a car backs out on to it beyond the corner, which
                // leaves it facing the way it came, and drives out forwards. (Where the alley runs in alongside the lot there
                // is nowhere to turn, and it backs all the way out, as from any driveway.)
                if (!alongside)
                {
                    var backsTo = new Vec(corner.X + ax * (3 + 2 * inset), corner.Y + ay * (3 + 2 * inset));
                    List<Vec> back = Curve(backsTo, -ax, -ay, onLot(begins), inX, inY, 8);
                    bool room = true;
                    foreach (Vec q in back) if (ground.InBuilding(q, door.Lot, 0.1) || parked.Near(q, Width) || parkedDeep.Near(q, Width)) room = false;
                    if (room)
                    {
                        int turnedIn = back.Count - 1;
                        Straight(back, onLot(begins - cu * furthest));
                        door.Back = back.ToArray();
                        door.BackAt = Measure(back);
                        door.BackSpots = new double[door.Spots.Length];
                        for (int k = 0; k < door.Spots.Length; k++) door.BackSpots[k] = door.BackAt[turnedIn] + (door.Spots[k] - reached);
                        // Forwards from there: back along the alley and out to the road.
                        var leave = new List<Vec> { backsTo };
                        Straight(leave, turnsOff);
                        for (int i = cut; i >= 0; i--) leave.Add(alley[i]);
                        for (int i = 1; i < mouth.Leaving.Count; i++) leave.Add(mouth.Leaving[i]);
                        door.Leave = leave.ToArray();
                        door.LeaveAt = Measure(leave);
                        door.OutS = mouth.Out;
                        var apron = new List<Vec>();
                        for (int i = 0; i <= turnedIn; i++) apron.Add(back[i]);
                        Alleys.Add(new Alley { Line = apron.ToArray() });
                        Alleys.Add(new Alley { Line = new[] { corner, backsTo } });
                        foreach (Vec q in apron) laidAlleys.Add(q);
                        for (double d = 1.5; d <= 3 + 2 * inset; d += 1.5) laidAlleys.Add(new Vec(corner.X + ax * d, corner.Y + ay * d));
                    }
                }

                if (!garage)
                {
                    for (double d = spots[0] - HalfCar; d <= spots[spots.Count - 1] + HalfCar; d += 1.5) parkedDeep.Add(onLot(begins - cu * d));
                }
                foreach (Vec q in alley) laidAlleys.Add(q);
                foreach (Vec q in mouth.Entering) laidAlleys.Add(q);
                foreach (Vec q in mouth.Leaving) laidAlleys.Add(q);

                // For paving: each stretch of alley and each mouth once, however many lots use it.
                long mouthKey = (way.Corners[0] << 2) ^ way.Out;
                if (pavedMouths.Add(mouthKey))
                {
                    Alleys.Add(new Alley { Line = mouth.Entering.ToArray(), Lane = mouth.Lane, Side = mouth.Side });
                    Alleys.Add(new Alley { Line = mouth.Leaving.ToArray(), Lane = mouth.Lane, Side = mouth.Side });
                }
                Vec start = alley[0];
                for (int i = 0; i < way.Corners.Count; i++)
                {
                    Vec to = CornerOf(way.Corners[i]);
                    long edge = i == 0 ? ~mouthKey : way.Corners[i - 1] < way.Corners[i] ? way.Corners[i - 1] * 31 + way.Corners[i] : way.Corners[i] * 31 + way.Corners[i - 1];
                    if ((Math.Abs(to.X - start.X) > 0.1 || Math.Abs(to.Y - start.Y) > 0.1) && pavedEdges.Add(edge)) Alleys.Add(new Alley { Line = new[] { start, to } });
                    start = to;
                }
                return true;
            }
        }

        /// <summary>The place and heading a given distance along a line, measured as its points are.</summary>
        public static PathPose PoseOn(Vec[] line, double[] at, double along)
        {
            int i = 1;
            while (i < line.Length - 1 && at[i] < along) i++;
            double span = at[i] - at[i - 1], f = span < 1e-9 ? 0 : Math.Max(0, Math.Min(1, (along - at[i - 1]) / span));
            return new PathPose { X = line[i - 1].X + (line[i].X - line[i - 1].X) * f, Y = line[i - 1].Y + (line[i].Y - line[i - 1].Y) * f, H = Math.Atan2(line[i].Y - line[i - 1].Y, line[i].X - line[i - 1].X) };
        }

        /// <summary>The place and heading a given distance along a door's driveway, from beside the road.</summary>
        public static PathPose PoseOn(Door door, double along)
        {
            return PoseOn(door.Drive, door.DriveAt, along);
        }
    }
}
