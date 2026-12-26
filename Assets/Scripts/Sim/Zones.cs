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

    /// <summary>
    /// A lot: a piece of zoned ground with one building on it. The building stands on a square of
    /// ground one, two or three squares a side at the front, next to the road, and the lot may
    /// run back from there as yard (Deep), so that a house with two more zoned squares behind it
    /// is one lot of one by three and not three houses one behind another.
    /// </summary>
    public sealed class Lot
    {
        public ZoneKind Kind;
        /// <summary>The square its building stands on: its corner nearest the south-west, and how many squares it is across.</summary>
        public int I, J, Size;
        /// <summary>How many more rows of squares the lot has behind its building.</summary>
        public int Deep;
        /// <summary>
        /// How built up it is: 0 as it was first built (a house; a single shop; a shed), then 1
        /// (town houses, a low block of flats; a block with shops below; works) and 2 (flats, a
        /// tower; a tall block, a skyscraper; a plant with chimneys). A home is given the next as
        /// its people get about well, a business as people reach it (Simulation.Growth).
        /// </summary>
        public int Level;
        /// <summary>The middle of the square its building stands on.</summary>
        public Vec Middle;
        /// <summary>The way its building's front faces: toward the road that serves it, along the grid.</summary>
        public double Facing;
        /// <summary>A number of its own, the same every time, for choosing which building stands on it.</summary>
        public int Seed;
        /// <summary>Whether its front is open toward its road. False if another lot lies all along its front, as when homes are zoned behind a row of shops.</summary>
        public bool Fronts = true;
        /// <summary>
        /// The building the player picked for it: its place among the models of the lot's zone and
        /// size (see Footprints), or -1 where the lot's own number chooses. The player asked to
        /// "click it and pick from a menu or selection of options that fit that zone and size of
        /// zone". Picking one gives the lot that building's level. The lot still builds up as the
        /// traffic runs (the player asked for that: "keep growing even after i pick a building"),
        /// and what it builds up into is then the game's choice again, until the player picks at
        /// that level too: the pick only counts while the lot is at the level of the building picked.
        /// </summary>
        public int Model = -1;

        /// <summary>Whether the building standing on it now is one the player picked.</summary>
        public bool Picked => Model >= 0 && Model < Models(Kind, Size) && LevelOf(Kind, Size, Model) == Level;

        /// <summary>Where the models of a zone and a size of lot are kept in Footprints' tables.</summary>
        public static int Shelf(ZoneKind kind, int size)
        {
            return ((int)kind - 1) * 3 + Math.Max(1, Math.Min(size, 3)) - 1;
        }

        /// <summary>How many buildings there are to choose from for a zone and a size of lot.</summary>
        public static int Models(ZoneKind kind, int size)
        {
            return kind == ZoneKind.None ? 0 : Footprints.Levels[Shelf(kind, size)].Length;
        }

        /// <summary>The level of one of them: 0 what a lot starts as, 1 and 2 what it builds up into.</summary>
        public static int LevelOf(ZoneKind kind, int size, int model)
        {
            return Footprints.Levels[Shelf(kind, size)][model];
        }

        /// <summary>Which model stands on the lot at a level: the one picked for it, if that is of this level, or else the one its own number chooses.</summary>
        public int ModelAt(int level)
        {
            if (Model >= 0 && Model < Models(Kind, Size) && LevelOf(Kind, Size, Model) == level) return Model;
            return Footprints.Pick(Kind, Size, level, Seed);
        }

        /// <summary>The ground its building covers at a level, in the model's own units (see Footprints.All).</summary>
        public double[] FootprintAt(int level)
        {
            int pick = ModelAt(level);
            return pick < 0 ? Footprints.At(Kind, Size, level, Seed) : Footprints.All[Shelf(Kind, Size)][pick];
        }

        /// <summary>
        /// Where the building stands and how big it is next to what it would be, at each level it
        /// can have: null (the middle of its square, and 1) unless Driveways has moved it to make
        /// room for cars in front of it or beside it, or to keep it off a road that reaches over
        /// the edge of its square. Each level's building is placed for itself, since a block of
        /// flats covers more ground than the house it grew from.
        /// </summary>
        public Vec[] Stands;
        public double[] Scales;

        /// <summary>Where the building stands as the lot is now.</summary>
        public Vec Stand => StandAt(Level);
        public double Scale => ScaleAt(Level);

        public Vec StandAt(int level)
        {
            return Stands != null && level >= 0 && level < Stands.Length ? Stands[level] : Middle;
        }

        public double ScaleAt(int level)
        {
            return Scales != null && level >= 0 && level < Scales.Length ? Scales[level] : 1;
        }

        /// <summary>How big across the ground a building of one unit is on this lot.</summary>
        public double Unit => UnitAt(Level);

        public double UnitAt(int level)
        {
            return Size * EditableMap.ZoneSquare * EditableMap.LotFill[(int)Kind, Math.Max(1, Math.Min(Size, 3))] * ScaleAt(level);
        }

        /// <summary>The ground its building covers as it is now: two opposite corners.</summary>
        public void Building(out double x0, out double y0, out double x1, out double y1)
        {
            Building(Level, out x0, out y0, out x1, out y1);
        }

        /// <summary>The ground its building covers at one level.</summary>
        public void Building(int level, out double x0, out double y0, out double x1, out double y1)
        {
            double[] fp = FootprintAt(level);
            double unit = UnitAt(level);
            Vec stand = StandAt(level);
            int q = Quarter;
            double ux = q == 0 ? 1 : q == 2 ? -1 : 0, uy = q == 1 ? 1 : q == 3 ? -1 : 0, wx = -uy, wy = ux;
            x0 = y0 = double.MaxValue;
            x1 = y1 = double.MinValue;
            foreach (double t in new[] { fp[0], fp[1] })
            {
                foreach (double a in new[] { fp[2], fp[3] })
                {
                    double x = stand.X + (ux * t + wx * a) * unit, y = stand.Y + (uy * t + wy * a) * unit;
                    x0 = Math.Min(x0, x);
                    y0 = Math.Min(y0, y);
                    x1 = Math.Max(x1, x);
                    y1 = Math.Max(y1, y);
                }
            }
        }

        /// <summary>All the ground its building covers at any level it can reach: what is kept clear round it does not change when it grows.</summary>
        public void Envelope(out double x0, out double y0, out double x1, out double y1)
        {
            x0 = y0 = double.MaxValue;
            x1 = y1 = double.MinValue;
            for (int level = 0; level <= Footprints.Highest(Kind, Size); level++)
            {
                double a0, b0, a1, b1;
                Building(level, out a0, out b0, out a1, out b1);
                x0 = Math.Min(x0, a0);
                y0 = Math.Min(y0, b0);
                x1 = Math.Max(x1, a1);
                y1 = Math.Max(y1, b1);
            }
        }

        /// <summary>The way it faces as a quarter turn: 0 east, 1 north, 2 west, 3 south.</summary>
        public int Quarter => (((int)Math.Round(Facing / (Math.PI / 2))) % 4 + 4) % 4;

        /// <summary>All of its squares, yard included: from square (i0, j0) to square (i1, j1).</summary>
        public void Squares(out int i0, out int j0, out int i1, out int j1)
        {
            i0 = I;
            j0 = J;
            i1 = I + Size - 1;
            j1 = J + Size - 1;
            switch (Quarter)
            {
                case 0: i0 -= Deep; break;
                case 1: j0 -= Deep; break;
                case 2: i1 += Deep; break;
                default: j1 += Deep; break;
            }
        }

        /// <summary>The ground it takes up, yard included, in meters: two opposite corners.</summary>
        public void Ground(out Vec low, out Vec high)
        {
            int i0, j0, i1, j1;
            Squares(out i0, out j0, out i1, out j1);
            low = new Vec((i0 - 0.5) * EditableMap.ZoneSquare, (j0 - 0.5) * EditableMap.ZoneSquare);
            high = new Vec((i1 + 0.5) * EditableMap.ZoneSquare, (j1 + 0.5) * EditableMap.ZoneSquare);
        }

        public Lot Copy()
        {
            return (Lot)MemberwiseClone();
        }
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
    /// What is built stays built (Built): zoning another square or laying another road leaves
    /// every building that is still on good ground exactly as it was.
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
        /// <summary>
        /// The lots that have been built on, saved with the drawing. Lots() keeps each for as long
        /// as its ground is still zoned for it, clear of roads and served the way it faces, and adds
        /// lots only on ground that has none. The player found that placing one zone changed the
        /// buildings in the others; with this, nothing that stands is ever rearranged.
        /// </summary>
        public List<Lot> Built = new List<Lot>();
        /// <summary>The most rows of squares a lot runs back from its road, building and yard together.</summary>
        public const int LotDeepest = 4;
        /// <summary>How far, in meters, a road's pavement may reach over the edge of a square that is still built on: a wide avenue along the grid covers a meter and a half of the row beside it.</summary>
        public const double ZoneOverlap = 1.6;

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

        /// <summary>How far a line of points is from a box (0 if it touches or crosses it).</summary>
        private static double AwayFromBox(Vec[] line, double x0, double y0, double x1, double y1)
        {
            double best = double.MaxValue;
            for (int k = 0; k + 1 < line.Length; k++)
            {
                Vec a = line[k], b = line[k + 1];
                // Does this piece of the line pass through the box? (Cut it down to the part inside, one side at a time.)
                double t0 = 0, t1 = 1, dx = b.X - a.X, dy = b.Y - a.Y;
                bool through = true;
                double[] p = { -dx, dx, -dy, dy }, q = { a.X - x0, x1 - a.X, a.Y - y0, y1 - a.Y };
                for (int e = 0; e < 4 && through; e++)
                {
                    if (Math.Abs(p[e]) < 1e-12)
                    {
                        if (q[e] < 0) through = false;
                        continue;
                    }
                    double t = q[e] / p[e];
                    if (p[e] < 0) t0 = Math.Max(t0, t);
                    else t1 = Math.Min(t1, t);
                    if (t0 > t1) through = false;
                }
                if (through) return 0;
                // If not, the nearest they come is at an end of the piece or a corner of the box.
                foreach (Vec end in new[] { a, b })
                {
                    double ex = Math.Max(Math.Max(x0 - end.X, 0), end.X - x1), ey = Math.Max(Math.Max(y0 - end.Y, 0), end.Y - y1);
                    best = Math.Min(best, Geo.Hypot(ex, ey));
                }
                double len2 = dx * dx + dy * dy;
                for (int c = 0; c < 4; c++)
                {
                    double cx = (c & 1) == 0 ? x0 : x1, cy = (c & 2) == 0 ? y0 : y1;
                    double t = len2 < 1e-12 ? 0 : Geo.Clamp(((cx - a.X) * dx + (cy - a.Y) * dy) / len2, 0, 1);
                    best = Math.Min(best, Geo.Hypot(cx - (a.X + dx * t), cy - (a.Y + dy * t)));
                }
            }
            return best;
        }

        /// <summary>
        /// What a square can be used for: whether a road lies over it (or water), and whether a
        /// road near enough can serve it, with the way to the nearest such road (as a quarter
        /// turn: 0 east, 1 north, 2 west, 3 south) and every way one lies (ways: a bit for each).
        /// A road lies over a square if its pavement reaches more than ZoneOverlap into it
        /// anywhere, a corner included. (It was judged from the middle of the square alone, and a
        /// curve or a slanted road cut the corner off a lot and the building on it: the player
        /// sent a picture of shops standing in a bend.)
        /// </summary>
        private void Survey(List<ZoneRoad> roads, int i, int j, out bool taken, out bool served, out int facing, out double away, out int ways)
        {
            Vec middle = SquareMiddle(i, j);
            taken = InWaterAt(middle);
            served = false;
            facing = 0;
            ways = 0;
            away = double.MaxValue;
            double reach = (ZoneReach + 0.5) * ZoneSquare, h = ZoneSquare / 2;
            foreach (ZoneRoad road in roads)
            {
                double pad = road.Half + reach;
                if (middle.X < road.MinX - pad || middle.X > road.MaxX + pad || middle.Y < road.MinY - pad || middle.Y > road.MaxY + pad) continue;
                Vec on;
                double d = Away(road.Line, middle, out on);
                if (road.Blocks && !taken && d < road.Half + ZoneSquare * 0.75
                    && AwayFromBox(road.Line, middle.X - h, middle.Y - h, middle.X + h, middle.Y + h) < road.Half - ZoneOverlap) taken = true;
                if (!road.Serves || d - road.Half > reach) continue;
                // The front faces the road squarely, along the grid.
                int toward = (((int)Math.Round(Math.Atan2(on.Y - middle.Y, on.X - middle.X) / (Math.PI / 2))) % 4 + 4) % 4;
                ways |= 1 << toward;
                if (d >= away) continue;
                away = d;
                served = true;
                facing = toward;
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
            int facing, ways;
            double away;
            Survey(ZoneRoads(), i, j, out taken, out served, out facing, out away, out ways);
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
        /// Out of a thousand squares at the front of each zone, how many start a big lot whose
        /// building is three squares across, and how many one of two, where there is room. They
        /// put about a tenth of residential ground, a third of commercial and nearly half of
        /// industrial under the largest buildings.
        /// </summary>
        private static readonly int[] ShareOfThree = { 0, 36, 105, 150 }, ShareOfTwo = { 0, 160, 220, 240 };

        private static readonly int[] AheadX = { 1, 0, -1, 0 }, AheadY = { 0, 1, 0, -1 };

        /// <summary>A square that can be built on: its zone, the way to its nearest road, and every way a road lies.</summary>
        private struct Plot
        {
            public ZoneKind Kind;
            public int Facing, Ways;
        }

        /// <summary>
        /// The lots that the zoned squares make: every zoned square that no road lies over and
        /// that a street or an avenue comes within three squares of belongs to one.
        /// What is built stays (Built): a lot is kept while the ground its building stands on is
        /// still zoned for it and clear, and a road still serves it the way it faces. Ground
        /// with no lot yet is then divided up from the road back. The squares next to the road
        /// are the fronts; a few of them, settled by where they are, start a lot with a building
        /// two or three squares across, where a block that size is free, and each of the rest
        /// starts a lot one square wide. Every lot then takes the zoned squares behind it as
        /// yard, as far back as the zone and the road's reach go. The player asked for that: two
        /// homes zoned one behind the other were two houses, the back one with a driveway squeezed
        /// past the front one, and "it should be a longer, like a 1x2 kind of zone thing, or
        /// 1x3... that has to become like one unit". A square zoned in front of a building
        /// brings it forward to the road.
        /// This changes Built, which is saved with the drawing.
        /// </summary>
        public List<Lot> Lots()
        {
            return Lots(null);
        }

        /// <summary>The same, and every zoned square that shows on the ground with it, built on or not.</summary>
        public List<Lot> Lots(List<ZonedSquare> squares)
        {
            var lots = new List<Lot>();
            if (Zones.Count == 0)
            {
                Built.Clear();
                return lots;
            }
            var open = new List<long>();
            List<ZoneRoad> roads = ZoneRoads();
            // The squares that can be built on.
            var free = new Dictionary<long, Plot>();
            foreach (KeyValuePair<long, ZoneKind> zone in Zones)
            {
                int i = (int)(zone.Key >> 32), j = (int)(uint)(zone.Key & 0xffffffff);
                bool taken, served;
                int facing, ways;
                double away;
                Survey(roads, i, j, out taken, out served, out facing, out away, out ways);
                if (!taken) open.Add(zone.Key);
                if (taken || !served) continue;
                free[zone.Key] = new Plot { Kind = zone.Value, Facing = facing, Ways = ways };
            }
            var owner = new Dictionary<long, Lot>();

            // What is built stays, where the ground under the building is still good and its road is still there.
            var kept = new List<Lot>();
            foreach (Lot lot in Built)
            {
                if (lot.Size < 1 || lot.Size > 3) continue;
                int q = lot.Quarter;
                bool good = true, served = false;
                for (int a = 0; a < lot.Size && good; a++)
                {
                    for (int b = 0; b < lot.Size && good; b++)
                    {
                        long k = ZoneKey(lot.I + a, lot.J + b);
                        Plot plot;
                        if (owner.ContainsKey(k) || !free.TryGetValue(k, out plot) || plot.Kind != lot.Kind) good = false;
                        else if ((plot.Ways >> q & 1) != 0) served = true;
                    }
                }
                if (!good || !served) continue;
                for (int a = 0; a < lot.Size; a++) for (int b = 0; b < lot.Size; b++) owner[ZoneKey(lot.I + a, lot.J + b)] = lot;
                kept.Add(lot);
            }
            // Each keeps as much of its yard as is still good, from the building back.
            foreach (Lot lot in kept)
            {
                int had = Math.Min(lot.Deep, LotDeepest - lot.Size);
                lot.Deep = 0;
                while (lot.Deep < had && TakeRow(lot, free, owner, false)) { }
            }
            // A building with ground of its own kind newly zoned all along its front, toward the road, gives way: the lot
            // is made again from the road back.
            for (int n = kept.Count - 1; n >= 0; n--)
            {
                Lot lot = kept[n];
                int q = lot.Quarter;
                bool behind = true;
                foreach (long k in Row(lot, -1))
                {
                    Plot plot;
                    if (owner.ContainsKey(k) || !free.TryGetValue(k, out plot) || plot.Kind != lot.Kind || plot.Facing != q) behind = false;
                }
                if (!behind) continue;
                int i0, j0, i1, j1;
                lot.Squares(out i0, out j0, out i1, out j1);
                for (int i = i0; i <= i1; i++) for (int j = j0; j <= j1; j++) owner.Remove(ZoneKey(i, j));
                kept.RemoveAt(n);
            }
            // And takes in ground newly zoned behind it.
            foreach (Lot lot in kept) while (lot.Size + lot.Deep < LotDeepest && TakeRow(lot, free, owner, true)) { }

            // New lots, on the ground that has none.
            var keys = new List<long>(free.Keys);
            keys.Sort();
            for (int round = 0; ; round++)
            {
                // The fronts: squares with nothing ahead of them, toward their road, that they could be the yard of.
                var fronts = new List<long>();
                var isFront = new HashSet<long>();
                foreach (long key in keys)
                {
                    if (owner.ContainsKey(key)) continue;
                    Plot plot = free[key], ahead;
                    int i = (int)(key >> 32), j = (int)(uint)(key & 0xffffffff);
                    long next = ZoneKey(i + AheadX[plot.Facing], j + AheadY[plot.Facing]);
                    if (!owner.ContainsKey(next) && free.TryGetValue(next, out ahead) && ahead.Kind == plot.Kind && ahead.Facing == plot.Facing) continue;
                    fronts.Add(key);
                    isFront.Add(key);
                }
                if (fronts.Count == 0) break;
                var made = new List<Lot>();
                foreach (int size in new[] { 3, 2, 1 })
                {
                    // Ground left over behind other lots (the rounds after the first) only makes small ones.
                    if (round > 0 && size > 1) continue;
                    foreach (long key in fronts)
                    {
                        if (owner.ContainsKey(key)) continue;
                        Plot plot = free[key];
                        int i = (int)(key >> 32), j = (int)(uint)(key & 0xffffffff), q = plot.Facing;
                        if (size > 1 && Mix(i, j, size) % 1000 >= (size == 3 ? ShareOfThree[(int)plot.Kind] : ShareOfTwo[(int)plot.Kind])) continue;
                        // A block that size, with this square at one end of its front: along the road one way, and back from it.
                        int alongX = AheadX[q] == 0 ? 1 : 0, alongY = 1 - alongX;
                        bool whole = true;
                        for (int a = 0; a < size && whole; a++)
                        {
                            for (int b = 0; b < size && whole; b++)
                            {
                                long k = ZoneKey(i + a * alongX - b * AheadX[q], j + a * alongY - b * AheadY[q]);
                                Plot there;
                                if (owner.ContainsKey(k) || !free.TryGetValue(k, out there) || there.Kind != plot.Kind || there.Facing != q) whole = false;
                                else if (b == 0 && !isFront.Contains(k)) whole = false;
                            }
                        }
                        if (!whole) continue;
                        int oi = i + Math.Min(0, -(size - 1) * AheadX[q]), oj = j + Math.Min(0, -(size - 1) * AheadY[q]);
                        var lot = new Lot { Kind = plot.Kind, I = oi, J = oj, Size = size, Facing = q * (Math.PI / 2) };
                        for (int a = 0; a < size; a++) for (int b = 0; b < size; b++) owner[ZoneKey(oi + a, oj + b)] = lot;
                        made.Add(lot);
                    }
                }
                foreach (Lot lot in made) while (lot.Size + lot.Deep < LotDeepest && TakeRow(lot, free, owner, true)) { }
                kept.AddRange(made);
                // What is left now lies behind a lot that could not take it: a wide lot whose back row partly looks to
                // another road, as it does toward the corner of a block. Any lot that ends beside such ground takes it as
                // yard, whichever road it looks to, sooner than a building go up there with another in front of it.
                kept.Sort((x, y) => ZoneKey(x.I, x.J).CompareTo(ZoneKey(y.I, y.J)));
                foreach (Lot lot in kept) while (lot.Size + lot.Deep < LotDeepest && TakeRow(lot, free, owner, false)) { }
            }

            kept.Sort((x, y) => ZoneKey(x.I, x.J).CompareTo(ZoneKey(y.I, y.J)));
            Built.Clear();
            foreach (Lot lot in kept)
            {
                // Facing is kept as one of four exact values, so that it reads back from the save as it was.
                int q = lot.Quarter;
                lot.Facing = q == 3 ? -Math.PI / 2 : q * (Math.PI / 2);
                lot.Seed = Mix(lot.I, lot.J, lot.Size + 7);
                lot.Middle = new Vec((lot.I + (lot.Size - 1) / 2.0) * ZoneSquare, (lot.J + (lot.Size - 1) / 2.0) * ZoneSquare);
                lot.Stands = null;
                lot.Scales = null;
                lot.Fronts = false;
                foreach (long k in Row(lot, -1)) if (!owner.ContainsKey(k)) lot.Fronts = true;
                Built.Add(lot);
                // The world is given copies: a lot that changes later must not change under a world already built.
                lots.Add(lot.Copy());
            }
            if (squares != null)
            {
                open.Sort();
                foreach (long key in open) squares.Add(new ZonedSquare { I = (int)(key >> 32), J = (int)(uint)(key & 0xffffffff), Kind = Zones[key], Built = owner.ContainsKey(key) });
            }
            return lots;
        }

        /// <summary>The squares of one row of a lot: row 0 is the front of its building, counting back from the road; -1 is the row ahead of it.</summary>
        private static List<long> Row(Lot lot, int row)
        {
            int q = lot.Quarter;
            var list = new List<long>();
            for (int a = 0; a < lot.Size; a++)
            {
                // The front row of the building's square is its edge on the side it faces.
                int i = lot.I, j = lot.J;
                if (AheadX[q] == 0) i += a;
                else j += a;
                if (q == 0) i += lot.Size - 1;
                else if (q == 1) j += lot.Size - 1;
                list.Add(ZoneKey(i - row * AheadX[q], j - row * AheadY[q]));
            }
            return list;
        }

        /// <summary>
        /// Give a lot one more row of yard behind it, if every square of that row is free, zoned
        /// as the lot is and belongs to no lot. A row it did not have before must also look to
        /// the same road as the lot does: ground nearer another road fronts on that one.
        /// </summary>
        private static bool TakeRow(Lot lot, Dictionary<long, Plot> free, Dictionary<long, Lot> owner, bool fresh)
        {
            List<long> row = Row(lot, lot.Size + lot.Deep);
            int q = lot.Quarter;
            foreach (long k in row)
            {
                Plot plot;
                if (owner.ContainsKey(k) || !free.TryGetValue(k, out plot) || plot.Kind != lot.Kind) return false;
                if (fresh && plot.Facing != q) return false;
            }
            foreach (long k in row) owner[k] = lot;
            lot.Deep++;
            return true;
        }

        /// <summary>
        /// Say how built up the lot whose building stands on a square has become (see Lot.Level):
        /// the simulation grows a home while the traffic runs, and the game records it here so
        /// that it is saved with the drawing and is still so when the roads are next built. False
        /// if no building stands there.
        /// </summary>
        public bool SetLevel(int i, int j, int level)
        {
            foreach (Lot lot in Built)
            {
                if (lot.I != i || lot.J != j) continue;
                lot.Level = Math.Max(0, Math.Min(level, Footprints.Highest(lot.Kind, lot.Size)));
                return true;
            }
            return false;
        }

        /// <summary>
        /// The lot whose ground takes in a square, building or yard, or null. It looks in Built,
        /// which Lots() brings up to date: the game calls that after every change to the map.
        /// </summary>
        public Lot LotOn(int i, int j)
        {
            foreach (Lot lot in Built)
            {
                int i0, j0, i1, j1;
                lot.Squares(out i0, out j0, out i1, out j1);
                // (Not one whose zoning has been taken away or painted over since the lots were last worked out.)
                if (i >= i0 && i <= i1 && j >= j0 && j <= j1 && ZoneAt(lot.I, lot.J) == lot.Kind && ZoneAt(i, j) == lot.Kind) return lot;
            }
            return null;
        }

        /// <summary>
        /// Pick the building that stands on the lot whose building is on a square: one of the
        /// models of its zone and size, by its place among them, which also gives the lot that
        /// model's level; or -1 to hand the choice back to the lot's own number, at the level it
        /// has. False if that changes nothing, no building stands there or there is no such model.
        /// </summary>
        public bool SetModel(int i, int j, int model)
        {
            foreach (Lot lot in Built)
            {
                if (lot.I != i || lot.J != j) continue;
                if (model >= Lot.Models(lot.Kind, lot.Size)) return false;
                if (model < 0)
                {
                    // (One picked for a level the lot has since built up past is forgotten too, but that changes nothing to see.)
                    bool was = lot.Picked;
                    lot.Model = -1;
                    return was;
                }
                if (lot.Model == model && lot.Picked) return false;
                lot.Model = model;
                lot.Level = Lot.LevelOf(lot.Kind, lot.Size, model);
                return true;
            }
            return false;
        }

        /// <summary>
        /// Take the zoning away from under the lot that takes in a square, building and yard, or
        /// from the square alone where no building stands on it. Returns how many squares changed.
        /// </summary>
        public int ClearZone(int i, int j)
        {
            Lot lot = LotOn(i, j);
            if (lot == null) return SetZone(i, j, i, j, ZoneKind.None);
            int i0, j0, i1, j1;
            lot.Squares(out i0, out j0, out i1, out j1);
            Built.Remove(lot);
            return SetZone(i0, j0, i1, j1, ZoneKind.None);
        }

        /// <summary>The lots that are built, as text, for saving: zone, square, size, yard, the way each faces, how built up it is, and the building picked for it.</summary>
        private string LotsText()
        {
            var sb = new StringBuilder();
            foreach (Lot lot in Built)
            {
                sb.Append((int)lot.Kind).Append(',').Append(lot.I.ToString(CultureInfo.InvariantCulture)).Append(',').Append(lot.J.ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(lot.Size).Append(',').Append(lot.Deep).Append(',').Append(lot.Quarter);
                // How built up it is, where it has grown, and the building the player picked, where they did: a drawing
                // whose lots have neither saves as it did.
                if (lot.Level > 0 || lot.Model >= 0) sb.Append(',').Append(lot.Level);
                if (lot.Model >= 0) sb.Append(',').Append(lot.Model);
                sb.Append(';');
            }
            return sb.ToString();
        }

        private void ReadLots(string text)
        {
            foreach (string item in text.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] f = item.Split(',');
                if (f.Length < 6) continue;
                int kind = int.Parse(f[0], CultureInfo.InvariantCulture), size = int.Parse(f[3], CultureInfo.InvariantCulture), deep = int.Parse(f[4], CultureInfo.InvariantCulture), q = int.Parse(f[5], CultureInfo.InvariantCulture);
                if (kind < 1 || kind > 3 || size < 1 || size > 3 || deep < 0 || deep > LotDeepest || q < 0 || q > 3) continue;
                int level = f.Length > 6 ? Math.Max(0, Math.Min(int.Parse(f[6], CultureInfo.InvariantCulture), Footprints.Highest((ZoneKind)kind, size))) : 0;
                int model = f.Length > 7 ? int.Parse(f[7], CultureInfo.InvariantCulture) : -1;
                // (The level is the lot's own: it may have built up past the building that was picked for it.)
                if (model < 0 || model >= Lot.Models((ZoneKind)kind, size)) model = -1;
                Built.Add(new Lot { Kind = (ZoneKind)kind, I = int.Parse(f[1], CultureInfo.InvariantCulture), J = int.Parse(f[2], CultureInfo.InvariantCulture), Size = size, Deep = deep, Level = level, Model = model, Facing = q == 3 ? -Math.PI / 2 : q * (Math.PI / 2) });
            }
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
