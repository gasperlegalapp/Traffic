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

    public static void Main(string[] args)
    {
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
