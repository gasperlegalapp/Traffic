using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Traffic.Sim;
using Traffic.Ui;

namespace Traffic.Tests
{
    /// <summary>
    /// A player who clicks at random: every tool of the pen, on the simple grid, wherever the
    /// dice say. It is how the faults below were found, each of which now has a test of its
    /// own: a save that did not read back as it was written, a bulldozer that left a map the
    /// game could not build, lanes that sent their cars the wrong way to merge, vehicles set
    /// down on top of one another at the edge of the map, and roads laid across each other
    /// with no junction. Whatever the player does, the map must still save, load, build and
    /// carry traffic.
    /// </summary>
    public class RandomPlayerTests
    {
        private static readonly double Sq = RoadPen.SimpleGridFeet / 3.28084;
        private const double Edge = 600;

        private static Vec P(double x, double y)
        {
            return new Vec(x, y);
        }

        /// <summary>Everything the pen knows about the road in hand.</summary>
        private static object Hand(RoadPen pen)
        {
            return typeof(RoadPen).GetMethod("InHandNow", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(pen, null);
        }

        private static string Cleared(RoadPen pen, string what)
        {
            pen.ClearMap();
            Assert.IsTrue(pen.Busy, what);
            Assert.AreEqual(0, pen.Map.Segments.Count, what);
            return pen.Map.Serialize();
        }

        /// <summary>
        /// Roads drawn at random over a random town, with undo and redo pressed in the middle of
        /// them: the road stays in hand, and the same click again lays exactly the same stretch.
        /// Undoing roads older than the one in hand keeps that in hand too, and it can be drawn on.
        /// </summary>
        [Test]
        public void UndoInTheMiddleOfARoad([Range(1, 6)] int seed)
        {
            var rng = new Random(seed * 77);
            EditableMap town = Town(seed, 40);
            var pen = new RoadPen { Map = town, Type = RoadType.ById("s2"), Limited = true };
            string no;
            int stretches = 0, after = 0, onBare = 0, onAfter = 0;
            for (int road = 0; road < 25; road++)
            {
                pen.Cancel();
                pen.Type = RoadType.Toolbar[rng.Next(RoadType.Toolbar.Length)];
                pen.Shape = rng.Next(3) == 0 ? RoadPen.Curve : RoadPen.Straight;
                var past = new List<string> { pen.Map.Serialize() };
                var ends = pen.Map.LaneEnds();
                Vec p = ends.Count > 0 && rng.Next(2) == 0 ? ends[rng.Next(ends.Count)].At : pen.Map.Nodes.Count > 0 && rng.Next(2) == 0 ? pen.Map.Nodes[rng.Next(pen.Map.Nodes.Count)] : P(rng.Next(-30, 31) * Sq, rng.Next(-30, 31) * Sq);
                pen.Hover(p, 0.6);
                pen.Click(p, out no);
                for (int c = 0; c < 4; c++)
                {
                    p = P(p.X + rng.Next(-8, 9) * Sq, p.Y + rng.Next(-8, 9) * Sq);
                    string what = "seed " + seed + " road " + road + " click " + c, before = pen.Map.Serialize();
                    pen.Hover(p, 0.6);
                    if (!pen.Click(p, out no)) continue;
                    stretches++;
                    string laid = pen.Map.Serialize();
                    past.Add(laid);
                    pen.ChangeTo(EditableMap.Parse(before, pen.Map), false);
                    Assert.IsTrue(pen.Busy, what);
                    Assert.AreEqual(before, pen.Map.Serialize(), what);
                    if (rng.Next(2) == 0) pen.ChangeTo(EditableMap.Parse(laid, pen.Map), true);
                    else
                    {
                        pen.Hover(p, 0.6);
                        Assert.IsTrue(pen.Click(p, out no), what + ": " + no);
                    }
                    Assert.IsTrue(pen.Busy, what);
                    Assert.AreEqual(laid, pen.Map.Serialize(), what);
                    // Another tool used in the middle of the road, wherever it lands, and that undone: the road is in hand just as it was.
                    object hand = Hand(pen);
                    {
                        int other = new[] { RoadPen.Bulldoze, RoadPen.Replace, RoadPen.Move, RoadPen.Lane }[rng.Next(4)];
                        Vec at = rng.Next(2) == 0 ? p : pen.Map.Nodes[rng.Next(pen.Map.Nodes.Count)], to = P(at.X + rng.Next(-2, 3) * Sq, at.Y + rng.Next(-2, 3) * Sq);
                        pen.Tool = other;
                        pen.Hover(at, 0.6);
                        bool used;
                        if (pen.Press(at))
                        {
                            pen.Drag(to);
                            pen.Hover(to, 0.6);
                            used = pen.Release(out no);
                        }
                        else used = pen.Click(at, out no);
                        if (other == RoadPen.Lane && pen.Picked && !used) used = pen.AddLane(out no);
                        Assert.IsTrue(pen.Waiting && !pen.Busy, what);
                        pen.Tool = RoadPen.Road;
                        Assert.IsTrue(pen.Busy, what);
                        // Drawn on from there, whatever has been done to the road it starts from.
                        string usedText = pen.Map.Serialize();
                        Vec on = P(p.X + rng.Next(-6, 7) * Sq, p.Y + rng.Next(-6, 7) * Sq);
                        pen.Hover(on, 0.6);
                        if (used && pen.Click(on, out no))
                        {
                            pen.Map.ToWorld();
                            pen.ChangeTo(EditableMap.Parse(usedText, pen.Map), false);
                            onAfter++;
                        }
                        if (used) pen.ChangeTo(EditableMap.Parse(laid, pen.Map), false);
                        else Assert.AreEqual(laid, pen.Map.Serialize(), what);
                        Assert.AreEqual(laid, pen.Map.Serialize(), what);
                        if (pen.Shape == RoadPen.Straight) Assert.AreEqual(hand, Hand(pen), what + " tool " + other);
                    }
                    // The map cleared under the road in hand: it can be drawn on, and all of that undone.
                    string bare = Cleared(pen, what);
                    Vec q = P(p.X + (c % 2 == 0 ? 6 : -6) * Sq, p.Y);
                    pen.Hover(q, 0.6);
                    bool drawn = pen.Click(q, out no);
                    if (!drawn && pen.Shape == RoadPen.Curve)
                    {
                        // On open ground a curve is pointed first, and swept round with the next click.
                        q = P(q.X + (c % 2 == 0 ? 6 : -6) * Sq, q.Y + 6 * Sq);
                        pen.Hover(q, 0.6);
                        drawn = pen.Click(q, out no);
                    }
                    if (drawn)
                    {
                        pen.Map.ToWorld();
                        pen.ChangeTo(EditableMap.Parse(bare, pen.Map), false);
                        onBare++;
                    }
                    pen.ChangeTo(EditableMap.Parse(laid, pen.Map), false);
                    Assert.IsTrue(pen.Busy, what);
                    Assert.AreEqual(laid, pen.Map.Serialize(), what);
                }
                // A new road started where this one was, and all of this one undone under it.
                pen.Cancel();
                pen.Hover(p, 0.6);
                pen.Click(p, out no);
                for (int k = past.Count - 2; k >= 0; k--)
                {
                    pen.ChangeTo(EditableMap.Parse(past[k], pen.Map), false);
                    Assert.IsTrue(pen.Busy);
                    pen.Hover(P(p.X + 6 * Sq, p.Y), 0.6);
                }
                for (int c = 0; c < 3; c++)
                {
                    p = P(p.X + rng.Next(-6, 7) * Sq, p.Y + rng.Next(-6, 7) * Sq);
                    pen.Hover(p, 0.6);
                    if (pen.Click(p, out no)) after++;
                }
                string now = pen.Map.Serialize();
                pen.Map.ToWorld();
                Assert.AreEqual(now, EditableMap.Parse(now, Edge).Serialize(), "seed " + seed + " road " + road);
            }
            Assert.Greater(stretches, 10);
            Assert.Greater(onBare, stretches * 3 / 4);
            Assert.Greater(onAfter, stretches / 6);
            Assert.Greater(after, 5);
        }

        /// <summary>One town, built by so many random actions. Fails the test at the first thing that goes wrong.</summary>
        private static EditableMap Town(int seed, int steps)
        {
            var rng = new Random(seed);
            var map = new EditableMap { Bound = Edge };
            var pen = new RoadPen { Map = map, Type = RoadType.ById("s2"), Limited = true };
            const double pixel = 0.6;
            RoadType[] kinds = RoadType.Toolbar;
            Func<Vec> anywhere = () => P(Math.Round((rng.NextDouble() * 2 - 1) * 36) * Sq, Math.Round((rng.NextDouble() * 2 - 1) * 36) * Sq);
            Func<Vec> onRoad = () =>
            {
                if (map.Segments.Count == 0) return anywhere();
                EditSegment s = map.Segments[rng.Next(map.Segments.Count)];
                double t = rng.NextDouble();
                Vec a = map.Nodes[s.A], b = map.Nodes[s.B];
                if (s.Curved) return rng.Next(2) == 0 ? s.Mid : a;
                return P(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
            };
            Func<Vec> somewhere = () =>
            {
                int k = rng.Next(10);
                if (k < 4 || map.Nodes.Count == 0) return anywhere();
                if (k < 6) return map.Nodes[rng.Next(map.Nodes.Count)];
                if (k < 8) return onRoad();
                var ends = map.LaneEnds();
                return ends.Count == 0 ? anywhere() : ends[rng.Next(ends.Count)].At;
            };
            for (int step = 0; step < steps; step++)
            {
                string before = map.Serialize(), what = "seed " + seed + " step " + step + ": ";
                string refused;
                int a = rng.Next(100);
                try
                {
                    if (a < 50)
                    {
                        pen.Tool = RoadPen.Road;
                        pen.Type = kinds[rng.Next(rng.Next(3) == 0 ? kinds.Length : 8)];
                        int sh = rng.Next(20);
                        pen.Shape = sh < 15 ? RoadPen.Straight : sh < 19 ? RoadPen.Curve : RoadPen.Roundabout;
                        int lv = rng.Next(25);
                        pen.Level = lv == 0 ? 1 : lv == 1 ? -1 : 0;
                        int clicks = pen.Shape == RoadPen.Roundabout ? 2 : 2 + rng.Next(3);
                        what += "road " + pen.Type.Id + " shape " + pen.Shape + " level " + pen.Level;
                        Vec p = somewhere();
                        for (int c = 0; c < clicks; c++)
                        {
                            if (c > 0)
                            {
                                // Mostly along the grid from the last point, as a player lays out a block.
                                int dir = rng.Next(10);
                                double len = (1 + rng.Next(pen.Shape == RoadPen.Roundabout ? 2 : 8)) * Sq;
                                if (dir < 4) p = P(p.X + (dir < 2 ? len : -len), p.Y);
                                else if (dir < 8) p = P(p.X, p.Y + (dir < 6 ? len : -len));
                                else p = somewhere();
                            }
                            what += " (" + Math.Round(p.X, 2) + "," + Math.Round(p.Y, 2) + ")";
                            pen.Hover(p, pixel);
                            pen.Click(p, out refused);
                            if (rng.Next(12) == 0) pen.Back();
                        }
                        pen.Cancel();
                    }
                    else if (a < 60)
                    {
                        pen.Tool = RoadPen.Bulldoze;
                        Vec p = onRoad();
                        // Now and then off the road, where it may be over zoned ground: a click there, or a drag.
                        if (rng.Next(3) == 0) p = P(p.X + (rng.Next(9) - 4) * Sq, p.Y + (rng.Next(9) - 4) * Sq);
                        what += "bulldoze (" + p.X + "," + p.Y + ")";
                        map.Lots();
                        pen.Hover(p, pixel);
                        // As the game does it: a press that takes hold is let go, and any other is a click.
                        if (pen.Press(p))
                        {
                            if (rng.Next(2) == 0) pen.Drag(P(p.X + (rng.Next(7) - 3) * Sq, p.Y + (rng.Next(7) - 3) * Sq));
                            pen.Release(out refused);
                        }
                        else pen.Click(p, out refused);
                    }
                    else if (a < 66)
                    {
                        pen.Tool = RoadPen.Replace;
                        pen.Type = kinds[rng.Next(kinds.Length)];
                        Vec p = onRoad();
                        what += "replace with " + pen.Type.Id + " (" + p.X + "," + p.Y + ")";
                        pen.Hover(p, pixel);
                        pen.Click(p, out refused);
                    }
                    else if (a < 80)
                    {
                        pen.Tool = RoadPen.Zone;
                        pen.Zoning = (ZoneKind)rng.Next(4);
                        Vec p = onRoad();
                        Vec q = P(p.X + (rng.Next(13) - 6) * Sq, p.Y + (rng.Next(13) - 6) * Sq);
                        what += "zone " + pen.Zoning;
                        map.Lots();
                        pen.Hover(p, pixel);
                        pen.Press(p);
                        pen.Drag(q);
                        pen.Hover(q, pixel);
                        pen.Release(out refused);
                        // A click on a building picks its lot: then one of the card's buttons, any of them.
                        if (pen.LotPicked)
                        {
                            Lot lot = pen.PickedLot;
                            int act = rng.Next(Lot.Models(lot.Kind, lot.Size) + 2) - 2;
                            what += ", then the card's " + act;
                            if (act == -2) pen.RemoveLot();
                            else pen.SetLotModel(act);
                            pen.Hover(q, pixel);
                        }
                    }
                    else if (a < 86)
                    {
                        pen.Tool = RoadPen.Move;
                        Vec p = rng.Next(2) == 0 && map.Nodes.Count > 0 ? map.Nodes[rng.Next(map.Nodes.Count)] : onRoad();
                        Vec q = P(p.X + (rng.Next(7) - 3) * Sq, p.Y + (rng.Next(7) - 3) * Sq);
                        what += "move (" + p.X + "," + p.Y + ") to (" + q.X + "," + q.Y + ")";
                        pen.Hover(p, pixel);
                        if (pen.Press(p))
                        {
                            pen.Drag(q);
                            pen.Hover(q, pixel);
                            pen.Release(out refused);
                        }
                    }
                    else if (a < 94)
                    {
                        pen.Tool = RoadPen.Lane;
                        Vec p = onRoad();
                        p = P(p.X + (rng.NextDouble() - 0.5) * 8, p.Y + (rng.NextDouble() - 0.5) * 8);
                        int act = rng.Next(7);
                        what += "lane tool, action " + act + " (" + p.X + "," + p.Y + ")";
                        pen.Hover(p, pixel);
                        pen.Press(p);
                        if (act == 6)
                        {
                            Vec q = onRoad();
                            pen.Drag(q);
                            pen.Hover(q, pixel);
                            pen.Release(out refused);
                        }
                        else
                        {
                            pen.Release(out refused);
                            pen.Hover(p, pixel);
                            bool[] exist, may;
                            if (!pen.Picked) { }
                            else if (act == 0) pen.AddLane(out refused);
                            else if (act == 1) pen.RemoveLane(out refused);
                            else if (act == 2) pen.AddMiddleLane(out refused);
                            else if (act == 3) pen.ReverseLane(out refused);
                            else if (pen.PickedTurns(out exist, out may))
                            {
                                int way = rng.Next(3);
                                if (exist[way]) pen.ToggleTurn(way, out refused);
                            }
                        }
                        pen.Hover(p, pixel);
                    }
                    else if (a >= 97)
                    {
                        // The count tool: a count point on a road, and now and then what it asks, or away with it again.
                        pen.Tool = RoadPen.Count;
                        Vec p = onRoad();
                        int act = rng.Next(4);
                        what += "count tool, action " + act + " (" + p.X + "," + p.Y + ")";
                        pen.Hover(p, pixel);
                        pen.Click(p, out refused);
                        if (pen.CountPicked < 0) { }
                        else if (act == 0) pen.StepCountGoal(1);
                        else if (act == 1) pen.StepCountTime(rng.Next(2) * 2 - 1);
                        else if (act == 2) pen.RemoveCount();
                        pen.Hover(p, pixel);
                    }
                    else
                    {
                        pen.Tool = RoadPen.Signs;
                        Vec p = onRoad();
                        int act = rng.Next(4);
                        what += "signs tool, action " + act + " (" + p.X + "," + p.Y + ")";
                        pen.Hover(p, pixel);
                        pen.Press(p);
                        pen.Release(out refused);
                        Control control;
                        bool automatic;
                        if (!pen.Picked) { }
                        else if (act == 0 && pen.PickedControl(out control, out automatic)) pen.SetControl((Control)rng.Next(7), out refused);
                        else if (act == 1) pen.StepSpeed(rng.Next(2) * 2 - 1, out refused);
                        else if (act == 2) pen.SetNoTurnOnRed(rng.Next(2) == 0, out refused);
                        else pen.UsualSpeed(out refused);
                        pen.Hover(p, pixel);
                    }
                    pen.Away(pixel);
                    string now = map.Serialize();
                    if (now == before) continue;
                    map.ToWorld();
                    Assert.AreEqual(now, EditableMap.Parse(now, Edge).Serialize(), what + ": the map does not read back as it was saved");
                    Assert.IsNull(Crossing(map), what + ": roads cross with no junction");
                }
                catch (AssertionException)
                {
                    throw;
                }
                catch (Exception e)
                {
                    Assert.Fail(what + ": " + e.GetType().Name + ": " + e.Message + "\nThe map before: " + before);
                }
            }
            return map;
        }

        /// <summary>The line a piece of road follows, as 17 points.</summary>
        private static List<Vec> Sample(EditableMap map, EditSegment s)
        {
            Vec a = map.Nodes[s.A], b = map.Nodes[s.B], m = s.Mid;
            var pts = new List<Vec>();
            double d = s.Curved ? 2 * (a.X * (m.Y - b.Y) + m.X * (b.Y - a.Y) + b.X * (a.Y - m.Y)) : 0;
            if (Math.Abs(d) < 1e-9)
            {
                for (int i = 0; i <= 16; i++) pts.Add(P(a.X + (b.X - a.X) * i / 16.0, a.Y + (b.Y - a.Y) * i / 16.0));
                return pts;
            }
            // The circle through its two ends and the point halfway along.
            double ux = ((a.X * a.X + a.Y * a.Y) * (m.Y - b.Y) + (m.X * m.X + m.Y * m.Y) * (b.Y - a.Y) + (b.X * b.X + b.Y * b.Y) * (a.Y - m.Y)) / d;
            double uy = ((a.X * a.X + a.Y * a.Y) * (b.X - m.X) + (m.X * m.X + m.Y * m.Y) * (a.X - b.X) + (b.X * b.X + b.Y * b.Y) * (m.X - a.X)) / d;
            double r = Geo.Hypot(a.X - ux, a.Y - uy), a0 = Math.Atan2(a.Y - uy, a.X - ux), am = Math.Atan2(m.Y - uy, m.X - ux), a1 = Math.Atan2(b.Y - uy, b.X - ux);
            double first = Math.Atan2(Math.Sin(am - a0), Math.Cos(am - a0)), second = Math.Atan2(Math.Sin(a1 - am), Math.Cos(a1 - am));
            for (int i = 0; i <= 16; i++)
            {
                double t = i / 16.0, angle = t <= 0.5 ? a0 + first * (t * 2) : am + second * (t * 2 - 1);
                pts.Add(P(ux + r * Math.Cos(angle), uy + r * Math.Sin(angle)));
            }
            return pts;
        }

        /// <summary>
        /// Two pieces on the ground that cross where the map has no point: null if there are
        /// none. A crossing within 20 m of a point the two share is the meeting at that point
        /// (a curve bulges across the corner of the intersection it arrives at).
        /// </summary>
        public static string Crossing(EditableMap map)
        {
            var lines = map.Segments.Select(sg => Sample(map, sg)).ToList();
            for (int i = 0; i < map.Segments.Count; i++)
            {
                for (int k = i + 1; k < map.Segments.Count; k++)
                {
                    EditSegment si = map.Segments[i], sk = map.Segments[k];
                    // Only roads on the ground. A bridge or a tunnel may pass over or under anything it clears by enough, and that
                    // goes by its height at the place, which the map checks for itself: one tunnel's ramp can cross above another
                    // tunnel at its full depth, though both are "level -1".
                    if (si.Level != 0 || sk.Level != 0) continue;
                    for (int a = 0; a + 1 < lines[i].Count; a++)
                    {
                        for (int b = 0; b + 1 < lines[k].Count; b++)
                        {
                            Vec p = lines[i][a], p2 = lines[i][a + 1], q = lines[k][b], q2 = lines[k][b + 1];
                            double rx = p2.X - p.X, ry = p2.Y - p.Y, sx = q2.X - q.X, sy = q2.Y - q.Y, den = rx * sy - ry * sx;
                            if (Math.Abs(den) < 1e-9) continue;
                            double t = ((q.X - p.X) * sy - (q.Y - p.Y) * sx) / den, u = ((q.X - p.X) * ry - (q.Y - p.Y) * rx) / den;
                            if (t < 0 || t > 1 || u < 0 || u > 1) continue;
                            Vec x = P(p.X + rx * t, p.Y + ry * t);
                            bool atShared = false;
                            foreach (int n in new[] { si.A, si.B }) if ((n == sk.A || n == sk.B) && Geo.Hypot(map.Nodes[n].X - x.X, map.Nodes[n].Y - x.Y) < 20) atShared = true;
                            if (!atShared) return si.Type.Id + " crosses " + sk.Type.Id + " at (" + Math.Round(x.X, 1) + "," + Math.Round(x.Y, 1) + ")";
                        }
                    }
                }
            }
            return null;
        }

        /// <summary>Run traffic over a map as the game does when Drive is pressed, and return the simulation.</summary>
        private static Simulation Drive(EditableMap map, uint seed, double seconds, out int stuck)
        {
            World world = map.ToWorld();
            var sim = new Simulation(world, seed) { ArrivalsPerMinute = 30, UseRoutes = true, BigTrucks = 0.3, ArrivalBuses = 0.02, ArrivalCampers = 0.04 };
            for (int i = 0; i < Math.Min(40, map.Segments.Count); i++) sim.Spawn(DriverParams.Normal, 0.3, VehicleKind.Car);
            stuck = Run(sim, seconds);
            return sim;
        }

        /// <summary>Run a simulation for so long, and count the cars that end it having stood still for over two and a half minutes.</summary>
        private static int Run(Simulation sim, double seconds)
        {
            // How many seconds, to the nearest one, each car has stood still without a break.
            var still = new Dictionary<Car, int>();
            for (int step = 0; step < 30 * seconds; step++)
            {
                sim.Step();
                if (step % 30 != 0) continue;
                foreach (Car c in sim.Cars)
                {
                    int n;
                    still.TryGetValue(c, out n);
                    still[c] = c.V < 0.05 && !c.Crashed ? n + 1 : 0;
                }
            }
            int stuck = 0;
            foreach (Car c in sim.Cars)
            {
                int n;
                if (still.TryGetValue(c, out n) && n > 150) stuck++;
            }
            return stuck;
        }

        [Test]
        public void WhateverIsClickedTheMapStillSavesLoadsAndBuilds()
        {
            for (int seed = 1; seed <= 8; seed++) Town(seed, 90);
        }

        [Test]
        public void NobodyIsLeftStandingInARandomTown()
        {
            // These towns were the worst for it: a wide one-way road becoming a narrow one over a few meters, and a
            // road that comes in at the edge of the map and loses a lane at once.
            foreach (int seed in new[] { 2, 10, 33 })
            {
                int stuck;
                Drive(Town(seed, 120), (uint)seed, 300, out stuck);
                Assert.AreEqual(0, stuck, "town " + seed + ": cars standing still for over two and a half minutes");
            }
        }

        [Test]
        public void ASavedMapReadsBackExactly()
        {
            // Points on the 50 ft grid are not round numbers of meters, and a point where roads cross is rounder still.
            var map = new EditableMap { Bound = Edge };
            Assert.IsNull(map.TryAdd(P(-7 * Sq, 0), P(9 * Sq, 0), RoadType.ById("s2"), true));
            Assert.IsNull(map.TryAdd(P(-3 * Sq, -6 * Sq), P(4 * Sq, 8 * Sq), RoadType.ById("a2p"), true));
            Assert.IsNull(map.TryAddLane(P(-6 * Sq, 3), P(-4.37 * Sq, 3), true));
            EditableMap loaded = EditableMap.Parse(map.Serialize(), Edge);
            Assert.AreEqual(map.Nodes.Count, loaded.Nodes.Count);
            for (int i = 0; i < map.Nodes.Count; i++)
            {
                Assert.AreEqual(map.Nodes[i].X, loaded.Nodes[i].X, "node " + i);
                Assert.AreEqual(map.Nodes[i].Y, loaded.Nodes[i].Y, "node " + i);
            }
            Assert.AreEqual(map.Serialize(), loaded.Serialize());
            // Round numbers are still written short, and maps saved before read as they did.
            StringAssert.StartsWith("0.0,0.0;200.0,0.0;", RoadTest().Serialize());
            Assert.AreEqual(1, EditableMap.Parse("0.0,0.0;200.0,0.0;|0,1,s2;").Segments.Count);
        }

        private static EditableMap RoadTest()
        {
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(0, 0), P(200, 0), RoadType.ById("s2"), true));
            return map;
        }

        [Test]
        public void AMapThatCannotBeBuiltLosesOnlyWhatIsInTheWay()
        {
            // Two crossroads 20 m apart, which no change the game allows would make: there is no room for both.
            const string text = "0.0,0.0;100.0,0.0;120.0,0.0;300.0,0.0;100.0,-150.0;100.0,150.0;120.0,-150.0;120.0,150.0;|0,1,s2;1,2,s2;2,3,s2;4,1,s2;1,5,s2;6,2,s2;2,7,s2;";
            EditableMap map = EditableMap.Parse(text, Edge);
            Assert.DoesNotThrow(() => map.ToWorld());
            Assert.GreaterOrEqual(map.Segments.Count, 5, "most of the drawing is kept");
            Assert.Less(map.Segments.Count, 7);
            Assert.AreEqual(Edge, map.Bound);
            // Text that is not a map at all still gives an empty one.
            Assert.AreEqual(0, EditableMap.Parse("nonsense", Edge).Segments.Count);
        }

        [Test]
        public void BulldozingARoadTakesTheStumpItWouldLeave()
        {
            // A crossing of four-lane streets, one arm of which was drawn in two pieces: 16 m, then the rest. Take away
            // the long piece and what is left of the arm runs 16 m from the middle of the intersection to nowhere, too
            // short to be a road. (Read from text: it is one way a road drawn click by click along the grid ends up.)
            EditableMap map = EditableMap.Parse("-150.0,0.0;0.0,0.0;150.0,0.0;0.0,150.0;0.0,-16.0;0.0,-180.0;|0,1,s4;1,2,s4;3,1,s4;1,4,s4;4,5,s4;", Edge);
            Assert.AreEqual(5, map.Segments.Count, "the map can be built as it stands");
            int before = map.Segments.Count;
            Assert.IsTrue(map.RemoveNear(P(0, -100)));
            Assert.DoesNotThrow(() => map.ToWorld());
            Assert.AreEqual(before - 2, map.Segments.Count, "the stump went with the road");
            Assert.IsFalse(map.Nodes.Any(n => Math.Abs(n.X) < 1 && n.Y < -1), "nothing is left below the crossing");
            RoadType avenue = RoadType.ById("a4p");
            // A piece long enough to stand as a road stays.
            var roomy = new EditableMap { Bound = Edge };
            Assert.IsNull(roomy.TryAdd(P(0, 10 * Sq), P(0, -6 * Sq), avenue, true));
            Assert.IsNull(roomy.TryAdd(P(0, -6 * Sq), P(8 * Sq, -6 * Sq), avenue, true));
            Assert.IsNull(roomy.TryAdd(P(-10 * Sq, 0), P(10 * Sq, 0), avenue, true));
            before = roomy.Segments.Count;
            Assert.IsTrue(roomy.RemoveNear(P(4 * Sq, -6 * Sq)));
            Assert.AreEqual(before - 1, roomy.Segments.Count);
        }

        [Test]
        public void LanesThatEndTogetherAllMergeTowardTheOneThatCarriesOn()
        {
            // Three lanes one way becoming one. The middle lane is the one that carries on, since the two roads lie along
            // the same line; the lane either side of it ends, and each must move toward the middle.
            var map = new EditableMap();
            Assert.IsNull(map.TryAdd(P(0, 0), P(400, 0), RoadType.ById("h3"), true));
            Assert.IsNull(map.TryAdd(P(400, 0), P(800, 0), RoadType.ById("h1"), true));
            World world = map.ToWorld();
            List<Lane> ending = world.Lanes.Where(l => l.Kind == LaneKind.Road && l.Connectors == null && !l.IsExit).ToList();
            Assert.AreEqual(2, ending.Count);
            foreach (Lane lane in ending)
            {
                Assert.AreNotEqual(1, lane.Slot, "the middle lane carries on");
                Assert.AreEqual(lane.Slot == 0 ? 1 : -1, lane.MergeSide, "lane in slot " + lane.Slot);
                Assert.Greater((lane.Slot == 0 ? lane.Rights : lane.Lefts).Count, 0);
            }
            // And the lane that carries on does so without stepping aside.
            Lane through = world.Lanes.Single(l => l.Kind == LaneKind.Connector);
            Assert.Less(Math.Abs(through.Path.At(through.Length).Y - through.Path.At(0).Y), 0.3);
            // And their traffic gets through.
            var sim = new Simulation(world, 5) { ArrivalsPerMinute = 10 };
            Assert.AreEqual(0, Run(sim, 400), "nobody is left standing at the end of a lane that ends");
            Assert.Greater(sim.Left, 60);
        }

        [Test]
        public void TrafficArrivingOnARoadThatBendsAtOnceIsNotSetDownOnTheOneAhead()
        {
            // A street that comes in across the corner of a square at the edge of the map and turns west within 21 m.
            var map = new EditableMap { Bound = Edge };
            Assert.IsNull(map.TryAdd(P(Edge, 10 * Sq), P(Edge - Sq, 11 * Sq), RoadType.ById("s4"), true));
            Assert.IsNull(map.TryAdd(P(Edge - Sq, 11 * Sq), P(Edge - 30 * Sq, 11 * Sq), RoadType.ById("a4p"), true));
            Assert.IsNull(map.TryAdd(P(Edge - 30 * Sq, 11 * Sq), P(Edge - 30 * Sq, -Edge), RoadType.ById("a4p"), true));
            World world = map.ToWorld();
            Assert.Greater(world.Entries.Count, 0);
            Assert.IsTrue(world.Lanes.Any(l => l.IsEntry && l.Length < 20), "the road in is a short one");
            var sim = new Simulation(world, 51) { ArrivalsPerMinute = 30, BigTrucks = 0.5 };
            for (int step = 0; step < 30 * 300; step++) sim.Step();
            Assert.Greater(sim.Left, 30);
            Assert.AreEqual(0, sim.Crashes);
        }

        [Test]
        public void ACurveThatCrossesTheSameRoadAgainFurtherOnMakesAJunctionThere()
        {
            // A curved street, and an avenue swept through one end of it that comes back across it 57 m further on.
            var map = new EditableMap { Bound = Edge };
            Assert.IsNull(map.TryAdd(P(213.4, 198.1), P(213.4, 91.4), RoadType.ById("s1"), true, P(243.8, 149.8)));
            Vec via;
            Assert.IsTrue(EditableMap.Bend(P(274.3, 106.7), Math.Atan2(149.8 - 106.7, 241.8 - 274.3), P(274.3, 381), out via));
            string refused = map.TryAdd(P(274.3, 106.7), P(274.3, 381), RoadType.ById("a4p"), true, via);
            // Built with a junction where they cross, or not built: never left lying across each other.
            Assert.IsNull(Crossing(map), refused ?? "built");
            Assert.DoesNotThrow(() => map.ToWorld());
        }

        [Test]
        public void ARoadThatStopsOnARoundaboutsRingJoinsIt()
        {
            // On the grid this happens by itself: a street ending two squares from the middle of a ring two squares across.
            var map = new EditableMap { Bound = Edge };
            Assert.IsNull(map.TryAdd(P(-12 * Sq, 0), P(-2 * Sq, 0), RoadType.ById("s2"), true));
            Assert.IsNull(map.TryAddRoundabout(P(0, 0), 2 * Sq, RoadType.ById("s1"), true));
            int end = map.Nodes.FindIndex(n => Math.Abs(n.X + 2 * Sq) < 0.01 && Math.Abs(n.Y) < 0.01);
            Assert.GreaterOrEqual(end, 0);
            Assert.AreEqual(1, map.Nodes.Count(n => Math.Abs(n.X + 2 * Sq) < 0.5 && Math.Abs(n.Y) < 0.5), "one point there, not the road's and the ring's");
            Assert.AreEqual(2, map.Segments.Count(s => s.Ring && (s.A == end || s.B == end)));
            Assert.AreEqual(1, map.Segments.Count(s => !s.Ring && (s.A == end || s.B == end)));
            // Traffic from the street can get on to the ring: the point is a junction of three roads.
            World world = map.ToWorld();
            Node join = world.Nodes.First(n => Math.Abs(n.Pos.X + 2 * Sq) < 1 && Math.Abs(n.Pos.Y) < 1);
            Assert.AreEqual(3, join.Arms.Count);
        }

        [Test]
        public void TryingARoadOutQuicklyGivesTheSameAnswerAsBuildingIt()
        {
            // While the pointer moves, the map only checks that a change fits (Sketching). That must agree with the full check.
            int tried = 0, built = 0;
            for (int seed = 1; seed <= 3; seed++)
            {
                EditableMap map = Town(seed, 60);
                var rng = new Random(seed * 77);
                RoadType[] kinds = RoadType.Toolbar;
                for (int i = 0; i < 60; i++)
                {
                    Vec p = rng.Next(2) == 0 && map.Nodes.Count > 0 ? map.Nodes[rng.Next(map.Nodes.Count)] : P(Math.Round((rng.NextDouble() * 2 - 1) * 36) * Sq, Math.Round((rng.NextDouble() * 2 - 1) * 36) * Sq);
                    Vec q = rng.Next(2) == 0 ? P(p.X + (rng.Next(9) - 4) * Sq, p.Y) : P(p.X, p.Y + (rng.Next(9) - 4) * Sq);
                    RoadType type = kinds[rng.Next(kinds.Length)];
                    map.Sketching = true;
                    string quick = map.TryAdd(p, q, type, false);
                    map.Sketching = false;
                    string full = map.TryAdd(p, q, type, false);
                    Assert.AreEqual(full, quick, "seed " + seed + " try " + i);
                    tried++;
                    if (full == null) built++;
                }
            }
            Assert.Greater(built, 20, "of " + tried);
        }
    }
}
