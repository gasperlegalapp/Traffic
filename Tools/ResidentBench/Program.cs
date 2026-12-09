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
        string[] ground = { "", "#8fbf6c", "#a9acae", "#a9acae" }, walls = { "", "#d98a6a", "#6f97d6", "#d9b84a" };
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
            foreach (Paving strip in door.Strips) svg.Append("<polyline points='" + points(strip.Line) + "' fill='none' stroke='" + (door.ByAlley ? "#bdb9a8" : "#cfcdc4") + "' stroke-width='" + n(2 * strip.Half * scale) + "' stroke-linejoin='round'/>");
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
            if (door.Bays) svg.Append("<polyline points='" + points(door.Berths[0].In) + "' fill='none' stroke='#1d4f9a' stroke-width='1' stroke-dasharray='2 3'/>");
            if (door.Garage) continue;
            foreach (Berth berth in door.Berths)
            {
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

    public static void Main(string[] args)
    {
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
