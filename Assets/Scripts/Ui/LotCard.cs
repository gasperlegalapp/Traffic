using System;
using System.Collections.Generic;
using Traffic.Sim;

namespace Traffic.Ui
{
    /// <summary>
    /// The card that sits beside a lot picked by a click on its building: a small picture of
    /// every building that fits the lot's zone and its size, to pick the one that stands there.
    /// The player asked for it: "once it's placed, we can click it and pick from a menu or
    /// selection of options that fit that zone and size of zone". The buildings are set out by
    /// how built up they are (a house, town houses, flats), and picking one makes the lot that.
    /// It still builds up as the traffic runs, and the game chooses what it builds up into;
    /// "Let the game choose" hands the choice back at once. Like the toolbar it lays itself out
    /// and draws onto an ISurface, and has no Unity references.
    /// </summary>
    public sealed class LotCard
    {
        /// <summary>What a click on the card asks for, where it is not a building (a number from 0 up): nothing, the lot taken away, or the choice handed back.</summary>
        public const int None = -3, Remove = -2, Auto = -1;

        public ZoneKind Kind = ZoneKind.Residential;
        /// <summary>How many squares the lot is across.</summary>
        public int Size = 1;
        /// <summary>The building the player picked that stands on the lot now, or -1 where the game chose it; and the one standing on it now.</summary>
        public int Model = -1, Shown;
        /// <summary>The color of this lot's roof, where its building is a house from the kit (ArtFile.RoofColors).</summary>
        public int Roof;
        /// <summary>
        /// Makes the picture of a building: zone, squares across, which of them, roof scheme, to so
        /// many dots a side; four bytes a dot, rows from the top, or null with no art to draw from.
        /// </summary>
        public Func<ZoneKind, int, int, int, int, byte[]> Pictures;

        /// <summary>What the buildings of each zone are called at each level.</summary>
        public static readonly string[][] LevelNames =
        {
            new[] { "", "", "" },
            new[] { "Houses", "Town houses and low blocks", "Flats and towers" },
            new[] { "Shops", "Blocks and offices", "Tall blocks and towers" },
            new[] { "Sheds and workshops", "Works", "Plants with chimneys" },
        };

        private struct Tile
        {
            public int Model;
            public double X, Y;
        }

        private struct Heading
        {
            public string Text;
            public double Y;
        }

        private readonly List<Tile> tiles = new List<Tile>();
        private readonly List<Heading> headings = new List<Heading>();
        private double x, y, high, buttonsTop;
        private const int Columns = 6, Dots = 96;
        private const double TileW = 60, Gap = 6, Pad = 12, ButtonH = 36;
        public const double Wide = 2 * Pad + Columns * TileW + (Columns - 1) * Gap;

        /// <summary>Place the card beside the lot on the screen: to its right, or to its left where there is no room, so that the building stays in view.</summary>
        public void Layout(double anchorX, double anchorY, double screenW, double screenH)
        {
            tiles.Clear();
            headings.Clear();
            int count = Lot.Models(Kind, Size);
            double at = 30;
            for (int level = 0; level <= 2; level++)
            {
                int n = 0;
                for (int m = 0; m < count; m++)
                {
                    if (Lot.LevelOf(Kind, Size, m) != level) continue;
                    if (n == 0)
                    {
                        headings.Add(new Heading { Text = LevelNames[(int)Kind][level], Y = at });
                        at += 20;
                    }
                    tiles.Add(new Tile { Model = m, X = Pad + (n % Columns) * (TileW + Gap), Y = at + (n / Columns) * (TileW + Gap) });
                    n++;
                }
                if (n > 0) at += ((n + Columns - 1) / Columns) * (TileW + Gap) + 4;
            }
            buttonsTop = at + 36;
            high = buttonsTop + ButtonH + 10;
            x = anchorX + 70;
            if (x + Wide > screenW - 8) x = anchorX - 70 - Wide;
            x = Math.Max(8, Math.Min(screenW - Wide - 8, x));
            y = Math.Max(8, Math.Min(screenH - high - 8, anchorY - high / 2));
        }

        public bool Contains(double px, double py)
        {
            return px >= x && px < x + Wide && py >= y && py < y + high;
        }

        private double HalfW => (Wide - 2 * Pad - Gap) / 2;

        /// <summary>What a click at a point asks for: a building, by its place among those of the lot's zone and size, or Auto, Remove or None.</summary>
        public int ItemAt(double px, double py)
        {
            if (!Contains(px, py)) return None;
            foreach (Tile t in tiles)
                if (px >= x + t.X && px < x + t.X + TileW && py >= y + t.Y && py < y + t.Y + TileW) return t.Model;
            if (py >= y + buttonsTop && py < y + buttonsTop + ButtonH)
            {
                if (px >= x + Pad && px < x + Pad + HalfW) return Auto;
                if (px >= x + Pad + HalfW + Gap && px < x + Wide - Pad) return Remove;
            }
            return None;
        }

        public void Draw(ISurface s, double mouseX, double mouseY)
        {
            int over = ItemAt(mouseX, mouseY);
            Dock.Card(s, x, y, Wide, high, 16);
            string across = Size == 1 ? "1 SQUARE ACROSS" : Size + " SQUARES ACROSS";
            s.Text(Dock.ZoneTitles[(int)Kind].ToUpperInvariant() + " LOT  ·  " + across, x + Pad, y + 9, Wide - 2 * Pad, 14, 10, true, 0, Dock.Dim);
            foreach (Heading h in headings) s.Text(h.Text, x + Pad, y + h.Y, Wide - 2 * Pad, 18, 12, true, 0, Dock.Light);
            int shelf = Lot.Shelf(Kind, Size);
            foreach (Tile t in tiles)
            {
                double tx = x + t.X, ty = y + t.Y;
                bool here = t.Model == Shown;
                s.Fill(tx, ty, TileW, TileW, 10, over == t.Model ? Dock.Hover : Dock.Lift);
                // A house from the kit is shown with this lot's own roof; nothing else has one to change.
                int roof = Kind == ZoneKind.Residential && Footprints.Kit[shelf][t.Model] ? Roof : 0;
                int model = t.Model;
                ZoneKind kind = Kind;
                int size = Size;
                Func<ZoneKind, int, int, int, int, byte[]> make = Pictures;
                if (make != null) s.Picture("lot/" + (int)kind + "/" + size + "/" + model + "/" + roof, Dots, () => make(kind, size, model, roof, Dots), tx + 3, ty + 3, TileW - 6);
                else s.Text((t.Model + 1).ToString(), tx, ty, TileW, TileW, 16, true, 1, Dock.Light);
                if (here) s.Stroke(tx, ty, TileW, TileW, 10, 2.5, Dock.Accent);
            }
            string tip = over == Remove ? "Take this lot away: its zoning, its building and its yard."
                : over == Auto ? (Model < 0 ? "The game chose what stands here." : "Hand the choice back: the game puts its own pick here.")
                : over >= 0 ? (over == Shown ? "This is what stands here now." : "Click to build this here. It still builds up as the traffic runs.")
                : Model < 0 ? "Click a building to put it on this lot." : "You picked this building. The lot still builds up as the traffic runs.";
            s.Text(tip, x + Pad, y + buttonsTop - 36, Wide - 2 * Pad, 32, 11, false, 3, Dock.Dim);
            s.Fill(x + Pad, y + buttonsTop, HalfW, ButtonH, 11, over == Auto ? Dock.Hover : Dock.Lift);
            s.Text(Model < 0 ? "The game's choice" : "Let the game choose", x + Pad, y + buttonsTop, HalfW, ButtonH, 13, true, 1, Model < 0 ? Dock.Accent : Dock.Light);
            s.Fill(x + Pad + HalfW + Gap, y + buttonsTop, HalfW, ButtonH, 11, over == Remove ? Dock.Hover : Dock.Lift);
            s.Text("Remove", x + Pad + HalfW + Gap, y + buttonsTop, HalfW, ButtonH, 13, true, 1, Dock.Light);
        }
    }
}
