using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Traffic.Sim;

namespace Traffic.Tests
{
    /// <summary>Parking bays painted behind shops, and hedges round the yards of homes: the player asked for both.</summary>
    public class YardTests
    {
        private const double Sq = EditableMap.ZoneSquare;

        private static World Built(EditableMap map)
        {
            World world = map.ToWorld();
            world.Lots = map.Lots(world.ZonedSquares);
            world.Doors = Driveways.Find(world);
            return world;
        }

        private static EditableMap Street()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(new Vec(-20 * Sq, 0), new Vec(20 * Sq, 0), RoadType.ById("s2"), true));
            return map;
        }

        private static double Length(Vec[] line)
        {
            return Math.Sqrt((line[1].X - line[0].X) * (line[1].X - line[0].X) + (line[1].Y - line[0].Y) * (line[1].Y - line[0].Y));
        }

        [Test]
        public void AShopsYardIsMarkedOutInParkingBays()
        {
            // One shop with two squares of yard behind it, north of the street.
            EditableMap map = Street();
            map.SetZone(0, 1, 0, 3, ZoneKind.Commercial);
            World world = Built(map);
            List<Vec[]> stripes = Yards.Stripes(world);
            Assert.Greater(stripes.Count, 10);
            // Every line is on the yard: behind the shop's own square, inside the lot's pavement.
            foreach (Vec[] line in stripes)
            {
                foreach (Vec p in line)
                {
                    Assert.Greater(p.Y, 1.5 * Sq, "paint on the shop's own square");
                    Assert.Less(p.Y, 3.5 * Sq - Yards.Margin + 1e-6);
                    Assert.LessOrEqual(Math.Abs(p.X), Sq / 2 - Yards.Margin + 1e-6);
                }
                Assert.AreEqual(Yards.BayDeep, Length(line), 1e-6, "one square wide: bays either side of one aisle");
                Assert.AreEqual(line[0].Y, line[1].Y, 1e-6, "they lie across the lot");
            }
            // Bays are a car's width apart, and an aisle is left down the middle.
            List<double> rows = stripes.Select(l => Math.Round(l[0].Y, 3)).Distinct().OrderBy(y => y).ToList();
            for (int k = 1; k < rows.Count; k++) Assert.AreEqual(Yards.BayWide, rows[k] - rows[k - 1], 1e-3);
            Assert.Greater(Sq - 2 * (Yards.Margin + Yards.BayDeep), 3.5, "room to drive between the two rows");

            // A shop with no yard has none, and neither does a home or a works.
            EditableMap plain = Street();
            plain.SetZone(-6, 1, -2, 1, ZoneKind.Commercial);
            plain.SetZone(2, 1, 4, 3, ZoneKind.Residential);
            plain.SetZone(8, 1, 10, 3, ZoneKind.Industrial);
            Assert.AreEqual(0, Yards.Stripes(Built(plain)).Count);

            // In a town every line is on the yard of some shop.
            EditableMap townMap;
            World town = ResidentTests.Town(3, out townMap);
            town.Doors = Driveways.Find(town);
            List<Vec[]> all = Yards.Stripes(town);
            Assert.Greater(all.Count, 200);
            foreach (Vec[] line in all)
            {
                var mid = new Vec((line[0].X + line[1].X) / 2, (line[0].Y + line[1].Y) / 2);
                Lot on = null;
                foreach (Lot lot in town.Lots)
                {
                    Vec low, high;
                    lot.Ground(out low, out high);
                    if (mid.X > low.X && mid.X < high.X && mid.Y > low.Y && mid.Y < high.Y) on = lot;
                }
                Assert.IsNotNull(on);
                Assert.AreEqual(ZoneKind.Commercial, on.Kind);
                double half = on.Size * Sq / 2;
                Assert.IsFalse(Math.Abs(mid.X - on.Middle.X) < half && Math.Abs(mid.Y - on.Middle.Y) < half, "paint under the building");
            }
        }

        [Test]
        public void AHomesYardHasAHedgeRoundIt()
        {
            // One home with two squares of yard behind it: a hedge along the back, and up each side to the back of the house.
            EditableMap map = Street();
            map.SetZone(0, 1, 0, 3, ZoneKind.Residential);
            World world = Built(map);
            List<Vec[]> runs = Yards.Hedges(world);
            Assert.AreEqual(3, runs.Count);
            Vec[] back = runs.Single(r => Math.Abs(r[0].Y - r[1].Y) < 1e-6);
            Assert.AreEqual(3.5 * Sq, back[0].Y, 1e-6);
            Assert.AreEqual(Sq, Length(back), 1e-6);
            foreach (Vec[] side in runs.Where(r => r != back))
            {
                Assert.AreEqual(Sq / 2, Math.Abs(side[0].X), 1e-6, "on the line at the edge of the lot");
                Assert.AreEqual(3.5 * Sq, Math.Max(side[0].Y, side[1].Y), 1e-6, "from the back corner");
                // To the back of the house: of all the ground it will ever cover, as it grows.
                double x0, y0, x1, y1;
                world.Lots[0].Envelope(out x0, out y0, out x1, out y1);
                Assert.Less(Math.Min(side[0].Y, side[1].Y), y1 + Yards.Piece);
                Assert.Greater(Math.Min(side[0].Y, side[1].Y), y1 - 1e-6, "not beside the house");
            }

            // Two homes side by side share the hedge between them, and the hedge along their backs is one.
            map.SetZone(1, 1, 1, 3, ZoneKind.Residential);
            runs = Yards.Hedges(Built(map));
            Assert.AreEqual(4, runs.Count);
            Assert.AreEqual(2 * Sq, Length(runs.Single(r => Math.Abs(r[0].Y - r[1].Y) < 1e-6)), 1e-6);
            Assert.AreEqual(3, runs.Count(r => Math.Abs(r[0].X - r[1].X) < 1e-6), "three sides for two homes");
            // Shops and works have none.
            EditableMap plain = Street();
            plain.SetZone(-6, 1, -2, 3, ZoneKind.Commercial);
            plain.SetZone(8, 1, 10, 3, ZoneKind.Industrial);
            Assert.AreEqual(0, Yards.Hedges(Built(plain)).Count);
        }

        [Test]
        public void HedgesKeepOffDrivewaysAlleysAndRoads()
        {
            // A town with avenues, and one with homes behind shops, where alleys run along the lines between lots.
            foreach (bool alleys in new[] { false, true })
            {
                EditableMap map;
                World world = ResidentTests.Town(3, out map, !alleys, alleys);
                world.Doors = Driveways.Find(world);
                List<Vec[]> runs = Yards.Hedges(world);
                Assert.Greater(runs.Count, alleys ? 10 : 40);
                if (alleys) Assert.Greater(world.Alleys.Count, 10);
                var keepOff = new List<Vec>();
                foreach (Door door in world.Doors)
                {
                    foreach (Paving strip in door.Strips) keepOff.AddRange(strip.Line);
                    if (door.Berths == null) continue;
                    foreach (Berth berth in door.Berths)
                    {
                        foreach (Vec[] line in new[] { berth.In, berth.Tail, berth.Back, berth.Leave })
                        {
                            if (line != null) keepOff.AddRange(line);
                        }
                    }
                }
                foreach (Alley alley in world.Alleys) keepOff.AddRange(alley.Line);
                var seen = new HashSet<string>();
                foreach (Vec[] run in runs)
                {
                    bool level = Math.Abs(run[0].Y - run[1].Y) < 1e-6;
                    Assert.IsTrue(level || Math.Abs(run[0].X - run[1].X) < 1e-6, "a hedge runs along the grid");
                    // On a line between squares.
                    double line = (level ? run[0].Y : run[0].X) / Sq - 0.5;
                    Assert.AreEqual(Math.Round(line), line, 1e-6);
                    int pieces = (int)Math.Round(Length(run) / Yards.Piece);
                    Assert.Greater(pieces, 0);
                    for (int k = 0; k < pieces; k++)
                    {
                        double t = (k + 0.5) / pieces;
                        var mid = new Vec(run[0].X + (run[1].X - run[0].X) * t, run[0].Y + (run[1].Y - run[0].Y) * t);
                        Assert.IsTrue(seen.Add(Math.Round(mid.X, 2) + "," + Math.Round(mid.Y, 2)), "two hedges in one place");
                        foreach (Vec p in keepOff)
                        {
                            Assert.Greater((p.X - mid.X) * (p.X - mid.X) + (p.Y - mid.Y) * (p.Y - mid.Y), 1.5 * 1.5, "a hedge across a driveway or an alley");
                        }
                        // Beside a home's ground: on its edge, or its neighbor's.
                        bool beside = false;
                        foreach (Lot lot in world.Lots)
                        {
                            if (lot.Kind != ZoneKind.Residential) continue;
                            Vec low, high;
                            lot.Ground(out low, out high);
                            bool inX = mid.X > low.X - 0.01 && mid.X < high.X + 0.01, inY = mid.Y > low.Y - 0.01 && mid.Y < high.Y + 0.01;
                            if (inX && inY && (Math.Abs(mid.X - low.X) < 0.01 || Math.Abs(mid.X - high.X) < 0.01 || Math.Abs(mid.Y - low.Y) < 0.01 || Math.Abs(mid.Y - high.Y) < 0.01)) beside = true;
                        }
                        Assert.IsTrue(beside, "a hedge that is on no home's edge");
                    }
                }
                // And none on a road: no lane's middle within a car's width of one.
                foreach (Lane lane in world.Lanes)
                {
                    for (double s = 0; s <= lane.Length; s += 3)
                    {
                        PathPose p = lane.Path.At(s);
                        foreach (Vec[] run in runs)
                        {
                            double x = Math.Max(Math.Min(run[0].X, run[1].X), Math.Min(p.X, Math.Max(run[0].X, run[1].X)));
                            double y = Math.Max(Math.Min(run[0].Y, run[1].Y), Math.Min(p.Y, Math.Max(run[0].Y, run[1].Y)));
                            Assert.Greater((p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y), 2.3 * 2.3, "a hedge at the edge of a lane");
                        }
                    }
                }
            }
        }
    }
}
