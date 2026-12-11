using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Traffic.Sim;

namespace Traffic.Tests
{
    /// <summary>
    /// The record the traffic map is drawn from (Heat): the player asked for "a traffic heat map
    /// overlay... from green being great to red being the worst".
    /// </summary>
    public class HeatTests
    {
        private const double Sq = EditableMap.ZoneSquare;

        /// <summary>A street across an avenue at a light, with a second street that nothing uses.</summary>
        private static World Crossing()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(new Vec(-20 * Sq, 0), new Vec(20 * Sq, 0), RoadType.ById("a4p"), true));
            Assert.IsNull(map.TryAdd(new Vec(0, -16 * Sq), new Vec(0, 16 * Sq), RoadType.ById("s2"), true));
            return map.ToWorld();
        }

        private static string Digest(Simulation sim)
        {
            double sum = 0;
            foreach (Car c in sim.Cars) sum += c.Id * 0.001 + c.Lane * 7 + c.S + c.V * 3;
            return sim.Cars.Count + " " + sim.Left + " " + sum.ToString("R");
        }

        [Test]
        public void KeepingTheRecordChangesNothingInTheTraffic()
        {
            var plain = new Simulation(Crossing(), 7) { ArrivalsPerMinute = 12 };
            var kept = new Simulation(Crossing(), 7) { ArrivalsPerMinute = 12, TrackHeat = true };
            for (int i = 0; i < 30 * 240; i++)
            {
                plain.Step();
                kept.Step();
            }
            Assert.IsNull(plain.Heat);
            Assert.IsNotNull(kept.Heat);
            Assert.AreEqual(Digest(plain), Digest(kept));
        }

        [Test]
        public void TheQueueAtTheLightIsRedAndTheRoadBeyondItGreen()
        {
            World world = Crossing();
            var sim = new Simulation(world, 3) { ArrivalsPerMinute = 14, TrackHeat = true };
            // Long enough for queues to stand at the light through several changes of it.
            for (int i = 0; i < 30 * 300; i++) sim.Step();
            Heat heat = sim.Heat;
            double worstAtLine = 0, bestLeaving = 1, seenLeaving = 0;
            int lines = 0, leaving = 0;
            foreach (Lane lane in world.Lanes)
            {
                if (lane.Kind != LaneKind.Road) continue;
                if (lane.Connectors != null && world.Nodes[lane.Node].Controlled)
                {
                    // The last cell before the stop line, on the street, where cars stand for most of the light's round.
                    if (lane.SpeedLimit > 12) continue;
                    lines++;
                    worstAtLine = Math.Max(worstAtLine, heat.Level[heat.CellAt(lane.Id, lane.Length - 3)]);
                }
                else if (lane.IsExit)
                {
                    // Partway along a road that leads off the map: nothing holds anybody up there.
                    int cell = heat.CellAt(lane.Id, lane.Length * 0.6);
                    leaving++;
                    bestLeaving = Math.Min(bestLeaving, heat.Level[cell]);
                    seenLeaving = Math.Max(seenLeaving, heat.Seen[cell]);
                }
            }
            TestContext.WriteLine("ACC heat: at the street's stop lines " + worstAtLine.ToString("0.00") + ", on the roads out " + bestLeaving.ToString("0.00") + " (seen " + seenLeaving.ToString("0.00") + ")");
            Assert.Greater(lines, 0);
            Assert.Greater(leaving, 0);
            Assert.Greater(worstAtLine, 0.6, "the queue at the light reads as held up");
            Assert.Less(bestLeaving, 0.2, "the road out reads as flowing");
            Assert.Greater(seenLeaving, 0.5, "and as having traffic");
            // The color of the one is on the red side of the color of the other.
            uint red = Heat.Shade(worstAtLine), green = Heat.Shade(bestLeaving);
            Assert.Greater((red >> 16) & 255, (red >> 8) & 255);
            Assert.Greater((green >> 8) & 255, (green >> 16) & 255);
        }

        [Test]
        public void ARoadNobodyUsesIsNotColoredAsTraffic()
        {
            World world = Crossing();
            var sim = new Simulation(world, 3) { ArrivalsPerMinute = 0, TrackHeat = true };
            for (int i = 0; i < 30 * 30; i++) sim.Step();
            Assert.AreEqual(0, sim.Cars.Count);
            foreach (float seen in sim.Heat.Seen) Assert.AreEqual(0, seen);
            double solid;
            Assert.AreEqual(Heat.NoTraffic, sim.Heat.ColorOf(0, out solid));
            Assert.Less(solid, 0.5);
            // Somebody drives along it: it is colored where they are, green, and the color fades behind them.
            Lane lane = world.Lanes.First(l => l.Kind == LaneKind.Road && l.Length > 150 && l.IsEntry);
            sim.AddCar(lane.Id, 10, lane.SpeedLimit * 0.9);
            for (int i = 0; i < 30 * 6; i++) sim.Step();
            int behind = sim.Heat.CellAt(lane.Id, 10);
            Car car = sim.Cars[0];
            int here = sim.Heat.CellAt(car.Lane, car.S);
            Assert.AreEqual(1, sim.Heat.Seen[here], 0.01);
            Assert.Less(sim.Heat.Level[here], 0.25);
            Assert.Greater(sim.Heat.Seen[behind], 0.5);
            Assert.Less(sim.Heat.Seen[behind], 1);
        }

        [Test]
        public void TheColorsRunFromGreenThroughYellowAndOrangeToDarkRed()
        {
            Assert.AreEqual(Heat.Ramp[0], Heat.Shade(0));
            Assert.AreEqual(Heat.Ramp[Heat.Ramp.Length - 1], Heat.Shade(1));
            Assert.AreEqual(Heat.Ramp[0], Heat.Shade(-3));
            Assert.AreEqual(Heat.Ramp[Heat.Ramp.Length - 1], Heat.Shade(7));
            // Red rises and then green falls, all the way along: no color comes twice.
            int lastRed = -1, lastGreen = 256;
            bool greenFalling = false;
            for (int i = 0; i <= 100; i++)
            {
                uint c = Heat.Shade(i / 100.0);
                int red = (int)(c >> 16) & 255, green = (int)(c >> 8) & 255;
                if (green < lastGreen - 0 && i > 0 && red >= 240) greenFalling = true;
                if (!greenFalling) Assert.GreaterOrEqual(red, lastRed, "at " + i);
                else Assert.LessOrEqual(green, lastGreen, "at " + i);
                lastRed = red;
                lastGreen = green;
            }
            Assert.IsTrue(greenFalling);
        }

        [Test]
        public void AWreckShowsWhereItStands()
        {
            World world = Crossing();
            var sim = new Simulation(world, 3) { ArrivalsPerMinute = 0, TrackHeat = true };
            Lane lane = world.Lanes.First(l => l.Kind == LaneKind.Road && l.Length > 150 && l.IsEntry);
            Car ahead = sim.AddCar(lane.Id, 80, 0);
            ahead.Crashed = true;
            ahead.CrashMajor = true;
            ahead.CrashClearAt = 1e9;
            for (int i = 0; i < 30 * 3; i++) sim.Step();
            int cell = sim.Heat.CellAt(lane.Id, 80);
            Assert.AreEqual(1, sim.Heat.Blocked[cell], 0.01);
            double solid;
            Assert.AreEqual(Heat.Wreck, sim.Heat.ColorOf(cell, out solid));
            Assert.AreEqual(0, sim.Heat.Blocked[sim.Heat.CellAt(lane.Id, 10)]);
        }
    }
}
