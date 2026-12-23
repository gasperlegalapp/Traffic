using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Traffic.Art;
using Traffic.Sim;

namespace Traffic.Tests
{
    /// <summary>
    /// Checks the baked art file the game loads. These live here, outside Assets, because
    /// they read a file from the repository, which Unity's own test runner would not find.
    /// </summary>
    public class ArtFileTests
    {
        private static ArtFile Load()
        {
            string dir = TestContext.CurrentContext.TestDirectory;
            while (dir != null && !File.Exists(Path.Combine(dir, "Assets", "Resources", "Art", "models.bytes"))) dir = Path.GetDirectoryName(dir);
            Assert.That(dir, Is.Not.Null, "models.bytes was not found");
            return ArtFile.Read(File.ReadAllBytes(Path.Combine(dir, "Assets", "Resources", "Art", "models.bytes")));
        }

        [Test]
        public void HoldsVehiclesTreesBushesAndRocks()
        {
            ArtFile file = Load();
            foreach (string kind in new[] { "car/", "truck/", "tree/", "pine/", "bush/", "rock/" })
            {
                Assert.That(file.Models.Exists(m => m.Name.StartsWith(kind)), kind + " models are missing");
            }
        }

        [Test]
        public void VehiclesFitTheSpaceTheSimulationGivesThem()
        {
            foreach (ArtModel m in Load().Models)
            {
                VehicleSpec spec = m.Name.StartsWith("car/") ? VehicleSpec.Of(VehicleKind.Car) : m.Name.StartsWith("truck/") ? VehicleSpec.Of(VehicleKind.Truck) : null;
                if (spec == null) continue;
                // Models keep their own proportions, so they are not exactly the simulation's size.
                // None may be longer, or it would poke into the car ahead; none should be much shorter or wider.
                Assert.That(m.SizeX, Is.LessThanOrEqualTo(spec.Len + 0.01), m.Name + " is longer than the simulation allows");
                Assert.That(m.SizeX, Is.GreaterThan(spec.Len - 0.75), m.Name + " is much shorter than the simulation's vehicle");
                Assert.That(m.SizeZ, Is.EqualTo(spec.Wid).Within(0.4), m.Name + " width");
                // Centered, standing on the ground, with paint to take the car's color.
                double minX = double.MaxValue, maxX = double.MinValue, minY = double.MaxValue;
                for (int i = 0; i < m.Count; i++)
                {
                    minX = Math.Min(minX, m.Positions[i * 3]);
                    maxX = Math.Max(maxX, m.Positions[i * 3]);
                    minY = Math.Min(minY, m.Positions[i * 3 + 1]);
                }
                Assert.That(maxX, Is.EqualTo(-minX).Within(0.01), m.Name + " is not centered");
                Assert.That(minY, Is.EqualTo(0).Within(0.01), m.Name + " is not on the ground");
                Assert.That(m.Paint.Length, Is.GreaterThan(100), m.Name + " has no paint");
            }
        }

        [Test]
        public void EveryTriangleIsSoundAndFacesOutward()
        {
            ArtFile file = Load();
            foreach (ArtModel m in file.Models)
            {
                for (int i = 0; i < m.Count; i++)
                {
                    Assert.That(m.Slots[i] >= ArtFile.Leaf || m.Slots[i] < file.PaletteCount, m.Name + " uses a color that is not in the palette");
                    double nx = m.Normals[i * 3], ny = m.Normals[i * 3 + 1], nz = m.Normals[i * 3 + 2];
                    Assert.That(Math.Sqrt(nx * nx + ny * ny + nz * nz), Is.EqualTo(1).Within(0.01), m.Name + " has a normal that is not unit length");
                }
                foreach (int[] list in new[] { m.Paint, m.Rest })
                {
                    Assert.That(list.Length % 3, Is.EqualTo(0));
                    for (int t = 0; t < list.Length; t += 3)
                    {
                        int a = list[t], b = list[t + 1], c = list[t + 2];
                        Assert.That(a < m.Count && b < m.Count && c < m.Count, m.Name + " has a triangle that points past its corners");
                        // Unity shows the side that cross(b - a, c - a) points out of; that should be the side the normals are on.
                        double ux = m.Positions[b * 3] - m.Positions[a * 3], uy = m.Positions[b * 3 + 1] - m.Positions[a * 3 + 1], uz = m.Positions[b * 3 + 2] - m.Positions[a * 3 + 2];
                        double vx = m.Positions[c * 3] - m.Positions[a * 3], vy = m.Positions[c * 3 + 1] - m.Positions[a * 3 + 1], vz = m.Positions[c * 3 + 2] - m.Positions[a * 3 + 2];
                        double fx = uy * vz - uz * vy, fy = uz * vx - ux * vz, fz = ux * vy - uy * vx;
                        double facing = fx * (m.Normals[a * 3] + m.Normals[b * 3] + m.Normals[c * 3]) + fy * (m.Normals[a * 3 + 1] + m.Normals[b * 3 + 1] + m.Normals[c * 3 + 1]) + fz * (m.Normals[a * 3 + 2] + m.Normals[b * 3 + 2] + m.Normals[c * 3 + 2]);
                        Assert.That(facing, Is.GreaterThanOrEqualTo(-1e-6), m.Name + " has a triangle facing inward");
                    }
                }
            }
        }

        [Test]
        public void CarsPointTheirNoseAlongX()
        {
            // The headlights are the only strong yellow on the sedan, so they show which end is the front.
            ArtFile file = Load();
            ArtModel sedan = file.Models.Find(m => m.Name == "car/sedan");
            double front = 0, back = 0;
            for (int i = 0; i < sedan.Count; i++)
            {
                if (sedan.Slots[i] >= ArtFile.Leaf) continue;
                int r = file.Palette[sedan.Slots[i] * 3], g = file.Palette[sedan.Slots[i] * 3 + 1], b = file.Palette[sedan.Slots[i] * 3 + 2];
                if (r > 200 && g > 150 && b < 120)
                {
                    if (sedan.Positions[i * 3] > 0) front++;
                    else back++;
                }
            }
            Assert.That(front, Is.GreaterThan(0), "no headlights found");
            Assert.That(back, Is.EqualTo(0), "headlights at the back");
        }

        [Test]
        public void EveryZoneHasBuildingsOfEverySize()
        {
            ArtFile file = Load();
            string[] zones = { "", "res", "com", "ind" };
            for (int zone = 1; zone <= 3; zone++)
            {
                foreach (int size in new[] { 1, 2, 3 })
                {
                    var some = file.Models.FindAll(m => m.Name.StartsWith(zones[zone] + "/" + size + "/"));
                    Assert.GreaterOrEqual(some.Count, 6, zones[zone] + " lots " + size + " squares across");
                    foreach (ArtModel m in some)
                    {
                        float lowest = float.MaxValue, reach = 0;
                        for (int i = 0; i < m.Count; i++)
                        {
                            lowest = Math.Min(lowest, m.Positions[i * 3 + 1]);
                            reach = Math.Max(reach, Math.Max(Math.Abs(m.Positions[i * 3]), Math.Abs(m.Positions[i * 3 + 2])));
                        }
                        // Standing on the ground, a unit across or more, and never past the edge of its lot once the game has sized it.
                        Assert.AreEqual(0, lowest, 0.001, m.Name);
                        Assert.GreaterOrEqual(Math.Max(m.SizeX, m.SizeZ), 0.99, m.Name);
                        Assert.Less(reach * EditableMap.LotFill[zone, size], 0.49, m.Name + " stays on its lot");
                        Assert.Greater(m.Rest.Length, 300, m.Name);
                        Assert.Less(m.Count, 12000, m.Name + " is light enough to stand on a hundred lots");
                    }
                }
            }
        }

        [Test]
        public void TheSimulationKnowsTheGroundEachBuildingCovers()
        {
            // Footprints is written by the bake beside the art file. The simulation parks cars round the buildings by it,
            // and the game picks a lot's building from the file: the two have to list the same models in the same order.
            ArtFile file = Load();
            string[] zones = { "", "res", "com", "ind" };
            for (int zone = 1; zone <= 3; zone++)
            {
                for (int size = 1; size <= 3; size++)
                {
                    var models = file.Models.FindAll(m => m.Name.StartsWith(zones[zone] + "/" + size + "/"));
                    double[][] known = Footprints.All[(zone - 1) * 3 + size - 1];
                    Assert.AreEqual(models.Count, known.Length, zones[zone] + "/" + size + ": bake the art again (python3 Tools/BakeArt/bake.py)");
                    for (int k = 0; k < models.Count; k++)
                    {
                        double x0 = double.MaxValue, x1 = double.MinValue, z0 = double.MaxValue, z1 = double.MinValue;
                        for (int i = 0; i < models[k].Count; i++)
                        {
                            x0 = Math.Min(x0, models[k].Positions[i * 3]);
                            x1 = Math.Max(x1, models[k].Positions[i * 3]);
                            z0 = Math.Min(z0, models[k].Positions[i * 3 + 2]);
                            z1 = Math.Max(z1, models[k].Positions[i * 3 + 2]);
                        }
                        Assert.AreEqual(x0, known[k][0], 0.002, models[k].Name);
                        Assert.AreEqual(x1, known[k][1], 0.002, models[k].Name);
                        Assert.AreEqual(z0, known[k][2], 0.002, models[k].Name);
                        Assert.AreEqual(z1, known[k][3], 0.002, models[k].Name);
                    }
                    int[] levels = Footprints.Levels[(zone - 1) * 3 + size - 1];
                    Assert.AreEqual(models.Count, levels.Length);
                    // The kits' own models come first in the file, and those made in code after them.
                    bool[] kit = Footprints.Kit[(zone - 1) * 3 + size - 1];
                    Assert.AreEqual(models.Count, kit.Length);
                    Assert.IsTrue(kit[0]);
                    for (int k = 1; k < kit.Length; k++) Assert.IsFalse(kit[k] && !kit[k - 1], "a kit model after one made in code");
                    int top = Footprints.Highest((ZoneKind)zone, size);
                    // Homes, shops and works all come at three levels, with models at each for every size of lot.
                    Assert.AreEqual(2, top, zones[zone] + "/" + size);
                    for (int seed = 0; seed < 40; seed++)
                    {
                        double[] all = Footprints.Of((ZoneKind)zone, size, seed);
                        for (int level = 0; level <= top; level++)
                        {
                            // A lot's own number picks a model of the level asked for, and always the same one.
                            int pick = Footprints.Pick((ZoneKind)zone, size, level, seed);
                            Assert.AreEqual(level, levels[pick], zones[zone] + "/" + size + " at level " + level);
                            Assert.AreEqual(pick, Footprints.Pick((ZoneKind)zone, size, level, seed + 7 * models.Count * 60));
                            // And the ground kept clear for the building holds it at every level, so nothing has to move when it grows.
                            double[] at = Footprints.At((ZoneKind)zone, size, level, seed);
                            CollectionAssert.AreEqual(known[pick], at);
                            Assert.IsTrue(all[0] <= at[0] && all[1] >= at[1] && all[2] <= at[2] && all[3] >= at[3]);
                        }
                        // With one level, the choice is as it always was: the lot's number among all the models.
                        if (top == 0) Assert.AreEqual(seed % models.Count, Footprints.Pick((ZoneKind)zone, size, 0, seed));
                    }
                }
            }
        }

        [Test]
        public void EveryBuildingHasAPictureForTheMenu()
        {
            // The card beside a picked lot shows a small picture of each building that could stand on it.
            ArtFile file = Load();
            string[] zones = { "res", "com", "ind" };
            int drawn = 0;
            for (int zone = 0; zone < 3; zone++)
            {
                for (int size = 1; size <= 3; size++)
                {
                    var models = file.Models.FindAll(m => m.Name.StartsWith(zones[zone] + "/" + size + "/"));
                    Assert.AreEqual(Lot.Models((ZoneKind)(zone + 1), size), models.Count, "the card offers as many as there are models");
                    foreach (ArtModel model in models)
                    {
                        const int dots = 48;
                        byte[] picture = Thumbs.Render(file, model, dots);
                        Assert.AreEqual(dots * dots * 4, picture.Length);
                        int solid = 0, onEdge = 0;
                        var colors = new HashSet<int>();
                        for (int i = 0; i < dots * dots; i++)
                        {
                            if (picture[i * 4 + 3] < 128) continue;
                            solid++;
                            colors.Add((picture[i * 4] >> 4 << 8) | (picture[i * 4 + 1] >> 4 << 4) | (picture[i * 4 + 2] >> 4));
                            int x = i % dots, y = i / dots;
                            if (x == 0 || y == 0 || x == dots - 1 || y == dots - 1) onEdge++;
                        }
                        // It fills a fair part of its square, is not one flat color, and is not cut off at the edge.
                        Assert.Greater(solid, dots * dots / 8, model.Name);
                        Assert.Greater(colors.Count, 3, model.Name);
                        Assert.AreEqual(0, onEdge, model.Name);
                        drawn++;
                    }
                }
            }
            Assert.Greater(drawn, 80);
            // A kit house can be shown with its roof in another color, as it stands on the lot.
            ArtModel house = file.Models.Find(m => m.Name == "res/1/a");
            CollectionAssert.AreNotEqual(Thumbs.Render(file, house, 32), Thumbs.Render(file, house, 32, 3));
        }

        [Test]
        public void HousesHaveRoofsThatCanBeAnotherColor()
        {
            // Every house in the kit has the same green roof, and the player asked for others ("maybe like black roofs").
            ArtFile file = Load();
            foreach (ArtModel house in file.Models.FindAll(m => m.Name.StartsWith("res/1/") || m.Name.StartsWith("res/2/")))
            {
                // The kit's houses, which are the ones a lot starts with; the rest are made in code, with roofs of their own
                // (and green only in their trees and awnings, which is why they are left as they are).
                int size = house.Name[4] - '0';
                int place = file.Models.FindAll(m => m.Name.StartsWith(house.Name.Substring(0, 6))).IndexOf(house);
                if (!Footprints.Kit[size - 1][place]) continue;
                Assert.AreEqual(0, Footprints.Levels[size - 1][place], house.Name + ": a kit house is what a lot starts with");
                int roof = 0;
                for (int i = 0; i < house.Count; i++)
                {
                    int slot = house.Slots[i];
                    if (slot < file.PaletteCount && ArtFile.IsRoof(file.Palette[slot * 3], file.Palette[slot * 3 + 1], file.Palette[slot * 3 + 2])) roof++;
                }
                Assert.Greater(roof, 30, house.Name + " has no roof to repaint");
            }
            // The green becomes the scheme's color, lighter or darker as the shade of green was; nothing else changes.
            Assert.AreEqual(5, ArtFile.RoofColors.Length);
            for (int scheme = 1; scheme < ArtFile.RoofColors.Length; scheme++)
            {
                int light = ArtFile.Reroof(84, 192, 132, scheme), dark = ArtFile.Reroof(72, 180, 126, scheme);
                Assert.AreNotEqual((84 << 16) | (192 << 8) | 132, light);
                Assert.Greater(((light >> 16) & 255) + ((light >> 8) & 255) + (light & 255), ((dark >> 16) & 255) + ((dark >> 8) & 255) + (dark & 255));
                Assert.Less(Math.Abs(((light >> 8) & 255) - ((ArtFile.RoofColors[scheme] >> 8) & 255)), 12, "close to the scheme's own color");
                // Walls, glass and trim are left alone.
                Assert.AreEqual((234 << 16) | (234 << 8) | 240, ArtFile.Reroof(234, 234, 240, scheme));
                Assert.AreEqual((90 << 16) | (96 << 8) | 120, ArtFile.Reroof(90, 96, 120, scheme));
            }
            Assert.AreEqual((84 << 16) | (192 << 8) | 132, ArtFile.Reroof(84, 192, 132, 0), "the first scheme is the kit's own green");
        }

        [Test]
        public void TheKindsOfBuildingNoKitHasAreMade()
        {
            // Tools/BakeArt/made.py: homes in rows and towers, gas stations, places to eat, offices, workshops and factories.
            ArtFile file = Load();
            foreach (string name in new[] { "res/1/k", "res/2/e", "res/3/c", "res/3/f", "com/1/h", "com/1/i", "com/2/d", "com/2/f", "com/3/g", "ind/1/g", "ind/2/h", "ind/3/g", "ind/3/i" })
            {
                ArtModel m = file.Models.Find(x => x.Name == name);
                Assert.NotNull(m, name);
                // Every corner's color is one of the file's fixed colors, and on the whole the faces look up, not down.
                double up = 0;
                for (int i = 0; i < m.Count; i++)
                {
                    Assert.Less(m.Slots[i], file.PaletteCount, name);
                    up += m.Normals[i * 3 + 1];
                }
                Assert.Greater(up, 0, name);
            }
        }
    }
}
