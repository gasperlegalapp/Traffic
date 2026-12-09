using System;
using System.Collections.Generic;

namespace Traffic.Sim
{
    /// <summary>
    /// What stands in the yards behind buildings, which were bare lawn and bare pavement: the
    /// player asked to "add parking stripes behind shops and hedges for homes".
    /// Behind a shop the yard is marked out as a car park: down each square of the lot's width an
    /// aisle with a row of bays either side, and a line between two rows that stand back to back.
    /// Round a home's yard runs a hedge: along the back of the lot, and up each side as far as
    /// the back of the house. It lies on the line between lots, so neighbors share one, and it
    /// keeps off driveways, alleys and roads.
    /// Nothing here is drawn or driven: it is only the lines. The lab's ZoneView paints and
    /// plants them, and Driveways lays the way to each bay for the cars that visit.
    /// </summary>
    public static class Yards
    {
        private const double Sq = EditableMap.ZoneSquare;
        /// <summary>A bay's width and its depth, and how far the paint keeps from the edge of the lot's pavement.</summary>
        public const double BayWide = 2.7, BayDeep = 4.9, Margin = 0.9;
        /// <summary>The length of one piece of hedge: a sixth of a square, so that pieces laid from either of two neighboring lots fall in the same places.</summary>
        public const double Piece = Sq / 6;
        /// <summary>A hedge keeps this far from the middle of a driveway or an alley, and this far from the middle of a lane.</summary>
        private const double OffDrive = 1.7, OffLane = 3.2;

        /// <summary>A lot's own directions: toward its road, and across.</summary>
        private static void Frame(Lot lot, out double ux, out double uy, out double wx, out double wy)
        {
            int q = lot.Quarter;
            ux = q == 0 ? 1 : q == 2 ? -1 : 0;
            uy = q == 1 ? 1 : q == 3 ? -1 : 0;
            wx = -uy;
            wy = ux;
        }

        /// <summary>Behind the building the first of the yard is left clear, for cars to drive across from the way in at the side to the aisle.</summary>
        public const double CrossAisle = 5.4;

        /// <summary>One bay: where a car stands in it, the way its nose points, the square of the lot's width it is in, and how far behind the building's square it is.</summary>
        public struct Bay
        {
            public Vec At;
            public double Hx, Hy;
            public int Column;
            public double Back;
        }

        /// <summary>How many bays there are along each side of an aisle on a lot.</summary>
        private static int Rows(Lot lot)
        {
            return lot.Kind != ZoneKind.Commercial || lot.Deep < 1 ? 0 : (int)Math.Floor((lot.Deep * Sq - Margin - 0.3 - CrossAisle) / BayWide);
        }

        /// <summary>How far behind the building's square the aisles of a lot's car park run.</summary>
        public static double AisleEnd(Lot lot)
        {
            return CrossAisle + Rows(lot) * BayWide - 0.6;
        }

        /// <summary>
        /// The bays of the car park behind a shop: none unless it is a commercial lot with yard
        /// enough. Down each square of the lot's width runs an aisle, with a row of bays either
        /// side, nose to the edge of the lot or to the line between two squares.
        /// </summary>
        public static List<Bay> Bays(Lot lot)
        {
            var bays = new List<Bay>();
            int rows = Rows(lot);
            if (rows < 1) return bays;
            double ux, uy, wx, wy;
            Frame(lot, out ux, out uy, out wx, out wy);
            double half = lot.Size * Sq / 2;
            for (int c = 0; c < lot.Size; c++)
            {
                double left = -half + c * Sq + (c == 0 ? Margin : 0), right = -half + (c + 1) * Sq - (c == lot.Size - 1 ? Margin : 0);
                for (int k = 0; k < rows; k++)
                {
                    double back = CrossAisle + (k + 0.5) * BayWide, t = -half - back;
                    foreach (int nose in new[] { -1, 1 })
                    {
                        double across = nose < 0 ? left + BayDeep / 2 : right - BayDeep / 2;
                        bays.Add(new Bay { At = new Vec(lot.Middle.X + ux * t + wx * across, lot.Middle.Y + uy * t + wy * across), Hx = wx * nose, Hy = wy * nose, Column = c, Back = back });
                    }
                }
            }
            return bays;
        }

        /// <summary>
        /// The lines painted on the yards behind shops, each as its two ends: only where there is
        /// a car park that cars can get to (or, with no doors found yet, wherever there could be one).
        /// </summary>
        public static List<Vec[]> Stripes(World world)
        {
            var lines = new List<Vec[]>();
            HashSet<int> reached = null;
            if (world.Doors != null)
            {
                reached = new HashSet<int>();
                foreach (Door door in world.Doors) if (door.Bays) reached.Add(door.Lot);
            }
            for (int index = 0; index < world.Lots.Count; index++)
            {
                Lot lot = world.Lots[index];
                int bays = Rows(lot);
                if (bays < 1 || (reached != null && !reached.Contains(index))) continue;
                double ux, uy, wx, wy;
                Frame(lot, out ux, out uy, out wx, out wy);
                double half = lot.Size * Sq / 2;
                // From behind the way across to just short of the back of the lot, counted back from the road.
                double from = half + CrossAisle, to = from + bays * BayWide;
                Func<double, double, Vec> at = (across, back) => new Vec(lot.Middle.X + wx * across - ux * back, lot.Middle.Y + wy * across - uy * back);
                for (int c = 0; c <= lot.Size; c++)
                {
                    // The line between two squares of the lot's width, or its edge: bays stand nose to it, on each side that is lot.
                    double line = -half + c * Sq;
                    bool outer = c == 0 || c == lot.Size;
                    double edge = outer ? (c == 0 ? line + Margin : line - Margin) : line;
                    for (int k = 0; k <= bays; k++)
                    {
                        double back = from + k * BayWide;
                        if (c > 0) lines.Add(new[] { at(edge, back), at(edge - BayDeep, back) });
                        if (c < lot.Size) lines.Add(new[] { at(edge, back), at(edge + BayDeep, back) });
                    }
                    // Two rows back to back have a line between them.
                    if (!outer) lines.Add(new[] { at(line, from), at(line, to) });
                }
            }
            return lines;
        }

        /// <summary>Places on the ground, kept so that it is quick to ask whether any is close to a point.</summary>
        private sealed class Points
        {
            private readonly Dictionary<long, List<Vec>> cells = new Dictionary<long, List<Vec>>();

            private static long Key(int x, int y)
            {
                return ((long)x << 32) ^ (uint)y;
            }

            public void Add(Vec p)
            {
                long key = Key((int)Math.Floor(p.X / 6), (int)Math.Floor(p.Y / 6));
                List<Vec> list;
                if (!cells.TryGetValue(key, out list)) cells[key] = list = new List<Vec>();
                list.Add(p);
            }

            /// <summary>A line, as points no more than a meter apart.</summary>
            public void AddLine(IList<Vec> line)
            {
                if (line == null) return;
                for (int i = 0; i < line.Count; i++)
                {
                    Add(line[i]);
                    if (i + 1 == line.Count) break;
                    double dx = line[i + 1].X - line[i].X, dy = line[i + 1].Y - line[i].Y;
                    int steps = (int)Math.Ceiling(Math.Sqrt(dx * dx + dy * dy));
                    for (int k = 1; k < steps; k++) Add(new Vec(line[i].X + dx * k / steps, line[i].Y + dy * k / steps));
                }
            }

            public bool Near(Vec q, double within)
            {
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

        /// <summary>
        /// The hedges round the yards of homes, each a straight run given by its two ends. A run
        /// lies on the line between two lots or along the edge of one.
        /// </summary>
        public static List<Vec[]> Hedges(World world)
        {
            var runs = new List<Vec[]>();
            bool any = false;
            foreach (Lot lot in world.Lots) if (lot.Kind == ZoneKind.Residential) any = true;
            if (!any) return runs;

            // Where a hedge must not grow: on a driveway, in an alley, or at the edge of a road.
            var drives = new Points();
            var lanes = new Points();
            if (world.Doors != null)
            {
                foreach (Door door in world.Doors)
                {
                    foreach (Paving strip in door.Strips) drives.AddLine(strip.Line);
                    if (door.Berths == null) continue;
                    Vec[] last = null;
                    foreach (Berth berth in door.Berths)
                    {
                        // The places of one lot mostly share their lines.
                        if (berth.In != last) drives.AddLine(berth.In);
                        last = berth.In;
                        drives.AddLine(berth.Tail);
                        drives.AddLine(berth.Back);
                    }
                    drives.AddLine(door.Berths[0].Leave);
                }
            }
            if (world.Alleys != null) foreach (Alley alley in world.Alleys) drives.AddLine(alley.Line);
            foreach (Lane lane in world.Lanes)
            {
                for (double s = 0; s <= lane.Length; s += 2)
                {
                    PathPose p = lane.Path.At(s);
                    lanes.Add(new Vec(p.X, p.Y));
                }
            }

            // Pieces, each on a line of the grid: which line, and how far along it. Two lots that share a line give the same pieces.
            var across = new Dictionary<long, SortedSet<int>>();
            var up = new Dictionary<long, SortedSet<int>>();
            var refused = new HashSet<long>();
            Action<double, double, double, double> piece = (x0, y0, x1, y1) =>
            {
                bool level = Math.Abs(y1 - y0) < 1e-6;
                // The line's own place in sixths of a square, and the piece's along it.
                long line = (long)Math.Round((level ? y0 : x0) / Piece);
                int along = (int)Math.Floor((level ? Math.Min(x0, x1) : Math.Min(y0, y1)) / Piece + 0.5);
                Dictionary<long, SortedSet<int>> set = level ? across : up;
                SortedSet<int> had;
                if (!set.TryGetValue(line, out had)) set[line] = had = new SortedSet<int>();
                // A neighbor may have asked for this very piece already, and had it or been refused it.
                long name = ((line * 2 + (level ? 0 : 1)) << 32) ^ (uint)along;
                if (had.Contains(along) || refused.Contains(name)) return;
                for (int k = 0; k <= 2; k++)
                {
                    var q = new Vec(x0 + (x1 - x0) * k / 2, y0 + (y1 - y0) * k / 2);
                    if (!drives.Near(q, OffDrive) && !lanes.Near(q, OffLane)) continue;
                    refused.Add(name);
                    return;
                }
                had.Add(along);
            };

            foreach (Lot lot in world.Lots)
            {
                if (lot.Kind != ZoneKind.Residential) continue;
                double ux, uy, wx, wy;
                Frame(lot, out ux, out uy, out wx, out wy);
                double half = lot.Size * Sq / 2, back = half + lot.Deep * Sq;
                // Up each side from the back corner as far as the back of the house, in whole pieces.
                double x0, y0, x1, y1;
                lot.Envelope(out x0, out y0, out x1, out y1);
                // How far behind the middle of its square the back of the building is (the back is away from the road).
                double house = Math.Max(Math.Max((x0 - lot.Middle.X) * -ux, (x1 - lot.Middle.X) * -ux), Math.Max((y0 - lot.Middle.Y) * -uy, (y1 - lot.Middle.Y) * -uy));
                int side = (int)Math.Floor((back - Math.Max(house, 0)) / Piece + 1e-6);
                Func<double, double, Vec> at = (a, b) => new Vec(lot.Middle.X + wx * a - ux * b, lot.Middle.Y + wy * a - uy * b);
                // Along the back.
                for (int k = 0; k < lot.Size * 6; k++)
                {
                    Vec a = at(-half + k * Piece, back), b = at(-half + (k + 1) * Piece, back);
                    piece(a.X, a.Y, b.X, b.Y);
                }
                foreach (int edge in new[] { -1, 1 })
                {
                    for (int k = 0; k < side; k++)
                    {
                        Vec a = at(edge * half, back - k * Piece), b = at(edge * half, back - (k + 1) * Piece);
                        piece(a.X, a.Y, b.X, b.Y);
                    }
                }
            }

            // Pieces end to end are one run.
            foreach (bool level in new[] { true, false })
            {
                Dictionary<long, SortedSet<int>> set = level ? across : up;
                var order = new List<long>(set.Keys);
                order.Sort();
                foreach (long line in order)
                {
                    int start = 0, last = 0;
                    bool open = false;
                    foreach (int along in set[line])
                    {
                        if (open && along == last + 1)
                        {
                            last = along;
                            continue;
                        }
                        if (open) runs.Add(Run(level, line, start, last));
                        start = last = along;
                        open = true;
                    }
                    if (open) runs.Add(Run(level, line, start, last));
                }
            }
            return runs;
        }

        private static Vec[] Run(bool level, long line, int start, int last)
        {
            double fixedAt = line * Piece, from = start * Piece, to = (last + 1) * Piece;
            return level ? new[] { new Vec(from, fixedAt), new Vec(to, fixedAt) } : new[] { new Vec(fixedAt, from), new Vec(fixedAt, to) };
        }
    }
}
