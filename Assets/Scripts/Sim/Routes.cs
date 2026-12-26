using System;
using System.Collections.Generic;

namespace Traffic.Sim
{
    /// <summary>A journey traffic wants to make: from one edge of the map to another.</summary>
    public struct Trip
    {
        /// <summary>The nodes at the edge of the map where it starts and ends.</summary>
        public int From, To;
        /// <summary>How much of the traffic from that start wants this journey, next to its other trips.</summary>
        public double Weight;
    }

    /// <summary>
    /// Works out how to get to each way off the map: for every lane, how long the rest of the
    /// drive is, and so which turn to take at each junction. It needs only the road network,
    /// so it can also say whether a journey is possible before any traffic runs.
    /// </summary>
    public sealed class Routes
    {
        /// <summary>Seconds a driver allows for a lane change when comparing routes.</summary>
        private const double ChangeLane = 4;

        private readonly World world;
        private readonly Dictionary<int, double[]> costs = new Dictionary<int, double[]>();
        private readonly Dictionary<long, List<int>> byApproach = new Dictionary<long, List<int>>();
        /// <summary>The nodes where vehicles can leave the map.</summary>
        public readonly List<int> Exits = new List<int>();
        /// <summary>
        /// For a lane that runs off the map on a two-way road: the lane of the same road that comes
        /// in there, by which somebody who went out could come straight back (-1 for any other
        /// lane). Only the people who live and work on the map do that (CostToLane): a lot beside a
        /// road that runs off the map can be left only toward the edge, or reached only from it,
        /// so its people turn round out of sight. The traffic passing through never does, and
        /// whether one edge of the map can be reached from another does not count it.
        /// </summary>
        public readonly int[] TurnBack;
        /// <summary>How long turning round off the map takes, seconds.</summary>
        public const double TurnBackSeconds = 45;

        public Routes(World world)
        {
            this.world = world;
            foreach (Lane lane in world.Lanes)
            {
                if (lane.Kind != LaneKind.Road) continue;
                long key = Key(lane.ApproachNode, lane.ApproachArm);
                List<int> list;
                if (!byApproach.TryGetValue(key, out list)) byApproach[key] = list = new List<int>();
                list.Add(lane.Id);
                if (lane.IsExit && !Exits.Contains(lane.ApproachNode)) Exits.Add(lane.ApproachNode);
            }
            TurnBack = new int[world.Lanes.Count];
            for (int i = 0; i < TurnBack.Length; i++) TurnBack[i] = -1;
            foreach (Approach edge in world.Entries)
            {
                if (edge.Outbound.Count == 0) continue;
                foreach (int id in edge.Inbound) if (world.Lanes[id].IsExit) TurnBack[id] = edge.Outbound[0];
            }
        }

        private static long Key(int node, int arm)
        {
            return ((long)node << 20) + arm;
        }

        private static double Time(Lane lane)
        {
            return lane.Length / Math.Max(lane.SpeedLimit, 1);
        }

        /// <summary>For every lane, the seconds from its start to driving off the map at a node. Infinity where there is no way.</summary>
        public double[] CostTo(int exitNode)
        {
            double[] cost;
            if (costs.TryGetValue(exitNode, out cost)) return cost;
            cost = new double[world.Lanes.Count];
            for (int i = 0; i < cost.Length; i++) cost[i] = double.PositiveInfinity;
            foreach (Lane lane in world.Lanes) if (lane.Kind == LaneKind.Road && lane.IsExit && lane.ApproachNode == exitNode) cost[lane.Id] = Time(lane);

            Relax(cost, false);
            costs[exitNode] = cost;
            return cost;
        }

        /// <summary>Work back from the lanes that already have a time until nothing gets any shorter. With turning: a lane that runs off the map leads on to the lane that comes back in (TurnBack).</summary>
        private void Relax(double[] cost, bool turning)
        {
            bool changed = true;
            for (int pass = 0; changed && pass < world.Lanes.Count + 2; pass++)
            {
                changed = false;
                foreach (Lane lane in world.Lanes)
                {
                    if (lane.Kind != LaneKind.Road) continue;
                    double best = cost[lane.Id];
                    if (lane.Connectors != null)
                    {
                        foreach (int c in lane.Connectors)
                        {
                            if (c < 0) continue;
                            Lane conn = world.Lanes[c];
                            best = Math.Min(best, Time(lane) + Time(conn) + cost[conn.Next]);
                        }
                    }
                    else if (turning && TurnBack[lane.Id] >= 0)
                    {
                        best = Math.Min(best, Time(lane) + TurnBackSeconds + cost[TurnBack[lane.Id]]);
                    }
                    // Or by moving over to the lane alongside.
                    foreach (int n in lane.Lefts) best = Math.Min(best, cost[n] + ChangeLane);
                    foreach (int n in lane.Rights) best = Math.Min(best, cost[n] + ChangeLane);
                    if (best < cost[lane.Id] - 1e-9)
                    {
                        cost[lane.Id] = best;
                        changed = true;
                    }
                }
            }
        }

        private readonly Dictionary<int, double[]> toLanes = new Dictionary<int, double[]>();
        /// <summary>How many of these tables have been worked out, and how long that took in all: for measuring.</summary>
        public int LaneTables;
        public double LaneTableSeconds;

        /// <summary>
        /// For every lane, the seconds from its start to the start of one lane of a road: the way
        /// to a place partway along a road, such as the door of a house, where CostTo is the way
        /// off the map. Worked out the first time it is asked for and kept.
        /// </summary>
        public double[] CostToLane(int laneId)
        {
            double[] cost;
            if (toLanes.TryGetValue(laneId, out cost)) return cost;
            long began = System.Diagnostics.Stopwatch.GetTimestamp();
            cost = new double[world.Lanes.Count];
            for (int i = 0; i < cost.Length; i++) cost[i] = double.PositiveInfinity;
            cost[laneId] = 0;
            Relax(cost, true);
            toLanes[laneId] = cost;
            LaneTables++;
            LaneTableSeconds += (System.Diagnostics.Stopwatch.GetTimestamp() - began) / (double)System.Diagnostics.Stopwatch.Frequency;
            return cost;
        }

        /// <summary>Can traffic arriving at one edge of the map drive to another?</summary>
        public bool Connected(int fromNode, int toNode)
        {
            return !double.IsInfinity(Best(fromNode, toNode));
        }

        /// <summary>The quickest drive from one edge of the map to another, in seconds. Infinity if there is no way.</summary>
        public double Best(int fromNode, int toNode)
        {
            if (fromNode < 0 || toNode < 0 || fromNode >= world.Nodes.Count || toNode >= world.Nodes.Count) return double.PositiveInfinity;
            double[] cost = CostTo(toNode);
            double best = double.PositiveInfinity;
            foreach (Approach arm in world.Nodes[fromNode].Arms) foreach (int id in arm.Outbound) best = Math.Min(best, cost[id]);
            return best;
        }

        /// <summary>
        /// The turn to take at the end of a lane's road to reach an exit soonest. Any lane of
        /// the road may be used for it: the driver changes lanes to suit. False if no turn leads there.
        /// </summary>
        public bool TurnToward(int exitNode, Lane lane, bool allowUTurn, out Turn turn)
        {
            return TurnToward(CostTo(exitNode), lane, allowUTurn, out turn);
        }

        /// <summary>The same, from a table of times: CostTo's for a way off the map, or CostToLane's for a place along a road.</summary>
        public bool TurnToward(double[] cost, Lane lane, bool allowUTurn, out Turn turn, bool ownLaneOnly = false)
        {
            return TurnToward(cost, 0, null, 0, lane, allowUTurn, out turn, ownLaneOnly);
        }

        /// <summary>
        /// The same, toward whichever of two places is the sooner reached: a door has one on its own side of the road
        /// and may have another on the far side (Door.Across). plus and secondPlus are the seconds from the start of
        /// each one's lane to the place itself, and whatever else getting in from there costs.
        /// </summary>
        public bool TurnToward(double[] cost, double plus, double[] second, double secondPlus, Lane lane, bool allowUTurn, out Turn turn, bool ownLaneOnly = false)
        {
            turn = Turn.Straight;
            if (lane.Connectors == null && lane.ApproachTurns == null) return false;
            List<int> lanes;
            if (!byApproach.TryGetValue(Key(lane.ApproachNode, lane.ApproachArm), out lanes)) return false;
            double best = double.PositiveInfinity;
            foreach (int id in lanes)
            {
                Lane other = world.Lanes[id];
                if (other.Connectors == null || (ownLaneOnly && id != lane.Id)) continue;
                for (int t = 0; t < Lane.Turns; t++)
                {
                    int c = other.Connectors[t];
                    if (c < 0 || (!allowUTurn && t == (int)Turn.UTurn)) continue;
                    Lane conn = world.Lanes[c];
                    double onward = cost[conn.Next] + plus;
                    if (second != null) onward = Math.Min(onward, second[conn.Next] + secondPlus);
                    double total = Time(conn) + onward + (id == lane.Id ? 0 : 0.5);
                    if (total < best)
                    {
                        best = total;
                        turn = (Turn)t;
                    }
                }
            }
            return !double.IsInfinity(best);
        }
    }
}
