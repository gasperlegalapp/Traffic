using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Traffic.Sim
{
    /// <summary>
    /// A place where the vehicles going by are counted. The player asked for it: "to be able to
    /// count the number of cars that pass certain points, so in a puzzle game, there are
    /// requirements of certain cars pass certain points within a given amount of time". It is a
    /// point on the map; where a road runs through it, everything on that road is counted as
    /// it crosses, in every lane and both ways. With a goal it asks for so many vehicles
    /// before a clock runs out, and the clock starts with the traffic: met if they have gone
    /// by in time, lost if they have not. (It was first "within any stretch of that length",
    /// which could never be lost; the player asked for "a countdown that can be lost".)
    /// </summary>
    public sealed class CountSpot
    {
        public Vec At;
        /// <summary>The vehicles asked for; 0 where it only counts.</summary>
        public int Goal;
        /// <summary>The time they have to pass in, seconds from when the traffic starts.</summary>
        public double Seconds = 180;
        /// <summary>It came with a level: the player cannot move it, change what it asks or take it away.</summary>
        public bool Locked;
        public string Name = "";
    }

    /// <summary>A count point on a built network: the lanes it lies across, and where along each.</summary>
    public sealed class CountGate
    {
        public CountSpot Spot;
        /// <summary>Which of the map's count points it is.</summary>
        public int Index;
        /// <summary>The middle of the line across the road, the way the road runs there, and the height of the road.</summary>
        public Vec At;
        public double H, Height;
        /// <summary>The two ends of the line: the outer edges of the outermost lanes.</summary>
        public Vec A, B;
        public int[] Lanes = new int[0];
        public double[] S = new double[0];
        /// <summary>False where no road runs through the point yet: nothing is counted there.</summary>
        public bool OnRoad => Lanes.Length > 0;
    }

    /// <summary>What one count point has counted while the traffic has been running.</summary>
    public sealed class Tally
    {
        public CountGate Gate;
        /// <summary>Vehicles past the point since the traffic started.</summary>
        public int Count;
        /// <summary>Of them, those within the last minute.</summary>
        public int Lately;
        /// <summary>When the goal was met, in seconds since the traffic started; -1 if it has not been.</summary>
        public double MetAt = -1;
        /// <summary>When the clock ran out on the goal; -1 if it has not. And how many had gone by then.</summary>
        public double LostAt = -1;
        public int LostWith;
        internal readonly Queue<double> Times = new Queue<double>();

        public int Goal => Gate.Spot.Goal;
        public bool Met => MetAt >= 0;
        public bool Lost => LostAt >= 0;
        /// <summary>The seconds left on the clock at a given time since the traffic started (none once it has run out).</summary>
        public double Left(double time)
        {
            return Math.Max(0, Gate.Spot.Seconds - time);
        }
    }

    public sealed partial class EditableMap
    {
        /// <summary>The count points, the player's and any that came with a level.</summary>
        public List<CountSpot> Counts = new List<CountSpot>();

        /// <summary>How near a road's line has to come to a count point for the point to lie on that road, meters.</summary>
        public const double CountReach = 14;
        /// <summary>The goals a count point can be given go up in steps of this many vehicles, to this many.</summary>
        public const int CountGoalStep = 10, CountGoalMost = 500;
        /// <summary>And the time in steps of this many seconds, from one step to this many.</summary>
        public const int CountTimeStep = 30, CountTimeMost = 900;

        /// <summary>The count point nearest a place, within reach of it; -1 if there is none.</summary>
        public int CountNear(Vec p, double reach)
        {
            int best = -1;
            double bestD = reach;
            for (int i = 0; i < Counts.Count; i++)
            {
                double d = Dist(p, Counts[i].At);
                if (d > bestD) continue;
                bestD = d;
                best = i;
            }
            return best;
        }

        /// <summary>
        /// Put a count point on the road at a place. Returns null if it could be done, with
        /// which point it is; otherwise why not.
        /// </summary>
        public string TryAddCount(Vec p, out int index)
        {
            index = -1;
            Vec on;
            if (NearestSegment(p, SnapRoad * 1.5, out on) < 0) return "Click a road: the vehicles that pass that point are counted.";
            var spot = new CountSpot { At = on };
            Counts.Add(spot);
            List<CountGate> gates = ToWorld().Counts;
            if (!gates[gates.Count - 1].OnRoad)
            {
                Counts.RemoveAt(Counts.Count - 1);
                return "Not in an intersection: a little way along the road.";
            }
            index = Counts.Count - 1;
            return null;
        }

        /// <summary>Take a count point away. Not one that came with a level.</summary>
        public bool RemoveCount(int index)
        {
            if (index < 0 || index >= Counts.Count || Counts[index].Locked) return false;
            Counts.RemoveAt(index);
            return true;
        }

        /// <summary>
        /// Ask more or fewer vehicles of a count point (direction 1 or -1). Below the first step
        /// it has no goal and only counts. False if nothing changed.
        /// </summary>
        public bool StepCountGoal(int index, int direction)
        {
            if (index < 0 || index >= Counts.Count || Counts[index].Locked) return false;
            CountSpot spot = Counts[index];
            int goal = Math.Max(0, Math.Min(CountGoalMost, (spot.Goal / CountGoalStep + Math.Sign(direction)) * CountGoalStep));
            if (goal == spot.Goal) return false;
            spot.Goal = goal;
            return true;
        }

        /// <summary>Give a count point's vehicles more or less time to pass in. False if nothing changed.</summary>
        public bool StepCountTime(int index, int direction)
        {
            if (index < 0 || index >= Counts.Count || Counts[index].Locked) return false;
            CountSpot spot = Counts[index];
            double seconds = Math.Max(CountTimeStep, Math.Min(CountTimeMost, (Math.Round(spot.Seconds / CountTimeStep) + Math.Sign(direction)) * CountTimeStep));
            if (seconds == spot.Seconds) return false;
            spot.Seconds = seconds;
            return true;
        }

        /// <summary>
        /// The count points as they lie on a built network, one for each and in the same order.
        /// A point lies on the road whose lanes come nearest it, if that is within reach, and is
        /// a line square across that road there: every lane of it, both ways, and a lane added
        /// for part of the road if it has got that far. In an intersection, or with no road
        /// near, it lies on nothing and counts nothing until a road is run through it.
        /// </summary>
        public List<CountGate> Gates(World world)
        {
            var gates = new List<CountGate>();
            for (int i = 0; i < Counts.Count; i++)
            {
                CountSpot spot = Counts[i];
                var gate = new CountGate { Spot = spot, Index = i, At = spot.At, A = spot.At, B = spot.At };
                gates.Add(gate);
                // The nearest lane says which road, and where along it.
                Lane near = null;
                double nearD = CountReach + world.LaneWidth, nearS = 0;
                var found = new List<KeyValuePair<Lane, double>>();
                foreach (Lane lane in world.Lanes)
                {
                    if (lane.Kind != LaneKind.Road || lane.Length < 2) continue;
                    Projection on = lane.Path.Project(spot.At.X, spot.At.Y);
                    if (on.S < 0.5 || on.S > lane.Length - 0.5 || on.D > 30) continue;
                    found.Add(new KeyValuePair<Lane, double>(lane, on.S));
                    if (on.D >= nearD) continue;
                    nearD = on.D;
                    near = lane;
                    nearS = on.S;
                }
                if (near == null) continue;
                PathPose pose = near.Path.At(nearS);
                // The line runs square across the road through the point on the road nearest the one asked for.
                double nx = -Math.Sin(pose.H), ny = Math.Cos(pose.H);
                double off = (spot.At.X - pose.X) * nx + (spot.At.Y - pose.Y) * ny;
                var mid = new Vec(pose.X + nx * off, pose.Y + ny * off);
                var lanes = new List<int>();
                var at = new List<double>();
                double lo = double.MaxValue, hi = double.MinValue;
                foreach (KeyValuePair<Lane, double> f in found)
                {
                    Lane lane = f.Key;
                    if (lane.Road != near.Road) continue;
                    PathPose there = lane.Path.At(f.Value);
                    // (Not the far side of a road that comes back on itself: it runs across this line, not along it.)
                    if (Math.Abs(Math.Sin(there.H - pose.H)) > 0.5) continue;
                    double o = (there.X - mid.X) * nx + (there.Y - mid.Y) * ny;
                    lanes.Add(lane.Id);
                    at.Add(f.Value);
                    lo = Math.Min(lo, o - world.LaneWidth / 2);
                    hi = Math.Max(hi, o + world.LaneWidth / 2);
                }
                gate.Lanes = lanes.ToArray();
                gate.S = at.ToArray();
                gate.H = pose.H;
                gate.Height = near.HeightAt(nearS);
                gate.At = new Vec(mid.X + nx * (lo + hi) / 2, mid.Y + ny * (lo + hi) / 2);
                gate.A = new Vec(mid.X + nx * hi, mid.Y + ny * hi);
                gate.B = new Vec(mid.X + nx * lo, mid.Y + ny * lo);
            }
            return gates;
        }

        /// <summary>The player's count points as text: where, how many and within how long. Those that came with a level are not saved.</summary>
        private string CountsText()
        {
            var sb = new StringBuilder();
            foreach (CountSpot spot in Counts)
            {
                if (spot.Locked) continue;
                sb.Append(Num(spot.At.X)).Append(',').Append(Num(spot.At.Y)).Append(',').Append(spot.Goal).Append(',').Append(Num(spot.Seconds, "F0")).Append(';');
            }
            return sb.ToString();
        }

        private void ReadCounts(string text)
        {
            foreach (string item in text.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] f = item.Split(',');
                if (f.Length < 4) continue;
                var spot = new CountSpot
                {
                    At = new Vec(double.Parse(f[0], CultureInfo.InvariantCulture), double.Parse(f[1], CultureInfo.InvariantCulture)),
                    Goal = Math.Max(0, Math.Min(CountGoalMost, int.Parse(f[2], CultureInfo.InvariantCulture))),
                    Seconds = Math.Max(CountTimeStep, Math.Min(CountTimeMost, double.Parse(f[3], CultureInfo.InvariantCulture))),
                };
                Counts.Add(spot);
            }
        }
    }

    public sealed partial class Simulation
    {
        /// <summary>What each of the world's count points has counted, in their order.</summary>
        public readonly List<Tally> Tallies = new List<Tally>();
        /// <summary>Called when a count point's goal is met.</summary>
        public Action<Tally> OnCountMet;

        private struct GateAt
        {
            public double S;
            public int Tally;
        }

        /// <summary>For each lane with a count point across it, where along the lane each is. Null where there are no count points at all.</summary>
        private List<GateAt>[] gateLanes;

        /// <summary>Called when the clock runs out on a count point's goal.</summary>
        public Action<Tally> OnCountLost;

        /// <summary>How many count points ask for something, how many of those have had it, and how many have run out of time.</summary>
        public int CountGoals
        {
            get
            {
                int n = 0;
                foreach (Tally t in Tallies) if (t.Goal > 0) n++;
                return n;
            }
        }

        public int CountGoalsMet
        {
            get
            {
                int n = 0;
                foreach (Tally t in Tallies) if (t.Goal > 0 && t.Met) n++;
                return n;
            }
        }

        public int CountGoalsLost
        {
            get
            {
                int n = 0;
                foreach (Tally t in Tallies) if (t.Goal > 0 && t.Lost) n++;
                return n;
            }
        }

        private void SetUpCounts()
        {
            if (World.Counts == null || World.Counts.Count == 0) return;
            foreach (CountGate gate in World.Counts)
            {
                Tallies.Add(new Tally { Gate = gate });
                for (int i = 0; i < gate.Lanes.Length; i++)
                {
                    if (gateLanes == null) gateLanes = new List<GateAt>[Lanes.Count];
                    if (gateLanes[gate.Lanes[i]] == null) gateLanes[gate.Lanes[i]] = new List<GateAt>();
                    gateLanes[gate.Lanes[i]].Add(new GateAt { S = gate.S[i], Tally = Tallies.Count - 1 });
                }
            }
        }

        /// <summary>A car has moved along its lane from one place to another: count it at each point it went over.</summary>
        private void CountPast(Car car, double from)
        {
            List<GateAt> gates = gateLanes[car.Lane];
            if (gates == null) return;
            foreach (GateAt g in gates) if (from < g.S && car.S >= g.S) Counted(car, g.Tally);
        }

        /// <summary>
        /// A car has changed lanes. Lanes side by side are not quite the same length to the
        /// same place, so a car moving over just at a count point can find itself beyond the
        /// point in its new lane without ever having crossed it: it is counted here.
        /// </summary>
        private void CountAcross(Car car, int fromLane, double fromS)
        {
            List<GateAt> now = gateLanes[car.Lane], was = gateLanes[fromLane];
            if (now == null || was == null) return;
            foreach (GateAt g in now)
            {
                if (car.S < g.S) continue;
                foreach (GateAt w in was) if (w.Tally == g.Tally && fromS < w.S) Counted(car, g.Tally);
            }
        }

        private void Counted(Car car, int index)
        {
            // (Not the same car twice at the same point within a few seconds: the other way a change of lanes can fall.)
            if (car.CountedAt == index && Time - car.CountedWhen < 5) return;
            car.CountedAt = index;
            car.CountedWhen = Time;
            Tally t = Tallies[index];
            t.Count++;
            t.Times.Enqueue(Time);
        }

        /// <summary>
        /// Bring each count up to date: who has gone by in the last minute, and for a point with
        /// a goal whether it has been met, or the clock has run out on it. Either is settled
        /// once and stays: a goal met is not lost later, and one lost is not met by the
        /// vehicles that come after.
        /// </summary>
        private void SettleCounts()
        {
            foreach (Tally t in Tallies)
            {
                while (t.Times.Count > 0 && t.Times.Peek() <= Time - 60) t.Times.Dequeue();
                t.Lately = t.Times.Count;
                if (t.Goal == 0 || t.Met || t.Lost) continue;
                if (t.Count >= t.Goal)
                {
                    t.MetAt = Time;
                    if (OnCountMet != null) OnCountMet(t);
                }
                else if (Time >= t.Gate.Spot.Seconds)
                {
                    t.LostAt = Time;
                    t.LostWith = t.Count;
                    if (OnCountLost != null) OnCountLost(t);
                }
            }
        }
    }
}
