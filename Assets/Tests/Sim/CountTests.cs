using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Traffic.Sim;

namespace Traffic.Tests
{
    /// <summary>
    /// Count points: places on the map where the vehicles going by are counted, and which can
    /// ask for so many within so long. The player asked for them for puzzles ("requirements of
    /// certain cars pass certain points within a given amount of time").
    /// </summary>
    public class CountTests
    {
        private static Vec P(double x, double y) { return new Vec(x, y); }
        private static RoadType T(string id) { return RoadType.ById(id); }

        /// <summary>Count for ourselves the vehicles that cross a count point's line, from where they are before and after each step.</summary>
        private static int Watch(Simulation sim, CountGate gate, int steps, Action each = null)
        {
            var side = new Dictionary<int, double>();
            int crossed = 0;
            double dx = Math.Cos(gate.H), dy = Math.Sin(gate.H), half = Math.Sqrt((gate.A.X - gate.B.X) * (gate.A.X - gate.B.X) + (gate.A.Y - gate.B.Y) * (gate.A.Y - gate.B.Y)) / 2 + 1;
            for (int i = 0; i < steps; i++)
            {
                sim.Step();
                if (each != null) each();
                var now = new Dictionary<int, double>();
                foreach (Car c in sim.Cars)
                {
                    double along = (c.X - gate.At.X) * dx + (c.Y - gate.At.Y) * dy, across = -(c.X - gate.At.X) * dy + (c.Y - gate.At.Y) * dx;
                    if (Math.Abs(across) > half || Math.Abs(along) > 40) continue;
                    // Which way a vehicle is going says which side it started from.
                    double forward = Math.Cos(c.H) * dx + Math.Sin(c.H) * dy > 0 ? along : -along;
                    now[c.Id] = forward;
                    double before;
                    if (side.TryGetValue(c.Id, out before) && before < 0 && forward >= 0) crossed++;
                }
                side = now;
            }
            return crossed;
        }

        [Test]
        public void EveryVehicleThatPassesIsCountedOnce()
        {
            // An avenue of two lanes each way, where drivers change lanes as they please, with a curve in it; and a side street off it.
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-400, 0), P(0, 0), T("a4"), true));
            Assert.IsNull(map.TryAdd(P(0, 0), P(300, 200), T("a4"), true, P(170, 40)));
            Assert.IsNull(map.TryAdd(P(-150, 0), P(-150, 250), T("s2"), true));
            int straight, curved, side;
            Assert.IsNull(map.TryAddCount(P(-300, 2), out straight));
            Assert.IsNull(map.TryAddCount(P(170, 40), out curved));
            Assert.IsNull(map.TryAddCount(P(-150, 120), out side));
            Assert.AreEqual(3, map.Counts.Count);
            World world = map.ToWorld();
            Assert.AreEqual(3, world.Counts.Count);
            Assert.AreEqual(4, world.Counts[straight].Lanes.Length, "every lane of the avenue, both ways");
            Assert.AreEqual(4, world.Counts[curved].Lanes.Length);
            Assert.AreEqual(2, world.Counts[side].Lanes.Length);
            // The line lies square across the road, from one edge of the pavement to the other.
            CountGate g = world.Counts[straight];
            double wide = Math.Sqrt((g.A.X - g.B.X) * (g.A.X - g.B.X) + (g.A.Y - g.B.Y) * (g.A.Y - g.B.Y));
            Assert.AreEqual(T("a4").Width, wide, 0.1, "its four lanes and what lies between the two directions");
            Assert.AreEqual(g.A.X, g.B.X, 0.05);
            Assert.AreEqual(-300, g.At.X, 0.05);
            Assert.AreEqual(0, g.At.Y, 0.05, "on the middle of the road, not where the click fell");

            for (int which = 0; which < 3; which++)
            {
                var sim = new Simulation(map.ToWorld(), (uint)(3 + which)) { ArrivalsPerMinute = 9, ArrivalCampers = 0.2, ArrivalTrucks = 0.15, BigTrucks = 0.4 };
                CountGate gate = sim.World.Counts[which];
                int seen = Watch(sim, gate, 30 * 60 * 6);
                Tally tally = sim.Tallies[which];
                TestContext.WriteLine("ACC count point " + which + ": counted " + tally.Count + ", crossed its line " + seen + "; the other two " + string.Join(" and ", sim.Tallies.Where(t => t != tally).Select(t => t.Count)));
                Assert.Greater(seen, 80);
                Assert.AreEqual(seen, tally.Count, "what the count point counted is what crossed its line");
            }
        }

        [Test]
        public void CountingChangesNothingInTheTraffic()
        {
            Func<bool, string> run = counted =>
            {
                var map = new EditableMap();
                Assert.IsNull(map.TryAdd(P(-300, 0), P(300, 0), T("a4"), true));
                Assert.IsNull(map.TryAdd(P(0, -200), P(0, 200), T("s2"), true));
                int index;
                if (counted)
                {
                    Assert.IsNull(map.TryAddCount(P(-150, 0), out index));
                    Assert.IsNull(map.TryAddCount(P(0, 100), out index));
                    map.Counts[index].Goal = 20;
                }
                var sim = new Simulation(map.ToWorld(), 7) { ArrivalsPerMinute = 8, ArrivalCampers = 0.1 };
                double sum = 0;
                for (int i = 0; i < 30 * 300; i++)
                {
                    sim.Step();
                    if (i % 30 == 0) foreach (Car c in sim.Cars) sum += c.X * 0.37 + c.Y * 0.11 + c.V + c.Lane;
                }
                if (counted) Assert.Greater(sim.Tallies[0].Count, 50);
                return sim.Cars.Count + " " + sim.Left + " " + sim.Crashes + " " + sum.ToString("R");
            };
            Assert.AreEqual(run(false), run(true));
        }

        [Test]
        public void AGoalIsSoManyVehiclesWithinSoLong()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-300, 0), P(300, 0), T("s2"), true));
            int few, many, none;
            Assert.IsNull(map.TryAddCount(P(-100, 0), out few));
            Assert.IsNull(map.TryAddCount(P(0, 0), out many));
            Assert.IsNull(map.TryAddCount(P(100, 0), out none));
            map.Counts[few].Goal = 10;
            map.Counts[few].Seconds = 60;
            map.Counts[many].Goal = 400;
            map.Counts[many].Seconds = 60;
            var sim = new Simulation(map.ToWorld(), 2) { ArrivalsPerMinute = 10 };
            var met = new List<int>();
            sim.OnCountMet = t => met.Add(t.Gate.Index);
            Assert.AreEqual(2, sim.CountGoals);
            Assert.AreEqual(0, sim.CountGoalsMet);
            for (int i = 0; i < 30 * 240; i++)
            {
                sim.Step();
                foreach (Tally t in sim.Tallies)
                {
                    Assert.LessOrEqual(t.Lately, t.Count);
                    Assert.LessOrEqual(t.Lately, t.Best);
                }
            }
            Tally a = sim.Tallies[few], b = sim.Tallies[many], c = sim.Tallies[none];
            TestContext.WriteLine("ACC goals: " + a.Count + " past in four minutes, " + a.Lately + " in the last minute, at most " + a.Best + " in any; the goal of 10 met at " + a.MetAt.ToString("0") + " s");
            Assert.IsTrue(a.Met, "ten in a minute, with twenty a minute going by");
            Assert.Greater(a.MetAt, 10);
            Assert.Less(a.MetAt, 120);
            Assert.IsFalse(b.Met, "four hundred in a minute is not to be had");
            Assert.IsFalse(c.Met, "a point with no goal has none to meet");
            CollectionAssert.AreEqual(new[] { few }, met, "told once, when it was first met");
            Assert.AreEqual(1, sim.CountGoalsMet);
            Assert.AreEqual(60, c.Window, "with no goal, the last minute");
            // The same traffic passes all three, a few seconds apart.
            Assert.Less(Math.Abs(a.Count - c.Count), 8);
            Assert.Greater(a.Best, 12);
            // When the traffic stops coming, the count stays and the last minute empties.
            sim.ArrivalsPerMinute = 0;
            for (int i = 0; i < 30 * 150; i++) sim.Step();
            Assert.AreEqual(0, a.Lately);
            Assert.Greater(a.Count, 50);
            Assert.IsTrue(a.Met, "once met, it stays met");
        }

        [Test]
        public void APointLiesOnTheRoadThatRunsThroughIt()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-200, 0), P(200, 0), T("s2"), true));
            Assert.IsNull(map.TryAdd(P(0, -200), P(0, 200), T("s2"), true));
            int index;
            // Off any road, and in the middle of the intersection: refused, and nothing left behind.
            Assert.IsNotNull(map.TryAddCount(P(100, 100), out index));
            Assert.IsNotNull(map.TryAddCount(P(1, 1), out index));
            Assert.AreEqual(0, map.Counts.Count);
            Assert.IsNull(map.TryAddCount(P(100, 3), out index));
            Assert.AreEqual(0, map.CountNear(P(104, 0), 10));
            Assert.AreEqual(-1, map.CountNear(P(150, 0), 10));
            Assert.IsTrue(map.ToWorld().Counts[0].OnRoad);
            // The road goes: the point stays where it is, on nothing, and counts nothing.
            Assert.IsTrue(map.RemoveNear(P(100, 0)));
            World bare = map.ToWorld();
            Assert.AreEqual(1, bare.Counts.Count);
            Assert.IsFalse(bare.Counts[0].OnRoad);
            var idle = new Simulation(bare, 1) { ArrivalsPerMinute = 10 };
            for (int i = 0; i < 30 * 60; i++) idle.Step();
            Assert.AreEqual(0, idle.Tallies[0].Count);
            // A road run past it within reach, and it is on that road.
            Assert.IsNull(map.TryAdd(P(0, 0), P(200, 10), T("s2"), true));
            CountGate gate = map.ToWorld().Counts[0];
            Assert.IsTrue(gate.OnRoad);
            Assert.Less(Math.Abs(gate.At.Y - 5), 1.0, "the line is across the road, not at the point");
            // A bridge has its line up on the bridge.
            var high = new EditableMap();
            Assert.IsNull(high.TryAdd(P(-300, 0), P(300, 0), T("s2"), true, null, 1));
            Assert.IsNull(high.TryAddCount(P(0, 0), out index));
            Assert.Greater(high.ToWorld().Counts[0].Height, 3);
        }

        [Test]
        public void GoalsGoUpAndDownInStepsAndALevelsOwnCannotBeTouched()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-200, 0), P(200, 0), T("s2"), true));
            int index;
            Assert.IsNull(map.TryAddCount(P(50, 0), out index));
            CountSpot spot = map.Counts[index];
            Assert.AreEqual(0, spot.Goal, "it starts by only counting");
            Assert.IsFalse(map.StepCountGoal(index, -1));
            Assert.IsTrue(map.StepCountGoal(index, 1));
            Assert.AreEqual(EditableMap.CountGoalStep, spot.Goal);
            for (int i = 0; i < 100; i++) map.StepCountGoal(index, 1);
            Assert.AreEqual(EditableMap.CountGoalMost, spot.Goal);
            Assert.AreEqual(180, spot.Seconds);
            Assert.IsTrue(map.StepCountTime(index, -1));
            Assert.AreEqual(150, spot.Seconds);
            for (int i = 0; i < 100; i++) map.StepCountTime(index, -1);
            Assert.AreEqual(EditableMap.CountTimeStep, spot.Seconds);
            for (int i = 0; i < 100; i++) map.StepCountTime(index, 1);
            Assert.AreEqual(EditableMap.CountTimeMost, spot.Seconds);

            Level.Count(map, "Market", -50, 0, 30, 120);
            int theirs = map.Counts.Count - 1;
            Assert.IsFalse(map.StepCountGoal(theirs, 1));
            Assert.IsFalse(map.StepCountTime(theirs, 1));
            Assert.IsFalse(map.RemoveCount(theirs));
            Assert.AreEqual(30, map.Counts[theirs].Goal);
            Assert.IsTrue(map.RemoveCount(index));
            Assert.AreEqual(1, map.Counts.Count);
        }

        [Test]
        public void CountPointsAreSavedWithTheDrawing()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-200, 0), P(200, 0), T("s2"), true));
            string plain = map.Serialize();
            Assert.AreEqual(1, plain.Count(ch => ch == '|'), "a drawing with no count points saves as it always did");
            int index;
            Assert.IsNull(map.TryAddCount(P(51.3, 0), out index));
            map.StepCountGoal(index, 1);
            map.StepCountGoal(index, 1);
            map.StepCountTime(index, -1);
            // With no zones, and with some.
            foreach (bool zoned in new[] { false, true })
            {
                if (zoned) map.SetZone(-3, 1, 3, 2, ZoneKind.Residential);
                string text = map.Serialize();
                EditableMap back = EditableMap.Parse(text);
                Assert.AreEqual(1, back.Counts.Count);
                Assert.AreEqual(map.Counts[0].At.X, back.Counts[0].At.X, 1e-9);
                Assert.AreEqual(20, back.Counts[0].Goal);
                Assert.AreEqual(150, back.Counts[0].Seconds);
                Assert.IsFalse(back.Counts[0].Locked);
                Assert.AreEqual(text, back.Serialize(), "it reads back to the same text");
                Assert.AreEqual(zoned ? 14 : 0, back.Zones.Count);
                if (zoned) back.Lots();
            }
            // A level's own are the level's: not saved, and there again when the drawing is read back on the level.
            Level level = Levels.All[5];
            EditableMap fresh = level.Start();
            Assert.AreEqual(1, fresh.Counts.Count);
            Assert.IsNull(fresh.TryAdd(P(-260, 0), P(0, 120), T("s2"), true));
            int mine;
            Assert.IsNull(fresh.TryAddCount(P(-130, 60), out mine));
            EditableMap again = EditableMap.Parse(fresh.Serialize(), level.Start());
            Assert.AreEqual(2, again.Counts.Count);
            Assert.IsTrue(again.Counts[0].Locked);
            Assert.AreEqual("Market", again.Counts[0].Name);
            Assert.IsFalse(again.Counts[1].Locked);
            Assert.AreEqual(1, EditableMap.Parse(fresh.Serialize()).Counts.Count, "read on its own, only the player's");
            // Text that is no map at all still gives the level its points.
            Assert.AreEqual(1, EditableMap.Parse("nonsense|;;|", level.Start()).Counts.Count);
        }

        [Test]
        public void ALevelCanAskForTrafficPastAPoint()
        {
            Level level = Levels.All[5];
            EditableMap map = level.Start();
            CountSpot market = map.Counts[0];
            Assert.IsTrue(market.Locked);
            Assert.IsFalse(map.ToWorld().Counts[0].OnRoad, "nothing runs past the market to begin with");

            // The straight road joins the two streets and misses the market: journeys are finished, and there are no stars.
            EditableMap direct = level.Start();
            Assert.IsNull(direct.TryAdd(P(-260, 0), P(260, 0), T("s2"), true));
            World plain = direct.ToWorld();
            Assert.AreEqual(level.RouteCount, level.Connected(plain));
            Assert.IsFalse(plain.Counts[0].OnRoad);
            var missed = new Simulation(plain, 5) { UseRoutes = true, ArrivalsPerMinute = level.Arrivals, Demand = level.DemandFor(plain) };
            for (int i = 0; i < 30 * 420; i++) missed.Step();
            Assert.GreaterOrEqual(missed.Arrived, level.TripsToFinish);
            Assert.AreEqual(0, missed.Tallies[0].Count);
            Assert.AreEqual(0, level.Stars(missed, direct.Cost(), plain), "the market has seen nobody");

            // By way of the market.
            Assert.IsNull(map.TryAdd(P(-260, 0), P(0, 120), T("s2"), true));
            Assert.IsNull(map.TryAdd(P(0, 120), P(260, 0), T("s2"), true));
            World world = map.ToWorld();
            Assert.IsTrue(world.Counts[0].OnRoad, "the corner is rounded off, and still within reach of the point");
            Assert.LessOrEqual(map.Cost(), level.Budget);
            var sim = new Simulation(world, 5) { UseRoutes = true, ArrivalsPerMinute = level.Arrivals, Demand = level.DemandFor(world) };
            int stars = 0;
            double when = -1;
            for (int i = 0; i < 30 * 600 && stars == 0; i++)
            {
                sim.Step();
                stars = level.Stars(sim, map.Cost(), world);
                if (stars > 0) when = sim.Time;
            }
            Tally t = sim.Tallies[0];
            TestContext.WriteLine("ACC past the market: cost " + map.Cost().ToString("0") + " of " + level.Budget + "; " + t.Count + " past, at most " + t.Best + " in three minutes of the " + t.Goal
                + " asked, met at " + t.MetAt.ToString("0") + " s; " + sim.Arrived + " journeys; stars " + stars + " at " + when.ToString("0") + " s");
            Assert.IsTrue(t.Met);
            Assert.Greater(stars, 0);
            Assert.GreaterOrEqual(when, t.MetAt, "no stars before the market had its traffic");
        }
    }
}
