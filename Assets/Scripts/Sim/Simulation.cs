using System;
using System.Collections.Generic;

namespace Traffic.Sim
{
    public enum CarState
    {
        Cruise,
        Follow,
        Brake,
        Stopping,
        Wait,
        Yield,
        LettingIn,
        Merge,
        LaneChange,
        Startled,
        Crash,
        /// <summary>Braking hard because someone is breaking the rules in front of them.</summary>
        Scared,
        /// <summary>Hanging back from a car that is all over the road.</summary>
        Wary,
        /// <summary>Not looking at the road.</summary>
        Distracted,
        /// <summary>Slowing down to look at a crash.</summary>
        Gawking,
    }

    /// <summary>The thing that is currently limiting a car's acceleration.</summary>
    public enum Binding
    {
        Free,
        Leader,
        Line,
        Yield,
        Coop,
        End,
        Startle,
        Scare,
        Hazard,
    }

    public enum YellowChoice
    {
        Undecided,
        Go,
        Stop,
    }

    /// <summary>What a driver has decided about the intersection it is approaching.</summary>
    public sealed class JunctionMemo
    {
        public YellowChoice Yellow;
        public bool RedRoll;
        /// <summary>Decided to run the red light.</summary>
        public bool Run;
        /// <summary>All-way stop: when the car came to rest at the line (negative if it has not), and whether it has been let go.</summary>
        public double Arrival = -1;
        public bool Released;
        /// <summary>Stopped at a red light and is now turning right through it.</summary>
        public bool RightOnRed;
        public int Order = -1;
    }

    public enum CrashKind
    {
        RearEnd,
        Sideswipe,
        Broadside,
        HeadOn,
    }

    /// <summary>A record of one collision.</summary>
    public sealed class Accident
    {
        public double Time;
        public CrashKind Kind;
        /// <summary>A hard hit that wrecks the vehicles, as opposed to a fender bender they drive away from.</summary>
        public bool Major;
        /// <summary>How fast the two were closing, meters per second.</summary>
        public double ClosingSpeed;
        public double X, Y;
        public Car A, B;
    }

    public sealed class Car
    {
        public int Id;
        /// <summary>Paint color as 0xRRGGBB.</summary>
        public int Color;
        public VehicleSpec Vehicle = VehicleSpec.Of(VehicleKind.Car);
        public double Len = 4.5;
        public double Wid = 1.9;
        public DriverParams Drv;

        public int Lane;
        /// <summary>Distance of the car's center along its lane.</summary>
        public double S;
        public double V;
        public double A;
        public int PrevLane = -1;
        public Turn Turn;

        /// <summary>Sideways offset from the lane center during a lane change (positive is right).</summary>
        public double Lat;
        public double LcFrom;
        public double LcT = 1;
        public double LcDur = 1;
        /// <summary>Lane the car is still partly in, and its position there relative to S.</summary>
        public int GhostLane = -1;
        /// <summary>Coming out of a driveway across the road, a car can be partly in two lanes it is crossing at once: the second of them, and how far along it the car is, less S.</summary>
        public int Ghost2Lane = -1;
        public double Ghost2Off;
        /// <summary>The lane a car changing lanes is moving out of, until it is right out of it (its ghost there goes halfway over).</summary>
        public int LcOut = -1;
        public double GhostOff;
        public double LcCooldownUntil;
        public double NextLcCheck;
        /// <summary>When this driver came up behind someone slower than they want to go, in the same lane; negative when nobody is in the way.</summary>
        public double HeldUpSince = -1;
        /// <summary>Side the driver needs to move to (-1 left, 1 right), and how badly (0 to 1).</summary>
        public int WantSide;
        public double Urgency;

        public JunctionMemo Junc = new JunctionMemo();
        public double StartleAt;
        public double StartleUntil;
        /// <summary>Frightened by a rule-breaker: braking to a stop until this time.</summary>
        public double ScareUntil;
        public double NextScare;

        /// <summary>Name shown over a special driver's car; null for ordinary drivers.</summary>
        public string Special;
        /// <summary>The car's paint flashes.</summary>
        public bool Flash;
        /// <summary>Sideways drift of a driver who cannot hold the lane (positive is right).</summary>
        public double Wobble;
        public double WobblePhase;
        /// <summary>Looking away from the road until this time.</summary>
        public double LapseUntil;
        public double NextLapse;
        public double LeadV;
        public double NextBump;
        /// <summary>Seconds spent stopped inside an intersection.</summary>
        public double BoxWait;
        /// <summary>Boxed in for so long, by a ring of cars each in the next one's way, that it is easing through the one in front of it: see Simulation.Squeezes.</summary>
        public bool Squeezing;
        /// <summary>Has driven off the edge of the map.</summary>
        public bool Gone;
        public bool Crashed;
        public double CrashedAt;
        /// <summary>Wrecked and waiting to be towed, as opposed to stopped after a fender bender.</summary>
        public bool CrashMajor;
        /// <summary>When the wreck is towed away, or the driver gets going again after a fender bender.</summary>
        public double CrashClearAt;
        /// <summary>Just pulled away from a fender bender: cannot crash again for a moment.</summary>
        public double CrashImmuneUntil;
        /// <summary>The car it last hit. The two cannot crash into each other again until they have come apart.</summary>
        public int CrashPartner = -1;
        /// <summary>The car ahead is a wreck: get round it.</summary>
        public bool BlockedAhead;

        /// <summary>World pose, refreshed every step.</summary>
        public double X, Y, H;
        /// <summary>Height above the ground: more than 0 on a bridge.</summary>
        public double Height;
        /// <summary>The node at the edge of the map this driver is heading for, or -1 to wander, turning at random.</summary>
        public int Dest = -1;
        /// <summary>When the journey began, and how long it would take on empty roads.</summary>
        public double Born, Ideal;
        /// <summary>The count point this car was last counted at, and when: see Simulation.Counted.</summary>
        public int CountedAt = -1;
        public double CountedWhen;
        /// <summary>
        /// For a car that lives somewhere (see Residents): which resident's it is, the door it is
        /// heading for (both -1 for any other car), and whether it has that door ahead of it on
        /// the road it is on, which it has to before it can turn in there.
        /// </summary>
        public int Resident = -1, Door = -1;
        public bool DoorAhead;
        /// <summary>
        /// Coming to its door from over the road: the place there that is being kept for it (-2 until it is near enough to
        /// be given one, -1 for none), how long it has stood in the road waiting for a gap to turn across, and whether it
        /// has given that up and is going round to come at the door from its own side.
        /// </summary>
        public int Berth = -2;
        public double AcrossWait;
        public bool NoAcross;
        /// <summary>
        /// Coming out of a driveway across the road. As far as the traffic goes it is standing in the lane it is coming
        /// into, where the drivers behind can see it and stop for it; where it really is, is so far along this line
        /// (backing along it toward its start, or driving forwards to its end).
        /// </summary>
        public Vec[] CrossLine;
        public double[] CrossLineAt;
        public double CrossAlong, CrossSpeed;
        /// <summary>The door it is coming out of across the road (-1 if it is not).</summary>
        public int CrossFrom = -1;
        /// <summary>
        /// Waiting in the lane down the middle of the road to turn across to its door. It is still counted along the lane
        /// it pulled out of, a lane's width to its left, but it is not in that lane's traffic: it pulled over from MidFrom
        /// along the lane over MidSlide meters, and stops at MidTo to wait for its gap.
        /// </summary>
        public bool Mid;
        /// <summary>In the middle of the road the other way about: come out of a driveway on the far side, and standing there until the lane beside it is clear to go on into.</summary>
        public bool MidOut;
        /// <summary>Coming back out of the middle of the road into its lane: it is in the lane's traffic again, and still in the way of anybody else in the middle until it is most of the way over.</summary>
        public bool MidGoing;
        /// <summary>Letting somebody in from the middle of the road: no further than this along this lane, until then.</summary>
        public int LetInLane = -1;
        public double LetInAt, LetInUntil;
        public double MidFrom, MidSlide, MidTo;
        /// <summary>How far to one side of its lane it was when it began to pull over (still finishing a move into that lane).</summary>
        public double MidLat;
        /// <summary>The left-turn lane that the middle of the road becomes ahead of it (-1 if none), and where along its own lane that starts: once it is that far it is in that lane's way, and its traffic sees it there.</summary>
        public int MidBay = -1;
        public double MidBayAt;
        /// <summary>
        /// Where it waits is in the left-turn lane of the traffic coming the other way (-1 if not), so far along that lane:
        /// that lane's traffic sees a car standing there (MidBlock stands in for it, since this one faces the other way).
        /// </summary>
        public int MidOpp = -1;
        public double MidOppS;
        public Car MidBlock;
        /// <summary>Standing on a lot with nobody in it (one of Simulation.OffRoad): no brake lights, and no lights after dark.</summary>
        public bool Parked;
        /// <summary>Dropping back to get in behind someone in the lane this driver needs: no faster than this, until then (Simulation.DropBack).</summary>
        public double TuckV, TuckUntil;
        /// <summary>The lane it is holding in for a gap into the lane it needs (see Simulation.LaneHoldPatience), and how long it has stood there.</summary>
        public int HoldLane = -1;
        public double HoldFor;
        /// <summary>When this driver may next sound the horn, and when the tires may next be heard: neither goes on and on.</summary>
        public double NextHorn, NextChirp;
        /// <summary>Position on the lane centerline (ignores the sideways offset).</summary>
        public double Cx, Cy;
        /// <summary>
        /// For a vehicle pulling a trailer: where the tractor is and which way it faces, and
        /// the same for the trailer. (X, Y and H are then the line from its tail to its nose,
        /// which is what the rest of the simulation goes by.)
        /// </summary>
        public double CabX, CabY, CabH, TowX, TowY, TowH;
        /// <summary>
        /// A school bus that has stopped to take children on, its red lights flashing: traffic
        /// behind it, and on most roads traffic coming the other way, has to stop until it moves off.
        /// </summary>
        public bool Loading;
        /// <summary>For a school bus: when it will move off; the lane it has looked at for a stop; and how far along that lane the stop is, or -1.</summary>
        public double LoadUntil, BusStop = -1;
        public int BusLane = -1;

        // Readouts for the overlay and inspector.
        public CarState State;
        public int Blinker;
        /// <summary>
        /// Whether this driver uses turn signals at all. About one in eight careful drivers
        /// does not, and nearly half of the pushiest. It goes by the car's number, not by a
        /// throw of the dice, so that it changes nothing else about the traffic.
        /// </summary>
        public bool Signals => unchecked((uint)Id * 2654435761u >> 12) % 1000 >= 120 + 300 * Drv.Aggression;
        public double V0;
        public int LeaderId = -1;
        public double Gap = double.PositiveInfinity;
        public double StopDist = double.PositiveInfinity;
        public Binding StopKind;

        public double ANext;
        public double ALead;
        public readonly float[] ObsGap = new float[Simulation.ObsN];
        public readonly float[] ObsV = new float[Simulation.ObsN];

        // Recent history for graphs, 10 samples per second, as a ring.
        public readonly float[] HistV = new float[Simulation.HistN];
        public readonly float[] HistGap = new float[Simulation.HistN];
        public readonly float[] HistA = new float[Simulation.HistN];
        public int HistCount;
        public int HistIndex;

        public bool ChangingLanes => LcT < LcDur;
    }

    public struct RoutePoint
    {
        public Lane Lane;
        public double S;
    }

    /// <summary>The kinds of thing that happen in the traffic and might be heard.</summary>
    public enum NoiseKind
    {
        /// <summary>A driver who has just been cut off sounds the horn, briefly.</summary>
        Horn,
        /// <summary>A driver stuck behind somebody slow leans on it.</summary>
        HornLong,
        /// <summary>Tires, under hard braking at speed.</summary>
        Chirp,
        /// <summary>A school bus pulling up at a stop.</summary>
        BusStop,
    }

    /// <summary>Something that happened in the traffic and might be heard, and where.</summary>
    public struct Noise
    {
        public NoiseKind Kind;
        public double X, Y;
    }

    public sealed partial class Simulation
    {
        /// <summary>
        /// When true, the things that might be heard are listed in Noises as they happen, for
        /// whoever makes the sounds to play and clear. Off unless asked for. Listing them throws
        /// no dice and changes nothing in the traffic, so a run is the same with it on or off.
        /// </summary>
        public bool Noisy;
        public readonly List<Noise> Noises = new List<Noise>();

        private void Heard(NoiseKind kind, double x, double y)
        {
            if (Noises.Count < 64) Noises.Add(new Noise { Kind = kind, X = x, Y = y });
        }

        /// <summary>Length of one simulation step in seconds. The sim always advances in these steps.</summary>
        public const double Dt = 1.0 / 30;
        public const int ObsN = 64;
        public const int HistN = 300;
        /// <summary>Ticks between history samples (10 per second).</summary>
        private const int HistEvery = 3;
        private const double Lookahead = 150;
        private static readonly double[] CurveLook = { 0, 8, 16, 28, 42, 60 };
        /// <summary>Distance over which a driver who must change lanes gets steadily more insistent.</summary>
        private const double MandatoryDist = 150;
        /// <summary>
        /// A driver on the way to a door who is in the wrong lane for the turn, with nothing their own lane allows
        /// that leads there (straight on is off the map, say), stops this far short of the solid line and waits for
        /// a gap into the lane they need, for up to this many seconds. Residents used to give the turn up and drive
        /// off the map: at a jammed avenue, where the left-turn lane was full or they came up on it too fast, one
        /// drive in six ended that way.
        /// </summary>
        private const double LaneHoldShort = 7, LaneHoldPatience = 60;
        /// <summary>A car counts as inside an intersection once its nose is this far past the stop line. Overshooting by less does not.</summary>
        private const double Committed = 0.5;


        public readonly World World;
        public readonly List<Lane> Lanes;
        /// <summary>One controller per intersection, in the same order as World.Nodes.</summary>
        public readonly List<Junction> Junctions = new List<Junction>();
        public List<Car> Cars = new List<Car>();
        public double Time;
        public int Tick;
        public Rng Rng;
        public int Crashes;
        /// <summary>With crashes off: times a car ran into the back of another and was simply held behind it.</summary>
        public int Bumps;
        /// <summary>
        /// How many times a car has eased through another to get out of an intersection that had locked: four, say,
        /// each standing in the next one's way, none able to move. Nobody backs up in this game, so after
        /// SqueezeAfter seconds of that the one that has waited longest goes through the car in front of it at
        /// walking pace, which is not a crash. It should be rare: see JunctionStop.
        /// </summary>
        public int Squeezes;
        /// <summary>How long a car stands boxed in before it eases through, seconds.</summary>
        public const double SqueezeAfter = 40;
        /// <summary>When false, cars that touch are not wrecked: a car is held behind the one it hit, and cars that cross paths pass through each other.</summary>
        public bool CrashesEnabled = true;
        /// <summary>Vehicles that have driven off the edge of the map.</summary>
        public int Left;
        /// <summary>New vehicles per minute on each city-street lane that enters the map; faster roads get proportionally more.</summary>
        public double ArrivalsPerMinute = 6;
        /// <summary>The kind of driver that arrives, how much they vary, and the share of trucks and motorcycles.</summary>
        public DriverParams ArrivalDriver;
        public double ArrivalVariation = 0.3;
        public double ArrivalTrucks = 0.12;
        public double ArrivalMotorcycles = 0.06;
        /// <summary>
        /// Of the trucks that arrive, the share that are big ones: half of those box trucks and
        /// half semis. None unless asked for, so that traffic without them is as it was.
        /// </summary>
        public double BigTrucks;
        /// <summary>The share of arriving vehicles that are school buses. None unless asked for.</summary>
        public double ArrivalBuses;
        /// <summary>How likely a school bus is to have a stop on a street it turns on to, when the street is fit for one.</summary>
        public double BusStopChance = 0.7;
        /// <summary>How far short of a stopped school bus traffic has to stop: Ohio says at least ten feet.</summary>
        public const double BusClearance = 3.05;
        /// <summary>The share of arriving drivers who are left-lane campers (see SpecialDriver.Camper). None unless asked for.</summary>
        public double ArrivalCampers;
        /// <summary>No new arrivals while this many vehicles are on the map.</summary>
        public int MaxCars = 320;
        /// <summary>
        /// When true, vehicles that arrive are going somewhere: each picks a way off the map
        /// that it can reach and takes the quickest route. When false they turn at random.
        /// </summary>
        public bool UseRoutes;
        /// <summary>
        /// When true, a driver who needs the next lane for a turn and finds somebody in the way
        /// there slows a little to come in behind them. Off unless asked for (Settle asks), so
        /// that traffic in the older tests is as it was.
        /// </summary>
        public bool DropBack;
        /// <summary>The journeys traffic wants to make. Empty means every arrival may head for any other way off the map.</summary>
        public List<Trip> Demand = new List<Trip>();
        /// <summary>Journeys finished at the place they were heading for, and vehicles that left somewhere else.</summary>
        public int Arrived, Strays;
        /// <summary>For finished journeys: the seconds they took in all, and the seconds they would have taken on empty roads.</summary>
        public double TripSeconds, TripIdeal;
        private Routes routes;
        /// <summary>How to get to each way off the map.</summary>
        public Routes Routes => routes ?? (routes = new Routes(World));
        /// <summary>Allow turning right at a red light after stopping.</summary>
        public bool RightOnRed = true;
        /// <summary>
        /// Slower traffic keeps right (Ohio Revised Code 4511.25(B)): a driver who is holding up
        /// someone faster moves over to the right when there is room, and nobody sits in a left
        /// lane without a reason: passing, or a turn that lane is for. Left-lane campers ignore it.
        /// </summary>
        public bool KeepRight = true;
        /// <summary>Cars that have made it through an intersection.</summary>
        public int Passes;
        /// <summary>Clear crashes after a while: wrecks are towed away and fender benders drive off.</summary>
        public bool AutoClear = true;
        /// <summary>Closing speed, in meters per second, above which a collision wrecks the vehicles (about 11 mph).</summary>
        public double MajorCrashSpeed = 5;
        /// <summary>Seconds before a wreck is towed away, and before the drivers in a fender bender move on. Each varies a little.</summary>
        public double TowAfter = 50;
        public double FenderBenderDelay = 14;
        public readonly List<Accident> Accidents = new List<Accident>();
        public Action<Accident> OnAccident;
        private readonly List<Car> wrecks = new List<Car>();
        /// <summary>The cars in the lane down the middle of a road, waiting to turn across to their doors.</summary>
        private readonly List<Car> midCars = new List<Car>();
        private readonly List<Car> loadingBuses = new List<Car>();

        private int nextId = 1;
        private readonly List<Entry>[] laneCars;
        private readonly List<ActiveCar> active = new List<ActiveCar>();
        private readonly double[] minRad;
        private Car foundLeader;
        private readonly double[] nextArrival;
        private bool scareSeen;

        private struct Entry
        {
            public Car Car;
            public double S;
            public bool Ghost;
        }

        private struct ActiveCar
        {
            public Car Car;
            public Lane Conn;
            public double U;
        }

        private sealed class Neighbor
        {
            public Car Car;
            /// <summary>Bumper-to-bumper gap.</summary>
            public double Gap;
        }

        private struct Target
        {
            public Lane Lane;
            public double S;
            public double D;
        }

        public Simulation(World world, uint seed = 1)
        {
            World = world;
            Lanes = world.Lanes;
            Rng = new Rng(seed);
            laneCars = new List<Entry>[Lanes.Count];
            minRad = new double[Lanes.Count];
            nextArrival = new double[Lanes.Count];
            for (int i = 0; i < Lanes.Count; i++)
            {
                laneCars[i] = new List<Entry>();
                // A path through a junction is a smooth curve, sampled as it was drawn: its tightest turn is measured from
                // point to point. (A road's line is measured over a few meters, for the reason given in LanePath.)
                minRad[i] = Lanes[i].Kind == LaneKind.Connector ? Lanes[i].Path.TightestTurn() : Lanes[i].Path.MinRadius();
            }
            foreach (Node node in world.Nodes)
            {
                var junction = new Junction(node, Lanes);
                // Start the lights out of step with each other.
                if (junction.PhaseCount > 0) junction.PhaseT = node.Id * 3 % 11;
                Junctions.Add(junction);
            }
            SetUpCounts();
        }

        // ---------------------------------------------------------------- cars

        /// <summary>Place a car. A null turn picks one at random.</summary>
        public Car AddCar(int lane, double s, double v = 0, DriverParams drv = null, Turn? turn = null, VehicleKind kind = VehicleKind.Car, int number = -1)
        {
            // A resident's car keeps the number it was given, each time it comes out: it is then the same car to look at.
            int id = number >= 0 ? number : nextId++;
            VehicleSpec spec = VehicleSpec.Of(kind);
            var car = new Car
            {
                Id = id,
                Vehicle = spec,
                Len = spec.Len,
                Wid = spec.Wid,
                Color = spec.Colors[id % spec.Colors.Length],
                Drv = (drv ?? DriverParams.Normal).Clone(),
                Lane = lane,
                S = s,
                V = v,
            };
            car.Turn = turn ?? PickTurn(car, Lanes[lane]);
            car.NextLcCheck = Time + Rng.Next() * 0.4;
            for (int i = 0; i < ObsN; i++) car.ObsGap[i] = 1e6f;
            Cars.Add(car);
            UpdatePose(car);
            return car;
        }

        /// <summary>Drop a car onto a free stretch of road. Returns null when the track is full.</summary>
        public Car Spawn(DriverParams baseDriver = null, double variation = 0, VehicleKind kind = VehicleKind.Car)
        {
            if (baseDriver == null) baseDriver = DriverParams.Normal;
            var roads = Lanes.FindAll(l => l.Kind == LaneKind.Road && l.Length > 50);
            if (roads.Count == 0) return null;
            for (int attempt = 0; attempt < 60; attempt++)
            {
                Lane lane = Rng.Pick(roads);
                double s = Rng.Range(15, lane.Length - 30);
                double length = VehicleSpec.Of(kind).Len;
                bool free = true;
                foreach (var c in Cars)
                {
                    double room = 11.5 + (c.Len + length) / 2;
                    if (c.Lane == lane.Id && Math.Abs(c.S - s) < room) free = false;
                    if (c.GhostLane == lane.Id && Math.Abs(c.S + c.GhostOff - s) < room) free = false;
                }
                if (!free) continue;
                return AddCar(lane.Id, s, 6, Vary(baseDriver, variation), null, kind);
            }
            return null;
        }

        /// <summary>A copy of a driver with each main dial nudged at random.</summary>
        private DriverParams Vary(DriverParams baseDriver, double variation)
        {
            DriverParams drv = baseDriver.Clone();
            if (variation <= 0) return drv;
            for (int k = 0; k < DriverParams.Count; k++)
            {
                double lo = DriverParams.Ranges[k, 0];
                double hi = DriverParams.Ranges[k, 1];
                drv.Set(k, Geo.Clamp(drv.Get(k) + (Rng.Next() - 0.5) * variation * (hi - lo), lo, hi));
            }
            return drv;
        }

        /// <summary>
        /// Bring new vehicles in on the roads that enter from the edge of the map. Each lane has
        /// its own clock: arrivals come at random, and the rate itself rises and falls over a
        /// minute or so, so traffic comes in waves.
        /// </summary>
        private void Arrivals()
        {
            if (World.Entries.Count == 0 || ArrivalsPerMinute <= 0) return;
            foreach (Approach entry in World.Entries)
            {
                foreach (int id in entry.Outbound)
                {
                    if (Time < nextArrival[id]) continue;
                    Lane lane = Lanes[id];
                    VehicleKind kind = VehicleKind.Car;
                    double pick = Rng.Next();
                    if (pick < ArrivalTrucks)
                    {
                        // The same throw of the dice says which kind of truck: the low end of the trucks' share is the big ones.
                        double within = pick / ArrivalTrucks;
                        kind = within >= BigTrucks ? VehicleKind.Truck : within < BigTrucks / 2 ? VehicleKind.Semi : VehicleKind.BoxTruck;
                    }
                    else if (pick < ArrivalTrucks + ArrivalMotorcycles) kind = VehicleKind.Motorcycle;
                    else if (pick < ArrivalTrucks + ArrivalMotorcycles + ArrivalBuses) kind = VehicleKind.SchoolBus;
                    double length = VehicleSpec.Of(kind).Len;
                    // Wait for the mouth of the lane to clear.
                    Car ahead = null;
                    foreach (Car c in Cars) if (c.Lane == id && (ahead == null || c.S < ahead.S)) ahead = c;
                    // A vehicle still halfway out of this lane is in the way too.
                    bool leaving = false;
                    foreach (Car c in Cars) if (c.GhostLane == id && c.S + c.GhostOff - c.Len / 2 < length + 8) leaving = true;
                    // Where the road comes in and bends or meets a junction within a few meters, the mouth is more than
                    // this lane: whoever has only just left it is in the way too. (A truck was once set down on the
                    // back of the one before it, time after time, on a road that came in 10 m from a bend.)
                    double clear = double.MaxValue;
                    Car beyond = null;
                    if (ahead == null && lane.Connectors != null && lane.Length < length + 8)
                    {
                        foreach (Car c in Cars)
                        {
                            Lane at = Lanes[c.Lane];
                            double gap;
                            if (at.Kind == LaneKind.Connector && at.From == id) gap = lane.Length + c.S - c.Len / 2;
                            else if (at.Kind == LaneKind.Road && c.PrevLane >= 0 && Lanes[c.PrevLane].Kind == LaneKind.Connector && Lanes[c.PrevLane].From == id) gap = lane.Length + Lanes[c.PrevLane].Length + c.S - c.Len / 2;
                            else continue;
                            if (gap >= clear) continue;
                            clear = gap;
                            beyond = c;
                        }
                    }
                    if (leaving || Cars.Count >= MaxCars || (ahead != null && ahead.S - ahead.Len / 2 < length + 8) || clear < length + 8)
                    {
                        nextArrival[id] = Time + 0.5;
                        continue;
                    }
                    double speed = EntrySpeed(lane, length);
                    if (ahead != null || beyond != null)
                    {
                        // Come in no faster than can be stopped, gently, in the room there is.
                        double room = (ahead != null ? ahead.S - ahead.Len / 2 : clear) - length - 1;
                        speed = Math.Min(speed, (ahead ?? beyond).V * 0.8 + Math.Sqrt(2 * 1.5 * Math.Max(room - 6, 0)));
                    }
                    // Where is this one going? With nowhere it can get to, it does not set out.
                    int dest = -1;
                    if (UseRoutes)
                    {
                        dest = PickDestination(entry.Node, id);
                        if (dest < 0)
                        {
                            nextArrival[id] = Time + 2;
                            continue;
                        }
                    }
                    Car arrival = AddCar(id, length / 2 + 0.5, speed, Vary(ArrivalDriver ?? DriverParams.Normal, ArrivalVariation), null, kind);
                    if (dest >= 0) SetDestination(arrival, dest);
                    // Now and then, one of those drivers. (No dice are thrown unless some were asked for, so traffic without them is as it was.)
                    if (ArrivalCampers > 0 && kind == VehicleKind.Car && Rng.Next() < ArrivalCampers) MakeSpecial(arrival, SpecialDriver.Camper);

                    // Faster roads carry more traffic per lane.
                    double perSecond = ArrivalsPerMinute / 60 * (lane.SpeedLimit / NetworkBuilder.CitySpeed);
                    perSecond *= 1 + 0.6 * Math.Sin(Time / 19 + id * 1.3);
                    perSecond = Math.Min(perSecond, 0.5); // about as much as one lane can carry
                    double wait = -Math.Log(1 - Rng.Next()) / Math.Max(perSecond, 1e-3);
                    nextArrival[id] = Time + Geo.Clamp(wait, 1.2, 120);
                }
            }
        }

        /// <summary>The braking, m/s², a vehicle brought in at the edge of the map can stop with at a light that is not green: a little under what any driver will brake with for a yellow.</summary>
        private const double EntryBraking = 1.7;

        /// <summary>The speed a vehicle of a given length is brought in with at the edge of the map.</summary>
        private double EntrySpeed(Lane lane, double length)
        {
            double speed = lane.SpeedLimit * 0.9;
            // On a road that reaches a junction almost at once, come in slowly enough to stop for it.
            if (lane.Length < 45) speed = Math.Min(speed, Math.Sqrt(2 * 2.0 * Math.Max(lane.Length - length - 3, 1)));
            // And where there is a light a little way in that is yellow or red already, slowly enough to stop for that
            // without braking hard. A vehicle that had really driven up to the light would have seen it turn and slowed.
            // One that appears 46 m from the line at 36 mph, part of the way through the yellow, can only judge that it
            // is too close to stop, and went through two seconds and more into the red (some thirty an hour at one such
            // crossing), into the traffic setting off across it.
            if (lane.Connectors != null)
            {
                Junction jn = Junctions[lane.Node];
                bool light = jn.Mode == JunctionMode.Signal || jn.Mode == JunctionMode.ProtectedLeft;
                if (light && jn.State(lane.Arm, Turn.Straight) != SignalLight.Green)
                    speed = Math.Min(speed, Math.Sqrt(2 * EntryBraking * Math.Max(lane.Length - length - 0.5, 1)));
            }
            return speed;
        }

        /// <summary>Drop one special driver onto the road. Returns null when the track is full.</summary>
        public Car SpawnSpecial(SpecialDriver kind, VehicleKind vehicle = VehicleKind.Car)
        {
            Car car = Spawn(kind.Make(), 0, vehicle);
            if (car == null) return null;
            MakeSpecial(car, kind);
            return car;
        }

        /// <summary>Put one of the special drivers behind the wheel of a car that is already on the road.</summary>
        public void MakeSpecial(Car car, SpecialDriver kind)
        {
            car.Drv = kind.Make();
            car.Special = kind.Name;
            car.Color = kind.Color;
            car.Flash = kind.Flash;
        }

        /// <summary>What this driver can do in this vehicle.</summary>
        private static Derived DeriveFor(Car car)
        {
            Derived d = DriverModel.Derive(car.Drv);
            VehicleSpec v = car.Vehicle;
            d.A *= v.Accel;
            d.B *= v.Brake;
            d.ALat *= v.Corner;
            d.LcTime *= v.LaneChange;
            return d;
        }

        /// <summary>Pushy enough to force a way through once committed to breaking a rule.</summary>
        private static bool IsBully(Car car)
        {
            return car.Drv.Aggression > 0.7;
        }

        public void RemoveCar(int id)
        {
            Cars.RemoveAll(c => c.Id == id);
        }

        public void Clear()
        {
            Cars.Clear();
        }

        public void ClearCrashes()
        {
            Cars.RemoveAll(c => c.Crashed);
        }

        public Car CarById(int id)
        {
            foreach (var c in Cars) if (c.Id == id) return c;
            return null;
        }

        /// <summary>Change how one intersection is controlled.</summary>
        /// <summary>
        /// Run an intersection by signs: one kind of sign on its side street and none on the
        /// through street, or, with Sign.None, no signs anywhere.
        /// </summary>
        public void SetSigns(int node, Sign sign)
        {
            Junction junction = Junctions[node];
            if (junction.IsSideStreet(sign) || !World.Nodes[node].Controlled) return;
            junction.SignSideStreet(sign, Time);
            foreach (var c in Cars)
            {
                Lane lane = Lanes[c.Lane];
                if (lane.Node == node || lane.ApproachNode == node) c.Junc = new JunctionMemo();
            }
        }

        /// <summary>
        /// Put the traffic light at an intersection out, or mend it. While it is out, drivers
        /// treat the intersection as stop signs all round (Ohio Revised Code 4511.132).
        /// </summary>
        public void FailSignal(int node, bool failed)
        {
            Junction junction = Junctions[node];
            if (junction.Failed == failed) return;
            if (failed) junction.Fail(Time);
            else junction.Mend(Time);
            if (junction.Failed != failed) return;
            foreach (var c in Cars)
            {
                Lane lane = Lanes[c.Lane];
                if (lane.Node == node || lane.ApproachNode == node) c.Junc = new JunctionMemo();
            }
        }

        public void SetMode(int node, JunctionMode mode)
        {
            Junction junction = Junctions[node];
            if ((junction.Mode == mode && !junction.Failed) || !World.Nodes[node].Controlled) return;
            junction.SetMode(mode, Time);
            foreach (var c in Cars)
            {
                Lane lane = Lanes[c.Lane];
                if (lane.Node == node || lane.ApproachNode == node) c.Junc = new JunctionMemo();
            }
        }

        /// <summary>Change every real intersection at once.</summary>
        public void SetAllModes(JunctionMode mode)
        {
            foreach (Node node in World.Nodes) SetMode(node.Id, mode);
        }

        private static readonly double[] TurnWeights = { 0.22, 0.5, 0.22, 0.06 };

        /// <summary>Choose the turn a car will make at the intersection its lane leads to.</summary>
        /// <summary>Choose where a vehicle setting out from a lane at the edge of the map is going. -1 if it can get nowhere.</summary>
        private int PickDestination(int fromNode, int laneId)
        {
            var options = new List<Trip>();
            if (Demand.Count > 0)
            {
                foreach (Trip trip in Demand) if (trip.From == fromNode) options.Add(trip);
            }
            else
            {
                foreach (int exit in Routes.Exits) if (exit != fromNode) options.Add(new Trip { From = fromNode, To = exit, Weight = 1 });
            }
            double total = 0;
            for (int i = options.Count - 1; i >= 0; i--)
            {
                if (double.IsInfinity(Routes.CostTo(options[i].To)[laneId]) || options[i].Weight <= 0) options.RemoveAt(i);
                else total += options[i].Weight;
            }
            if (options.Count == 0) return -1;
            double r = Rng.Next() * total;
            foreach (Trip trip in options)
            {
                r -= trip.Weight;
                if (r < 0) return trip.To;
            }
            return options[options.Count - 1].To;
        }

        /// <summary>Send a vehicle to a way off the map by the quickest route from where it is.</summary>
        public void SetDestination(Car car, int exitNode)
        {
            car.Dest = exitNode;
            car.Born = Time;
            car.Ideal = Routes.CostTo(exitNode)[car.Lane];
            car.Turn = PickTurn(car, Lanes[car.Lane]);
        }

        private Turn PickTurn(Car car, Lane lane)
        {
            bool[] offered = lane.ApproachTurns;
            if (offered == null) return Turn.Straight;
            // A driver who is going somewhere takes the turn that gets there soonest.
            Turn toward;
            if (car.Dest >= 0 && Routes.TurnToward(car.Dest, lane, car.Vehicle.CanUTurn, out toward)) return toward;
            if (car.Door >= 0)
            {
                // With no room left to move over (it has just pulled out close to the junction), the best of what its own lane allows.
                bool tight = car.Lane == lane.Id && lane.Connectors != null && lane.Length - car.S - NetworkBuilder.SolidLine < 40;
                if (tight && TurnToDoor(car, lane, out toward, true)) return toward;
                if (TurnToDoor(car, lane, out toward)) return toward;
            }
            double total = 0;
            // A truck cannot get round a U-turn.
            bool noUTurn = !car.Vehicle.CanUTurn;
            for (int t = 0; t < Lane.Turns; t++) if (offered[t] && !(noUTurn && t == (int)Turn.UTurn)) total += TurnWeights[t];
            double r = Rng.Next() * total;
            Turn last = Turn.Straight;
            for (int t = 0; t < Lane.Turns; t++)
            {
                if (!offered[t] || (noUTurn && t == (int)Turn.UTurn)) continue;
                last = (Turn)t;
                r -= TurnWeights[t];
                if (r < 0) break;
            }
            return last;
        }

        // ---------------------------------------------------------------- step

        public void Step()
        {
            foreach (Junction junction in Junctions) junction.Update(Dt, Time);
            Arrivals();
            Commute();
            BuildLists();
            foreach (var car in Cars) if (!car.Crashed) Perceive(car);
            LaneChanges();
            Integrate();
            DetectCrashes();
            Tick++;
            Time = Tick * Dt;
            if (Tallies.Count > 0) SettleCounts();
            if (TrackHeat && Tick % HeatEvery == 0) FeelHeat();
        }

        /// <summary>Whether to keep the record the traffic map is drawn from (Heat). Off, nothing is kept and nothing is spent on it.</summary>
        public bool TrackHeat;
        /// <summary>How held up traffic has been lately along every lane: null until TrackHeat has been on for a step.</summary>
        public Heat Heat;
        /// <summary>The record is brought up to date every so many steps (half a second).</summary>
        private const int HeatEvery = 15;

        private void FeelHeat()
        {
            if (Heat == null) Heat = new Heat(World);
            foreach (Car car in Cars)
            {
                // Not somebody waiting in the middle of the road to turn, or crossing it: they are out of the traffic.
                if (car.Gone || car.Mid || car.CrossLine != null) continue;
                // How fast it is going against how fast its driver means to here, which already allows for bends, turns and doors.
                double means = Math.Max(car.V0, 2.5);
                Heat.Mark(car.Lane, car.S, car.V * HeatEvery * Dt, car.Loading ? 1 : car.V / means, car.Crashed);
            }
            Heat.Settle(HeatEvery * Dt);
        }

        private void BuildLists()
        {
            foreach (var list in laneCars) list.Clear();
            midCars.Clear();
            foreach (var car in Cars)
            {
                // (A car in the lane down the middle of the road is out of its lane's traffic, but for the place it is still leaving.)
                if (car.Mid && car.Crashed && car.Lat > -2.4)
                {
                    // Hit while it was still pulling over: it is in its lane's way where it stands.
                    midCars.Add(car);
                    laneCars[car.Lane].Add(new Entry { Car = car, S = car.S });
                }
                else if (car.Mid)
                {
                    midCars.Add(car);
                    if (car.MidOpp >= 0) laneCars[car.MidOpp].Add(new Entry { Car = car.MidBlock, S = car.MidOppS });
                }
                else
                {
                    laneCars[car.Lane].Add(new Entry { Car = car, S = car.S });
                    if (car.MidGoing) midCars.Add(car);
                }
                if (car.GhostLane >= 0)
                {
                    double gs = car.S + car.GhostOff;
                    if (gs > 0 && gs < Lanes[car.GhostLane].Length) laneCars[car.GhostLane].Add(new Entry { Car = car, S = gs, Ghost = true });
                }
                if (car.Ghost2Lane >= 0)
                {
                    double gs = car.S + car.Ghost2Off;
                    if (gs > 0 && gs < Lanes[car.Ghost2Lane].Length) laneCars[car.Ghost2Lane].Add(new Entry { Car = car, S = gs, Ghost = true });
                }
            }
            foreach (var list in laneCars)
            {
                list.Sort((p, q) => p.S != q.S ? p.S.CompareTo(q.S) : p.Car.Id.CompareTo(q.Car.Id));
            }
            active.Clear();
            wrecks.Clear();
            loadingBuses.Clear();
            foreach (var car in Cars) if (car.Loading && !car.Crashed) loadingBuses.Add(car);
            foreach (var car in Cars) if (car.Crashed) wrecks.Add(car);
            foreach (var car in Cars)
            {
                Lane conn;
                double u;
                if (JunctionCoord(car, out conn, out u) && (u + car.Len / 2 > Committed || car.Junc.Released))
                {
                    active.Add(new ActiveCar { Car = car, Conn = conn, U = u });
                }
            }
        }

        /// <summary>
        /// Put a car into its lane's list for the rest of this step: one that has just come back into the lane's
        /// traffic from the middle of the road, after the lists were made. (Without it a driver changing lanes later
        /// in the same step took the lane for empty, and the two came into it from either side at once.)
        /// </summary>
        private void SeenInLane(Car car)
        {
            var list = laneCars[car.Lane];
            int at = 0;
            while (at < list.Count && (list[at].S < car.S || (list[at].S == car.S && list[at].Car.Id < car.Id))) at++;
            list.Insert(at, new Entry { Car = car, S = car.S });
        }

        private void UpdatePose(Car car)
        {
            PathPose p = Lanes[car.Lane].Path.At(car.S);
            car.Height = Lanes[car.Lane].HeightAt(car.S);
            car.Cx = p.X;
            car.Cy = p.Y;
            double side = car.Lat + car.Wobble;
            if (car.Len > 6)
            {
                // A long vehicle lies along the line from its tail to its nose, so that its ends do not swing into
                // the next lane as they would if it were set down on its middle. With both ends on the path its
                // middle cuts the inside of a turn by all the difference, most of a meter for a bus on a left turn,
                // and on a left turn the inside is where the traffic coming the other way stands waiting to turn.
                // So on a left turn it swings wide, as its driver would: the whole of it is moved part of the way
                // back out (SwingWide), its ends that far outside the path and its middle that much less inside.
                // Not on a right turn: there the inside is the curb, and the outside is the lane coming the other
                // way on the street it is turning into. (How far the path lies from the line between the ends is
                // measured at the vehicle's middle, which finds the outside of the turn and how tight it is at once.)
                double half = car.Len / 2;
                PathPose nose = AlongRoute(car, half);
                PathPose tail = AlongRoute(car, -half);
                double h = Math.Atan2(nose.Y - tail.Y, nose.X - tail.X);
                double wideX = p.X - (nose.X + tail.X) / 2, wideY = p.Y - (nose.Y + tail.Y) / 2;
                Outward(h, ref wideX, ref wideY);
                if (car.Vehicle.Trailer <= 0) HoldIn(car, p, h, ref wideX, ref wideY);
                if (car.Vehicle.Trailer > 0)
                {
                    // With a trailer, the place where the two are joined is on the path as well: the tractor lies
                    // from there to the nose and the trailer from the tail to there. It is the trailer that cuts
                    // in, so both are moved out by that share of what the trailer's middle is inside: the tractor swings
                    // wide and takes the trailer with it.
                    double reach = half - (car.Len - car.Vehicle.Trailer);
                    PathPose hitch = AlongRoute(car, reach);
                    PathPose mid = AlongRoute(car, (reach - half) / 2);
                    car.TowH = Math.Atan2(hitch.Y - tail.Y, hitch.X - tail.X);
                    wideX = mid.X - (hitch.X + tail.X) / 2;
                    wideY = mid.Y - (hitch.Y + tail.Y) / 2;
                    Outward(car.TowH, ref wideX, ref wideY);
                    HoldIn(car, p, h, ref wideX, ref wideY);
                    car.CabH = Math.Atan2(nose.Y - hitch.Y, nose.X - hitch.X);
                    car.CabX = (nose.X + hitch.X) / 2 + wideX + Math.Sin(car.CabH) * side;
                    car.CabY = (nose.Y + hitch.Y) / 2 + wideY - Math.Cos(car.CabH) * side;
                    car.TowX = (hitch.X + tail.X) / 2 + wideX + Math.Sin(car.TowH) * side;
                    car.TowY = (hitch.Y + tail.Y) / 2 + wideY - Math.Cos(car.TowH) * side;
                }
                car.X = (nose.X + tail.X) / 2 + wideX + Math.Sin(h) * side;
                car.Y = (nose.Y + tail.Y) / 2 + wideY - Math.Cos(h) * side;
                car.H = h;
                return;
            }
            if (car.Wid > WideFrom)
            {
                // A delivery truck is short enough to be set down on its middle, heading as its path does there. But
                // round a tight turn to the right that puts its corners out past its line by half a meter, the front
                // one over toward the middle of the street it is turning into, and it has less room in its lane than a
                // car to begin with: one finishing a right turn passed the trailer of a semi setting out the other way
                // with half a meter between them. So on a turn to the right it lies along the line from its tail to its
                // nose, as a long vehicle does: its ends on its path and its middle toward the curb, where nobody is.
                // A turn to the left, and a straight road, are as they were.
                Lane lane = Lanes[car.Lane];
                double half = car.Len / 2;
                if (minRad[car.Lane] < BendsBelow || car.S < half || car.S > lane.Length - half)
                {
                    PathPose nose = AlongRoute(car, half);
                    PathPose tail = AlongRoute(car, -half);
                    double h = Math.Atan2(nose.Y - tail.Y, nose.X - tail.X);
                    double mx = (nose.X + tail.X) / 2, my = (nose.Y + tail.Y) / 2;
                    if (Math.Cos(h) * (p.Y - my) - Math.Sin(h) * (p.X - mx) > TurnsRight)
                    {
                        car.X = mx + Math.Sin(h) * side;
                        car.Y = my - Math.Cos(h) * side;
                        car.H = h;
                        return;
                    }
                }
            }
            car.X = p.X + Math.Sin(p.H) * side;
            car.Y = p.Y - Math.Cos(p.H) * side;
            car.H = p.H;
        }

        /// <summary>A lane whose tightest turn is wider than this is as good as straight, for where to set a vehicle down.</summary>
        private const double BendsBelow = 300;
        /// <summary>How far a path has to lie to the left of the line between a vehicle's ends to count as turning right.</summary>
        private const double TurnsRight = 0.002;

        /// <summary>
        /// How much of the way back out to its path a long vehicle is moved in a turn to the left.
        /// At a half its ends would be as far outside the path as its middle is inside; but two
        /// long vehicles turning left from opposite sides lean toward each other by as much as
        /// each swings, and at a half a semi and a bus passed with 0.2 m between them. At 0.4
        /// that was 0.3 m, and nothing standing in an intersection was passed within 0.8 m.
        /// </summary>
        private const double SwingWide = 0.4;

        /// <summary>
        /// How far to move a long vehicle out from the line between its ends: given the whole
        /// way from that line to its path, the share of it that it swings wide by, where the
        /// path lies to its right (a turn to the left), and nothing where it lies to its left.
        /// </summary>
        private static void Outward(double heading, ref double x, ref double y)
        {
            bool toRight = Math.Cos(heading) * y - Math.Sin(heading) * x < 0;
            double share = toRight ? SwingWide : 0;
            x *= share;
            y *= share;
        }

        /// <summary>A way through a junction that passes close beside another without crossing it, so that nobody on either waits for the other.</summary>
        private struct Beside
        {
            public int Lane;
            /// <summary>How far apart the two lines are where they are nearest.</summary>
            public double Dist;
        }

        private readonly Dictionary<int, List<Beside>> besides = new Dictionary<int, List<Beside>>();

        /// <summary>Two ways through a junction whose lines pass this close and never cross are beside each other.</summary>
        private const double BesideWithin = 4.5;
        /// <summary>What a long vehicle swinging wide leaves between itself and whoever is coming by on the outside of its turn.</summary>
        private const double SwingClear = 0.8;

        /// <summary>
        /// The ways through a junction that pass close beside this one and never cross it:
        /// two left turns facing each other across a small intersection, above all, whose
        /// lines pass 3.3 m apart where two avenues of one lane each way cross. Worked out
        /// the first time a long vehicle turns on this one, and kept.
        /// </summary>
        private List<Beside> BesideWays(Lane conn)
        {
            List<Beside> list;
            if (besides.TryGetValue(conn.Id, out list)) return list;
            list = new List<Beside>();
            besides[conn.Id] = list;
            const double step = 0.25;
            int n = (int)(conn.Length / step) + 1;
            var mine = new PathPose[n + 1];
            double loX = double.MaxValue, loY = double.MaxValue, hiX = double.MinValue, hiY = double.MinValue;
            for (int i = 0; i <= n; i++)
            {
                mine[i] = conn.Path.At(Math.Min(conn.Length, i * step));
                loX = Math.Min(loX, mine[i].X); hiX = Math.Max(hiX, mine[i].X);
                loY = Math.Min(loY, mine[i].Y); hiY = Math.Max(hiY, mine[i].Y);
            }
            foreach (Lane other in Lanes)
            {
                if (other.Kind != LaneKind.Connector || other.Node != conn.Node || other.Id == conn.Id) continue;
                if (other.From == conn.From || other.Next == conn.Next || conn.ConflictWith(other.Id) != null) continue;
                double best = double.MaxValue;
                for (double t = 0; t <= other.Length; t += step)
                {
                    PathPose q = other.Path.At(t);
                    if (q.X < loX - BesideWithin || q.X > hiX + BesideWithin || q.Y < loY - BesideWithin || q.Y > hiY + BesideWithin) continue;
                    for (int i = 0; i <= n; i++)
                    {
                        double d = (q.X - mine[i].X) * (q.X - mine[i].X) + (q.Y - mine[i].Y) * (q.Y - mine[i].Y);
                        if (d < best) best = d;
                    }
                }
                if (best < BesideWithin * BesideWithin) list.Add(new Beside { Lane = other.Id, Dist = Math.Sqrt(best) });
            }
            return list;
        }

        /// <summary>
        /// A long vehicle does not swing wide into somebody coming by on the outside of its
        /// turn. Two left turns facing each other across a small intersection do not cross, so
        /// neither waits for the other, and each one's outside is the other's: two buses that
        /// both swung wide there passed with a third of a meter between them, where they had
        /// had two thirds. So what it is moved out by is held to what leaves room (SwingClear)
        /// for whoever is on a way that passes close beside its own, on its right; two long
        /// vehicles share that room. It is held in by degrees as the other comes near, not at
        /// a stroke, and let out again as it goes.
        /// </summary>
        private void HoldIn(Car car, PathPose at, double heading, ref double x, ref double y)
        {
            double wide = Math.Sqrt(x * x + y * y);
            if (wide < 0.03) return;
            Lane lane = Lanes[car.Lane];
            Lane conn = lane.Kind == LaneKind.Connector ? lane
                : car.PrevLane >= 0 && Lanes[car.PrevLane].Kind == LaneKind.Connector && car.S < car.Len ? Lanes[car.PrevLane] : null;
            if (conn == null) return;
            List<Beside> ways = BesideWays(conn);
            if (ways.Count == 0) return;
            double room = wide;
            foreach (Beside way in ways)
            {
                Lane other = Lanes[way.Lane];
                for (int part = 0; part < 3; part++)
                {
                    // Whoever is on that way, about to set out on it, or only just off the end of it.
                    int id = part == 0 ? other.Id : part == 1 ? other.From : other.Next;
                    if (id < 0) continue;
                    foreach (Entry e in laneCars[id])
                    {
                        Car c = e.Car;
                        if (e.Ghost || c == car || c.Lane != id || c.Crashed) continue;
                        if (part == 1 && (c.S + c.Len / 2 < Lanes[id].Length - 3 || Lanes[id].ConnectorFor(c.Turn) != other.Id)) continue;
                        if (part == 2 && (c.PrevLane != other.Id || c.S > c.Len)) continue;
                        double dx = c.X - at.X, dy = c.Y - at.Y;
                        // On the outside of the turn, which is this vehicle's right.
                        if (Math.Cos(heading) * dy - Math.Sin(heading) * dx > 0) continue;
                        // A long vehicle on a left turn of its own swings wide too, and the two share the room. Anything
                        // shorter is set down on its middle, and round a turn its corners stand out past its line.
                        bool turnsLeft = other.Turn == Turn.Left || other.Turn == Turn.UTurn;
                        double free = way.Dist - SwingClear - car.Wid / 2 - c.Wid / 2;
                        if (c.Len > 6) free /= turnsLeft ? 2 : 1;
                        else if (other.Turn != Turn.Straight) free -= c.Len * c.Len / (8 * Math.Max(minRad[other.Id], 4));
                        double far = Math.Sqrt(dx * dx + dy * dy) - 6 - (car.Len + c.Len) / 2;
                        room = Math.Min(room, Math.Max(0, free) + Math.Max(0, far) * 0.05);
                    }
                }
            }
            if (room >= wide) return;
            x *= room / wide;
            y *= room / wide;
        }

        /// <summary>The place on a car's way a given distance ahead of its middle, or behind it (as far back as the lane it has just left).</summary>
        private PathPose AlongRoute(Car car, double offset)
        {
            Lane lane = Lanes[car.Lane];
            if (offset >= 0)
            {
                RoutePoint ahead;
                return Ahead(car, offset, out ahead) ? ahead.Lane.Path.At(ahead.S) : lane.Path.At(car.S + offset);
            }
            if (car.S + offset >= 0 || car.PrevLane < 0) return lane.Path.At(car.S + offset);
            return Lanes[car.PrevLane].Path.At(Lanes[car.PrevLane].Length + car.S + offset);
        }

        // ---------------------------------------------------------------- routes

        /// <summary>The path through the intersection this car will take from an inbound lane.</summary>
        private Lane PlannedConn(Car car, Lane lane)
        {
            return Lanes[lane.ConnectorFor(car.Turn)];
        }

        private int RouteNext(Car car, Lane lane)
        {
            if (lane.Kind == LaneKind.Connector) return lane.Next;
            if (lane.Connectors == null) return -1;
            if (lane.Id == car.Lane) return PlannedConn(car, lane).Id;
            // Further ahead than the junction the car has made its mind up about: known all the same where the lane has only
            // one way on (a bend, or one lane carried on as a road of its own). Without this a driver could not see past
            // the second of two joins a few meters apart, and ran into the back of whatever was waiting there.
            int only = -1, ways = 0;
            foreach (int c in lane.Connectors)
            {
                if (c < 0) continue;
                only = c;
                ways++;
            }
            return ways == 1 ? only : -1;
        }

        /// <summary>The lane and position a given distance ahead of the car along its route. False if the route ends first.</summary>
        public bool Ahead(Car car, double dist, out RoutePoint point)
        {
            Lane lane = Lanes[car.Lane];
            double s = car.S + dist;
            while (s > lane.Length)
            {
                int next = RouteNext(car, lane);
                if (next < 0)
                {
                    point = default(RoutePoint);
                    return false;
                }
                s -= lane.Length;
                lane = Lanes[next];
            }
            point = new RoutePoint { Lane = lane, S = s };
            return true;
        }

        /// <summary>
        /// Where a car is relative to its path through the intersection: negative
        /// before the stop line, 0 at the line, past the path's length once clear.
        /// </summary>
        private bool JunctionCoord(Car car, out Lane conn, out double u)
        {
            Lane lane = Lanes[car.Lane];
            if (lane.Kind == LaneKind.Connector)
            {
                conn = lane;
                u = car.S;
                return true;
            }
            if (lane.Connectors != null)
            {
                conn = PlannedConn(car, lane);
                u = car.S - lane.Length;
                return true;
            }
            if (car.PrevLane >= 0 && car.S - car.Len / 2 < 0)
            {
                Lane prev = Lanes[car.PrevLane];
                if (prev.Kind == LaneKind.Connector)
                {
                    conn = prev;
                    u = prev.Length + car.S;
                    return true;
                }
            }
            conn = null;
            u = 0;
            return false;
        }

        // ---------------------------------------------------------------- seeing

        /// <summary>The nearest car ahead along this car's route.</summary>
        private void FindLeader(Car car, out double gap, out double v, out int id)
        {
            double half = car.Len / 2;
            Lane lane = Lanes[car.Lane];
            double bestGap = double.PositiveInfinity;
            double bestV = 0;
            int bestId = -1;
            foundLeader = null;
            void Consider(Entry e, double g)
            {
                if (g < bestGap)
                {
                    foundLeader = e.Car;
                    bestGap = g;
                    bestV = e.Car.V;
                    bestId = e.Car.Id;
                }
            }

            foreach (var e in laneCars[car.Lane])
            {
                if (e.Car == car || e.S < car.S || (e.S == car.S && e.Car.Id < car.Id)) continue;
                Consider(e, e.S - e.Car.Len / 2 - car.S - half);
                break;
            }
            if (lane.Siblings != null)
            {
                foreach (var sib in lane.Siblings)
                {
                    foreach (var e in laneCars[sib.Id])
                    {
                        if (e.S > car.S && e.S - e.Car.Len / 2 < sib.SDiverge) Consider(e, e.S - e.Car.Len / 2 - car.S - half);
                    }
                }
            }
            if (bestId < 0)
            {
                double dist = lane.Length - car.S;
                Lane cur = lane;
                // As far as the driver can see, however many pieces of road that is: a road can be laid in pieces a few meters long.
                for (int depth = 0; depth < 10 && dist < Lookahead; depth++)
                {
                    int nid = RouteNext(car, cur);
                    if (nid < 0) break;
                    Lane nl = Lanes[nid];
                    if (laneCars[nid].Count > 0)
                    {
                        Entry first = laneCars[nid][0];
                        Consider(first, dist + first.S - first.Car.Len / 2 - half);
                    }
                    if (nl.Siblings != null)
                    {
                        foreach (var sib in nl.Siblings)
                        {
                            foreach (var e in laneCars[sib.Id])
                            {
                                if (e.S - e.Car.Len / 2 < sib.SDiverge) Consider(e, dist + e.S - e.Car.Len / 2 - half);
                            }
                        }
                    }
                    if (bestId >= 0) break;
                    dist += nl.Length;
                    cur = nl;
                }
            }
            gap = bestGap;
            v = bestV;
            id = bestId;
        }

        private double ConnSpeed(Lane conn, Derived d)
        {
            double r = minRad[conn.Id];
            return r < 400 ? Math.Sqrt(d.ALat * r) : double.PositiveInfinity;
        }

        /// <summary>Decide this car's acceleration for the step from what its driver can see.</summary>
        private void Perceive(Car car)
        {
            if (car.CrossLine != null)
            {
                // Still on its way out of a driveway across the road: nothing to decide until it is in its lane.
                car.ANext = 0;
                car.State = CarState.Merge;
                return;
            }
            if (car.Mid)
            {
                PerceiveMiddle(car);
                return;
            }
            Derived d = DeriveFor(car);
            DriverParams drv = car.Drv;
            Lane lane = Lanes[car.Lane];
            double half = car.Len / 2;

            // Desired speed: the limit, scaled by the driver, slowed for curves ahead.
            double v0 = lane.SpeedLimit * drv.Speed * car.Vehicle.Speed;
            foreach (double look in CurveLook)
            {
                RoutePoint pt;
                if (!Ahead(car, look, out pt)) break;
                double r = pt.Lane.Kind == LaneKind.Connector ? minRad[pt.Lane.Id] : pt.Lane.Path.RadiusAt(pt.S);
                if (r < 400)
                {
                    double vc = Math.Sqrt(d.ALat * r);
                    v0 = Math.Min(v0, Math.Sqrt(vc * vc + 2 * d.B * 0.6 * look));
                }
            }
            // Nearly home, or wherever it is going: slow to turn in.
            if (car.Door >= 0) v0 = SlowForDoor(car, d, v0);
            // Dropping back to get in behind whoever is alongside in the lane this driver needs.
            if (Time < car.TuckUntil) v0 = Math.Min(v0, car.TuckV);
            // Rubbernecking: slow right down to look at a crash nearby, even one on the other side of the road.
            bool gawking = false;
            foreach (Car w in wrecks)
            {
                if (w.Lane == car.Lane || Math.Abs(w.Height - car.Height) > 2.5) continue;
                double wx = w.X - car.X, wy = w.Y - car.Y;
                if (wx * wx + wy * wy > 35 * 35) continue;
                gawking = true;
                v0 = Math.Min(v0, Math.Max(4, lane.SpeedLimit * 0.45));
                break;
            }

            // A driver who cannot hold a speed drifts above and below what they meant to do.
            if (drv.Swerve > 0) v0 *= 1 + 0.25 * drv.Swerve * Math.Sin(car.WobblePhase * 0.37);
            car.V0 = v0;

            double free = DriverModel.FreeAccel(car.V, v0, d);
            double acc = free;
            Binding binding = Binding.Free;
            void Use(double a, Binding kind)
            {
                if (a < acc)
                {
                    acc = a;
                    binding = kind;
                }
            }

            // The car ahead, as the driver saw it one reaction time ago.
            double leadGap, leadV;
            int leadId;
            FindLeader(car, out leadGap, out leadV, out leadId);
            car.LeaderId = leadId;
            car.Gap = leadGap;
            car.LeadV = leadV;
            car.BlockedAhead = foundLeader != null && foundLeader.Crashed && leadGap < 30;
            // Nobody wants to sit right behind a car that is all over the road.
            double headway = drv.Headway;
            if (foundLeader != null && foundLeader.Drv.Swerve > 0.3 && drv.Swerve <= 0.3 && d.Nerves > 0.15) headway *= 1.6;
            int i = Tick % ObsN;
            car.ObsGap[i] = (float)Math.Min(leadGap, 1e6);
            car.ObsV[i] = (float)leadV;
            int delay = Math.Min(ObsN - 1, (int)Math.Floor(drv.Reaction / Dt + 0.5));
            int j = ((Tick - delay) % ObsN + ObsN) % ObsN;
            if (car.ObsGap[j] < Lookahead)
            {
                // Drivers know their own speed, so they extrapolate the old gap forward;
                // what arrives late is news of the other car changing speed.
                double closing = car.V - car.ObsV[j];
                double gapNow = car.ObsGap[j] - closing * delay * Dt;
                Use(DriverModel.Idm(car.V, v0, gapNow, closing, headway, d), Binding.Leader);
            }
            car.ALead = leadGap < Lookahead ? Math.Min(free, DriverModel.Idm(car.V, v0, leadGap, car.V - leadV, drv.Headway, d)) : free;

            // Halfway through a lane change the car is still partly in the lane it is leaving,
            // so it must not run into whoever is ahead of it there.
            if (car.GhostLane >= 0)
            {
                double ghostS = car.S + car.GhostOff;
                foreach (var e in laneCars[car.GhostLane])
                {
                    if (e.Car == car || e.S <= ghostS) continue;
                    double g = e.S - e.Car.Len / 2 - ghostS - half;
                    Use(DriverModel.Idm(car.V, v0, g, car.V - e.Car.V, drv.Headway, d), Binding.Leader);
                    break;
                }
            }

            // Fixed things to stop for: the end of the lane, the stop line, a gap to wait for.
            car.StopDist = double.PositiveInfinity;
            car.StopKind = Binding.Free;
            if (lane.Kind != LaneKind.Connector) car.Squeezing = false;
            double StopFor(double dist, Binding kind)
            {
                double a = DriverModel.Idm(car.V, v0, Math.Max(dist, 0) + d.S0, car.V, drv.Headway, d);
                Use(a, kind);
                if (dist < car.StopDist)
                {
                    car.StopDist = dist;
                    car.StopKind = kind;
                }
                return a;
            }
            if (lane.Kind == LaneKind.Road && lane.Connectors == null && !lane.IsExit)
            {
                // The lane ends ahead: be ready to stop at the end if nobody lets us in.
                double a = StopFor(lane.Length - car.S - half - 0.5, Binding.End);
                car.ALead = Math.Min(car.ALead, a);
            }
            if (car.Door >= 0 && lane.Kind == LaneKind.Road && lane.Connectors != null && !lane.Allows(car.Turn) && lane.TurnSide[(int)car.Turn] != 0)
            {
                if (car.HoldLane != lane.Id)
                {
                    car.HoldLane = lane.Id;
                    car.HoldFor = 0;
                }
                double room = lane.Length - car.S - half - NetworkBuilder.SolidLine - LaneHoldShort;
                Turn other;
                if (room > -1.5 && car.HoldFor < LaneHoldPatience && !TurnToDoor(car, lane, out other, true))
                {
                    StopFor(room, Binding.End);
                    if (car.V < 0.5 && room < 2) car.HoldFor += Dt;
                }
            }
            // Still moving over with a stop line ahead: no faster than has the move finished by the line. (This is what
            // holds it; the room looked for before starting, and the quicker move, only keep it from having to brake much.)
            if (car.ChangingLanes && lane.Kind == LaneKind.Road && lane.Connectors != null && World.Nodes[lane.Node].Controlled)
            {
                double left = car.LcDur - car.LcT;
                if (left > Dt) Use(Math.Max(2 * (lane.Length - car.S - half - 0.5 - car.V * left) / (left * left), -4), Binding.End);
            }
            double jsDist;
            Binding jsKind;
            scareSeen = false;
            if (JunctionStop(car, lane, d, v0, out jsDist, out jsKind)) StopFor(jsDist, jsKind);
            // Come to its door from over the road, it stands in its lane until there is a gap to turn across.
            double crossAt;
            if (car.Door >= 0 && WaitsToCross(car, out crossAt)) StopFor(crossAt, Binding.Yield);
            // Holding back to let somebody in from the middle of the road.
            if (Time < car.LetInUntil && car.LetInLane == lane.Id && car.LetInAt - car.S - half > -1) StopFor(Math.Max(car.LetInAt - car.S - half, 0), Binding.Coop);

            // School buses (Ohio Revised Code 4511.75).
            if (car.Vehicle.Kind == VehicleKind.SchoolBus)
            {
                if (lane.Kind == LaneKind.Road && car.BusLane != lane.Id)
                {
                    // A new street. Is there a stop on it? Only on a street slow enough to stand in, long enough
                    // for the stop to be well clear of both ends, on the ground, and with room still to stop for it.
                    car.BusLane = lane.Id;
                    car.BusStop = -1;
                    bool fit = lane.SpeedLimit <= 18.5 && lane.Length >= 110 && lane.Peak == 0 && (lane.Connectors != null || lane.IsExit);
                    if (fit && Rng.Next() < BusStopChance)
                    {
                        double at = lane.Length * (0.35 + 0.3 * Rng.Next());
                        if (at - car.S > 30) car.BusStop = at;
                    }
                }
                if (car.Loading)
                {
                    if (Time >= car.LoadUntil)
                    {
                        car.Loading = false;
                        car.BusStop = -1;
                    }
                    else StopFor(0, Binding.Line);
                }
                else if (car.BusStop >= 0 && lane.Id == car.BusLane)
                {
                    double to = car.BusStop - car.S;
                    // It stops at the curb or not at all.
                    if ((lane.Rights.Count > 0 && to < 60) || to < -3) car.BusStop = -1;
                    else
                    {
                        StopFor(to, Binding.Line);
                        if (to < 1.5 && car.V < 0.3 && !car.ChangingLanes)
                        {
                            car.Loading = true;
                            if (Noisy) Heard(NoiseKind.BusStop, car.X, car.Y);
                            car.LoadUntil = Time + 8 + 5 * Rng.Next();
                        }
                    }
                }
            }
            // Everyone else stops for a school bus that is taking children on: at least ten feet short of it, and
            // stays there until it moves off. That goes for traffic behind it in any lane, and for traffic coming the
            // other way too, unless the road has four lanes or more. Someone already alongside it, or too close to
            // stop without standing on the brakes, carries on. The drivers who run red lights run this as well.
            if (loadingBuses.Count > 0 && lane.Kind == LaneKind.Road && !car.Loading && drv.Compliance >= 0.5)
            {
                foreach (Car bus in loadingBuses)
                {
                    if (bus == car || Math.Abs(bus.Height - car.Height) > 2.5) continue;
                    Lane busLane = Lanes[bus.Lane];
                    if (busLane.Road < 0 || busLane.Road != lane.Road) continue;
                    if (busLane.ApproachNode != lane.ApproachNode && lane.RoadLanes >= 4) continue;
                    Projection beside = lane.Path.Project(bus.X, bus.Y);
                    if (beside.D > 30) continue;
                    double gap = beside.S - bus.Len / 2 - BusClearance - (car.S + half);
                    if (gap < -1 || car.V * car.V / (2 * Math.Max(gap, 0.5)) > 4.5) continue;
                    StopFor(gap, Binding.Line);
                }
            }

            // Someone pushing through a red light comes up to the line slowly rather than charging it. (Only up to the line:
            // they used to keep to that crawl all the way across, which took three times as long as the gap they had
            // judged, and the traffic with the green met them in the middle.)
            if (car.Junc.Run && lane.Connectors != null && lane.Length - car.S - half < 12 && lane.Length - car.S - half > -Committed)
            {
                Use(DriverModel.FreeAccel(car.V, Math.Min(v0, 3.5), d), Binding.Free);
            }

            // A rule-breaker is forcing through ahead: ordinary drivers slam on the brakes and sit there a moment.
            if (scareSeen && d.Nerves > 0.15 && Time > car.NextScare && lane.Kind != LaneKind.Connector)
            {
                car.ScareUntil = Time + 1.5 + 1.5 * d.Nerves;
                car.NextScare = car.ScareUntil + 4;
            }
            // Never freeze in the middle of the intersection: once in, keep going.
            if (Time < car.ScareUntil && lane.Kind != LaneKind.Connector) Use(car.V > 0.3 ? -d.B * (1.3 + 1.2 * d.Nerves) : -1, Binding.Scare);

            // Hang back from a car in the next lane that keeps drifting out of its own.
            if (lane.Kind == LaneKind.Road && drv.Swerve <= 0.3 && d.Nerves > 0.15)
            {
                for (int pass = 0; pass < 2; pass++)
                {
                    foreach (int id in pass == 0 ? lane.Lefts : lane.Rights)
                    {
                        foreach (var e in laneCars[id])
                        {
                            Car m = e.Car;
                            if (e.Ghost || m.Crashed || m.Drv.Swerve <= 0.3 || m.V < 1) continue;
                            Projection pr = lane.Path.Project(m.Cx, m.Cy);
                            if (pr.D > World.LaneWidth * 1.4) continue;
                            double g = pr.S - m.Len / 2 - (car.S + half);
                            if (g < -6 || g > 30) continue;
                            Use(Math.Max(DriverModel.Idm(car.V, v0, Math.Max(g, 0.5), car.V - m.V, drv.Headway, d), -d.B), Binding.Hazard);
                        }
                    }
                }
            }

            // Courtesy: ease off for a car ahead in the next lane that needs to merge in.
            if (drv.Politeness > 0.15 && lane.Kind == LaneKind.Road)
            {
                for (int pass = 0; pass < 2; pass++)
                {
                    foreach (int id in pass == 0 ? lane.Lefts : lane.Rights)
                    {
                        foreach (var e in laneCars[id])
                        {
                            Car m = e.Car;
                            if (e.Ghost || m.Crashed || m.WantSide == 0 || m.Urgency < 0.4) continue;
                            Lane mLane = Lanes[m.Lane];
                            bool wantsMine = (m.WantSide < 0 ? mLane.Lefts : mLane.Rights).Contains(lane.Id);
                            if (!wantsMine) continue;
                            Projection pr = lane.Path.Project(m.Cx, m.Cy);
                            if (pr.D > World.LaneWidth * 1.4) continue;
                            double g = pr.S - m.Len / 2 - (car.S + half);
                            if (g < 0.5 || g > 40) continue;
                            Use(Math.Max(DriverModel.Idm(car.V, v0, g, car.V - m.V, drv.Headway, d), -d.B * drv.Politeness), Binding.Coop);
                        }
                    }
                }
            }

            // Startled by a cut-in: brake harder than needed for a moment.
            if (car.StartleAt > 0 && Time >= car.StartleAt)
            {
                // Cut off, and has just seen it: a short blast of the horn from the readier with it.
                if (Noisy && Time >= car.NextHorn && drv.Aggression > 0.3)
                {
                    Heard(NoiseKind.Horn, car.X, car.Y);
                    car.NextHorn = Time + 10;
                }
                car.StartleUntil = Time + 0.5 + d.Nerves;
                car.StartleAt = 0;
            }
            if (Time < car.StartleUntil)
            {
                if (leadGap > 1.3 * (d.S0 + car.V * drv.Headway) || car.V < 0.5) car.StartleUntil = 0;
                else Use(-d.B * (1.3 + 1.2 * d.Nerves), Binding.Startle);
            }

            car.ANext = Geo.Clamp(acc, -DriverModel.MaxBrake, d.A);

            // Looking at the phone: the driver just keeps doing what they were doing.
            bool lapsing = false;
            if (drv.Distraction > 0.02)
            {
                if (Time >= car.NextLapse && Time >= car.LapseUntil)
                {
                    car.LapseUntil = Time + 1 + 3.5 * drv.Distraction * Rng.Next();
                    car.NextLapse = car.LapseUntil + (2 + 10 * (1 - drv.Distraction)) * (0.5 + Rng.Next());
                }
                lapsing = Time < car.LapseUntil;
                if (lapsing) car.ANext = 0;
            }

            if (lapsing) car.State = CarState.Distracted;
            else if (binding == Binding.Scare) car.State = CarState.Scared;
            else if (binding == Binding.Hazard) car.State = CarState.Wary;
            else if (binding == Binding.Startle) car.State = CarState.Startled;
            else if (car.ChangingLanes) car.State = CarState.LaneChange;
            else if (binding == Binding.Leader) car.State = acc < -1.5 ? CarState.Brake : CarState.Follow;
            else if (binding == Binding.Line) car.State = car.V < 0.5 ? CarState.Wait : CarState.Stopping;
            else if (binding == Binding.Yield) car.State = CarState.Yield;
            else if (binding == Binding.Coop) car.State = CarState.LettingIn;
            else if (binding == Binding.End) car.State = CarState.Merge;
            else car.State = gawking ? CarState.Gawking : CarState.Cruise;

            // Turn signals: for a lane change, from when the driver wants it until it is done, and for a turn
            // on the last stretch up to the intersection and through it. Not every driver bothers.
            if (!car.Signals) car.Blinker = 0;
            else if (car.ChangingLanes) car.Blinker = car.LcFrom > 0 ? -1 : 1;
            else if (car.WantSide != 0 && car.Urgency > 0.1) car.Blinker = car.WantSide;
            else if (car.Door >= 0 && car.DoorAhead && DoorSignal(car)) { }
            else
            {
                Turn turn = Turn.Straight;
                if (lane.Kind == LaneKind.Connector) turn = lane.Turn;
                else if (lane.Connectors != null && lane.Length - car.S < 30) turn = PlannedConn(car, lane).Turn;
                car.Blinker = turn == Turn.Left || turn == Turn.UTurn ? -1 : turn == Turn.Right ? 1 : 0;
            }
        }

        // ---------------------------------------------------------------- intersection

        /// <summary>
        /// How hard a driver may fairly be made to brake by someone moving into the lane ahead of
        /// them, m/s², doubled: a car joining leaves a gap of the difference in speed over this, in seconds.
        /// </summary>
        public const double JoinBraking = 5;

        /// <summary>Where, if anywhere, this car has to stop for the intersection.</summary>
        private bool JunctionStop(Car car, Lane lane, Derived d, double v0, out double stopDist, out Binding stopKind)
        {
            stopDist = 0;
            stopKind = Binding.Free;
            double half = car.Len / 2;
            Lane conn;
            double u;
            if (lane.Kind == LaneKind.Connector)
            {
                conn = lane;
                u = car.S;
            }
            else if (lane.Connectors != null)
            {
                double dLine = lane.Length - car.S - half;
                if (dLine > 90) return false;
                conn = PlannedConn(car, lane);
                u = car.S - lane.Length;
                if (dLine > -Committed && !MayEnter(car, lane, conn, dLine, d))
                {
                    stopDist = dLine - 0.6;
                    stopKind = Binding.Line;
                    return true;
                }
            }
            else
            {
                return false;
            }

            // The same for one who went in on the red and is still in there when the light comes round to them.
            if (car.Junc.Run && lane.Kind == LaneKind.Connector && Junctions[conn.Node].State(conn.FromArm, conn.Turn) == SignalLight.Green) car.Junc.Run = false;

            // Inside (or cleared to enter): wait short of any shared stretch another car needs first.
            bool found = false;
            double myFront = u + half;
            bool outside = myFront <= Committed;
            double vc = Math.Min(v0, ConnSpeed(conn, d));
            double margin = 0.8 + 1.2 * d.Nerves;
            double myRank = Rank(car, conn, u);
            // Facing a stop or yield sign, the whole way across has to be clear before setting off: the car waits at
            // the line, not out among the traffic going by, and looks far enough up the road to judge fast traffic.
            bool bySigns = Junctions[conn.Node].Mode == JunctionMode.Signs;
            bool atLight = Junctions[conn.Node].Mode == JunctionMode.Signal || Junctions[conn.Node].Mode == JunctionMode.ProtectedLeft;
            bool atSign = outside && Junctions[conn.Node].SignAt(conn.FromArm) != Sign.None;
            // The same for somebody going through a red light who is not forcing a way: they wait for their gap at the line.
            // (They used to creep in and stop a meter short of each stretch of the crossing in turn, so they sat in the
            // middle of it, across the lanes they had passed, waiting for a gap in the lanes beyond. The traffic they
            // sat across held for them, the cars turning left held for that traffic, and they held for those: the ring
            // that locked the crossing of two avenues, time after time.)
            if (outside && car.Junc.Run && !IsBully(car) && !bySigns) atSign = true;
            foreach (var cz in conn.Conflicts)
            {
                if (myFront > cz.SIn)
                {
                    // Already nosing into the stretch the two paths share. If someone on the other path is further into it,
                    // they are physically in the way: hold here until they have gone. (A driver who had braked hard for a car
                    // turning across, and ended up with the nose just inside, used to count the matter as settled and
                    // pull away again, into its side.)
                    if (u - half < cz.SOut)
                    {
                        double mine = myFront - cz.SIn;
                        bool hold = false;
                        foreach (var e in laneCars[cz.Foe])
                        {
                            if (e.Car == car) continue;
                            double theirs = e.S + e.Car.Len / 2 - cz.FoeIn;
                            if (theirs <= 0 || e.S - e.Car.Len / 2 >= cz.FoeOut) continue;
                            if (theirs > mine || (theirs == mine && e.Car.Id < car.Id)) hold = true;
                        }
                        // Held like this for a long time, it is in a ring of cars each in the next one's way (a bus going
                        // straight on waiting for a car crossing, that for a car turning left, and that for the bus: seen
                        // standing for five minutes). Nobody backs up, so it eases through the one in front of it.
                        if (hold && car.BoxWait > SqueezeAfter && !car.Squeezing)
                        {
                            car.Squeezing = true;
                            Squeezes++;
                        }
                        if (car.Squeezing) hold = false;
                        // (Here, and no further: the stopping place was given as 0.2 m on from wherever the car was, so it
                        // never quite stopped and crept on at walking pace into the car it was holding for. In a jammed
                        // crossing of two avenues that made six fender benders in ten minutes, each at about 0.15 m/s.)
                        if (hold && (!found || 0 < stopDist))
                        {
                            stopDist = 0;
                            stopKind = Binding.Yield;
                            found = true;
                        }
                    }
                    continue;
                }
                double dIn = cz.SIn - myFront;
                if (dIn > 60) continue;
                double tIn = DriverModel.TravelTime(dIn, car.V, d.A, vc);
                double tOut = DriverModel.TravelTime(cz.SOut - (u - half), car.V, d.A, vc);
                Lane foeConn = Lanes[cz.Foe];
                bool wait = false;
                bool blocked = false;
                // Moving into the same lane as traffic that is not stopping (a ramp with no lane of its own to run on in, two
                // roads closing up into one): whoever is coming will be going faster than this car for a while yet, and
                // needs room to slow down behind it. So look further up the road, and leave a longer gap, the faster they come.
                bool joining = Junctions[conn.Node].Mode == JunctionMode.Free && foeConn.Next == conn.Next && foeConn.From != conn.From;
                double look = bySigns ? Math.Max(80, Lanes[foeConn.From].SpeedLimit * 7) : joining ? Math.Max(80, Lanes[foeConn.From].SpeedLimit * 7) : 80;
                double mySpeedOut = Math.Min(vc, Math.Sqrt(car.V * car.V + 2 * d.A * Math.Max(cz.SOut - u, 0)));
                // The widest thing coming along the other way: waiting for it takes more room than waiting for a car does.
                // And the most that anything long among them cuts the inside of its turn.
                double widest = 0, swing = 0;
                bool lit = World.Nodes[conn.Node].Controlled;
                ForFoes(foeConn, look, (foe, uf) =>
                {
                    if (foe == car) return;
                    // A bus or a trailer lies along the line from its tail to its nose, so in a turn its middle is inside
                    // the line it is counted on. It is in the way for as long as that lasts: until its tail is half its
                    // length past the stretch the two ways share, or out of the intersection. (A car set off the moment
                    // the tail had passed that stretch, with the middle of the trailer still coming round beside it.)
                    double swings = lit ? Swing(foe, foeConn) : 0;
                    double foeOut = swings > 0.2 ? Math.Min(foeConn.Length, cz.FoeOut + LongPart(foe) / 2) : cz.FoeOut;
                    if (!foe.Crashed && uf - foe.Len / 2 <= foeOut)
                    {
                        if (foe.Wid > widest) widest = foe.Wid;
                        if (swings > swing) swing = swings;
                    }
                    if (wait) return;
                    double fFront = uf + foe.Len / 2;
                    double fRear = uf - foe.Len / 2;
                    if (fRear > foeOut) return;
                    bool inZone = fFront > cz.FoeIn;
                    if (!foe.Crashed && foe.Junc.Run && IsBully(foe) && fFront > -4) scareSeen = true;
                    if (foe.Crashed)
                    {
                        if (inZone) wait = blocked = true;
                        return;
                    }
                    if (!outside)
                    {
                        // Already in the intersection. Don't wait for someone standing behind their
                        // stop line, and don't sit here for ever: after a while only give way to a
                        // car physically in the way, and in the end just go.
                        // (Only one that is being held there. One that is free to go is about to move.)
                        bool held = foe.StopKind == Binding.Line || foe.StopKind == Binding.Yield;
                        if (!inZone && fFront <= Committed && foe.V < 1 && held) return;
                        // Not at a junction without signs, though: there, waiting just short of the
                        // traffic going by is how giving way works, however long it takes.
                        // The same goes for the through street of an intersection run by signs: a car turning left off it
                        // waits for its gap in the middle, as long as that takes.
                        bool giveWay = Junctions[conn.Node].Mode == JunctionMode.Free || (bySigns && !Junctions[conn.Node].NoSigns);
                        // Giving up on waiting is for getting out of a standstill, so it only ever applies to a car that
                        // is itself stopped or crawling. However long the wait, nobody pulls out in front of traffic at speed.
                        bool crawling = foe.V < 4;
                        if (!giveWay && !inZone && car.BoxWait > 10 && crawling) return;
                        if (!giveWay && car.BoxWait > 25 && crawling) return;
                    }
                    // A car sitting in the intersection: stay out until it has gone, rather than nosing in after it.
                    bool sitting = fFront > Committed && foe.V < 1.5;
                    if (!inZone && !IsActive(foe, foeConn, uf)) return;
                    Derived fd = DeriveFor(foe);
                    double fvc = Math.Min(foeConn.SpeedLimit * foe.Drv.Speed, ConnSpeed(foeConn, fd));
                    // When will the other car be clear? Allow for it not speeding up at all: it may
                    // be held back by something this driver cannot see.
                    double fOut = Math.Max(DriverModel.TravelTime(foeOut - fRear, foe.V, fd.A, fvc), (foeOut - fRear) / Math.Max(foe.V, 2));
                    if (inZone)
                    {
                        if (tIn - margin * 0.5 < fOut)
                        {
                            wait = true;
                            blocked |= sitting;
                        }
                        return;
                    }
                    double fIn = DriverModel.TravelTime(cz.FoeIn - fFront, foe.V, fd.A, fvc);
                    double room = joining ? Math.Max(0, Math.Max(foe.V, fvc * 0.8) - mySpeedOut) / JoinBraking : 0;
                    if (tIn - margin < fOut && fIn < tOut + margin + room)
                    {
                        double fr = Rank(foe, foeConn, uf);
                        // Whoever has the right of way, nobody who is standing or creeping pulls out in front of a car that
                        // is too close to stop. (A left turn waiting in the middle is clearing the box the moment its light
                        // goes yellow, and used to set off across a car that was going through on that yellow.)
                        // Nor does one who is clearing the box and still rolling, if there is room to stop short of where the
                        // two ways meet. A left turn easing over its line toward the place it will wait is often doing a
                        // little over 3 m/s when the light turns, with a few meters in hand: it went, across a car a length
                        // from its line at 40 mph. (The rare broadside at a light: twice in sixty hours of a town.)
                        double toZone = cz.FoeIn - fFront;
                        bool canHold = car.V < 3 || (atLight && myRank >= 4 && car.V * car.V / (2 * HoldBraking * car.Vehicle.Brake) < dIn - 1.0);
                        bool cannotStop = canHold && foe.V > 4 && toZone > 0 && toZone < foe.V * 0.6 + foe.V * foe.V / (2 * 4.5);
                        // And seen from the other car: one too close to stop does not brake for somebody clearing the box who
                        // is going to hold back for it (the test above, as that driver makes it). Both used to give way: the
                        // car coming braked as hard as it could for a left turn that then did not move.
                        bool foeHolds = atLight && fr >= 4 && fr > myRank
                            && (foe.V < 3 || foe.V * foe.V / (2 * HoldBraking * foe.Vehicle.Brake) < toZone - 1.0)
                            && car.V > 4 && dIn > 0 && dIn < car.V * 0.6 + car.V * car.V / (2 * 4.5);
                        if (foeHolds) return;
                        if (fr > myRank || cannotStop || (fr == myRank && (fIn < tIn || (fIn == tIn && foe.Id < car.Id))))
                        {
                            wait = true;
                            blocked |= sitting;
                        }
                    }
                });
                if (wait)
                {
                    // Where to wait: a meter short of where the two ways come within 2.6 m of each other, line to line.
                    // That leaves two cars 0.7 m apart, which is what it was made for. A school bus is half a meter wider
                    // than a car, and stood 0.4 m from the traffic going by (under 0.8 m three times in ten). So anything
                    // wider than a car waits further back, by as much as it is wider; and whoever waits for something
                    // really big (a bus, a box truck, a semi) leaves that much more for it too. Still with its nose in
                    // the intersection, where it waited there before: it is then clearing the box when the light turns,
                    // as it was. And only at an intersection with a light or signs. Where roads merge or part, and on
                    // the way in to a roundabout, the two ways run side by side for a long way before they meet: a
                    // truck held back there stood at the mouth of the merge, not up at the point of it, and was run into.
                    // (A wide vehicle leaves that much more for anything wider than a car: a bus waiting was still passed
                    // by delivery trucks at 0.7 m. And everybody leaves room for the middle of a long vehicle coming
                    // round a turn inside its line.)
                    double roomy = (car.Wid > WideFrom ? car.Wid - CarWide : 0) + (widest > BigFrom || (car.Wid > WideFrom && widest > CarWide) ? widest - CarWide : 0) + swing;
                    double holdAt = dIn - 1.0;
                    if (roomy > 0.05 && cz.SIn - 1.0 > HoldInside && World.Nodes[conn.Node].Controlled)
                    {
                        double at = cz.InAt(conn.Path, foeConn.Path, Connectors.ConflictDist + roomy) - 0.25;
                        holdAt = Math.Max(Math.Min(cz.SIn - 1.0, at), HoldInside) - myFront;
                    }
                    double dist = (blocked || atSign) && outside ? -myFront - 0.6 : holdAt;
                    if (!found || dist < stopDist)
                    {
                        stopDist = dist;
                        stopKind = Binding.Yield;
                        found = true;
                    }
                }
            }
            return found;
        }

        /// <summary>May this car cross the stop line now?</summary>
        private bool MayEnter(Car car, Lane lane, Lane conn, double dLine, Derived d)
        {
            JunctionMemo j = car.Junc;
            Junction jn = Junctions[conn.Node];
            if (jn.Mode == JunctionMode.Free) return true;

            if (jn.Mode == JunctionMode.Signs && !jn.NoSigns)
            {
                Sign sign = jn.SignAt(lane.Arm);
                if (sign == Sign.Stop && !j.Released)
                {
                    // A stop sign: come to a stop at the line (ORC 4511.43(A)). After that the car goes when
                    // the way is clear, which the giving way in JunctionStop sees to. The less a driver
                    // cares for the rules, the faster they roll through it.
                    double rolling = 0.4 + (1 - car.Drv.Compliance) * 4;
                    if (dLine > 3.2 || car.V > rolling) return false;
                    if (j.Arrival < 0) j.Arrival = Time;
                    if (Time - j.Arrival < (0.4 + 0.6 * d.Nerves) * car.Drv.Compliance) return false;
                    j.Released = true;
                }
                // A yield sign: slow to a speed that is easy to stop from, and stop only if someone is coming (4511.43(B)).
                if (sign == Sign.Yield && car.V > YieldSpeed && dLine > 1) return false;
                return ExitHasSpace(car, conn);
            }

            if (jn.Mode == JunctionMode.AllWay || jn.NoSigns)
            {
                // Stop signs all round: everyone stops, and whoever stopped first goes first. With no signs at all it is the
                // same, except that nobody has to stop: each comes up slowly, and goes straight through if the way is free.
                bool open = jn.NoSigns;
                if (j.Released) return true;
                double rolling = 0.4 + (1 - car.Drv.Compliance) * 4;
                if (open)
                {
                    List<Entry> queue = laneCars[lane.Id];
                    if (dLine > 14 || car.V > YieldSpeed || queue.Count == 0 || queue[queue.Count - 1].Car != car) return false;
                }
                else if (dLine > 3.2 || car.V > rolling) return false;
                if (j.Arrival < 0) j.Arrival = Time;
                if (!open && Time - j.Arrival < (0.4 + 0.6 * d.Nerves) * car.Drv.Compliance) return false;
                foreach (var o in active)
                {
                    if (o.Car == car || o.Conn.Id == conn.Id || o.Conn.Node != conn.Node) continue;
                    Conflict cz = conn.ConflictWith(o.Conn.Id);
                    if (cz != null && o.U - o.Car.Len / 2 < cz.FoeOut) return false;
                }
                bool jumpsQueue = car.Drv.Compliance < 0.3;
                foreach (var o in Cars)
                {
                    JunctionMemo oj = o.Junc;
                    if (jumpsQueue) break;
                    if (o == car || o.Crashed || oj.Released) continue;
                    Lane ol = Lanes[o.Lane];
                    if (ol.Connectors == null || ol.Node != conn.Node) continue;
                    double theirArrival = oj.Arrival;
                    if (theirArrival < 0)
                    {
                        // Not there yet. With no signs, a car coming up to its line as this one reaches its own is
                        // as good as arriving together with it.
                        List<Entry> theirQueue = laneCars[ol.Id];
                        bool coming = open && ol.Length - o.S - o.Len / 2 < 22 && o.V > 0.5 && theirQueue.Count > 0 && theirQueue[theirQueue.Count - 1].Car == o;
                        if (!coming) continue;
                        theirArrival = Time;
                    }
                    bool theyFirst = theirArrival < j.Arrival || (theirArrival == j.Arrival && o.Id < car.Id);
                    if (open && ol.Arm != lane.Arm && Math.Abs(theirArrival - j.Arrival) < 1.5 && Time - j.Arrival < 4)
                    {
                        // Two who come to an intersection with no signs from different streets at about the same time:
                        // the one on the left gives way to the one on the right (ORC 4511.41). The rule lapses after a
                        // few seconds, so that four who arrive together do not each wait for the next for ever.
                        List<Approach> arms = World.Nodes[conn.Node].Arms;
                        double onRight = Math.Sin(arms[ol.Arm].Angle - arms[lane.Arm].Angle);
                        if (Math.Abs(onRight) > 0.3) theyFirst = onRight > 0;
                    }
                    if (theyFirst)
                    {
                        // Someone who got here first goes first, unless they have nowhere to go.
                        Lane theirs = PlannedConn(o, ol);
                        if (conn.ConflictWith(theirs.Id) != null && ExitHasSpace(o, theirs)) return false;
                    }
                }
                if (!ExitHasSpace(car, conn)) return false;
                j.Released = true;
                j.Order = jn.Seq++;
                active.Add(new ActiveCar { Car = car, Conn = conn, U = car.S - lane.Length });
                return true;
            }

            SignalLight light = jn.State(lane.Arm, conn.Turn, Time - car.Drv.Reaction);
            // A driver who had made up their mind to go through the red, and was still in the queue when it turned green,
            // is not running a red any more. (The decision stuck: they went in on their green at a crawl, giving way to
            // everyone as a red-light runner does, and stood in the middle of the crossing for it.)
            if (j.Run && light == SignalLight.Green) j.Run = j.RedRoll = false;
            // (Not into a crossing there is no room to leave, even so: they would stand in it.)
            if (j.Run) return ExitHasSpace(car, conn);
            bool ok;
            if (light == SignalLight.Green)
            {
                j.Yellow = YellowChoice.Undecided;
                j.RightOnRed = false;
                ok = true;
            }
            else if (light == SignalLight.Yellow)
            {
                if (j.Yellow == YellowChoice.Undecided)
                {
                    double brakingNeeded = car.V * car.V / (2 * Math.Max(dLine, 0.5));
                    j.Yellow = brakingNeeded > 1.8 + 2.2 * car.Drv.Aggression ? YellowChoice.Go : YellowChoice.Stop;
                }
                if (j.Yellow == YellowChoice.Go && car.V < 2 && dLine > 2) j.Yellow = YellowChoice.Stop;
                ok = j.Yellow == YellowChoice.Go;
            }
            else if (j.Yellow == YellowChoice.Go && car.V > 2)
            {
                ok = true;
            }
            else
            {
                if (!j.RedRoll && dLine < 70)
                {
                    j.RedRoll = true;
                    j.Run = Rng.Next() >= car.Drv.Compliance;
                }
                ok = j.Run;
                if (!ok && RightOnRed && !World.Nodes[conn.Node].Arms[conn.FromArm].NoTurnOnRed && (conn.Turn == Turn.Right || (conn.Turn == Turn.Left && OneWayToOneWay(conn))))
                {
                    // Turn on red: right, or left from a one-way street into a one-way street (ORC 4511.13(C)(1)(b)).
                    // Come to a stop at the line first, then go when there is a gap.
                    if (!j.RightOnRed && dLine < 3.2 && car.V < 0.4)
                    {
                        if (j.Arrival < 0) j.Arrival = Time;
                        if (Time - j.Arrival >= 0.5 + 0.7 * d.Nerves) j.RightOnRed = true;
                    }
                    ok = j.RightOnRed;
                }
            }
            return ok && ExitHasSpace(car, conn);
        }

        /// <summary>The length of the one rigid piece of a vehicle that matters in a turn: the trailer of a semi, the whole of anything else.</summary>
        private static double LongPart(Car car)
        {
            return car.Vehicle.Trailer > 0 ? car.Vehicle.Trailer : car.Len;
        }

        /// <summary>
        /// How far a long vehicle lies off the line it is counted on, on a way through an
        /// intersection: it is posed along the line from its tail to its nose (UpdatePose),
        /// which on a turn of radius r is a chord, and the middle of a chord of length l is l
        /// squared over 8 r inside the curve. Nothing for a vehicle of 6 m or less, which is
        /// posed on the line itself, or on a way straight through.
        /// </summary>
        private double Swing(Car car, Lane conn)
        {
            double length = LongPart(car);
            if (length <= 6) return 0;
            double r = minRad[conn.Id];
            if (double.IsInfinity(r) || double.IsNaN(r) || r > 150) return 0;
            // (On a turn to the left it swings wide: its middle is that much less inside, and its ends less far outside than that.)
            bool left = conn.Turn == Turn.Left || conn.Turn == Turn.UTurn;
            return Math.Min(1.5, length * length / (8 * Math.Max(r, 4))) * (left ? 1 - SwingWide : 1);
        }

        /// <summary>The width of a car, meters: what the places to wait in an intersection were measured for.</summary>
        private const double CarWide = 1.9;
        /// <summary>A vehicle wider than this keeps further back while it waits, and one wider than BigFrom is given more room by whoever waits for it.</summary>
        private const double WideFrom = 2.0, BigFrom = 2.35;
        /// <summary>How far past its stop line a vehicle's nose is, at the least, when it waits inside an intersection (just over Committed).</summary>
        private const double HoldInside = 0.7;

        /// <summary>The braking, m/s², with which a car already in an intersection can be asked to hold back for one that cannot stop.</summary>
        private const double HoldBraking = 4.5;

        /// <summary>The speed a driver slows to for a yield sign, meters per second (about 15 mph).</summary>
        private const double YieldSpeed = 7;

        /// <summary>Whether a path through an intersection leads from a one-way road into a one-way road.</summary>
        private bool OneWayToOneWay(Lane conn)
        {
            Node node = World.Nodes[conn.Node];
            if (node.Arms[conn.FromArm].Outbound.Count > 0) return false;
            foreach (Approach arm in node.Arms) if (arm.Outbound.Contains(conn.Next)) return arm.Inbound.Count == 0;
            return false;
        }

        /// <summary>Don't block the box: is there room on the far side?</summary>
        private bool ExitHasSpace(Car car, Lane conn)
        {
            Lane exit = Lanes[conn.Next];
            if (laneCars[exit.Id].Count == 0) return true;
            Entry first = laneCars[exit.Id][0];
            if (first.Car.V > 2.5 && !first.Car.Crashed) return true;
            int inside = 0;
            foreach (int p in exit.Preds) inside += laneCars[p].Count;
            return first.S - first.Car.Len / 2 > (inside + 1) * (car.Len + 2.5);
        }

        /// <summary>Is this car going to go through, so that others must plan around it?</summary>
        private bool IsActive(Car foe, Lane foeConn, double uf)
        {
            if (uf + foe.Len / 2 > Committed) return true;
            Junction jn = Junctions[foeConn.Node];
            if (jn.Mode == JunctionMode.Free) return true;
            if (jn.Mode == JunctionMode.AllWay || jn.NoSigns) return foe.Junc.Released;
            // Run by signs: everyone is on their way except a car that has yet to make its stop.
            if (jn.Mode == JunctionMode.Signs) return jn.SignAt(foeConn.FromArm) != Sign.Stop || foe.Junc.Released;
            if (foe.Junc.Run) return true;
            SignalLight light = jn.State(foeConn.FromArm, foeConn.Turn);
            if (light == SignalLight.Green) return true;
            if (light == SignalLight.Yellow) return foe.Junc.Yellow == YellowChoice.Go || (foe.Junc.Yellow == YellowChoice.Undecided && -uf - foe.Len / 2 < 40);
            return foe.Junc.Yellow == YellowChoice.Go && foe.V > 2;
        }

        /// <summary>Right of way: the higher rank goes first.</summary>
        private double Rank(Car car, Lane conn, double u)
        {
            Junction jn = Junctions[conn.Node];
            // No light or signs (a way on to a roundabout): traffic carrying straight on goes first, and whoever is turning in gives way.
            // Where two ways straight on end in one lane, the straighter of them goes first.
            if (jn.Mode == JunctionMode.Free) return conn.Turn == Turn.Straight && !conn.GiveWay ? 3 : 2;
            if (jn.Mode == JunctionMode.AllWay || jn.NoSigns) return 1e6 - (car.Junc.Order >= 0 ? car.Junc.Order : 1e5);
            if (jn.Mode == JunctionMode.Signs)
            {
                // Traffic with no sign to face has the right of way over traffic facing a stop or yield sign
                // (ORC 4511.43), and either way a left turn gives way to traffic coming the other way (4511.42).
                double among = conn.Turn == Turn.UTurn ? 0 : conn.Turn == Turn.Left ? 0.5 : 1;
                return (jn.SignAt(conn.FromArm) == Sign.None ? 3 : 1) + among;
            }
            bool crossed = u + car.Len / 2 > Committed;
            if (car.Junc.RightOnRed) return 0.5; // turning right on red: gives way to everyone with a green
            // A red-light runner waits for a gap (at the line: JunctionStop), unless pushy enough to force it. Once over the
            // line they are on their way through like anybody clearing the box: giving way from the middle of the
            // crossing is how it locked.
            if (car.Junc.Run) return crossed ? (IsBully(car) ? 5 : 4) : 0;
            if (crossed && jn.State(conn.FromArm, conn.Turn) != SignalLight.Green) return 4; // clearing the box
            if (jn.IsProtected(conn.FromArm, conn.Turn)) return 3; // green arrow
            if (conn.Turn == Turn.UTurn) return 1; // U-turns give way to everyone
            return conn.Turn == Turn.Left ? 2 : 3; // left turns give way to oncoming traffic
        }

        /// <summary>Every car using, approaching or just leaving a path through the intersection.</summary>
        private void ForFoes(Lane conn, double look, Action<Car, double> fn)
        {
            foreach (var e in laneCars[conn.Id]) fn(e.Car, e.S);
            Lane from = Lanes[conn.From];
            foreach (var e in laneCars[from.Id])
            {
                if (e.Ghost || from.Length - e.S > look) continue;
                if (PlannedConn(e.Car, from) == conn) fn(e.Car, e.S - from.Length);
            }
            foreach (var e in laneCars[conn.Next])
            {
                if (e.S - e.Car.Len / 2 >= 0) break;
                if (!e.Ghost && e.Car.PrevLane == conn.Id) fn(e.Car, conn.Length + e.S);
            }
        }

        // ---------------------------------------------------------------- lane changes

        private bool TargetLane(Car car, int side, out Target target)
        {
            Lane lane = Lanes[car.Lane];
            foreach (int id in side < 0 ? lane.Lefts : lane.Rights)
            {
                Lane t = Lanes[id];
                Projection pr = t.Path.Project(car.Cx, car.Cy);
                // Not into the very end of a lane, but a lane a few meters long is all end.
                double edge = Math.Min(2, t.Length * 0.2);
                if (pr.D < World.LaneWidth * 1.4 && pr.S > edge && pr.S < t.Length - edge)
                {
                    target = new Target { Lane = t, S = pr.S, D = pr.D };
                    return true;
                }
            }
            target = default(Target);
            return false;
        }

        /// <summary>How far past the end of a lane the tail of a car on another way through the junction still blocks the lane behind it, in meters.</summary>
        private const double MouthDepth = 3;

        private Neighbor LeaderIn(Lane t, double s, Car self)
        {
            foreach (var e in laneCars[t.Id])
            {
                // A car exactly alongside counts as ahead. It used to count as neither ahead nor behind, so that of two cars
                // standing side by side at the same stop line (which puts them at the very same distance along) one could
                // move over on top of the other.
                if (e.Car == self || e.S < s) continue;
                return new Neighbor { Car = e.Car, Gap = e.S - e.Car.Len / 2 - (s + self.Len / 2) };
            }
            // Nobody ahead in this lane: look on through the junction at its end, and into the road
            // beyond it, so as not to pull out into a lane whose traffic is stopped just past it.
            double toEnd = t.Length - s - self.Len / 2;
            int nextId = -1;
            if (t.Kind == LaneKind.Connector) nextId = t.Next;
            else if (t.Connectors != null) nextId = t.ConnectorFor(self.Turn);
            // Whoever has only just set off from the end of this lane on some other way through the junction is still in
            // its mouth, and as much in the way as a car in the lane. (A car moved over behind a left turn that had crept
            // a foot past the stop line, took the lane for empty, and ran into the back of it.)
            Neighbor inMouth = null;
            if (t.Kind == LaneKind.Road && t.Connectors != null)
            {
                foreach (int way in t.Connectors)
                {
                    if (way < 0 || way == nextId) continue;
                    Entry? there = FirstIn(way, self);
                    if (!there.HasValue) continue;
                    double rear = there.Value.S - there.Value.Car.Len / 2;
                    // In the way until its tail is past where the two ways have parted: the same measure a driver in the lane
                    // follows by (FindLeader). It was three meters flat, and a car turning left is still square across the way
                    // straight on at twice that: a driver doing 40 mph moved over behind one whose tail was 3.3 m past
                    // the line, saw it only once in the lane, and hit it at 14 mph.
                    double depth = MouthDepth;
                    if (nextId >= 0 && Lanes[nextId].Siblings != null)
                    {
                        foreach (Sibling sib in Lanes[nextId].Siblings) if (sib.Id == way) depth = Math.Max(depth, sib.SDiverge);
                    }
                    if (rear > depth) continue;
                    if (inMouth == null || toEnd + rear < inMouth.Gap) inMouth = new Neighbor { Car = there.Value.Car, Gap = toEnd + rear };
                }
            }
            if (nextId < 0) return inMouth;
            Entry? first = FirstIn(nextId, self);
            if (first.HasValue)
            {
                var ahead = new Neighbor { Car = first.Value.Car, Gap = toEnd + first.Value.S - first.Value.Car.Len / 2 };
                return inMouth != null && inMouth.Gap < ahead.Gap ? inMouth : ahead;
            }
            if (inMouth != null) return inMouth;
            Lane next = Lanes[nextId];
            if (next.Kind != LaneKind.Connector || toEnd + next.Length > 160) return null;
            first = FirstIn(next.Next, self);
            if (!first.HasValue) return null;
            double gap = toEnd + next.Length + first.Value.S - first.Value.Car.Len / 2;
            return gap < 160 ? new Neighbor { Car = first.Value.Car, Gap = gap } : null;
        }

        /// <summary>The car furthest back in a lane, other than one given.</summary>
        private Entry? FirstIn(int laneId, Car self)
        {
            foreach (Entry e in laneCars[laneId]) if (e.Car != self) return e;
            return null;
        }

        private Neighbor FollowerIn(Lane t, double s, Car self)
        {
            var list = laneCars[t.Id];
            for (int i = list.Count - 1; i >= 0; i--)
            {
                Entry e = list[i];
                if (e.Car == self || e.S >= s) continue;
                double gap = s - self.Len / 2 - (e.S + e.Car.Len / 2);
                // A car that is already moving out of this lane will not be the one behind for long:
                // unless it is right on our tail, the one to worry about is whoever is behind it.
                if (e.Ghost && gap > 2) continue;
                return new Neighbor { Car = e.Car, Gap = gap };
            }
            // Nobody behind in this lane: look back up the road, through the junction it comes out of,
            // far enough to see a fast car that is still a few seconds away.
            Neighbor best = null;
            foreach (int p in t.Preds) LookBack(p, s - self.Len / 2, self, 2, ref best);
            return best;
        }

        /// <summary>The last car in a lane that leads to where we are, or failing that in the lanes that lead to it.</summary>
        private void LookBack(int laneId, double ahead, Car self, int further, ref Neighbor best)
        {
            Lane lane = Lanes[laneId];
            var list = laneCars[laneId];
            for (int i = list.Count - 1; i >= 0; i--)
            {
                Entry e = list[i];
                if (e.Car == self) continue;
                double gap = ahead + (lane.Length - e.S) - e.Car.Len / 2;
                if (best == null || gap < best.Gap) best = new Neighbor { Car = e.Car, Gap = gap };
                return;
            }
            if (further <= 0 || ahead + lane.Length > 160) return;
            foreach (int p in lane.Preds) LookBack(p, ahead + lane.Length, self, further - 1, ref best);
        }

        /// <summary>
        /// The quickest a lane change is made so as to be over by a stop line, seconds (for a car; a
        /// bigger vehicle takes its own multiple of it). A driver's own time is 2 to 3.6 s, which at
        /// 40 mph is 32 to 58 m of road, and a change may start 20 m from the line.
        /// </summary>
        private const double QuickLc = 1.5;
        /// <summary>The braking, m/s², a driver will use to have a lane change over by the stop line.</summary>
        private const double LcEase = 2.5;

        private static readonly int[] Sides = { -1, 1 };
        /// <summary>How long a driver waits behind someone slower for them to move over, before going round on the right. Seconds.</summary>
        private const double PassingPatience = 3;

        private void LaneChanges()
        {
            // Changing lanes rebuilds the per-lane lists but never adds or removes cars.
            for (int ci = 0; ci < Cars.Count; ci++)
            {
                Car car = Cars[ci];
                if (car.Crashed || car.ChangingLanes) continue;
                Lane lane = Lanes[car.Lane];
                if (lane.Kind != LaneKind.Road)
                {
                    car.WantSide = 0;
                    car.Urgency = 0;
                    continue;
                }
                if (Time < car.NextLcCheck || car.CrossLine != null || car.Mid) continue;
                car.NextLcCheck = Time + 0.4 * (1 - 0.5 * car.Drv.Weave);
                Derived d = DeriveFor(car);
                double half = car.Len / 2;
                double remaining = lane.Length - car.S - half;

                // Does the driver have to leave this lane?
                int need = 0;
                double urgency = 0;
                double insistOver = Math.Min(MandatoryDist, lane.Length * 0.8);
                if (lane.IsExit)
                {
                    // Running off the edge of the map: any lane will do.
                }
                else if (lane.Connectors == null)
                {
                    need = lane.MergeSide;
                    urgency = Geo.Clamp(1 - (remaining - 5) / insistOver, 0, 1);
                }
                else if (!lane.Allows(car.Turn) && !(car.Door >= 0 && NearsDoorAcross(car)))
                {
                    // (Not with its door coming up over the road first: the turn at the end is one it never comes to.)
                    double toSolid = remaining - NetworkBuilder.SolidLine;
                    need = lane.TurnSide[(int)car.Turn];
                    if (toSolid < 5 || need == 0)
                    {
                        // Too late, or no such lane: take what this one allows. A driver on the way to a door takes the best
                        // of that, which is never the way off the map while there is another.
                        Turn instead;
                        if (car.Door >= 0 && TurnToDoor(car, lane, out instead, true)) car.Turn = instead;
                        else car.Turn = PlannedConn(car, lane).Turn;
                        need = 0;
                    }
                    else urgency = Geo.Clamp(1 - toSolid / insistOver, 0, 1);
                }
                // Coming up to a door on the far side of the road: into the lane next to the middle to turn across from, and stay there.
                bool forDoor = false;
                if (need == 0 && car.Door >= 0 && NearsDoorAcross(car))
                {
                    forDoor = true;
                    // (From the lane next to the middle there is only a left-turn lane further left: into that if the door is one to wait there for.)
                    if (lane.Lefts.Count > 0 && (lane.Id != Doors[car.Door].Across || WaitsInBay(car)))
                    {
                        need = -1;
                        urgency = 0.7;
                    }
                }
                // And a block before that: the lane that leads on into the one it will turn across from, so that it comes
                // on to the door's road already in it (a block is often too short to get over in and still pull up).
                if (need == 0 && !forDoor && car.Door >= 0 && LeftTurns && !car.NoAcross && lane.Connectors != null && lane.Lefts.Count > 0
                    && Doors[car.Door].Across >= 0 && lane.Allows(car.Turn))
                {
                    Lane after = Lanes[PlannedConn(car, lane).Next], over = Lanes[Doors[car.Door].Across];
                    if (after.Id != over.Id && after.Road == over.Road && after.ApproachNode == over.ApproachNode && after.ApproachArm == over.ApproachArm && after.Slot > over.Slot)
                    {
                        need = -1;
                        urgency = 0.5;
                    }
                }
                // Stuck behind a wreck: any way round will do, even across a solid line or into a lane for a different turn.
                bool blocked = car.BlockedAhead;
                if (blocked)
                {
                    need = 0;
                    urgency = Math.Max(urgency, 0.8);
                }
                car.WantSide = urgency > 0.05 ? need : 0;
                car.Urgency = need != 0 ? urgency : 0;
                if (forDoor && need == 0) continue;

                if (!blocked && lane.Connectors != null && World.Nodes[lane.Node].Controlled && remaining < NetworkBuilder.SolidLine) continue;
                // Nobody changes lanes in the first few meters of a road, except out of a lane that ends: such a lane can
                // be shorter than that (a wide road becoming a narrow one over a short piece), and its cars were stuck in it.
                bool ending = lane.Connectors == null && !lane.IsExit;
                if (car.S < (ending ? Math.Min(12, lane.Length * 0.25) : 12)) continue;
                // Keeping right: is this driver holding up someone who would go faster? A camper never asks.
                bool free = need == 0 && !blocked, holdingUp = false, waiting = false;
                if (free && KeepRight && car.Drv.Camp <= 0 && lane.Rights.Count > 0)
                {
                    Neighbor behind = FollowerIn(lane, car.S, car);
                    holdingUp = behind != null && !behind.Car.Crashed && behind.Gap < Math.Max(12, behind.Car.V * 2.2) && behind.Car.V0 > car.V0 + 0.8;
                }
                // And is someone slower in this driver's way? The one in front is given a moment to move over
                // before this driver goes round on the right, which is the wrong side to pass on.
                if (free && KeepRight && lane.Rights.Count > 0)
                {
                    Neighbor ahead = LeaderIn(lane, car.S, car);
                    bool heldUp = ahead != null && !ahead.Car.Crashed && Lanes[ahead.Car.Lane].Kind == LaneKind.Road && ahead.Gap < Math.Max(12, car.V * 2.5) && ahead.Car.V0 < car.V0 - 0.8;
                    if (!heldUp) car.HeldUpSince = -1;
                    else if (car.HeldUpSince < 0) car.HeldUpSince = Time;
                    // Stuck behind somebody slow for a good while: the less patient lean on the horn, once in a long while.
                    else if (Noisy && Time >= car.NextHorn && car.Drv.Aggression > 0.45 && Time - car.HeldUpSince > 5 + 8 * (1 - car.Drv.Aggression))
                    {
                        Heard(NoiseKind.HornLong, car.X, car.Y);
                        car.NextHorn = Time + 25;
                    }
                    waiting = heldUp && Time - car.HeldUpSince < PassingPatience;
                }
                else car.HeldUpSince = -1;
                // Settle in before changing lanes: traffic is still arriving behind. But not in a lane that ends: one that
                // ends within those 60 m (a road that comes in wide and narrows at once) held its cars for good, and the
                // lane beside it stood still to let them in.
                if (lane.IsEntry && car.S < 60 && !ending) continue;
                if (Time < car.LcCooldownUntil && urgency < 0.5) continue;

                bool have = false;
                int bestSide = 0;
                Target bestTarget = default(Target);
                Neighbor bestFol = null;
                double bestScore = 0;
                foreach (int side in Sides)
                {
                    if (need != 0 && side != need && urgency > 0) continue;
                    if (waiting && side > 0) continue;
                    Target tgt;
                    if (!TargetLane(car, side, out tgt)) continue;
                    Lane t = tgt.Lane;
                    // Not where the move could not be finished by the stop line ahead. A lane change was carried on
                    // through the intersection, and a car a meter and more off its line there is where nobody waiting
                    // to turn across it expects it (twenty to fifty an hour in a town, at speed). A move the driver
                    // has to make may be made in a hurry, braking a little; one that is only for a better lane is not
                    // begun unless there is room for all of it at this speed.
                    if (!blocked && t.Connectors != null && World.Nodes[t.Node].Controlled)
                    {
                        double room = t.Length - tgt.S - half;
                        double quick = Math.Min(d.LcTime, QuickLc * car.Vehicle.LaneChange);
                        if (room < (side == need ? car.V * quick - 0.5 * LcEase * quick * quick + 1 : car.V * d.LcTime + 2)) continue;
                    }
                    // Not into the left-turn lane beside somebody who is coming along the middle of the road into it.
                    if (t.Slot < 0 && lane.Middle && midCars.Count > 0 && MiddleBusy(lane, car.S - 16, car.S + 25, car)) continue;
                    // Nor in beside somebody who is still pulling over out of that lane into the middle.
                    if (t.Middle && midCars.Count > 0 && PullingOver(t, tgt.S, half)) continue;
                    if (side == need)
                    {
                        // Moving over for a turn: the next lane must allow it or be on the way to one that does.
                        // (Not for a door on this very road: the turn at the end of it is one the car never comes to.)
                        if (!forDoor && lane.Connectors != null && (t.Connectors == null || !(t.Allows(car.Turn) || t.TurnSide[(int)car.Turn] == need))) continue;
                    }
                    else if (!blocked)
                    {
                        if (t.Connectors == null && !t.IsExit && t.Length - tgt.S < 220) continue; // don't hop into a lane that is about to end
                        if (t.Connectors != null && !t.Allows(car.Turn) && remaining < 170) continue;
                    }
                    Neighbor lead = LeaderIn(t, tgt.S, car);
                    Neighbor fol = FollowerIn(t, tgt.S, car);
                    // Room needed at each end: less when crawling, so stopped traffic can still zip together.
                    if (lead != null && lead.Gap < Math.Min(1.0, 0.4 + car.V * 0.3)) continue;
                    if (fol != null && fol.Gap < Math.Min(1.5, 0.4 + fol.Car.V * 0.5)) continue;

                    double v0 = car.V0;
                    double aNew = DriverModel.FreeAccel(car.V, v0, d);
                    if (lead != null) aNew = Math.Min(aNew, DriverModel.Idm(car.V, v0, lead.Gap, car.V - lead.Car.V, car.Drv.Headway, d));
                    double folCost = 0;
                    double aFol = 0;
                    if (fol != null && !fol.Car.Crashed)
                    {
                        Car f = fol.Car;
                        aFol = DriverModel.Idm(f.V, Math.Max(f.V0, 1), fol.Gap, f.V - car.V, f.Drv.Headway, DeriveFor(f));
                        // Slowing the car behind counts against the move, but not if it is already stopped.
                        folCost = f.V < 0.5 ? 0 : Math.Min(0, aFol - f.ANext);
                    }
                    // A car that is already stopped cannot be made to brake any harder.
                    double bSafe = d.BSafe + urgency * 2.5;
                    bool folStopped = fol != null && fol.Car.V < 0.5;
                    if ((!folStopped && aFol < -bSafe) || (car.V >= 0.5 && aNew < -bSafe)) continue;
                    double bias = (side == need ? 0.3 + urgency * 3 : 0) + 0.25 * car.Drv.Weave + (blocked ? 2.5 : 0);
                    // With no lane it has to be in, a driver leans toward the right, and strongly when someone faster is
                    // waiting behind. A camper leans the other way and will not be moved. Either only into a lane that goes their way.
                    if (free && (t.Connectors == null || t.Allows(car.Turn)))
                    {
                        if (car.Drv.Camp > 0) bias += (side < 0 ? 1.2 : -3) * car.Drv.Camp;
                        else if (KeepRight && side > 0) bias += holdingUp ? 0.7 : 0.12;
                    }
                    double score = aNew - car.ALead + car.Drv.Politeness * folCost + bias;
                    if (score > d.LcThreshold && (!have || score > bestScore))
                    {
                        have = true;
                        bestSide = side;
                        bestTarget = tgt;
                        bestFol = fol;
                        bestScore = score;
                    }
                }
                if (!have && DropBack && need != 0 && urgency > 0.25 && !blocked && lane.Connectors != null)
                {
                    // The lane this driver has to be in for the turn, and somebody is in the way there: ease off and
                    // come in behind them. (Drivers used to keep pace beside whoever it was for the whole block and
                    // then give the turn up, which near the edge of the map took them off it.)
                    Target beside;
                    if (TargetLane(car, need, out beside))
                    {
                        Neighbor ahead = LeaderIn(beside.Lane, beside.S, car), behind = FollowerIn(beside.Lane, beside.S, car);
                        Car inTheWay = ahead != null && ahead.Gap < 10 + car.V ? ahead.Car : behind != null && behind.Gap < 4 ? behind.Car : null;
                        // Two side by side who each want the other's lane must not both ease off: the one behind does, and
                        // the one in front keeps going. (Level with each other, the one with the lower number goes first.)
                        if (inTheWay != null && inTheWay.WantSide == -need)
                        {
                            bool level = ahead != null && inTheWay == ahead.Car && ahead.Gap < -car.Len / 2 - inTheWay.Len / 2 + 1;
                            if (inTheWay != (ahead != null ? ahead.Car : null) || (level && car.Id < inTheWay.Id)) inTheWay = null;
                        }
                        if (inTheWay != null && !inTheWay.Crashed)
                        {
                            car.TuckV = Math.Max(inTheWay.V - 2.5 - 4 * urgency, 2);
                            car.TuckUntil = Time + 0.6;
                        }
                    }
                }
                if (have)
                {
                    // Going round a wreck may mean giving up the turn that was planned.
                    Lane into = bestTarget.Lane;
                    if ((blocked || forDoor) && into.Connectors != null && !into.Allows(car.Turn)) car.Turn = Lanes[into.ConnectorFor(car.Turn)].Turn;
                    ChangeLane(car, bestSide, bestTarget, bestFol);
                }
            }
        }

        private void ChangeLane(Car car, int side, Target target, Neighbor fol)
        {
            Derived d = DeriveFor(car);
            Lane t = target.Lane;
            double s = target.S;
            car.GhostLane = car.Lane;
            car.LcOut = car.Lane;
            car.GhostOff = car.S - s;
            int laneWas = car.Lane;
            double sBefore = car.S;
            car.Lane = t.Id;
            car.S = s;
            if (gateLanes != null) CountAcross(car, laneWas, sBefore);
            car.PrevLane = -1;
            car.Lat = side < 0 ? target.D : -target.D;
            car.LcFrom = car.Lat;
            car.LcT = 0;
            car.LcDur = d.LcTime;
            // With a stop line coming up, the move is made as quickly as it takes to be over by the line, down to a hurried one.
            if (t.Connectors != null && World.Nodes[t.Node].Controlled)
            {
                double room = t.Length - s - car.Len / 2 - 1;
                double quick = Math.Min(d.LcTime, QuickLc * car.Vehicle.LaneChange);
                car.LcDur = Math.Max(quick, Math.Min(d.LcTime, room / Math.Max(car.V, 1)));
            }
            car.LcCooldownUntil = Time + d.LcCooldown;
            car.WantSide = 0;
            car.Urgency = 0;
            Neighbor lead = LeaderIn(t, s, car);
            for (int i = 0; i < ObsN; i++)
            {
                car.ObsGap[i] = lead != null ? (float)lead.Gap : 1e6f;
                if (lead != null) car.ObsV[i] = (float)lead.Car.V;
            }
            // Did that cut someone off?
            if (fol != null && !fol.Car.Crashed && fol.Car.V > 2)
            {
                Car f = fol.Car;
                double closing = f.V - car.V;
                double timeGap = fol.Gap / f.V;
                double ttc = closing > 0.1 ? fol.Gap / closing : double.PositiveInfinity;
                if ((timeGap < 0.9 || ttc < 3.5) && f.StartleAt == 0 && Time >= f.StartleUntil)
                {
                    f.StartleAt = Time + f.Drv.Reaction;
                }
            }
            BuildLists();
        }

        /// <summary>
        /// Make a car change lanes right now, safe or not. With a negative id, picks
        /// the pair of cars best lined up for a cut-off. Returns the car that cut in,
        /// or null if no car could.
        /// </summary>
        public Car ForceCutIn(int id = -1)
        {
            BuildLists();
            Car bestCar = null;
            int bestSide = 0;
            Target bestTarget = default(Target);
            Neighbor bestFol = null;
            double bestScore = 0;
            foreach (var car in Cars)
            {
                if (id >= 0 && car.Id != id) continue;
                if (car.Crashed || car.ChangingLanes || Lanes[car.Lane].Kind != LaneKind.Road) continue;
                foreach (int side in Sides)
                {
                    Target tgt;
                    if (!TargetLane(car, side, out tgt)) continue;
                    Neighbor lead = LeaderIn(tgt.Lane, tgt.S, car);
                    Neighbor fol = FollowerIn(tgt.Lane, tgt.S, car);
                    if (lead != null && lead.Gap < 0.5) continue;
                    if (fol != null && fol.Gap < 0.8) continue;
                    double score;
                    if (id >= 0) score = fol != null ? 1000 - fol.Gap : 0;
                    else if (fol != null && fol.Gap < 25 && fol.Car.V > 3) score = 1000 - fol.Gap;
                    else continue;
                    if (bestCar == null || score > bestScore)
                    {
                        bestCar = car;
                        bestSide = side;
                        bestTarget = tgt;
                        bestFol = fol;
                        bestScore = score;
                    }
                }
            }
            if (bestCar == null) return null;
            ChangeLane(bestCar, bestSide, bestTarget, bestFol);
            return bestCar;
        }

        // ---------------------------------------------------------------- moving

        private void Integrate()
        {
            bool removed = false;
            foreach (var car in Cars)
            {
                if (car.Crashed)
                {
                    if (AutoClear && Time >= car.CrashClearAt)
                    {
                        if (car.CrashMajor)
                        {
                            // Towed away.
                            car.Gone = true;
                            removed = true;
                        }
                        else
                        {
                            // A fender bender: the drivers have swapped details and move on.
                            car.Crashed = false;
                            car.CrashImmuneUntil = Time + 8;
                            car.State = CarState.Cruise;
                            UpdatePose(car);
                        }
                    }
                    continue;
                }
                if (car.CrossLine != null)
                {
                    // Coming out across the road: along its line, until it is in its lane.
                    double end = car.CrossSpeed > 0 ? car.CrossLineAt[car.CrossLineAt.Length - 1] : 0;
                    car.CrossAlong += car.CrossSpeed * Dt;
                    bool there = car.CrossSpeed > 0 ? car.CrossAlong >= end : car.CrossAlong <= end;
                    if (there) car.CrossAlong = end;
                    car.V = car.A = 0;
                    PathPose across = Driveways.PoseOn(car.CrossLine, car.CrossLineAt, car.CrossAlong);
                    car.X = across.X;
                    car.Y = across.Y;
                    car.H = across.H;
                    // Whichever lane on its own side of the road it is in just now, the traffic in that lane sees it in the way.
                    // (From the moment it sets out, while it is still on the lot's side of them: somebody pulling out of the next
                    // driveway into the lane it was about to cross met it there at walking pace.)
                    car.GhostLane = car.Ghost2Lane = -1;
                    if (!there && car.CrossFrom >= 0 && car.CrossFrom < Doors.Count && Doors[car.CrossFrom].Facing != null)
                    {
                        // The nearest of them, until it is nearer the middle of its own lane than any of theirs; and the next
                        // nearest as well, if some of the car is still in that. (A car is as long as a lane is wide and more: with
                        // only the nearest counted, its tail was still in one lane when it was counted in the next, and somebody
                        // pulled out of a driveway into it.) The left-turn lane beside its own lane, which it passes through last,
                        // is one of them.
                        Door fromDoor = Doors[car.CrossFrom];
                        double nearest = Math.Sqrt((car.X - car.Cx) * (car.X - car.Cx) + (car.Y - car.Cy) * (car.Y - car.Cy)), next = double.PositiveInfinity, was = 0;
                        for (int k = 0; k <= fromDoor.Facing.Length; k++)
                        {
                            int id = k < fromDoor.Facing.Length ? fromDoor.Facing[k] : fromDoor.Bay;
                            if (id < 0) continue;
                            Projection on = Lanes[id].Path.Project(car.X, car.Y);
                            if (on.S <= 0 || on.S >= Lanes[id].Length) continue;
                            // How far the car reaches across this lane's line, as it lies just now: half its length when it is square across, half its width when it is along.
                            double turned = car.H - Lanes[id].Path.At(on.S).H;
                            double reach = Math.Abs(Math.Sin(turned)) * car.Len / 2 + Math.Abs(Math.Cos(turned)) * car.Wid / 2 + World.LaneWidth / 2 - 0.3;
                            if (on.D < nearest)
                            {
                                if (car.GhostLane >= 0 && was > 0)
                                {
                                    car.Ghost2Lane = car.GhostLane;
                                    car.Ghost2Off = car.GhostOff;
                                    next = nearest;
                                }
                                nearest = on.D;
                                was = on.D < reach ? 1 : 0;
                                car.GhostLane = id;
                                car.GhostOff = on.S - car.S;
                            }
                            else if (on.D < next && on.D < reach)
                            {
                                next = on.D;
                                car.Ghost2Lane = id;
                                car.Ghost2Off = on.S - car.S;
                            }
                        }
                    }
                    if (there)
                    {
                        car.CrossLine = null;
                        car.CrossFrom = -1;
                        car.Ghost2Lane = -1;
                        UpdatePose(car);
                    }
                    continue;
                }
                car.A = car.ANext;
                if (Noisy && car.A < -5.5 && car.V > 7 && Time >= car.NextChirp)
                {
                    Heard(NoiseKind.Chirp, car.X, car.Y);
                    car.NextChirp = Time + 4;
                }
                car.V = Math.Max(0, car.V + car.A * Dt);
                if (!CrashesEnabled && car.Gap < 0.3 && car.V > car.LeadV)
                {
                    // Ran into the car ahead. With crashes off, just hold it there.
                    if (car.V - car.LeadV > 1.5 && Time >= car.NextBump)
                    {
                        Bumps++;
                        car.NextBump = Time + 3;
                    }
                    car.V = car.Gap < 0.05 ? Math.Min(car.V, car.LeadV * 0.8) : car.LeadV;
                }
                double sWas = car.S;
                car.S += car.V * Dt;
                if (gateLanes != null) CountPast(car, sWas);
                if (Lanes[car.Lane].Kind == LaneKind.Connector && car.V < 0.3) car.BoxWait += Dt;
                else if (car.V > 1 || Lanes[car.Lane].Kind != LaneKind.Connector) car.BoxWait = 0;

                double yaw = 0;
                if (car.ChangingLanes)
                {
                    car.LcT += Dt;
                    double f = Geo.Clamp(car.LcT / car.LcDur, 0, 1);
                    double before = car.Lat;
                    car.Lat = car.LcFrom * (1 - f * f * (3 - 2 * f));
                    yaw = Math.Atan2(-(car.Lat - before) / Dt, Math.Max(car.V, 3));
                    if (f >= 0.5) car.GhostLane = -1;
                    if (f >= 1) { car.Lat = 0; car.LcOut = -1; }
                    if (car.MidGoing && (f >= 1 || car.Lat > -1.0)) car.MidGoing = false;
                }
                else if (car.Mid)
                {
                    // Pulling over into the lane down the middle: a lane's width to the left, over the stretch it was given for it.
                    double f = Geo.Clamp((car.S - car.MidFrom) / car.MidSlide, 0, 1);
                    double before = car.Lat;
                    car.Lat = car.MidLat + (-NetworkBuilder.LaneW - car.MidLat) * f * f * (3 - 2 * f);
                    yaw = Math.Atan2(-(car.Lat - before) / Dt, Math.Max(car.V, 3));
                    if (f >= 0.8)
                    {
                        // Clear of its own lane. Where the middle has become a left-turn lane, it is in that lane's way.
                        car.GhostLane = -1;
                        if (car.MidBay >= 0 && car.S + car.Len / 2 > car.MidBayAt)
                        {
                            car.GhostLane = car.MidBay;
                            car.GhostOff = -car.MidBayAt;
                        }
                    }
                }

                Lane lane = Lanes[car.Lane];
                if (car.Door >= 0 && TurnsIn(car))
                {
                    removed = true;
                    continue;
                }
                while (car.S > lane.Length)
                {
                    int next = RouteNext(car, lane);
                    if (next < 0)
                    {
                        if (lane.IsExit)
                        {
                            // Drove off the edge of the map.
                            car.Gone = true;
                            Left++;
                            if (car.Dest >= 0 && lane.ApproachNode == car.Dest)
                            {
                                Arrived++;
                                TripSeconds += Time - car.Born;
                                TripIdeal += car.Ideal;
                            }
                            else if (car.Dest >= 0) Strays++;
                            removed = true;
                            break;
                        }
                        car.S = lane.Length;
                        car.V = 0;
                        break;
                    }
                    car.S -= lane.Length;
                    car.PrevLane = lane.Id;
                    car.Lane = next;
                    if (lane.Kind == LaneKind.Connector)
                    {
                        car.Junc = new JunctionMemo();
                        car.Turn = PickTurn(car, Lanes[next]);
                        if (World.Nodes[lane.Node].Controlled) Passes++; // bends don't count
                    }
                    lane = Lanes[next];
                }
                if (car.Drv.Swerve > 0)
                {
                    // Slow, uneven drift from side to side, fading out as the car stops.
                    car.WobblePhase += Dt * (0.9 + 0.5 * Math.Sin(car.Id * 1.7 + Time * 0.13));
                    double reach = 1.3 * car.Drv.Swerve * Math.Min(1, car.V / 4) * (lane.Kind == LaneKind.Connector ? 0.4 : 1);
                    double before = car.Wobble;
                    car.Wobble = reach * (0.65 * Math.Sin(car.WobblePhase) + 0.35 * Math.Sin(2.3 * car.WobblePhase + 1));
                    yaw += Math.Atan2(-(car.Wobble - before) / Dt, Math.Max(car.V, 3));
                }
                else car.Wobble = 0;
                UpdatePose(car);
                car.H += yaw;

                if (Tick % HistEvery == 0)
                {
                    car.HistV[car.HistIndex] = (float)car.V;
                    car.HistGap[car.HistIndex] = (float)Math.Min(car.Gap, 99);
                    car.HistA[car.HistIndex] = (float)car.A;
                    car.HistIndex = (car.HistIndex + 1) % HistN;
                    car.HistCount = Math.Min(car.HistCount + 1, HistN);
                }
            }
            if (removed) Cars.RemoveAll(c => c.Gone);
        }

        private void DetectCrashes()
        {
            if (!CrashesEnabled) return;
            int count = Cars.Count;
            if (count <= 48)
            {
                for (int i = 0; i < count; i++) for (int k = i + 1; k < count; k++) CrashPair(Cars[i], Cars[k]);
                return;
            }
            // With many vehicles, comparing every one with every other is most of the cost of a step (it grows with the
            // square of their number, and with 1,500 on the road was over half the step). Only two that are close can
            // touch, so each is compared with those in the squares of ground round its own, and with whoever it is
            // still tangled with from a crash, in the same order as before: the answers are exactly the same.
            double longest = 0;
            foreach (Car c in Cars) longest = Math.Max(longest, c.Len);
            double cell = longest + 1.5;
            foreach (List<int> used in crashCells.Values)
            {
                used.Clear();
                crashSpare.Push(used);
            }
            crashCells.Clear();
            Dictionary<int, int> indexOf = null;
            Dictionary<int, List<int>> tangledWith = null;
            for (int i = 0; i < count; i++)
            {
                Car c = Cars[i];
                long key = CellKey((int)Math.Floor(c.X / cell), (int)Math.Floor(c.Y / cell));
                List<int> list;
                if (!crashCells.TryGetValue(key, out list)) crashCells[key] = list = crashSpare.Count > 0 ? crashSpare.Pop() : new List<int>();
                list.Add(i);
                if (c.CrashPartner < 0) continue;
                if (indexOf == null)
                {
                    indexOf = new Dictionary<int, int>();
                    tangledWith = new Dictionary<int, List<int>>();
                    for (int k = 0; k < count; k++) indexOf[Cars[k].Id] = k;
                }
                List<int> others;
                if (!tangledWith.TryGetValue(c.CrashPartner, out others)) tangledWith[c.CrashPartner] = others = new List<int>();
                others.Add(i);
            }
            for (int i = 0; i < count; i++)
            {
                Car a = Cars[i];
                crashNear.Clear();
                int cx = (int)Math.Floor(a.X / cell), cy = (int)Math.Floor(a.Y / cell);
                for (int x = cx - 1; x <= cx + 1; x++)
                {
                    for (int y = cy - 1; y <= cy + 1; y++)
                    {
                        List<int> list;
                        if (!crashCells.TryGetValue(CellKey(x, y), out list)) continue;
                        foreach (int k in list) if (k > i) crashNear.Add(k);
                    }
                }
                if (indexOf != null)
                {
                    int partner;
                    if (a.CrashPartner >= 0 && indexOf.TryGetValue(a.CrashPartner, out partner) && partner > i) crashNear.Add(partner);
                    List<int> others;
                    if (tangledWith.TryGetValue(a.Id, out others)) foreach (int k in others) if (k > i) crashNear.Add(k);
                }
                if (crashNear.Count == 0) continue;
                if (crashNear.Count > 1) crashNear.Sort();
                int last = -1;
                foreach (int k in crashNear)
                {
                    if (k == last) continue;
                    last = k;
                    CrashPair(a, Cars[k]);
                }
            }
        }

        private readonly Dictionary<long, List<int>> crashCells = new Dictionary<long, List<int>>();
        private readonly Stack<List<int>> crashSpare = new Stack<List<int>>();
        private readonly List<int> crashNear = new List<int>();

        /// <summary>Have these two hit? If so it is a crash, unless they are still tangled from their last one.</summary>
        private void CrashPair(Car a, Car b)
        {
            if (a.Crashed && b.Crashed) return;
            if (Time < a.CrashImmuneUntil || Time < b.CrashImmuneUntil) return;
            // A car easing its way out of a locked intersection goes through the one in its way at walking pace: no crash.
            if (a.Squeezing || b.Squeezing) return;
            double dx = b.X - a.X;
            double dy = b.Y - a.Y;
            double reach = (a.Len + b.Len) / 2 + 1.5;
            bool partners = a.CrashPartner == b.Id || b.CrashPartner == a.Id;
            bool touching = dx * dx + dy * dy <= reach * reach && Math.Abs(a.Height - b.Height) <= 2.5 && BoxesOverlap(a, b);
            if (partners)
            {
                // Still tangled from the last crash: that is not a new one. Once apart, they can crash again.
                if (!touching)
                {
                    if (a.CrashPartner == b.Id) a.CrashPartner = -1;
                    if (b.CrashPartner == a.Id) b.CrashPartner = -1;
                }
                return;
            }
            if (touching) Collide(a, b);
        }

        /// <summary>Two vehicles have hit: work out what kind of crash it was and how bad, and stop them where they are.</summary>
        private void Collide(Car a, Car b)
        {
            double avx = a.V * Math.Cos(a.H), avy = a.V * Math.Sin(a.H);
            double bvx = b.V * Math.Cos(b.H), bvy = b.V * Math.Sin(b.H);
            double closing = Geo.Hypot(avx - bvx, avy - bvy);
            bool major = closing >= MajorCrashSpeed;

            // The angle between the two says what kind of crash it was.
            double between = Math.Abs(Math.Atan2(Math.Sin(a.H - b.H), Math.Cos(a.H - b.H)));
            CrashKind kind;
            if (between > 2.6) kind = CrashKind.HeadOn;
            else if (between > 0.5) kind = CrashKind.Broadside;
            else
            {
                // Going the same way: one behind the other, or side by side?
                double along = Math.Abs((b.X - a.X) * Math.Cos(a.H) + (b.Y - a.Y) * Math.Sin(a.H));
                kind = along > (a.Len + b.Len) / 2 - 1.5 ? CrashKind.RearEnd : CrashKind.Sideswipe;
            }

            // Hitting a wreck that is already there joins that crash: everything is cleared together.
            double wait = major ? TowAfter * (0.8 + 0.5 * Rng.Next()) : FenderBenderDelay * (0.8 + 0.5 * Rng.Next());
            double clearAt = Time + wait;
            if (a.Crashed) clearAt = Math.Max(clearAt, a.CrashClearAt);
            if (b.Crashed) clearAt = Math.Max(clearAt, b.CrashClearAt);
            bool wrecked = major || (a.Crashed && a.CrashMajor) || (b.Crashed && b.CrashMajor);
            // A hard hit knocks the vehicles askew.
            double knock = major ? Math.Min(0.6, closing / 25) : 0.05;
            MarkCrashed(a, wrecked, clearAt, (Rng.Next() - 0.5) * 2 * knock);
            MarkCrashed(b, wrecked, clearAt, (Rng.Next() - 0.5) * 2 * knock);

            a.CrashPartner = b.Id;
            b.CrashPartner = a.Id;
            Crashes++;
            var accident = new Accident { Time = Time, Kind = kind, Major = major, ClosingSpeed = closing, X = (a.X + b.X) / 2, Y = (a.Y + b.Y) / 2, A = a, B = b };
            Accidents.Add(accident);
            if (Accidents.Count > 50) Accidents.RemoveAt(0);
            if (OnAccident != null) OnAccident(accident);
        }

        private void MarkCrashed(Car c, bool major, double clearAt, double spin)
        {
            c.CrashMajor = c.CrashMajor && c.Crashed || major;
            c.CrashClearAt = clearAt;
            if (c.Crashed) return;
            c.Crashed = true;
            c.CrashedAt = Time;
            c.V = 0;
            c.A = 0;
            c.H += spin;
            c.State = CarState.Crash;
            c.Blinker = 0;
            c.GhostLane = -1;
            c.LcT = c.LcDur;
            c.Wobble = 0;
        }

        /// <summary>Separating-axis test on the two car rectangles, shrunk a little so a near miss is not a crash.</summary>
        /// <summary>One rigid piece of a vehicle, for telling whether two have touched: where it is, which way it lies, and half its length and width.</summary>
        private struct Box
        {
            public double X, Y, H, HalfLen, HalfWid;
        }

        private static readonly Box[] boxesA = new Box[2], boxesB = new Box[2];

        /// <summary>
        /// The pieces of a vehicle: one, or for a tractor and trailer two. A trailer is counted a
        /// little slimmer than it is: it cuts the inside of a corner, as a real one does, and
        /// other drivers are taken to leave it the room.
        /// </summary>
        private static int Boxes(Car c, Box[] into)
        {
            if (c.Vehicle.Trailer <= 0)
            {
                into[0] = new Box { X = c.X, Y = c.Y, H = c.H, HalfLen = c.Len / 2 - 0.15, HalfWid = c.Wid / 2 - 0.1 };
                return 1;
            }
            into[0] = new Box { X = c.CabX, Y = c.CabY, H = c.CabH, HalfLen = (c.Len - c.Vehicle.Trailer) / 2 - 0.15, HalfWid = c.Wid / 2 - 0.1 };
            into[1] = new Box { X = c.TowX, Y = c.TowY, H = c.TowH, HalfLen = c.Vehicle.Trailer / 2 - 0.3, HalfWid = c.Wid / 2 - 0.45 };
            return 2;
        }

        private static bool BoxesOverlap(Car a, Car b)
        {
            int na = Boxes(a, boxesA), nb = Boxes(b, boxesB);
            for (int i = 0; i < na; i++) for (int k = 0; k < nb; k++) if (Overlap(boxesA[i], boxesB[k])) return true;
            return false;
        }

        private static bool Overlap(Box a, Box b)
        {
            for (int n = 0; n < 4; n++)
            {
                double ang = (n < 2 ? a.H : b.H) + (n % 2 == 1 ? Math.PI / 2 : 0);
                double ax = Math.Cos(ang);
                double ay = Math.Sin(ang);
                double dist = Math.Abs((b.X - a.X) * ax + (b.Y - a.Y) * ay);
                if (dist > Extent(a, ax, ay) + Extent(b, ax, ay)) return false;
            }
            return true;
        }

        private static double Extent(Box c, double ax, double ay)
        {
            double fx = Math.Cos(c.H);
            double fy = Math.Sin(c.H);
            return c.HalfLen * Math.Abs(fx * ax + fy * ay) + c.HalfWid * Math.Abs(-fy * ax + fx * ay);
        }
    }
}
