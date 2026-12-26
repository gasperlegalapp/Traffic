using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Traffic.Sim;

namespace Traffic.Tests
{
    /// <summary>
    /// What stands about a works (Yards.Works): the player asked for industry to "look dirtier,
    /// like with smoke stacks or other things".
    /// </summary>
    public class WorksTests
    {
        private const double Sq = EditableMap.ZoneSquare;

        /// <summary>A grid of streets, zoned in bands of homes, shops and works, the works with yards behind them.</summary>
        private static World Town()
        {
            var map = new EditableMap();
            for (int k = -12; k <= 12; k += 8)
            {
                Assert.IsNull(map.TryAdd(new Vec(-12 * Sq - 40, k * Sq), new Vec(12 * Sq + 40, k * Sq), RoadType.ById("s2"), true));
                Assert.IsNull(map.TryAdd(new Vec(k * Sq, -12 * Sq - 40), new Vec(k * Sq, 12 * Sq + 40), RoadType.ById("s2"), true));
            }
            map.SetZone(-11, -11, -5, 11, ZoneKind.Residential);
            map.SetZone(-3, -11, 3, 11, ZoneKind.Commercial);
            map.SetZone(5, -11, 11, 11, ZoneKind.Industrial);
            World world = map.ToWorld();
            world.Lots = map.Lots(world.ZonedSquares);
            world.Doors = Driveways.Find(world);
            return world;
        }

        private static double Off(Vec p, Vec a, Vec b)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y, l2 = dx * dx + dy * dy;
            double t = l2 < 1e-9 ? 0 : Math.Max(0, Math.Min(1, ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / l2));
            double x = a.X + dx * t - p.X, y = a.Y + dy * t - p.Y;
            return Math.Sqrt(x * x + y * y);
        }

        [Test]
        public void EveryWorksHasAStackAndNothingStandsInTheWay()
        {
            World world = Town();
            List<Yards.WorksThing> things = Yards.Works(world);
            var doorOf = world.Doors.ToDictionary(d => d.Lot);
            int works = 0, withStack = 0, withMore = 0;
            for (int i = 0; i < world.Lots.Count; i++)
            {
                Lot lot = world.Lots[i];
                var mine = things.Where(t => t.Lot == i).ToList();
                if (lot.Kind != ZoneKind.Industrial)
                {
                    Assert.AreEqual(0, mine.Count, "only a works has such things about it");
                    continue;
                }
                works++;
                if (mine.Any(t => t.Kind == Yards.WorksKind.Stack)) withStack++;
                if (mine.Count(t => t.Kind != Yards.WorksKind.Stack) >= 2) withMore++;
                Vec low, high;
                lot.Ground(out low, out high);
                double bx0, by0, bx1, by1;
                lot.Envelope(out bx0, out by0, out bx1, out by1);
                Door door = doorOf[i];
                foreach (Yards.WorksThing t in mine)
                {
                    // On the lot's own ground, and not on its building at any size it will ever be.
                    Assert.Greater(t.At.X, low.X);
                    Assert.Less(t.At.X, high.X);
                    Assert.Greater(t.At.Y, low.Y);
                    Assert.Less(t.At.Y, high.Y);
                    // (A stack may be built into the back wall, where there is no room behind it.)
                    if (t.Kind != Yards.WorksKind.Stack) Assert.IsFalse(t.At.X > bx0 && t.At.X < bx1 && t.At.Y > by0 && t.At.Y < by1, "something stands in the building");
                    // Not on a driveway, nor where a car stands or drives to its place.
                    foreach (Paving strip in door.Strips)
                        for (int k = 1; k < strip.Line.Length; k++) Assert.Greater(Off(t.At, strip.Line[k - 1], strip.Line[k]), strip.Half + 0.5, "something stands on a driveway");
                    if (door.Berths != null)
                        foreach (Berth berth in door.Berths)
                            for (int k = 1; k < berth.In.Length; k++) Assert.Greater(Off(t.At, berth.In[k - 1], berth.In[k]), 1.6, "something stands in a car's way");
                    // A stack is as tall as a stack, and no taller than looks right beside the buildings.
                    if (t.Kind == Yards.WorksKind.Stack)
                    {
                        Assert.Greater(t.Size, 9);
                        Assert.Less(t.Size, 24);
                    }
                }
                // No two of them in the same place.
                for (int a = 0; a < mine.Count; a++)
                    for (int b = a + 1; b < mine.Count; b++)
                        Assert.Greater(Math.Sqrt((mine[a].At.X - mine[b].At.X) * (mine[a].At.X - mine[b].At.X) + (mine[a].At.Y - mine[b].At.Y) * (mine[a].At.Y - mine[b].At.Y)), 1.5);
            }
            TestContext.WriteLine("ACC works: " + works + " of them, " + withStack + " with a stack, " + withMore + " with more than that about them; " + things.Count + " things in all");
            Assert.Greater(works, 20);
            Assert.Greater(withStack, works * 0.75, "most works have a stack");
            Assert.Greater(withMore, works * 0.3, "and those with a yard have more");
        }

        [Test]
        public void TheyStayWhereTheyAreWhenTheTownIsBuiltAgain()
        {
            List<Yards.WorksThing> once = Yards.Works(Town()), again = Yards.Works(Town());
            Assert.AreEqual(once.Count, again.Count);
            for (int i = 0; i < once.Count; i++)
            {
                Assert.AreEqual(once[i].Kind, again[i].Kind);
                Assert.AreEqual(once[i].At.X, again[i].At.X);
                Assert.AreEqual(once[i].At.Y, again[i].At.Y);
            }
        }
    }
}
