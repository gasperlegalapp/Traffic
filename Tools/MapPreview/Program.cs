using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Traffic.Sim;
using Traffic.Ui;

/// <summary>One thing a player might build: a name, and the clicks that build it, in squares of the 50 ft grid.</summary>
internal sealed class Scene
{
    public string Name;
    public Action<Hand> Build;
    /// <summary>The middle of the picture and half its width, in squares.</summary>
    public double X, Y, Half = 5;
    public Scene(string name, Action<Hand> build, double x = 0, double y = 0, double half = 5)
    {
        Name = name;
        Build = build;
        X = x;
        Y = y;
        Half = half;
    }
}

/// <summary>The player's hand on the pen, as the game sets it up: simple building, on the grid.</summary>
internal sealed class Hand
{
    public const double Q = EditableMap.ZoneSquare;
    public readonly RoadPen Pen = new RoadPen { Map = new EditableMap(), Limited = true };
    public readonly List<string> Refused = new List<string>();

    /// <summary>Pick up the road tool with a kind of road and a shape.</summary>
    public Hand Road(string kind, int shape = RoadPen.Straight)
    {
        Pen.Cancel();
        Pen.Tool = RoadPen.Road;
        Pen.Type = RoadType.ById(kind);
        Pen.Shape = shape;
        return this;
    }

    /// <summary>
    /// Lay a road straight on the map from one place to another, with no lane picked at either end: what the pen
    /// does when a road is started on the ring beyond a road's end, or a road's kind is changed afterwards.
    /// </summary>
    public Hand Lay(string kind, double x0, double y0, double x1, double y1)
    {
        string refused = Pen.Map.TryAdd(new Vec(x0 * Q, y0 * Q), new Vec(x1 * Q, y1 * Q), RoadType.ById(kind), true);
        if (refused != null) Refused.Add(refused);
        return this;
    }

    /// <summary>Click at each place in turn (x, y pairs, in squares), then stop drawing.</summary>
    public Hand Clicks(params double[] at)
    {
        for (int i = 0; i + 1 < at.Length; i += 2)
        {
            var p = new Vec(at[i] * Q, at[i + 1] * Q);
            Pen.Hover(p, 0.4);
            string refused;
            Pen.Click(p, out refused);
            if (refused != null) Refused.Add(refused);
            else if (Pen.NoteBad && Pen.Note.Length > 0) Refused.Add(Pen.Note);
        }
        Pen.Cancel();
        return this;
    }
}

internal static class Program
{
    /// <summary>A path that turns on less than this many meters is drawn in red.</summary>
    private const double Tight = 4.5;

    private static string N(double v)
    {
        return v.ToString("0.##", CultureInfo.InvariantCulture);
    }

    private static string Pts(IEnumerable<Vec> pts)
    {
        return string.Join(" ", pts.Select(v => N(v.X) + "," + N(-v.Y)));
    }

    /// <summary>The tightest turn along a path, as a radius in meters, ignoring its first and last points.</summary>
    private static double Tightest(LanePath path)
    {
        double r = double.PositiveInfinity;
        for (int i = 1; i < path.Rad.Length - 1; i++) r = Math.Min(r, path.Rad[i]);
        return r;
    }

    public static string Svg(World w, double cx, double cy, double half, double px, out string notes)
    {
        // The picture's y runs down and the map's runs up.
        double left = cx - half, top = -cy - half;
        var sb = new StringBuilder("<svg xmlns='http://www.w3.org/2000/svg' viewBox='" + N(left) + " " + N(top) + " " + N(half * 2) + " " + N(half * 2) + "' width='" + N(px) + "' height='" + N(px) + "'>");
        sb.Append("<rect x='" + N(left) + "' y='" + N(top) + "' width='" + N(half * 2) + "' height='" + N(half * 2) + "' fill='#7ea35a'/>");
        // The grid, faintly.
        for (double g = -40 * Hand.Q; g <= 40 * Hand.Q; g += Hand.Q)
        {
            sb.Append("<line x1='" + N(g) + "' y1='" + N(top) + "' x2='" + N(g) + "' y2='" + N(top + half * 2) + "' stroke='#ffffff' stroke-opacity='0.12' stroke-width='0.15'/>");
            sb.Append("<line y1='" + N(g) + "' x1='" + N(left) + "' y2='" + N(g) + "' x2='" + N(left + half * 2) + "' stroke='#ffffff' stroke-opacity='0.12' stroke-width='0.15'/>");
        }
        foreach (Strip s in w.Surfaces) sb.Append("<polygon fill='#3d4249' points='" + Pts(s.Left.Concat(s.Right.Reverse())) + "'/>");
        foreach (Node n in w.Nodes) if (n.Box.Count > 2) sb.Append("<polygon fill='#3d4249' points='" + Pts(n.Box) + "'/>");
        foreach (Strip s in w.Medians) sb.Append("<polygon fill='#6fae5a' points='" + Pts(s.Left.Concat(s.Right.Reverse())) + "'/>");
        foreach (Marking m in w.Markings)
        {
            sb.Append("<polyline fill='none' stroke='" + (m.Yellow ? "#f2c230" : "#e8ecf1") + "' stroke-width='" + N(Math.Max(0.22, m.Width * 1.4)) + "' "
                + (m.DashOn > 0 ? "stroke-dasharray='" + N(m.DashOn) + " " + N(m.DashOff) + "' " : "") + "points='" + Pts(m.Pts) + "'/>");
        }
        foreach (StopLine s in w.StopLines) sb.Append("<line x1='" + N(s.A.X) + "' y1='" + N(-s.A.Y) + "' x2='" + N(s.B.X) + "' y2='" + N(-s.B.Y) + "' stroke='#e8ecf1' stroke-width='0.5'/>");
        // The paths cars follow: through junctions in blue, red where the turn is tighter than a car takes comfortably.
        double worst = double.PositiveInfinity;
        foreach (Lane l in w.Lanes)
        {
            double r = Tightest(l.Path);
            bool conn = l.Kind == LaneKind.Connector;
            // Turning round at a dead end is tight by nature, and not what is being looked for.
            bool turnRound = conn && l.Node >= 0 && w.Nodes[l.Node].DeadEnd;
            if (turnRound) continue;
            if (r < worst) worst = r;
            string color = r < Tight ? "#ff3b30" : conn ? "#6cb8ff" : "#ffb37a";
            sb.Append("<polyline fill='none' stroke='" + color + "' stroke-opacity='" + (conn || r < Tight ? "0.9" : "0.45") + "' stroke-width='" + (r < Tight ? "0.4" : "0.2") + "' points='" + Pts(l.Path.Pts) + "'/>");
        }
        sb.Append("</svg>");
        var say = new List<string>();
        foreach (Node n in w.Nodes)
        {
            if (n.Arms.Count < 2) continue;
            say.Add(n.Arms.Count + " arms " + n.DefaultMode + " r" + N(n.Radius));
        }
        notes = string.Join("; ", say) + " | tightest path " + (double.IsInfinity(worst) ? "straight" : N(worst) + " m");
        return sb.ToString();
    }

    /// <summary>
    /// Traffic over the roads for a few minutes, arriving at every open road end and going where it likes:
    /// how much longer journeys took than on empty roads, how fast cars went against the limit, and the crashes.
    /// </summary>
    public static string Flow(World w, out double pace, out double delay, out int crashes)
    {
        // The same traffic in all, whatever the number of lanes it comes in by: twenty vehicles a minute. Three runs,
        // each of five minutes, because one run alone says as much about its luck as about the roads.
        int ways = 0;
        foreach (Approach entry in w.Entries) ways += entry.Outbound.Count;
        double sum = 0, took = 0, ideal = 0;
        int n = 0, arrived = 0;
        crashes = 0;
        foreach (uint seed in new uint[] { 11, 12, 13 })
        {
            var sim = new Simulation(w, seed) { ArrivalsPerMinute = 20.0 / Math.Max(1, ways), UseRoutes = true };
            for (int step = 0; step < 30 * 300; step++)
            {
                sim.Step();
                if (step % 30 != 0 || step < 30 * 45) continue;
                foreach (Car c in sim.Cars)
                {
                    sum += Math.Min(1.2, c.V / w.Lanes[c.Lane].SpeedLimit);
                    n++;
                }
            }
            took += sim.TripSeconds;
            ideal += sim.TripIdeal;
            arrived += sim.Arrived;
            crashes += sim.Crashes;
        }
        pace = n > 0 ? sum / n : 0;
        delay = ideal > 0 ? took / ideal : 0;
        return "pace " + N(pace * 100) + "% of the limit, trips " + N(delay) + "x empty-road time, " + arrived + " arrived, " + crashes + " crashes";
    }

    private static void Main(string[] args)
    {
        var page = new StringBuilder("<!doctype html><meta charset='utf-8'><style>body{margin:0;padding:14px;font-family:Arial,'Liberation Sans',sans-serif;background:#e9ede6;width:1500px}"
            + ".s{display:inline-block;vertical-align:top;margin:0 12px 14px 0}.s b{font-size:13px}.s p{font-size:11px;color:#44524a;margin:3px 0 0;line-height:14px}.bad{color:#b3261e}</style>\n");
        string only = args.Length > 1 ? args[1] : null;
        int size = args.Length > 2 ? int.Parse(args[2]) : 480;
        double paceSum = 0, delaySum = 0;
        int crashSum = 0, scenes = 0;
        // Or, given a folder of saved maps (one line of text each, as the game saves them), draw those instead.
        var all = Scenes.All();
        if (only != null && Directory.Exists(only))
        {
            all = new List<Scene>();
            foreach (string file in Directory.GetFiles(only, "*.txt").OrderBy(f => f))
            {
                string text = File.ReadAllText(file).Trim();
                EditableMap read = EditableMap.Parse(text, 0);
                double reach = 60;
                foreach (Vec v in read.Nodes) reach = Math.Max(reach, Math.Max(Math.Abs(v.X), Math.Abs(v.Y)) + 20);
                all.Add(new Scene(Path.GetFileNameWithoutExtension(file), h => h.Pen.Map = EditableMap.Parse(text, 0), 0, 0, reach / Hand.Q));
            }
            only = null;
        }
        foreach (Scene scene in all)
        {
            if (only != null && !only.Split('|').Any(part => scene.Name.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0)) continue;
            var hand = new Hand();
            string notes, svg;
            try
            {
                scene.Build(hand);
                World w = hand.Pen.Map.ToWorld();
                svg = Svg(w, scene.X * Hand.Q, scene.Y * Hand.Q, scene.Half * Hand.Q, size, out notes);
                double pace, delay;
                int crashes;
                notes += " | " + Flow(w, out pace, out delay, out crashes);
                paceSum += pace;
                delaySum += delay;
                crashSum += crashes;
                scenes++;
            }
            catch (Exception e)
            {
                svg = "";
                notes = "FAILED: " + e.Message;
            }
            page.Append("<div class='s'>" + svg + "<br><b>" + System.Net.WebUtility.HtmlEncode(scene.Name) + "</b><p>" + System.Net.WebUtility.HtmlEncode(notes) + "</p>"
                + (hand.Refused.Count > 0 ? "<p class='bad'>" + System.Net.WebUtility.HtmlEncode(string.Join(" / ", hand.Refused)) + "</p>" : "") + "</div>\n");
            Console.WriteLine(scene.Name + ": " + notes + (hand.Refused.Count > 0 ? "  REFUSED: " + string.Join(" / ", hand.Refused) : ""));
        }
        if (scenes > 0) Console.WriteLine("ALL " + scenes + " scenes: pace " + N(paceSum / scenes * 100) + "%, trips " + N(delaySum / scenes) + "x, crashes " + crashSum);
        File.WriteAllText(args.Length > 0 ? args[0] : "map.html", page.ToString());
    }
}

internal static class Scenes
{
    public static List<Scene> All()
    {
        const int Curve = RoadPen.Curve;
        return new List<Scene>
        {
            new Scene("A straight street", h => h.Road("s2").Clicks(-8, 0, 8, 0)),
            new Scene("A straight avenue", h => h.Road("a4p").Clicks(-8, 0, 8, 0)),
            new Scene("Two streets cross", h => h.Road("s2").Clicks(-8, 0, 8, 0).Clicks(0, -8, 0, 8)),
            new Scene("Two avenues cross", h => h.Road("a4p").Clicks(-8, 0, 8, 0).Clicks(0, -8, 0, 8)),
            new Scene("A diagonal street across a street", h => h.Road("s2").Clicks(-8, 0, 8, 0).Clicks(-5, -7, 7, 5)),
            new Scene("Close up: a diagonal street across a street", h => h.Road("s2").Clicks(-8, 0, 8, 0).Clicks(-5, -7, 7, 5), 2, 0, 2),
            new Scene("Close up: a diagonal ends on a street", h => h.Road("s2").Clicks(-8, 0, 8, 0).Clicks(-6, -7, 1, 0), 1, 0, 2),
            new Scene("Close up: a diagonal avenue across an avenue", h => h.Road("a4p").Clicks(-8, 0, 8, 0).Clicks(-5, -7, 7, 5), 2, 0, 3),
            new Scene("Close up: a one-way street leaves an avenue at 45", h => h.Road("a4p").Clicks(-8, 0, 8, 0).Road("s1").Clicks(0, 0, 6, -6), 1.5, -1, 2.5),
            new Scene("Close up: a street turns into an avenue at a corner", h => h.Road("s2").Clicks(-8, 0, 0, 0).Road("a4p").Clicks(0, 0, 0, 8), 0, 1, 2.5),
            new Scene("Close up: a roundabout on a crossroads of avenues", h => h.Road("a4p").Clicks(-8, 0, 8, 0).Clicks(0, -8, 0, 8).Road("a4p", RoadPen.Roundabout).Clicks(0, 0, 3, 0), 2, 0, 2.6),
            new Scene("Close up: a roundabout on a crossroads of streets", h => h.Road("s2").Clicks(-8, 0, 8, 0).Clicks(0, -8, 0, 8).Road("s2", RoadPen.Roundabout).Clicks(0, 0, 2, 0), 1, 0, 2.2),
            new Scene("Close up: an on-ramp joins a highway at 45", h => h.Road("h2").Clicks(-8, 0, 8, 0).Road("h1").Clicks(-7, -7, 0, 0), -0.5, -0.5, 2),
            new Scene("Close up: a tee, street on avenue", h => h.Road("a4p").Clicks(-8, 0, 8, 0).Road("s2").Clicks(0, 0, 0, 8), 0, 0, 2),
            new Scene("A diagonal avenue across an avenue", h => h.Road("a4p").Clicks(-8, 0, 8, 0).Clicks(-5, -7, 7, 5)),
            new Scene("A diagonal through a crossroads", h => h.Road("s2").Clicks(-8, 0, 8, 0).Clicks(0, -8, 0, 8).Clicks(-7, -7, 7, 7)),
            new Scene("A diagonal ends on a street", h => h.Road("s2").Clicks(-8, 0, 8, 0).Clicks(-6, -7, 1, 0)),
            new Scene("A diagonal ends on an avenue", h => h.Road("a4p").Clicks(-8, 0, 8, 0).Road("s2").Clicks(-6, -7, 1, 0)),
            new Scene("A diagonal ends at a crossroads", h => h.Road("s2").Clicks(-8, 0, 8, 0).Clicks(0, -8, 0, 8).Clicks(-7, -7, 0, 0)),
            new Scene("One click to somewhere off the eight ways", h => h.Road("s2").Clicks(-7, -3, 7, 4)),
            new Scene("The same with an avenue", h => h.Road("a4p").Clicks(-7, -3, 7, 4)),
            new Scene("A corner of a block, streets", h => h.Road("s2").Clicks(-7, 0, 0, 0, 0, 7)),
            new Scene("A corner of a block, avenues", h => h.Road("a4p").Clicks(-7, 0, 0, 0, 0, 7)),
            new Scene("A 45 degree kink in a street", h => h.Road("s2").Clicks(-8, 0, 0, 0, 6, 6)),
            new Scene("A 45 degree kink in an avenue", h => h.Road("a4p").Clicks(-8, 0, 0, 0, 6, 6)),
            new Scene("A sharp kink back (135 degrees)", h => h.Road("s2").Clicks(-8, 0, 2, 0, -4, 6)),
            new Scene("A curve, street", h => h.Road("s2", Curve).Clicks(-7, 0, -2, 0, 3, 5)),
            new Scene("A curve, avenue", h => h.Road("a4", Curve).Clicks(-7, 0, -2, 0, 3, 5)),
            new Scene("A street carries on as an avenue", h => h.Road("s2").Clicks(-8, 0, 0, 0).Road("a4").Clicks(0, 0, 8, 0)),
            new Scene("A street turns into an avenue at a corner", h => h.Road("s2").Clicks(-8, 0, 0, 0).Road("a4").Clicks(0, 0, 0, 8)),
            new Scene("Three roads meet in a Y", h => h.Road("s2").Clicks(-8, 0, 0, 0).Clicks(0, 0, 6, 6).Clicks(0, 0, 6, -6)),
            new Scene("A zigzag of short pieces", h => h.Road("s2").Clicks(-8, -2, -5, -2, -5, 1, -2, 1, -2, 4, 1, 4, 1, 7)),
            new Scene("A staircase on the slant", h => h.Road("s2").Clicks(-8, -4, -5, -4, -3, -2, 0, -2, 2, 0, 5, 0, 7, 2)),
            new Scene("Two diagonals crossing a street close together", h => h.Road("s2").Clicks(-8, 0, 8, 0).Clicks(-6, -4, 2, 4).Clicks(-3, -4, 5, 4)),
            new Scene("An X of two diagonals", h => h.Road("s2").Clicks(-7, -7, 7, 7).Clicks(-7, 7, 7, -7)),
            new Scene("A one-way street leaves an avenue at 45", h => h.Road("a4p").Clicks(-8, 0, 8, 0).Road("s1").Clicks(0, 0, 6, -6)),
            new Scene("A ramp off a highway", h => h.Road("h2").Clicks(-8, 0, 8, 0).Road("h1").Clicks(-2, 0, 5, -7)),
            new Scene("A tee, street on avenue", h => h.Road("a4p").Clicks(-8, 0, 8, 0).Road("s2").Clicks(0, 0, 0, 8)),
            new Scene("A small block of streets", h => h.Road("s2").Clicks(-6, -3, 6, -3).Clicks(-6, 3, 6, 3).Clicks(-3, -6, -3, 6).Clicks(3, -6, 3, 6)),
            new Scene("A diagonal across a small block", h => h.Road("s2").Clicks(-6, -3, 6, -3).Clicks(-6, 3, 6, 3).Clicks(-3, -6, -3, 6).Clicks(3, -6, 3, 6).Clicks(-7, -7, 7, 7)),
            new Scene("A roundabout on a crossroads of streets", h => h.Road("s2").Clicks(-8, 0, 8, 0).Clicks(0, -8, 0, 8).Road("s2", RoadPen.Roundabout).Clicks(0, 0, 2, 0), 0, 0, 3.5),
            new Scene("A roundabout on a crossroads of avenues", h => h.Road("a4p").Clicks(-8, 0, 8, 0).Clicks(0, -8, 0, 8).Road("a4p", RoadPen.Roundabout).Clicks(0, 0, 3, 0), 0, 0, 4.5),
            new Scene("A curve that ends on a street", h => h.Road("s2").Clicks(-8, 3, 8, 3).Road("s2", Curve).Clicks(-6, -4, -2, -4, 2, 3), 0, 0, 5),
            new Scene("A curve across a street", h => h.Road("s2").Clicks(-8, 0, 8, 0).Road("s2", Curve).Clicks(-6, -6, -6, -3, 2, 5), 0, 0, 5),
            new Scene("An on-ramp joins a highway at 45", h => h.Road("h2").Clicks(-8, 0, 8, 0).Road("h1").Clicks(-7, -7, 0, 0), -1, -1, 4),
            new Scene("An avenue's one-way pair crossed by a one-way street", h => h.Road("a1x2").Clicks(-8, 1, 8, 1).Road("a1x2").Clicks(8, -1, -8, -1).Road("s1").Clicks(0, -7, 0, 7), 0, 0, 3.5),
            new Scene("A highway forks", h => h.Road("h2").Clicks(-8, 0, 0, 0).Road("h1").Clicks(0, 0, 8, 0).Road("h1").Clicks(0, 0, 7, -7), 1, -1, 4),
            new Scene("A diagonal starts on a street", h => h.Road("s2").Clicks(-8, 0, 8, 0).Clicks(0, 0, 6, 6), 0, 1, 4),
            new Scene("A street between two avenues three squares apart", h => h.Road("a4p").Clicks(-8, 0, 8, 0).Clicks(-8, 3, 8, 3).Road("s2").Clicks(0, -4, 0, 7), 0, 1.5, 4),
            new Scene("A highway with a median crossed by a street", h => h.Road("h4d").Clicks(-8, 0, 8, 0).Road("s2").Clicks(0, -6, 0, 6), 0, 0, 3.5),
            new Scene("A two-way street off the end of a one-way street", h => h.Road("s1").Clicks(-8, 0, 0, 0).Road("s2").Clicks(0, 0, 8, 0), 0, 0, 3),
            new Scene("A corner then a tee close by", h => h.Road("s2").Clicks(-7, 0, 0, 0, 0, 7).Clicks(0, 3, 6, 3), 1, 2, 4),
            new Scene("One lane becomes two", h => h.Lay("s1", -8, 0, 0, 0).Lay("s1x2", 0, 0, 8, 0), 0, 0, 2.5),
            new Scene("Two lanes become one", h => h.Lay("s1x2", -8, 0, 0, 0).Lay("s1", 0, 0, 8, 0), -2, 0, 3.5),
            new Scene("Four lanes one way run into an avenue", h => h.Lay("a4p", -8, 0, 0, 0).Lay("h4", 8, 0, 0, 0), 0, 0, 4),
            new Scene("A two-way street divides into two one-way streets", h => h.Lay("s2", -8, 0, 0, 0).Lay("s1", 0, 0, 3, -3).Lay("s1", 3, -3, 8, -3).Lay("s1", 8, 2, 2, 2).Lay("s1", 2, 2, 0, 0), 1, 0, 3),
            new Scene("Both roads drawn away from the split: the second turns round", h => h.Road("s2").Clicks(-8, 0, 0, 0).Road("s1").Clicks(0, 0, 3, -3, 8, -3).Road("s1").Clicks(0, 0, 2, 2, 5, 2, 8, 2), 1, 0, 3),
            new Scene("Divides and comes back together", h => h.Road("s2").Clicks(-8, 0, -4, 0).Road("s1").Clicks(-4, 0, -2, 2, 2, 2, 4, 0).Road("s2").Clicks(4, 0, 8, 0).Road("s1").Clicks(4, 0, 2, -2, -2, -2, -4, 0), 0, 0, 5.5),
            new Scene("A two-way street goes on as one-way", h => h.Road("s2").Clicks(-8, 0, 0, 0).Road("s1").Clicks(0, 0, 8, 0), 0, 0, 2.5),
            new Scene("A one-way curve sweeps in to join a street before its corner", h => h.Road("s2").Clicks(-8, 0, 4, 0, 4, -7).Road("s1", Curve).Clicks(-4, 6, -4, 4, -1, 0), 0, 1, 4),
            new Scene("The same, joining an avenue", h => h.Road("a4p").Clicks(-8, 0, 5, 0, 5, -7).Road("s1", Curve).Clicks(-5, 6, -5, 4, -1, 0), 0, 1, 4),
            new Scene("A one-way curve leaves a street", h => h.Road("s2").Clicks(-8, 0, 6, 0).Road("s1", Curve).Clicks(-2, 0, 0, 0, 3, -3), 0, -1, 4),
            new Scene("A road run to the middle of a road at a slant, then on", h => h.Road("s2").Clicks(-8, 2, 8, 2).Clicks(-6, -6, 2, 2, 8, 8)),
        };
    }
}
