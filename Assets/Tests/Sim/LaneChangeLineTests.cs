using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Traffic.Sim;

namespace Traffic.Tests
{
    /// <summary>
    /// A lane change is over by the stop line. Drivers may begin one 20 m from the line, and it
    /// takes them two to three and a half seconds, which at 40 mph is 32 to 58 m of road: so
    /// twenty to fifty cars an hour in a town carried the move on through the intersection, a
    /// meter and more off the line they were counted on. Somebody waiting to turn across them
    /// stands a meter short of that line. The player asked for it to be fixed.
    /// </summary>
    public class LaneChangeLineTests
    {
        /// <summary>A town of nine blocks with avenues through it, its people driving to work and back, and traffic from outside.</summary>
        private static Simulation Town(uint seed)
        {
            EditableMap map;
            World world = ResidentTests.Town(3, out map, true);
            var sim = new Simulation(world, seed) { ArrivalsPerMinute = 2, UseRoutes = true, HomeStay = 90, AwayStay = 60 };
            sim.Settle();
            return sim;
        }

        [Test]
        public void ALaneChangeIsOverByTheStopLine()
        {
            int crossed = 0, askew = 0, late = 0, crashes = 0;
            double worst = 0;
            foreach (uint seed in new uint[] { 1, 2 })
            {
                Simulation sim = Town(seed);
                World world = sim.World;
                var seen = new HashSet<long>();
                var changing = new HashSet<int>();
                for (int i = 0; i < 30 * 60 * 10; i++)
                {
                    sim.Step();
                    foreach (Car c in sim.Cars)
                    {
                        Lane lane = world.Lanes[c.Lane];
                        if (lane.Kind == LaneKind.Road)
                        {
                            // A move begun with the stop line under 45 m off, at 20 mph or more: these are the ones that used to run on.
                            bool was = changing.Contains(c.Id);
                            if (c.ChangingLanes && !was)
                            {
                                changing.Add(c.Id);
                                if (lane.Connectors != null && world.Nodes[lane.Node].Controlled && lane.Length - c.S - c.Len / 2 < 45 && c.V > 9)
                                    late++;
                            }
                            else if (!c.ChangingLanes && was) changing.Remove(c.Id);
                            continue;
                        }
                        if (!world.Nodes[lane.Node].Controlled || c.Crashed || c.Mid || c.CrossLine != null) continue;
                        if (!seen.Add(c.Id * 100000L + lane.Id)) continue;
                        // Just over the line: on the line it is counted on, or still coming over to it?
                        crossed++;
                        worst = Math.Max(worst, Math.Abs(c.Lat));
                        if (Math.Abs(c.Lat) > 0.3) askew++;
                    }
                }
                crashes += sim.Crashes;
            }
            TestContext.WriteLine("ACC lane changes and the stop line: " + crossed + " crossed a stop line, " + askew + " of them still moving over (the furthest off " + worst.ToString("0.00")
                + " m); " + late + " moves begun under 45 m from the line at speed; crashes " + crashes);
            Assert.AreEqual(0, crashes);
            Assert.Greater(crossed, 1500);
            // (Ten of them in these twenty minutes, up to 2.2 m off.)
            Assert.AreEqual(0, askew, "a car crossed a stop line still changing lanes");
            // And it is not simply forbidden: drivers still get over on the way up to a light.
            Assert.Greater(late, 20, "nobody changes lanes on the way up to a light any more");
        }
    }
}
