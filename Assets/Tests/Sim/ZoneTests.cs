using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Traffic.Sim;

namespace Traffic.Tests
{
    public class ZoneTests
    {
        private const double Sq = EditableMap.ZoneSquare;

        private static Vec P(double x, double y)
        {
            return new Vec(x, y);
        }

        /// <summary>A street along the grid, east to west through the middle of the map, 20 squares each way.</summary>
        private static EditableMap Street(string kind = "s2")
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-20 * Sq, 0), P(20 * Sq, 0), RoadType.ById(kind), true));
            return map;
        }

        /// <summary>How many squares a lot takes up, yard included.</summary>
        private static int Squares(Lot lot)
        {
            int i0, j0, i1, j1;
            lot.Squares(out i0, out j0, out i1, out j1);
            return (i1 - i0 + 1) * (j1 - j0 + 1);
        }

        /// <summary>Everything about a lot that shows: where its building is, how big, how deep, which way it faces and which building it is.</summary>
        private static string Told(Lot lot)
        {
            return lot.Kind + " " + lot.I + "," + lot.J + " x" + lot.Size + " +" + lot.Deep + " facing " + lot.Quarter + " no. " + lot.Seed;
        }

        [Test]
        public void AHomeAndTheZonedGroundBehindItAreOneLot()
        {
            // The player's words: two homes one behind the other "should be a longer, like a 1x2 kind of zone thing, or
            // 1x3... that has to become like one unit". They were two houses, the back one with a driveway past the front one.
            EditableMap map = Street();
            map.SetZone(0, 1, 0, 3, ZoneKind.Residential);
            List<Lot> lots = map.Lots();
            Assert.AreEqual(1, lots.Count, "three squares back from the street are one lot");
            Assert.AreEqual(1, lots[0].Size);
            Assert.AreEqual(2, lots[0].Deep);
            Assert.AreEqual(1, lots[0].J, "and the house is at the street");
            Assert.AreEqual(Sq, lots[0].Middle.Y, 1e-6);
            Vec low, high;
            lots[0].Ground(out low, out high);
            Assert.AreEqual(0.5 * Sq, low.Y, 1e-6);
            Assert.AreEqual(3.5 * Sq, high.Y, 1e-6);
            Assert.AreEqual(Sq, high.X - low.X, 1e-6);

            // Zoned a square at a time from the street back, the same house keeps its place and its yard grows.
            map.SetZone(4, 1, 4, 1, ZoneKind.Residential);
            Lot house = map.Lots().Single(l => l.I == 4);
            Assert.AreEqual(0, house.Deep);
            map.SetZone(4, 2, 4, 2, ZoneKind.Residential);
            Lot longer = map.Lots().Single(l => l.I == 4);
            Assert.AreEqual(1, longer.Deep);
            Assert.AreEqual(house.Seed, longer.Seed, "the same building");
            Assert.AreEqual(house.J, longer.J);
            map.SetZone(4, 3, 4, 3, ZoneKind.Residential);
            Assert.AreEqual(2, map.Lots().Single(l => l.I == 4).Deep);

            // A house built two squares back comes forward to the street when the square in front of it is zoned.
            map.SetZone(8, 2, 8, 2, ZoneKind.Residential);
            Assert.AreEqual(2, map.Lots().Single(l => l.I == 8).J);
            map.SetZone(8, 1, 8, 1, ZoneKind.Residential);
            Lot forward = map.Lots().Single(l => l.I == 8);
            Assert.AreEqual(1, forward.J);
            Assert.AreEqual(1, forward.Deep);

            // Homes zoned behind a row of shops are lots of their own, with the shops across their front.
            map.SetZone(-8, 1, -4, 1, ZoneKind.Commercial);
            map.SetZone(-8, 2, -4, 3, ZoneKind.Residential);
            lots = map.Lots();
            Assert.IsTrue(lots.Where(l => l.Kind == ZoneKind.Commercial).All(l => l.Fronts && l.Deep == 0));
            List<Lot> behind = lots.Where(l => l.Kind == ZoneKind.Residential && l.I <= -4).ToList();
            Assert.Greater(behind.Count, 0);
            Assert.IsTrue(behind.All(l => !l.Fronts && l.J == 2));
        }

        [Test]
        public void WhatIsBuiltStaysBuilt()
        {
            // The player: "whenever I place one zone, it changes the building in each other zone". Squares zoned one at a
            // time, in any order: a building that stands is never changed by a square zoned somewhere else. (The one thing
            // that moves a building is ground zoned right in front of it, which brings it forward to the road.)
            EditableMap map = Street();
            var order = new List<int>();
            for (int i = -15; i <= 15; i++) for (int j = 1; j <= 3; j++) order.Add(i * 10 + j);
            var rng = new Rng(11);
            for (int k = order.Count - 1; k > 0; k--)
            {
                int other = rng.Int(k + 1), keep = order[k];
                order[k] = order[other];
                order[other] = keep;
            }
            List<Lot> before = map.Lots();
            foreach (int code in order)
            {
                int j = ((code % 10) + 10) % 10, i = (code - j) / 10;
                map.SetZone(i, j, i, j, ZoneKind.Commercial);
                List<Lot> now = map.Lots();
                foreach (Lot was in before)
                {
                    if (was.I == i && was.J == j + 1) continue;
                    Lot still = now.FirstOrDefault(l => l.I == was.I && l.J == was.J);
                    Assert.IsNotNull(still, "the building at " + was.I + "," + was.J + " went when " + i + "," + j + " was zoned");
                    Assert.AreEqual(was.Size, still.Size);
                    Assert.AreEqual(was.Seed, still.Seed);
                    Assert.AreEqual(was.Facing, still.Facing, 1e-9);
                    Assert.GreaterOrEqual(still.Deep, was.Deep);
                }
                before = now;
            }
            Assert.AreEqual(31 * 3, before.Sum(Squares), "and every square is in a lot");
            Assert.IsTrue(before.All(l => l.Size == 1 && l.J == 1), "squares placed one at a time make small lots, each at the street");

            // A street laid along the far side of them is nearer their back rows than their own street is. Zoned afresh,
            // that ground would front on the new street; built, it stays as it is.
            List<string> told = before.Select(Told).ToList();
            Assert.IsNull(map.TryAdd(P(-20 * Sq, 5 * Sq), P(20 * Sq, 5 * Sq), RoadType.ById("s2"), true));
            CollectionAssert.AreEqual(told, map.Lots().Select(Told).ToList());
            // Saved and read back, it is still as it is.
            EditableMap loaded = EditableMap.Parse(map.Serialize());
            CollectionAssert.AreEqual(told, loaded.Lots().Select(Told).ToList());
            // The same roads and zones with nothing built yet come out another way, which is why the lots are saved.
            var fresh = Street();
            Assert.IsNull(fresh.TryAdd(P(-20 * Sq, 5 * Sq), P(20 * Sq, 5 * Sq), RoadType.ById("s2"), true));
            fresh.SetZone(-15, 1, 15, 3, ZoneKind.Commercial);
            CollectionAssert.AreNotEqual(told, fresh.Lots().Select(Told).ToList());

            // Take a building's ground away and it goes; its neighbors do not.
            map.SetZone(0, 1, 0, 1, ZoneKind.None);
            List<string> left = map.Lots().Select(Told).ToList();
            Assert.AreEqual(told.Count - 1, left.Intersect(told).Count(), "every other building is as it was");
            Assert.IsFalse(map.Lots().Any(l => l.I == 0 && l.J == 1));
        }

        [Test]
        public void NoLotStandsWhereARoadCutsIntoItsSquare()
        {
            // The player sent a picture of shops standing in the bend of a road: a square counted as clear if the road
            // kept off its middle, so a curve or a slanted road took the corner off a lot. Now nothing is built on a
            // square that the pavement reaches more than a little way into anywhere.
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-20 * Sq, 0), P(20 * Sq, 0), RoadType.ById("s2"), true));
            // A street on the slant, and a curved avenue.
            Assert.IsNull(map.TryAdd(P(0, 0), P(10 * Sq, 10 * Sq), RoadType.ById("s2"), true));
            double r = 6 * Sq, k = Math.Sqrt(0.5);
            Assert.IsNull(map.TryAdd(P(-12 * Sq, 14 * Sq - r), P(-12 * Sq + r, 14 * Sq), RoadType.ById("a4"), true, P(-12 * Sq + r * k, 14 * Sq - r * k)));
            map.SetZone(-16, 1, 14, 16, ZoneKind.Commercial);
            List<Lot> lots = map.Lots();
            Assert.Greater(lots.Count, 30);
            World world = map.ToWorld();
            var built = new HashSet<long>();
            foreach (Lot lot in lots)
            {
                int i0, j0, i1, j1;
                lot.Squares(out i0, out j0, out i1, out j1);
                for (int i = i0; i <= i1; i++) for (int j = j0; j <= j1; j++) built.Add(EditableMap.ZoneKey(i, j));
            }
            // The middle of a lane is 6 ft inside the pavement, more than a road may overlap a square: so it is on no lot.
            int checkedPoints = 0;
            foreach (Lane lane in world.Lanes)
            {
                if (lane.Kind != LaneKind.Road) continue;
                for (double at = 0; at <= lane.Length; at += 1)
                {
                    PathPose p = lane.Path.At(at);
                    int i, j;
                    EditableMap.SquareAt(new Vec(p.X, p.Y), out i, out j);
                    Assert.IsFalse(built.Contains(EditableMap.ZoneKey(i, j)), "a lane runs over the lot's square " + i + "," + j);
                    checkedPoints++;
                }
            }
            Assert.Greater(checkedPoints, 500);
            // Lots still come right up beside the slanted street and the curve, on the squares they leave whole.
            Assert.IsTrue(built.Contains(EditableMap.ZoneKey(6, 3)) && built.Contains(EditableMap.ZoneKey(3, 6)));
            // And a road along the grid still leaves the row beside it, however wide: a five-lane avenue covers a meter and a half of it.
            EditableMap wide = Street("a4t");
            wide.SetZone(-5, 1, 5, 1, ZoneKind.Commercial);
            Assert.AreEqual(11, wide.Lots().Sum(Squares));
        }

        [Test]
        public void SquaresArePaintedAndClearedInRectangles()
        {
            var map = new EditableMap { Bound = 30 * Sq };
            Assert.AreEqual(12, map.SetZone(2, 1, 5, 3, ZoneKind.Residential));
            Assert.AreEqual(ZoneKind.Residential, map.ZoneAt(2, 1));
            Assert.AreEqual(ZoneKind.Residential, map.ZoneAt(5, 3));
            Assert.AreEqual(ZoneKind.None, map.ZoneAt(6, 3));
            // The corners can be given in any order, and painting what is already that zone changes nothing.
            Assert.AreEqual(0, map.SetZone(5, 3, 2, 1, ZoneKind.Residential));
            // Another zone painted over part of it replaces it there.
            Assert.AreEqual(4, map.SetZone(4, 1, 5, 2, ZoneKind.Commercial));
            Assert.AreEqual(ZoneKind.Commercial, map.ZoneAt(4, 2));
            Assert.AreEqual(ZoneKind.Residential, map.ZoneAt(3, 2));
            // Taking zoning away.
            Assert.AreEqual(12, map.SetZone(0, 0, 9, 9, ZoneKind.None));
            Assert.AreEqual(0, map.Zones.Count);
            // Nothing is zoned beyond the edge of the map.
            Assert.AreEqual(2 * 29 + 1, map.SetZone(-40, 0, 40, 0, ZoneKind.Industrial));
            // A point belongs to the square whose middle it is nearest.
            int i, j;
            EditableMap.SquareAt(P(2.4 * Sq, -0.6 * Sq), out i, out j);
            Assert.AreEqual(2, i);
            Assert.AreEqual(-1, j);
            Assert.AreEqual(2 * Sq, EditableMap.SquareMiddle(2, -1).X, 1e-9);
        }

        [Test]
        public void BuildingsGoUpWithinThreeSquaresOfAStreet()
        {
            // Homes zoned on the north side of a street, six squares deep and twenty-one wide.
            EditableMap map = Street();
            map.SetZone(-10, 0, 10, 6, ZoneKind.Residential);
            var squares = new List<ZonedSquare>();
            List<Lot> lots = map.Lots(squares);
            Assert.Greater(lots.Count, 10);
            var covered = new HashSet<long>();
            foreach (Lot lot in lots)
            {
                Assert.AreEqual(ZoneKind.Residential, lot.Kind);
                Assert.IsTrue(lot.Size >= 1 && lot.Size <= 3);
                Assert.AreEqual(-Math.PI / 2, lot.Facing, 1e-6, "its front faces the street, to the south");
                Assert.AreEqual((lot.I + (lot.Size - 1) / 2.0) * Sq, lot.Middle.X, 1e-6);
                // Its building stands next to the street, and the lot runs back from there as far as the street serves.
                Assert.AreEqual(1, lot.J, "the building is at the road");
                Assert.AreEqual(3, lot.Size + lot.Deep, "building and yard together are the three rows");
                Assert.IsTrue(lot.Fronts);
                int i0, j0, i1, j1;
                lot.Squares(out i0, out j0, out i1, out j1);
                for (int a = i0; a <= i1; a++)
                {
                    for (int b = j0; b <= j1; b++)
                    {
                        Assert.IsTrue(b >= 1 && b <= 3, "a lot on row " + b + ": only the three rows next to the street develop");
                        Assert.IsTrue(covered.Add(EditableMap.ZoneKey(a, b)), "two lots on one square");
                    }
                }
            }
            Assert.AreEqual(21 * 3, covered.Count, "every square within reach is built on");
            Assert.IsTrue(lots.Any(l => l.Size > 1), "some lots are bigger than a square");
            // The street's own row of squares is under the pavement: it does not show as zoned, and nothing is built on it.
            Assert.IsTrue(map.RoadOn(0, 0));
            Assert.IsFalse(map.RoadOn(0, 1));
            Assert.AreEqual(21 * 6, squares.Count);
            Assert.AreEqual(21 * 3, squares.Count(s => s.Built));
            Assert.IsTrue(squares.All(s => s.J >= 1));

            // Zoning more ground somewhere else, or deeper, never rearranges the lots that are there.
            var before = lots.Select(l => l.I + "," + l.J + "," + l.Size + "," + l.Deep + "," + l.Seed).ToList();
            map.SetZone(-10, -6, 10, -1, ZoneKind.Commercial);
            map.SetZone(-10, 7, 10, 9, ZoneKind.Residential);
            var after = map.Lots().Where(l => l.Kind == ZoneKind.Residential).Select(l => l.I + "," + l.J + "," + l.Size + "," + l.Deep + "," + l.Seed).ToList();
            CollectionAssert.AreEquivalent(before, after);
            Assert.IsTrue(map.Lots().Where(l => l.Kind == ZoneKind.Commercial).All(l => Math.Abs(l.Facing - Math.PI / 2) < 1e-6), "the shops across the street face north, toward it");
            // And the same squares always make the same lots.
            CollectionAssert.AreEqual(map.Lots().Select(l => l.I * 1000 + l.J).ToList(), map.Lots().Select(l => l.I * 1000 + l.J).ToList());
        }

        [Test]
        public void OnlyAStreetOrAnAvenueOnTheGroundServesALot()
        {
            // A highway is not a street to live on.
            EditableMap highway = Street("h4d");
            highway.SetZone(-5, 2, 5, 4, ZoneKind.Residential);
            Assert.AreEqual(0, highway.Lots().Count);
            // Nor is a bridge: but a street on the ground beside it is.
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-20 * Sq, 0), P(20 * Sq, 0), RoadType.ById("s2"), true, null, 1));
            map.SetZone(-3, 1, 3, 2, ZoneKind.Commercial);
            Assert.AreEqual(0, map.Lots().Count);
            Assert.IsNull(map.TryAdd(P(-20 * Sq, 4 * Sq), P(20 * Sq, 4 * Sq), RoadType.ById("a4p"), true));
            List<Lot> lots = map.Lots();
            Assert.Greater(lots.Count, 0);
            Assert.IsTrue(lots.All(l => Math.Abs(l.Facing - Math.PI / 2) < 1e-6), "facing the avenue to the north, not the bridge");
            // With no road at all, zoned ground just waits.
            var empty = new EditableMap();
            empty.SetZone(0, 0, 4, 4, ZoneKind.Industrial);
            var waiting = new List<ZonedSquare>();
            Assert.AreEqual(0, empty.Lots(waiting).Count);
            Assert.AreEqual(25, waiting.Count);
            Assert.IsTrue(waiting.All(s => !s.Built));
        }

        [Test]
        public void ARoadLaidOverZonedGroundTakesItsSquares()
        {
            EditableMap map = Street();
            map.SetZone(-8, 1, 8, 3, ZoneKind.Industrial);
            int before = map.Lots().Sum(Squares);
            Assert.AreEqual(17 * 3, before);
            // A street north from the first, through the zoned ground: its column of squares is taken, and the lots re-form round it.
            Assert.IsNull(map.TryAdd(P(0, 0), P(0, 12 * Sq), RoadType.ById("s2"), true));
            List<Lot> lots = map.Lots();
            Assert.AreEqual(16 * 3, lots.Sum(Squares));
            foreach (Lot lot in lots)
            {
                int i0, j0, i1, j1;
                lot.Squares(out i0, out j0, out i1, out j1);
                Assert.IsFalse(i0 <= 0 && i1 >= 0, "a lot across the new street");
            }
            // The zoning is still there underneath: take the street away and the squares come back.
            Assert.AreEqual(ZoneKind.Industrial, map.ZoneAt(0, 2));
            Assert.IsTrue(map.RemoveNear(P(0, 8 * Sq)));
            Assert.AreEqual(17 * 3, map.Lots().Sum(Squares));
            // Buildings come in three sizes on industrial ground, given the room.
            var big = Street();
            big.SetZone(-18, 1, 18, 3, ZoneKind.Industrial);
            CollectionAssert.AreEquivalent(new[] { 1, 2, 3 }, big.Lots().Select(l => l.Size).Distinct().ToList());
        }

        [Test]
        public void TheBuildingOnALotCanBePickedAndTheLotStillBuildsUp()
        {
            // The player asked for it: "once it's placed, we can click it and pick from a menu or selection of options
            // that fit that zone and size of zone".
            EditableMap map = Street();
            map.SetZone(-6, 1, 6, 1, ZoneKind.Residential);
            map.SetZone(-6, -1, 6, -1, ZoneKind.Commercial);
            List<Lot> lots = map.Lots();
            Lot home = lots.First(l => l.Kind == ZoneKind.Residential && l.Size == 1);
            int count = Lot.Models(home.Kind, home.Size);
            Assert.AreEqual(Footprints.Levels[0].Length, count);
            Assert.AreEqual(-1, home.Model);
            Assert.AreEqual(Footprints.Pick(home.Kind, home.Size, 0, home.Seed), home.ModelAt(0), "left alone, its own number chooses");
            string plain = map.Serialize();
            // Flats, on a lot that started as a house: the lot is then as built up as flats are.
            int flats = Enumerable.Range(0, count).First(m => Lot.LevelOf(home.Kind, home.Size, m) == 2 && m != Footprints.Pick(home.Kind, home.Size, 2, home.Seed));
            Assert.IsTrue(map.SetModel(home.I, home.J, flats));
            Assert.IsFalse(map.SetModel(home.I, home.J, flats), "picking the same again changes nothing");
            Assert.IsFalse(map.SetModel(home.I, home.J, count), "there is no such building");
            Assert.IsFalse(map.SetModel(home.I + 100, home.J, 0), "nor any lot there");
            List<Lot> after = map.Lots();
            Lot picked = after.First(l => l.I == home.I && l.J == home.J);
            Assert.AreEqual(flats, picked.Model);
            Assert.AreEqual(2, picked.Level);
            Assert.AreEqual(flats, picked.ModelAt(picked.Level));
            CollectionAssert.AreEqual(Footprints.All[0][flats], picked.FootprintAt(2), "and the ground it covers is that building's");
            // Nothing else moved.
            CollectionAssert.AreEqual(lots.Where(l => l != home).Select(Told).ToList(), after.Where(l => l != picked).Select(Told).ToList());
            // It is saved, and reads back.
            string saved = map.Serialize();
            Assert.AreNotEqual(plain, saved);
            EditableMap loaded = EditableMap.Parse(saved);
            Lot read = loaded.Lots().First(l => l.I == home.I && l.J == home.J);
            Assert.AreEqual(flats, read.Model);
            Assert.AreEqual(2, read.Level);
            Assert.AreEqual(saved, loaded.Serialize());
            // Zoning more ground leaves it as picked.
            map.SetZone(-6, 2, 6, 3, ZoneKind.Residential);
            Assert.AreEqual(flats, map.Lots().First(l => l.I == home.I && l.J == home.J).Model);
            // A house picked for it brings it back down to a house.
            int house = Enumerable.Range(0, count).First(m => Lot.LevelOf(home.Kind, home.Size, m) == 0 && m != Footprints.Pick(home.Kind, home.Size, 0, home.Seed));
            Assert.IsTrue(map.SetModel(home.I, home.J, house));
            Lot down = map.Lots().First(l => l.I == home.I && l.J == home.J);
            Assert.AreEqual(0, down.Level);
            Assert.IsTrue(down.Picked);
            // It still builds up as the traffic runs: the player asked for that ("keep growing even after i pick a
            // building"). What it builds up into is the game's choice, and the house is what it was, not what it is.
            Assert.IsTrue(map.SetLevel(home.I, home.J, 1));
            Lot grown = map.Lots().First(l => l.I == home.I && l.J == home.J);
            Assert.AreEqual(1, grown.Level);
            Assert.IsFalse(grown.Picked);
            Assert.AreEqual(Footprints.Pick(home.Kind, home.Size, 1, home.Seed), grown.ModelAt(1));
            // Saved like that, it reads back built up, not as the house that was picked.
            Lot back = EditableMap.Parse(map.Serialize()).Lots().First(l => l.I == home.I && l.J == home.J);
            Assert.AreEqual(1, back.Level);
            Assert.IsFalse(back.Picked);
            // Picking the same house again puts the house back; handing the choice back changes what stands only while a pick stands.
            Assert.IsFalse(map.SetModel(home.I, home.J, -1), "nothing picked stands there now");
            Assert.IsTrue(map.SetModel(home.I, home.J, house));
            Assert.AreEqual(0, map.Lots().First(l => l.I == home.I && l.J == home.J).Level);
            Assert.IsTrue(map.SetModel(home.I, home.J, -1));
            Assert.IsFalse(map.SetModel(home.I, home.J, -1));
            Assert.AreEqual(-1, map.Lots().First(l => l.I == home.I && l.J == home.J).Model);
            // Every zone and size has buildings to pick from, at every level.
            foreach (ZoneKind kind in new[] { ZoneKind.Residential, ZoneKind.Commercial, ZoneKind.Industrial })
            {
                for (int size = 1; size <= 3; size++)
                {
                    Assert.Greater(Lot.Models(kind, size), 2, kind + " " + size);
                    for (int level = 0; level <= 2; level++)
                        Assert.IsTrue(Enumerable.Range(0, Lot.Models(kind, size)).Any(m => Lot.LevelOf(kind, size, m) == level), kind + " " + size + " at level " + level);
                }
            }
        }

        [Test]
        public void ClearingALotTakesItsBuildingAndItsYard()
        {
            // The player could not get rid of zones: "i need to be able to remove or delete zones on the map".
            EditableMap map = Street();
            map.SetZone(-6, 1, 6, 3, ZoneKind.Residential);
            map.SetZone(-3, 9, -2, 9, ZoneKind.Commercial);
            List<Lot> lots = map.Lots();
            Lot deep = lots.First(l => l.Deep > 0);
            int i0, j0, i1, j1;
            deep.Squares(out i0, out j0, out i1, out j1);
            int zoned = map.Zones.Count, squares = Squares(deep);
            Assert.Greater(squares, 1);
            // A click anywhere on it, its yard included, is on the lot.
            int yardI = deep.Quarter == 3 ? deep.I : i0, yardJ = deep.Quarter == 3 ? j1 : j0;
            Assert.AreEqual(deep.I, map.LotOn(yardI, yardJ).I);
            Assert.AreEqual(squares, map.ClearZone(yardI, yardJ));
            Assert.AreEqual(zoned - squares, map.Zones.Count);
            for (int i = i0; i <= i1; i++) for (int j = j0; j <= j1; j++) Assert.AreEqual(ZoneKind.None, map.ZoneAt(i, j));
            Assert.IsNull(map.LotOn(yardI, yardJ));
            List<Lot> after = map.Lots();
            Assert.AreEqual(lots.Count - 1, after.Count, "the other lots stand as they did");
            CollectionAssert.AreEqual(lots.Where(l => l != deep).Select(Told).ToList(), after.Select(Told).ToList());
            // A zoned square nothing is built on goes by itself, and bare ground has nothing to clear.
            Assert.IsNull(map.LotOn(-3, 9));
            Assert.AreEqual(1, map.ClearZone(-3, 9));
            Assert.AreEqual(ZoneKind.Commercial, map.ZoneAt(-2, 9));
            Assert.AreEqual(0, map.ClearZone(0, 15));
        }

        [Test]
        public void ZonesAreSavedWithTheDrawing()
        {
            EditableMap map = Street();
            string plain = map.Serialize();
            Assert.AreEqual(1, plain.Count(c => c == '|'), "a map with no zones saves as it always did");
            map.SetZone(-4, 1, 4, 2, ZoneKind.Residential);
            map.SetZone(-4, -2, -1, -1, ZoneKind.Commercial);
            map.SetZone(3, -3, 3, -1, ZoneKind.Industrial);
            Assert.AreEqual(2, map.Serialize().Count(c => c == '|'), "roads, then zones");
            // The lots that are built are saved after the zones, once there are some.
            List<Lot> lots = map.Lots();
            string saved = map.Serialize();
            Assert.AreEqual(3, saved.Count(c => c == '|'));
            EditableMap loaded = EditableMap.Parse(saved);
            CollectionAssert.AreEqual(lots.Select(Told).ToList(), loaded.Lots().Select(Told).ToList());
            Assert.AreEqual(map.Zones.Count, loaded.Zones.Count);
            foreach (KeyValuePair<long, ZoneKind> zone in map.Zones) Assert.AreEqual(zone.Value, loaded.Zones[zone.Key]);
            Assert.AreEqual(saved, loaded.Serialize());
            Assert.AreEqual(map.Lots().Count, loaded.Lots().Count);
            // Squares with negative numbers, as most are, come back where they were.
            Assert.AreEqual(ZoneKind.Commercial, loaded.ZoneAt(-4, -2));
            Assert.AreEqual(ZoneKind.Industrial, loaded.ZoneAt(3, -3));
            // A copy made to try a road on sees the same zones, and trying a road leaves them alone.
            Assert.AreEqual(map.Zones.Count, map.Clone().Zones.Count);
            Assert.IsNull(map.TryAdd(P(0, 0), P(0, 10 * Sq), RoadType.ById("s2"), false));
            Assert.AreEqual(saved, map.Serialize());
            // Clearing the map clears the zoning with the roads.
            map.Clear();
            Assert.AreEqual(0, map.Zones.Count);
            Assert.AreEqual(0, map.Built.Count);
            Assert.AreEqual(0, EditableMap.Parse(map.Serialize()).Zones.Count);
        }
    }
}
