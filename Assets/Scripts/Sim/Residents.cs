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
        /// <summary>How far along In the turn off the road ends, and the way runs square into the lot.</summary>
        public double Turned;
        /// <summary>
        /// The way in from the other side of the road (Door.Across): out of that lane at CrossS
        /// along it, round to the left across the lanes that come the other way, and square in to
        /// meet In at Turned. A car that backs out the way it came in (no Back) backs out along
        /// this too, which leaves it in that lane, facing the way it runs. Null where there is none.
        /// </summary>
        public Vec[] Cross;
        public double[] CrossAt;
        public double CrossS;
        /// <summary>How far along the door's own lane the way across crosses it (and CrossOutL for the way out forwards).</summary>
        public double CrossL, CrossOutL;
        /// <summary>
        /// For a place left forwards (Leave): the way out to the other side of the road, from
        /// LeaveHold along Leave, straight across and round to the left into that lane at CrossOutS.
        /// </summary>
        public Vec[] CrossOut;
        public double[] CrossOutAt;
        public double CrossOutS;
        /// <summary>
        /// On a road with a lane for turning down its middle: the way in from that lane, where a
        /// car waits for its gap out of everybody's way. Like Cross, but it sets off from the
        /// middle of the road, MidS along the lane beside it (Door.Across).
        /// </summary>
        public Vec[] Mid;
        public double[] MidAt;
        public double MidS;
        /// <summary>
        /// For a place left forwards: the way out to the lane down the middle, where the car
        /// stands, MidOutS along the lane beside it, until that lane is clear to go on into. (A
        /// car that backs out backs along Mid, which leaves it there the same.)
        /// </summary>
        public Vec[] MidOut;
        public double[] MidOutAt;
        public double MidOutS;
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
        /// <summary>The lot stands back from its road: its places share one driveway and an apron (both in Strips), not a strip to each place.</summary>
        public bool SharedDrive;
        /// <summary>The lot is reached by an alley that others share.</summary>
        public bool ByAlley;
        /// <summary>The places are bays in a car park behind the building.</summary>
        public bool Bays;
        /// <summary>There is nowhere on the lot to stand: a car goes in out of sight where its one place is, as into a garage, and any number may.</summary>
        public bool Garage;
        /// <summary>
        /// Turning left across the road. On a two-way road with nothing but paint down the middle a
        /// car may also come to this door from the other side: Across is the lane that runs the
        /// other way next to the middle of the road (-1 where there is a median, the road is
        /// one-way, or there is no room), AcrossS how far along it a car turns off for the door
        /// (the first of the places it could be turning off for; each place has its own, Berth.CrossS)
        /// and AcrossOutS where a car with no place of its own comes out into it. Facing lists the
        /// lanes it has to cross, the ones on the door's own side, and FacingS how far along each
        /// the crossing is.
        /// </summary>
        public int Across = -1;
        public double AcrossS, AcrossOutS;
        public int[] Facing;
        public double[] FacingS;
        /// <summary>
        /// The road has a lane for turning down its middle. A car from over the road pulls over
        /// into it and waits there for its gap, not in its own lane. Between MidLo and MidHi
        /// along Across the middle is nobody's; Bay is the left-turn lane that it becomes on the
        /// way in to the intersection ahead (-1 if none), starting BayAt along Across, which a car
        /// already in the middle runs on into.
        /// </summary>
        public bool Middle;
        public double MidLo, MidHi;
        public int Bay = -1;
        public double BayAt;
        /// <summary>The left-turn lane of the traffic coming the other way, at the far end of the road (-1 if none): it begins BayOppAt along Across and runs back from there to that lane's start.</summary>
        public int BayOpp = -1;
        public double BayOppAt;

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
        /// <summary>Leaving by turning left across the road (Door.Across), and since when it has been waiting for a gap to do it (-1 if it is not).</summary>
        public bool OutAcross;
        /// <summary>Rolling in across the road (Roll 3) from the lane down its middle, along Berth.Mid, not from the lane beside it.</summary>
        public bool ViaMiddle;
        public double CrossSince = -1;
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
            // A lot the player picked a building for stays as picked: it is not built up for them.
            if (lot.Model >= 0 || lot.Level >= Footprints.Highest(lot.Kind, lot.Size) || lot.Level >= GrowDrives.Length) return;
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
            PathPose p = r.Roll == 3 ? (r.ViaMiddle ? Driveways.PoseOn(b.Mid, b.MidAt, r.Along) : Driveways.PoseOn(b.Cross, b.CrossAt, r.Along))
                : r.Roll == 2 ? Driveways.PoseOn(b.Leave, b.LeaveAt, r.Along)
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
                    GiveUpPlace(r.Car);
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
                // Turning in from over the road: round across the lanes on the door's side, to where its own way in runs square into the lot.
                if (r.Roll == 3)
                {
                    Berth over = from.Berths[r.Spot];
                    double length = r.ViaMiddle ? over.MidAt[over.MidAt.Length - 1] : over.CrossAt[over.CrossAt.Length - 1];
                    r.Along += RollIn * Dt;
                    if (r.Along >= length)
                    {
                        r.Along = over.Turned + (r.Along - length);
                        r.Roll = 1;
                    }
                    Stand(r, from);
                    continue;
                }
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
                    // Which way out: the way its own side of the road runs, or left across the road, whichever gets there sooner.
                    r.OutAcross = false;
                    r.CrossSince = -1;
                    if (from.Across >= 0 && LeftTurns)
                    {
                        Berth mine = r.Spot >= 0 ? from.Berths[r.Spot] : null;
                        double right = TimeFrom(from.Lane, mine != null ? mine.OutS : from.OutS, Doors[to]);
                        double left = LeftOut + TimeFrom(from.Across, CrossOutAt(from, mine), Doors[to]);
                        r.OutAcross = left < right;
                    }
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
                        if (r.OutAcross)
                        {
                            // Backing out across the road: it needs both ways clear for as long as that takes.
                            double length = berth.CrossAt[berth.CrossAt.Length - 1];
                            if (Cars.Count < MaxCars && CrossOutClear(from, berth.CrossL, berth.CrossS, length / RollOut, r))
                            {
                                Car out_ = PutOnRoad(i, r, from, from.Across, berth.CrossS, 0, leaving);
                                out_.CrossLine = berth.Cross;
                                out_.CrossLineAt = berth.CrossAt;
                                out_.CrossAlong = length;
                                out_.CrossSpeed = -RollOut;
                                SetsOutAcross(out_, from, leaving ? r.Home : r.Place, berth.CrossL);
                                onRoad++;
                                continue;
                            }
                            // Or as far as the lane down the middle, with only its own side of the road clear.
                            if (berth.Mid != null && Cars.Count < MaxCars && MiddleOutClear(from, berth.CrossL, berth.MidS, berth.MidAt[berth.MidAt.Length - 1] / RollOut, r))
                            {
                                double back = berth.MidAt[berth.MidAt.Length - 1];
                                Car out_ = PutInMiddle(i, r, from, berth.MidS, leaving);
                                out_.CrossLine = berth.Mid;
                                out_.CrossLineAt = berth.MidAt;
                                out_.CrossAlong = back;
                                out_.CrossSpeed = -RollOut;
                                SetsOutAcross(out_, from, leaving ? r.Home : r.Place, berth.CrossL);
                                onRoad++;
                                continue;
                            }
                            if (!GivesUpCrossing(r, from, outS))
                            {
                                r.Along = berth.Hold;
                                r.Standing.V = 0;
                                r.Until = Time + 0.5;
                                continue;
                            }
                        }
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
                        if (r.OutAcross)
                        {
                            // Out across the road, forwards: both ways clear for as long as it takes.
                            double across = berth.CrossOutAt[berth.CrossOutAt.Length - 1];
                            if (Cars.Count < MaxCars && CrossOutClear(from, berth.CrossOutL, berth.CrossOutS, across / RollIn, r))
                            {
                                Car out_ = PutOnRoad(i, r, from, from.Across, berth.CrossOutS, 0, leaving);
                                out_.CrossLine = berth.CrossOut;
                                out_.CrossLineAt = berth.CrossOutAt;
                                out_.CrossAlong = 0;
                                out_.CrossSpeed = RollIn;
                                SetsOutAcross(out_, from, leaving ? r.Home : r.Place, berth.CrossOutL);
                                onRoad++;
                                continue;
                            }
                            if (berth.MidOut != null && Cars.Count < MaxCars && MiddleOutClear(from, berth.CrossOutL, berth.MidOutS, berth.MidOutAt[berth.MidOutAt.Length - 1] / RollIn, r))
                            {
                                Car out_ = PutInMiddle(i, r, from, berth.MidOutS, leaving);
                                out_.CrossLine = berth.MidOut;
                                out_.CrossLineAt = berth.MidOutAt;
                                out_.CrossAlong = 0;
                                out_.CrossSpeed = RollIn;
                                SetsOutAcross(out_, from, leaving ? r.Home : r.Place, berth.CrossOutL);
                                onRoad++;
                                continue;
                            }
                            if (!GivesUpCrossing(r, from, outS))
                            {
                                r.Along = berth.LeaveHold;
                                r.Standing.V = 0;
                                r.Until = Time + 0.5;
                                continue;
                            }
                        }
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
                if (r.OutAcross && berth == null)
                {
                    // With no place of its own to come out of, it comes out at the roadside: over the road, if both ways are clear.
                    if (Cars.Count < MaxCars && CrossOutClear(from, from.OutS, from.AcrossOutS, 2.5, r))
                    {
                        PutOnRoad(i, r, from, from.Across, from.AcrossOutS, -1.0, leaving);
                        onRoad++;
                        continue;
                    }
                    if (Cars.Count < MaxCars && MiddleOutClear(from, from.OutS, from.AcrossOutS, 2, r))
                    {
                        PutInMiddle(i, r, from, from.AcrossOutS, leaving);
                        onRoad++;
                        continue;
                    }
                    if (!GivesUpCrossing(r, from, outS))
                    {
                        r.Until = Time + 0.5;
                        continue;
                    }
                }
                if (Cars.Count >= MaxCars || !DoorClear(from, outS, 0))
                {
                    r.Until = Time + 0.5;
                    continue;
                }
                // It comes out from beside the road and into its lane, as a car changing lanes comes over.
                PutOnRoad(i, r, from, from.Lane, outS, from.Side * DoorAside, leaving);
                onRoad++;
            }
            ResidentsOut = onRoad;
        }

        /// <summary>Set a resident's car on the road as it leaves a door: in a lane, so far along it, so far to one side of its middle (which it then comes in from as a car changing lanes does).</summary>
        private Car PutOnRoad(int index, Resident r, Door from, int lane, double s, double lat, bool leaving)
        {
            Car car = AddCar(lane, s, 0, Vary(ArrivalDriver ?? DriverParams.Normal, ArrivalVariation), null, VehicleKind.Car, r.Id);
            if (lat != 0)
            {
                car.Lat = car.LcFrom = lat;
                car.LcT = 0;
                car.LcDur = 2.5;
            }
            car.Resident = index;
            car.Door = r.Next;
            car.Born = Time;
            car.Turn = PickTurn(car, Lanes[car.Lane]);
            UpdatePose(car);
            if (!byLaneBuilt) SortByLane();
            else
            {
                byLane[lane].Add(car);
                byLaneUsed.Add(lane);
            }
            if (lane != from.Lane) LeftTurnsOut++;
            Hide(index);
            r.Car = car;
            r.Spot = -1;
            r.Roll = 0;
            r.Leaving = false;
            r.Going = false;
            r.OutAcross = false;
            r.CrossSince = -1;
            r.Place = leaving ? r.Next : r.Place;
            r.Began = Time;
            r.Ideal = DriveTime(from, Doors[r.Next]);
            r.State = leaving ? ResidentState.Out : ResidentState.Back;
            return car;
        }

        /// <summary>
        /// Turning left across the road, into a driveway and out of one: how many times each has
        /// been done, and how many times a driver gave it up for want of a gap (and went the long
        /// way round, or out the way their own side runs).
        /// </summary>
        public int LeftTurnsIn, LeftTurnsOut, LeftTurnsGivenUp;
        /// <summary>Whether anybody turns across the road at a driveway at all. Off, a door is only come to and left on its own side, as it was before.</summary>
        public bool LeftTurns = true;
        /// <summary>What a driver reckons a turn across the road costs over one on their own side, seconds: the wait for a gap.</summary>
        public const double LeftIn = 5, LeftOut = 7;
        /// <summary>How long a driver waits for a gap to turn across before going another way, where there is one: standing in the road to turn in, and on the lot to come out.</summary>
        public const double LeftInPatience = 25, LeftOutPatience = 12;
        /// <summary>How long turning in across the road takes, from leaving the lane to being clear of the lanes crossed, seconds.</summary>
        private const double CrossInTime = 3;

        /// <summary>How many of the cars that came out across the road did it in two goes: over to the lane down the middle, and on from there when the lane beside it was clear.</summary>
        public int LeftTurnsOutByMiddle;
        /// <summary>How many times a car waiting on its lot to come out across the road gave that up and went the way its own side runs (these are counted in LeftTurnsGivenUp too).</summary>
        public int LeftOutsGivenUp;
        /// <summary>How long a car stands in the middle of the road waiting for a gap in the lane beside it before it eases in wherever there is room for it, seconds.</summary>
        private const double MiddleLetIn = 15;

        /// <summary>
        /// Whether a car can come out across the road as far as the lane down the middle: the
        /// lanes on its own side clear to cross, and the middle nobody's where it will stand, so
        /// far along the lane over the road. It does not need that lane clear: that is the point.
        /// </summary>
        private bool MiddleOutClear(Door door, double alongDoorLane, double spot, double seconds, Resident r)
        {
            if (!door.Middle || !MiddleWaits || !MiddleOuts) return false;
            Lane over = Lanes[door.Across];
            const double half = 2.25;
            if (spot < MiddleFrom || spot > over.Length - MiddleFrom) return false;
            double waited = r.CrossSince < 0 ? 0 : Time - r.CrossSince;
            if (!CrossClear(door, alongDoorLane, seconds, null, waited)) return false;
            if (MiddleBusy(over, spot - 9, spot + 9, null) || !BayClear(door, spot)) return false;
            if (door.BayOpp >= 0 && spot - half - 6 < door.BayOppAt)
            {
                // It would stand in the left-turn lane of its own side's traffic, facing it: not with anybody there, or coming.
                foreach (Car c in byLane[door.BayOpp])
                {
                    double at = c.Lane == door.BayOpp ? c.S : c.GhostLane == door.BayOpp ? c.S + c.GhostOff : c.Ghost2Lane == door.BayOpp ? c.S + c.Ghost2Off : double.NaN;
                    if (double.IsNaN(at)) continue;
                    double there = door.BayOppAt - at;
                    if (there + c.Len / 2 > spot - half - 6 && there - c.Len / 2 < spot + half + (c.V > 0.5 ? 30 : 6)) return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Set a resident's car in the lane down the middle of the road, as it comes out of a door
        /// on the far side: counted along the lane it will go on into, a lane's width to its
        /// left, and not in that lane's traffic until it moves over (PerceiveMiddle).
        /// </summary>
        private Car PutInMiddle(int index, Resident r, Door from, double spot, bool leaving)
        {
            Car car = PutOnRoad(index, r, from, from.Across, spot, 0, leaving);
            byLane[from.Across].Remove(car);
            car.Mid = car.MidOut = true;
            car.MidFrom = spot - 100;
            car.MidSlide = 1;
            car.MidTo = spot;
            car.MidLat = car.Lat = -NetworkBuilder.LaneW;
            car.MidBay = from.Bay;
            car.MidBayAt = from.BayAt;
            car.MidOpp = -1;
            car.AcrossWait = 0;
            double half = car.Len / 2;
            if (from.BayOpp >= 0 && spot - half - 1 < from.BayOppAt)
            {
                car.MidOpp = from.BayOpp;
                car.MidOppS = Geo.Clamp(from.BayOppAt - spot, 0.05, Lanes[from.BayOpp].Length - 0.05);
                car.MidBlock = new Car { Id = car.Id, Vehicle = car.Vehicle, Len = car.Len, Wid = car.Wid, Drv = car.Drv, Resident = -1, Lane = car.MidOpp, S = car.MidOppS };
            }
            UpdatePose(car);
            midCars.Add(car);
            LeftTurnsOutByMiddle++;
            return car;
        }

        /// <summary>
        /// A car standing in the middle of the road, come out of a driveway on the far side: it
        /// waits for the lane beside it to be clear, as a car at the roadside does, and then
        /// comes over into it. After a while with no such gap it takes any place there is room
        /// for it in, with nobody close behind at speed: traffic that is crawling lets it in.
        /// </summary>
        private void PerceiveMiddleOut(Car car)
        {
            car.ANext = Geo.Clamp(-car.V / 0.3, -DriverModel.MaxBrake, 0);
            car.Gap = 1000;
            car.LeadV = 0;
            car.LeaderId = -1;
            car.WantSide = 0;
            car.Urgency = 0;
            car.State = CarState.Merge;
            car.Blinker = car.Signals ? 1 : 0;
            car.AcrossWait += Dt;
            if (!LaneClear(car.Lane, car.S, 0) && !(car.AcrossWait > MiddleLetIn && RoomBeside(car))) return;
            // (Until it is most of the way over it is still in the way of anybody else in the middle: MidGoing. One was
            // counted out of the middle the moment it set off, and the next car was put down where it still stood.)
            car.Mid = car.MidOut = false;
            car.MidGoing = true;
            car.MidTo = car.S + 15;
            car.MidBay = car.MidOpp = -1;
            car.GhostLane = -1;
            car.LcFrom = car.Lat;
            car.LcT = 0;
            car.LcDur = 2.5;
            car.AcrossWait = 0;
            byLane[car.Lane].Add(car);
            byLaneUsed.Add(car.Lane);
            SeenInLane(car);
        }

        /// <summary>Whether there is room in its lane beside a car standing in the middle of the road: nobody alongside, and nobody close behind at more than a crawl.</summary>
        private bool RoomBeside(Car car)
        {
            double half = car.Len / 2;
            bool room = true;
            Car behind = null;
            double nearest = double.MaxValue;
            foreach (Car c in byLane[car.Lane])
            {
                double at = c.Lane == car.Lane ? c.S : c.GhostLane == car.Lane ? c.S + c.GhostOff : c.Ghost2Lane == car.Lane ? c.S + c.Ghost2Off : double.NaN;
                if (double.IsNaN(at)) continue;
                double ahead = at - car.S;
                if (Math.Abs(ahead) < c.Len / 2 + half + 1.5) room = false;
                if (ahead < 0 && c.V > 1.5 && -ahead < c.Len / 2 + half + 2 + c.V * 2.5) room = false;
                // The first car that is wholly behind it: the one to let it in.
                if (c.Lane == car.Lane && ahead + c.Len / 2 < -half - 0.5 && -ahead < nearest)
                {
                    nearest = -ahead;
                    behind = c;
                }
            }
            // A queue standing nose to tail beside it never leaves room: the driver behind holds back a car's length, as
            // drivers do, and the room opens when the queue moves on. (One stood sixteen minutes in the middle of a jammed avenue.)
            if (!room && behind != null && nearest < 40)
            {
                behind.LetInLane = car.Lane;
                behind.LetInAt = car.S - half - 2.5;
                behind.LetInUntil = Time + 0.5;
            }
            return room;
        }

        /// <summary>
        /// A car has set out from a door across the road. It is in the lane it is making for, as far as the traffic goes;
        /// in the lane it is about to cross it is seen as well, at the place it will cross, from this moment on.
        /// </summary>
        private void SetsOutAcross(Car car, Door from, int door, double alongDoorLane)
        {
            car.CrossFrom = door;
            car.GhostLane = from.Lane;
            PathPose there = Driveways.PoseOn(car.CrossLine, car.CrossLineAt, car.CrossAlong);
            car.X = there.X;
            car.Y = there.Y;
            car.H = there.H;
            car.GhostOff = alongDoorLane - car.S;
            if (byLaneBuilt)
            {
                byLane[from.Lane].Add(car);
                byLaneUsed.Add(from.Lane);
            }
        }

        /// <summary>Where along the lane over the road a car from a place (or from a door with none) comes out into it.</summary>
        private static double CrossOutAt(Door door, Berth berth)
        {
            return berth == null ? door.AcrossOutS : berth.Back != null ? berth.CrossOutS : berth.CrossS;
        }

        /// <summary>A resident waiting on the lot for a gap to come out across the road has waited long enough, and can go the way its own side runs instead.</summary>
        private bool GivesUpCrossing(Resident r, Door from, double outS)
        {
            if (r.CrossSince < 0) r.CrossSince = Time;
            if (Time - r.CrossSince < LeftOutPatience) return false;
            if (double.IsInfinity(TimeFrom(from.Lane, outS, Doors[r.Next]))) return false;
            r.OutAcross = false;
            r.CrossSince = -1;
            LeftTurnsGivenUp++;
            LeftOutsGivenUp++;
            return true;
        }

        /// <summary>
        /// Whether the lanes on a door's own side of the road are clear to be crossed, where the
        /// way across crosses them (so far along the door's lane), for so many seconds: nobody in
        /// the way, and nobody who would get there in that time or have to brake for it. A car
        /// standing in the way is only in the way if it is right on the line.
        /// </summary>
        private bool CrossClear(Door door, double alongDoorLane, double seconds, Car self, double waited)
        {
            if (!byLaneBuilt) SortByLane();
            for (int k = 0; k < door.Facing.Length; k++)
            {
                int id = door.Facing[k];
                double line = door.FacingS[k] + (alongDoorLane - door.S);
                foreach (Car c in byLane[id])
                {
                    if (c == self) continue;
                    double at;
                    if (c.Lane == id) at = c.S;
                    else if (c.GhostLane == id) at = c.S + c.GhostOff;
                    else if (c.Ghost2Lane == id) at = c.S + c.Ghost2Off;
                    else
                    {
                        Lane on = Lanes[c.Lane];
                        if (on.Kind != LaneKind.Connector || on.Next != id) continue;
                        at = c.S - on.Length;
                    }
                    double before = line - at;
                    if (c.CrossLine != null)
                    {
                        // Somebody else coming out across the road hereabouts: not until they are done.
                        if (Math.Abs(before) < 14) return false;
                        continue;
                    }
                    if (c.V < 0.5)
                    {
                        // Standing: a queue can be crossed where there is a gap in it. And two drivers each waiting to turn across
                        // the other's bows would wait for ever: after a long while the one in the way is not counted.
                        if (Math.Abs(before) < c.Len / 2 + 2.5 && !(c.AcrossWait > 0 && waited > 40)) return false;
                        continue;
                    }
                    if (before < 0 ? -before < c.Len / 2 + 5 : before < c.Len / 2 + 5 + c.V * (seconds + 1.5) + c.V * c.V / 8) return false;
                }
                // And whoever is on the road before it, coming up to turn or carry on into this lane: on an avenue they can
                // be a block away and here before the crossing is done.
                foreach (int pred in Lanes[id].Preds)
                {
                    Lane conn = Lanes[pred];
                    if (conn.Kind != LaneKind.Connector || conn.From < 0) continue;
                    Lane up = Lanes[conn.From];
                    foreach (Car c in byLane[up.Id])
                    {
                        if (c == self || c.Lane != up.Id || c.V < 0.5 || PlannedConn(c, up) != conn) continue;
                        double before = line + conn.Length + (up.Length - c.S);
                        if (before < c.Len / 2 + 5 + c.V * (seconds + 1.5) + c.V * c.V / 8) return false;
                    }
                }
            }
            return true;
        }

        /// <summary>Whether a car can come out across the road: the lanes on its own side clear to cross, and the lane over the road clear to come into, for as long as it takes.</summary>
        private bool CrossOutClear(Door door, double alongDoorLane, double into, double seconds, Resident r)
        {
            double waited = r.CrossSince < 0 ? 0 : Time - r.CrossSince;
            // (The lane over the road only has to be clear to come into now: the car is set in it at once, standing, for
            // those behind to see, while it makes its way over. Set down at the end of that instead, it was set down
            // on top of whoever had come along meanwhile: twelve wrecks an hour in a quiet town.)
            return CrossClear(door, alongDoorLane, seconds, null, waited) && LaneClear(door.Across, into, 0)
                && !(door.Middle && MiddleBusy(Lanes[door.Across], into - 10, into + 9, null)) && BayClear(door, into);
        }

        /// <summary>Whether a car is nearing its door on the far side of the road, where it will turn across: it wants the lane next to the middle.</summary>
        private bool NearsDoorAcross(Car car)
        {
            bool across;
            double to = ToDoor(car, out across);
            return across && to > 0 && to < 150;
        }

        /// <summary>The turn signal for a door coming up: on the side it is on, which for a door over the road is the left. False if it is not near yet.</summary>
        private bool DoorSignal(Car car)
        {
            bool across;
            double to = ToDoor(car, out across);
            if (double.IsNaN(to) || to >= 30) return false;
            car.Blinker = across ? -1 : Doors[car.Door].Side;
            return true;
        }

        /// <summary>The turn to take at the end of a lane for a car's door, by whichever side of the door's road is sooner reached.</summary>
        private bool TurnToDoor(Car car, Lane lane, out Turn turn, bool ownLaneOnly = false)
        {
            Door door = Doors[car.Door];
            double[] cost = Routes.CostToLane(door.Lane);
            if (door.Across < 0 || car.NoAcross || !LeftTurns) return Routes.TurnToward(cost, lane, car.Vehicle.CanUTurn, out turn, ownLaneOnly);
            Lane own = Lanes[door.Lane], over = Lanes[door.Across];
            return Routes.TurnToward(cost, door.S / Math.Max(own.SpeedLimit, 1), Routes.CostToLane(door.Across), door.AcrossS / Math.Max(over.SpeedLimit, 1) + LeftIn, lane, car.Vehicle.CanUTurn, out turn, ownLaneOnly);
        }

        /// <summary>
        /// A car that has come to its door from over the road and has no gap to turn across yet:
        /// it stops in its lane where it will turn, so far ahead, and waits. Near enough, it is
        /// given the place on the lot it will turn in to, since each has its own way across.
        /// After a good while with no gap it gives up and goes round, where there is a way round.
        /// </summary>
        private bool WaitsToCross(Car car, out double to)
        {
            bool across;
            to = ToDoor(car, out across);
            Door door = Doors[car.Door];
            // (Sooner where the middle of the road becomes a left-turn lane before the door: the car pulls over ahead of that.)
            bool near = to <= 40 || (door.Middle && door.Bay >= 0 && MiddleWaits && to <= 120 && AlongTo(car, door.Across, door.BayAt) <= 45);
            if (!across || !car.DoorAhead || !near)
            {
                car.AcrossWait = 0;
                return false;
            }
            if (car.Berth == -2)
            {
                KeepPlace(car);
                to = ToDoor(car, out across);
            }
            // Where the road has a lane down its middle it pulls over into that, out of everybody's way, and does its waiting there.
            if (TakesMiddle(car, door)) return false;
            if (to > 10 || to < -4) return false;
            if (CrossClear(door, CrossingAt(door, car.Berth), CrossInTime, car, car.AcrossWait) && !MiddleInTheWay(car, door))
            {
                return false;
            }
            if (car.V < 0.5 && to < 3)
            {
                // With somebody held up behind, the wait counts three times over: a driver does not sit there for long with a queue at their back.
                Neighbor behind = FollowerIn(Lanes[car.Lane], car.S, car);
                car.AcrossWait += Dt * (behind != null && behind.Gap < 12 && behind.Car.V < 1 ? 3 : 1);
            }
            Turn round;
            Lane here = Lanes[car.Lane];
            // (Another way: by a turn at the end of this road, or, on a road that runs off the map, out and back in again.)
            bool another = Routes.TurnToward(Routes.CostToLane(door.Lane), here, car.Vehicle.CanUTurn, out round)
                || (here.Connectors == null && Routes.TurnBack[here.Id] >= 0 && !double.IsInfinity(Routes.CostToLane(door.Lane)[Routes.TurnBack[here.Id]]));
            if (car.AcrossWait > (Lanes[car.Lane].Slot < 0 ? MiddlePatience : LeftInPatience) && another)
            {
                // No gap, and a queue behind: on, and round to the door's own side.
                GiveUpPlace(car);
                car.NoAcross = true;
                car.DoorAhead = false;
                car.AcrossWait = 0;
                car.Turn = PickTurn(car, Lanes[car.Lane]);
                LeftTurnsGivenUp++;
                return false;
            }
            to = Math.Max(to, 0);
            return true;
        }

        /// <summary>Whether cars wait in the lane down the middle of a road to turn across it, where it has one. Off, they wait in their own lane as on any other road.</summary>
        public bool MiddleWaits = true;
        /// <summary>Whether a car coming out of a driveway across such a road may do it in two goes, standing in the middle between them.</summary>
        public bool MiddleOuts = true;
        /// <summary>How many of the turns in across the road were made from the lane down its middle.</summary>
        public int LeftTurnsFromMiddle;
        /// <summary>How long a driver waits in the lane down the middle of the road for a gap, where nobody is held up by it, before getting back into their lane and going round.</summary>
        public const double MiddlePatience = 60;
        /// <summary>The stretch a car pulls over into the lane down the middle in, meters, and the least it can be done in.</summary>
        private const double MiddleSlide = 30, MiddleSlideLeast = 7;
        /// <summary>How much of the middle has to be nobody's, before where a car waits or the left-turn lane begins, for it to be worth pulling over into: with less the car would all but stop in its lane to do it.</summary>
        private const double MiddleSlideRoom = 12;
        /// <summary>How far along its lane a car has to be before it pulls over into the middle: clear of the intersection behind it.</summary>
        private const double MiddleFrom = 8;

        /// <summary>
        /// Where along the lane over the road (Door.Across) a car turns off for its door: where the way in from the lane
        /// it is in sets out, which from the middle of the road (a left-turn lane) can be a little further on than from
        /// the lane beside it.
        /// </summary>
        private double AcrossAt(Car car, Door door)
        {
            Berth b = car.Berth >= 0 && door.Berths != null ? door.Berths[car.Berth] : null;
            if (b == null) return door.AcrossS;
            return b.Mid != null && Lanes[car.Lane].Slot < 0 ? b.MidS : b.CrossS;
        }

        /// <summary>
        /// Where along the lane over the road a car would turn off for its door from the middle of the road, and where it
        /// is to do its waiting for a gap: 0 in its own lane; 1 in the lane down the middle, which it pulls over into and
        /// may then follow into the left-turn lane it becomes; 2 in that left-turn lane, moved over into as into any
        /// lane, where there is no room before it to pull over in.
        /// </summary>
        private double MiddleAt(Car car, Door door, out int waits)
        {
            Berth b = car.Berth >= 0 && door.Berths != null ? door.Berths[car.Berth] : null;
            waits = 0;
            double at = b == null ? door.AcrossS : b.Mid != null ? b.MidS : b.CrossS;
            if (!door.Middle || !MiddleWaits || (b != null && b.Mid == null)) return at;
            // The last place a car can have finished pulling over: short of where it waits, and of the left-turn lane's start.
            double over = Math.Min(at - 2.5, door.Bay >= 0 ? door.BayAt - 3 : door.MidHi);
            bool room = over - MiddleSlideRoom >= MiddleFrom && at + 7 <= (door.Bay >= 0 ? Lanes[door.Across].Length : door.MidHi);
            if (room) waits = 1;
            else if (door.Bay >= 0 && at - door.BayAt >= 8) waits = 2;
            return at;
        }

        /// <summary>A car nearing its door over the road is to wait for its gap in the left-turn lane ahead, and so wants to be in it.</summary>
        private bool WaitsInBay(Car car)
        {
            int waits;
            Door door = Doors[car.Door];
            if (door.Bay < 0 || car.NoAcross) return false;
            double at = MiddleAt(car, door, out waits);
            // (Or it meant to pull over into the middle before that lane began, and did not get to.)
            return waits == 2 || (waits == 1 && at - door.BayAt >= 8);
        }

        /// <summary>
        /// A car coming up to its door over the road, on a road with a lane down its middle: it
        /// pulls over into that lane, if the stretch it needs of it is nobody else's just now.
        /// From then on it is out of its lane's traffic (Car.Mid), though the drivers behind
        /// still see it in the lane until it is most of the way over.
        /// </summary>
        private bool TakesMiddle(Car car, Door door)
        {
            // (A car still moving over into this lane from the right carries straight on into the middle, once it is mostly in the lane.)
            bool coming = car.ChangingLanes && !(car.LcFrom > 0 && car.LcT >= 0.5 * car.LcDur && car.GhostLane < 0);
            if (!door.Middle || car.Mid || car.Lane != door.Across || car.Berth == -2 || coming || car.NoAcross) return false;
            int waits;
            double at = MiddleAt(car, door, out waits);
            if (waits != 1 || car.S < MiddleFrom) return false;
            // Over a stretch that fits its speed, which has to end short of where it waits and of the left-turn lane's start.
            double half = car.Len / 2, wants = Math.Max(MiddleSlideLeast, Math.Min(MiddleSlide, car.V * 2.2));
            double limit = at, over = door.Bay >= 0 ? door.BayAt - 3 : double.PositiveInfinity;
            // Not before it has to: as late as leaves room to pull over and to stop.
            if (Math.Min(at - 8, over) - car.S > wants + 2) return false;
            if (!MiddleFree(car, door, at, ref limit)) return false;
            double slide = Math.Min(wants, Math.Min(limit - 2.5, over) - car.S);
            if (slide < MiddleSlideLeast) return false;
            // And not at a speed it could not stop from by where it has to: a car making for the left-turn lane ahead, still
            // at 40 mph with its door a block on, pulled over 15 m behind one standing in the middle and ran into it.
            if (Math.Min(limit, at) - car.S < car.V * car.V / 6 + 3) return false;
            // Whoever is ahead in its own lane has to be clear of it until it is most of the way over.
            foreach (var e in laneCars[car.Lane])
            {
                if (e.Car == car || e.S <= car.S) continue;
                if (e.S - e.Car.Len / 2 - car.S - half < 0.8 * slide + 1.5 && e.Car.V < car.V + 1) return false;
                break;
            }
            car.Mid = true;
            car.MidLat = car.Lat;
            car.LcT = car.LcDur;
            car.LcOut = -1;
            car.MidFrom = car.S;
            car.MidSlide = slide;
            car.MidTo = at;
            car.MidBay = door.Bay;
            car.MidBayAt = door.BayAt;
            car.MidOpp = -1;
            if (door.BayOpp >= 0 && at - half - 1 < door.BayOppAt)
            {
                // It will be standing in the left-turn lane of the traffic coming the other way, facing it: that lane's
                // traffic is shown a car standing there, from now.
                car.MidOpp = door.BayOpp;
                car.MidOppS = Geo.Clamp(door.BayOppAt - at, 0.05, Lanes[door.BayOpp].Length - 0.05);
                if (car.MidBlock == null) car.MidBlock = new Car { Id = car.Id, Vehicle = car.Vehicle, Len = car.Len, Wid = car.Wid, Drv = car.Drv, Resident = -1 };
                PathPose there = Lanes[car.MidOpp].Path.At(car.MidOppS);
                car.MidBlock.Lane = car.MidOpp;
                car.MidBlock.S = car.MidOppS;
                car.MidBlock.X = car.MidBlock.Cx = there.X;
                car.MidBlock.Y = car.MidBlock.Cy = there.Y;
                car.MidBlock.H = there.H + Math.PI;
            }
            car.GhostLane = car.Lane;
            car.GhostOff = 0;
            car.AcrossWait = 0;
            midCars.Add(car);
            return true;
        }

        /// <summary>
        /// Whether the lane down the middle of the road is free for a car to pull over into and run along as far as
        /// where it will wait. Somebody waiting ahead of it there, facing the same way, it can stop behind (limit comes
        /// back as how far it can go); somebody facing it, or coming along behind it, or crossing the road there, it cannot have.
        /// </summary>
        private bool MiddleFree(Car car, Door door, double at, ref double limit)
        {
            Lane lane = Lanes[car.Lane];
            double half = car.Len / 2;
            if (door.BayOpp >= 0 && car.S - half - 3 < door.BayOppAt)
            {
                // Some of it is the left-turn lane of the traffic coming the other way. Nobody may be in that between here and
                // where this car will stand, nor near enough beyond to be upon it: further off if they are moving.
                foreach (var e in laneCars[door.BayOpp])
                {
                    double there = door.BayOppAt - e.S, reach = e.Car.Len / 2;
                    if (there + reach > car.S - half - 3 && there - reach < at + half + (e.Car.V > 0.5 ? 30 : 6)) return false;
                }
            }
            foreach (Car m in midCars)
            {
                if (m == car || m.Gone) continue;
                Lane on = Lanes[m.Lane];
                if (on.Road != lane.Road) continue;
                if (m.Lane == car.Lane)
                {
                    if (m.S > car.S)
                    {
                        double tail = m.S - m.Len / 2;
                        if (tail < at + half + 3) limit = Math.Min(limit, tail - 2.5 - half);
                    }
                    else if (m.MidTo > car.S - 8) return false;
                    continue;
                }
                // Facing this way: from where it will stand, with room between the two noses for each to turn, back to where it is now.
                PathPose stands = on.Path.At(m.MidTo);
                double lo = lane.Path.Project(stands.X, stands.Y).S - m.Len / 2 - 5, hi = lane.Path.Project(m.X, m.Y).S + m.Len / 2 + 3;
                if (hi > car.S - half && lo < at + half) return false;
            }
            foreach (Car c in Cars)
            {
                // Somebody coming out of a driveway across the road.
                if (c.CrossLine == null || Lanes[c.Lane].Road != lane.Road) continue;
                double s = lane.Path.Project(c.X, c.Y).S;
                PathPose ends = Lanes[c.Lane].Path.At(c.S);
                double e = lane.Path.Project(ends.X, ends.Y).S;
                if (Math.Max(s, e) > car.S - 4 && Math.Min(s, e) < at + half + 8) return false;
            }
            return true;
        }

        /// <summary>Whether anybody in the lane down the middle of a road is, or is about to be, on a stretch of it: so far along one of the lanes beside it.</summary>
        internal bool MiddleBusy(Lane beside, double from, double to, Car self)
        {
            foreach (Car m in midCars)
            {
                if (m == self || m.Gone) continue;
                Lane on = Lanes[m.Lane];
                if (on.Road != beside.Road) continue;
                double a, b;
                if (on == beside)
                {
                    a = m.S;
                    b = Math.Max(m.S, m.MidTo);
                }
                else
                {
                    PathPose stands = on.Path.At(Math.Max(m.S, m.MidTo));
                    a = beside.Path.Project(m.X, m.Y).S;
                    b = beside.Path.Project(stands.X, stands.Y).S;
                }
                if (Math.Max(a, b) + m.Len / 2 + 1 > from && Math.Min(a, b) - m.Len / 2 - 1 < to) return true;
            }
            return false;
        }

        /// <summary>Whether somebody is still pulling over out of a lane into the middle of the road, about so far along it: until they are most of the way over they are in that lane's way.</summary>
        internal bool PullingOver(Lane lane, double s, double half)
        {
            foreach (Car m in midCars)
            {
                if (m.Lane == lane.Id && m.GhostLane == lane.Id && Math.Abs(m.S - s) < m.Len / 2 + half + 4) return true;
            }
            return false;
        }

        /// <summary>A car about to turn across the road from its own lane would run into somebody waiting in the lane down the middle, or queued in the left-turn lane beside it.</summary>
        private bool MiddleInTheWay(Car car, Door door)
        {
            if (!door.Middle || car.Mid || Lanes[car.Lane].Slot < 0) return false;
            double at = AcrossAt(car, door);
            return MiddleBusy(Lanes[door.Across], at - 2, at + 9, car) || !BayClear(door, at + 6);
        }

        /// <summary>
        /// Whether the left-turn lane beside the lane over the road is clear where a car crosses
        /// it, coming out of a driveway or turning in: so far along the lane over the road. (It
        /// was not looked at, and a car coming out across drove through the queue for the light.)
        /// </summary>
        private bool BayClear(Door door, double into)
        {
            if (door.Bay < 0 || into - door.BayAt < -10) return true;
            // (Either side of there: a car that drives out forwards crosses just before where it comes into its lane, and one
            // that backs out crosses just after. Looked at on the one side only, a car backed out into the queue.)
            return LaneClear(door.Bay, Math.Max(into - door.BayAt - 4, 0.5), 1) && LaneClear(door.Bay, Math.Max(into - door.BayAt + 4, 0.5), 1);
        }

        /// <summary>
        /// What a car in the lane down the middle of the road does: it runs on to where it turns
        /// off, slowing, stops there if there is no gap to turn across (or behind whoever is
        /// waiting ahead of it in that lane), and waits. Nobody is held up behind it, so it waits
        /// a good while; then it gets back into its lane, when there is room, and goes round.
        /// </summary>
        private void PerceiveMiddle(Car car)
        {
            if (car.MidOut)
            {
                PerceiveMiddleOut(car);
                return;
            }
            Derived d = DeriveFor(car);
            Door door = Doors[car.Door];
            Lane lane = Lanes[car.Lane];
            double half = car.Len / 2, to = car.MidTo - car.S;
            bool clear = to < 12 && CrossClear(door, CrossingAt(door, car.Berth), CrossInTime, car, car.AcrossWait);
            const double brakes = 2;
            // Slowing for where it turns off, and stopping there with no gap, or behind whoever is waiting ahead of it in the middle.
            double want = Math.Min(lane.SpeedLimit, Math.Sqrt(DoorSpeed * DoorSpeed + 2 * brakes * Math.Max(to, 0)));
            double stop = clear ? double.PositiveInfinity : to;
            foreach (Car m in midCars)
            {
                if (m != car && !m.Gone && m.Lane == car.Lane && m.S > car.S) stop = Math.Min(stop, m.S - m.Len / 2 - car.S - half - 2);
            }
            if (!double.IsInfinity(stop)) want = Math.Min(want, Math.Sqrt(2 * brakes * Math.Max(stop - 0.3, 0)));
            if (car.GhostLane == car.Lane)
            {
                // Still partly in its own lane: no faster than lets it stop behind whoever is ahead of it there.
                foreach (var e in laneCars[car.Lane])
                {
                    if (e.Car == car || e.S <= car.S) continue;
                    want = Math.Min(want, Math.Sqrt(e.Car.V * e.Car.V + 2 * brakes * Math.Max(e.S - e.Car.Len / 2 - car.S - half - 2, 0)));
                    break;
                }
            }
            bool heldUp = false;
            if (car.MidOpp >= 0)
            {
                // Standing in the left-turn lane of the traffic coming the other way: is somebody stopped nose to nose with it?
                foreach (var e in laneCars[car.MidOpp])
                {
                    if (e.Car != car.MidBlock && e.S < car.MidOppS && car.MidOppS - e.S < e.Car.Len / 2 + half + 6 && e.Car.V < 1) heldUp = true;
                }
            }
            if (car.MidBay >= 0)
            {
                // The middle becomes a left-turn lane ahead: behind whoever is in that, as one of them.
                double mine = car.S - car.MidBayAt;
                foreach (var e in laneCars[car.MidBay])
                {
                    if (e.Car == car) continue;
                    if (e.S <= mine)
                    {
                        if (mine - e.S < e.Car.Len / 2 + half + 6 && e.Car.V < 1) heldUp = true;
                        continue;
                    }
                    want = Math.Min(want, Math.Sqrt(e.Car.V * e.Car.V + 2 * brakes * Math.Max(e.S - e.Car.Len / 2 - mine - half - 2, 0)));
                    break;
                }
            }
            car.ANext = Geo.Clamp((want - car.V) / 0.5, -DriverModel.MaxBrake, d.A);
            car.Gap = 1000;
            car.LeadV = 0;
            car.LeaderId = -1;
            car.WantSide = 0;
            car.Urgency = 0;
            car.State = car.V < 0.5 ? CarState.Yield : CarState.Stopping;
            car.Blinker = car.Signals ? -1 : 0;
            // (With somebody held up behind it, in a left-turn lane, the wait counts three times over.)
            if (car.V < 0.5 && to < 3) car.AcrossWait += Dt * (heldUp ? 3 : 1);
            bool goneBy = to < -4;
            if (!goneBy && car.AcrossWait <= MiddlePatience) return;
            Turn round;
            bool another = Routes.TurnToward(Routes.CostToLane(door.Lane), lane, car.Vehicle.CanUTurn, out round)
                || (lane.Connectors == null && Routes.TurnBack[lane.Id] >= 0 && !double.IsInfinity(Routes.CostToLane(door.Lane)[Routes.TurnBack[lane.Id]]));
            if (!goneBy && !another) return;
            if (!LaneClear(car.Lane, car.S, 0) && !(car.AcrossWait > MiddlePatience + MiddleLetIn && RoomBeside(car))) return;
            // Back into its lane, as a car pulls out from the side of the road, and on.
            car.Mid = false;
            car.MidGoing = true;
            car.MidTo = car.S + 15;
            car.MidBay = car.MidOpp = -1;
            car.GhostLane = -1;
            car.LcFrom = car.Lat;
            car.LcT = 0;
            car.LcDur = 2.5;
            SeenInLane(car);
            GiveUpPlace(car);
            car.NoAcross = true;
            car.DoorAhead = false;
            car.AcrossWait = 0;
            car.Turn = PickTurn(car, lane);
            LeftTurnsGivenUp++;
        }

        /// <summary>How far along a door's own lane the way across to one of its places crosses it.</summary>
        private static double CrossingAt(Door door, int berth)
        {
            return berth >= 0 && door.Berths != null ? door.Berths[berth].CrossL : door.S;
        }

        /// <summary>Keep a place at its door for a car that is about to turn across the road to it: its own at home, or the first free at a business.</summary>
        private void KeepPlace(Car car)
        {
            car.Berth = -1;
            if (car.Resident < 0 || car.Resident >= Residents.Count) return;
            Resident r = Residents[car.Resident];
            if (r.Car != car) return;
            if (r.State == ResidentState.Back) car.Berth = r.HomeSpot;
            else
            {
                car.Berth = FreePlace(car.Door);
                if (car.Berth >= 0 && !Doors[car.Door].Garage) placeTaken[car.Door][car.Berth] = car.Resident;
            }
            if (Doors[car.Door].Garage) car.Berth = -1;
        }

        /// <summary>Let go of the place kept for a car at a business, when it is not going to turn in there after all.</summary>
        private void GiveUpPlace(Car car)
        {
            if (car.Berth >= 0 && car.Resident >= 0 && car.Resident < Residents.Count && Residents[car.Resident].State == ResidentState.Out
                && car.Door >= 0 && car.Berth < placeTaken[car.Door].Length && placeTaken[car.Door][car.Berth] == car.Resident) placeTaken[car.Door][car.Berth] = -1;
            car.Berth = -2;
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
            double speed = EntrySpeed(lane, length);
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

        /// <summary>
        /// The seconds from one door to another on empty roads. Infinity if there is no way. Out
        /// of the first by whichever side of its road is the sooner, and in to the second the
        /// same, with what a turn across the road costs counted in.
        /// </summary>
        public double DriveTime(Door from, Door to)
        {
            double best = TimeFrom(from.Lane, from.OutS, to);
            if (from.Across >= 0 && LeftTurns) best = Math.Min(best, LeftOut + TimeFrom(from.Across, from.AcrossOutS, to));
            return best;
        }

        /// <summary>The seconds from a place on a lane to a door, by whichever side of the door's road is the sooner reached.</summary>
        private double TimeFrom(int laneId, double s, Door to)
        {
            Lane a = Lanes[laneId], own = Lanes[to.Lane];
            double speed = Math.Max(a.SpeedLimit, 1), best = double.PositiveInfinity;
            if (laneId == to.Lane && to.S > s) best = (to.S - s) / speed;
            bool over = to.Across >= 0 && LeftTurns;
            if (over && laneId == to.Across && to.AcrossS > s) best = Math.Min(best, (to.AcrossS - s) / speed + LeftIn);
            // To the end of its own lane, by the best turn there to the start of the other's, and along that to the door.
            double[] cost = Routes.CostToLane(to.Lane), other = over ? Routes.CostToLane(to.Across) : null;
            double plus = to.S / Math.Max(own.SpeedLimit, 1), otherPlus = other != null ? to.AcrossS / Math.Max(Lanes[to.Across].SpeedLimit, 1) + LeftIn : 0;
            double onward = double.PositiveInfinity;
            if (a.Connectors != null)
            {
                foreach (int c in a.Connectors)
                {
                    if (c < 0) continue;
                    Lane conn = Lanes[c];
                    double rest = cost[conn.Next] + plus;
                    if (other != null) rest = Math.Min(rest, other[conn.Next] + otherPlus);
                    onward = Math.Min(onward, conn.Length / Math.Max(conn.SpeedLimit, 1) + rest);
                }
            }
            // Off the map and back in by the same road, where that is the only way on.
            else if (Routes.TurnBack[a.Id] >= 0)
            {
                int back = Routes.TurnBack[a.Id];
                onward = Routes.TurnBackSeconds + Math.Min(cost[back] + plus, other != null ? other[back] + otherPlus : double.PositiveInfinity);
            }
            return Math.Min(best, (a.Length - s) / speed + onward);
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
                if (c.Mid)
                {
                    // In the lane down the middle of the road: in nobody's way, but where it is still pulling out of its lane.
                    if (c.Ghost2Lane >= 0 && c.Ghost2Lane != c.GhostLane)
                    {
                        byLane[c.Ghost2Lane].Add(c);
                        byLaneUsed.Add(c.Ghost2Lane);
                    }
                    if (c.GhostLane < 0) continue;
                    byLane[c.GhostLane].Add(c);
                    byLaneUsed.Add(c.GhostLane);
                    continue;
                }
                byLane[into].Add(c);
                byLaneUsed.Add(into);
                if (c.Ghost2Lane >= 0 && c.Ghost2Lane != into && c.Ghost2Lane != c.GhostLane)
                {
                    byLane[c.Ghost2Lane].Add(c);
                    byLaneUsed.Add(c.Ghost2Lane);
                }
                if (c.GhostLane >= 0 && c.GhostLane != into)
                {
                    byLane[c.GhostLane].Add(c);
                    byLaneUsed.Add(c.GhostLane);
                }
                else if (c.GhostLane < 0 && c.LcOut >= 0 && c.LcOut != into && c.ChangingLanes)
                {
                    // Halfway out of the lane it is leaving, with its tail still in it.
                    byLane[c.LcOut].Add(c);
                    byLaneUsed.Add(c.LcOut);
                }
            }
            byLaneBuilt = true;
        }

        /// <summary>Whether a car can pull out at a door without anyone having to brake hard for it.</summary>
        private bool DoorClear(Door door, double s, double wait)
        {
            return LaneClear(door.Lane, s, wait);
        }

        /// <summary>Whether a car can come into a lane at a place along it without anyone having to brake hard for it, so many seconds from now.</summary>
        private bool LaneClear(int lane, double s, double wait)
        {
            if (!byLaneBuilt) SortByLane();
            byLaneUsed.Add(lane);
            foreach (Car c in byLane[lane])
            {
                double at;
                if (c.Lane == lane) at = c.S;
                else if (c.GhostLane == lane) at = c.S + c.GhostOff;
                else if (c.Ghost2Lane == lane) at = c.S + c.Ghost2Off;
                else if (c.LcOut == lane)
                {
                    // Most of the way into the next lane: only its own length is in the way now.
                    // (A car was set down on the tail of one the moment it was halfway over.)
                    if (Math.Abs(s - (c.S + c.GhostOff)) < c.Len / 2 + 5) return false;
                    continue;
                }
                else
                {
                    // Someone still in the junction behind, about to come into this lane.
                    Lane on = Lanes[c.Lane];
                    if (on.Kind != LaneKind.Connector || on.Next != lane) continue;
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
        /// Or, on the far side of the road from a door that can be turned across to, how far to
        /// where it will turn off (across is then true).
        /// </summary>
        private double ToDoor(Car car)
        {
            bool across;
            return ToDoor(car, out across);
        }

        private double ToDoor(Car car, out bool across)
        {
            across = false;
            Door door = Doors[car.Door];
            double direct = AlongTo(car, door.Lane, door.S);
            if (!double.IsNaN(direct) || door.Across < 0 || car.NoAcross || !LeftTurns) return direct;
            double over = AlongTo(car, door.Across, car.Mid && !car.MidOut ? car.MidTo : AcrossAt(car, door));
            across = !double.IsNaN(over);
            return over;
        }

        /// <summary>How far ahead of a car a place on a lane is, if the car is in that lane or another of the same side of the same road. NaN if not.</summary>
        private double AlongTo(Car car, int laneId, double s)
        {
            if (car.Lane == laneId) return s - car.S;
            Lane lane = Lanes[car.Lane], doors = Lanes[laneId];
            if (lane.Kind != LaneKind.Road || lane.ApproachNode != doors.ApproachNode || lane.ApproachArm != doors.ApproachArm) return double.NaN;
            // In another lane of the same road: judged from where the place is on the ground.
            PathPose there = doors.Path.At(s);
            double dx = there.X - car.Cx, dy = there.Y - car.Cy;
            if (dx * dx + dy * dy > 90 * 90) return double.NaN;
            PathPose p = lane.Path.At(car.S);
            double along = dx * Math.Cos(p.H) + dy * Math.Sin(p.H), sideways = Math.Abs(-dx * Math.Sin(p.H) + dy * Math.Cos(p.H));
            return sideways < 12 ? along : double.NaN;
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
            bool across, viaMiddle = false;
            if (car.MidOut) return false;
            double to = ToDoor(car, out across);
            if (double.IsNaN(to) || !car.DoorAhead) return false;
            Door door = Doors[car.Door];
            if (across)
            {
                // From over the road: when it has come to where it turns off, and there is a gap to turn across.
                if (to > 1) return false;
                if (to < -4)
                {
                    // Gone by. Round again. (From the middle of the road it has first to get back into its lane: PerceiveMiddle.)
                    if (car.Mid) return false;
                    GiveUpPlace(car);
                    car.DoorAhead = false;
                    return false;
                }
                if (car.Berth == -2) KeepPlace(car);
                if (!CrossClear(door, CrossingAt(door, car.Berth), CrossInTime, car, car.AcrossWait)) return false;
                viaMiddle = car.Mid || Lanes[car.Lane].Slot < 0;
                if (!viaMiddle && MiddleInTheWay(car, door)) return false;
                LeftTurnsIn++;
                if (viaMiddle) LeftTurnsFromMiddle++;
            }
            else if (to > 0.5)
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
                // A place on the driveway there, if one is free; otherwise the car is out of sight until it leaves. (One
                // that came from over the road was given its place before it turned.)
                if (car.Berth != -2) place = car.Berth;
                else
                {
                    place = FreePlace(at);
                    if (place >= 0 && !Doors[at].Garage) placeTaken[at][place] = car.Resident;
                }
            }
            else
            {
                r.State = ResidentState.Home;
                r.Place = -1;
                r.Until = Time + HomeStay * (0.5 + Rng.Next());
                place = r.HomeSpot;
            }
            Park(car.Resident, at, place, false);
            if (across && place >= 0 && Doors[at].Berths[place].Cross != null && r.Roll == 1)
            {
                // Round across the road and in, from where it left its lane.
                r.Roll = 3;
                r.ViaMiddle = viaMiddle && Doors[at].Berths[place].Mid != null;
                // (A car that had to stop late, a little past where the way in sets out, joins it that far along: it was
                // set back at the start, up to three meters behind where it stood.)
                r.Along = Math.Max(0, -to);
                Stand(r, Doors[at]);
            }
            return true;
        }
    }
}
