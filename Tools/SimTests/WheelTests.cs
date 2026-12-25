using System;
using System.Collections.Generic;
using NUnit.Framework;
using Traffic.Sim;
using Traffic.Ui;

namespace Traffic.Tests
{
    /// <summary>The tools in a ring at the pointer, and what they save over going down to the toolbar.</summary>
    public class WheelTests
    {
        private static Vec P(double x, double y)
        {
            return new Vec(x, y);
        }

        [Test]
        public void EveryWayOutFromTheMiddlePicksTheToolThatLiesThatWay()
        {
            var wheel = new Wheel();
            wheel.OpenAt(800, 400, Audit.ScreenW, 700);
            for (int i = 0; i < Wheel.Ring.Length; i++)
            {
                WheelItem at = wheel.Place(i);
                double cx = at.X + at.W / 2, cy = at.Y + at.H / 2;
                // On the button, only halfway out to it, and a little past it: all the same tool.
                foreach (double f in new[] { 1.0, 0.55, 1.3 })
                {
                    WheelItem hit = wheel.ItemAt(wheel.X + (cx - wheel.X) * f, wheel.Y + (cy - wheel.Y) * f);
                    Assert.AreEqual(Wheel.Ring[i].Kind, hit.Kind, "direction " + i + " at " + f);
                    Assert.AreEqual(Wheel.Ring[i].Index, hit.Index, "direction " + i + " at " + f);
                }
            }
            // No two buttons overlap, or a name would be drawn over its neighbor.
            for (int i = 0; i < Wheel.Ring.Length; i++)
            {
                WheelItem a = wheel.Place(i), b = wheel.Place((i + 1) % Wheel.Ring.Length);
                Assert.IsTrue(a.X + a.W <= b.X || b.X + b.W <= a.X || a.Y + a.H <= b.Y || b.Y + b.H <= a.Y, "buttons " + i + " and the next overlap");
            }
            // The middle shuts it when there is no road there; far away is the map again.
            Assert.AreEqual(WheelKind.Shut, wheel.ItemAt(800, 400).Kind);
            Assert.AreEqual(WheelKind.None, wheel.ItemAt(800 + 400, 400).Kind);
            Assert.IsFalse(wheel.Contains(800, 400 - 300));
            wheel.Like = Wheel.Picture(RoadType.ById("a4"));
            Assert.AreEqual(WheelKind.Like, wheel.ItemAt(805, 396).Kind);
            wheel.Shut();
            Assert.IsFalse(wheel.Open);
            Assert.AreEqual(WheelKind.None, wheel.ItemAt(800, 400).Kind);
        }

        [Test]
        public void EveryToolOnTheWheelIsOneThePenHasAndEachIsThereOnce()
        {
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (WheelItem item in Wheel.Ring)
            {
                Assert.IsTrue(seen.Add(item.Kind + " " + item.Index));
                if (item.Kind == WheelKind.Tool) Assert.IsTrue(item.Index >= 0 && item.Index < Dock.ToolNames.Length);
                else Assert.IsTrue(item.Index >= 1 && item.Index < Dock.ZoneTitles.Length);
            }
            // And every tool on the toolbar has a key to show in its corner.
            Assert.AreEqual(Dock.ToolNames.Length, Dock.ToolKeys.Length);
            Assert.AreEqual(Dock.ToolNames.Length, Dock.ToolIcons.Length);
        }

        [Test]
        public void OpenedInACornerTheWheelIsStillAllOnTheScreen()
        {
            foreach (double[] at in new[] { new[] { 3.0, 3.0 }, new[] { Audit.ScreenW - 2, 4.0 }, new[] { 5.0, Audit.ScreenH }, new[] { Audit.ScreenW, Audit.ScreenH } })
            {
                var wheel = new Wheel();
                wheel.OpenAt(at[0], at[1], Audit.ScreenW, 690);
                for (int i = 0; i < Wheel.Ring.Length; i++)
                {
                    WheelItem b = wheel.Place(i);
                    Assert.IsTrue(b.X >= 0 && b.X + b.W <= Audit.ScreenW && b.Y >= 0 && b.Y + b.H <= 690, "button " + i + " opened at " + at[0] + ", " + at[1]);
                }
            }
        }

        [Test]
        public void MoreOfThisTakesUpTheKindOfRoadUnderThePointer()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-200, 0), P(200, 0), RoadType.ById("a4"), true));
            Assert.IsNull(map.TryAdd(P(0, -200), P(0, 200), RoadType.ById("s1"), true));
            var pen = new RoadPen { Map = map, Type = RoadType.ById("s2"), Tool = RoadPen.Bulldoze };
            pen.Hover(P(120, 2), 0.4);
            // Nothing on open ground.
            Assert.IsNull(pen.KindAt(P(120, 120)));
            Assert.IsFalse(pen.TakeKind(P(120, 120)));
            Assert.AreEqual(RoadPen.Bulldoze, pen.Tool);
            // On the avenue: the road tool, with the avenue in hand, and nothing on the map has changed.
            string before = map.Serialize();
            Assert.AreEqual("a4", pen.KindAt(P(120, 2)).Id);
            Assert.IsTrue(pen.TakeKind(P(120, 2)));
            Assert.AreEqual(RoadPen.Road, pen.Tool);
            Assert.AreEqual("a4", pen.Type.Id);
            Assert.AreEqual(before, map.Serialize());
            // And a road drawn next is one of those.
            pen.Limited = false;
            string refused;
            pen.Hover(P(-200, 150), 0.4);
            pen.Click(P(-200, 150), out refused);
            pen.Hover(P(-60, 150), 0.4);
            Assert.IsTrue(pen.Click(P(-60, 150), out refused), refused);
            Assert.AreEqual("a4", map.Segments[map.Segments.Count - 1].Type.Id);
            // From the one-way street it takes that instead, and leaves the roundabout shape, which has no kind.
            pen.Shape = RoadPen.Roundabout;
            Assert.IsTrue(pen.TakeKind(P(1, 120)));
            Assert.AreEqual("s1", pen.Type.Id);
            Assert.AreEqual(RoadPen.Straight, pen.Shape);
        }

        [Test]
        public void OverABuildingTheMiddlePicksItsLotWhateverToolIsOut()
        {
            const double Sq = EditableMap.ZoneSquare;
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(-20 * Sq, 0), P(20 * Sq, 0), RoadType.ById("s2"), true));
            map.SetZone(-8, 1, 8, 1, ZoneKind.Residential);
            map.SetZone(-8, -1, 8, -1, ZoneKind.Commercial);
            Lot shop = map.Lots().Find(l => l.Kind == ZoneKind.Commercial);
            string before = map.Serialize();
            for (int tool = 0; tool < Dock.ToolNames.Length; tool++)
            {
                var pen = new RoadPen { Map = map, Type = RoadType.ById("s2"), Tool = tool, Zoning = ZoneKind.None };
                pen.Hover(shop.Middle, 0.4);
                // On the street it is the road's turn, as near the houses as it is; on open ground there is nothing to change.
                Assert.IsNull(pen.LotAt(P(shop.Middle.X, 0)));
                Assert.IsFalse(pen.TakeLot(P(shop.Middle.X, 0)));
                Assert.IsFalse(pen.TakeLot(P(0, 6 * Sq)));
                Assert.AreEqual(tool, pen.Tool);
                // On the building: its lot is picked, so its card opens, and nothing on the map has changed.
                Lot under = pen.LotAt(shop.Middle);
                Assert.IsTrue(under != null && under.I == shop.I && under.J == shop.J);
                Assert.IsTrue(pen.TakeLot(shop.Middle));
                Assert.IsTrue(pen.LotPicked, Dock.ToolNames[tool]);
                Assert.AreSame(under, pen.PickedLot);
                Assert.AreEqual(before, map.Serialize());
                // The tool that was out is still out, before and after a building is chosen from the card.
                Assert.AreEqual(tool, pen.Tool);
                int other = (shop.ModelAt(0) + 1) % Lot.Models(shop.Kind, shop.Size);
                Assert.IsTrue(pen.SetLotModel(other));
                Assert.IsTrue(pen.SetLotModel(-1));
                map.SetLevel(shop.I, shop.J, 0);
                Assert.AreEqual(tool, pen.Tool);
                Assert.AreEqual(ZoneKind.None, pen.Zoning);
                Assert.IsTrue(pen.LotPicked);
                // Right-click shuts the card, and nothing else.
                pen.Back();
                Assert.IsFalse(pen.LotPicked);
                Assert.AreEqual(tool, pen.Tool);
                map.Lots();
            }
            before = map.Serialize();
            // The bulldozer, or Remove: a click beside the card shuts it and takes nothing; the next one is the tool's again.
            foreach (int tool in new[] { RoadPen.Bulldoze, RoadPen.Zone })
            {
                var pen = new RoadPen { Map = EditableMap.Parse(before), Type = RoadType.ById("s2"), Tool = tool, Zoning = ZoneKind.None };
                pen.Map.Lots();
                string why;
                pen.Hover(shop.Middle, 0.4);
                Assert.IsTrue(pen.TakeLot(shop.Middle));
                Assert.IsTrue(pen.Press(shop.Middle));
                pen.Drag(P(shop.Middle.X + 4 * Sq, shop.Middle.Y));
                Assert.IsFalse(pen.Release(out why));
                Assert.IsFalse(pen.LotPicked);
                Assert.AreEqual(before, pen.Map.Serialize());
                Assert.IsTrue(pen.Press(shop.Middle));
                Assert.IsTrue(pen.Release(out why));
                Assert.IsNull(pen.LotAt(shop.Middle));
            }
            // Drawing roads: change a building, and the very next click starts a road.
            var road = new RoadPen { Map = map, Type = RoadType.ById("s2") };
            string no;
            road.Hover(shop.Middle, 0.4);
            Assert.IsTrue(road.TakeLot(shop.Middle));
            road.Hover(P(0, 10 * Sq), 0.4);
            Assert.IsFalse(road.Press(P(0, 10 * Sq)));
            road.Click(P(0, 10 * Sq), out no);
            Assert.IsFalse(road.LotPicked);
            Assert.IsTrue(road.Busy);
            // And on the wheel itself: the middle is the building, before the road beside it.
            var wheel = new Wheel { Lot = shop, Like = Wheel.Picture(RoadType.ById("s2")) };
            wheel.OpenAt(800, 400, Audit.ScreenW, 700);
            Assert.AreEqual(WheelKind.Lot, wheel.ItemAt(805, 396).Kind);
            Assert.AreEqual(WheelKind.Tool, wheel.ItemAt(800, 400 - Wheel.Ry).Kind);
            wheel.Shut();
            Assert.IsNull(wheel.Lot);
        }

        [Test]
        public void ARoadHalfDrawnIsKeptWhileABuildingIsChanged([Values(RoadPen.Straight, RoadPen.Curve, RoadPen.Roundabout)] int shape)
        {
            const double Sq = EditableMap.ZoneSquare;
            string no;
            // The same clicks twice, with and without changing a building in between: the same road comes of it.
            var made = new List<string>();
            foreach (bool change in new[] { false, true })
            {
                var map = new EditableMap();
                Assert.IsNull(map.TryAdd(P(-20 * Sq, 0), P(20 * Sq, 0), RoadType.ById("s2"), true));
                map.SetZone(-8, -1, 8, -1, ZoneKind.Commercial);
                Lot shop = map.Lots().Find(l => l.Kind == ZoneKind.Commercial);
                var pen = new RoadPen { Map = map, Type = RoadType.ById("s1"), Shape = shape, Limited = true };
                Vec first = P(0, 14 * Sq), second = P(8 * Sq, 14 * Sq), third = shape == RoadPen.Roundabout ? P(2 * Sq, 14 * Sq) : P(16 * Sq, 22 * Sq);
                pen.Hover(first, 0.4);
                pen.Click(first, out no);
                if (shape != RoadPen.Roundabout)
                {
                    pen.Hover(second, 0.4);
                    pen.Click(second, out no);
                    Assert.IsNull(no);
                }
                Assert.IsTrue(pen.Busy);
                if (change)
                {
                    string before = map.Serialize();
                    int other = (shop.ModelAt(0) + 1) % Lot.Models(shop.Kind, shop.Size);
                    // Shut with a right-click, the road is still in hand; and so it is after a choice.
                    Assert.IsTrue(pen.TakeLot(shop.Middle));
                    Assert.IsTrue(pen.LotPicked && pen.Busy);
                    pen.Back();
                    Assert.IsTrue(!pen.LotPicked && pen.Busy);
                    Assert.IsTrue(pen.TakeLot(shop.Middle));
                    Assert.IsTrue(pen.SetLotModel(other));
                    Assert.IsTrue(pen.LotPicked && pen.Busy);
                    // Undone, as the game does it, the building is as it was and the road still in hand.
                    pen.ChangeTo(EditableMap.Parse(before, map));
                    Assert.AreEqual(before, pen.Map.Serialize());
                    Assert.IsTrue(!pen.LotPicked && pen.Busy);
                    Assert.IsTrue(pen.TakeLot(shop.Middle));
                }
                // The next click on the map is the road's, with the card still open.
                pen.Hover(third, 0.4);
                Assert.IsFalse(pen.Press(third));
                Assert.IsTrue(pen.Click(third, out no), no);
                Assert.IsFalse(pen.LotPicked);
                made.Add(pen.Map.Serialize());
                // Going back to a map with other roads lets go of what is in hand.
                if (shape == RoadPen.Roundabout) pen.Click(P(-14 * Sq, 14 * Sq), out no);
                Assert.IsTrue(pen.Busy);
                pen.ChangeTo(new EditableMap());
                Assert.IsFalse(pen.Busy);
            }
            Assert.AreEqual(made[0], made[1]);
        }

        [Test]
        public void TheWheelAndTheKeysAreLessWorkThanTheToolbar()
        {
            foreach (Job job in Audit.Jobs())
            {
                Assert.Greater(job.Bar.Travel, 300, job.Name);
                // The keys never move the pointer, and there is now a key for every one of these.
                Assert.IsNotNull(job.KeysNow, job.Name);
                Assert.Less(job.KeysNow.Seconds, job.Bar.Seconds, job.Name);
                Assert.Less(job.KeysNow.Travel, 1, job.Name);
                if (job.Wheel == null) continue;
                // The wheel costs a click more for each change of tool and saves most of the trip.
                Assert.Less(job.Wheel.Travel, job.Bar.Travel * 0.45, job.Name);
                Assert.Less(job.Wheel.Seconds, job.Bar.Seconds, job.Name);
                Assert.LessOrEqual(job.Wheel.Clicks, job.Bar.Clicks * 2, job.Name);
            }
        }
    }
}
