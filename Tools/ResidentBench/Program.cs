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
    private static void Picture(string file, int blocks)
    {
        EditableMap map;
        double a, b;
        World world = Town(blocks, out map, out a, out b);
        world.Doors = Driveways.Find(world);
        double half = blocks * 4 * Sq + 70, scale = 4;
        var svg = new System.Text.StringBuilder();
        Func<double, string> n = v => v.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
        Func<double, double, string> at = (x, y) => n((x + half) * scale) + "," + n((half - y) * scale);
        svg.Append("<svg xmlns='http://www.w3.org/2000/svg' width='" + n(half * 2 * scale) + "' height='" + n(half * 2 * scale) + "' style='background:#7fa35a'>");
        foreach (Lane lane in world.Lanes)
        {
            var line = new System.Text.StringBuilder();
            for (double s = 0; s <= lane.Length; s += Math.Min(2, Math.Max(lane.Length, 0.1))) { PathPose p = lane.Path.At(s); line.Append(at(p.X, p.Y) + " "); }
            PathPose end = lane.Path.At(lane.Length);
            line.Append(at(end.X, end.Y));
            svg.Append("<polyline points='" + line + "' fill='none' stroke='#3d4046' stroke-width='" + n(3.66 * scale) + "'/>");
        }
        string[] ground = { "", "#8fbf6c", "#a9acae", "#a9acae" }, walls = { "", "#d98a6a", "#6f97d6", "#d9b84a" };
        foreach (Lot lot in world.Lots)
        {
            double bh = lot.Size * Sq / 2 * EditableMap.LotFill[(int)lot.Kind, lot.Size];
            Vec low, high;
            lot.Ground(out low, out high);
            svg.Append("<rect x='" + n((low.X + 0.9 + half) * scale) + "' y='" + n((half - high.Y + 0.9) * scale) + "' width='" + n((high.X - low.X - 1.8) * scale) + "' height='" + n((high.Y - low.Y - 1.8) * scale) + "' fill='" + ground[(int)lot.Kind] + "'/>");
            svg.Append("<rect x='" + n((lot.Middle.X - bh + half) * scale) + "' y='" + n((half - lot.Middle.Y - bh) * scale) + "' width='" + n(2 * bh * scale) + "' height='" + n(2 * bh * scale) + "' fill='" + walls[(int)lot.Kind] + "'/>");
        }
        foreach (Vec[] line in Yards.Stripes(world)) svg.Append("<line x1='" + n((line[0].X + half) * scale) + "' y1='" + n((half - line[0].Y) * scale) + "' x2='" + n((line[1].X + half) * scale) + "' y2='" + n((half - line[1].Y) * scale) + "' stroke='#f4f1e6' stroke-width='" + n(0.2 * scale) + "'/>");
        int with = 0, places = 0, byAlley = 0, garages = 0;
        foreach (Alley alley in world.Alleys)
        {
            var line = new System.Text.StringBuilder();
            foreach (Vec v in alley.Line) line.Append(at(v.X, v.Y) + " ");
            svg.Append("<polyline points='" + line + "' fill='none' stroke='#8d8f8a' stroke-width='" + n(3.0 * scale) + "' stroke-linejoin='round' stroke-linecap='round'/>");
        }
        foreach (Door door in world.Doors)
        {
            if (door.Drive == null) continue;
            with++;
            if (door.ByAlley) byAlley++;
            if (door.Garage) garages++;
            var line = new System.Text.StringBuilder();
            for (int i = 0; i < door.Drive.Length; i++) if (door.DriveAt[i] >= door.PavedFrom) line.Append(at(door.Drive[i].X, door.Drive[i].Y) + " ");
            svg.Append("<polyline points='" + line + "' fill='none' stroke='" + (door.ByAlley ? "#bdb9a8" : "#cfcdc4") + "' stroke-width='" + n(2.7 * scale) + "' stroke-linejoin='round'/>");
            if (door.Leave != null)
            {
                // The way out, as a thin line: backing on to the alley, then forwards to the road.
                var thin = new System.Text.StringBuilder();
                foreach (Vec v in door.Leave) thin.Append(at(v.X, v.Y) + " ");
                svg.Append("<polyline points='" + thin + "' fill='none' stroke='#e0483f' stroke-width='1' stroke-dasharray='4 3'/>");
            }
        }
        foreach (Door door in world.Doors)
        {
            if (door.Drive == null) continue;
            if (door.Garage) continue;
            foreach (double along in door.Spots)
            {
                places++;
                PathPose p = Driveways.PoseOn(door, along);
                svg.Append("<rect x='" + n(-2.25 * scale) + "' y='" + n(-0.95 * scale) + "' width='" + n(4.5 * scale) + "' height='" + n(1.9 * scale) + "' rx='2' fill='#2c5fa8' transform='translate(" + at(p.X, p.Y) + ") rotate(" + n(-p.H * 180 / Math.PI) + ")'/>");
            }
            Vec c = door.Drive[0];
            svg.Append("<circle cx='" + n((c.X + half) * scale) + "' cy='" + n((half - c.Y) * scale) + "' r='3' fill='#e0483f'/>");
        }
        foreach (Vec[] run in Yards.Hedges(world)) svg.Append("<line x1='" + n((run[0].X + half) * scale) + "' y1='" + n((half - run[0].Y) * scale) + "' x2='" + n((run[1].X + half) * scale) + "' y2='" + n((half - run[1].Y) * scale) + "' stroke='#2f6a2c' stroke-width='" + n(0.8 * scale) + "'/>");
        svg.Append("</svg>");
        System.IO.File.WriteAllText(file, "<html><body style='margin:0'>" + svg + "<p style='font:14px sans-serif'>" + world.Doors.Count + " of " + world.Lots.Count + " lots have a door; " + with + " have a way in (" + byAlley + " of them by alley, " + garages + " with nowhere to stand), with " + places + " places to park. Red dots: where a car leaves the road. Dark grey: alleys. Broken red: the way out of an alley.</p></body></html>");
        Console.WriteLine(world.Doors.Count + " of " + world.Lots.Count + " lots have a door; " + with + " have a way in (" + byAlley + " by alley, " + garages + " with nowhere to stand), with " + places + " places to park.");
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
