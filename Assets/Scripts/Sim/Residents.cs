using System;
using System.Collections.Generic;

namespace Traffic.Sim
{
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
        /// The seconds a resident stays at home between drives, and stays out, each give or take half.
        /// With these about a quarter of the cars are on the road at once; much shorter and a small town of stop signs chokes.
        /// </summary>
        public double HomeStay = 240, AwayStay = 150;
        /// <summary>Drives finished at the door they were heading for; the seconds they took in all, and would have on empty roads.</summary>
        public int ResidentTrips;
        public double ResidentSeconds, ResidentIdeal;
        /// <summary>Drives that ended anywhere else: the car left the map, or was towed. Its owner is put back at home.</summary>
        public int ResidentsLost;
        /// <summary>How many residents are on the road just now.</summary>
        public int ResidentsOut;

        /// <summary>How fast a car is going as it turns in at a door, m/s (about 8 mph), and how far to the side of its lane it is then.</summary>
        private const double DoorSpeed = 3.5, DoorAside = 2.4;
        /// <summary>The cars a home of one, two and three squares keeps.</summary>
        private static readonly int[] CarsAtHome = { 0, 1, 3, 8 };

        /// <summary>
        /// Give every lot a door on the road that serves it, and every home its cars: each then
        /// drives out and back for as long as the simulation runs. A lot no road lane comes near
        /// enough to (or only a highway, a bridge or a tunnel) gets no door and keeps no cars.
        /// </summary>
        public void Settle(double carsPerHome = 1)
        {
            Doors.Clear();
            Residents.Clear();
            if (World.Lots.Count == 0) return;
            DropBack = true;
            // Every few meters along every lane a lot could open on to, sorted into squares of ground so that each lot
            // only looks at the road near it.
            const double cell = 40, step = 4;
            var near = new Dictionary<long, List<KeyValuePair<int, double>>>();
            foreach (Lane lane in Lanes)
            {
                if (lane.Kind != LaneKind.Road || lane.Peak != 0 || lane.Length < 30 || lane.SpeedLimit > 22) continue;
                if (lane.Connectors == null && !lane.IsExit) continue;
                // Clear of the junction at each end, so that a car pulling out can be seen coming and one turning in is not in the way of the stop line.
                for (double s = 12; s <= lane.Length - 12; s += step)
                {
                    PathPose p = lane.Path.At(s);
                    long key = CellKey((int)Math.Floor(p.X / cell), (int)Math.Floor(p.Y / cell));
                    List<KeyValuePair<int, double>> list;
                    if (!near.TryGetValue(key, out list)) near[key] = list = new List<KeyValuePair<int, double>>();
                    list.Add(new KeyValuePair<int, double>(lane.Id, s));
                }
            }
            var doorOf = new int[World.Lots.Count];
            for (int i = 0; i < World.Lots.Count; i++)
            {
                Lot lot = World.Lots[i];
                doorOf[i] = -1;
                // From the middle of its front, the side that faces its road.
                double half = lot.Size * EditableMap.ZoneSquare / 2;
                var front = new Vec(lot.Middle.X + Math.Cos(lot.Facing) * half, lot.Middle.Y + Math.Sin(lot.Facing) * half);
                double reach = (EditableMap.ZoneReach + 1) * EditableMap.ZoneSquare, best = reach * reach;
                int cx = (int)Math.Floor(front.X / cell), cy = (int)Math.Floor(front.Y / cell), span = (int)Math.Ceiling(reach / cell);
                Door door = null;
                for (int x = cx - span; x <= cx + span; x++)
                {
                    for (int y = cy - span; y <= cy + span; y++)
                    {
                        List<KeyValuePair<int, double>> list;
                        if (!near.TryGetValue(CellKey(x, y), out list)) continue;
                        foreach (KeyValuePair<int, double> at in list)
                        {
                            PathPose p = Lanes[at.Key].Path.At(at.Value);
                            double d = (p.X - front.X) * (p.X - front.X) + (p.Y - front.Y) * (p.Y - front.Y);
                            if (d >= best) continue;
                            best = d;
                            // Which side of the lane the lot lies on: to the right of the way the lane runs, or the left.
                            double across = -Math.Sin(p.H) * (lot.Middle.X - p.X) + Math.Cos(p.H) * (lot.Middle.Y - p.Y);
                            door = new Door { Lot = i, Kind = lot.Kind, Lane = at.Key, S = at.Value, At = new Vec(p.X, p.Y), Side = across > 0 ? -1 : 1 };
                        }
                    }
                }
                if (door == null) continue;
                doorOf[i] = Doors.Count;
                Doors.Add(door);
            }
            for (int i = 0; i < World.Lots.Count; i++)
            {
                Lot lot = World.Lots[i];
                if (lot.Kind != ZoneKind.Residential || doorOf[i] < 0) continue;
                int cars = (int)Math.Round(CarsAtHome[Math.Max(1, Math.Min(lot.Size, 3))] * carsPerHome);
                for (int k = 0; k < Math.Max(cars, carsPerHome > 0 ? 1 : 0); k++)
                {
                    // They do not all leave at once.
                    Residents.Add(new Resident { Home = doorOf[i], Until = Time + Rng.Next() * HomeStay * 1.5 });
                }
            }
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
                    if (!r.Car.Gone)
                    {
                        onRoad++;
                        continue;
                    }
                    // Its car left the road somewhere other than its door: off the map by a wrong turn, or on a tow truck.
                    ResidentsLost++;
                    r.Car = null;
                    r.State = ResidentState.Home;
                    r.Until = Time + HomeStay * (0.5 + Rng.Next());
                    continue;
                }
                if (Time < r.Until) continue;
                // Working out the way to a door for the first time takes a fraction of a millisecond, and at the start
                // everybody wants one at once: no more than a few in any one step, and the rest set off a moment later.
                if (Routes.LaneTables - tables >= TablesAStep)
                {
                    r.Until = Time + Dt;
                    continue;
                }
                bool leaving = r.State == ResidentState.Home;
                Door from = Doors[leaving ? r.Home : r.Place];
                int to = leaving ? PickPlace(from) : r.Home;
                if (to < 0)
                {
                    // Nowhere to go that it can get to: look again when the roads may have changed.
                    r.Until = Time + 20;
                    continue;
                }
                if (Cars.Count >= MaxCars || !DoorClear(from))
                {
                    r.Until = Time + 1;
                    continue;
                }
                Car car = AddCar(from.Lane, from.S, 0, Vary(ArrivalDriver ?? DriverParams.Normal, ArrivalVariation));
                // It comes out from beside the road and into its lane, as a car changing lanes comes over.
                car.Lat = car.LcFrom = from.Side * DoorAside;
                car.LcT = 0;
                car.LcDur = 2.5;
                car.Resident = i;
                car.Door = to;
                car.Born = Time;
                car.Turn = PickTurn(car, Lanes[car.Lane]);
                UpdatePose(car);
                byLane[from.Lane].Add(car);
                r.Car = car;
                r.Place = leaving ? to : r.Place;
                r.Began = Time;
                r.Ideal = DriveTime(from, Doors[to]);
                r.State = leaving ? ResidentState.Out : ResidentState.Back;
                onRoad++;
            }
            ResidentsOut = onRoad;
        }

        /// <summary>Somewhere for a resident to go from a door: a shop or a place of work that can be driven to, and back from. -1 if there is none.</summary>
        private int PickPlace(Door from)
        {
            // A few tries at random are enough: most places can be reached, and working out every way to every door for nothing would not be.
            for (int tries = 0; tries < 6; tries++)
            {
                int pick = (int)(Rng.Next() * Doors.Count);
                if (pick >= Doors.Count) pick = Doors.Count - 1;
                Door to = Doors[pick];
                if (to.Kind != ZoneKind.Commercial && to.Kind != ZoneKind.Industrial) continue;
                if (double.IsInfinity(DriveTime(from, to)) || double.IsInfinity(DriveTime(to, from))) continue;
                return pick;
            }
            return -1;
        }

        /// <summary>The seconds from one door to another on empty roads. Infinity if there is no way.</summary>
        public double DriveTime(Door from, Door to)
        {
            Lane a = Lanes[from.Lane], b = Lanes[to.Lane];
            if (from.Lane == to.Lane && to.S > from.S) return (to.S - from.S) / Math.Max(a.SpeedLimit, 1);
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
            return (a.Length - from.S) / Math.Max(a.SpeedLimit, 1) + onward + to.S / Math.Max(b.SpeedLimit, 1);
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
        private bool DoorClear(Door door)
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
                double behind = door.S - at;
                if (behind < 0 ? -behind < c.Len / 2 + 9 : behind < c.Len / 2 + 10 + c.V * 3 + c.V * c.V / 6) return false;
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
            if (r.State == ResidentState.Out)
            {
                r.State = ResidentState.Away;
                r.Until = Time + AwayStay * (0.5 + Rng.Next());
            }
            else
            {
                r.State = ResidentState.Home;
                r.Place = -1;
                r.Until = Time + HomeStay * (0.5 + Rng.Next());
            }
            return true;
        }
    }
}
