using System;
using Traffic.Sim;

namespace Traffic.Ui
{
    /// <summary>What the count tool's card can do.</summary>
    public enum CountAct { None, Fewer, More, Sooner, Longer, Remove }

    /// <summary>
    /// The card that sits beside a count point picked with the count tool. It sets what the
    /// point asks: so many vehicles within so long, or nothing, when it only counts. Like the
    /// toolbar it lays itself out and draws onto an ISurface, and has no Unity references.
    /// </summary>
    public sealed class CountCard
    {
        /// <summary>The vehicles asked for (0 for none) and the seconds they have to pass within.</summary>
        public int Goal;
        public double Seconds = 180;
        /// <summary>It came with a level: the card only says what it asks.</summary>
        public bool Locked;
        public string Name = "";

        private double x, y, high;
        private const double Wide = 252, ButtonH = 36, Step = 44;

        private bool Asks => Goal > 0;
        private double GoalTop => y + 30;
        private double TimeTop => GoalTop + ButtonH + 8;
        private double RemoveTop => (Asks ? TimeTop : GoalTop) + ButtonH + 8 + 40;

        /// <summary>A stretch of time as minutes and seconds: 3:00, 0:30.</summary>
        public static string Clock(double seconds)
        {
            int whole = (int)Math.Round(seconds);
            return whole / 60 + ":" + (whole % 60).ToString("00");
        }

        /// <summary>What a count point asks, in a few words: "30 within 3:00", or "Counts" where it asks nothing.</summary>
        public static string Asked(int goal, double seconds)
        {
            return goal > 0 ? goal + " within " + Clock(seconds) : "Counts";
        }

        /// <summary>Place the card by the count point on the screen: above it, or below if there is no room.</summary>
        public void Layout(double anchorX, double anchorY, double screenW, double screenH)
        {
            high = Locked ? 30 + 30 + 36 : RemoveTop - y + ButtonH + 10;
            x = Math.Max(8, Math.Min(screenW - Wide - 8, anchorX - Wide / 2));
            y = anchorY - high - 34;
            if (y < 8) y = Math.Min(screenH - high - 8, anchorY + 34);
        }

        public bool Contains(double px, double py)
        {
            return px >= x && px < x + Wide && py >= y && py < y + high;
        }

        public CountAct ItemAt(double px, double py)
        {
            if (Locked || !Contains(px, py)) return CountAct.None;
            bool left = px >= x + 10 && px < x + 10 + Step, right = px >= x + Wide - 10 - Step && px < x + Wide - 10;
            if (py >= GoalTop && py < GoalTop + ButtonH) return left ? CountAct.Fewer : right ? CountAct.More : CountAct.None;
            if (Asks && py >= TimeTop && py < TimeTop + ButtonH) return left ? CountAct.Sooner : right ? CountAct.Longer : CountAct.None;
            if (py >= RemoveTop && py < RemoveTop + ButtonH && px >= x + 10 && px < x + Wide - 10) return CountAct.Remove;
            return CountAct.None;
        }

        private void Row(ISurface s, double top, string text, bool lit, bool overLeft, bool overRight)
        {
            s.Fill(x + 10, top, Step, ButtonH, 11, overLeft ? Dock.Hover : Dock.Lift);
            s.Icon("minus", x + 10 + 13, top + 9, 18, Dock.Light);
            s.Text(text, x + 10 + Step, top, Wide - 20 - 2 * Step, ButtonH, 16, true, 1, lit ? Dock.Accent : Dock.Light);
            s.Fill(x + Wide - 10 - Step, top, Step, ButtonH, 11, overRight ? Dock.Hover : Dock.Lift);
            s.Icon("plus", x + Wide - 10 - Step + 13, top + 9, 18, Dock.Light);
        }

        public void Draw(ISurface s, double mouseX, double mouseY)
        {
            CountAct over = ItemAt(mouseX, mouseY);
            Dock.Card(s, x, y, Wide, high, 16);
            s.Text(Name.Length > 0 ? Name.ToUpperInvariant() : "COUNT POINT", x + 12, y + 9, Wide - 24, 14, 10, true, 0, Dock.Dim);
            if (Locked)
            {
                s.Text(Asks ? Goal + " vehicles within " + Clock(Seconds) : "Counts the vehicles that pass", x + 12, y + 28, Wide - 24, 26, 16, true, 0, Dock.Light);
                s.Text("It came with the puzzle. Run a road through it.", x + 12, y + 58, Wide - 24, 30, 11, false, 3, Dock.Dim);
                return;
            }
            Row(s, GoalTop, Asks ? Goal + " vehicles" : "No goal", Asks, over == CountAct.Fewer, over == CountAct.More);
            if (Asks) Row(s, TimeTop, "within " + Clock(Seconds), true, over == CountAct.Sooner, over == CountAct.Longer);
            string tip = over == CountAct.Remove ? "Take this count point away."
                : Asks ? "Met once " + Goal + " vehicles have gone by within any " + Clock(Seconds) + ", either way, in any lane."
                : "It counts every vehicle that passes. Press plus to ask for so many within so long.";
            s.Text(tip, x + 12, RemoveTop - 40, Wide - 24, 32, 11, false, 3, Dock.Dim);
            s.Fill(x + 10, RemoveTop, Wide - 20, ButtonH, 11, over == CountAct.Remove ? Dock.Hover : Dock.Lift);
            s.Text("Remove", x + 10, RemoveTop, Wide - 20, ButtonH, 13, true, 1, Dock.Light);
        }
    }
}
