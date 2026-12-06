using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Traffic.Sim;
using Traffic.Ui;

/// <summary>
/// A page that shows how far the pointer has to go to change tools: the screen as it is with
/// the trips to the toolbar drawn on it, the same screen with the wheel open, and a table of
/// clicks, keys, distance and time for each job (see Audit).
/// </summary>
internal static class Reach
{
    private static string N(double v, string f = "0.#")
    {
        return v.ToString(f, CultureInfo.InvariantCulture);
    }

    private static string Px(double v)
    {
        return Math.Round(v).ToString("#,0", CultureInfo.InvariantCulture) + " px";
    }

    /// <summary>The game's screen, building, with the road tool out: ground, a few roads, the panels and the toolbar.</summary>
    private static string Screen(string over, Action<HtmlSurface> more)
    {
        var s = new HtmlSurface();
        double w = Audit.ScreenW, h = Audit.ScreenH;
        s.Fill(0, 0, w, h, 0, 0xFF6F9C5B);
        // An avenue across the middle and two streets down, with some zoning beside them.
        double[] spot = Audit.Shown;
        for (int i = 0; i < 6; i++) s.Fill(430 + i * 30, spot[1] - 114, 28, 28, 0, 0x8CE0483F);
        for (int i = 0; i < 6; i++) s.Fill(430 + i * 30, spot[1] - 84, 28, 28, 0, 0x8CE0483F);
        for (int i = 0; i < 5; i++) s.Fill(1020 + i * 30, spot[1] + 28, 28, 28, 0, 0x8C3F7FE0);
        s.Fill(0, spot[1] - 26, w, 52, 0, 0xFF3B4147);
        s.Fill(0, spot[1] - 1.5, w, 1.2, 0, 0xFFF2C744);
        s.Fill(0, spot[1] + 0.5, w, 1.2, 0, 0xFFF2C744);
        foreach (double x in new[] { 400.0, 980.0, 1330.0 })
        {
            s.Fill(x - 13, 0, 26, 700, 0, 0xFF3B4147);
            s.Fill(x - 0.6, 0, 1.2, 700, 0, 0xFFF2C744);
        }
        // The panels that are always there.
        Dock.Card(s, 12, 12, 430, 54, 16);
        s.Text("Draw your own   $48,200", 28, 12, 400, 54, 14, true, 0, Dock.Light);
        Dock.Card(s, 12, 76, 300, 400, 16);
        s.Text("MAP", 28, 90, 200, 16, 10, true, 0, Dock.Dim);
        Dock.Card(s, w - 606, 12, 594, 28, 14);
        s.Text("Right-drag moves the view.  Wheel zooms.  Middle-drag, or Q and E, turns it.  N puts north back up.", w - 594, 12, 580, 28, 11, false, 0, Dock.Dim);
        Dock.Card(s, w - 420, 46, 408, 28, 14);
        s.Text("Right-click, or the space bar: the tools, right where the pointer is.", w - 408, 46, 396, 28, 11, false, 0, Dock.Dim);
        Dock dock = Audit.Bar(RoadPen.Road);
        dock.Draw(s, -1, -1);
        more?.Invoke(s);
        return "<div class='mock'><div class='inner'>" + s.Html
            + "<svg viewBox='0 0 " + N(w) + " " + N(h) + "' style='position:absolute;left:0;top:0;width:" + N(w) + "px;height:" + N(h) + "px'>" + over + "</svg></div></div>\n";
    }

    /// <summary>A trip drawn on the screen: a bowed line with an arrowhead and a label partway along.</summary>
    private static string Trip(double x0, double y0, double x1, double y1, double bow, string color, string label, double along = 0.5)
    {
        double mx = (x0 + x1) / 2, my = (y0 + y1) / 2, dx = x1 - x0, dy = y1 - y0, len = Math.Sqrt(dx * dx + dy * dy);
        double cx = mx - dy / len * bow, cy = my + dx / len * bow;
        var b = new StringBuilder();
        b.Append("<path d='M" + N(x0) + " " + N(y0) + " Q" + N(cx) + " " + N(cy) + " " + N(x1) + " " + N(y1) + "' fill='none' stroke='" + color + "' stroke-width='4' stroke-linecap='round' stroke-dasharray='2 9'/>");
        // The arrowhead points along the last of the curve.
        double ax = x1 - cx, ay = y1 - cy, al = Math.Sqrt(ax * ax + ay * ay);
        ax /= al;
        ay /= al;
        b.Append("<path d='M" + N(x1) + " " + N(y1) + " L" + N(x1 - ax * 16 - ay * 8) + " " + N(y1 - ay * 16 + ax * 8) + " L" + N(x1 - ax * 16 + ay * 8) + " " + N(y1 - ay * 16 - ax * 8) + " Z' fill='" + color + "'/>");
        if (label.Length > 0)
        {
            double u = 1 - along, lx = u * u * x0 + 2 * u * along * cx + along * along * x1, ly = u * u * y0 + 2 * u * along * cy + along * along * y1, wide = label.Length * 8.4 + 22;
            b.Append("<rect x='" + N(lx - wide / 2) + "' y='" + N(ly - 15) + "' width='" + N(wide) + "' height='30' rx='15' fill='#141a1e' stroke='" + color + "' stroke-width='1.5'/>");
            b.Append("<text x='" + N(lx) + "' y='" + N(ly + 5.5) + "' text-anchor='middle' font-size='15' font-weight='bold' fill='#fff'>" + label + "</text>");
        }
        return b.ToString();
    }

    private static string Pointer(double x, double y)
    {
        return "<path d='M" + N(x) + " " + N(y) + " l0 26 l7 -6 l5 11 l5 -2 l-5 -11 l9 0 Z' fill='#fff' stroke='#000' stroke-width='1.5' stroke-linejoin='round'/>";
    }

    private static string Cell(Way way, bool best)
    {
        if (way == null) return "<td class='none'>none</td>";
        string work = (way.Clicks > 0.01 ? N(way.Clicks, "0.#") + (way.Clicks > 1.01 ? " clicks" : " click") : "") + (way.Clicks > 0.01 && way.Keys > 0.01 ? ", " : "") + (way.Keys > 0.01 ? N(way.Keys, "0.#") + (way.Keys > 1.01 ? " keys" : " key") : "");
        return "<td" + (best ? " class='best'" : "") + "><b>" + N(way.Seconds, "0.0") + " s</b> &middot; " + Px(way.Travel) + "<br><span>" + work + ": " + System.Net.WebUtility.HtmlEncode(way.Said) + "</span></td>";
    }

    public static string Page()
    {
        List<Job> jobs = Audit.Jobs();
        double[] spot = Audit.Shown;
        Dock road = Audit.Bar(RoadPen.Road);

        // Before: three of the trips, from the middle of the map to the toolbar and back.
        var before = new StringBuilder();
        DockItem zones = Audit.Find(road, DockKind.Tool, RoadPen.Zone), doze = Audit.Find(road, DockKind.Tool, RoadPen.Bulldoze);
        int avenue = 0;
        for (int i = 0; i < RoadType.Toolbar.Length; i++) if (RoadType.Toolbar[i].Group == RoadType.Avenue && RoadType.Toolbar[i].Forward == 2 && RoadType.Toolbar[i].Backward == 2) avenue = i;
        DockItem tile = Audit.Find(road, DockKind.Road, avenue);
        string red = "#ff6b5e";
        foreach (KeyValuePair<DockItem, string> go in new[] { new KeyValuePair<DockItem, string>(zones, "Zones"), new KeyValuePair<DockItem, string>(doze, "Bulldoze"), new KeyValuePair<DockItem, string>(tile, "a kind of road") })
        {
            double tx = go.Key.X + go.Key.W / 2, ty = go.Key.Y + go.Key.H / 2;
            double d = Math.Sqrt((tx - spot[0]) * (tx - spot[0]) + (ty - spot[1]) * (ty - spot[1]));
            before.Append(Trip(spot[0], spot[1], tx, ty - 6, go.Value == "Zones" ? 90 : go.Value == "Bulldoze" ? -90 : 40, red, go.Value + ": " + Px(d * 2) + " there and back", go.Value == "Zones" ? 0.62 : go.Value == "Bulldoze" ? 0.45 : 0.3));
        }
        before.Append(Pointer(spot[0], spot[1]));

        // Now: the wheel open at the same place, over the avenue.
        var wheel = new Wheel { Tool = RoadPen.Road, Zoning = 1, Like = Wheel.Picture(RoadType.Toolbar[avenue]) };
        wheel.OpenAt(spot[0], spot[1], Audit.ScreenW, road.Top - 8);
        WheelItem res = wheel.Place(1);
        var now = new StringBuilder();
        now.Append(Pointer(res.X + res.W - 16, res.Y + res.H - 12));
        double far = Math.Sqrt(Wheel.Rx * Wheel.Rx + Wheel.Ry * Wheel.Ry) * 0.7071;
        now.Append("<rect x='" + N(spot[0] + 250) + "' y='" + N(spot[1] - 150) + "' width='470' height='64' rx='16' fill='#141a1e' stroke='#5ee0c0' stroke-width='1.5'/>");
        now.Append("<text x='" + N(spot[0] + 270) + "' y='" + N(spot[1] - 124) + "' font-size='15' font-weight='bold' fill='#fff'>Right-click: every tool is " + N(Wheel.Ry, "0") + " to " + N(Wheel.Rx, "0") + " px away.</text>");
        now.Append("<text x='" + N(spot[0] + 270) + "' y='" + N(spot[1] - 102) + "' font-size='14' fill='#b9c4cb'>A push in its direction and a click picks it. The middle: more of this road.</text>");

        var b = new StringBuilder();
        b.Append("<!doctype html><meta charset='utf-8'><style>body{margin:0;padding:28px 32px 40px;width:1216px;font-family:Arial,'Liberation Sans',sans-serif;background:#f3f5f1;color:#16241c}"
            + "h1{font-size:26px;margin:0 0 6px}h2{font-size:18px;margin:26px 0 10px}p{font-size:14px;line-height:20px;margin:6px 0;max-width:1000px}"
            + ".mock{position:relative;width:1216px;height:684px;overflow:hidden;border-radius:12px;box-shadow:0 2px 10px rgba(0,0,0,.25)}"
            + ".inner{position:absolute;left:0;top:0;width:1689px;height:950px;transform:scale(.72);transform-origin:0 0}"
            + ".inner div,.inner img{position:absolute;box-sizing:border-box}"
            + "table{border-collapse:collapse;width:1216px;font-size:13px;background:#fff;border-radius:10px;overflow:hidden}th,td{padding:9px 12px;text-align:left;vertical-align:top;border-bottom:1px solid #e3e8e0}"
            + "th{background:#16241c;color:#fff;font-size:12px}td span{color:#5c6b62;font-size:12px}td.none{color:#a3ada6}td.best{background:#e4f7f0}tr.sum td{font-weight:bold;background:#f0f3ee;border-top:2px solid #16241c}"
            + ".nums{display:flex;gap:14px;margin:14px 0 4px}.num{background:#fff;border-radius:10px;padding:12px 16px;flex:1}.num b{display:block;font-size:24px}.num span{font-size:12px;color:#5c6b62}</style>\n");

        // Totals over the jobs.
        double barPx = 0, barS = 0, barClicks = 0, wheelPx = 0, wheelS = 0, wheelClicks = 0, wereS = 0, werePx = 0, nowS = 0, nowPx = 0;
        foreach (Job j in jobs)
        {
            Way mouse = j.Wheel ?? j.Bar, were = j.KeysWere ?? j.Bar;
            barPx += j.Bar.Travel;
            barS += j.Bar.Seconds;
            barClicks += j.Bar.Clicks;
            wheelPx += mouse.Travel;
            wheelS += mouse.Seconds;
            wheelClicks += mouse.Clicks;
            wereS += were.Seconds;
            werePx += were.Travel;
            nowS += j.KeysNow.Seconds;
            nowPx += j.KeysNow.Travel;
        }
        b.Append("<h1>How far the pointer goes to change tools</h1>\n");
        b.Append("<p>A 1920 by 1080 screen, which the game's interface lays out as 1689 by 950 units; distances below are in those units. The work is in the middle of the screen and the tools are at the bottom of it, so every change of tool is a trip down and a trip back.</p>\n");
        b.Append("<div class='nums'>"
            + "<div class='num'><b>" + Px(barPx) + "</b><span>pointer travel for the eight jobs below, by toolbar (" + N(barS, "0.0") + " s, " + N(barClicks, "0") + " clicks)</span></div>"
            + "<div class='num'><b>" + Px(wheelPx) + "</b><span>the same jobs with the mouse alone now, using the wheel where it has the tool (" + N(wheelS, "0.0") + " s, " + N(wheelClicks, "0") + " clicks)</span></div>"
            + "<div class='num'><b>" + Px(nowPx) + "</b><span>with the keys there are now (" + N(nowS, "0.0") + " s); with the keys there were, " + Px(werePx) + " and " + N(wereS, "0.0") + " s, because five of the eight had no key</span></div></div>\n");
        b.Append("<h2>Before: every tool is at the bottom of the screen</h2>\n" + Screen(before.ToString(), null));
        b.Append("<h2>Now: a right-click (or the space bar) brings the tools to the pointer</h2>\n" + Screen(now.ToString(), s => wheel.Draw(s, res.X + res.W / 2, res.Y + res.H / 2)));
        b.Append("<h2>Job by job</h2>\n<table><tr><th style='width:230px'>What the player wants</th><th>Mouse on the toolbar (the only way with the mouse, before)</th><th>Mouse on the wheel (new)</th><th>Keys, before</th><th>Keys, now</th></tr>\n");
        foreach (Job j in jobs)
        {
            b.Append("<tr><td><b>" + System.Net.WebUtility.HtmlEncode(j.Name) + "</b>" + (j.Note.Length > 0 ? "<br><span>" + System.Net.WebUtility.HtmlEncode(j.Note) + "</span>" : "") + "</td>"
                + Cell(j.Bar, false) + Cell(j.Wheel, j.Wheel != null) + Cell(j.KeysWere, false) + Cell(j.KeysNow, j.KeysWere == null) + "</tr>\n");
        }
        b.Append("<tr class='sum'><td>All eight</td><td>" + N(barS, "0.0") + " s &middot; " + Px(barPx) + "</td><td>" + N(wheelS, "0.0") + " s &middot; " + Px(wheelPx) + "</td><td>" + N(wereS, "0.0") + " s &middot; " + Px(werePx) + "</td><td>" + N(nowS, "0.0") + " s &middot; " + Px(nowPx) + "</td></tr></table>\n");
        b.Append("<p style='margin-top:14px'><b>How this was worked out.</b> Clicks, keys and distances are exact: they come from the same layout code the game draws its toolbar with, averaged over fifteen places the pointer might be working at. "
            + "The seconds are estimates, not timings of a person: pointing takes " + N(Audit.FittsA, "0.0#") + " + " + N(Audit.FittsB, "0.0#") + " &times; log2(distance / size + 1) seconds (Fitts's law), a click " + N(Audit.ClickTime, "0.0#") + " s and a key " + N(Audit.KeyTime, "0.0#") + " s. "
            + "The click that does the work itself (lays the road, knocks it down) is the same every way and is left out, and so is the time spent deciding. "
            + "For the wheel the full distance to the middle of the button is counted, though a push of about a third of that in the right direction already picks it. In the totals, a job the wheel has nothing for is counted by toolbar.</p>\n");
        return b.ToString();
    }

    /// <summary>The same numbers as plain text.</summary>
    public static string Table()
    {
        var b = new StringBuilder();
        foreach (Job j in Audit.Jobs())
        {
            b.AppendLine(j.Name);
            foreach (KeyValuePair<string, Way> w in new[] { new KeyValuePair<string, Way>("toolbar", j.Bar), new KeyValuePair<string, Way>("wheel", j.Wheel), new KeyValuePair<string, Way>("keys before", j.KeysWere), new KeyValuePair<string, Way>("keys now", j.KeysNow) })
            {
                if (w.Value == null) continue;
                b.AppendLine("  " + w.Key.PadRight(12) + N(w.Value.Clicks).PadLeft(4) + " clicks " + N(w.Value.Keys).PadLeft(3) + " keys " + Px(w.Value.Travel).PadLeft(9) + "  " + N(w.Value.Seconds, "0.00") + " s   " + w.Value.Said);
            }
        }
        return b.ToString();
    }
}
