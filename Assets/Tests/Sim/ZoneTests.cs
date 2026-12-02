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
                for (int a = 0; a < lot.Size; a++)
                {
                    for (int b = 0; b < lot.Size; b++)
                    {
                        Assert.IsTrue(lot.J + b >= 1 && lot.J + b <= 3, "a lot on row " + (lot.J + b) + ": only the three rows next to the street develop");
                        Assert.IsTrue(covered.Add(EditableMap.ZoneKey(lot.I + a, lot.J + b)), "two lots on one square");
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
            var before = lots.Select(l => l.I + "," + l.J + "," + l.Size + "," + l.Seed).ToList();
            map.SetZone(-10, -6, 10, -1, ZoneKind.Commercial);
            map.SetZone(-10, 7, 10, 9, ZoneKind.Residential);
            var after = map.Lots().Where(l => l.Kind == ZoneKind.Residential).Select(l => l.I + "," + l.J + "," + l.Size + "," + l.Seed).ToList();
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
            int before = map.Lots().Sum(l => l.Size * l.Size);
            Assert.AreEqual(17 * 3, before);
            // A street north from the first, through the zoned ground: its column of squares is taken, and the lots re-form round it.
            Assert.IsNull(map.TryAdd(P(0, 0), P(0, 12 * Sq), RoadType.ById("s2"), true));
            List<Lot> lots = map.Lots();
            Assert.AreEqual(16 * 3, lots.Sum(l => l.Size * l.Size));
            foreach (Lot lot in lots) Assert.IsFalse(lot.I <= 0 && lot.I + lot.Size - 1 >= 0, "a lot across the new street");
            // The zoning is still there underneath: take the street away and the squares come back.
            Assert.AreEqual(ZoneKind.Industrial, map.ZoneAt(0, 2));
            Assert.IsTrue(map.RemoveNear(P(0, 8 * Sq)));
            Assert.AreEqual(17 * 3, map.Lots().Sum(l => l.Size * l.Size));
            // Buildings come in three sizes on industrial ground, given the room.
            var big = Street();
            big.SetZone(-18, 1, 18, 3, ZoneKind.Industrial);
            CollectionAssert.AreEquivalent(new[] { 1, 2, 3 }, big.Lots().Select(l => l.Size).Distinct().ToList());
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
            string saved = map.Serialize();
            EditableMap loaded = EditableMap.Parse(saved);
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
            Assert.AreEqual(0, EditableMap.Parse(map.Serialize()).Zones.Count);
        }
    }
}
