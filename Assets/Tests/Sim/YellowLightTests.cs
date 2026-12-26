using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Traffic.Sim;

namespace Traffic.Tests
{
    /// <summary>
    /// The moment a light turns yellow with a left turn in the intersection. A car waiting to
    /// turn left counts as clearing the intersection from that moment, and may go ahead of
    /// traffic that can still stop. Two things were wrong with it, found by tracing the one
    /// crash that was left in a town's traffic (a broadside at a light, twice in sixty hours,
    /// which the player asked to have fixed). A left turn still easing forward toward the place
    /// it would wait, at a little over walking pace, went at once: across a car a length from
    /// its own line at 40 mph. And where the left turn did hold back, the car coming braked as
    /// hard as it could for it all the same, so that both gave way.
    ///
    /// The crashes were first put down to a vehicle that had only just come in at the edge of
    /// the map. That was not the cause, but it was a fault of its own, and is tested here too:
    /// a vehicle appeared a short way from a light part of the way through its yellow, could
    /// only judge that it was too close to stop, and went through well into the red.
    /// </summary>
    public class YellowLightTests
    {
        private sealed class Staged
        {
            public Simulation Sim;
            public Junction Light;
            public Car Turning, Coming;
            public int Arm;
        }

        /// <summary>
        /// An avenue crossing a street at a light. One vehicle is about to turn left off the
        /// avenue, its nose a given distance short of the line; a car is coming the other way;
        /// and the avenue's green ends in a given number of seconds.
        /// </summary>
        private static Staged Stage(string avenue, VehicleKind kind, double speed, double shortOfLine, double comingFrom, double yellowIn, int lane)
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(new Vec(-200, 0), new Vec(200, 0), RoadType.ById(avenue), true));
            Assert.IsNull(map.TryAdd(new Vec(0, -200), new Vec(0, 200), RoadType.ById("s2"), true));
            World world = map.ToWorld();
            var sim = new Simulation(world, 1) { ArrivalsPerMinute = 0 };
            int node = world.Nodes.First(n => n.Controlled).Id;
            Junction light = sim.Junctions[node];
            Lane left = null;
            var through = new List<Lane>();
            foreach (Lane l in world.Lanes)
            {
                if (l.Kind != LaneKind.Road || l.Connectors == null || l.Node != node) continue;
                double heading = Math.Cos(l.Path.At(l.Length).H);
                // The lane to turn left from: the one for left turns alone, where there is one.
                if (heading > 0.9 && l.Connectors[(int)Turn.Left] >= 0 && (left == null || l.Connectors[(int)Turn.Straight] < 0)) left = l;
                if (heading < -0.9 && l.Connectors[(int)Turn.Straight] >= 0) through.Add(l);
            }
            Assert.NotNull(left);
            Assert.Greater(through.Count, 0);
            // The avenue's light has been green for a long time, as far as anybody remembers, and has this long to go.
            int green = -1;
            for (int p = 0; p < light.PhaseCount && green < 0; p++)
            {
                light.SetPhase(p, -300 + p);
                if (light.State(left.Arm, Turn.Left) == SignalLight.Green) green = p;
            }
            Assert.GreaterOrEqual(green, 0);
            light.SetPhase(green, -100);
            light.PhaseT = light.Green - yellowIn;
            double length = VehicleSpec.Of(kind).Len;
            Lane other = through[lane % through.Count];
            return new Staged
            {
                Sim = sim,
                Light = light,
                Arm = left.Arm,
                Turning = sim.AddCar(left.Id, left.Length - length / 2 - shortOfLine, speed, DriverParams.Normal, Turn.Left, kind),
                Coming = sim.AddCar(other.Id, other.Length - 2.25 - comingFrom, 17, new DriverParams(0.5, 1, 1.4, 0.2, 0.5, 1), Turn.Straight),
            };
        }

        [Test]
        public void ALeftTurnStillRollingWhenTheLightTurnsDoesNotPullOutAcrossACarTooCloseToStop()
        {
            // A motorcycle comes over its line braking for the car coming, which is two lengths from its own line at
            // 38 mph when the light turns yellow. It went the instant the light turned, and they met in the middle.
            Staged s = Stage("a4t", VehicleKind.Motorcycle, 7, 0.5, 10, 0.5, 0);
            double hardest = 0;
            double turningAt = 0;
            for (int i = 0; i < 30 * 12; i++)
            {
                s.Sim.Step();
                hardest = Math.Min(hardest, s.Coming.A);
                // Until the car has gone by, the motorcycle stays where it can wait: a few meters into the intersection.
                Lane cl = s.Sim.World.Lanes[s.Coming.Lane];
                if (cl.Kind == LaneKind.Road && cl.Connectors != null || cl.Kind == LaneKind.Connector && s.Coming.S < 12)
                {
                    Lane tl = s.Sim.World.Lanes[s.Turning.Lane];
                    if (tl.Kind == LaneKind.Connector) turningAt = Math.Max(turningAt, s.Turning.S);
                }
            }
            TestContext.WriteLine("ACC yellow, rolling left turn: the car coming braked at most " + (-hardest).ToString("0.0") + " m/s2, the motorcycle got " + turningAt.ToString("0.0") + " m in before it had passed; crashes " + s.Sim.Crashes);
            Assert.AreEqual(0, s.Sim.Crashes);
            Assert.Greater(hardest, -3, "the car coming had to brake hard for the left turn");
            Assert.Less(turningAt, 5, "the left turn went ahead of the car");
            Assert.AreEqual(0, s.Sim.Cars.Count(c => s.Sim.World.Lanes[c.Lane].Kind == LaneKind.Connector), "both are through");
        }

        [Test]
        public void TheCarComingDoesNotBrakeForALeftTurnThatIsHoldingBackForIt()
        {
            // The left turn is over its line at walking pace when the light turns; the car coming is 30 m out at 38 mph,
            // too close to stop, so the left turn holds. The car used to brake at the limit for it anyway, down to a crawl.
            Staged s = Stage("a4t", VehicleKind.Car, 3.5, 2, 30, 0.5, 0);
            double hardest = 0, slowest = double.MaxValue;
            for (int i = 0; i < 30 * 12; i++)
            {
                s.Sim.Step();
                Lane cl = s.Sim.World.Lanes[s.Coming.Lane];
                bool before = cl.Kind == LaneKind.Road && cl.Connectors != null || cl.Kind == LaneKind.Connector;
                if (!before) continue;
                hardest = Math.Min(hardest, s.Coming.A);
                slowest = Math.Min(slowest, s.Coming.V);
            }
            TestContext.WriteLine("ACC yellow, left turn holding: the car coming braked at most " + (-hardest).ToString("0.0") + " m/s2 and went through at no less than " + slowest.ToString("0.0") + " m/s; crashes " + s.Sim.Crashes);
            Assert.AreEqual(0, s.Sim.Crashes);
            Assert.Greater(hardest, -3, "the car coming braked hard for a left turn that was waiting for it");
            Assert.Greater(slowest, 12, "the car coming was slowed to a crawl");
            Assert.AreEqual(0, s.Sim.Cars.Count(c => s.Sim.World.Lanes[c.Lane].Kind == LaneKind.Connector), "both are through");
        }

        [Test]
        public void HoweverTheLightCatchesThemNobodyIsHit()
        {
            // The same thing every way round: what turns, how fast it is still rolling, how far it has got, where the
            // car coming is, in which lane, and when the light turns. One of these crashed; in four of every ten the car
            // coming was made to brake as hard as it can.
            int runs = 0, panics = 0, crashes = 0, stuck = 0;
            foreach (string avenue in new[] { "a4t", "a4" })
                foreach (VehicleKind kind in new[] { VehicleKind.Car, VehicleKind.Motorcycle, VehicleKind.Truck })
                    foreach (double speed in new[] { 3.5, 5.0, 7.0 })
                        foreach (double shortOfLine in new[] { 0.5, 3.5, 6.5 })
                            foreach (double comingFrom in new[] { 10.0, 20, 30, 45 })
                                foreach (double yellowIn in new[] { 0.25, 0.5, 1.25, 2.5 })
                                    for (int lane = 0; lane < 2; lane++)
                                    {
                                        Staged s = Stage(avenue, kind, speed, shortOfLine, comingFrom, yellowIn, lane);
                                        bool panic = false;
                                        for (int i = 0; i < 30 * 20 && s.Sim.Crashes == 0; i++)
                                        {
                                            s.Sim.Step();
                                            if (s.Coming.A <= -7.5 && s.Coming.StopKind == Binding.Yield) panic = true;
                                        }
                                        runs++;
                                        if (panic) panics++;
                                        crashes += s.Sim.Crashes;
                                        if (s.Sim.Cars.Any(c => s.Sim.World.Lanes[c.Lane].Kind == LaneKind.Connector)) stuck++;
                                    }
            TestContext.WriteLine("ACC yellow, every way round: " + runs + " runs, crashes " + crashes + ", the car coming braked at the limit in " + panics + ", somebody still in the intersection after 20 s in " + stuck);
            Assert.AreEqual(0, crashes);
            Assert.AreEqual(0, stuck, "somebody never got out of the intersection");
            Assert.Less(panics, runs * 0.08, "the car coming is still made to brake at the limit");
        }

        [Test]
        public void NobodyAppearsAtTheEdgeOfTheMapTooFastToStopForALightThatHasAlreadyTurned()
        {
            // A light 60 m in from the edge of the map on an avenue: the lane up to it is 46 m long, just over the
            // length at which vehicles are brought in at their full speed.
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(new Vec(-350, 0), new Vec(60, 0), RoadType.ById("a4t"), true));
            Assert.IsNull(map.TryAdd(new Vec(0, -350), new Vec(0, 350), RoadType.ById("s2"), true));
            World world = map.ToWorld();
            // (With routes, because only then is it noted when each vehicle came in.)
            var sim = new Simulation(world, 4) { ArrivalsPerMinute = 3, UseRoutes = true };
            int node = world.Nodes.First(n => n.Controlled).Id;
            Junction light = sim.Junctions[node];
            var seen = new HashSet<int>();
            int justIn = 0, onRed = 0;
            double fastest = 0;
            for (int i = 0; i < 30 * 60 * 30; i++)
            {
                sim.Step();
                foreach (Car c in sim.Cars)
                {
                    Lane lane = world.Lanes[c.Lane];
                    // Just over the line, having been on the map under eight seconds, and not one of those who run red lights.
                    if (lane.Kind != LaneKind.Connector || lane.Node != node || c.S > 1.5 || sim.Time - c.Born > 8 || c.Junc.Run || c.Junc.RightOnRed) continue;
                    if (!seen.Add(c.Id)) continue;
                    justIn++;
                    if (light.State(lane.FromArm, lane.Turn) != SignalLight.Red) continue;
                    onRed++;
                    fastest = Math.Max(fastest, c.V);
                }
            }
            TestContext.WriteLine("ACC edge of the map: " + justIn + " reached the light within 8 s of coming in, " + onRed + " of them on red, the fastest of those at " + fastest.ToString("0.0") + " m/s; crashes " + sim.Crashes);
            Assert.Greater(justIn, 50, "vehicles do come in there");
            Assert.AreEqual(0, sim.Crashes);
            // Some sixteen in half an hour used to cross the line on red at 15 to 18 m/s.
            Assert.Less(fastest, 10, "one came in at the edge and went through the red at speed");
            Assert.LessOrEqual(onRed, 3);
        }
    }
}
