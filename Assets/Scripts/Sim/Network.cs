using System;
using System.Collections.Generic;

namespace Traffic.Sim
{
    public enum Turn
    {
        Left = 0,
        Straight = 1,
        Right = 2,
        UTurn = 3,
    }

    public enum LaneKind
    {
        Road,
        Connector,
    }

    /// <summary>Where two paths through an intersection come too close to share.</summary>
    public sealed class Conflict
    {
        /// <summary>Lane id of the other connector.</summary>
        public int Foe;
        /// <summary>Shared stretch, measured along this connector.</summary>
        public double SIn, SOut;
        /// <summary>The same stretch, measured along the other connector.</summary>
        public double FoeIn, FoeOut;

        private Dictionary<int, double> roomyIn;

        /// <summary>
        /// Where along this connector its line first comes within a given distance of the other
        /// connector's: SIn for the distance the shared stretch is measured with, and sooner for
        /// more, which is what a wide vehicle waiting for another has to keep. Worked out the
        /// first time it is asked for each distance (to 5 cm) and kept.
        /// </summary>
        public double InAt(LanePath mine, LanePath theirs, double room)
        {
            int key = (int)Math.Round(room * 20);
            if (roomyIn == null) roomyIn = new Dictionary<int, double>();
            double at;
            if (roomyIn.TryGetValue(key, out at)) return at;
            at = SIn;
            for (double s = 0; s < SIn; s += 0.25)
            {
                PathPose p = mine.At(s);
                if (theirs.Project(p.X, p.Y).D >= room) continue;
                at = s;
                break;
            }
            roomyIn[key] = at;
            return at;
        }
    }

    public struct Sibling
    {
        public int Id;
        public double SDiverge;
    }

    public sealed class Lane
    {
        public const int Turns = 4;

        public int Id;
        public LaneKind Kind;
        public LanePath Path;
        public double Length;
        /// <summary>Meters per second.</summary>
        public double SpeedLimit;
        /// <summary>Sideways position on its road: 0 is next to the centerline, counting up to the right.</summary>
        public int Slot;
        /// <summary>For a lane of a road: which road it belongs to (the same number for both directions), and how many lanes that road has in all. -1 and 0 for a path through an intersection.</summary>
        public int Road = -1, RoadLanes;
        /// <summary>Its road has ground down the middle, between the two ways (a median): nobody turns across it except at an intersection.</summary>
        public bool Divided;
        /// <summary>Its road has a lane for turning down the middle, between the two ways: paved, and nobody's to drive along.</summary>
        public bool Middle;
        /// <summary>Neighbor lanes going the same way. A lane can have several along its length.</summary>
        public List<int> Lefts = new List<int>();
        public List<int> Rights = new List<int>();
        /// <summary>Lanes that feed into the start of this one.</summary>
        public List<int> Preds = new List<int>();

        /// <summary>The intersection this road lane is heading for, and the arm it arrives on.</summary>
        public int ApproachNode = -1;
        public int ApproachArm = -1;
        /// <summary>Turns that can be made from some lane of this approach, indexed by Turn.</summary>
        public bool[] ApproachTurns;
        /// <summary>For each turn, which way to change lanes to reach a lane that allows it (-1 left, 1 right, 0 here or impossible).</summary>
        public int[] TurnSide = new int[Turns];
        /// <summary>For a lane that ends before the intersection: the side to merge to (-1 left, 1 right).</summary>
        public int MergeSide;

        /// <summary>Height of the middle of the lane above the ground: more than 0 on a bridge, less in a tunnel, 0 on the ground.</summary>
        public double Peak;
        /// <summary>How far from each end the lane takes to reach that height. 0 means the first third of its length.</summary>
        public double Ramp;

        /// <summary>Height above the ground at a distance along the lane. Negative in a tunnel.</summary>
        public double HeightAt(double s)
        {
            return Peak == 0 ? 0 : Peak * Geo.Rise(s, Length, Ramp);
        }

        /// <summary>The lane runs off the edge of the map: vehicles that reach its end leave.</summary>
        public bool IsExit;
        /// <summary>The lane comes in from the edge of the map: new vehicles appear at its start.</summary>
        public bool IsEntry;

        /// <summary>The intersection a lane belongs to: set for road lanes that reach a stop line, and for connectors.</summary>
        public int Node = -1;
        /// <summary>Road lanes that reach the stop line: which arm of the intersection.</summary>
        public int Arm = -1;
        /// <summary>Turns allowed from the end of this lane, indexed by Turn; -1 where not allowed. Null if the lane ends before the intersection.</summary>
        public int[] Connectors;

        // Connector lanes (paths through the intersection).
        public int From = -1;
        public int Next = -1;
        public Turn Turn;
        public int FromArm = -1;
        /// <summary>
        /// For a path through a junction with no light or signs: it ends in the same lane as
        /// another path that runs straighter, so whoever is on it gives way to traffic on that one.
        /// </summary>
        public bool GiveWay;
        public List<Conflict> Conflicts;
        /// <summary>Connectors that start from the same lane, and where they split apart.</summary>
        public List<Sibling> Siblings;

        public bool Allows(Turn turn)
        {
            return Connectors != null && Connectors[(int)turn] >= 0;
        }

        /// <summary>The connector for a turn, falling back to whatever this lane allows.</summary>
        public int ConnectorFor(Turn turn)
        {
            if (Connectors[(int)turn] >= 0) return Connectors[(int)turn];
            if (Connectors[(int)Turn.Straight] >= 0) return Connectors[(int)Turn.Straight];
            if (Connectors[(int)Turn.Left] >= 0) return Connectors[(int)Turn.Left];
            if (Connectors[(int)Turn.Right] >= 0) return Connectors[(int)Turn.Right];
            return Connectors[(int)Turn.UTurn];
        }

        public Conflict ConflictWith(int otherId)
        {
            if (Conflicts == null) return null;
            foreach (var c in Conflicts) if (c.Foe == otherId) return c;
            return null;
        }
    }

    /// <summary>One road arriving at (and leaving) an intersection.</summary>
    /// <summary>A sign facing the traffic that arrives at an intersection along one road.</summary>
    public enum Sign
    {
        None,
        /// <summary>Stop at the line, then go when nothing is in the intersection or close enough to be a danger.</summary>
        Stop,
        /// <summary>Slow down, and stop only if something is in the intersection or close enough to be a danger.</summary>
        Yield,
    }

    public sealed class Approach
    {
        public int Node;
        public int Arm;
        /// <summary>The sign this road's traffic meets as it arrives, where the intersection is run by signs.</summary>
        public Sign Sign;
        /// <summary>A sign here forbids turning on a red light: no right on red, and no left on red between one-way streets (Ohio Revised Code 4511.13(C)(4)).</summary>
        public bool NoTurnOnRed;
        /// <summary>Direction pointing away from the intersection along this road, radians.</summary>
        public double Angle;
        /// <summary>0 for the north-south street, 1 for east-west. Opposite arms share a street and a green.</summary>
        public int Street;
        /// <summary>Lanes arriving at the stop line and lanes leaving, each left to right.</summary>
        public List<int> Inbound = new List<int>();
        public List<int> Outbound = new List<int>();
        public bool AllowUTurn;
        /// <summary>Which road this is the end of, by the order the roads were added to the builder.</summary>
        public int Road;
        /// <summary>Heading of arriving traffic, and a roadside spot for the signal or stop sign.</summary>
        public double H;
        public Vec Post;
        /// <summary>
        /// Where the paint sits as this road meets the intersection, measured to the right of
        /// the road's centerline in the direction of travel: the yellow-line side and the
        /// outer edge, for the arriving lanes and for the leaving lanes.
        /// </summary>
        public double InLeft, InRight, OutLeft, OutRight;
        /// <summary>How far this road's centerline is moved sideways where it meets the node, toward the clockwise side looking outward. Used to hang a ramp off the edge of a highway.</summary>
        public double Shift;
        /// <summary>Where the road's own line meets the junction: the middle of the road at its stop line, which a shift moves to one side of the node.</summary>
        public Vec Mouth;
        /// <summary>How far the pavement reaches either side of the road's line where it meets the intersection: to the right and to the left, looking away from it.</summary>
        public double EdgeCw, EdgeCcw;
        /// <summary>How far the innermost lane's left edge is from the road's centerline: half a median, or negative on a one-way road centered on its line.</summary>
        public double Inner;
    }

    public sealed class Node
    {
        public int Id;
        public Vec Pos;
        /// <summary>A name for a place at the edge of the map that traffic comes from or goes to. Null for most nodes.</summary>
        public string Name;
        /// <summary>Distance from the center to the stop lines.</summary>
        public double Radius;
        public List<Approach> Arms = new List<Approach>();
        public JunctionMode DefaultMode;
        /// <summary>Outline of the pavement inside the intersection.</summary>
        public List<Vec> Box = new List<Vec>();
        /// <summary>A point inside that outline from which the whole of it can be seen: where the roads meet, or, at a bend, the middle of the bend.</summary>
        public Vec Hub;
        /// <summary>The edge of the pavement round each corner, from one road to the next, with the pavement on its left.</summary>
        public List<Vec[]> Corners = new List<Vec[]>();

        /// <summary>
        /// A real intersection with a light or stop signs, as opposed to a bend, a place where a
        /// ramp leaves or joins a highway, or the edge of the map.
        /// </summary>
        public bool Controlled => Arms.Count > 2 && DefaultMode != JunctionMode.Free;

        /// <summary>The edge of the map: vehicles leave here and new ones arrive.</summary>
        public bool Terminal => Arms.Count == 1 && !DeadEnd;
        /// <summary>A road that simply stops: traffic that drives in turns round across the road and comes back out. Its Box is the last of the pavement, whose far side (the second and third corners) is the end of the road.</summary>
        public bool DeadEnd;
    }

    public sealed class Strip
    {
        public Vec[] Left;
        public Vec[] Right;
        /// <summary>For a bridge or tunnel: its height in the middle (negative in a tunnel).</summary>
        public double Peak;
        /// <summary>For a bridge or tunnel: the height at each point. Null on the ground.</summary>
        public double[] Heights;
        /// <summary>The speed limit of the road it is part of, meters per second.</summary>
        public double Speed;
        /// <summary>True when the left side is the edge of the road too (a one-way road), not its centerline.</summary>
        public bool LeftIsEdge;
        /// <summary>For a median: it has a row of trees along it.</summary>
        public bool Planted;
    }

    public sealed class Marking
    {
        public Vec[] Pts;
        public double Width;
        public bool Yellow;
        /// <summary>For paint on a bridge or in a tunnel: its height in the middle.</summary>
        public double Peak;
        /// <summary>For paint on a bridge or in a tunnel: the height at each point. Null on the ground.</summary>
        public double[] Heights;
        /// <summary>Meters painted and meters skipped; both 0 for a solid line.</summary>
        public double DashOn, DashOff;
    }

    /// <summary>The stop line across one lane.</summary>
    public sealed class StopLine
    {
        public int Lane;
        public Vec A, B;
        /// <summary>Heading of traffic arriving at this line.</summary>
        public double H;
    }

    /// <summary>Arrows painted in a lane before the stop line.</summary>
    public sealed class ArrowMark
    {
        /// <summary>End of the lane at the stop line; the paint goes just before it.</summary>
        public PathPose At;
        public bool[] Turns;
        /// <summary>Paint a "no U-turn" symbol.</summary>
        public bool NoUTurn;
    }

    public sealed class World
    {
        public List<Lane> Lanes = new List<Lane>();
        public List<Node> Nodes = new List<Node>();
        public double LaneWidth;
        public List<Strip> Surfaces = new List<Strip>();
        public List<Marking> Markings = new List<Marking>();
        /// <summary>The strips of ground between the two directions of a divided road.</summary>
        public List<Strip> Medians = new List<Strip>();
        /// <summary>Lakes and rivers, each as the corners of its shape. Roads cross them only on bridges or in tunnels.</summary>
        public List<Vec[]> Waters = new List<Vec[]>();
        /// <summary>The lots the zoned ground makes, each with one building, and every zoned square that shows. Filled in by whoever built the world from a drawing (EditableMap.Lots).</summary>
        public List<Lot> Lots = new List<Lot>();
        public List<ZonedSquare> ZonedSquares = new List<ZonedSquare>();
        /// <summary>Where each lot meets the road, with its driveway (Driveways.Find). Null until somebody asks: the lab does for drawing, and Simulation.Settle for its residents.</summary>
        public List<Door> Doors;
        /// <summary>The alleys that lots too deep for a driveway of their own are reached by, for paving (Driveways.Find fills it in with Doors).</summary>
        public List<Alley> Alleys = new List<Alley>();
        public List<StopLine> StopLines = new List<StopLine>();
        public List<ArrowMark> Arrows = new List<ArrowMark>();
        /// <summary>Roads that come in from the edge of the map, where new vehicles arrive.</summary>
        public List<Approach> Entries = new List<Approach>();
        /// <summary>The places where vehicles going by are counted, as they fall on these roads (EditableMap.Gates).</summary>
        public List<CountGate> Counts = new List<CountGate>();
        /// <summary>Half the width of the square that contains everything.</summary>
        public double Extent;
    }

    public static class Connectors
    {
        /// <summary>Paths closer than this (centerline to centerline) cannot be used by two cars at once.</summary>
        public const double ConflictDist = 2.6;
        private const double DivergeDist = 3.0;

        /// <summary>
        /// Fill in conflicts and siblings for the connectors of one intersection. This is most of
        /// the work of building a network, and the whole network is built again after every change
        /// to a drawing, so it is done with some care: each path is sampled once, each pair of
        /// paths is compared once each way, and a sample that lies outside the other path's box
        /// is not measured against it at all. The answers are exactly those of measuring everything.
        /// </summary>
        public static void Link(List<Lane> conns)
        {
            int n = conns.Count;
            var xs = new double[n][];
            var ys = new double[n][];
            var box = new double[n][];
            for (int i = 0; i < n; i++)
            {
                Lane a = conns[i];
                a.Conflicts = new List<Conflict>();
                a.Siblings = new List<Sibling>();
                LanePath path = a.Path;
                // A point every quarter of a meter, and one more at the very end.
                int count = 0;
                for (double s = 0; s <= path.Length + 1e-6; s += Step) count++;
                xs[i] = new double[count];
                ys[i] = new double[count];
                for (int k = 0; k < count; k++)
                {
                    PathPose p = path.At(Math.Min(k * Step, path.Length));
                    xs[i][k] = p.X;
                    ys[i][k] = p.Y;
                }
                double minX = double.PositiveInfinity, minY = double.PositiveInfinity, maxX = double.NegativeInfinity, maxY = double.NegativeInfinity;
                foreach (Vec v in path.Pts)
                {
                    minX = Math.Min(minX, v.X);
                    minY = Math.Min(minY, v.Y);
                    maxX = Math.Max(maxX, v.X);
                    maxY = Math.Max(maxY, v.Y);
                }
                // Anything further outside the box than this is certainly not within ConflictDist of the path.
                const double margin = ConflictDist + 0.01;
                box[i] = new[] { minX - margin, minY - margin, maxX + margin, maxY + margin };
            }
            // close[i * n + j]: 0 not worked out yet, 1 never close, 2 close from `from` to `to` along i.
            var close = new byte[n * n];
            var from = new double[n * n];
            var to = new double[n * n];
            bool Close(int i, int j)
            {
                int at = i * n + j;
                if (close[at] == 0)
                {
                    double f, t;
                    close[at] = CloseRange(conns[i].Path, xs[i], ys[i], conns[j].Path, box[j], out f, out t) ? (byte)2 : (byte)1;
                    from[at] = f;
                    to[at] = t;
                }
                return close[at] == 2;
            }
            for (int i = 0; i < n; i++)
            {
                Lane a = conns[i];
                for (int j = 0; j < n; j++)
                {
                    Lane b = conns[j];
                    if (a.Id == b.Id) continue;
                    if (a.From == b.From)
                    {
                        a.Siblings.Add(new Sibling { Id = b.Id, SDiverge = DivergeAt(a.Path, b.Path) });
                        continue;
                    }
                    // Lanes arriving side by side do not conflict, unless both feed the same lane on the far side.
                    if (a.FromArm == b.FromArm && a.Next != b.Next) continue;
                    if (Close(i, j) && Close(j, i))
                    {
                        a.Conflicts.Add(new Conflict { Foe = b.Id, SIn = from[i * n + j], SOut = to[i * n + j], FoeIn = from[j * n + i], FoeOut = to[j * n + i] });
                    }
                }
                // Stable order by where each conflict starts.
                var original = a.Conflicts;
                var sorted = new List<Conflict>(original);
                sorted.Sort((p, q) => p.SIn != q.SIn ? p.SIn.CompareTo(q.SIn) : original.IndexOf(p).CompareTo(original.IndexOf(q)));
                a.Conflicts = sorted;
            }
        }

        private const double Step = 0.25;

        /// <summary>The stretch of path a (sampled at ax, ay) that lies within ConflictDist of path b.</summary>
        private static bool CloseRange(LanePath a, double[] ax, double[] ay, LanePath b, double[] bBox, out double from, out double to)
        {
            int first = -1, last = -1;
            for (int k = 0; k < ax.Length; k++)
            {
                double x = ax[k], y = ay[k];
                if (x < bBox[0] || y < bBox[1] || x > bBox[2] || y > bBox[3]) continue;
                if (!Within(b, x, y)) continue;
                if (first < 0) first = k;
                last = k;
            }
            from = Math.Max(0, first * Step - Step);
            to = Math.Min(a.Length, last * Step + Step);
            return first >= 0;
        }

        /// <summary>Whether a point is closer to a path than ConflictDist: the same answer as LanePath.Project gives, without finishing the search once one piece is near enough.</summary>
        private static bool Within(LanePath b, double x, double y)
        {
            Vec[] pts = b.Pts;
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vec p = pts[i], q = pts[i + 1];
                double dx = q.X - p.X, dy = q.Y - p.Y;
                double t = ((x - p.X) * dx + (y - p.Y) * dy) / (dx * dx + dy * dy);
                t = t < 0 ? 0 : t > 1 ? 1 : t;
                double px = p.X + dx * t, py = p.Y + dy * t;
                double d2 = (x - px) * (x - px) + (y - py) * (y - py);
                // Only close to the limit does it take a square root to tell.
                if (d2 < 6.5 || (d2 < 7.0 && Math.Sqrt(d2) < ConflictDist)) return true;
            }
            return false;
        }

        private static double DivergeAt(LanePath a, LanePath b)
        {
            for (double s = 0; s <= a.Length; s += 0.25)
            {
                PathPose p = a.At(s);
                if (b.Project(p.X, p.Y).D > DivergeDist) return s;
            }
            return a.Length;
        }
    }
}
