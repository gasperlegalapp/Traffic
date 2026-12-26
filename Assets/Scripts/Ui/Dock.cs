using System;
using System.Collections.Generic;

namespace Traffic.Ui
{
    /// <summary>
    /// What the toolbar draws on. Sizes are in interface units with y down, colors are
    /// 0xAARRGGBB. Unity's GUI is one of these (see LabUi.cs); the preview tool is another.
    /// </summary>
    public interface ISurface
    {
        void Fill(double x, double y, double w, double h, double radius, uint color);
        /// <summary>An outline, drawn inside the box.</summary>
        void Stroke(double x, double y, double w, double h, double radius, double width, uint color);
        void Icon(string name, double x, double y, double size, uint color);
        /// <summary>
        /// A picture in a square box. It is made the first time it is asked for under its key and
        /// kept: so many dots a side, four bytes a dot (red, green, blue, and how solid), rows
        /// from the top. Nothing is drawn where there is none to make.
        /// </summary>
        void Picture(string key, int dots, System.Func<byte[]> make, double x, double y, double size);
        /// <summary>Text in a box. Align 0 is left, 1 centered, 2 right, all on one line; 3 starts top left and wraps.</summary>
        void Text(string text, double x, double y, double w, double h, int size, bool bold, int align, uint color);
    }

    public enum DockKind { None, Tool, Undo, Redo, Clear, Drive, Build, Shape, Road, Height, Snap, Grid, Pause, Step, Rate, Night, Middle, MiddleChoice, Zone, Heat }

    /// <summary>A kind of road on offer in the tray: enough to draw its picture and explain it.</summary>
    public sealed class DockRoad
    {
        /// <summary>The heading it sits under, such as "Street".</summary>
        public string Group = "";
        public string Title = "", Body = "";
        /// <summary>Lanes each way. None backward makes it one-way.</summary>
        public int Forward = 1, Backward;
        public bool Median;
        /// <summary>A turning lane down the middle.</summary>
        public bool Turn;
        /// <summary>The median makes way for a left-turn lane at each intersection.</summary>
        public bool Bays;
        /// <summary>The median has trees along it.</summary>
        public bool Trees;
        /// <summary>
        /// Which class of road it is (0 for the first heading), and whether what lies between its
        /// two directions is not its own but whatever has been chosen for that class (Dock.Middle).
        /// </summary>
        public int Class;
        public bool Chooses;
    }

    /// <summary>One thing on the toolbar that can be pointed at and clicked.</summary>
    public struct DockItem
    {
        public DockKind Kind;
        /// <summary>Which one, where there are several of a kind (which tool, which road).</summary>
        public int Index;
        public double X, Y, W, H;

        public bool Contains(double x, double y)
        {
            return x >= X && x < X + W && y >= Y && y < Y + H;
        }
    }

    /// <summary>
    /// The toolbar at the bottom of the screen. While building it holds the tools, with the
    /// kinds of road in a tray above it; while driving it holds pause and the speed of time.
    /// Pointing at anything shows a card that explains it. The owner sets the fields, calls
    /// Layout, then Draw, and asks ItemAt what a click landed on.
    /// </summary>
    public sealed class Dock
    {
        public const uint Accent = 0xFF5EE0C0, Ink = 0xFF0C1A16, Light = 0xFFE7EDF0, Dim = 0xFF8D9AA3;
        public const uint Lift = 0x16FFFFFF, Hover = 0x2CFFFFFF;
        private const uint Panel = 0xF2141A1E, Edge = 0x26FFFFFF;
        private const uint Grass = 0xFF6F9C5B, Asphalt = 0xFF3B4147, Yellow = 0xFFF2C744, Paint = 0xE6FFFFFF;
        // The buttons on the bar are big, with a word under each picture: easy to hit, and nobody has to hover to find out what one does.
        private const double Button = 64, ButtonH = 58, Gap = 6, Pad = 8, BarHeight = ButtonH + 2 * Pad, Margin = 14;
        /// <summary>The Drive button is the loud one: road-paint yellow.</summary>
        public const uint Go = 0xFFFFC832, GoHot = 0xFFFFD866;

        public static readonly string[] RateNames = { "1x", "2x", "4x", "10x" };
        /// <summary>The shapes a road can be drawn in, by the name of their icon, in the order the tray shows them.</summary>
        public static readonly string[] ShapeNames = { "straight", "curve", "roundabout" };
        /// <summary>The kinds of road in the tray, in order. Roads under the same heading sit together, in two rows.</summary>
        public DockRoad[] Roads = new DockRoad[0];

        /// <summary>True on the map the player draws, which is the only one that can be built on.</summary>
        public bool OwnMap;
        public bool Building, Paused, CanUndo, CanRedo;
        /// <summary>0 draws roads, 1 bulldozes, 2 replaces a road with the kind chosen, 3 moves and bends what is there, 4 adds and removes lanes, 5 sets signs, lights and speed limits.</summary>
        public int Tool;
        public static readonly string[] ToolIcons = { "road", "bulldoze", "replace", "move", "lane", "sign", "zone", "count" };
        public static readonly string[] ToolNames = { "Road", "Bulldoze", "Replace", "Move", "Lanes", "Signs", "Zones", "Count" };
        /// <summary>The key that picks up each tool, shown small in the corner of its button so nobody has to be told.</summary>
        public static readonly string[] ToolKeys = { "1", "B", "R", "M", "L", "T", "Z", "C" };
        /// <summary>The keys printed on the day and night switch and on Drive: whoever owns the keys sets them, as it may the tools' above.</summary>
        public static string NightKey = "K", DriveKey = "Enter", HeatKey = "H";
        /// <summary>What the zone tool paints: 1 residential, 2 commercial, 3 industrial, 0 to take zoning away.</summary>
        public int Zoning = 1;
        /// <summary>The zone tool's choices in the order its tray shows them, their names and their colors.</summary>
        private static readonly int[] ZoneOrder = { 1, 2, 3, 0 };
        public static readonly string[] ZoneTitles = { "Remove", "Residential", "Commercial", "Industrial" };
        public static readonly uint[] ZoneColors = { 0xFF596670, 0xFFE0483F, 0xFF3F7FE0, 0xFFF2C230 };
        private bool zoneTray;
        private double zoneX, zoneY, zoneW, zoneH;
        /// <summary>True after dark: lamps, headlights and signals do the lighting.</summary>
        public bool Night;
        /// <summary>The traffic map is laid over the roads: how held up traffic is along each lane, in color.</summary>
        public bool Heat;
        public int Shape, Road, Rate;
        /// <summary>
        /// What lies between the two directions of the two-way roads of each class, as an index
        /// into MiddleNames: the player picks it from a list that opens above the class's heading.
        /// MiddleOpen is the class whose list is open, or -1.
        /// </summary>
        public int[] Middle = new int[8];
        public int MiddleOpen = -1;
        public static readonly string[] MiddleNames = { "Painted line", "Turning lane", "Grass", "Trees" };
        /// <summary>Snapping: pull new roads into line with the roads they start from.</summary>
        public bool SnapAngles;
        /// <summary>Building is kept simple (RoadPen.Limited): the grid cannot be switched off, and there is no angle snapping to choose.</summary>
        public bool Limited;
        /// <summary>The grid new points are kept to, by the spacing of its lines in feet (one of RoadPen.GridFeet); 0 for none.</summary>
        public int Grid;
        /// <summary>Which of HeightLevels is chosen.</summary>
        public int Height;
        /// <summary>The heights a road can be built at, in the order the tray shows them: the ground, three bridges, three tunnels.</summary>
        public static readonly int[] HeightLevels = { 0, 1, 2, 3, -1, -2, -3 };
        /// <summary>What to say about each of them.</summary>
        public string[] HeightNotes = new string[HeightLevels.Length];
        /// <summary>A line of help about what the next click does.</summary>
        public string Hint = "";

        public readonly List<DockItem> Items = new List<DockItem>();
        /// <summary>The top edge of the toolbar and its tray, for placing things above them.</summary>
        public double Top { get; private set; }

        private readonly List<double> dividers = new List<double>();
        /// <summary>Where each heading over the road tiles goes.</summary>
        private readonly List<KeyValuePair<string, double>> headings = new List<KeyValuePair<string, double>>();
        private double barX, barY, barW, trayX, trayY, trayW, trayH, noteX, noteY, noteW, width;
        private double listX, listY, listW, listH;
        private bool tray, note, list;

        /// <summary>The tools that need the tray of road kinds: drawing, and replacing.</summary>
        private bool RoadTool => Building && (Tool == 0 || Tool == 2);

        /// <summary>Work out where everything goes on a screen of the given size.</summary>
        public void Layout(double w, double h)
        {
            width = w;
            Items.Clear();
            dividers.Clear();

            // The bar: buttons side by side, with a thin divider between groups.
            var kinds = new List<DockItem>();
            void Add(DockKind kind, int index, double wide)
            {
                kinds.Add(new DockItem { Kind = kind, Index = index, W = wide });
            }
            if (Building)
            {
                Add(DockKind.Tool, 0, Button);
                Add(DockKind.Tool, 4, Button);
                Add(DockKind.Tool, 5, Button);
                Add(DockKind.Tool, 6, Button);
                Add(DockKind.Tool, 7, Button);
                Add(DockKind.Tool, 3, Button);
                Add(DockKind.Tool, 2, Button);
                Add(DockKind.Tool, 1, Button);
                Add(DockKind.None, 0, 0);
                Add(DockKind.Undo, 0, Button);
                Add(DockKind.Redo, 0, Button);
                Add(DockKind.Clear, 0, Button);
                Add(DockKind.None, 0, 0);
                Add(DockKind.Night, 0, Button);
                Add(DockKind.Heat, 0, Button);
                Add(DockKind.Drive, 0, 132);
            }
            else
            {
                Add(DockKind.Pause, 0, Button);
                Add(DockKind.Step, 0, Button);
                Add(DockKind.None, 0, 0);
                for (int i = 0; i < RateNames.Length; i++) Add(DockKind.Rate, i, 54);
                Add(DockKind.None, 0, 0);
                Add(DockKind.Night, 0, Button);
                Add(DockKind.Heat, 0, Button);
                if (OwnMap) Add(DockKind.Build, 0, 124);
            }
            barW = Pad * 2 - Gap;
            foreach (DockItem k in kinds) barW += k.W + Gap;
            barX = Math.Round((w - barW) / 2);
            barY = h - Margin - BarHeight;
            double x = barX + Pad;
            foreach (DockItem k in kinds)
            {
                if (k.Kind == DockKind.None) dividers.Add(x - Gap / 2);
                else Items.Add(new DockItem { Kind = k.Kind, Index = k.Index, X = x, Y = barY + Pad, W = k.W, H = ButtonH });
                x += k.W + Gap;
            }
            Top = barY;

            // The tray of road choices sits above the bar while the road tool is out.
            tray = RoadTool;
            zoneTray = Building && Tool == 6;
            note = Building && !tray && !zoneTray && Hint.Length > 0;
            if (zoneTray)
            {
                // The zone tool's own small tray: the three zones, and taking zoning away.
                const double tileW = 132, tileH = 44;
                double tilesW = ZoneOrder.Length * tileW + (ZoneOrder.Length - 1) * Gap;
                // Wide enough for the line of help under the tiles, too.
                zoneW = Math.Min(w - 24, Math.Max(14 + tilesW + 14, Hint.Length * 6.5 + 40));
                zoneH = 12 + 14 + 6 + tileH + 10 + 16 + 10;
                zoneX = Math.Round((w - zoneW) / 2);
                zoneY = barY - 10 - zoneH;
                double tilesX = zoneX + Math.Round((zoneW - tilesW) / 2);
                for (int i = 0; i < ZoneOrder.Length; i++) Items.Add(new DockItem { Kind = DockKind.Zone, Index = ZoneOrder[i], X = tilesX + i * (tileW + Gap), Y = zoneY + 32, W = tileW, H = tileH });
                Top = zoneY;
            }
            headings.Clear();
            if (tray)
            {
                // The shapes in a column, then each group of roads in two rows under its heading.
                const double high = 44, between = 18;
                double tile = 84;
                var groups = new List<KeyValuePair<string, List<int>>>();
                for (int i = 0; i < Roads.Length; i++)
                {
                    if (groups.Count == 0 || groups[groups.Count - 1].Key != Roads[i].Group) groups.Add(new KeyValuePair<string, List<int>>(Roads[i].Group, new List<int>()));
                    groups[groups.Count - 1].Value.Add(i);
                }
                int shapeColumns = (ShapeNames.Length + 1) / 2;
                // The road tiles narrow, down to a point, so that the whole tray fits across the screen.
                int roadColumns = 0;
                foreach (KeyValuePair<string, List<int>> g in groups) roadColumns += (g.Value.Count + 1) / 2;
                double fixedW = 14 + shapeColumns * high + (shapeColumns - 1) * Gap + 14 + groups.Count * between + (roadColumns - groups.Count) * Gap
                    + between + 4 * high + 3 * Gap + (Limited ? 0 : between + high) + between + 3 * high + 2 * Gap;
                if (roadColumns > 0) tile = Math.Max(56, Math.Min(84, Math.Floor((w - 16 - fixedW) / roadColumns)));
                trayW = 14 + shapeColumns * high + (shapeColumns - 1) * Gap + 14;
                foreach (KeyValuePair<string, List<int>> g in groups)
                {
                    int columns = (g.Value.Count + 1) / 2;
                    trayW += between + columns * tile + (columns - 1) * Gap;
                }
                trayW += between + 4 * high + 3 * Gap + (Limited ? 0 : between + high) + between + 3 * high + 2 * Gap;
                trayH = 12 + 14 + 6 + high * 2 + Gap + 10 + 16 + 10;
                trayX = Math.Round((w - trayW) / 2);
                trayY = barY - 10 - trayH;
                double tx = trayX + 14, ty = trayY + 32;
                headings.Add(new KeyValuePair<string, double>("SHAPE", tx));
                for (int i = 0; i < ShapeNames.Length; i++) Items.Add(new DockItem { Kind = DockKind.Shape, Index = i, X = tx + (i / 2) * (high + Gap), Y = ty + (i % 2) * (high + Gap), W = high, H = high });
                tx += shapeColumns * high + (shapeColumns - 1) * Gap;
                list = false;
                foreach (KeyValuePair<string, List<int>> g in groups)
                {
                    tx += between;
                    headings.Add(new KeyValuePair<string, double>(g.Key.ToUpperInvariant(), tx));
                    int columns = (g.Value.Count + 1) / 2;
                    // A class whose two-way roads take their middle from a list gets a button for it beside the heading, at the right.
                    DockRoad chooser = null;
                    foreach (int k in g.Value) if (Roads[k].Chooses) chooser = Roads[k];
                    if (chooser != null)
                    {
                        double groupW = columns * tile + (columns - 1) * Gap, chipW = Math.Min(104, groupW - g.Key.Length * 7.5 - 8);
                        var chip = new DockItem { Kind = DockKind.Middle, Index = chooser.Class, X = tx + groupW - chipW, Y = trayY + 7, W = chipW, H = 20 };
                        Items.Add(chip);
                        if (MiddleOpen == chooser.Class)
                        {
                            // The list opens above the tray, over the button.
                            list = true;
                            listW = 178;
                            listH = 30 + MiddleNames.Length * (MiddleRow + 4) + 6;
                            listX = Math.Max(6, Math.Min(w - listW - 6, chip.X + chip.W - listW));
                            listY = trayY - 8 - listH;
                            for (int m = 0; m < MiddleNames.Length; m++) Items.Add(new DockItem { Kind = DockKind.MiddleChoice, Index = m, X = listX + 6, Y = listY + 30 + m * (MiddleRow + 4), W = listW - 12, H = MiddleRow });
                        }
                    }
                    for (int k = 0; k < g.Value.Count; k++)
                    {
                        Items.Add(new DockItem { Kind = DockKind.Road, Index = g.Value[k], X = tx + (k % columns) * (tile + Gap), Y = ty + (k / columns) * (high + Gap), W = tile, H = high });
                    }
                    tx += columns * tile + (columns - 1) * Gap;
                }
                // Heights: the ground first, bridges along the top, tunnels underneath them.
                tx += between;
                headings.Add(new KeyValuePair<string, double>("HEIGHT", tx));
                for (int i = 0; i < HeightLevels.Length; i++)
                {
                    int column = i == 0 ? 0 : (i - 1) % 3 + 1, row = i > 3 ? 1 : 0;
                    Items.Add(new DockItem { Kind = DockKind.Height, Index = i, X = tx + column * (high + Gap), Y = ty + row * (high + Gap), W = high, H = high });
                }
                tx += 4 * high + 3 * Gap + between;
                // In simple building roads always keep to the grid and to its eight ways, so there is nothing to switch on or off.
                if (!Limited)
                {
                    headings.Add(new KeyValuePair<string, double>("SNAP", tx));
                    Items.Add(new DockItem { Kind = DockKind.Snap, Index = 0, X = tx, Y = ty, W = high, H = high });
                    tx += high + between;
                }
                // The grids: none (unless building is kept simple), then finer along the top and blocks underneath.
                headings.Add(new KeyValuePair<string, double>(Limited ? "SQUARES, FT" : "GRID, FT", tx));
                int place = 0;
                for (int i = 0; i < RoadPen.GridFeet.Length; i++)
                {
                    if (Limited && RoadPen.GridFeet[i] == 0) continue;
                    Items.Add(new DockItem { Kind = DockKind.Grid, Index = i, X = tx + (place % 3) * (high + Gap), Y = ty + (place / 3) * (high + Gap), W = high, H = high });
                    place++;
                }
                Top = list ? listY : trayY;
            }
            else if (note)
            {
                noteW = Math.Min(w - 24, Hint.Length * 6.6 + 36);
                noteX = Math.Round((w - noteW) / 2);
                noteY = barY - 10 - 34;
                Top = noteY;
            }
        }

        /// <summary>What is under a point. Its kind is None when nothing is.</summary>
        public DockItem ItemAt(double x, double y)
        {
            foreach (DockItem item in Items) if (item.Contains(x, y)) return item;
            return default(DockItem);
        }

        /// <summary>True when a point is over the toolbar or its tray, so a click there is not a click on the map.</summary>
        public bool Contains(double x, double y)
        {
            if (x >= barX && x < barX + barW && y >= barY && y < barY + BarHeight) return true;
            if (zoneTray && x >= zoneX && x < zoneX + zoneW && y >= zoneY && y < barY) return true;
            if (tray && list && x >= listX && x < listX + listW && y >= listY && y < trayY) return true;
            return tray && x >= trayX && x < trayX + trayW && y >= trayY && y < barY;
        }

        private const double MiddleRow = 36;

        /// <summary>A road tile as it is shown: with the middle chosen for its class, if it takes that.</summary>
        private DockRoad Shown(DockRoad road)
        {
            if (!road.Chooses) return road;
            int m = Middle[road.Class];
            return new DockRoad { Forward = road.Forward, Backward = road.Backward, Turn = m == 1, Median = m >= 2, Trees = m == 3 };
        }

        private bool Enabled(DockItem item)
        {
            return item.Kind == DockKind.Undo ? CanUndo : item.Kind != DockKind.Redo || CanRedo;
        }

        /// <summary>
        /// The key to the traffic map's colors, while the map is shown: in the bottom left corner
        /// beside the toolbar where there is room there, and otherwise above it at the left.
        /// </summary>
        private void Legend(ISurface s)
        {
            const double w = 232, h = 92;
            bool beside = !tray && !zoneTray && !note && barX - 10 >= Margin + w;
            double x = Margin, y = beside ? barY + BarHeight - h : Top - 10 - h;
            Card(s, x, y, w, h, 16);
            s.Text("TRAFFIC", x + 14, y + 10, 120, 14, 10, true, 0, Dim);
            // The colors from flowing to standing, as a row of steps that run into one another.
            const int steps = 24;
            double bx = x + 14, by = y + 30, bw = w - 28, step = bw / steps;
            for (int i = 0; i < steps; i++) s.Fill(bx + i * step, by, step + 0.5, 10, i == 0 || i == steps - 1 ? 3 : 0, 0xFF000000 | Traffic.Sim.Heat.Shade(i / (steps - 1.0)));
            s.Text("Flowing", bx, by + 13, 80, 14, 10, false, 0, Light);
            s.Text("Slow", bx + bw / 2 - 40, by + 13, 80, 14, 10, false, 1, Light);
            s.Text("Standing", bx + bw - 80, by + 13, 80, 14, 10, false, 2, Light);
            s.Fill(bx, by + 36, 12, 10, 3, 0xFF000000 | Traffic.Sim.Heat.NoTraffic);
            s.Text("No traffic lately", bx + 18, by + 33, 110, 16, 10, false, 0, Light);
            s.Fill(bx + 124, by + 36, 12, 10, 3, 0xFF000000 | Traffic.Sim.Heat.Wreck);
            s.Text("Wreck", bx + 142, by + 33, 60, 16, 10, false, 0, Light);
        }

        public void Draw(ISurface s, double mouseX, double mouseY)
        {
            DockItem over = ItemAt(mouseX, mouseY);
            if (Heat) Legend(s);

            Card(s, barX, barY, barW, BarHeight, 24);
            foreach (double d in dividers) s.Fill(d - 0.5, barY + 18, 1, BarHeight - 36, 0, Edge);
            if (tray)
            {
                Card(s, trayX, trayY, trayW, trayH, 20);
                foreach (KeyValuePair<string, double> heading in headings) s.Text(heading.Key, heading.Value, trayY + 11, 160, 14, 10, true, 0, Dim);
                s.Text(Hint, trayX + 14, trayY + trayH - 29, trayW - 28, 18, 12, false, 1, Dim);
            }
            else if (note)
            {
                Card(s, noteX, noteY, noteW, 34, 17);
                s.Text(Hint, noteX, noteY, noteW, 34, 12, false, 1, Light);
            }
            if (zoneTray)
            {
                Card(s, zoneX, zoneY, zoneW, zoneH, 20);
                s.Text("ZONE", zoneX + 14, zoneY + 11, 160, 14, 10, true, 0, Dim);
                s.Text(Hint, zoneX + 14, zoneY + zoneH - 29, zoneW - 28, 18, 12, false, 1, Dim);
            }

            if (tray && list)
            {
                Card(s, listX, listY, listW, listH, 16);
                s.Text("BETWEEN THE TWO DIRECTIONS", listX + 12, listY + 10, listW - 20, 14, 10, true, 0, Dim);
            }
            foreach (DockItem item in Items)
            {
                bool hot = item.Kind == over.Kind && item.Index == over.Index && Enabled(item);
                switch (item.Kind)
                {
                    case DockKind.Zone:
                        {
                            // A swatch of the zone's color and its name; the one in hand is ringed.
                            bool on = Zoning == item.Index;
                            s.Fill(item.X, item.Y, item.W, item.H, 12, on ? 0x33FFFFFFu : hot ? Hover : Lift);
                            s.Fill(item.X + 9, item.Y + 9, item.H - 18, item.H - 18, 6, ZoneColors[item.Index]);
                            if (item.Index == 0) s.Icon("trash", item.X + 14, item.Y + 14, item.H - 28, Light);
                            s.Text(ZoneTitles[item.Index], item.X + item.H, item.Y, item.W - item.H - 6, item.H, 13, true, 0, Light);
                            if (on) s.Stroke(item.X, item.Y, item.W, item.H, 12, 2.5, Accent);
                        }
                        break;
                    case DockKind.Middle:
                        {
                            bool open = MiddleOpen == item.Index;
                            s.Fill(item.X, item.Y, item.W, item.H, 10, open ? Accent : hot ? Hover : Lift);
                            s.Text(MiddleNames[Middle[item.Index]], item.X + 8, item.Y, item.W - 26, item.H, 11, true, 0, open ? Ink : Light);
                            s.Icon("caret", item.X + item.W - 18, item.Y + 4, 12, open ? Ink : Light);
                        }
                        break;
                    case DockKind.MiddleChoice:
                        {
                            bool on = MiddleOpen >= 0 && Middle[MiddleOpen] == item.Index;
                            s.Fill(item.X, item.Y, item.W, item.H, 10, on ? 0x335EE0C0u : hot ? Hover : 0u);
                            var picture = new DockItem { X = item.X + 4, Y = item.Y + 3, W = 58, H = item.H - 6 };
                            RoadTile(s, picture, new DockRoad { Forward = 1, Backward = 1, Turn = item.Index == 1, Median = item.Index >= 2, Trees = item.Index == 3 }, false, false);
                            s.Text(MiddleNames[item.Index], item.X + 72, item.Y, item.W - 76, item.H, 13, on, 0, on ? Accent : Light);
                        }
                        break;
                    case DockKind.Tool:
                        Labeled(s, item, ToolIcons[item.Index], ToolNames[item.Index], Tool == item.Index, hot, true, ToolKeys[item.Index]);
                        break;
                    case DockKind.Undo:
                        Labeled(s, item, "undo", "Undo", false, hot, CanUndo);
                        break;
                    case DockKind.Redo:
                        Labeled(s, item, "redo", "Redo", false, hot, CanRedo);
                        break;
                    case DockKind.Clear:
                        Labeled(s, item, "trash", "Clear", false, hot, true);
                        break;
                    case DockKind.Pause:
                        Labeled(s, item, Paused ? "play" : "pause", Paused ? "Play" : "Pause", false, hot, true, "Space");
                        break;
                    case DockKind.Step:
                        Labeled(s, item, "step", "Step", false, hot, true, ".");
                        break;
                    case DockKind.Night:
                        Labeled(s, item, Night ? "moon" : "sun", Night ? "Night" : "Day", false, hot, true, NightKey);
                        break;
                    case DockKind.Heat:
                        Labeled(s, item, "heat", "Traffic", Heat, hot, true, HeatKey);
                        break;
                    case DockKind.Shape:
                        if (Shape != item.Index) s.Fill(item.X, item.Y, item.W, item.H, 12, Lift);
                        Glyph(s, item, ShapeNames[item.Index], Shape == item.Index, hot, true);
                        break;
                    case DockKind.Rate:
                        {
                            bool on = Rate == item.Index && !Paused;
                            s.Fill(item.X, item.Y, item.W, item.H, 16, on ? Accent : hot ? Hover : Lift);
                            s.Text(RateNames[item.Index], item.X, item.Y, item.W, item.H, 15, true, 1, on ? Ink : Light);
                        }
                        break;
                    case DockKind.Drive:
                        s.Fill(item.X, item.Y, item.W, item.H, 16, hot ? GoHot : Go);
                        s.Icon("play", item.X + 22, item.Y + 18, 22, Ink);
                        s.Text("Drive", item.X + 52, item.Y, item.W - 60, item.H, 20, true, 0, Ink);
                        s.Text(DriveKey, item.X, item.Y + 3, item.W - 9, 12, 9, true, 2, 0x990C1A16);
                        break;
                    case DockKind.Build:
                        s.Fill(item.X, item.Y, item.W, item.H, 16, hot ? 0xFF8BF0D6 : Accent);
                        s.Icon("cone", item.X + 20, item.Y + 17, 24, Ink);
                        s.Text("Build", item.X + 52, item.Y, item.W - 60, item.H, 20, true, 0, Ink);
                        s.Text(DriveKey, item.X, item.Y + 3, item.W - 9, 12, 9, true, 2, 0x990C1A16);
                        break;
                    case DockKind.Road:
                        RoadTile(s, item, Shown(Roads[item.Index]), Road == item.Index, hot);
                        break;
                    case DockKind.Height:
                        HeightTile(s, item, HeightLevels[item.Index], Height == item.Index, hot);
                        break;
                    case DockKind.Snap:
                        if (!SnapAngles) s.Fill(item.X, item.Y, item.W, item.H, 12, Lift);
                        Glyph(s, item, "angle", SnapAngles, hot, true);
                        break;
                    case DockKind.Grid:
                        {
                            int feet = RoadPen.GridFeet[item.Index];
                            bool on = Grid == feet;
                            s.Fill(item.X, item.Y, item.W, item.H, 12, on ? Accent : hot ? Hover : Lift);
                            if (feet == 0) s.Text("Off", item.X, item.Y, item.W, item.H, 13, true, 1, on ? Ink : Light);
                            else
                            {
                                // The grid's icon, small, over the spacing of its lines.
                                s.Icon("grid", item.X + item.W / 2 - 7, item.Y + 5, 14, on ? Ink : Dim);
                                s.Text(feet.ToString(), item.X, item.Y + 18, item.W, item.H - 20, 13, true, 1, on ? Ink : Light);
                            }
                        }
                        break;
                }
            }

            if (over.Kind != DockKind.None && over.Kind != DockKind.MiddleChoice && !(list && over.Kind == DockKind.Middle)) Explain(s, over);
        }

        /// <summary>The rounded dark back that every panel sits on.</summary>
        public static void Card(ISurface s, double x, double y, double w, double h, double radius)
        {
            s.Fill(x, y, w, h, radius, Panel);
            s.Stroke(x, y, w, h, radius, 1, Edge);
        }

        /// <summary>A square button with an icon in the middle.</summary>
        /// <summary>A button on the bar: its picture over its name.</summary>
        private static void Labeled(ISurface s, DockItem item, string icon, string name, bool chosen, bool hot, bool enabled, string key = null)
        {
            s.Fill(item.X, item.Y, item.W, item.H, 16, chosen ? Accent : hot && enabled ? Hover : Lift);
            uint ink = chosen ? Ink : enabled ? Light : 0x4DE7EDF0;
            const double size = 26;
            s.Icon(icon, item.X + (item.W - size) / 2, item.Y + 7, size, ink);
            s.Text(name, item.X, item.Y + 36, item.W, 16, 11, true, 1, ink);
            // Its key, small and faint in the corner.
            if (key != null) s.Text(key, item.X, item.Y + 3, item.W - 7, 12, 9, true, 2, chosen ? 0x990C1A16u : 0x80E7EDF0u);
        }

        private static void Glyph(ISurface s, DockItem item, string icon, bool chosen, bool hot, bool enabled)
        {
            if (chosen) s.Fill(item.X, item.Y, item.W, item.H, 12, Accent);
            else if (hot) s.Fill(item.X, item.Y, item.W, item.H, 12, Hover);
            double size = Math.Min(item.W, item.H) * 0.58;
            s.Icon(icon, item.X + (item.W - size) / 2, item.Y + (item.H - size) / 2, size, chosen ? Ink : enabled ? Light : 0x4DE7EDF0);
        }

        /// <summary>A little picture of the road from above: its lanes, lane lines, median and which way it runs.</summary>
        public static void RoadTile(ISurface s, DockItem item, DockRoad road, bool chosen, bool hot)
        {
            int lanes = road.Forward + road.Backward;
            double lane = lanes >= 4 ? 6 : lanes == 3 ? 7 : 8;
            bool twoWay = road.Backward > 0;
            if (road.Turn || road.Bays) lane = 6;
            double gap = !twoWay ? 0 : road.Median ? 6 : road.Turn ? lane : 0;
            double high = lanes * lane + gap + 4, top = item.Y + (item.H - high) / 2;
            double left = item.X, wide = item.W;
            s.Fill(left, item.Y, wide, item.H, 10, Grass);
            s.Fill(left, top, wide, high, 0, Asphalt);
            s.Fill(left, top + 1.2, wide, 1.1, 0, Paint);
            s.Fill(left, top + high - 2.3, wide, 1.1, 0, Paint);

            // Lanes that run back are drawn above the middle and lanes that run forward below it.
            double y = top + 2;
            for (int k = 1; k < road.Backward; k++) Dashes(s, left, y + k * lane, wide);
            y += road.Backward * lane;
            if (twoWay && road.Turn)
            {
                // A lane of asphalt between two yellow lines, with an arrow each way.
                s.Fill(left, y - 0.6, wide, 1.1, 0, Yellow);
                s.Fill(left, y + gap - 0.5, wide, 1.1, 0, Yellow);
                s.Icon("goleft", left + wide / 2 - 9, y + 0.8, gap - 1.4, Paint);
            }
            else if (twoWay && road.Median)
            {
                s.Fill(left, y - 0.6, wide, 1.1, 0, Yellow);
                s.Fill(left, y + gap - 0.5, wide, 1.1, 0, Yellow);
                // With left-turn lanes the grass stops short of the end of the tile, and an arrow lies in the gap.
                double grass = road.Bays ? wide * 0.56 : wide;
                s.Fill(left, y + 1.2, grass, gap - 2.4, 0, 0xFF7DB862);
                // Trees along it: dark round tops, seen from above.
                if (road.Trees) for (double x = left + 9; x < left + wide - 5; x += 14) s.Fill(x - 3.2, y + gap / 2 - 3.2, 6.4, 6.4, 3.2, 0xFF2F6B3A);
                if (road.Bays) s.Icon("goleft", left + wide * 0.78 - 4.5, y + 0.8, gap - 1.4, Paint);
            }
            else if (twoWay)
            {
                s.Fill(left, y - 1.5, wide, 1.1, 0, Yellow);
                s.Fill(left, y + 0.4, wide, 1.1, 0, Yellow);
            }
            y += gap;
            for (int k = 1; k < road.Forward; k++) Dashes(s, left, y + k * lane, wide);
            if (!twoWay)
            {
                // Arrows show which way a one-way road runs.
                double size = Math.Min(lane, 7);
                for (int k = 0; k < road.Forward; k++) s.Icon("arrow", left + wide / 2 - size / 2, y + k * lane + (lane - size) / 2, size, Paint);
            }
            Ring(s, item, 10, chosen, hot);
        }

        /// <summary>A side view: a road on the ground, a deck on legs above it, or a tube below it.</summary>
        private static void HeightTile(ISurface s, DockItem item, int level, bool chosen, bool hot)
        {
            if (chosen) s.Fill(item.X, item.Y, item.W, item.H, 12, Accent);
            else s.Fill(item.X, item.Y, item.W, item.H, 12, hot ? Hover : Lift);
            uint ink = chosen ? Ink : Light, faint = chosen ? 0x660C1A16u : 0x66E7EDF0u;
            double x = item.X + 8, wide = item.W - 16;
            if (level == 0)
            {
                s.Fill(x, item.Y + item.H / 2 - 1.5, wide, 3, 1.5, ink);
            }
            else if (level > 0)
            {
                double ground = item.Y + item.H - 9, deck = ground - 5 - level * 6;
                s.Fill(x, ground, wide, 1.5, 0, faint);
                s.Fill(x + 5, deck, 2.5, ground - deck, 0, ink);
                s.Fill(x + wide - 7.5, deck, 2.5, ground - deck, 0, ink);
                s.Fill(x, deck - 1.5, wide, 3, 1.5, ink);
            }
            else
            {
                double ground = item.Y + 9, top = ground + 2 + (-level - 1) * 6;
                s.Fill(x, ground, wide, 1.5, 0, faint);
                s.Stroke(x + 4, top, wide - 8, 11, 5.5, 2.5, ink);
            }
        }

        private static void Dashes(ISurface s, double left, double y, double wide)
        {
            for (double x = left + 5; x < left + wide - 7; x += 16) s.Fill(x, y - 0.5, 8, 1, 0, Paint);
        }

        private static void Ring(ISurface s, DockItem item, double radius, bool chosen, bool hot)
        {
            if (chosen) s.Stroke(item.X, item.Y, item.W, item.H, radius, 2.5, Accent);
            else if (hot) s.Stroke(item.X, item.Y, item.W, item.H, radius, 1.5, 0x99FFFFFF);
        }

        /// <summary>The card that says what the thing under the pointer is.</summary>
        private void Explain(ISurface s, DockItem item)
        {
            string title, body;
            Describe(item, out title, out body);
            const double w = 290;
            // Roughly how many lines the text will wrap to.
            int lines = 0;
            foreach (string paragraph in body.Split('\n')) lines += Math.Max(1, (int)Math.Ceiling(paragraph.Length / 43.0));
            double h = 14 + 20 + 4 + lines * 16 + 14;
            double x = Math.Max(12, Math.Min(width - w - 12, item.X + item.W / 2 - w / 2));
            double y = Top - 10 - h;
            Card(s, x, y, w, h, 16);
            s.Text(title, x + 16, y + 13, w - 32, 20, 15, true, 0, Light);
            s.Text(body, x + 16, y + 37, w - 32, h - 46, 12, false, 3, 0xFFB9C4CB);
        }

        public void Describe(DockItem item, out string title, out string body)
        {
            title = "";
            body = "";
            switch (item.Kind)
            {
                case DockKind.Tool:
                    title = item.Index == 0 ? "Road" : item.Index == 1 ? "Bulldoze" : item.Index == 2 ? "Replace" : item.Index == 3 ? "Move" : item.Index == 4 ? "Lane" : item.Index == 6 ? "Zones" : item.Index == 7 ? "Count" : "Signs";
                    body = item.Index == 7 ? "Count the vehicles that pass a point. Click a road, and everything that crosses that spot is counted, both ways and in every lane; the number stands over it while the traffic runs.\nA count point can ask for something: so many vehicles before a clock runs out. Set that on its card. The clock starts with the traffic, and the goal is lost if too few have gone by when it reaches nothing.\nKey " + ToolKeys[7] + "."
                        : item.Index == 6 ? "Set ground aside for homes, shops or industry. Pick a zone and drag over the squares to paint them.\nBuildings go up by themselves on zoned squares within three squares of a street or an avenue. A highway serves none.\nClick a building to pick another for its lot (with any tool, even halfway through a road: Alt+click it, or right-click and take the middle of the wheel). Remove, or the bulldozer, takes zoning away.\nKey Z; press it again for the next zone."
                        : item.Index == 5 ? "Set the rules of the road. Click a lane, and a card sets what runs the intersection it leads to (a traffic light, stop signs all round, a stop or yield sign on that street only, or nothing) and the speed limit posted on its road.\nThe rules are Ohio's: a stop sign means stop, then give way to anything close enough to be a danger; with no signs, the driver on the left gives way to the one on the right.\nKey T."
                        : item.Index == 0 ? "Draw roads. Pick a shape and a kind of road, then click on the ground.\nKeys 1, 2 and 3 pick the shape. Tab steps to the next kind of road, Shift+Tab back. Alt+click a road to build more of its kind."
                        : item.Index == 1 ? "Click a road to remove it.\nClick a building to take its lot away, zoning and all, or a zoned square to clear it. Drag over zoned ground to clear a whole patch; roads under it are left alone.\nKey B."
                        : item.Index == 2 ? "Pick a kind of road, then click a road to change it to that kind: wider or narrower, faster or slower, one-way or two.\nClick a building to pick another for its lot, from pictures of every one that fits.\nKey R."
                        : item.Index == 3 ? "Drag a point to move it, and the roads that meet there follow.\nDrag the middle of a road to bend it into a curve, or pull a curve back straight.\nKey M."
                        : "Work on single lanes. Click a lane to pick it, and a card offers to add a lane on that side of the road or take one away.\nDrag along the side of a road to add a lane for just that part: room to pull over, to pass, or to wait to turn. Run it to the end of the road and it becomes a lane of the junction there; run it up to an exit and it is the exit's own lane; start it where a ramp merges in and the ramp keeps its lane.\nKey L.";
                    break;
                case DockKind.Heat:
                    title = "Traffic map";
                    body = "Colors each lane by how held up its traffic has been over the last half minute: green where it flows, then yellow, orange and red, and dark red where it stands. Gray-blue where nobody has been lately; purple where a wreck is in the way.\nKey " + HeatKey + ".";
                    break;
                case DockKind.Night:
                    title = Night ? "Night" : "Day";
                    body = Night ? "It is after dark: street lamps, headlights and signals light the roads. Click for daylight.\nKey K." : "Click to see the same roads after dark, by street lamps and headlights.\nKey K.";
                    break;
                case DockKind.Undo:
                    title = "Undo";
                    body = CanUndo ? "Take back the last change. Ctrl+Z." : "Nothing to take back yet.";
                    break;
                case DockKind.Redo:
                    title = "Redo";
                    body = CanRedo ? "Put back what was undone. Ctrl+Y." : "Nothing has been undone.";
                    break;
                case DockKind.Clear:
                    title = "Clear the map";
                    body = "Remove every road. Undo brings them back.";
                    break;
                case DockKind.Drive:
                    title = "Drive";
                    body = "Open the roads and let the traffic in.\nEnter key.";
                    break;
                case DockKind.Build:
                    title = "Build";
                    body = "Send the traffic home and change the roads.\nEnter key.";
                    break;
                case DockKind.Pause:
                    title = Paused ? "Play" : "Pause";
                    body = "Space bar.";
                    break;
                case DockKind.Step:
                    title = "Step";
                    body = "Move the traffic on by one moment. Period key.";
                    break;
                case DockKind.Rate:
                    title = RateNames[item.Index] + " speed";
                    body = (item.Index == 0 ? "Time runs as it does on the street." : item.Index == 3 ? "Ten times as fast: an hour of traffic in six minutes." : "Time runs faster.") + "\nKey " + (item.Index + 1) + ".";
                    break;
                case DockKind.Shape:
                    title = item.Index == 0 ? "Straight" : item.Index == 1 ? "Curve" : "Roundabout";
                    body = item.Index == 0 ? "Click where the road starts, then where it ends. Keep clicking to carry on from there."
                        : item.Index == 1 ? "Click where the road starts, click again to point it, then sweep it round to where it should end.\nFrom the end of a road it carries on smoothly, with no pointing needed, and each piece flows into the next."
                        : "Click where the middle should be, pull out to the size you want, and click again. Roads that cross the ring join it, and whatever is inside is removed.\nNobody stops for a light: traffic already going round has the right of way.";
                    break;
                case DockKind.Road:
                    title = Roads[item.Index].Title;
                    body = Roads[item.Index].Body;
                    break;
                case DockKind.Zone:
                    title = item.Index == 0 ? "Remove zoning" : ZoneTitles[item.Index] + " zone";
                    body = item.Index == 0 ? "Drag over zoned squares to clear them. Their buildings go with the zoning. A click on a building takes its whole lot. The bulldozer does the same."
                        : item.Index == 1 ? "Homes: houses with yards, and here and there a bigger house or a block of flats."
                        : item.Index == 2 ? "Shops and offices, from a corner shop to a tower."
                        : "Workshops, warehouses and factories.";
                    break;
                case DockKind.Middle:
                    title = "Between the two directions";
                    body = "What divides the two-way roads of this kind: a painted double yellow line, a turning lane down the middle, a grass median, or a median with trees. Click to choose; it shows on the tiles below.\nA road that is already built keeps what it has. The Replace tool changes it.";
                    break;
                case DockKind.Snap:
                    title = "Snap to angles";
                    body = "Pulls a straight road into line when it is nearly straight on from the roads it starts from, square to them, or halfway between. On open ground it lines up with the compass.\nJoining an existing road always comes first, and a grid, when one is on, comes before this.";
                    break;
                case DockKind.Grid:
                    {
                        int feet = RoadPen.GridFeet[item.Index];
                        title = feet == 0 ? "No grid" : feet + " ft grid";
                        body = feet == 0 ? "New points go exactly where you click."
                            : feet == 25 ? "Fine lines, about two lanes apart, for close work that still lines up."
                            : feet == 50 ? "Four lanes apart: for ramps, turn lanes and short links."
                            : feet == 100 ? "For alleys, and the short side of a small block."
                            : feet == 250 ? "A city block. Lay streets along the lines for a square grid of blocks."
                            : "A long block. With the 250 ft grid it gives the oblong blocks of many Midwestern cities.";
                        if (feet > 0) body += "\nThe grid shows on the ground, and every new point lands where two of its lines cross. Joining an existing road still comes first. Key G steps through the grids.";
                    }
                    break;
                case DockKind.Height:
                    {
                        int level = HeightLevels[item.Index];
                        title = level == 0 ? "On the ground" : level > 0 ? "Bridge, level " + level : "Tunnel, level " + -level;
                        body = (HeightNotes[item.Index] ?? "") + "\nPage Up and Page Down, or Shift and the mouse wheel, step through the heights.";
                    }
                    break;
            }
        }
    }
}
