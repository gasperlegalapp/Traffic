using System;
using Traffic.Sim;

namespace Traffic.Ui
{
    public enum WheelKind { None, Tool, Zone, Like, Lot, Shut }

    /// <summary>One thing on the wheel: a tool, a zone to paint, or the road or the building under the pointer.</summary>
    public struct WheelItem
    {
        public WheelKind Kind;
        /// <summary>Which tool (as RoadPen's tools are numbered) or which zone (as ZoneKind is).</summary>
        public int Index;
        public double X, Y, W, H;
    }

    /// <summary>
    /// The tools, in a ring round the pointer. The toolbar is at the bottom of the screen and the
    /// work is in the middle of it, so every change of tool was a trip down and back. The wheel
    /// opens where the pointer is (a right-click with nothing in hand, or the space bar) and a
    /// tool is picked by which way the pointer then moves, not by landing on a button: each tool
    /// owns an eighth of the ground round the middle, so a short push that way and a click is
    /// enough. Where it opened over a road, the middle offers that road's own kind; over a
    /// building, it offers the other buildings that could stand there.
    /// The owner sets the fields, calls OpenAt, then Draw, and asks ItemAt what a click landed on.
    /// </summary>
    public sealed class Wheel
    {
        /// <summary>How far out the buttons sit, across and up and down: the ring is wider than tall because the buttons are.</summary>
        public const double Rx = 150, Ry = 106;
        private const double ButtonW = 78, ButtonH = 58, MiddleW = 104, MiddleH = 70;
        private const uint Panel = 0xF2141A1E, Edge = 0x33FFFFFF, Scrim = 0x59080C0E;

        /// <summary>
        /// Clockwise from the top. Drawing is at the top and tearing down at the bottom; the three
        /// zones are together on the right, in the order of the zone tool's tray, and the tools
        /// that change what is already there are on the left.
        /// </summary>
        public static readonly WheelItem[] Ring =
        {
            new WheelItem { Kind = WheelKind.Tool, Index = RoadPen.Road },
            new WheelItem { Kind = WheelKind.Zone, Index = 1 },
            new WheelItem { Kind = WheelKind.Zone, Index = 2 },
            new WheelItem { Kind = WheelKind.Zone, Index = 3 },
            new WheelItem { Kind = WheelKind.Tool, Index = RoadPen.Bulldoze },
            new WheelItem { Kind = WheelKind.Tool, Index = RoadPen.Move },
            new WheelItem { Kind = WheelKind.Tool, Index = RoadPen.Signs },
            new WheelItem { Kind = WheelKind.Tool, Index = RoadPen.Lane },
        };

        public bool Open { get; private set; }
        /// <summary>The middle of the wheel.</summary>
        public double X { get; private set; }
        public double Y { get; private set; }
        /// <summary>The tool and the zone in hand, which are ringed.</summary>
        public int Tool, Zoning;
        /// <summary>The road the wheel was opened over, or null: the middle then offers to build more of it.</summary>
        public DockRoad Like;
        /// <summary>
        /// The lot whose building the wheel was opened over, or null: the middle then shows that
        /// building and offers to change it (the player asked to "put picking on the wheel").
        /// </summary>
        public Lot Lot;
        /// <summary>Which roof that lot's building has, and how to draw a building: as LotCard has them.</summary>
        public int Roof;
        public Func<ZoneKind, int, int, int, int, byte[]> Pictures;

        /// <summary>
        /// Open round a point, kept whole on a screen of the given size and clear of whatever
        /// starts at bottom (the toolbar and its tray).
        /// </summary>
        public void OpenAt(double x, double y, double screenW, double bottom)
        {
            double halfW = Rx + ButtonW / 2 + 8, halfH = Ry + ButtonH / 2 + 8;
            X = Math.Max(halfW, Math.Min(screenW - halfW, x));
            Y = Math.Max(halfH, Math.Min(bottom - halfH, y));
            Open = true;
        }

        public void Shut()
        {
            Open = false;
            Like = null;
            Lot = null;
        }

        /// <summary>Where a button of the ring is drawn.</summary>
        public WheelItem Place(int i)
        {
            double a = i * Math.PI / 4;
            WheelItem item = Ring[i];
            item.X = X + Math.Sin(a) * Rx - ButtonW / 2;
            item.Y = Y - Math.Cos(a) * Ry - ButtonH / 2;
            item.W = ButtonW;
            item.H = ButtonH;
            return item;
        }

        /// <summary>The middle: the building or the road under the pointer if there was one, and otherwise a way out.</summary>
        public WheelItem Middle()
        {
            return new WheelItem { Kind = Lot != null ? WheelKind.Lot : Like != null ? WheelKind.Like : WheelKind.Shut, X = X - MiddleW / 2, Y = Y - MiddleH / 2, W = MiddleW, H = MiddleH };
        }

        /// <summary>
        /// What a click at a point picks. Outside the middle it goes by direction alone, out to
        /// well past the buttons; beyond that it is a click on the map, which shuts the wheel.
        /// </summary>
        public WheelItem ItemAt(double x, double y)
        {
            if (!Open) return default(WheelItem);
            double dx = x - X, dy = y - Y;
            if (Math.Abs(dx) < MiddleW / 2 && Math.Abs(dy) < MiddleH / 2) return Middle();
            double nx = dx / Rx, ny = dy / Ry;
            if (nx * nx + ny * ny > 1.7 * 1.7) return default(WheelItem);
            int sector = (int)Math.Round(Math.Atan2(nx, -ny) / (Math.PI / 4));
            return Place(((sector % 8) + 8) % 8);
        }

        /// <summary>True when a point is on the wheel, so a click there is not a click on the map.</summary>
        public bool Contains(double x, double y)
        {
            return ItemAt(x, y).Kind != WheelKind.None;
        }

        public void Draw(ISurface s, double mouseX, double mouseY)
        {
            if (!Open) return;
            WheelItem over = ItemAt(mouseX, mouseY);
            // A soft dark patch behind it all, so the buttons stand off whatever the map shows there.
            double halfW = Rx + ButtonW / 2 + 8, halfH = Ry + ButtonH / 2 + 8;
            s.Fill(X - halfW, Y - halfH, halfW * 2, halfH * 2, halfH, Scrim);
            for (int i = 0; i < Ring.Length; i++)
            {
                WheelItem item = Place(i);
                bool hot = over.Kind == item.Kind && over.Index == item.Index;
                bool chosen = item.Kind == WheelKind.Tool ? Tool == item.Index && Tool != RoadPen.Zone : Tool == RoadPen.Zone && Zoning == item.Index;
                s.Fill(item.X, item.Y, item.W, item.H, 16, hot ? Dock.Accent : Panel);
                s.Stroke(item.X, item.Y, item.W, item.H, 16, chosen && !hot ? 2.5 : 1, chosen && !hot ? Dock.Accent : Edge);
                uint ink = hot ? Dock.Ink : Dock.Light;
                const double size = 26;
                if (item.Kind == WheelKind.Zone)
                {
                    // A zone is known by its color: a square of it, as on the ground.
                    s.Fill(item.X + (item.W - 24) / 2, item.Y + 8, 24, 24, 6, Dock.ZoneColors[item.Index]);
                    s.Stroke(item.X + (item.W - 24) / 2, item.Y + 8, 24, 24, 6, 1, 0x40000000);
                    s.Text(Dock.ZoneTitles[item.Index], item.X, item.Y + 36, item.W, 16, 11, true, 1, ink);
                }
                else
                {
                    s.Icon(Dock.ToolIcons[item.Index], item.X + (item.W - size) / 2, item.Y + 7, size, ink);
                    s.Text(Dock.ToolNames[item.Index], item.X, item.Y + 36, item.W, 16, 11, true, 1, ink);
                }
            }
            WheelItem mid = Middle();
            bool midHot = over.Kind == mid.Kind;
            if (Lot != null)
            {
                s.Fill(mid.X, mid.Y, mid.W, mid.H, 16, midHot ? Dock.Accent : Panel);
                s.Stroke(mid.X, mid.Y, mid.W, mid.H, 16, 1, Edge);
                const double across = 44;
                if (Pictures != null) LotCard.DrawModel(s, Pictures, Lot.Kind, Lot.Size, Lot.ModelAt(Lot.Level), Roof, mid.X + (mid.W - across) / 2, mid.Y + 3, across);
                s.Text("Change this", mid.X, mid.Y + 48, mid.W, 16, 11, true, 1, midHot ? Dock.Ink : Dock.Light);
            }
            else if (Like != null)
            {
                s.Fill(mid.X, mid.Y, mid.W, mid.H, 16, midHot ? Dock.Accent : Panel);
                s.Stroke(mid.X, mid.Y, mid.W, mid.H, 16, 1, Edge);
                Dock.RoadTile(s, new DockItem { X = mid.X + 14, Y = mid.Y + 9, W = mid.W - 28, H = 34 }, Like, false, false);
                s.Text("More of this", mid.X, mid.Y + 46, mid.W, 16, 11, true, 1, midHot ? Dock.Ink : Dock.Light);
            }
            else
            {
                // Nothing to offer: a small dot where the pointer was, and a click on it shuts the wheel.
                s.Fill(X - 5, Y - 5, 10, 10, 5, midHot ? Dock.Light : 0x99E7EDF0);
            }
        }

        /// <summary>A picture of a road of a given kind, as the toolbar's tiles show them.</summary>
        public static DockRoad Picture(RoadType t)
        {
            return new DockRoad { Title = t.Name, Forward = t.Forward, Backward = t.Backward, Median = t.Median > 0, Turn = t.CenterLane, Bays = t.Bays, Trees = t.Planted, Class = t.Group };
        }
    }
}
