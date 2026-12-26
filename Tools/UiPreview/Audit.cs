using System;
using System.Collections.Generic;
using Traffic.Sim;
using Traffic.Ui;

/// <summary>
/// One way of getting a job done: the clicks and keys it takes and how far the pointer goes,
/// averaged over the places on the map the player might be working at.
/// </summary>
public sealed class Way
{
    public double Clicks, Keys, Travel, Seconds;
    /// <summary>In a few words, what the hand does.</summary>
    public string Said = "";
    /// <summary>The pointer's path from one place in the middle of the map, for drawing: x, y pairs.</summary>
    public readonly List<double> Path = new List<double>();
}

/// <summary>Something the player wants to do, and the ways there are to do it.</summary>
public sealed class Job
{
    public string Name = "", Note = "";
    /// <summary>With the mouse on the toolbar, which was the only way with the mouse.</summary>
    public Way Bar;
    /// <summary>With the mouse on the wheel at the pointer. Null where the wheel has nothing for it.</summary>
    public Way Wheel;
    /// <summary>With the keys there were before, or null if there was none.</summary>
    public Way KeysWere;
    /// <summary>With the keys there are now.</summary>
    public Way KeysNow;
}

/// <summary>The pointer and the other hand, at work: it counts what they do.</summary>
public sealed class Hand
{
    private double x, y;
    private readonly double homeX, homeY;
    public readonly Way Way = new Way();

    public Hand(double atX, double atY)
    {
        x = homeX = atX;
        y = homeY = atY;
        Way.Path.Add(x);
        Way.Path.Add(y);
    }

    public double X => x;
    public double Y => y;

    /// <summary>Move the pointer to something of a given size.</summary>
    public void To(double tx, double ty, double size)
    {
        double d = Math.Sqrt((tx - x) * (tx - x) + (ty - y) * (ty - y));
        Way.Travel += d;
        Way.Seconds += Audit.Pointing(d, size);
        x = tx;
        y = ty;
        Way.Path.Add(x);
        Way.Path.Add(y);
    }

    public void To(DockItem item)
    {
        To(item.X + item.W / 2, item.Y + item.H / 2, Math.Min(item.W, item.H));
    }

    public void Click()
    {
        Way.Clicks++;
        Way.Seconds += Audit.ClickTime;
    }

    public void Key(int times = 1)
    {
        Way.Keys += times;
        Way.Seconds += times * Audit.KeyTime;
    }

    /// <summary>Back to the place on the map being worked on.</summary>
    public void Home()
    {
        To(homeX, homeY, Audit.SpotSize);
    }

    /// <summary>Open the wheel where the pointer is, and pick from its ring (or its middle, with -1).</summary>
    public void Wheel(int sector, double bottom)
    {
        var wheel = new Wheel();
        Click();
        wheel.OpenAt(x, y, Audit.ScreenW, bottom);
        WheelItem item = sector < 0 ? wheel.Middle() : wheel.Place(sector);
        // The whole eighth of the ring picks, so the target is far bigger than its button; the button's own size is counted, to be on the safe side.
        To(item.X + item.W / 2, item.Y + item.H / 2, Math.Min(item.W, item.H));
        Click();
    }
}

/// <summary>
/// How much work the interface asks for. The screen is 1920 by 1080, which the game's interface
/// treats as 1689 by 950 units. Clicks, keys and distances come straight from the layout the game
/// uses; the seconds are estimates from Fitts's law and the keystroke-level model, not timings
/// of a person, and leave out the time spent thinking, which is the same either way.
/// </summary>
public static class Audit
{
    public const double ScreenW = 1689, ScreenH = 950;
    /// <summary>Pointing takes a + b * log2(distance / size + 1) seconds; these are middling values for a mouse.</summary>
    public const double FittsA = 0.1, FittsB = 0.17;
    /// <summary>Pressing and letting go of a mouse button, and of a key.</summary>
    public const double ClickTime = 0.2, KeyTime = 0.28;
    /// <summary>How big the place on the map is that the pointer goes back to: about a square of the grid.</summary>
    public const double SpotSize = 40;

    public static double Pointing(double distance, double size)
    {
        return distance < 1 ? 0 : FittsA + FittsB * Math.Log(distance / size + 1, 2);
    }

    /// <summary>The kinds of road as the game's tray lists them, with only what laying the tray out needs.</summary>
    public static DockRoad[] Tiles()
    {
        var tiles = new List<DockRoad>();
        foreach (RoadType t in RoadType.Toolbar)
        {
            tiles.Add(new DockRoad { Group = RoadType.GroupNames[t.Group], Title = t.Name, Forward = t.Forward, Backward = t.Backward, Median = t.Median > 0, Turn = t.CenterLane, Bays = t.Bays, Class = t.Group, Chooses = !t.OneWay && t.Group != RoadType.Highway });
        }
        return tiles.ToArray();
    }

    /// <summary>The toolbar as it stands while building with a given tool out.</summary>
    public static Dock Bar(int tool)
    {
        var dock = new Dock { OwnMap = true, Building = true, Limited = true, Tool = tool, Roads = Tiles(), CanUndo = true, Grid = 50, Hint = "Click where the road starts." };
        dock.Layout(ScreenW, ScreenH);
        return dock;
    }

    public static DockItem Find(Dock dock, DockKind kind, int index)
    {
        foreach (DockItem item in dock.Items) if (item.Kind == kind && item.Index == index) return item;
        throw new InvalidOperationException("Nothing on the toolbar of kind " + kind + " number " + index);
    }

    /// <summary>The places on the map the player might be working at: fifteen, spread over the part of the screen the panels leave clear.</summary>
    public static List<double[]> Spots()
    {
        var spots = new List<double[]>();
        foreach (double fy in new[] { 0.22, 0.4, 0.58 })
        {
            foreach (double fx in new[] { 0.3, 0.4, 0.5, 0.6, 0.7 }) spots.Add(new[] { ScreenW * fx, ScreenH * fy });
        }
        return spots;
    }

    /// <summary>The one spot whose paths are drawn: the middle of the clear part of the screen.</summary>
    public static double[] Shown => new[] { ScreenW * 0.5, ScreenH * 0.4 };

    /// <summary>Do something from every spot and average what it took.</summary>
    public static Way Measure(string said, Action<Hand> act)
    {
        var mean = new Way { Said = said };
        List<double[]> spots = Spots();
        foreach (double[] spot in spots)
        {
            var hand = new Hand(spot[0], spot[1]);
            act(hand);
            mean.Clicks += hand.Way.Clicks / spots.Count;
            mean.Keys += hand.Way.Keys / spots.Count;
            mean.Travel += hand.Way.Travel / spots.Count;
            mean.Seconds += hand.Way.Seconds / spots.Count;
        }
        var shown = new Hand(Shown[0], Shown[1]);
        act(shown);
        mean.Path.AddRange(shown.Way.Path);
        return mean;
    }

    /// <summary>
    /// The changes of tool that building a neighborhood is made of. The work itself (the click
    /// that lays the road or knocks it down) is the same whichever way the tool was reached,
    /// and is not counted.
    /// </summary>
    public static List<Job> Jobs()
    {
        Dock road = Bar(RoadPen.Road), zone = Bar(RoadPen.Zone), plain = Bar(RoadPen.Bulldoze);
        DockItem Tool(Dock d, int tool) { return Find(d, DockKind.Tool, tool); }
        // The wheel keeps clear of the toolbar and of the tray above it, which differ from tool to tool.
        double roadTop = road.Top - 8, zoneTop = zone.Top - 8, plainTop = plain.Top - 8;
        int avenue = 0;
        for (int i = 0; i < RoadType.Toolbar.Length; i++) if (RoadType.Toolbar[i].Group == RoadType.Avenue && RoadType.Toolbar[i].Forward == 2 && RoadType.Toolbar[i].Backward == 2) avenue = i;
        var jobs = new List<Job>();

        jobs.Add(new Job
        {
            Name = "Zone homes beside the street just drawn",
            Bar = Measure("Zones, back", h => { h.To(Tool(road, RoadPen.Zone)); h.Click(); h.Home(); }),
            Wheel = Measure("right-click, Residential", h => { h.Wheel(1, roadTop); h.Home(); }),
            KeysNow = Measure("Z", h => h.Key()),
        });
        jobs.Add(new Job
        {
            Name = "Then shops across the road",
            Bar = Measure("Commercial, back", h => { h.To(Find(zone, DockKind.Zone, 2)); h.Click(); h.Home(); }),
            Wheel = Measure("right-click, Commercial", h => { h.Wheel(2, zoneTop); h.Home(); }),
            KeysNow = Measure("Z", h => h.Key()),
        });
        jobs.Add(new Job
        {
            Name = "Back to drawing roads",
            Bar = Measure("Road, back", h => { h.To(Tool(zone, RoadPen.Road)); h.Click(); h.Home(); }),
            Wheel = Measure("right-click, Road", h => { h.Wheel(0, zoneTop); h.Home(); }),
            KeysWere = Measure("1", h => h.Key()),
            KeysNow = Measure("1", h => h.Key()),
        });
        jobs.Add(new Job
        {
            Name = "Knock down a mistake and carry on drawing",
            Bar = Measure("Bulldoze, back, Road, back", h => { h.To(Tool(road, RoadPen.Bulldoze)); h.Click(); h.Home(); h.To(Tool(plain, RoadPen.Road)); h.Click(); h.Home(); }),
            Wheel = Measure("right-click, Bulldoze; right-click, Road", h => { h.Wheel(4, roadTop); h.Home(); h.Wheel(0, plainTop); h.Home(); }),
            KeysWere = Measure("B, then 1", h => h.Key(2)),
            KeysNow = Measure("B, then 1", h => h.Key(2)),
        });
        jobs.Add(new Job
        {
            Name = "Put up a stop sign and carry on drawing",
            Bar = Measure("Signs, back, Road, back", h => { h.To(Tool(road, RoadPen.Signs)); h.Click(); h.Home(); h.To(Tool(plain, RoadPen.Road)); h.Click(); h.Home(); }),
            Wheel = Measure("right-click, Signs; right-click, Road", h => { h.Wheel(6, roadTop); h.Home(); h.Wheel(0, plainTop); h.Home(); }),
            KeysWere = Measure("T, then 1", h => h.Key(2)),
            KeysNow = Measure("T, then 1", h => h.Key(2)),
        });
        jobs.Add(new Job
        {
            Name = "Build more of the avenue the pointer is on",
            Note = "Before, this also meant working out which tile the road was.",
            Bar = Measure("its tile in the tray, back", h => { h.To(Find(road, DockKind.Road, avenue)); h.Click(); h.Home(); }),
            Wheel = Measure("right-click, More of this", h => h.Wheel(-1, roadTop)),
            KeysNow = Measure("Alt and a click", h => { h.Key(); h.Click(); }),
        });
        jobs.Add(new Job
        {
            Name = "Pick another building for the lot the pointer is on",
            Note = "As far as its card of buildings opening.",
            Bar = Measure("Zones, back, the building", h => { h.To(Tool(road, RoadPen.Zone)); h.Click(); h.Home(); h.Click(); }),
            Wheel = Measure("right-click, Change this", h => h.Wheel(-1, roadTop)),
            KeysNow = Measure("Alt and a click", h => { h.Key(); h.Click(); }),
        });
        jobs.Add(new Job
        {
            Name = "A bridge, then back on the ground",
            Bar = Measure("Bridge tile, back, Ground tile, back", h => { h.To(Find(road, DockKind.Height, 1)); h.Click(); h.Home(); h.To(Find(road, DockKind.Height, 0)); h.Click(); h.Home(); }),
            KeysNow = Measure("Page Up, then Page Down (or Shift and the wheel)", h => h.Key(2)),
        });
        jobs.Add(new Job
        {
            Name = "Open the roads to traffic",
            Bar = Measure("Drive", h => { h.To(Find(road, DockKind.Drive, 0)); h.Click(); }),
            KeysNow = Measure("Enter", h => h.Key()),
        });
        return jobs;
    }
}
