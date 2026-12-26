using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Traffic.Sim;

namespace Traffic.Tests
{
    /// <summary>
    /// Lots that stand back from their road. The player sent a picture of a works two squares off
    /// a bend, with a strip of pavement from each of its parking places fanning out across the
    /// grass to the road, and called it a glitch.
    /// </summary>
    public class SetBackTests
    {
        private const double Sq = EditableMap.ZoneSquare;

        private static Vec P(double i, double j)
        {
            return new Vec(i * Sq, j * Sq);
        }

        /// <summary>A street round a quarter turn, shops inside the bend and works outside it, two and three squares off the road.</summary>
        private static World Bend()
        {
            var map = new EditableMap();
            double k = Math.Sqrt(0.5);
            Assert.IsNull(map.TryAdd(P(-14, 0), P(0, 0), RoadType.ById("s2"), true));
            Assert.IsNull(map.TryAdd(P(0, 0), P(6, 6), RoadType.ById("s2"), true, P(6 * k, 6 - 6 * k)));
            Assert.IsNull(map.TryAdd(P(6, 6), P(6, 16), RoadType.ById("s2"), true));
            map.SetZone(-6, 2, 3, 8, ZoneKind.Commercial);
            map.SetZone(7, -3, 11, 4, ZoneKind.Industrial);
            map.SetZone(2, -5, 6, -3, ZoneKind.Industrial);
            World world = map.ToWorld();
            world.Lots = map.Lots(world.ZonedSquares);
            world.Doors = Driveways.Find(world);
            return world;
        }

        private static double Length(Vec[] line)
        {
            double sum = 0;
            for (int i = 1; i < line.Length; i++) sum += Math.Sqrt((line[i].X - line[i - 1].X) * (line[i].X - line[i - 1].X) + (line[i].Y - line[i - 1].Y) * (line[i].Y - line[i - 1].Y));
            return sum;
        }

        [Test]
        public void ALotThatStandsBackFromItsRoadHasOneDrivewayAndAnApron()
        {
            World world = Bend();
            int shared = 0, places = 0, longStrips = 0;
            foreach (Door door in world.Doors)
            {
                if (door.Berths == null || door.Bays || door.ByAlley) continue;
                // Nobody has a strip of pavement to each place across open ground: at most one long one.
                int longOnes = door.Strips.Count(s => s.Lane >= 0 && Length(s.Line) > 13);
                Assert.LessOrEqual(longOnes, 1, "a fan of driveways");
                longStrips += longOnes;
                if (!door.SharedDrive) continue;
                shared++;
                Lane lane = world.Lanes[door.Lane];
                Assert.AreEqual(2, door.Strips.Count, "a driveway and an apron");
                Paving drive = door.Strips[0], apron = door.Strips[1];
                // The driveway runs from the edge of the road, straight, most of the way to where the cars stand.
                Assert.AreEqual(door.Lane, drive.Lane);
                Assert.AreEqual(2, drive.Line.Length);
                Assert.Less(lane.Path.Project(drive.Line[0].X, drive.Line[0].Y).D, 3);
                Assert.Greater(Length(drive.Line), 6);
                Assert.Less(drive.Half, 2);
                // The apron lies across the front of the lot, square to the driveway, and every place is on it.
                Assert.AreEqual(-1, apron.Lane);
                double dx = drive.Line[1].X - drive.Line[0].X, dy = drive.Line[1].Y - drive.Line[0].Y, dl = Math.Sqrt(dx * dx + dy * dy);
                double ax = apron.Line[1].X - apron.Line[0].X, ay = apron.Line[1].Y - apron.Line[0].Y, al = Math.Sqrt(ax * ax + ay * ay);
                Assert.Less(Math.Abs(dx * ax + dy * ay) / (dl * al), 0.05);
                var stands = new List<PathPose>();
                foreach (Berth berth in door.Berths)
                {
                    places++;
                    PathPose p = Driveways.PoseIn(berth, berth.Stop);
                    stands.Add(p);
                    double along = ((p.X - apron.Line[0].X) * ax + (p.Y - apron.Line[0].Y) * ay) / al;
                    double off = Math.Abs((p.X - apron.Line[0].X) * ay - (p.Y - apron.Line[0].Y) * ax) / al;
                    Assert.Greater(along, 1, "a place off the end of the apron");
                    Assert.Less(along, al - 1);
                    Assert.Less(off, apron.Half - 0.5, "a place off the apron");
                    // It stands nose in, heading the way the driveway comes.
                    Assert.Greater((Math.Cos(p.H) * dx + Math.Sin(p.H) * dy) / dl, 0.98);
                    // Its way in begins beside the lane, and has no corner in it: a car drives it.
                    Assert.Less(lane.Path.Project(berth.In[0].X, berth.In[0].Y).D, 1);
                    for (int i = 2; i < berth.In.Length; i++)
                    {
                        double h0 = Math.Atan2(berth.In[i - 1].Y - berth.In[i - 2].Y, berth.In[i - 1].X - berth.In[i - 2].X), h1 = Math.Atan2(berth.In[i].Y - berth.In[i - 1].Y, berth.In[i].X - berth.In[i - 1].X);
                        Assert.Less(Math.Abs(Math.Atan2(Math.Sin(h1 - h0), Math.Cos(h1 - h0))), 0.75, "a corner in the way in");
                    }
                }
                // Side by side, a place's width apart or more: no two cars in one place.
                for (int a = 0; a < stands.Count; a++)
                    for (int b = a + 1; b < stands.Count; b++)
                        Assert.Greater(Math.Sqrt((stands[a].X - stands[b].X) * (stands[a].X - stands[b].X) + (stands[a].Y - stands[b].Y) * (stands[a].Y - stands[b].Y)), 2.5);
            }
            TestContext.WriteLine("ACC set back: lots with one driveway and an apron " + shared + ", places on aprons " + places + ", long driveways in all " + longStrips);
            Assert.Greater(shared, 3);
            Assert.Greater(places, shared);
        }

        [Test]
        public void ItsCarsComeAndGoByThatDriveway()
        {
            World world = Bend();
            var sim = new Simulation(world, 5) { ArrivalsPerMinute = 1, HomeStay = 60, AwayStay = 40, UseRoutes = true };
            // Homes for the works and shops to be visited from.
            sim.Settle();
            for (int i = 0; i < 30 * 60; i++) sim.Step();
            Assert.AreEqual(0, sim.Crashes);
        }
    }
}
