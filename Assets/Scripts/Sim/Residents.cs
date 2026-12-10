using System;
using System.Collections.Generic;

namespace Traffic.Sim
{
    /// <summary>
    /// One place to park on a lot, and the ways to it and from it. A car comes in along In, from
    /// beside its lane at the lot's door, and stands at Stop. To leave it backs out: along In as
    /// far as BackTo, which leaves it beside the lane again; or, where it has somewhere to turn
    /// (a car park, an alley), along Back, and then drives out forwards along Leave. Lines are
    /// shared between the places of one lot where they are the same.
    /// </summary>
    public sealed class Berth
    {
        public Vec[] In;
        public double[] InAt;
        /// <summary>Where the last of the way is the place's own (a bay off an aisle that others share): In is followed as far as Off, and Tail from there.</summary>
        public Vec[] Tail;
        public double[] TailAt;
        public double Off;
        /// <summary>How far along the way in the car stands.</summary>
        public double Stop;
        /// <summary>Backing out along In: how far along it the car is beside the lane again, and where it waits, still off the road, for a gap in the traffic.</summary>
        public double BackTo, Hold;
        /// <summary>The line it backs along where it does not back along In: it stands at BackFrom along it and backs to its start, which leaves it facing the way out.</summary>
        public Vec[] Back;
        public double[] BackAt;
        public double BackFrom;
        /// <summary>The way out forwards: from LeaveFrom along it to its end beside the lane, waiting at LeaveHold for a gap.</summary>
        public Vec[] Leave;
        public double[] LeaveAt;
        public double LeaveFrom, LeaveHold;
        /// <summary>How far along the door's lane the car comes out on to the road.</summary>
        public double OutS;
    }

    /// <summary>A strip of pavement that is a lot's own: a driveway from the road to where its cars stand, or the way round to its car park.</summary>
    public sealed class Paving
    {
        public Vec[] Line;
        public double Half;
        /// <summary>The lane it runs out to, which its end is held back to the edge of: -1 if it does not reach the road.</summary>
        public int Lane = -1;
    }

    /// <summary>The place on a road where a lot's cars come out and go in: a lane, and how far along it.</summary>
    public sealed class Door
    {
        /// <summary>Which of World.Lots it serves, and that lot's zone.</summary>
        public int Lot;
        public ZoneKind Kind;
        public int Lane;
        public double S;
        public Vec At;
        /// <summary>The side of the lane the lot is on, as its traffic sees it: 1 on the right, -1 on the left.</summary>
        public int Side = 1;
        /// <summary>
        /// The places to park on the lot (see Driveways), the first to be taken first. Null for a
        /// lot with nowhere to stand in sight, whose cars come and go at the roadside.
        /// </summary>
        public Berth[] Berths;
        /// <summary>The lot's own pavement off the road, for drawing.</summary>
        public List<Paving> Strips = new List<Paving>();
        /// <summary>How far along the lane a car comes out on to the road where it has no place of its own.</summary>
        public double OutS;
        /// <summary>The lot is reached by an alley that others share.</summary>
        public bool ByAlley;
        /// <summary>The places are bays in a car park behind the building.</summary>
        public bool Bays;
        /// <summary>There is nowhere on the lot to stand: a car goes in out of sight where its one place is, as into a garage, and any number may.</summary>
        public bool Garage;

        public int Places => Berths == null ? 0 : Berths.Length;
    }

    public enum ResidentState
    {
        /// <summary>At home, with the car put away.</summary>
        Home,
        /// <summary>Driving to wherever it is going.</summary>
        Out,
        /// <summary>There, with the car parked.</summary>
        Away,
        /// <summary>Driving home.</summary>
        Back,
    }

    /// <summary>
    /// A car that belongs to a home. It leaves the house, drives to a business, stays a while and
    /// drives back, over and over. While it is parked at either end it costs nothing but this.
    /// </summary>
    public sealed class Resident
    {
        /// <summary>The door of its home, and of the place it is at or going to (-1 if none): both number Simulation.Doors.</summary>
        public int Home, Place = -1;
        public ResidentState State;
        /// <summary>When it next sets off, while it is parked.</summary>
        public double Until;
        /// <summary>The car on the road, while it is driving.</summary>
        public Car Car;
        /// <summary>When the drive it is on began, and how long that would take on empty roads.</summary>
        public double Began, Ideal;
        /// <summary>The number its car has on the road, the same every time it goes out, so that it is the same car to look at.</summary>
        public int Id;
        /// <summary>The parking place it has at home, which is kept for it, and the one it is in or making for where it is now. -1 for none: its car is then out of sight while parked.</summary>
        public int HomeSpot = -1, Spot = -1;
        /// <summary>It moved in when its home grew and has not finished a drive yet: until when it counts as new (0 once it has, or if it was there from the start).</summary>
        public double NewUntil;
        /// <summary>On the driveway: 1 rolling in to its place, -1 backing out (to the road, or on to the alley), 2 driving out forwards along the alley, 0 standing. And how far along that line it is.</summary>
        public int Roll;
        public double Along;
        /// <summary>It has somewhere to go and is on its way out to the road, or waiting beside it for a gap: the door it will drive to.</summary>
        public bool Leaving;
        /// <summary>On its way out it has seen its gap in the traffic and is pulling out on to the road.</summary>
        public bool Going;
        public int Next = -1;
        /// <summary>
        /// Off the map and turning round to come back in: the lane it will come in by (-1 while it is not), when, and what
        /// its car was (the driver, the door it is making for, when it set out).
        /// </summary>
        public int ComesBack = -1;
        public double ComesBackAt, SetOut;
        public DriverParams Driver;
        public int Toward = -1;
        /// <summary>Its car as it stands or rolls on the lot, for drawing, and where that is in Simulation.OffRoad (-1 while it is not there).</summary>
        public Car Standing;
        public int OffAt = -1;
    }

    /// <summary>
    /// Cars that live somewhere. The player asked for "cars that belong to certain parking lots
    /// or houses. So they leave the house, go to a business or some place, spend time there, and
    /// then return back to where they came from", and whether that is too much for the processor
    /// and memory: "let's try it on a small scale and measure it". Nothing here runs unless
    /// Settle is called, so traffic in every older test is as it was.
    /// </summary>
    public sealed partial class Simulation
    {
        /// <summary>Every lot a road serves has one: where its cars meet the road.</summary>
        public readonly List<Door> Doors = new List<Door>();
        public readonly List<Resident> Residents = new List<Resident>();
        /// <summary>
        /// The residents' cars that are off the road and in sight: parked on a lot, or rolling
        /// along its driveway. They are not traffic and nothing in the simulation looks at them;
        /// they are here to be drawn. Each has the number its owner's car has on the road.
        /// </summary>
        public readonly List<Car> OffRoad = new List<Car>();
        private readonly List<int> offOwner = new List<int>();
        /// <summary>For each door, the resident in each of its parking places, or -1.</summary>
        private int[][] placeTaken;
        /// <summary>How fast a car rolls in along a driveway, and backs out, m/s.</summary>
        private const double RollIn = 3.5, RollOut = 2.5;
        /// <summary>And along an alley, away from either end of the way, m/s (12 mph).</summary>
        private const double AlleySpeed = 5.5;
        /// <summary>
        /// The seconds a resident stays at home between drives, and stays out, each give or take half.
        /// With these about a quarter of the cars are on the road at once; much shorter and a small town of stop signs chokes.
        /// </summary>
        public double HomeStay = 240, AwayStay = 150;
        /// <summary>Nobody sets out while this is on: the cars stand on their lots, to be looked at (the lab, while the player is building).</summary>
        public bool StayHome;
        /// <summary>Drives finished at the door they were heading for; the seconds they took in all, and would have on empty roads.</summary>
        public int ResidentTrips;
        public double ResidentSeconds, ResidentIdeal;
        /// <summary>Drives that ended anywhere else: the car left the map, or was towed. Its owner is put back at home.</summary>
        public int ResidentsLost;
        /// <summary>How many residents are on the road just now.</summary>
        public int ResidentsOut;

        /// <summary>How fast a car is going as it turns in at a door, m/s (about 8 mph), and how far to the side of its lane it is then.</summary>
        private const double DoorSpeed = 3.5, DoorAside = Driveways.Aside;
        /// <summary>
        /// Homes build up while the traffic runs: off unless asked for (the lab asks, on the player's
        /// own map, while driving). The player asked for the zones to "build up even more, like the
        /// apartment buildings", and left the rule to be chosen. It is this: a home is given its
        /// next level (a house, then town houses, then flats: Lot.Level) once its people have made
        /// enough drives since the last time (GrowDrives, for each car it keeps) and those drives
        /// took no more than GrowWhenUnder times what they would on empty roads. So a town whose
        /// roads work grows, and brings more cars with it; a home on a jammed street stays as it
        /// is, and looks again when its recent drives are better. Shops and works grow as well,
        /// by the people who reach them (GrowVisits). OnGrowth is told the lot.
        /// </summary>
        public bool Growth;
        public Action<int> OnGrowth;
        /// <summary>How many homes have grown a level.</summary>
        public int Grown;
        /// <summary>
        /// (Not two: what a drive would take on empty roads counts no stops, and in a town of stop signs with nobody
        /// else about a drive already takes 2.1 times that. Measured, drives run at 2.1 to 2.7 times while the traffic
        /// flows and at 3.2 and up once it jams. It was three, and on a grid of stop signs carrying traffic from outside
        /// hardly anything grew; the player asked for it to be loosened "so more grows". At four, two to three times as
        /// many lots grow in such a town within the hour. At four and a half and at five some towns grow more still and
        /// others grow themselves into a jam and end with less, so it was left at four.)
        /// </summary>
        public double GrowWhenUnder = 4.0;
        /// <summary>The drives (one way) each of a home's cars has to have made before it grows from level 0, and from level 1: there and back once, then twice.</summary>
        public static readonly int[] GrowDrives = { 2, 4 };
        /// <summary>
        /// Shops and works build up too (the player asked for that next): a single shop, a cafe or
        /// a gas station, then a block of a few floors, then a tall one; a shed or a workshop,
        /// then works, then the ones with chimneys. What counts for a business is the people who
        /// reach it: it is given its next level once this many have turned in at its door since
        /// the last time, for each square its lot is across, and their drives there took no more
        /// than GrowWhenUnder times what they would on empty roads. A business that has grown
        /// draws more of the town's drives (twice as many at level 1 as at level 0, three times
        /// at level 2: PickPlace), so growing brings traffic to its street.
        /// </summary>
        public static readonly int[] GrowVisits = { 4, 8 };
        /// <summary>How many shops and works have grown a level.</summary>
        public int GrownBusinesses;
        /// <summary>
        /// Two brakes on homes growing, both because the cars a level brings come after it was
        /// judged. Judged street by street on drives already made, a town grew past what its roads
        /// carry: whole neighborhoods went up together on the strength of quiet streets, their cars
        /// arrived afterwards, and the queues those made went on building for twenty minutes more.
        /// (Measured at a limit of four with no traffic from outside: the last ten minutes of an
        /// hour ran at 3.6 to 5.5 times empty roads. The player asked for the lag to be fixed "so
        /// growth doesn't overshoot".)
        ///
        /// Growth goes in steps (GrowAtOnce): no home grows while the cars that are new in town,
        /// those that moved in with a level and have not yet finished a drive, would with its own
        /// come to more than this share of all the town's cars (or GrowLeast, in a very small
        /// town). The newcomers set off within two minutes instead of six, and a car counts as new
        /// for GrowSettle seconds at most, so one that cannot get anywhere does not hold the town
        /// up for ever. 0 or less is no limit, as it was.
        ///
        /// And the town as a whole is watched (GrowTownUnder): no home grows while the drives
        /// finished anywhere in town over the last few minutes (GrowTownSpan seconds, the latest
        /// weighing most: TownLately) average more than this share of GrowWhenUnder. It is under
        /// one because the queues are still building when the brake goes on: braked at 3.4 times,
        /// towns end the hour at about 4. 0 or less is no brake.
        ///
        /// Neither alone was enough: steps alone ended at 3.7 to 4.9, the brake alone at 3.5 to
        /// 5.4 (the first wave is up before it sees anything), the two together at 3.4 to 4.8
        /// over three runs of four towns, and mostly at or under 4. Shops and works are not held
        /// back by either, since they bring no cars. What it costs: a quiet town builds up a
        /// little more slowly and not always as far, and a town that traffic from outside
        /// already fills hardly grows any homes, where before it grew them and choked.
        /// </summary>
        public double GrowAtOnce = 0.15;
        public int GrowLeast = 4;
        public double GrowSettle = 600;
        public double GrowTownUnder = 0.85, GrowTownSpan = 300;
        /// <summary>
        /// What a lot's drives are judged on leans toward the latest: before each drive is counted the seconds so far
        /// (taken and on empty roads) are multiplied by this, so with 0.75 the last four or so carry the weight. 1 is
        /// every drive since it last grew counted alike, as it was.
        /// </summary>
        public double GrowRecent = 0.75;
        /// <summary>The residents that may still be new (Resident.NewUntil), in the order they moved in.</summary>
        private readonly List<int> fresh = new List<int>();
        private double townSeconds, townIdeal, townAt;
        /// <summary>How the town's drives of the last few minutes went: the time they took over the time they would have on empty roads (0 before there have been any).</summary>
        public double TownLately { get { return townIdeal > 1 ? townSeconds / townIdeal : 0; } }
        /// <summary>The highest level any shop or works has: while it is 0, a place to go is picked as it always was.</summary>
        private int busiest;
        /// <summary>
        /// For each door, its cars, and since it last grew or last looked: the drives counted for it (a home's own
        /// cars' drives, both ways; at a business the drives that ended there), the seconds those took, and would have on empty roads.
        /// </summary>
        private int[] homeCars, homeDrives;
        private double[] homeSeconds, homeIdeal;

        /// <summary>
        /// Give every lot a door on the road that serves it, and every home its cars: each then
        /// drives out and back for as long as the simulation runs. A lot no road lane comes near
        /// enough to (or only a highway, a bridge or a tunnel) gets no door and keeps no cars.
        /// </summary>
        public void Settle(double carsPerHome = 1)
        {
            Doors.Clear();
            Residents.Clear();
            OffRoad.Clear();
            offOwner.Clear();
            if (World.Lots.Count == 0) return;
            DropBack = true;
            // The doors and driveways belong to the roads and the lots, not to this run of the traffic: found once and kept with the world.
            if (World.Doors == null) World.Doors = Driveways.Find(World);
            Doors.AddRange(World.Doors);
            placeTaken = new int[Doors.Count][];
            for (int i = 0; i < Doors.Count; i++)
            {
                placeTaken[i] = new int[Doors[i].Places];
                for (int k = 0; k < placeTaken[i].Length; k++) placeTaken[i][k] = -1;
            }
            homeCars = new int[Doors.Count];
            homeDrives = new int[Doors.Count];
            homeSeconds = new double[Doors.Count];
            homeIdeal = new double[Doors.Count];
            busiest = 0;
            townSeconds = townIdeal = townAt = 0;
            fresh.Clear();
            for (int i = 0; i < Doors.Count; i++)
            {
                Lot lot = World.Lots[Doors[i].Lot];
                if (lot.Kind != ZoneKind.Residential)
                {
                    busiest = Math.Max(busiest, lot.Level);
                    continue;
                }
                int cars = (int)Math.Round(Driveways.Cars(lot) * carsPerHome);
                MoveIn(i, Math.Max(cars, carsPerHome > 0 ? 1 : 0));
            }
        }

        /// <summary>
        /// Give a home more cars, each standing in a place of its own where there is one. Those that come with a level
        /// (grown) are new in town until they have finished a drive, and set off sooner than the ones there from the start.
        /// </summary>
        private void MoveIn(int door, int cars, bool grown = false)
        {
            for (int k = 0; k < cars; k++)
            {
                // They do not all leave at once.
                var r = new Resident { Home = door, Id = nextId++, Until = Time + Rng.Next() * HomeStay * (grown && GrowAtOnce > 0 ? 0.5 : 1.5) };
                if (grown && GrowAtOnce > 0)
                {
                    r.NewUntil = Time + GrowSettle;
                    fresh.Add(Residents.Count);
                }
                r.HomeSpot = FreePlace(door);
                if (r.HomeSpot >= 0 && !Doors[door].Garage) placeTaken[door][r.HomeSpot] = Residents.Count;
                Residents.Add(r);
                homeCars[door]++;
                Park(Residents.Count - 1, door, r.HomeSpot, true);
            }
        }

        /// <summary>The first parking place at a door that is in use and that nobody has, or -1. A garage always has room.</summary>
        private int FreePlace(int door)
        {
            if (Doors[door].Garage) return 0;
            int[] taken = placeTaken[door];
            int open = Driveways.Open(World.Lots[Doors[door].Lot], Doors[door]);
            for (int k = 0; k < open; k++) if (taken[k] < 0) return k;
            return -1;
        }

        /// <summary>Count a finished drive for a door, the latest weighing most (GrowRecent).</summary>
        private void Count(int door, Resident r)
        {
            homeDrives[door]++;
            homeSeconds[door] = homeSeconds[door] * GrowRecent + Time - r.Began;
            homeIdeal[door] = homeIdeal[door] * GrowRecent + r.Ideal;
        }

        /// <summary>How many cars are new in town: moved in with a level, and not yet through a first drive (or given up on, after GrowSettle).</summary>
        public int Newcomers()
        {
            for (int k = fresh.Count - 1; k >= 0; k--)
            {
                Resident r = Residents[fresh[k]];
                if (r.NewUntil <= 0 || Time > r.NewUntil)
                {
                    r.NewUntil = 0;
                    fresh.RemoveAt(k);
                }
            }
            return fresh.Count;
        }

        /// <summary>
        /// A resident has finished a drive, at this door: count it for its home, and for the business if that is where
        /// it has come. Then see whether the place it has reached grows: its home, when it is home again, or the business.
        /// </summary>
        private void Drove(Resident r, int at, bool home)
        {
            // It has been out on the roads: no longer new in town.
            r.NewUntil = 0;
            double fade = Math.Exp(-(Time - townAt) / Math.Max(GrowTownSpan, 1));
            townAt = Time;
            townSeconds = townSeconds * fade + Time - r.Began;
            townIdeal = townIdeal * fade + r.Ideal;
            Count(r.Home, r);
            int door = home ? r.Home : at;
            if (!home)
            {
                if (door < 0 || door >= Doors.Count || door == r.Home) return;
                Count(door, r);
            }
            if (!Growth) return;
            Lot lot = World.Lots[Doors[door].Lot];
            if (lot.Level >= Footprints.Highest(lot.Kind, lot.Size) || lot.Level >= GrowDrives.Length) return;
            int needed = home ? GrowDrives[lot.Level] * homeCars[door] : GrowVisits[lot.Level] * Math.Max(1, Math.Min(lot.Size, 3));
            if (homeDrives[door] < needed) return;
            if (home)
            {
                // Not while the town is still taking in the cars the last homes to grow brought, nor while its drives as a whole
                // are being held up: it is looked at again the next time one of its people comes home.
                lot.Level++;
                int bring = Driveways.Cars(lot) - homeCars[door];
                lot.Level--;
                if (bring > 0 && GrowAtOnce > 0 && Newcomers() + bring > Math.Max(GrowLeast, GrowAtOnce * Residents.Count)) return;
                if (bring > 0 && GrowTownUnder > 0 && TownLately > GrowTownUnder * GrowWhenUnder) return;
            }
            if (homeSeconds[door] > GrowWhenUnder * Math.Max(homeIdeal[door], 1))
            {
                // The people who come and go here have been held up. Half of that is forgotten, so that what counts is how they get about from now on.
                homeDrives[door] /= 2;
                homeSeconds[door] /= 2;
                homeIdeal[door] /= 2;
                return;
            }
            lot.Level++;
            homeDrives[door] = 0;
            homeSeconds[door] = homeIdeal[door] = 0;
            if (home)
            {
                Grown++;
                // The people who move in bring their cars.
                MoveIn(door, Driveways.Cars(lot) - homeCars[door], true);
            }
            else
            {
                GrownBusinesses++;
                busiest = Math.Max(busiest, lot.Level);
            }
            if (OnGrowth != null) OnGrowth(Doors[door].Lot);
        }

        /// <summary>
        /// Put a resident's car on a lot's driveway, in sight: standing in its place at once, or at
        /// the roadside about to roll in to it. With no place there (-1), the car is out of sight.
        /// </summary>
        private void Park(int index, int door, int place, bool atOnce)
        {
            Resident r = Residents[index];
            r.Spot = place;
            r.Roll = 0;
            if (place < 0)
            {
                Hide(index);
                return;
            }
            if (r.Standing == null)
            {
                VehicleSpec spec = VehicleSpec.Of(VehicleKind.Car);
                r.Standing = new Car { Id = r.Id, Vehicle = spec, Len = spec.Len, Wid = spec.Wid, Color = spec.Colors[r.Id % spec.Colors.Length], Drv = DriverParams.Normal, Lane = -1, Resident = index };
            }
            r.Along = atOnce ? Doors[door].Berths[place].Stop : 0;
            r.Roll = atOnce ? 0 : 1;
            Stand(r, Doors[door]);
            // In a garage it is out of sight once it is in.
            if (atOnce && Doors[door].Garage) Hide(index);
            else Show(index);
        }

        private void Show(int index)
        {
            Resident r = Residents[index];
            if (r.OffAt >= 0) return;
            r.OffAt = OffRoad.Count;
            OffRoad.Add(r.Standing);
            offOwner.Add(index);
        }

        /// <summary>Set a car where its owner has got to: along the driveway, or the line it backs out by, or the alley it leaves by.</summary>
        private static void Stand(Resident r, Door door)
        {
            Berth b = door.Berths[r.Spot];
            PathPose p = r.Roll == 2 ? Driveways.PoseOn(b.Leave, b.LeaveAt, r.Along)
                : r.Roll < 0 && b.Back != null ? Driveways.PoseOn(b.Back, b.BackAt, r.Along)
                : Driveways.PoseIn(b, r.Along);
            Car c = r.Standing;
            c.X = c.Cx = p.X;
            c.Y = c.Cy = p.Y;
            c.H = p.H;
            c.Parked = r.Roll == 0 && !r.Leaving;
            c.V = r.Roll > 0 ? RollIn : r.Roll < 0 ? RollOut : 0;
        }

        /// <summary>How fast a car goes forwards along a way of a given length, at a place along it: quicker along an alley, away from the ends.</summary>
        private static double RollSpeed(Door door, double along, double length)
        {
            return door.ByAlley && along > 8 && length - along > 12 ? AlleySpeed : RollIn;
        }

        /// <summary>How long a car takes over the last of its way out on to the road once it has seen its gap, seconds: the gap has to last that long.</summary>
        private const double PullOut = 3;

        /// <summary>Take a resident's car out of sight: it is on the road, or parked where there is no place to show it.</summary>
        private void Hide(int index)
        {
            Resident r = Residents[index];
            if (r.OffAt < 0) return;
            int last = OffRoad.Count - 1, at = r.OffAt;
            OffRoad[at] = OffRoad[last];
            offOwner[at] = offOwner[last];
            Residents[offOwner[at]].OffAt = at;
            OffRoad.RemoveAt(last);
            offOwner.RemoveAt(last);
            r.OffAt = -1;
        }

        private static long CellKey(int x, int y)
        {
            return ((long)x << 32) ^ (uint)y;
        }

        /// <summary>Send the residents whose time has come out on to the road, and bring home the ones whose car is gone.</summary>
        private void Commute()
        {
            if (Residents.Count == 0) return;
            int onRoad = 0, tables = Routes.LaneTables;
            byLaneBuilt = false;
            for (int i = 0; i < Residents.Count; i++)
            {
                Resident r = Residents[i];
                if (r.State == ResidentState.Out || r.State == ResidentState.Back)
                {
                    if (r.ComesBack >= 0)
                    {
                        // Turning round off the map.
                        onRoad++;
                        ComeBack(i, r);
                        continue;
                    }
                    if (!r.Car.Gone)
                    {
                        onRoad++;
                        continue;
                    }
                    // Off the map by a road that the way to its door comes back in by: it turns round out of sight. A lot
                    // beside a road that runs off the map can only be left that way, or only reached that way: in one town
                    // that was drawn, 56 homes of 74 and 54 businesses of 146 had no drive there and back without it.
                    Lane last = Lanes[r.Car.Lane];
                    int back = !r.Car.Crashed && last.IsExit && r.Car.Door >= 0 ? Routes.TurnBack[last.Id] : -1;
                    if (back >= 0 && !double.IsInfinity(Routes.CostToLane(Doors[r.Car.Door].Lane)[back]))
                    {
                        r.ComesBack = back;
                        r.ComesBackAt = Time + Routes.TurnBackSeconds;
                        r.Driver = r.Car.Drv;
                        r.Toward = r.Car.Door;
                        r.SetOut = r.Car.Born;
                        r.Car = null;
                        TurnedBack++;
                        onRoad++;
                        continue;
                    }
                    // Its car left the road somewhere other than its door: off the map by a wrong turn, or on a tow truck.
                    ResidentsLost++;
                    r.Car = null;
                    r.State = ResidentState.Home;
                    r.Place = -1;
                    r.Until = Time + HomeStay * (0.5 + Rng.Next());
                    Park(i, r.Home, r.HomeSpot, true);
                    continue;
                }
                bool leaving = r.State == ResidentState.Home;
                Door from = Doors[leaving ? r.Home : r.Place];
                // Rolling in along the driveway to its place.
                if (r.Roll == 1)
                {
                    double stop = from.Berths[r.Spot].Stop;
                    r.Along += RollSpeed(from, r.Along, stop) * Dt;
                    if (r.Along >= stop)
                    {
                        r.Along = stop;
                        r.Roll = 0;
                    }
                    Stand(r, from);
                    if (r.Roll == 0 && from.Garage) Hide(i);
                    // It does not set off again until it has got there.
                    if (r.Roll != 0) continue;
                }
                if (!r.Leaving)
                {
                    if (StayHome || Time < r.Until) continue;
                    // Working out the way to a door for the first time takes a fraction of a millisecond, and at the start
                    // everybody wants one at once: no more than a few in any one step, and the rest set off a moment later.
                    if (Routes.LaneTables - tables >= TablesAStep)
                    {
                        r.Until = Time + Dt;
                        continue;
                    }
                    int to = leaving ? PickPlace(from) : r.Home;
                    if (to < 0)
                    {
                        // Nowhere to go that it can get to: look again when the roads may have changed.
                        r.Until = Time + 20;
                        continue;
                    }
                    r.Next = to;
                    r.Leaving = true;
                    r.Going = false;
                    if (r.Spot >= 0)
                    {
                        // Back out the way it came in, or out to where it can turn. A place at a business is free for the next to come; one at home is kept.
                        Berth out_ = from.Berths[r.Spot];
                        r.Roll = -1;
                        r.Along = out_.Back != null ? out_.BackFrom : out_.Stop;
                        if (!leaving && !from.Garage) placeTaken[r.Place][r.Spot] = -1;
                        Show(i);
                    }
                }
                Berth berth = r.Spot >= 0 ? from.Berths[r.Spot] : null;
                double outS = berth != null ? berth.OutS : from.OutS;
                if (r.Roll < 0)
                {
                    double to = berth.Back != null ? 0 : berth.BackTo, next = r.Along - RollOut * Dt;
                    // The last of the way is out on to the road, backwards: it waits off the road until there is a gap for that.
                    if (berth.Back == null && !r.Going && next < berth.Hold && r.Along >= berth.Hold - 1e-9)
                    {
                        if (Time < r.Until) continue;
                        if (Cars.Count >= MaxCars || !DoorClear(from, outS, PullOut))
                        {
                            r.Along = berth.Hold;
                            r.Standing.V = 0;
                            r.Until = Time + 0.5;
                            continue;
                        }
                        r.Going = true;
                    }
                    r.Along = next;
                    if (r.Along <= to)
                    {
                        r.Along = to;
                        // Where it can turn, it is now facing the way out: forwards from here. Otherwise it is beside the road.
                        r.Roll = berth.Back != null ? 2 : 0;
                        if (r.Roll == 2)
                        {
                            r.Along = berth.LeaveFrom;
                            Stand(r, from);
                            continue;
                        }
                    }
                    Stand(r, from);
                    if (r.Roll < 0) continue;
                    r.Standing.V = 0;
                    r.Until = Time;
                }
                if (r.Roll == 2)
                {
                    double length = berth.LeaveAt[berth.LeaveAt.Length - 1], next = r.Along + RollSpeed(from, r.Along, length) * Dt;
                    // It waits short of the road for a gap, and then turns out into it.
                    if (!r.Going && next > berth.LeaveHold && r.Along <= berth.LeaveHold + 1e-9)
                    {
                        if (Time < r.Until) continue;
                        if (Cars.Count >= MaxCars || !DoorClear(from, outS, PullOut))
                        {
                            r.Along = berth.LeaveHold;
                            r.Standing.V = 0;
                            r.Until = Time + 0.5;
                            continue;
                        }
                        r.Going = true;
                    }
                    r.Along = next;
                    if (r.Along >= length)
                    {
                        r.Along = length;
                        Stand(r, from);
                        r.Roll = 0;
                        r.Standing.V = 0;
                        r.Until = Time;
                    }
                    else
                    {
                        Stand(r, from);
                        continue;
                    }
                }
                // Beside the road: wait for a gap.
                if (Time < r.Until) continue;
                if (Cars.Count >= MaxCars || !DoorClear(from, outS, 0))
                {
                    r.Until = Time + 0.5;
                    continue;
                }
                Car car = AddCar(from.Lane, outS, 0, Vary(ArrivalDriver ?? DriverParams.Normal, ArrivalVariation), null, VehicleKind.Car, r.Id);
                // It comes out from beside the road and into its lane, as a car changing lanes comes over.
                car.Lat = car.LcFrom = from.Side * DoorAside;
                car.LcT = 0;
                car.LcDur = 2.5;
                car.Resident = i;
                car.Door = r.Next;
                car.Born = Time;
                car.Turn = PickTurn(car, Lanes[car.Lane]);
                UpdatePose(car);
                byLane[from.Lane].Add(car);
                Hide(i);
                r.Car = car;
                r.Spot = -1;
                r.Leaving = false;
                r.Going = false;
                r.Place = leaving ? r.Next : r.Place;
                r.Began = Time;
                r.Ideal = DriveTime(from, Doors[r.Next]);
                r.State = leaving ? ResidentState.Out : ResidentState.Back;
                onRoad++;
            }
            ResidentsOut = onRoad;
        }

        /// <summary>How many times a resident has gone off the map to turn round and come back in.</summary>
        public int TurnedBack;

        /// <summary>Bring a resident who went off the map to turn round back in, once the time is up and there is room at the edge.</summary>
        private void ComeBack(int index, Resident r)
        {
            if (Time < r.ComesBackAt) return;
            Lane lane = Lanes[r.ComesBack];
            double length = VehicleSpec.Of(VehicleKind.Car).Len;
            Car ahead = null;
            foreach (Car c in Cars)
            {
                if (c.Lane == lane.Id && (ahead == null || c.S < ahead.S)) ahead = c;
            }
            if (Cars.Count >= MaxCars || (ahead != null && ahead.S - ahead.Len / 2 < length + 8)) return;
            double speed = lane.SpeedLimit * 0.9;
            if (lane.Length < 45) speed = Math.Min(speed, Math.Sqrt(2 * 2.0 * Math.Max(lane.Length - length - 3, 1)));
            if (ahead != null) speed = Math.Min(speed, ahead.V * 0.8 + Math.Sqrt(2 * 1.5 * Math.Max(ahead.S - ahead.Len / 2 - length - 7, 0)));
            Car car = AddCar(lane.Id, length / 2 + 0.5, speed, r.Driver, null, VehicleKind.Car, r.Id);
            car.Resident = index;
            car.Door = r.Toward;
            car.Born = r.SetOut;
            car.Turn = PickTurn(car, lane);
            UpdatePose(car);
            r.Car = car;
            r.ComesBack = -1;
        }

        /// <summary>Somewhere for a resident to go from a door: a shop or a place of work that can be driven to, and back from. -1 if there is none.</summary>
        private int PickPlace(Door from)
        {
            // A few tries at random are enough: most places can be reached, and working out every way to every door for nothing would not be.
            // (Twice as many once some business has grown, since the smaller ones are then passed over some of the time.)
            for (int tries = 0; tries < (busiest > 0 ? 12 : 6); tries++)
            {
                int pick = (int)(Rng.Next() * Doors.Count);
                if (pick >= Doors.Count) pick = Doors.Count - 1;
                Door to = Doors[pick];
                if (to.Kind != ZoneKind.Commercial && to.Kind != ZoneKind.Industrial) continue;
                // A business that has grown draws more: one at level 2 three times what one at level 0 does. (No dice are thrown for this until one has grown.)
                int level = World.Lots[to.Lot].Level;
                if (level < busiest && Rng.Next() * (1 + busiest) >= 1 + level) continue;
                if (double.IsInfinity(DriveTime(from, to)) || double.IsInfinity(DriveTime(to, from))) continue;
                return pick;
            }
            return -1;
        }

        /// <summary>The seconds from one door to another on empty roads. Infinity if there is no way.</summary>
        public double DriveTime(Door from, Door to)
        {
            Lane a = Lanes[from.Lane], b = Lanes[to.Lane];
            if (from.Lane == to.Lane && to.S > from.OutS) return (to.S - from.OutS) / Math.Max(a.SpeedLimit, 1);
            // To the end of its own lane, by the best turn there to the start of the other's, and along that to the door.
            double[] cost = Routes.CostToLane(to.Lane);
            double onward = double.PositiveInfinity;
            if (a.Connectors != null)
            {
                foreach (int c in a.Connectors)
                {
                    if (c < 0) continue;
                    Lane conn = Lanes[c];
                    onward = Math.Min(onward, conn.Length / Math.Max(conn.SpeedLimit, 1) + cost[conn.Next]);
                }
            }
            // Off the map and back in by the same road, where that is the only way on.
            else if (Routes.TurnBack[a.Id] >= 0) onward = Routes.TurnBackSeconds + cost[Routes.TurnBack[a.Id]];
            return (a.Length - from.OutS) / Math.Max(a.SpeedLimit, 1) + onward + to.S / Math.Max(b.SpeedLimit, 1);
        }

        /// <summary>How many new ways to a door are worked out in one step at most.</summary>
        private const int TablesAStep = 4;
        /// <summary>
        /// For the step in hand, the cars in each lane, about to come into it from a junction, or
        /// still half in it while changing out of it: made the first time a resident wants to
        /// pull out, so that each need only look at its own lane and not at every car on the map.
        /// </summary>
        private List<Car>[] byLane;
        private bool byLaneBuilt;
        private readonly List<int> byLaneUsed = new List<int>();

        private void SortByLane()
        {
            if (byLane == null)
            {
                byLane = new List<Car>[Lanes.Count];
                for (int i = 0; i < byLane.Length; i++) byLane[i] = new List<Car>();
            }
            foreach (int id in byLaneUsed) byLane[id].Clear();
            byLaneUsed.Clear();
            foreach (Car c in Cars)
            {
                Lane on = Lanes[c.Lane];
                int into = on.Kind == LaneKind.Connector ? on.Next : c.Lane;
                byLane[into].Add(c);
                byLaneUsed.Add(into);
                if (c.GhostLane >= 0 && c.GhostLane != into)
                {
                    byLane[c.GhostLane].Add(c);
                    byLaneUsed.Add(c.GhostLane);
                }
            }
            byLaneBuilt = true;
        }

        /// <summary>Whether a car can pull out at a door without anyone having to brake hard for it.</summary>
        private bool DoorClear(Door door, double s, double wait)
        {
            if (!byLaneBuilt) SortByLane();
            byLaneUsed.Add(door.Lane);
            foreach (Car c in byLane[door.Lane])
            {
                double at;
                if (c.Lane == door.Lane || c.GhostLane == door.Lane) at = c.S;
                else
                {
                    // Someone still in the junction behind, about to come into this lane.
                    Lane on = Lanes[c.Lane];
                    if (on.Kind != LaneKind.Connector || on.Next != door.Lane) continue;
                    at = c.S - on.Length;
                }
                double behind = s - at;
                if (behind < 0 ? -behind < c.Len / 2 + 9 : behind < c.Len / 2 + 10 + c.V * (3 + wait) + c.V * c.V / 6) return false;
            }
            return true;
        }

        /// <summary>
        /// How far a car has still to go to the door it is heading for, once it is on that door's
        /// side of that door's road: less than nothing when it has passed it. NaN anywhere else.
        /// </summary>
        private double ToDoor(Car car)
        {
            Door door = Doors[car.Door];
            if (car.Lane == door.Lane) return door.S - car.S;
            Lane lane = Lanes[car.Lane], doors = Lanes[door.Lane];
            if (lane.Kind != LaneKind.Road || lane.ApproachNode != doors.ApproachNode || lane.ApproachArm != doors.ApproachArm) return double.NaN;
            // In another lane of the same road: judged from where the door is on the ground.
            double dx = door.At.X - car.Cx, dy = door.At.Y - car.Cy;
            if (dx * dx + dy * dy > 90 * 90) return double.NaN;
            PathPose p = lane.Path.At(car.S);
            double along = dx * Math.Cos(p.H) + dy * Math.Sin(p.H), across = Math.Abs(-dx * Math.Sin(p.H) + dy * Math.Cos(p.H));
            return across < 12 ? along : double.NaN;
        }

        /// <summary>The speed a driver wants with a door coming up: slow enough to turn in when it gets there.</summary>
        private double SlowForDoor(Car car, Derived d, double v0)
        {
            double to = ToDoor(car);
            if (double.IsNaN(to))
            {
                car.DoorAhead = false;
                return v0;
            }
            if (to > 2) car.DoorAhead = true;
            if (!car.DoorAhead || to < 0) return v0;
            return Math.Min(v0, Math.Sqrt(DoorSpeed * DoorSpeed + 2 * d.B * 0.6 * to));
        }

        /// <summary>
        /// Whether a car has reached the door it was heading for, and if so put it away. A car that
        /// set out from further along the same road than its door has to come round to it first.
        /// </summary>
        private bool TurnsIn(Car car)
        {
            double to = ToDoor(car);
            if (double.IsNaN(to) || !car.DoorAhead) return false;
            Door door = Doors[car.Door];
            if (to > 0.5)
            {
                // The last few meters it moves over toward the side the door is on.
                if (car.Lane == door.Lane && to < 9 && !car.ChangingLanes)
                {
                    double f = 1 - to / 9;
                    car.Lat = door.Side * DoorAside * f * f;
                }
                return false;
            }
            car.Gone = true;
            if (car.Resident < 0 || car.Resident >= Residents.Count) return true;
            Resident r = Residents[car.Resident];
            if (r.Car != car) return true;
            ResidentTrips++;
            ResidentSeconds += Time - r.Began;
            ResidentIdeal += r.Ideal;
            r.Car = null;
            int at = car.Door, place;
            Drove(r, at, r.State == ResidentState.Back);
            if (r.State == ResidentState.Out)
            {
                r.State = ResidentState.Away;
                r.Until = Time + AwayStay * (0.5 + Rng.Next());
                // A place on the driveway there, if one is free; otherwise the car is out of sight until it leaves.
                place = FreePlace(at);
                if (place >= 0 && !Doors[at].Garage) placeTaken[at][place] = car.Resident;
            }
            else
            {
                r.State = ResidentState.Home;
                r.Place = -1;
                r.Until = Time + HomeStay * (0.5 + Rng.Next());
                place = r.HomeSpot;
            }
            Park(car.Resident, at, place, false);
            return true;
        }
    }
}
