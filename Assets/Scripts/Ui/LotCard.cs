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

        /// <summary>
        /// What each building is called, under its picture: by zone and squares across (Lot.Shelf),
        /// then in the order the models come in (Footprints). The kits' own buildings have only
        /// letters for names, so these were given from what each looks like; those made in code
        /// are called what they were made as. The player asked for "names under the building
        /// pictures". Kept to a dozen letters, which is what fits under a picture.
        /// </summary>
        public static readonly string[][] Names =
        {
            // Homes, one square across.
            new[] { "Gabled house", "Tall house", "Porch house", "Cottage", "Bungalow", "Solar house", "Town villa", "Loft house", "Modern house", "Solar cabin", "Town houses", "Cottage row", "Walk-up", "Small tower" },
            // Two squares.
            new[] { "Large house", "Family home", "Split-level", "Villa", "Terrace", "Apartments", "Court flats", "Mid-rise", "Twin blocks" },
            // Three squares.
            new[] { "Garden block", "City block", "Condo tower", "Slab tower", "Twin towers", "Tiered flats" },
            // Shops and offices, one square across.
            new[] { "Corner block", "Plain block", "Shop", "Roof terrace", "Awning block", "Tall shops", "Tall offices", "Gas station", "Diner", "Cafe", "Burger bar", "Corner store" },
            // Two squares.
            new[] { "Shop pair", "Long block", "Big block", "Gas station", "Restaurant", "Strip mall", "Office block", "Hotel" },
            // Three squares.
            new[] { "Low offices", "Glass tower", "Blue tower", "Crown tower", "Slim tower", "Grey tower", "Office park", "Head office", "Supermarket", "Retail park" },
            // Industry, one square across.
            new[] { "Shed", "Storage shed", "Hangar", "Sawtooth", "Works block", "Tall works", "Car repair", "Machine shop", "Small works" },
            // Two squares.
            new[] { "Mill", "Workshop", "Loading shed", "Boiler works", "Foundry", "Assembly", "Plant block", "Warehouse", "Fuel depot" },
            // Three squares.
            new[] { "Stack works", "Power plant", "Workshops", "Tank works", "Factory block", "Refinery", "Car factory", "Heavy works", "Freight hub" },
        };

        /// <summary>What one building of a zone and size is called, or nothing where it has no name.</summary>
        public static string NameOf(ZoneKind kind, int size, int model)
        {
            if (kind == ZoneKind.None) return "";
            string[] names = Names[Lot.Shelf(kind, size)];
            return model >= 0 && model < names.Length ? names[model] : "";
        }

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
        /// <summary>The room under each picture for its name.</summary>
        private const double NameH = 13;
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
                    tiles.Add(new Tile { Model = m, X = Pad + (n % Columns) * (TileW + Gap), Y = at + (n / Columns) * (TileW + NameH + Gap) });
                    n++;
                }
                if (n > 0) at += ((n + Columns - 1) / Columns) * (TileW + NameH + Gap) + 4;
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
                if (px >= x + t.X && px < x + t.X + TileW && py >= y + t.Y && py < y + t.Y + TileW + NameH) return t.Model;
            if (py >= y + buttonsTop && py < y + buttonsTop + ButtonH)
            {
                if (px >= x + Pad && px < x + Pad + HalfW) return Auto;
                if (px >= x + Pad + HalfW + Gap && px < x + Wide - Pad) return Remove;
            }
            return None;
        }

        /// <summary>
        /// The picture of one building, on the card or in the middle of the wheel. A house from
        /// the kit is shown with its lot's own roof; nothing else has one to change.
        /// </summary>
        public static void DrawModel(ISurface s, Func<ZoneKind, int, int, int, int, byte[]> make, ZoneKind kind, int size, int model, int lotRoof, double px, double py, double across)
        {
            int roof = kind == ZoneKind.Residential && Footprints.Kit[Lot.Shelf(kind, size)][model] ? lotRoof : 0;
            s.Picture("lot/" + (int)kind + "/" + size + "/" + model + "/" + roof, Dots, () => make(kind, size, model, roof, Dots), px, py, across);
        }

        public void Draw(ISurface s, double mouseX, double mouseY)
        {
            int over = ItemAt(mouseX, mouseY);
            Dock.Card(s, x, y, Wide, high, 16);
            string across = Size == 1 ? "1 SQUARE ACROSS" : Size + " SQUARES ACROSS";
            s.Text(Dock.ZoneTitles[(int)Kind].ToUpperInvariant() + " LOT  ·  " + across, x + Pad, y + 9, Wide - 2 * Pad, 14, 10, true, 0, Dock.Dim);
            foreach (Heading h in headings) s.Text(h.Text, x + Pad, y + h.Y, Wide - 2 * Pad, 18, 12, true, 0, Dock.Light);
            foreach (Tile t in tiles)
            {
                double tx = x + t.X, ty = y + t.Y;
                bool here = t.Model == Shown;
                s.Fill(tx, ty, TileW, TileW, 10, over == t.Model ? Dock.Hover : Dock.Lift);
                if (Pictures != null) DrawModel(s, Pictures, Kind, Size, t.Model, Roof, tx + 3, ty + 3, TileW - 6);
                else s.Text((t.Model + 1).ToString(), tx, ty, TileW, TileW, 16, true, 1, Dock.Light);
                if (here) s.Stroke(tx, ty, TileW, TileW, 10, 2.5, Dock.Accent);
                // Its name, under it: a little wider than the picture, since the gap beside it is free.
                s.Text(NameOf(Kind, Size, t.Model), tx - Gap / 2, ty + TileW, TileW + Gap, NameH, 9, here, 1, here ? Dock.Accent : over == t.Model ? Dock.Light : Dock.Dim);
            }
            string tip = over == Remove ? "Take this lot away: its zoning, its building and its yard."
                : over == Auto ? (Model < 0 ? "The game chose what stands here." : "Hand the choice back: the game puts its own pick here.")
                : over >= 0 ? NameOf(Kind, Size, over) + (over == Shown ? ": this is what stands here now." : ": click to build it here. It still builds up as the traffic runs.")
                : Model < 0 ? "Click a building to put it on this lot." : "You picked this building. The lot still builds up as the traffic runs.";
            s.Text(tip, x + Pad, y + buttonsTop - 36, Wide - 2 * Pad, 32, 11, false, 3, Dock.Dim);
            s.Fill(x + Pad, y + buttonsTop, HalfW, ButtonH, 11, over == Auto ? Dock.Hover : Dock.Lift);
            s.Text(Model < 0 ? "The game's choice" : "Let the game choose", x + Pad, y + buttonsTop, HalfW, ButtonH, 13, true, 1, Model < 0 ? Dock.Accent : Dock.Light);
            s.Fill(x + Pad + HalfW + Gap, y + buttonsTop, HalfW, ButtonH, 11, over == Remove ? Dock.Hover : Dock.Lift);
            s.Text("Remove", x + Pad + HalfW + Gap, y + buttonsTop, HalfW, ButtonH, 13, true, 1, Dock.Light);
        }
    }
}
