using System;

namespace Traffic.Sim
{
    /// <summary>
    /// How the traffic has been going lately along every lane, for the map of it that is laid
    /// over the roads: the player asked for "a traffic heat map overlay... where traffic is
    /// dense and congested from green being great to red being the worst". Each lane is cut
    /// into cells of about 12 m. A cell knows how held up the cars in it have been (Level: 0
    /// when they go as fast as they mean to, 1 when they stand), how lately anybody was in it
    /// at all (Seen), and whether a wreck is standing in it (Blocked). Keeping it throws no
    /// dice and changes nothing in the traffic.
    /// </summary>
    public sealed class Heat
    {
        /// <summary>About how long a cell is, meters.</summary>
        public const double Cell = 12;
        /// <summary>How quickly a cell takes on being held up, how slowly it forgets it, and how long a cell nobody is in goes on counting as having traffic: seconds.</summary>
        public const double Rise = 10, Fall = 25, Quiet = 45;

        /// <summary>For each lane, its first cell and how many it has.</summary>
        public readonly int[] First, Cells;
        public readonly float[] Level, Seen, Blocked;
        private readonly float[] sum;
        private readonly int[] count;
        private readonly bool[] wreck;
        private readonly double[] lengths;

        public Heat(World world)
        {
            int lanes = world.Lanes.Count, total = 0;
            First = new int[lanes];
            Cells = new int[lanes];
            lengths = new double[lanes];
            for (int i = 0; i < lanes; i++)
            {
                First[i] = total;
                lengths[i] = world.Lanes[i].Length;
                Cells[i] = Math.Max(1, (int)Math.Round(lengths[i] / Cell));
                total += Cells[i];
            }
            Level = new float[total];
            Seen = new float[total];
            Blocked = new float[total];
            sum = new float[total];
            count = new int[total];
            wreck = new bool[total];
        }

        /// <summary>Which cell a place on a lane is in.</summary>
        public int CellAt(int lane, double s)
        {
            int k = (int)(s / Math.Max(lengths[lane], 1e-6) * Cells[lane]);
            return First[lane] + Math.Max(0, Math.Min(Cells[lane] - 1, k));
        }

        /// <summary>
        /// A car is here now, having come so far along this lane since the last time, going this
        /// share of the speed it means to (1 freely, 0 standing); or it is a wreck. Every cell
        /// it came through counts: a fast car covers more than a cell between one time and the
        /// next, and the cells it skipped were left looking as if nobody used the road.
        /// </summary>
        public void Mark(int lane, double s, double came, double flow, bool crashed)
        {
            int cell = CellAt(lane, s);
            if (crashed)
            {
                wreck[cell] = true;
                return;
            }
            float f = (float)Math.Max(0, Math.Min(1, flow));
            for (int k = CellAt(lane, Math.Max(0, s - Math.Max(0, came))); k <= cell; k++)
            {
                sum[k] += f;
                count[k]++;
            }
        }

        /// <summary>Take what was marked since the last time into account, so many seconds on.</summary>
        public void Settle(double seconds)
        {
            float up = (float)(1 - Math.Exp(-seconds / Rise)), down = (float)(1 - Math.Exp(-seconds / Fall));
            float fade = (float)Math.Exp(-seconds / Quiet), clear = (float)Math.Exp(-seconds / 4);
            for (int i = 0; i < Level.Length; i++)
            {
                if (count[i] > 0)
                {
                    float to = 1 - sum[i] / count[i];
                    Level[i] += (to - Level[i]) * (to > Level[i] ? up : down);
                    Seen[i] = 1;
                }
                else
                {
                    // Nobody here: whatever it was, it is passing.
                    Level[i] -= Level[i] * down;
                    Seen[i] *= fade;
                }
                Blocked[i] = wreck[i] ? 1 : Blocked[i] * clear;
                sum[i] = 0;
                count[i] = 0;
                wreck[i] = false;
            }
        }

        /// <summary>The colors of the map, from going freely to standing still: green, lime, yellow, orange, red, and a dark red for the worst.</summary>
        public static readonly uint[] Ramp = { 0x2DBE4E, 0x9AD23B, 0xF4D21F, 0xF78C1E, 0xE23A2B, 0x7E1218 };
        /// <summary>How held up traffic is at each of those colors.</summary>
        public static readonly double[] RampAt = { 0, 0.22, 0.42, 0.6, 0.78, 1 };
        /// <summary>A road nobody has been along lately, and one a wreck is standing in.</summary>
        public const uint NoTraffic = 0x7C8FA3, Wreck = 0x9A45D6;

        /// <summary>The color for traffic so held up (0 to 1), as 0xRRGGBB.</summary>
        public static uint Shade(double level)
        {
            level = Math.Max(0, Math.Min(1, level));
            int i = 0;
            while (i < RampAt.Length - 2 && level > RampAt[i + 1]) i++;
            double t = (level - RampAt[i]) / (RampAt[i + 1] - RampAt[i]);
            return Mix(Ramp[i], Ramp[i + 1], t);
        }

        /// <summary>Between two colors.</summary>
        public static uint Mix(uint a, uint b, double t)
        {
            t = Math.Max(0, Math.Min(1, t));
            uint result = 0;
            for (int shift = 16; shift >= 0; shift -= 8)
            {
                double x = (a >> shift) & 255, y = (b >> shift) & 255;
                result |= (uint)Math.Round(x + (y - x) * t) << shift;
            }
            return result;
        }

        /// <summary>The color a cell is drawn in, and how solidly (0 to 1): by how held up it is, paler where nobody has been lately, and a wreck's own color where one stands.</summary>
        public uint ColorOf(int cell, out double solid)
        {
            double seen = Math.Sqrt(Seen[cell]);
            uint color = Mix(NoTraffic, Shade(Level[cell]), seen);
            color = Mix(color, Wreck, Blocked[cell]);
            solid = 0.45 + 0.4 * Math.Max(seen, Blocked[cell]);
            return color;
        }
    }
}
