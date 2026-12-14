using System.Collections.Generic;
using Traffic.Art;
using Traffic.Sim;
using UnityEngine;

namespace Traffic.Lab
{
    /// <summary>
    /// Draws the zones: the squares the player has painted, tinted in the zone's color (red for
    /// residential, blue for commercial, yellow for industrial, as they chose), a patch of
    /// ground under each lot, a driveway of concrete from the road to each lot that has one, the
    /// alleys that the lots deeper in share, parking bays painted behind the shops, hedges round
    /// the homes' yards, and one building standing on every lot.
    /// The buildings are Kenney's City Kit models, and others made in code to stand beside them
    /// (Tools/BakeArt/made.py: row houses, towers of homes, gas stations, restaurants, offices,
    /// workshops, factories), all baked into the art file by Tools/BakeArt/bake.py: named for their
    /// zone and how many squares their lot is across, with the front toward +x. A kit building is
    /// one unit across its footprint and is given EditableMap.LotFill of its lot; one made in code
    /// can be wider, up to the whole lot. A lot picks one by its own number, so the same lot
    /// always has the same building. If the art file is missing, plain blocks
    /// stand in. None of this has been seen in Unity by its author: sizes and tints are first guesses.
    /// </summary>
    public sealed class ZoneView
    {
        /// <summary>The zones' colors, by ZoneKind.</summary>
        public static readonly int[] ZoneColors = { 0xe7edf0, 0xe0483f, 0x3f7fe0, 0xf2c230 };
        private static readonly string[] Prefix = { "", "res/", "com/", "ind/" };

        private readonly GameObject builtTint;
        // Kept for when a home grows while the traffic runs: its building is stood again, and the driveways paved again.
        private readonly World world;
        private readonly Transform root;
        private Transform parent;
        private GameObject[] buildings;
        private GameObject drivesObject;
        private readonly Dictionary<string, List<ArtModel>> shelves = new Dictionary<string, List<ArtModel>>();
        private readonly Material[][] paints = new Material[ArtKit.RoofSchemes][];
        /// <summary>The same paint with soot on it, for a works.</summary>
        private Material[] sooty;
        private readonly WorksView works;

        /// <summary>Let what moves here move: the smoke over the works.</summary>
        public void Update(float now, float night)
        {
            if (works != null) works.Update(now, night);
        }

        /// <summary>
        /// Whether the squares that have buildings on them show their zone's color too. They do
        /// while the zone tool is out, so the player can see what is zoned; otherwise only the
        /// squares still waiting for a road are tinted.
        /// </summary>
        public bool ShowAll
        {
            set { if (builtTint != null) builtTint.SetActive(value); }
        }

        public ZoneView(World world, Transform root)
        {
            this.world = world;
            this.root = root;
            if (world.ZonedSquares.Count == 0) return;
            float side = (float)EditableMap.ZoneSquare;

            // The tint: a flat patch on every zoned square, strong where nothing is built yet.
            var waiting = new TintBuilder();
            var built = new TintBuilder();
            foreach (ZonedSquare sq in world.ZonedSquares)
            {
                Color c = MeshKit.Hex(ZoneColors[(int)sq.Kind]);
                Vec middle = EditableMap.SquareMiddle(sq.I, sq.J);
                if (sq.Built) built.Square(middle, side * 0.5f, new Color(c.r, c.g, c.b, 0.3f));
                else waiting.Square(middle, side * 0.46f, new Color(c.r, c.g, c.b, 0.5f));
            }
            if (waiting.Count > 0) MeshKit.Spawn("Zoned squares", waiting.Build(), MeshKit.Shade, root, false).GetComponent<MeshRenderer>().receiveShadows = false;
            if (built.Count > 0)
            {
                builtTint = MeshKit.Spawn("Zoned squares, built on", built.Build(), MeshKit.Shade, root, false);
                builtTint.GetComponent<MeshRenderer>().receiveShadows = false;
                builtTint.SetActive(false);
            }

            // The ground of each lot: a lawn for a home, pavement for a shop or a works.
            var lawns = new SurfaceBuilder(6);
            var yards = new SurfaceBuilder(6);
            var grime = new SurfaceBuilder(6);
            foreach (Lot lot in world.Lots)
            {
                // The whole lot, the yard behind the building included. It lies under the roads' own surface (0.03), so
                // that where a wide road reaches a little over the edge of a square the road is what shows.
                Vec low, high;
                lot.Ground(out low, out high);
                const double edge = 0.9;
                var ring = new List<Vec>
                {
                    new Vec(low.X + edge, low.Y + edge), new Vec(high.X - edge, low.Y + edge),
                    new Vec(high.X - edge, high.Y - edge), new Vec(low.X + edge, high.Y - edge), new Vec(low.X + edge, low.Y + edge),
                };
                (lot.Kind == ZoneKind.Residential ? lawns : lot.Kind == ZoneKind.Industrial ? grime : yards).Fan(new Vec((low.X + high.X) / 2, (low.Y + high.Y) / 2), ring, 0.022f);
            }
            if (world.Lots.Count > 0)
            {
                MeshKit.Spawn("Lawns", lawns.Build(), MeshKit.Lit(MeshKit.Hex(0x6fa456), 0.02f), root, false);
                MeshKit.Spawn("Yards", yards.Build(), MeshKit.Lit(MeshKit.Hex(0x9a9d9f), 0.05f), root, false);
                // A works stands on darker, dirtier ground than a shop does.
                if (!grime.Empty) MeshKit.Spawn("Works yards", grime.Build(), MeshKit.Lit(MeshKit.Hex(0x77736b), 0.03f), root, false);
            }

            // Driveways: a short straight strip of concrete square off the road, as far in as its car stands; and the way
            // down the side of a shop to the car park behind it (Driveways, in the simulation, says where). They lie just
            // over the lawn. Where a strip would reach on to the road it is held back to the road's edge, so the mouth is
            // flush with it and the paint is not covered. Alleys, which lots behind others share, are a little wider and a
            // shade darker, and each stretch is paved once.
            if (world.Doors != null)
            {
                var alleys = new SurfaceBuilder(5);
                foreach (Alley alley in world.Alleys) Pave(alleys, world, alley.Line, 1.6, alley.Lane, alley.Side, 0.042f);
                if (!alleys.Empty) MeshKit.Spawn("Alleys", alleys.Build(), MeshKit.Lit(MeshKit.Hex(0x8f8f8a), 0.05f), root, false);
                PaveDrives();
            }

            // The yards (Yards, in the simulation, says where): a car park marked out behind each shop, in the same paint as
            // the roads, lying on the lot's pavement and under any driveway or alley; and a clipped hedge round each home's.
            var bays = new FlatBuilder();
            int stripes = 0;
            foreach (Vec[] line in Yards.Stripes(world))
            {
                bays.Line(line, 0.16, 0.03f);
                stripes++;
            }
            if (stripes > 0) MeshKit.Spawn("Parking bays", bays.Build(), MeshKit.Lit(MeshKit.Hex(0xe9e6dc), 0), root, false);
            var hedges = new CanopyBuilder();
            int hedge = 0;
            foreach (Vec[] run in Yards.Hedges(world))
            {
                hedges.Hedge(run[0], run[1], 0.42f, 0.3f, 1.15f, hedge % ArtKit.SummerLeaves, hedge * 7 + 5);
                hedge++;
            }
            if (!hedges.Empty) MeshKit.Spawn("Hedges", hedges.Build(), ArtKit.Canopy, root, true);

            // What stands about the works, and the smoke from their stacks.
            works = new WorksView(world, root);

            // The buildings.
            parent = new GameObject("Buildings").transform;
            parent.SetParent(root, false);
            buildings = new GameObject[world.Lots.Count];
            for (int i = 0; i < world.Lots.Count; i++) buildings[i] = Stand(world.Lots[i]);
        }

        /// <summary>
        /// A home has grown a level (Simulation.Growth): its new building takes the old one's place,
        /// and the places its new cars stand in are paved.
        /// </summary>
        public void Grow(int lot)
        {
            if (buildings == null || lot < 0 || lot >= buildings.Length) return;
            // The building's shape is shared and kept; only this one's place in the scene goes.
            if (buildings[lot] != null) Object.Destroy(buildings[lot]);
            buildings[lot] = Stand(world.Lots[lot]);
            if (drivesObject != null)
            {
                Object.Destroy(drivesObject.GetComponent<MeshFilter>().sharedMesh);
                Object.Destroy(drivesObject);
                drivesObject = null;
            }
            PaveDrives();
        }

        /// <summary>
        /// Each lot's own pavement: the short straight driveways, of which a home has one for each
        /// car it keeps so far (Driveways.Open), and the way round to a car park.
        /// </summary>
        private void PaveDrives()
        {
            var drives = new SurfaceBuilder(5);
            foreach (Door door in world.Doors)
            {
                // A home's places are laid for as many cars as it will ever have, one strip to a place: only those in use are paved.
                bool home = door.Kind == ZoneKind.Residential && !door.ByAlley && !door.Bays && !door.SharedDrive;
                int open = home ? Driveways.Open(world.Lots[door.Lot], door) : door.Strips.Count;
                for (int k = 0; k < door.Strips.Count && k < open; k++) Pave(drives, world, door.Strips[k].Line, door.Strips[k].Half, door.Strips[k].Lane, door.Side, 0.045f);
            }
            if (!drives.Empty) drivesObject = MeshKit.Spawn("Driveways", drives.Build(), MeshKit.Lit(MeshKit.Hex(0xb9b6ac), 0.05f), root, false);
        }

        /// <summary>Stand a lot's building: the model for its zone, size and level that its own number picks.</summary>
        private GameObject Stand(Lot lot)
        {
            string key = Prefix[(int)lot.Kind] + lot.Size + "/";
            List<ArtModel> models;
            if (!shelves.TryGetValue(key, out models))
            {
                models = ArtKit.Named(key);
                shelves[key] = models;
            }
            // As big as its lot gives it, and where Driveways has stood it: back from the road, or to one side, where
            // that was needed to leave room for cars or to keep it off a road's pavement.
            float across = (float)lot.Unit;
            GameObject go;
            int pick = Footprints.Pick(lot.Kind, lot.Size, lot.Level, lot.Seed);
            if (models.Count > 0 && pick >= 0 && pick < models.Count)
            {
                ArtModel model = models[pick];
                // A house from the kit has its roof in one of a few colors, by the lot's own number: the kit's are all the
                // same green. (Not the buildings made in code, whose green is their trees and awnings.)
                bool kit = Footprints.Kit[((int)lot.Kind - 1) * 3 + lot.Size - 1][pick];
                int roof = lot.Kind == ZoneKind.Residential && kit ? (lot.Seed >> 4) % ArtKit.RoofSchemes : 0;
                if (paints[roof] == null) paints[roof] = new[] { ArtKit.Roofed(roof), ArtKit.Roofed(roof) };
                Material[] paint = paints[roof];
                if (lot.Kind == ZoneKind.Industrial)
                {
                    // A works is the color it was painted with years of soot on it: the player asked for industry to look dirtier.
                    if (sooty == null)
                    {
                        sooty = new[] { new Material(paints[0][0]), new Material(paints[0][1]) };
                        foreach (Material m in sooty) m.color = new Color(0.78f, 0.74f, 0.68f, 1);
                    }
                    paint = sooty;
                }
                go = MeshKit.Spawn(model.Name, ArtKit.MeshOf(model), paint[0], parent);
                go.GetComponent<MeshRenderer>().sharedMaterials = paint;
                go.transform.localScale = new Vector3(across, across, across);
                go.transform.position = MeshKit.ToWorld(lot.Stand.X, lot.Stand.Y, 0.04f);
            }
            else
            {
                // No art: a plain block in the zone's color, taller on a bigger lot and as it grows.
                float tall = (lot.Size == 1 ? 6 : lot.Size == 2 ? 14 : 36) * (1 + 0.8f * lot.Level);
                go = MeshKit.Spawn("Building", MeshKit.Box(across, tall, across * 0.8f), MeshKit.Lit(Color.Lerp(MeshKit.Hex(ZoneColors[(int)lot.Kind]), Color.white, 0.55f), 0.1f), parent);
                go.transform.position = MeshKit.ToWorld(lot.Stand.X, lot.Stand.Y, tall / 2);
            }
            go.transform.rotation = MeshKit.Heading(lot.Facing);
            return go;
        }

        /// <summary>
        /// A strip of pavement along a line, so wide each side of it. Where it would reach on to
        /// the road it opens on to (a lane, and the side of that lane it is on; -1 for none) its
        /// edge is held back to the road's edge.
        /// </summary>
        private static void Pave(SurfaceBuilder builder, World world, IList<Vec> line, double halfWide, int lane, int side, float height)
        {
            if (line.Count < 2) return;
            var middle = new List<Vec>(line);
            Vec[] left = Geo.Offset(middle, halfWide), right = Geo.Offset(middle, -halfWide);
            if (lane >= 0)
            {
                LanePath path = world.Lanes[lane].Path;
                const double roadEdge = NetworkBuilder.LaneW / 2 + 0.25;
                foreach (Vec[] edge in new[] { left, right })
                {
                    for (int i = 0; i < edge.Length; i++)
                    {
                        Projection on = path.Project(edge[i].X, edge[i].Y);
                        if (on.D >= roadEdge) continue;
                        PathPose at = path.At(on.S);
                        // Out to the edge, on the side of the lane the lot is on.
                        edge[i] = new Vec(at.X + System.Math.Sin(at.H) * side * roadEdge, at.Y - System.Math.Cos(at.H) * side * roadEdge);
                    }
                }
            }
            builder.Strip(left, right, height);
        }

        /// <summary>Flat squares on the ground, each a color of its own, gathered into one mesh.</summary>
        private sealed class TintBuilder
        {
            private readonly List<Vector3> verts = new List<Vector3>();
            private readonly List<Color> colors = new List<Color>();
            private readonly List<int> tris = new List<int>();

            public int Count => verts.Count;

            public void Square(Vec middle, float half, Color color)
            {
                int first = verts.Count;
                verts.Add(MeshKit.ToWorld(middle.X - half, middle.Y - half, 0.06f));
                verts.Add(MeshKit.ToWorld(middle.X + half, middle.Y - half, 0.06f));
                verts.Add(MeshKit.ToWorld(middle.X + half, middle.Y + half, 0.06f));
                verts.Add(MeshKit.ToWorld(middle.X - half, middle.Y + half, 0.06f));
                for (int i = 0; i < 4; i++) colors.Add(color);
                tris.Add(first); tris.Add(first + 2); tris.Add(first + 1);
                tris.Add(first); tris.Add(first + 3); tris.Add(first + 2);
            }

            public Mesh Build()
            {
                var mesh = new Mesh { name = "Zone tint" };
                if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(verts);
                mesh.SetColors(colors);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
