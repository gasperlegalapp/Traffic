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
    /// Where each lot meets the road, where its building stands, and where its cars park.
    /// The player asked for "driveways, and parked cars at the lots", and then, looking at them
    /// from close in, for these rules. A driveway is straight: a short strip of pavement square off
    /// the road, with no curve where it meets it ("cars will slow down and make a slow turn into
    /// the driveways"). Cars park in the very front of the building, nose in, side by side: "they
    /// don't have to have a long driveway... going back into the zone". And no car stands inside a
    /// building, which they did where a building was wider than the square the driveway was laid
    /// beside ("the driveway is half into the house"): the ground each building covers is known
    /// here (Footprints), and a building is moved back from the road, or made a little smaller,
    /// where that is what it takes to leave room for a car in front of it or to keep it off a
    /// road's pavement.
    /// A shop with a yard behind it has a car park there (Yards) and a way round to it down one
    /// side of the building: visitors drive in, turn into a bay, and to leave back out into the
    /// aisle and drive out forwards. A lot with another lot across its whole front (homes zoned
    /// behind shops) is reached by an alley: a lane along the lines between lots, which the lots
    /// along it share.
    /// Nothing here is drawn or driven: it is only the lines. Simulation.Settle puts cars on
    /// them, and the lab's ZoneView paves them.
    /// </summary>
    public static class Driveways
    {
        /// <summary>How far to the side of its lane's middle a car is as it turns off the road or comes on to it: it turns from the lane, not from the verge.</summary>
        public const double Aside = 0.5;
        /// <summary>The radius a car turns on between the road and a driveway, the room one parked car takes along a line, and half a car's length.</summary>
        private const double Turn = 4.5, Pitch = 5.2, HalfCar = 2.25;
        /// <summary>The width of one place across the front of a lot, and of the way round to a car park.</summary>
        public const double PlaceWide = 2.7, Passage = 3.2;
        /// <summary>A driveway keeps this far from each end of its lane, and a door with no driveway this far.</summary>
        private const double Clear = 6, ClearPlain = 12;
        /// <summary>Two cars' middles this close are in each other's way: a car's width, and a little.</summary>
        private const double Width = 1.95;
        /// <summary>From the middle of a lane to the edge of the road beside it.</summary>
        private const double ToEdge = NetworkBuilder.LaneW / 2;
        /// <summary>A building is made no smaller than this, of what it would be, to make room for parking: sooner than that the lot has none in sight.</summary>
        private const double Smallest = 0.8;
        /// <summary>The places across its front that a lot of each zone wants, by the squares it is across: a home's are its own cars (Simulation keeps as many).</summary>
        public static readonly int[][] Wanted = { new int[4], new[] { 0, 4, 8, 16 }, new[] { 0, 2, 4, 6 }, new[] { 0, 2, 4, 6 } };
        /// <summary>
        /// The cars a home keeps, by the squares its lot is across and then by how built up it is
        /// (Lot.Level): a house has one, the flats it may grow into four. Places are laid across
        /// its front for as many as it will ever have (Wanted), and only those it has yet are
        /// used and paved (Open).
        /// </summary>
        private static readonly int[][] HomeCars = { new int[3], new[] { 1, 2, 4 }, new[] { 3, 5, 8 }, new[] { 8, 12, 16 } };

        /// <summary>How many cars a home keeps as it stands.</summary>
        public static int Cars(Lot lot)
        {
            return lot.Kind != ZoneKind.Residential ? 0 : HomeCars[Math.Max(1, Math.Min(lot.Size, 3))][Math.Max(0, Math.Min(lot.Level, 2))];
        }

        /// <summary>How many of a lot's places are in use: all of a business's, and at a home one for each car it keeps.</summary>
        public static int Open(Lot lot, Door door)
        {
            return lot.Kind == ZoneKind.Residential && !door.Garage ? Math.Min(door.Places, Cars(lot)) : door.Places;
        }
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

            /// <summary>Every place in a box, and perhaps a few just outside it.</summary>
            public void Each(double x0, double y0, double x1, double y1, Action<Vec> seen)
            {
                if (Count == 0) return;
                for (int x = (int)Math.Floor(x0 / 6); x <= (int)Math.Floor(x1 / 6); x++)
                {
                    for (int y = (int)Math.Floor(y0 / 6); y <= (int)Math.Floor(y1 / 6); y++)
                    {
                        List<Vec> list;
                        if (!cells.TryGetValue(Key(x, y), out list)) continue;
                        foreach (Vec p in list) seen(p);
                    }
                }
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

        /// <summary>One place across the front of a lot: how far across it is from the lot's middle, where its line meets the lane, and how far the lane's middle is from the lot's front edge there.</summary>
        private struct Slot
        {
            public double Across, S, Out;
        }

        /// <summary>How a lot is laid out: where its building stands, and how its cars reach it.</summary>
        private sealed class Site
        {
            /// <summary>The lane the lot opens on to, and the place along it nearest the middle of the lot's front. -1 if no lane serves it.</summary>
            public int Lane = -1;
            public double S, Far;
            /// <summary>None in sight; places across the front; a car park behind, reached down one side; or an alley, for a lot behind another.</summary>
            public int Mode;
            public List<Slot> Slots = new List<Slot>();
            /// <summary>For a car park: the side of the lot the way round to it is on (1 or -1, across), and where that way meets the lane.</summary>
            public int PassageSide;
            public Slot Way;
            /// <summary>The ground the building covers.</summary>
            public double X0, Y0, X1, Y1;
        }

        private const int NoPlaces = 0, AtTheFront = 1, CarPark = 2, Behind = 3;

        /// <summary>What does not change while driveways are being laid: the lanes near each place, where the roads' pavement is, where the buildings stand, which lot each square is part of and which squares a road lies on.</summary>
        private sealed class Ground
        {
            public World World;
            public const double Cell = 40;
            public readonly Dictionary<long, List<KeyValuePair<int, double>>> Near = new Dictionary<long, List<KeyValuePair<int, double>>>();
            public readonly List<Candidate> Found = new List<Candidate>();
            public readonly Dictionary<long, List<int>> Buildings = new Dictionary<long, List<int>>();
            public readonly Dictionary<long, int> LotOf = new Dictionary<long, int>();
            public readonly HashSet<long> Paved = new HashSet<long>();
            /// <summary>The middle of every lane on the ground, every meter and a half.</summary>
            public readonly Points Road = new Points();
            public readonly Site[] Sites;
            public readonly double Block = 3 * Sq;

            public Ground(World world)
            {
                World = world;
                List<Lane> lanes = world.Lanes;
                // Every few meters along every lane a lot could open on to, sorted into squares of ground so that each lot
                // only looks at the road near it. And the squares of the grid any lane at all lies on.
                foreach (Lane lane in lanes)
                {
                    for (double s = 0; s <= lane.Length; s += 1.5)
                    {
                        PathPose p = lane.Path.At(s);
                        Paved.Add(Key((int)Math.Round(p.X / Sq), (int)Math.Round(p.Y / Sq)));
                        // A tunnel's pavement is not in anybody's way.
                        if (lane.Peak >= 0) Road.Add(new Vec(p.X, p.Y));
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
                Sites = new Site[world.Lots.Count];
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
                    var site = new Site();
                    Sites[i] = site;
                    if (Nearest(front, (EditableMap.ZoneReach + 1) * Sq, out site.Lane, out site.S, out site.Far)) Found.Add(new Candidate { Lot = i, Lane = site.Lane, S = site.S, Far = site.Far * site.Far });
                    Settle(lot, site);
                    for (int x = (int)Math.Floor((site.X0 - 1.2) / Block); x <= (int)Math.Floor((site.X1 + 1.2) / Block); x++)
                    {
                        for (int y = (int)Math.Floor((site.Y0 - 1.2) / Block); y <= (int)Math.Floor((site.Y1 + 1.2) / Block); y++)
                        {
                            List<int> list;
                            if (!Buildings.TryGetValue(Key(x, y), out list)) Buildings[Key(x, y)] = list = new List<int>();
                            list.Add(i);
                        }
                    }
                }
                // Nearest the road first.
                Found.Sort((a, b) => a.Far != b.Far ? a.Far.CompareTo(b.Far) : a.Lot.CompareTo(b.Lot));
            }

            /// <summary>
            /// Decide how a lot's cars reach it, and stand its building where that leaves room:
            /// a car park behind a shop that has the yard for one, else places across the front,
            /// else nothing in sight. The building is kept off any road's pavement that reaches
            /// over the edge of its square, whatever else.
            /// </summary>
            private void Settle(Lot lot, Site site)
            {
                double half = lot.Size * Sq / 2;
                double ux, uy, wx, wy;
                Frame(lot, out ux, out uy, out wx, out wy);
                // How far a road's pavement reaches in over each edge of the building's square: the front, the back, and the
                // two sides (across, toward -1 and toward +1). Each bit of pavement is kept off by drawing in whichever edge
                // has least to give up.
                var inset = new double[4];
                const double reach = ToEdge + 0.45;
                Road.Each(lot.Middle.X - half - reach, lot.Middle.Y - half - reach, lot.Middle.X + half + reach, lot.Middle.Y + half + reach, p =>
                {
                    double t = (p.X - lot.Middle.X) * ux + (p.Y - lot.Middle.Y) * uy, a = (p.X - lot.Middle.X) * wx + (p.Y - lot.Middle.Y) * wy;
                    if (Math.Abs(t) >= half + reach || Math.Abs(a) >= half + reach) return;
                    double[] cuts = { half - (t - reach), (t + reach) + half, (a + reach) + half, half - (a - reach) };
                    int least = 0;
                    for (int k = 1; k < 4; k++) if (cuts[k] < cuts[least]) least = k;
                    inset[least] = Math.Max(inset[least], cuts[least]);
                });

                bool placed = false;
                if (site.Lane >= 0 && lot.Fronts)
                {
                    Lane lane = World.Lanes[site.Lane];
                    // A shop with a yard: the way round to it down one side, whichever side there is a way for.
                    if (lot.Kind == ZoneKind.Commercial && lot.Deep >= 1)
                    {
                        int first = (lot.Seed & 1) == 0 ? 1 : -1;
                        foreach (int side in new[] { first, -first })
                        {
                            if (placed) break;
                            double across = side * (half - inset[side > 0 ? 3 : 2] - Passage / 2);
                            Slot way;
                            // In from the road, and out again a turn's length further on.
                            if (!SlotAt(lot, lane, site.S, across, ux, uy, wx, wy, out way) || way.S + Turn > lane.Length - Clear) continue;
                            if (!Stand(lot, site, inset, side, 0)) continue;
                            site.Mode = CarPark;
                            site.PassageSide = side;
                            site.Way = way;
                            placed = true;
                        }
                    }
                    if (!placed)
                    {
                        // Places across the front, from one side of the lot: as many as it wants, where each has a way off the road.
                        int want = Wanted[(int)lot.Kind][Math.Max(1, Math.Min(lot.Size, 3))], from = (lot.Seed & 1) == 0 ? 1 : -1;
                        double lo = -half + inset[2] + PlaceWide / 2 + 0.4, hi = half - inset[3] - PlaceWide / 2 - 0.4, need = 0;
                        for (int n = 0; site.Slots.Count < want; n++)
                        {
                            double across = from * (half - PlaceWide / 2 - 0.4 - n * PlaceWide);
                            if (across * from < -half) break;
                            if (across < lo || across > hi) continue;
                            Slot slot;
                            if (!SlotAt(lot, lane, site.S, across, ux, uy, wx, wy, out slot)) continue;
                            site.Slots.Add(slot);
                            need = Math.Max(need, Parked(slot.Out) + HalfCar + 0.4 - slot.Out);
                        }
                        if (site.Slots.Count > 0 && Stand(lot, site, inset, 0, need))
                        {
                            site.Mode = AtTheFront;
                            placed = true;
                        }
                        else site.Slots.Clear();
                    }
                }
                if (!placed)
                {
                    site.Mode = lot.Fronts ? NoPlaces : Behind;
                    Stand(lot, site, inset, 0, 0);
                }
            }

            /// <summary>How far from the middle of its lane a car parked at the front of a lot stands, given how far the lane is from the lot's front edge: its tail just clear of the road, and its nose a little way on to the lot.</summary>
            public static double Parked(double laneToLot)
            {
                return Math.Max(Math.Max(Aside + Turn + 0.2, ToEdge + 0.8 + HalfCar), laneToLot - 0.6);
            }

            /// <summary>Where a line square off the front of a lot, so far across it, meets the lane: false if it does not meet it squarely, too far off, or too near either end for a car to turn off into it.</summary>
            private static bool SlotAt(Lot lot, Lane lane, double near, double across, double ux, double uy, double wx, double wy, out Slot slot)
            {
                double half = lot.Size * Sq / 2;
                slot = new Slot { Across = across };
                double ax = lot.Middle.X + ux * half + wx * across, ay = lot.Middle.Y + uy * half + wy * across;
                if (!Meet(lane, near, ax, ay, ux, uy, out slot.S, out slot.Out)) return false;
                if (slot.Out < ToEdge - NetworkBuilder.LaneW / 2 + 0.3 || slot.Out > (EditableMap.ZoneReach + 1) * Sq) return false;
                return slot.S - Turn >= Clear && slot.S <= lane.Length - Clear;
            }

            /// <summary>
            /// Stand the lot's building: as near where it would be as leaves it clear of the
            /// pavement at its edges, of the way round to a car park (passage: the side that is
            /// on, or 0), and of the cars at its front (front: how deep from the lot's front edge
            /// they need). It is made smaller if it has to be; false, and nothing changed, if
            /// that would be smaller than is allowed for the sake of parking.
            /// </summary>
            private bool Stand(Lot lot, Site site, double[] inset, int passage, double front)
            {
                double half = lot.Size * Sq / 2;
                double ux, uy, wx, wy;
                Frame(lot, out ux, out uy, out wx, out wy);
                double nominal = lot.Size * Sq * EditableMap.LotFill[(int)lot.Kind, Math.Max(1, Math.Min(lot.Size, 3))];
                double tLo = -half + Math.Max(inset[1], 0.3), tHi = half - Math.Max(Math.Max(inset[0], 0.3), front);
                double aLo = -half + Math.Max(inset[2], 0.3) + (passage < 0 ? Passage : 0), aHi = half - Math.Max(inset[3], 0.3) - (passage > 0 ? Passage : 0);
                // Each level it can have is stood for itself: the flats a house may grow into cover more ground than
                // the house, and the house is not made small for their sake.
                int levels = Footprints.Highest(lot.Kind, lot.Size) + 1;
                var stands = new Vec[levels];
                var scales = new double[levels];
                for (int level = 0; level < levels; level++)
                {
                    double[] fp = Footprints.At(lot.Kind, lot.Size, level, lot.Seed);
                    double k = Math.Min(1, Math.Min((tHi - tLo) / ((fp[1] - fp[0]) * nominal), (aHi - aLo) / ((fp[3] - fp[2]) * nominal)));
                    // (What a lot grows into may be made a little smaller still than what it starts as.)
                    if ((passage != 0 || front > 0) && k < (level == 0 ? Smallest : Smallest - 0.1)) return false;
                    k = Math.Max(k, 0.3);
                    double unit = nominal * k;
                    // As little moved as will do.
                    double t = Math.Max(tLo - fp[0] * unit, Math.Min(0, tHi - fp[1] * unit)), a = Math.Max(aLo - fp[2] * unit, Math.Min(0, aHi - fp[3] * unit));
                    stands[level] = new Vec(lot.Middle.X + ux * t + wx * a, lot.Middle.Y + uy * t + wy * a);
                    scales[level] = k;
                }
                lot.Stands = stands;
                lot.Scales = scales;
                // Whatever it becomes, it stands within this.
                lot.Envelope(out site.X0, out site.Y0, out site.X1, out site.Y1);
                return true;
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

            /// <summary>Whether a car at a point would be in a building: any but the one on a given lot (-1 for any at all).</summary>
            public bool InBuilding(Vec q, int but, double clear = 1.1)
            {
                List<int> list;
                if (!Buildings.TryGetValue(Key((int)Math.Floor(q.X / Block), (int)Math.Floor(q.Y / Block)), out list)) return false;
                foreach (int other in list)
                {
                    if (other == but) continue;
                    Site o = Sites[other];
                    if (q.X > o.X0 - clear && q.X < o.X1 + clear && q.Y > o.Y0 - clear && q.Y < o.Y1 + clear) return true;
                }
                return false;
            }
        }

        /// <summary>A lot's own directions: toward its road, and across.</summary>
        private static void Frame(Lot lot, out double ux, out double uy, out double wx, out double wy)
        {
            int q = lot.Quarter;
            ux = q == 0 ? 1 : q == 2 ? -1 : 0;
            uy = q == 1 ? 1 : q == 3 ? -1 : 0;
            wx = -uy;
            wy = ux;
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
            if (lines.Count == 0)
            {
                LayAcross(world, first.Doors);
                return first.Doors;
            }
            var second = new Plan(ground, lines);
            second.LayAll();
            second.LayAlleys(first.Planned);
            world.Alleys = second.Alleys;
            LayAcross(world, second.Doors);
            return second.Doors;
        }

        /// <summary>The radius a car turns on across the road, into a driveway or out of one, and the room it needs along the lane it turns from or into at either end of that.</summary>
        private const double CrossTurn = 6, CrossRoom = 6;

        /// <summary>
        /// The ways to each door from the other side of its road: the player asked for cars to
        /// turn left into and out of driveways, as people do, where till then a car could only
        /// come to a door along that door's own side of the road and leave the way that side
        /// runs, and went round the block for anything else. On a two-way road with nothing but
        /// paint down the middle (a line, or a lane for turning), each place gets a way in from
        /// the lane next to the middle that runs the other way: out of it on a 6 m turn to the
        /// left, across the lanes on the door's side, and square in to where its own way in has
        /// turned off the road. A car that backs out backs out along the same line; one that
        /// leaves forwards gets a line of its own, straight across and round into that lane. A
        /// door gets this for all its places or none.
        /// </summary>
        public static void LayAcross(World world, List<Door> doors)
        {
            var byRoad = new Dictionary<int, List<Lane>>();
            foreach (Lane lane in world.Lanes)
            {
                if (lane.Kind != LaneKind.Road || lane.Road < 0) continue;
                List<Lane> list;
                if (!byRoad.TryGetValue(lane.Road, out list)) byRoad[lane.Road] = list = new List<Lane>();
                list.Add(lane);
            }
            foreach (Door door in doors)
            {
                Lane lane = world.Lanes[door.Lane];
                List<Lane> road;
                if (lane.Kind != LaneKind.Road || lane.Divided || door.Side != 1 || !byRoad.TryGetValue(lane.Road, out road)) continue;
                PathPose at = lane.Path.At(door.S);
                // The lane that runs the other way next to the middle of the road, on this lane's left.
                Lane other = null;
                double near = 0, far = 16;
                var facing = new List<int>();
                var facingS = new List<double>();
                foreach (Lane o in road)
                {
                    Projection pr = o.Path.Project(at.X, at.Y);
                    if (pr.D > 16 || pr.S < 0.5 || pr.S > o.Length - 0.5) continue;
                    PathPose there = o.Path.At(pr.S);
                    double same = Math.Cos(there.H - at.H);
                    if (same > 0.7)
                    {
                        // One of the lanes on the door's own side, which a car from over the road has to cross.
                        facing.Add(o.Id);
                        facingS.Add(pr.S);
                    }
                    else if (same < -0.7 && o.Slot == 0 && pr.D < far && SideOf(at, new Vec(there.X, there.Y)) == -1)
                    {
                        other = o;
                        near = pr.S;
                        far = pr.D;
                    }
                }
                if (other == null) continue;
                bool all = true;
                double first = double.MaxValue, firstOut = near;
                if (door.Berths == null)
                {
                    // Nowhere of its own to stand: it turns off opposite the door, and comes out opposite where it would on its own side.
                    Projection outAt = other.Path.Project(lane.Path.At(door.OutS).X, lane.Path.At(door.OutS).Y);
                    first = near;
                    firstOut = outAt.S;
                    all = near > CrossRoom && near < other.Length - CrossRoom && outAt.S > CrossRoom && outAt.S < other.Length - CrossRoom;
                }
                else
                {
                    foreach (Berth berth in door.Berths)
                    {
                        if (berth.Cross != null) continue;
                        if (!CrossIn(berth, lane, other, near)) all = false;
                        else if (berth.Leave != null && berth.CrossOut == null && !CrossAway(berth, lane, other, near)) all = false;
                        if (!all) break;
                    }
                    if (all)
                    {
                        foreach (Berth berth in door.Berths) first = Math.Min(first, berth.CrossS);
                        firstOut = door.Berths[0].CrossOut != null ? door.Berths[0].CrossOutS : door.Berths[0].CrossS;
                    }
                }
                if (!all)
                {
                    if (door.Berths != null) foreach (Berth berth in door.Berths) berth.Cross = berth.CrossOut = null;
                    continue;
                }
                door.Across = other.Id;
                door.AcrossS = first;
                door.AcrossOutS = firstOut;
                door.Facing = facing.ToArray();
                door.FacingS = facingS.ToArray();
                if (!other.Middle) continue;
                // A lane for turning down the middle: which of it is nobody's, and which is a left-turn lane on the way in to an intersection.
                door.Middle = true;
                door.MidLo = MiddleRoom;
                door.MidHi = other.Length - MiddleRoom;
                foreach (Lane o in road)
                {
                    if (o.Slot >= 0) continue;
                    PathPose a = o.Path.At(0), b = o.Path.At(o.Length);
                    double sa = other.Path.Project(a.X, a.Y).S, sb = other.Path.Project(b.X, b.Y).S, lo = Math.Min(sa, sb), hi = Math.Max(sa, sb);
                    if (Math.Cos(a.H - other.Path.At(sa).H) > 0.7)
                    {
                        door.Bay = o.Id;
                        door.BayAt = lo;
                    }
                    else
                    {
                        door.BayOpp = o.Id;
                        door.BayOppAt = hi;
                    }
                    if (lo + hi < other.Length) door.MidLo = Math.Max(door.MidLo, hi + 4);
                    else door.MidHi = Math.Min(door.MidHi, lo - 4);
                }
                if (door.Berths != null)
                {
                    foreach (Berth berth in door.Berths)
                    {
                        if (berth.Cross != null) MidIn(berth, other);
                        if (berth.CrossOut != null) MidAway(berth, other);
                    }
                }
            }
        }

        /// <summary>The way in to a place from the lane over the road. False if there is no room for it.</summary>
        private static bool CrossIn(Berth berth, Lane lane, Lane other, double near)
        {
            PathPose q = PoseIn(berth, berth.Turned);
            double hx = Math.Cos(q.H), hy = Math.Sin(q.H), s, meets;
            Projection start = other.Path.Project(q.X, q.Y);
            if (!Meet(other, start.S, q.X, q.Y, -hx, -hy, out s, out meets) || meets < 3) return false;
            double r = Math.Min(CrossTurn, meets - 0.5), from = s - r;
            if (from < CrossRoom || s > other.Length - CrossRoom) return false;
            PathPose p = other.Path.At(from);
            var turnsIn = new Vec(q.X - hx * (meets - r), q.Y - hy * (meets - r));
            List<Vec> line = Curve(new Vec(p.X, p.Y), Math.Cos(p.H), Math.Sin(p.H), turnsIn, hx, hy, 10);
            Straight(line, new Vec(q.X, q.Y));
            berth.Cross = line.ToArray();
            berth.CrossAt = Measure(line);
            berth.CrossS = from;
            berth.CrossL = lane.Path.Project(q.X, q.Y).S;
            return true;
        }

        /// <summary>The middle of the road is left alone this close to either end of it.</summary>
        private const double MiddleRoom = 8;

        /// <summary>The way in to a place from the lane down the middle of the road, which lies a lane to the left of the lane over the road.</summary>
        private static void MidIn(Berth berth, Lane other)
        {
            PathPose q = PoseIn(berth, berth.Turned);
            double hx = Math.Cos(q.H), hy = Math.Sin(q.H), s, meets;
            Projection start = other.Path.Project(q.X, q.Y);
            if (!Meet(other, start.S, q.X, q.Y, -hx, -hy, out s, out meets, NetworkBuilder.LaneW) || meets < 3) return;
            double r = Math.Min(CrossTurn, meets - 0.5), from = s - r;
            if (from < CrossRoom || s > other.Length - CrossRoom) return;
            PathPose p = other.Path.At(from);
            var sets = new Vec(p.X - Math.Sin(p.H) * NetworkBuilder.LaneW, p.Y + Math.Cos(p.H) * NetworkBuilder.LaneW);
            var turnsIn = new Vec(q.X - hx * (meets - r), q.Y - hy * (meets - r));
            List<Vec> line = Curve(sets, Math.Cos(p.H), Math.Sin(p.H), turnsIn, hx, hy, 10);
            Straight(line, new Vec(q.X, q.Y));
            berth.Mid = line.ToArray();
            berth.MidAt = Measure(line);
            berth.MidS = from;
        }

        /// <summary>The way out forwards from a place to the lane down the middle of the road, where a car stands until it can go on into the lane beside it.</summary>
        private static void MidAway(Berth berth, Lane other)
        {
            PathPose q = PoseOn(berth.Leave, berth.LeaveAt, berth.LeaveHold);
            double hx = Math.Cos(q.H), hy = Math.Sin(q.H), s, meets;
            Projection start = other.Path.Project(q.X, q.Y);
            if (!Meet(other, start.S, q.X, q.Y, hx, hy, out s, out meets, NetworkBuilder.LaneW) || meets < 3) return;
            double r = Math.Min(CrossTurn, meets - 0.5), to = s + r;
            if (s < CrossRoom || to > other.Length - CrossRoom) return;
            PathPose p = other.Path.At(to);
            var ends = new Vec(p.X - Math.Sin(p.H) * NetworkBuilder.LaneW, p.Y + Math.Cos(p.H) * NetworkBuilder.LaneW);
            var line = new List<Vec> { new Vec(q.X, q.Y) };
            var turns = new Vec(q.X + hx * (meets - r), q.Y + hy * (meets - r));
            Straight(line, turns);
            List<Vec> round = Curve(turns, hx, hy, ends, Math.Cos(p.H), Math.Sin(p.H), 10);
            for (int i = 1; i < round.Count; i++) line.Add(round[i]);
            berth.MidOut = line.ToArray();
            berth.MidOutAt = Measure(line);
            berth.MidOutS = to;
        }

        /// <summary>The way out forwards from a place to the lane over the road. False if there is no room for it.</summary>
        private static bool CrossAway(Berth berth, Lane lane, Lane other, double near)
        {
            PathPose q = PoseOn(berth.Leave, berth.LeaveAt, berth.LeaveHold);
            double hx = Math.Cos(q.H), hy = Math.Sin(q.H), s, meets;
            Projection start = other.Path.Project(q.X, q.Y);
            if (!Meet(other, start.S, q.X, q.Y, hx, hy, out s, out meets) || meets < 3) return false;
            double r = Math.Min(CrossTurn, meets - 0.5), to = s + r;
            if (s < CrossRoom || to > other.Length - CrossRoom) return false;
            PathPose p = other.Path.At(to);
            var line = new List<Vec> { new Vec(q.X, q.Y) };
            var turns = new Vec(q.X + hx * (meets - r), q.Y + hy * (meets - r));
            Straight(line, turns);
            List<Vec> round = Curve(turns, hx, hy, new Vec(p.X, p.Y), Math.Cos(p.H), Math.Sin(p.H), 10);
            for (int i = 1; i < round.Count; i++) line.Add(round[i]);
            berth.CrossOut = line.ToArray();
            berth.CrossOutAt = Measure(line);
            berth.CrossOutS = to;
            berth.CrossOutL = lane.Path.Project(q.X, q.Y).S;
            return true;
        }

        /// <summary>Half the width of the square of ground a lot's building stands on.</summary>
        private static double BuildingHalf(Lot lot)
        {
            return lot.Size * Sq / 2 * EditableMap.LotFill[(int)lot.Kind, Math.Max(1, Math.Min(lot.Size, 3))];
        }

        /// <summary>Where a straight line from a point meets a lane, starting the search near a place along it: how far along the lane, and how far along the line. False if it does not meet it squarely, or not at all.</summary>
        private static bool Meet(Lane lane, double near, double ax, double ay, double ux, double uy, out double s, out double meets, double left = 0)
        {
            s = near;
            meets = 0;
            for (int turn = 0; turn < 5; turn++)
            {
                PathPose p = lane.Path.At(s);
                double dx = Math.Cos(p.H), dy = Math.Sin(p.H), cross = ux * dy - uy * dx;
                if (Math.Abs(cross) < 0.5) return false;
                // (Or the line so far to the left of the lane, as its traffic sees it.)
                double px = p.X - dy * left, py = p.Y + dx * left;
                meets = -((ax - px) * dy - (ay - py) * dx) / cross;
                double along = (ax + ux * meets - px) * dx + (ay + uy * meets - py) * dy;
                s += along;
                if (s < 0 || s > lane.Length) return false;
                if (Math.Abs(along) < 0.05) return true;
            }
            return false;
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
                    Site site = ground.Sites[c.Lot];
                    PathPose p = lane.Path.At(c.S);
                    var door = new Door { Lot = c.Lot, Kind = lot.Kind, Lane = c.Lane, S = c.S, OutS = c.S, At = new Vec(p.X, p.Y), Side = SideOf(p, lot.Middle) };
                    if (site.Mode == CarPark) LayCarPark(door, lot, lane, site);
                    else if (site.Mode == AtTheFront) LayFront(door, lot, lane, site);
                    // A lot with another across its front looks for an alley. (One at the road that has no room for places
                    // keeps a plain door at the curb: an alley to it would cut through the yards of the whole block.)
                    else if (site.Mode == Behind) without.Add(Doors.Count);
                    Doors.Add(door);
                }
            }

            /// <summary>A place beside the middle of a lane, on the side a lot is on: where a car is as it turns off or comes on.</summary>
            private static Vec Beside(Lane lane, double s, int side)
            {
                PathPose p = lane.Path.At(s);
                return new Vec(p.X + Math.Sin(p.H) * side * Aside, p.Y - Math.Cos(p.H) * side * Aside);
            }

            /// <summary>Whether a car standing at a place, heading a given way, is clear of buildings, of the lines kept for alleys and of other cars' places.</summary>
            private bool Free(Vec at, double hx, double hy)
            {
                for (double d = -HalfCar; d <= HalfCar + 0.01; d += 1.125)
                {
                    var q = new Vec(at.X + hx * d, at.Y + hy * d);
                    if (ground.InBuilding(q, -1, 0.3) || parked.Near(q, Width) || parkedDeep.Near(q, Width) || (lines != null && lines.Near(q, Width))) return false;
                }
                return true;
            }

            private void Park(Vec at, double hx, double hy)
            {
                for (double d = -HalfCar; d <= HalfCar + 0.01; d += 1.125) parked.Add(new Vec(at.X + hx * d, at.Y + hy * d));
            }

            /// <summary>
            /// Places across the front of a lot. Each is a short straight driveway square off the
            /// road: a car turns off its lane into it and stands nose in, in front of the building,
            /// and backs out the way it came. The door is where the first of them turns off; a car
            /// for one further along keeps to the edge of the lane until it reaches its own.
            /// </summary>
            private void LayFront(Door door, Lot lot, Lane lane, Site site)
            {
                double ux, uy, wx, wy;
                Frame(lot, out ux, out uy, out wx, out wy);
                double half = lot.Size * Sq / 2;
                var slots = new List<Slot>(site.Slots);
                slots.Sort((x, y) => x.S.CompareTo(y.S));
                var berths = new List<Berth>();
                double first = 0;
                int side = door.Side;
                // A lot that stands back from its road has one driveway, and its places side by side at the end of it.
                bool back = slots.Count > 0;
                foreach (Slot slot in slots) if (slot.Out <= SetBack) back = false;
                if (back)
                {
                    LaySetBack(door, lot, lane, slots, ux, uy, wx, wy, half);
                    return;
                }
                foreach (Slot slot in slots)
                {
                    // Along the line from the lane: the lot's front edge is slot.Out from the lane's middle.
                    double stands = Ground.Parked(slot.Out);
                    Func<double, Vec> on = d => new Vec(lot.Middle.X + ux * (half + slot.Out - d) + wx * slot.Across, lot.Middle.Y + uy * (half + slot.Out - d) + wy * slot.Across);
                    Vec place = on(stands);
                    if (!Free(place, -ux, -uy)) continue;
                    // A long driveway, to a lot that stands back from its road, must not cross anybody else's ground.
                    bool clear = true;
                    for (double d = Aside + Turn; d < stands - HalfCar && clear; d += 1.5) if (ground.InBuilding(on(d), -1, 0.6) || parked.Near(on(d), Width)) clear = false;
                    if (!clear) continue;
                    double off = slot.S - Turn;
                    if (berths.Count == 0)
                    {
                        first = off;
                        side = SideOf(lane.Path.At(slot.S), lot.Middle);
                    }
                    // Beside the lane from the door to its own driveway, round into it, and straight in.
                    var line = new List<Vec>();
                    for (double s = first; s < off - 0.05; s += Math.Min(1.0, off - s)) line.Add(Beside(lane, s, side));
                    PathPose from = lane.Path.At(off);
                    Vec turnsOff = Beside(lane, off, side);
                    line.Add(turnsOff);
                    int lead = line.Count - 1;
                    List<Vec> round = Curve(turnsOff, Math.Cos(from.H), Math.Sin(from.H), on(Aside + Turn), -ux, -uy, 8);
                    for (int i = 1; i < round.Count; i++) line.Add(round[i]);
                    int turned = line.Count - 1;
                    Straight(line, place);
                    var berth = new Berth { In = line.ToArray() };
                    berth.InAt = Measure(line);
                    berth.Stop = berth.InAt[berth.InAt.Length - 1];
                    berth.BackTo = berth.InAt[lead];
                    berth.Hold = berth.Turned = berth.InAt[turned];
                    berth.OutS = off;
                    berths.Add(berth);
                    Park(place, -ux, -uy);
                    door.Strips.Add(new Paving { Line = new[] { on(ToEdge), on(stands + HalfCar + 0.3) }, Half = PlaceWide / 2, Lane = lane.Id });
                }
                if (berths.Count == 0) return;
                PathPose at = lane.Path.At(first);
                door.S = door.OutS = first;
                door.At = new Vec(at.X, at.Y);
                door.Side = side;
                // The first to come takes the place nearest the door.
                door.Berths = berths.ToArray();
            }

            /// <summary>How far from the middle of its lane a lot's front edge has to be for the lot to count as standing back from its road, meters.</summary>
            private const double SetBack = 12;

            /// <summary>
            /// The places of a lot that stands back from its road, with open ground between. The
            /// player sent a picture of a works two squares off a bend with a strip of pavement
            /// from each of its places fanning out across the grass to the road, and called it a
            /// glitch. Such a lot has one driveway, straight in from the road along the line of
            /// the place nearest its middle, and an apron across its front at the end of that,
            /// where its cars stand side by side: each leaves the driveway's line a little short
            /// of the apron and swings over to its own place.
            /// </summary>
            private void LaySetBack(Door door, Lot lot, Lane lane, List<Slot> slots, double ux, double uy, double wx, double wy, double half)
            {
                Func<Slot, double, Vec> on = (slot, d) => new Vec(lot.Middle.X + ux * (half + slot.Out - d) + wx * slot.Across, lot.Middle.Y + uy * (half + slot.Out - d) + wy * slot.Across);
                var can = new List<Slot>();
                foreach (Slot slot in slots) if (Free(on(slot, Ground.Parked(slot.Out)), -ux, -uy)) can.Add(slot);
                // The driveway: the line of the place nearest the middle of the lot that is clear of everybody else's ground all the way.
                can.Sort((x, y) => Math.Abs(x.Across).CompareTo(Math.Abs(y.Across)));
                var trunk = new Slot();
                bool found = false;
                foreach (Slot slot in can)
                {
                    bool clear = true;
                    double stands = Ground.Parked(slot.Out);
                    for (double d = Aside + Turn; d < stands - HalfCar && clear; d += 1.5) if (ground.InBuilding(on(slot, d), -1, 0.6) || parked.Near(on(slot, d), Width)) clear = false;
                    if (!clear) continue;
                    trunk = slot;
                    found = true;
                    break;
                }
                if (!found) return;
                double ends = Ground.Parked(trunk.Out), off = trunk.S - Turn;
                int side = SideOf(lane.Path.At(trunk.S), lot.Middle);
                PathPose from = lane.Path.At(off);
                Vec turnsOff = Beside(lane, off, side);
                // The first to come takes the place at the end of the driveway, and the next the places either side of it.
                can.Sort((x, y) => Math.Abs(x.Across - trunk.Across).CompareTo(Math.Abs(y.Across - trunk.Across)));
                var berths = new List<Berth>();
                double least = trunk.Across, most = trunk.Across;
                foreach (Slot slot in can)
                {
                    double stands = Ground.Parked(slot.Out);
                    Vec place = on(slot, stands);
                    var line = new List<Vec> { turnsOff };
                    List<Vec> round = Curve(turnsOff, Math.Cos(from.H), Math.Sin(from.H), on(trunk, Aside + Turn), -ux, -uy, 8);
                    for (int i = 1; i < round.Count; i++) line.Add(round[i]);
                    int turned = line.Count - 1;
                    if (slot.Across != trunk.Across)
                    {
                        // Along the driveway, and over to its own place in the last of it: further back for a place further to one side.
                        double over = Math.Abs(slot.Across - trunk.Across), run = Math.Min(ends - (Aside + Turn) - 0.5, 4 + over * 0.9);
                        Vec leaves = on(trunk, ends - run);
                        Straight(line, leaves);
                        List<Vec> across = Curve(leaves, -ux, -uy, on(slot, stands - 1.2), -ux, -uy, 8);
                        for (int i = 1; i < across.Count; i++) line.Add(across[i]);
                    }
                    Straight(line, place);
                    var berth = new Berth { In = line.ToArray() };
                    berth.InAt = Measure(line);
                    berth.Stop = berth.InAt[berth.InAt.Length - 1];
                    berth.BackTo = 0;
                    berth.Hold = berth.Turned = berth.InAt[turned];
                    berth.OutS = off;
                    berths.Add(berth);
                    Park(place, -ux, -uy);
                    least = Math.Min(least, slot.Across);
                    most = Math.Max(most, slot.Across);
                }
                // The driveway, and the apron across the front of the lot: from a little way on to the lot to a car's length and more in front of it.
                door.Strips.Add(new Paving { Line = new[] { on(trunk, ToEdge), on(trunk, ends - 3.5) }, Half = 1.6, Lane = lane.Id });
                Func<double, Vec> front = a => new Vec(lot.Middle.X + ux * (half + 2.0) + wx * a, lot.Middle.Y + uy * (half + 2.0) + wy * a);
                door.Strips.Add(new Paving { Line = new[] { front(least - PlaceWide / 2 - 0.3), front(most + PlaceWide / 2 + 0.3) }, Half = 4.0 });
                door.SharedDrive = true;
                PathPose at = lane.Path.At(off);
                door.S = door.OutS = off;
                door.At = new Vec(at.X, at.Y);
                door.Side = side;
                door.Berths = berths.ToArray();
            }

            /// <summary>
            /// A car park behind a shop (Yards.Bays): in off the road down one side of the building,
            /// across behind it to the aisle, and into a bay. To leave, a car backs out into the
            /// aisle, which leaves it facing the way out, and drives out forwards by the way it came.
            /// </summary>
            private void LayCarPark(Door door, Lot lot, Lane lane, Site site)
            {
                double ux, uy, wx, wy;
                Frame(lot, out ux, out uy, out wx, out wy);
                double half = lot.Size * Sq / 2, pass = site.Way.Across, toLane = site.Way.Out;
                List<Yards.Bay> bays = Yards.Bays(lot);
                if (bays.Count == 0) return;
                // A place on the lot: so far toward the road from the middle of the building's square, and so far across.
                Func<double, double, Vec> at = (t, a) => new Vec(lot.Middle.X + ux * t + wx * a, lot.Middle.Y + uy * t + wy * a);
                int side = SideOf(lane.Path.At(site.Way.S), lot.Middle);
                double off = site.Way.S - Turn, onAgain = site.Way.S + Turn;
                PathPose from = lane.Path.At(off), to = lane.Path.At(onAgain);
                // Where the turn off the road ends, on the way round; the corners behind the building turn on r.
                const double r = 2.2;
                double tTurned = half + toLane - (Aside + Turn), cross = -half - Yards.CrossAisle / 2, far = -half - Yards.AisleEnd(lot);
                // The way round must be clear: of buildings, of lines kept for alleys and of other cars' places.
                for (double t = tTurned; t >= cross; t -= 1.5)
                {
                    Vec q = at(t, pass);
                    if (ground.InBuilding(q, -1, 0.9) || parked.Near(q, Width) || (lines != null && lines.Near(q, Width))) return;
                }
                var berths = new List<Berth>();
                // Its own bays stand nose to nose and side by side, closer than strangers' cars may: they are counted as parked only once all are laid.
                var taken = new List<Yards.Bay>();
                for (int c = 0; c < lot.Size; c++)
                {
                    double aisle = -half + (c + 0.5) * Sq;
                    int dir = aisle > pass ? 1 : -1;
                    // In: off the road, down the side, across behind the building, and along the aisle to its end.
                    var line = new List<Vec> { Beside(lane, off, side) };
                    List<Vec> round = Curve(line[0], Math.Cos(from.H), Math.Sin(from.H), at(tTurned, pass), -ux, -uy, 8);
                    for (int i = 1; i < round.Count; i++) line.Add(round[i]);
                    int offRoad = line.Count - 1;
                    Straight(line, at(cross + r, pass));
                    round = Curve(at(cross + r, pass), -ux, -uy, at(cross, pass + dir * r), wx * dir, wy * dir, 6);
                    for (int i = 1; i < round.Count; i++) line.Add(round[i]);
                    Straight(line, at(cross, aisle - dir * r));
                    round = Curve(at(cross, aisle - dir * r), wx * dir, wy * dir, at(cross - r, aisle), -ux, -uy, 6);
                    for (int i = 1; i < round.Count; i++) line.Add(round[i]);
                    int onAisle = line.Count - 1;
                    Straight(line, at(far, aisle));
                    Vec[] trunk = line.ToArray();
                    double[] trunkAt = Measure(line);

                    // Out: back along the aisle, across, up the side, and round on to the road a turn's length past the way in.
                    var leave = new List<Vec> { at(far, aisle) };
                    Straight(leave, at(cross - r, aisle));
                    round = Curve(at(cross - r, aisle), ux, uy, at(cross, aisle - dir * r), -wx * dir, -wy * dir, 6);
                    for (int i = 1; i < round.Count; i++) leave.Add(round[i]);
                    Straight(leave, at(cross, pass + dir * r));
                    round = Curve(at(cross, pass + dir * r), -wx * dir, -wy * dir, at(cross + r, pass), ux, uy, 6);
                    for (int i = 1; i < round.Count; i++) leave.Add(round[i]);
                    Straight(leave, at(tTurned, pass));
                    int short_ = leave.Count - 1;
                    round = Curve(at(tTurned, pass), ux, uy, Beside(lane, onAgain, side), Math.Cos(to.H), Math.Sin(to.H), 8);
                    for (int i = 1; i < round.Count; i++) leave.Add(round[i]);
                    Vec[] way = leave.ToArray();
                    double[] wayAt = Measure(leave);

                    foreach (Yards.Bay bay in bays)
                    {
                        if (bay.Column != c) continue;
                        if (!Free(bay.At, bay.Hx, bay.Hy)) continue;
                        // It leaves the aisle a little before the bay and turns in; and backs out to a little beyond it.
                        double tBay = -half - bay.Back, leaves = Math.Min(tBay + r, cross - r), backs = Math.Max(tBay - r, far);
                        var tail = Curve(at(leaves, aisle), -ux, -uy, bay.At, bay.Hx, bay.Hy, 6);
                        var back = Curve(at(backs, aisle), ux, uy, bay.At, bay.Hx, bay.Hy, 6);
                        var berth = new Berth { In = trunk, InAt = trunkAt, Tail = tail.ToArray(), Back = back.ToArray(), Leave = way, LeaveAt = wayAt };
                        berth.Off = trunkAt[onAisle] + ((cross - r) - leaves);
                        berth.Turned = trunkAt[offRoad];
                        berth.TailAt = Measure(tail);
                        berth.Stop = berth.Off + berth.TailAt[berth.TailAt.Length - 1];
                        berth.BackAt = Measure(back);
                        berth.BackFrom = berth.BackAt[berth.BackAt.Length - 1];
                        berth.LeaveFrom = backs - far;
                        berth.LeaveHold = wayAt[short_];
                        berth.OutS = onAgain;
                        berths.Add(berth);
                        taken.Add(bay);
                    }
                }
                foreach (Yards.Bay bay in taken) Park(bay.At, bay.Hx, bay.Hy);
                if (berths.Count == 0) return;
                // Those nearest the way in are taken first.
                berths.Sort((x, y) => x.Stop.CompareTo(y.Stop));
                door.S = off;
                door.OutS = onAgain;
                door.At = new Vec(from.X, from.Y);
                door.Side = side;
                door.Bays = true;
                door.Berths = berths.ToArray();
                door.Strips.Add(new Paving { Line = new[] { at(half + toLane - ToEdge, pass), at(-half - 0.2, pass) }, Half = Passage / 2 - 0.1, Lane = lane.Id });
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
                        if (laidAlleys.Near(q, Width) || (lines != null && lines.Near(q, Width)) || parked.Near(q, Width) || parkedDeep.Near(q, Width) || ground.InBuilding(q, -1, 0.2)) clear = false;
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
                door.ByAlley = true;
                door.Garage = garage;
                Vec[] drive = line.ToArray();
                double[] driveAt = Measure(line);
                double reached = driveAt[onLine];
                door.Berths = new Berth[garage ? 1 : spots.Count];
                // The first to come takes the place furthest in. To leave, a car backs all the way out, as from any driveway,
                // unless there is somewhere to turn (below).
                for (int k = 0; k < door.Berths.Length; k++)
                {
                    door.Berths[k] = new Berth { In = drive, InAt = driveAt, Stop = garage ? reached + 0.5 : reached + spots[spots.Count - 1 - k], BackTo = 0, Hold = driveAt[mouth.Entering.Count - 1], Turned = driveAt[mouth.Entering.Count - 1], OutS = mouth.In };
                }
                // The lot's own pavement: from where its way leaves the alley.
                var own = new List<Vec>();
                for (int i = onAlley; i < drive.Length; i++) own.Add(drive[i]);
                door.Strips.Add(new Paving { Line = own.ToArray(), Half = 1.35 });

                // The way out. Where the alley runs across the end of the lot, a car backs out on to it beyond the corner, which
                // leaves it facing the way it came, and drives out forwards. (Where the alley runs in alongside the lot there
                // is nowhere to turn, and it backs all the way out.)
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
                        Vec[] backLine = back.ToArray();
                        double[] backAt = Measure(back);
                        // Forwards from there: back along the alley and out to the road.
                        var leave = new List<Vec> { backsTo };
                        Straight(leave, turnsOff);
                        for (int i = cut; i >= 0; i--) leave.Add(alley[i]);
                        int short_ = leave.Count - 1;
                        for (int i = 1; i < mouth.Leaving.Count; i++) leave.Add(mouth.Leaving[i]);
                        Vec[] leaveLine = leave.ToArray();
                        double[] leaveAt = Measure(leave);
                        foreach (Berth b in door.Berths)
                        {
                            b.Back = backLine;
                            b.BackAt = backAt;
                            b.BackFrom = backAt[turnedIn] + (b.Stop - reached);
                            b.Leave = leaveLine;
                            b.LeaveAt = leaveAt;
                            b.LeaveFrom = 0;
                            b.LeaveHold = leaveAt[short_];
                            b.OutS = mouth.Out;
                        }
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

        /// <summary>The place and heading a given distance along the way in to a parking place, from beside the road.</summary>
        public static PathPose PoseIn(Berth berth, double along)
        {
            return berth.Tail != null && along > berth.Off ? PoseOn(berth.Tail, berth.TailAt, along - berth.Off) : PoseOn(berth.In, berth.InAt, along);
        }
    }
}
