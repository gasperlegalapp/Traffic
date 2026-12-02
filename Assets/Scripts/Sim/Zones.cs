using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Traffic.Sim
{
    /// <summary>What a square of ground is set aside for. The player's colors: residential red, commercial blue, industrial yellow.</summary>
    public enum ZoneKind
    {
        None,
        Residential,
        Commercial,
        Industrial,
    }

    /// <summary>A lot: a square piece of zoned ground with one building on it, one, two or three squares a side.</summary>
    public sealed class Lot
    {
        public ZoneKind Kind;
        /// <summary>Its square nearest the south-west, and how many squares it is across.</summary>
        public int I, J, Size;
        public Vec Middle;
        /// <summary>The way its building's front faces: toward the road that serves it, along the grid.</summary>
        public double Facing;
        /// <summary>A number of its own, the same every time, for choosing which building stands on it.</summary>
        public int Seed;
    }

    /// <summary>A zoned square that shows on the ground: no road lies over it. Built says a building stands on it.</summary>
    public struct ZonedSquare
    {
        public int I, J;
        public ZoneKind Kind;
        public bool Built;
    }

    /// <summary>
    /// Zones: the player paints squares of the grid as residential, commercial or industrial,
    /// and buildings stand on the squares a road can serve. It is the plan of the city builders
    /// of the 1990s, which the player asked for by name: one square grid for everything, zones
    /// as plain squares with no curves, buildings one, two or three squares a side, and a lot
    /// that only develops within three squares of a road.
    /// A square is 50 ft, the square of simple building; square (i, j) has its middle at
    /// (i, j) squares from the middle of the map, where the grid's lines cross, so a road laid
    /// along the grid runs down the middle of a row of squares and takes them up.
    /// </summary>
    public sealed partial class EditableMap
    {
        /// <summary>The side of a square, meters.</summary>
        public const double ZoneSquare = 50 / 3.28084;
        /// <summary>How many squares from a road a lot can still be served.</summary>
        public const int ZoneReach = 3;
        /// <summary>
        /// How much of its lot a building one unit across is given, by ZoneKind and by squares across: a house
        /// leaves a yard, a shop fills its lot. The kits' buildings are all one unit across; those made in code
        /// (Tools/BakeArt/made.py, which copies this table) can be wider, to take in a forecourt or a parking lot.
        /// </summary>
        public static readonly double[,] LotFill = { { 0, 0, 0, 0 }, { 0, 0.6, 0.62, 0.5 }, { 0, 0.78, 0.8, 0.52 }, { 0, 0.78, 0.8, 0.8 } };
        /// <summary>The most squares a side that can be painted at one go.</summary>
        public const int ZoneMost = 200;

        /// <summary>The squares that have been zoned, by ZoneKey.</summary>
        public Dictionary<long, ZoneKind> Zones = new Dictionary<long, ZoneKind>();

        public static long ZoneKey(int i, int j)
        {
            return ((long)i << 32) ^ (uint)j;
        }

        /// <summary>The square a point is in.</summary>
        public static void SquareAt(Vec p, out int i, out int j)
        {
            i = (int)Math.Round(p.X / ZoneSquare);
            j = (int)Math.Round(p.Y / ZoneSquare);
        }

        public static Vec SquareMiddle(int i, int j)
        {
            return new Vec(i * ZoneSquare, j * ZoneSquare);
        }

        public ZoneKind ZoneAt(int i, int j)
        {
            ZoneKind kind;
            return Zones.TryGetValue(ZoneKey(i, j), out kind) ? kind : ZoneKind.None;
        }

        /// <summary>
        /// Zone every square of a rectangle, given by two of its corners, or take its zoning away
        /// (ZoneKind.None). Squares outside the edge of the map are left alone. Returns how many
        /// squares changed.
        /// </summary>
        public int SetZone(int i0, int j0, int i1, int j1, ZoneKind kind)
        {
            int changed = 0;
            int iLo = Math.Min(i0, i1), iHi = Math.Min(Math.Max(i0, i1), Math.Min(i0, i1) + ZoneMost - 1);
            int jLo = Math.Min(j0, j1), jHi = Math.Min(Math.Max(j0, j1), Math.Min(j0, j1) + ZoneMost - 1);
            for (int i = iLo; i <= iHi; i++)
            {
                for (int j = jLo; j <= jHi; j++)
                {
                    Vec middle = SquareMiddle(i, j);
                    if (Bound > 0 && (Math.Abs(middle.X) > Bound - ZoneSquare / 2 + 0.01 || Math.Abs(middle.Y) > Bound - ZoneSquare / 2 + 0.01)) continue;
                    long key = ZoneKey(i, j);
                    if (ZoneAt(i, j) == kind) continue;
                    if (kind == ZoneKind.None) Zones.Remove(key);
                    else Zones[key] = kind;
                    changed++;
                }
            }
            return changed;
        }

        /// <summary>A road as the zones see it: its line, how wide it is, and whether buildings can front on it.</summary>
        private sealed class ZoneRoad
        {
            public Vec[] Line;
            public double Half;
            public bool Serves, Blocks;
            public double MinX, MinY, MaxX, MaxY;
        }

        private List<ZoneRoad> ZoneRoads()
        {
            var roads = new List<ZoneRoad>();
            foreach (EditSegment s in Segments)
            {
                var road = new ZoneRoad { Line = Trace(s), Half = s.Type.Width / 2 };
                // A highway is not a street to live on, and neither is a bridge or a tunnel. A tunnel leaves the ground above it free.
                road.Serves = s.Level == 0 && s.Type.Group != RoadType.Highway;
                road.Blocks = s.Level >= 0;
                road.MinX = road.MinY = double.MaxValue;
                road.MaxX = road.MaxY = double.MinValue;
                foreach (Vec v in road.Line)
                {
                    road.MinX = Math.Min(road.MinX, v.X);
                    road.MinY = Math.Min(road.MinY, v.Y);
                    road.MaxX = Math.Max(road.MaxX, v.X);
                    road.MaxY = Math.Max(road.MaxY, v.Y);
                }
                roads.Add(road);
            }
            return roads;
        }

        /// <summary>How far a point is from a line of points, and the nearest point on it.</summary>
        private static double Away(Vec[] line, Vec p, out Vec on)
        {
            double best = double.MaxValue;
            on = line[0];
            for (int k = 0; k + 1 < line.Length; k++)
            {
                Vec a = line[k], b = line[k + 1];
                double dx = b.X - a.X, dy = b.Y - a.Y, len2 = dx * dx + dy * dy;
                double t = len2 < 1e-12 ? 0 : Geo.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / len2, 0, 1);
                double qx = a.X + dx * t, qy = a.Y + dy * t, d = Geo.Hypot(p.X - qx, p.Y - qy);
                if (d >= best) continue;
                best = d;
                on = new Vec(qx, qy);
            }
            return best;
        }

        /// <summary>
        /// What a square can be used for: whether a road lies over it (or water), and whether a
        /// road near enough can serve it, with the way to that road.
        /// </summary>
        private void Survey(List<ZoneRoad> roads, int i, int j, out bool taken, out bool served, out double facing, out double away)
        {
            Vec middle = SquareMiddle(i, j);
            taken = InWaterAt(middle);
            served = false;
            facing = 0;
            away = double.MaxValue;
            double reach = (ZoneReach + 0.5) * ZoneSquare;
            foreach (ZoneRoad road in roads)
            {
                double pad = road.Half + reach;
                if (middle.X < road.MinX - pad || middle.X > road.MaxX + pad || middle.Y < road.MinY - pad || middle.Y > road.MaxY + pad) continue;
                Vec on;
                double d = Away(road.Line, middle, out on);
                // The pavement reaches well into the square: nothing can be built there.
                if (road.Blocks && d < road.Half + ZoneSquare * 0.35) taken = true;
                if (!road.Serves || d - road.Half > reach || d >= away) continue;
                away = d;
                served = true;
                // The front faces the road squarely, along the grid.
                facing = Math.Round(Math.Atan2(on.Y - middle.Y, on.X - middle.X) / (Math.PI / 2)) * (Math.PI / 2);
            }
        }

        private bool InWaterAt(Vec p)
        {
            foreach (Vec[] shape in Waters) if (Geo.Inside(p, shape)) return true;
            return false;
        }

        /// <summary>Whether a road lies over a square, so that nothing can be built on it.</summary>
        public bool RoadOn(int i, int j)
        {
            bool taken, served;
            double facing, away;
            Survey(ZoneRoads(), i, j, out taken, out served, out facing, out away);
            return taken;
        }

        private static int Mix(int i, int j, int salt)
        {
            unchecked
            {
                uint h = (uint)i * 73856093u ^ (uint)j * 19349663u ^ (uint)salt * 83492791u;
                h ^= h >> 13;
                h *= 0x5bd1e995u;
                h ^= h >> 15;
                return (int)(h & 0x7fffffff);
            }
        }

        /// <summary>
        /// Out of a thousand squares of each zone, how many start a big lot three squares across,
        /// and how many one of two, where there is room. A big lot covers nine squares or four, so
        /// these put about a tenth of residential ground, a third of commercial and nearly half
        /// of industrial under the largest buildings.
        /// </summary>
        private static readonly int[] ShareOfThree = { 0, 12, 35, 50 }, ShareOfTwo = { 0, 80, 110, 120 };

        /// <summary>
        /// The lots that the zoned squares make: every zoned square that no road lies over and
        /// that a street or an avenue comes within three squares of belongs to one. Where a
        /// whole block of squares of one zone is free, some blocks are one bigger lot, two or
        /// three squares across. Which ones is settled by where the block is, so the same
        /// squares always give the same lots, and zoning ground that is out of reach of these
        /// never rearranges them. (A block may start on any square: the three rows a street
        /// serves do not line up with any fixed pattern of threes.)
        /// </summary>
        public List<Lot> Lots()
        {
            return Lots(null);
        }

        /// <summary>The same, and every zoned square that shows on the ground with it, built on or not.</summary>
        public List<Lot> Lots(List<ZonedSquare> squares)
        {
            var lots = new List<Lot>();
            if (Zones.Count == 0) return lots;
            var open = new List<long>();
            List<ZoneRoad> roads = ZoneRoads();
            // The squares that can be built on: their zone, the way to their road and how far it is.
            var free = new Dictionary<long, double[]>();
            var kinds = new Dictionary<long, ZoneKind>();
            foreach (KeyValuePair<long, ZoneKind> zone in Zones)
            {
                int i = (int)(zone.Key >> 32), j = (int)(uint)(zone.Key & 0xffffffff);
                bool taken, served;
                double facing, away;
                Survey(roads, i, j, out taken, out served, out facing, out away);
                if (!taken) open.Add(zone.Key);
                if (taken || !served) continue;
                free[zone.Key] = new[] { facing, away };
                kinds[zone.Key] = zone.Value;
            }
            var keys = new List<long>(free.Keys);
            keys.Sort();
            var used = new HashSet<long>();
            foreach (int size in new[] { 3, 2, 1 })
            {
                foreach (long key in keys)
                {
                    if (used.Contains(key)) continue;
                    int i = (int)(key >> 32), j = (int)(uint)(key & 0xffffffff);
                    ZoneKind kind = kinds[key];
                    int oi = i, oj = j;
                    if (size > 1)
                    {
                        int share = size == 3 ? ShareOfThree[(int)kind] : ShareOfTwo[(int)kind];
                        if (Mix(oi, oj, size) % 1000 >= share) continue;
                    }
                    bool whole = true;
                    double nearest = double.MaxValue, facing = 0;
                    for (int a = 0; a < size && whole; a++)
                    {
                        for (int b = 0; b < size && whole; b++)
                        {
                            long k = ZoneKey(oi + a, oj + b);
                            ZoneKind there;
                            double[] f;
                            if (used.Contains(k) || !kinds.TryGetValue(k, out there) || there != kind || !free.TryGetValue(k, out f)) whole = false;
                            else if (f[1] < nearest)
                            {
                                nearest = f[1];
                                facing = f[0];
                            }
                        }
                    }
                    if (!whole) continue;
                    for (int a = 0; a < size; a++) for (int b = 0; b < size; b++) used.Add(ZoneKey(oi + a, oj + b));
                    lots.Add(new Lot
                    {
                        Kind = kind, I = oi, J = oj, Size = size, Facing = facing, Seed = Mix(oi, oj, size + 7),
                        Middle = new Vec((oi + (size - 1) / 2.0) * ZoneSquare, (oj + (size - 1) / 2.0) * ZoneSquare),
                    });
                }
            }
            if (squares != null)
            {
                open.Sort();
                foreach (long key in open) squares.Add(new ZonedSquare { I = (int)(key >> 32), J = (int)(uint)(key & 0xffffffff), Kind = Zones[key], Built = used.Contains(key) });
            }
            return lots;
        }

        /// <summary>The zoned squares as text, for saving: runs of squares along each row.</summary>
        private string ZonesText()
        {
            var keys = new List<long>(Zones.Keys);
            // By row, then along it.
            keys.Sort((x, y) =>
            {
                int jx = (int)(uint)(x & 0xffffffff), jy = (int)(uint)(y & 0xffffffff);
                return jx != jy ? jx.CompareTo(jy) : ((int)(x >> 32)).CompareTo((int)(y >> 32));
            });
            var sb = new StringBuilder();
            int at = 0;
            while (at < keys.Count)
            {
                int i = (int)(keys[at] >> 32), j = (int)(uint)(keys[at] & 0xffffffff), end = i;
                ZoneKind kind = Zones[keys[at]];
                while (at + 1 < keys.Count && (int)(uint)(keys[at + 1] & 0xffffffff) == j && (int)(keys[at + 1] >> 32) == end + 1 && Zones[keys[at + 1]] == kind)
                {
                    end++;
                    at++;
                }
                sb.Append((int)kind).Append(',').Append(j.ToString(CultureInfo.InvariantCulture)).Append(',').Append(i.ToString(CultureInfo.InvariantCulture)).Append(',').Append(end.ToString(CultureInfo.InvariantCulture)).Append(';');
                at++;
            }
            return sb.ToString();
        }

        private void ReadZones(string text)
        {
            foreach (string item in text.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] f = item.Split(',');
                int kind = int.Parse(f[0], CultureInfo.InvariantCulture), j = int.Parse(f[1], CultureInfo.InvariantCulture);
                int from = int.Parse(f[2], CultureInfo.InvariantCulture), to = int.Parse(f[3], CultureInfo.InvariantCulture);
                if (kind < 1 || kind > 3 || to - from > 100000) continue;
                for (int i = from; i <= to; i++) Zones[ZoneKey(i, j)] = (ZoneKind)kind;
            }
        }
    }
}
