using System;
using System.Diagnostics;
using System.Linq;
using Traffic.Sim;

/// <summary>
/// What cars that live somewhere cost: towns of growing size, each with homes, works and shops,
/// settled and run for ten minutes of the game's time. It prints the time to build the roads, to
/// find every lot its door, to work out the ways there, and the time each step of the simulation
/// takes with the residents coming and going, against the same town with everybody at home.
/// Run it with: dotnet run -c Release --project Tools/ResidentBench
/// </summary>
public static class Program
{
    private const double Sq = EditableMap.ZoneSquare;

    private static World Town(int blocks, out EditableMap map, out double buildMs, out double lotsMs)
    {
        map = new EditableMap();
        RoadType street = RoadType.ById("s2"), avenue = RoadType.ById("a4");
        int half = blocks * 4;
        for (int k = -half; k <= half; k += 8)
        {
            // Every third road is an avenue, with lights where two cross: a town of nothing but stop signs chokes.
            RoadType kind = (k + half) / 8 % 3 == 1 ? avenue : street;
            Must(map.TryAdd(new Vec(-half * Sq - 60, k * Sq), new Vec(half * Sq + 60, k * Sq), kind, true));
            Must(map.TryAdd(new Vec(k * Sq, -half * Sq - 60), new Vec(k * Sq, half * Sq + 60), kind, true));
        }
        int third = Math.Max(2 * half / 3, 1);
        map.SetZone(-half + 1, -half + 1, -half + third, half - 1, ZoneKind.Residential);
        map.SetZone(-half + third + 1, -half + 1, half - third - 1, half - 1, ZoneKind.Industrial);
        map.SetZone(half - third, -half + 1, half - 1, half - 1, ZoneKind.Commercial);
        Stopwatch watch = Stopwatch.StartNew();
        World world = map.ToWorld();
        buildMs = watch.Elapsed.TotalMilliseconds;
        watch.Restart();
        world.Lots = map.Lots(world.ZonedSquares);
        lotsMs = watch.Elapsed.TotalMilliseconds;
        return world;
    }

    private static void Must(string refused)
    {
        if (refused != null) throw new InvalidOperationException(refused);
    }

    private static double Run(Simulation sim, int steps, out double meanCars, out int mostCars, out double worstMs)
    {
        double sum = 0, worst = 0;
        int most = 0;
        Stopwatch all = Stopwatch.StartNew();
        for (int i = 0; i < steps; i++)
        {
            long began = Stopwatch.GetTimestamp();
            sim.Step();
            double took = (Stopwatch.GetTimestamp() - began) * 1000.0 / Stopwatch.Frequency;
            if (took > 20 && Environment.GetEnvironmentVariable("BENCH_SLOW") != null) Console.WriteLine("   slow step " + i + ": " + took.ToString("0.0") + " ms, " + sim.Cars.Count + " cars, gen0 " + GC.CollectionCount(0) + " gen2 " + GC.CollectionCount(2) + " tables " + sim.Routes.LaneTables);
            worst = Math.Max(worst, took);
            sum += sim.Cars.Count;
            most = Math.Max(most, sim.Cars.Count);
        }
        meanCars = sum / steps;
        mostCars = most;
        worstMs = worst;
        return all.Elapsed.TotalMilliseconds / steps;
    }

    /// <summary>
    /// A picture of a small town's lots, to check the driveways by eye: roads, each lot and the
    /// square its building stands on, each driveway, and a car in every parking place.
    /// </summary>
    /// <summary>A plan of a world's roads, lots, buildings, driveways, parking places, car parks and hedges, with what was found said in words.</summary>
    private static string Draw(World world, double scale, out string said)
    {
        double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
        foreach (Lane lane in world.Lanes)
        {
            for (double s = 0; s <= lane.Length; s += 5)
            {
                PathPose p = lane.Path.At(s);
                x0 = Math.Min(x0, p.X); y0 = Math.Min(y0, p.Y); x1 = Math.Max(x1, p.X); y1 = Math.Max(y1, p.Y);
            }
        }
        x0 -= 12; y0 -= 12; x1 += 12; y1 += 12;
        var svg = new System.Text.StringBuilder();
        Func<double, string> n = v => v.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
        Func<double, double, string> at = (x, y) => n((x - x0) * scale) + "," + n((y1 - y) * scale);
        Func<Vec[], string> points = line =>
        {
            var text = new System.Text.StringBuilder();
            foreach (Vec v in line) text.Append(at(v.X, v.Y) + " ");
            return text.ToString();
        };
        svg.Append("<svg xmlns='http://www.w3.org/2000/svg' width='" + n((x1 - x0) * scale) + "' height='" + n((y1 - y0) * scale) + "' style='background:#7fa35a'>");
        foreach (Lane lane in world.Lanes)
        {
            var line = new System.Text.StringBuilder();
            for (double s = 0; s <= lane.Length; s += Math.Min(2, Math.Max(lane.Length, 0.1))) { PathPose p = lane.Path.At(s); line.Append(at(p.X, p.Y) + " "); }
            PathPose end = lane.Path.At(lane.Length);
            line.Append(at(end.X, end.Y));
            svg.Append("<polyline points='" + line + "' fill='none' stroke='#3d4046' stroke-width='" + n(3.66 * scale) + "'/>");
        }
        string[] ground = { "", "#8fbf6c", "#a9acae", "#8a857c" }, walls = { "", "#d98a6a", "#6f97d6", "#b99a3f" };
        Func<double, double, double, double, string, string> box = (bx0, by0, bx1, by1, fill) => "<rect x='" + n((bx0 - x0) * scale) + "' y='" + n((y1 - by1) * scale) + "' width='" + n((bx1 - bx0) * scale) + "' height='" + n((by1 - by0) * scale) + "' fill='" + fill + "'/>";
        foreach (Lot lot in world.Lots)
        {
            Vec low, high;
            lot.Ground(out low, out high);
            svg.Append(box(low.X + 0.9, low.Y + 0.9, high.X - 0.9, high.Y - 0.9, ground[(int)lot.Kind]));
        }
        foreach (Vec[] line in Yards.Stripes(world)) svg.Append("<polyline points='" + points(line) + "' fill='none' stroke='#f4f1e6' stroke-width='" + n(0.2 * scale) + "'/>");
        foreach (Alley alley in world.Alleys) svg.Append("<polyline points='" + points(alley.Line) + "' fill='none' stroke='#8d8f8a' stroke-width='" + n(3.0 * scale) + "' stroke-linejoin='round' stroke-linecap='round'/>");
        int with = 0, places = 0, byAlley = 0, garages = 0, carParks = 0, inWalls = 0, onRoad = 0;
        foreach (Door door in world.Doors)
        {
            // A home's places are laid for as many cars as it will ever keep; only those it has yet are paved and used.
            bool home = door.Kind == ZoneKind.Residential && !door.ByAlley && !door.Bays && !door.SharedDrive;
            int paved = home ? Driveways.Open(world.Lots[door.Lot], door) : door.Strips.Count;
            for (int k = 0; k < door.Strips.Count && k < paved; k++) svg.Append("<polyline points='" + points(door.Strips[k].Line) + "' fill='none' stroke='" + (door.ByAlley ? "#bdb9a8" : "#cfcdc4") + "' stroke-width='" + n(2 * door.Strips[k].Half * scale) + "' stroke-linejoin='round'/>");
        }
        // What stands about the works: stacks as black rings, tanks as pale discs, containers as colored bars, the rest as small marks.
        foreach (Yards.WorksThing t in Yards.Works(world))
        {
            string c = at(t.At.X, t.At.Y), cx = c.Split(',')[0], cy = c.Split(',')[1];
            if (t.Kind == Yards.WorksKind.Stack) svg.Append("<circle cx='" + cx + "' cy='" + cy + "' r='" + n(0.9 * scale) + "' fill='#7a4a3a' stroke='#1d1b1a' stroke-width='" + n(0.35 * scale) + "'/>");
            else if (t.Kind == Yards.WorksKind.Tank) svg.Append("<circle cx='" + cx + "' cy='" + cy + "' r='" + n(1.5 * scale) + "' fill='#c3c7ca' stroke='#70757a' stroke-width='1'/>");
            else if (t.Kind == Yards.WorksKind.Container) svg.Append("<rect x='" + n(-3.03 * scale) + "' y='" + n(-1.22 * scale) + "' width='" + n(6.06 * scale) + "' height='" + n(2.44 * scale) + "' fill='" + new[] { "#9c4a32", "#35618a", "#4c7a55", "#8a8f94", "#b07a2e" }[t.Seed % 5] + "' transform='translate(" + cx + " " + cy + ") rotate(" + n(-t.Heading * 180 / Math.PI) + ")'/>");
            else svg.Append("<circle cx='" + cx + "' cy='" + cy + "' r='" + n((t.Kind == Yards.WorksKind.Scrap ? 1.5 : 0.9) * scale) + "' fill='" + (t.Kind == Yards.WorksKind.Crates ? "#a98455" : t.Kind == Yards.WorksKind.Drums ? "#2f4a6b" : "#6b4630") + "'/>");
        }
        foreach (Lot lot in world.Lots)
        {
            double bx0, by0, bx1, by1;
            lot.Building(out bx0, out by0, out bx1, out by1);
            svg.Append(box(bx0, by0, bx1, by1, walls[(int)lot.Kind]));
            // The front of the building: a darker line along the side that faces its road.
            double ux = Math.Cos(lot.Facing), uy = Math.Sin(lot.Facing);
            double fx = ux > 0.5 ? bx1 : ux < -0.5 ? bx0 : double.NaN, fy = uy > 0.5 ? by1 : uy < -0.5 ? by0 : double.NaN;
            svg.Append("<line x1='" + n(((double.IsNaN(fx) ? bx0 : fx) - x0) * scale) + "' y1='" + n((y1 - (double.IsNaN(fy) ? by0 : fy)) * scale) + "' x2='" + n(((double.IsNaN(fx) ? bx1 : fx) - x0) * scale) + "' y2='" + n((y1 - (double.IsNaN(fy) ? by1 : fy)) * scale) + "' stroke='#00000055' stroke-width='" + n(0.5 * scale) + "'/>");
            // A building on a road is a fault: any lane's middle within its walls.
            foreach (Lane lane in world.Lanes)
            {
                if (lane.Peak < 0) continue;
                for (double s = 0; s <= lane.Length; s += 2)
                {
                    PathPose p = lane.Path.At(s);
                    if (p.X > bx0 - 1.8 && p.X < bx1 + 1.8 && p.Y > by0 - 1.8 && p.Y < by1 + 1.8) { onRoad++; s = lane.Length; }
                }
            }
        }
        foreach (Door door in world.Doors)
        {
            if (door.Berths == null) continue;
            with++;
            if (door.ByAlley) byAlley++;
            if (door.Garage) garages++;
            if (door.Bays) carParks++;
            if (door.Berths[0].Leave != null) svg.Append("<polyline points='" + points(door.Berths[0].Leave) + "' fill='none' stroke='#e0483f' stroke-width='1' stroke-dasharray='4 3'/>");
            // The ways across the road: in from the far lane to each place (green), and out forwards to it (orange).
            foreach (Berth across in door.Berths)
            {
                if (across.Cross != null) svg.Append("<polyline points='" + points(across.Cross) + "' fill='none' stroke='#18a058' stroke-width='0.9'/>");
                if (across.CrossOut != null) svg.Append("<polyline points='" + points(across.CrossOut) + "' fill='none' stroke='#e08a1e' stroke-width='0.9'/>");
            }
            if (door.Bays) svg.Append("<polyline points='" + points(door.Berths[0].In) + "' fill='none' stroke='#1d4f9a' stroke-width='1' stroke-dasharray='2 3'/>");
            if (door.Garage) continue;
            int open = Driveways.Open(world.Lots[door.Lot], door);
            for (int which = 0; which < open; which++)
            {
                Berth berth = door.Berths[which];
                places++;
                PathPose p = Driveways.PoseIn(berth, berth.Stop);
                svg.Append("<rect x='" + n(-2.25 * scale) + "' y='" + n(-0.95 * scale) + "' width='" + n(4.5 * scale) + "' height='" + n(1.9 * scale) + "' rx='2' fill='#2c5fa8' stroke='#dfe6f2' stroke-width='0.6' transform='translate(" + at(p.X, p.Y) + ") rotate(" + n(-p.H * 180 / Math.PI) + ")'/>");
                // A car standing in a building is a fault.
                foreach (Lot lot in world.Lots)
                {
                    double bx0, by0, bx1, by1;
                    lot.Building(out bx0, out by0, out bx1, out by1);
                    for (double d = -2.25; d <= 2.26; d += 1.125)
                    {
                        double qx = p.X + Math.Cos(p.H) * d, qy = p.Y + Math.Sin(p.H) * d;
                        if (qx > bx0 && qx < bx1 && qy > by0 && qy < by1) { inWalls++; d = 9; }
                    }
                }
            }
            Vec c = door.Berths[0].In[0];
            svg.Append("<circle cx='" + n((c.X - x0) * scale) + "' cy='" + n((y1 - c.Y) * scale) + "' r='2.5' fill='#e0483f'/>");
        }
        foreach (Vec[] run in Yards.Hedges(world)) svg.Append("<polyline points='" + points(run) + "' fill='none' stroke='#2f6a2c' stroke-width='" + n(0.8 * scale) + "'/>");
        svg.Append("</svg>");
        said = world.Lots.Count + " lots, " + world.Doors.Count + " with a door; " + with + " have places in sight (" + carParks + " a car park, " + byAlley + " by alley, " + garages + " out of sight), " + places + " places in all. Cars standing in a building: " + inWalls + ". Buildings on a road: " + onRoad + ".";
        return svg.ToString();
    }

    private static void Picture(string file, int blocks)
    {
        EditableMap map;
        double a, b;
        World world = Town(blocks, out map, out a, out b);
        world.Doors = Driveways.Find(world);
        string said;
        string svg = Draw(world, 4, out said);
        System.IO.File.WriteAllText(file, "<html><body style='margin:0'>" + svg + "<p style='font:14px sans-serif'>" + said + " Red dots: where a car leaves the road. Dark grey: alleys. Broken red: a way out forwards. Broken blue: the way in to a car park.</p></body></html>");
        Console.WriteLine(said);
    }

    private static Vec P(double i, double j)
    {
        return new Vec(i * Sq, j * Sq);
    }

    /// <summary>Roads laid on a map by name of kind, from square to square; a third pair makes it a curve through that point.</summary>
    private static void Road(EditableMap map, string kind, double i0, double j0, double i1, double j1, double? im = null, double? jm = null)
    {
        string refused = map.TryAdd(P(i0, j0), P(i1, j1), RoadType.ById(kind), true, im.HasValue ? P(im.Value, jm.Value) : (Vec?)null);
        if (refused != null) Console.WriteLine("   (a road was refused: " + refused + ")");
    }

    /// <summary>Towns of different shapes, as a player might draw them, each zoned all over in bands of homes, shops and works.</summary>
    private static System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, EditableMap>> Scenes()
    {
        var scenes = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, EditableMap>>();
        Action<string, EditableMap, int, int, int, int> add = (name, map, i0, j0, i1, j1) =>
        {
            // Homes in the west, shops in the middle, works in the east.
            int third = (i1 - i0 + 1) / 3;
            map.SetZone(i0, j0, i0 + third - 1, j1, ZoneKind.Residential);
            map.SetZone(i0 + third, j0, i1 - third, j1, ZoneKind.Commercial);
            map.SetZone(i1 - third + 1, j0, i1, j1, ZoneKind.Industrial);
            scenes.Add(new System.Collections.Generic.KeyValuePair<string, EditableMap>(name, map));
        };
        double k = Math.Sqrt(0.5);
        {
            // As in the player's picture: an avenue, a street below it, and a quarter turn joining them, with more streets round.
            var map = new EditableMap();
            Road(map, "a4", -16, 6, 18, 6);
            Road(map, "s2", -16, 0, 2, 0);
            Road(map, "s2", 2, 0, 8, 6, 2 + 6 * k, 6 - 6 * k);
            Road(map, "s2", -10, 0, -10, 6);
            Road(map, "s2", -10, 6, -10, 14);
            Road(map, "s2", 8, 6, 8, 14);
            Road(map, "s2", -16, 14, 18, 14);
            Road(map, "s2", -4, -8, -4, 0);
            Road(map, "s2", -16, -8, 10, -8);
            add("A street curving up to an avenue", map, -15, -12, 17, 18);
        }
        {
            // Streets on the slant across a grid.
            var map = new EditableMap();
            for (int n = -12; n <= 12; n += 8) { Road(map, "s2", -16, n, 16, n); Road(map, "s2", n, -16, n, 16); }
            Road(map, "s2", -12, -8, -8, -4);
            Road(map, "s2", 4, 8, 8, 12);
            Road(map, "s2", -4, 0, 0, -4);
            Road(map, "s2", 0, 4, 4, 0);
            add("Slanted streets across a grid", map, -15, -15, 15, 15);
        }
        {
            // Wide avenues: five lanes with a turning lane, and a median with left-turn lanes, crossing streets.
            var map = new EditableMap();
            Road(map, "a4t", -18, 0, 18, 0);
            Road(map, "a4b", 0, -14, 0, 14);
            foreach (int n in new[] { -10, 10 }) { Road(map, "s2", n, -14, n, 14); Road(map, "s2", -18, n, 18, n); }
            add("Wide avenues", map, -17, -13, 17, 13);
        }
        {
            // One-way streets, a pair each way.
            var map = new EditableMap();
            Road(map, "s1", -16, -4, 16, -4);
            Road(map, "s1", 16, 4, -16, 4);
            Road(map, "s1x2", -8, 12, -8, -12);
            Road(map, "s1x2", 8, -12, 8, 12);
            Road(map, "s2", -16, 12, 16, 12);
            Road(map, "s2", -16, -12, 16, -12);
            add("One-way streets", map, -15, -11, 15, 11);
        }
        {
            // A roundabout with four streets, and dead ends inside the edge of the map.
            var map = new EditableMap { Bound = 22 * Sq };
            Road(map, "s2", -22, 0, 22, 0);
            Road(map, "s2", 0, -22, 0, 22);
            string refused = map.TryAddRoundabout(P(0, 0), 2 * Sq, RoadType.ById("s1"), true);
            if (refused != null) Console.WriteLine("   (no roundabout: " + refused + ")");
            Road(map, "s2", -12, 0, -12, 10);
            Road(map, "s2", 12, 0, 12, -10);
            Road(map, "s2", 0, 12, 10, 12);
            Road(map, "s2", -12, 10, -4, 10);
            add("A roundabout, and streets that stop", map, -18, -14, 18, 16);
        }
        {
            // A winding road, and streets off it.
            var map = new EditableMap();
            Road(map, "s2", -18, 0, -6, 0, -12, 2.5);
            Road(map, "s2", -6, 0, 6, 0, 0, -2.5);
            Road(map, "s2", 6, 0, 18, 0, 12, 2.5);
            Road(map, "s2", -6, 0, -6, 12);
            Road(map, "s2", 6, 0, 6, -12);
            Road(map, "a4", -18, 12, 18, 12);
            Road(map, "a4", -18, -12, 18, -12);
            Road(map, "s2", 6, 0, 6, 12);
            Road(map, "s2", -6, 0, -6, -12);
            add("A winding street", map, -17, -16, 17, 16);
        }
        {
            // As in the player's picture: a street round a quarter turn, with shops inside the bend and works standing
            // back from it on the outside, two and three squares off the road.
            var map = new EditableMap();
            Road(map, "s2", -14, 0, 0, 0);
            Road(map, "s2", 0, 0, 6, 6, 6 * k, 6 - 6 * k);
            Road(map, "s2", 6, 6, 6, 16);
            map.SetZone(-6, 2, 3, 8, ZoneKind.Commercial);
            map.SetZone(-12, -4, -2, -2, ZoneKind.Residential);
            map.SetZone(7, -3, 11, 4, ZoneKind.Industrial);
            map.SetZone(2, -5, 6, -3, ZoneKind.Industrial);
            scenes.Add(new System.Collections.Generic.KeyValuePair<string, EditableMap>("Works standing back from a bend", map));
        }
        return scenes;
    }

    private static string Who(Simulation sim, Car c)
    {
        Lane lane = sim.World.Lanes[c.Lane];
        return c.Vehicle.Kind + (c.Resident >= 0 ? " (a resident, " + (sim.Time - c.Born).ToString("0.0") + " s on the road, door " + (c.Door >= 0 ? "ahead" : "none") + ")" : "") + " at " + c.V.ToString("0.0") + " m/s in a " + lane.Kind + " lane, " + c.S.ToString("0") + " of " + lane.Length.ToString("0") + " m" + (c.ChangingLanes ? ", changing lanes" : "");
    }

    /// <summary>Draw each scene, run its traffic for ten minutes, and say what went wrong, if anything did.</summary>
    private static void DrawScenes(string file)
    {
        var page = new System.Text.StringBuilder("<html><body style='margin:12px;font:14px sans-serif'>");
        string only = Environment.GetEnvironmentVariable("BENCH_SCENE");
        foreach (var scene in Scenes())
        {
            if (only != null && !scene.Key.Contains(only)) continue;
            string said, svg = "", ran;
            try
            {
                World world = scene.Value.ToWorld();
                world.Lots = scene.Value.Lots(world.ZonedSquares);
                world.Doors = Driveways.Find(world);
                svg = Draw(world, 3, out said);
                var sim = new Simulation(world, 11) { ArrivalsPerMinute = 4, MaxCars = 400, HomeStay = 150, AwayStay = 100, ArrivalBuses = 0.02, ArrivalCampers = 0.04 };
                sim.UseRoutes = true;
                sim.Settle();
                if (Environment.GetEnvironmentVariable("BENCH_CRASHES") != null)
                {
                    sim.OnAccident = hit => Console.WriteLine("   crash at " + hit.Time.ToString("0") + " s, " + hit.Kind + (hit.Major ? " (wreck)" : "") + ", closing " + hit.ClosingSpeed.ToString("0.0") + " m/s, at " + hit.X.ToString("0") + "," + hit.Y.ToString("0")
                        + ": " + Who(sim, hit.A) + " and " + Who(sim, hit.B));
                }
                double cars = 0;
                int steps = 30 * 600, most = 0, standing = 0;
                for (int i = 0; i < steps; i++)
                {
                    sim.Step();
                    cars += sim.Cars.Count;
                    most = Math.Max(most, sim.Cars.Count);
                    if (i % 30 == 0) standing += sim.Cars.Count(c => c.V < 0.3);
                }
                ran = sim.Residents.Count + " residents made " + sim.ResidentTrips + " drives (" + (sim.ResidentSeconds / Math.Max(sim.ResidentIdeal, 1)).ToString("0.00") + " times the time on empty roads), " + sim.ResidentsLost + " lost; "
                    + (cars / steps).ToString("0") + " vehicles on the road on average (most " + most + "), " + (standing * 30.0 / Math.Max(cars, 1)).ToString("0.00") + " of them standing; crashes " + sim.Crashes + "; times a car eased through another to get out of a locked intersection " + sim.Squeezes + ".";
            }
            catch (Exception e)
            {
                said = "FAILED: " + e.Message;
                ran = e.StackTrace.Split('\n')[0];
            }
            Console.WriteLine(scene.Key + ": " + said + " " + ran);
            page.Append("<h3>" + scene.Key + "</h3><p>" + said + "<br>" + ran + "</p>" + svg);
        }
        page.Append("</body></html>");
        System.IO.File.WriteAllText(file, page.ToString());
    }

    public static void Main(string[] args)
    {
        if (args.Length >= 2 && args[0] == "scenes")
        {
            DrawScenes(args[1]);
            return;
        }
        if (args.Length >= 2 && args[0] == "picture")
        {
            Picture(args[1], args.Length > 2 ? int.Parse(args[2]) : 3);
            return;
        }
        // Once through first, so that the timings are of code already compiled.
        {
            EditableMap warm;
            double a, b;
            var first = new Simulation(Town(2, out warm, out a, out b), 1) { ArrivalsPerMinute = 0, HomeStay = 30, AwayStay = 30 };
            first.Settle();
            for (int i = 0; i < 3000; i++) first.Step();
        }
        Console.WriteLine("blocks | streets | lanes | lots | homes' cars | build ms | lots ms | settle ms | on the road, mean (most) | ms a step (worst) | same, all at home | ways worked out | ms each | MB kept | drives done | lost | x empty-road time | crashes");
        foreach (int blocks in args.Length > 0 ? args.Select(int.Parse).ToArray() : new[] { 3, 6, 9, 12 })
        {
            EditableMap map;
            double buildMs, lotsMs;
            World world = Town(blocks, out map, out buildMs, out lotsMs);
            var sim = new Simulation(world, 7) { ArrivalsPerMinute = 0, MaxCars = 100000, HomeStay = 420, AwayStay = 300 };
            Stopwatch watch = Stopwatch.StartNew();
            sim.Settle();
            double settleMs = watch.Elapsed.TotalMilliseconds;
            double meanCars, worst;
            int most;
            double perStep = Run(sim, 30 * 600, out meanCars, out most, out worst);

            var idle = new Simulation(world, 7) { ArrivalsPerMinute = 0, HomeStay = 1e9, AwayStay = 1e9 };
            idle.Settle();
            foreach (Resident r in idle.Residents) r.Until = 1e12;
            double idleCars, idleWorst;
            int idleMost;
            double idleStep = Run(idle, 30 * 60, out idleCars, out idleMost, out idleWorst);

            double megabytes = sim.Routes.LaneTables * (double)world.Lanes.Count * 8 / (1024 * 1024);
            Console.WriteLine(string.Join(" | ", blocks + "x" + blocks, map.Segments.Count, world.Lanes.Count, world.Lots.Count, sim.Residents.Count,
                buildMs.ToString("0"), lotsMs.ToString("0"), settleMs.ToString("0.0"), meanCars.ToString("0") + " (" + most + ")",
                perStep.ToString("0.000") + " (" + worst.ToString("0.0") + ")", idleStep.ToString("0.0000"),
                sim.Routes.LaneTables, (sim.Routes.LaneTableSeconds * 1000 / Math.Max(sim.Routes.LaneTables, 1)).ToString("0.00"), megabytes.ToString("0.0"),
                sim.ResidentTrips, sim.ResidentsLost, (sim.ResidentSeconds / Math.Max(sim.ResidentIdeal, 1)).ToString("0.00"), sim.Crashes));
        }
    }
}
