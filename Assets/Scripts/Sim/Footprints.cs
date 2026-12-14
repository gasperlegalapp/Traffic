// Written by Tools/BakeArt/bake.py from the building models. Do not edit: bake again.
using System;

namespace Traffic.Sim
{
    /// <summary>
    /// The ground each building model covers, in the model's own units (a kit building is one unit
    /// across): from back to front (x, its front toward +x) and from side to side (z). The
    /// simulation cannot read the art file, and has to know where a building's walls are to lay a
    /// driveway beside it or park a car in front of it. The models are listed in the order the
    /// game finds them in, by zone and by the squares their lot is across, so a lot's own number
    /// picks the same one here as it does where the buildings are drawn (ArtFileTests holds the two in step).
    /// A building has a level: 0 what a lot starts with (a house, a single shop, a shed), 1 and 2
    /// what it builds up into (town houses and then flats, a block with shops below and then a
    /// tall one, works and then a plant with chimneys). A lot is given the next as its people get
    /// about well, or as people reach it (Simulation.Growth), and Pick says which model it has at each.
    /// </summary>
    public static class Footprints
    {
        /// <summary>By (zone - 1) * 3 + (squares across - 1), then by model: back, front, one side, the other.</summary>
        public static readonly double[][][] All =
        {
            // res1
            new[] { new[] { -0.395, 0.395, -0.500, 0.500 }, new[] { -0.400, 0.400, -0.500, 0.500 }, new[] { -0.395, 0.395, -0.500, 0.500 }, new[] { -0.406, 0.406, -0.500, 0.500 }, new[] { -0.400, 0.400, -0.500, 0.500 }, new[] { -0.334, 0.334, -0.500, 0.500 }, new[] { -0.493, 0.493, -0.500, 0.500 }, new[] { -0.405, 0.405, -0.500, 0.500 }, new[] { -0.357, 0.357, -0.500, 0.500 }, new[] { -0.352, 0.352, -0.500, 0.500 }, new[] { -0.503, 0.519, -0.623, 0.623 }, new[] { -0.509, 0.514, -0.711, 0.711 }, new[] { -0.519, 0.569, -0.629, 0.629 }, new[] { -0.519, 0.612, -0.563, 0.563 } },
            // res2
            new[] { new[] { -0.312, 0.312, -0.500, 0.500 }, new[] { -0.293, 0.293, -0.500, 0.500 }, new[] { -0.386, 0.386, -0.500, 0.500 }, new[] { -0.500, 0.500, -0.467, 0.467 }, new[] { -0.484, 0.267, -0.693, 0.693 }, new[] { -0.325, 0.381, -0.590, 0.590 }, new[] { -0.590, 0.503, -0.669, 0.669 }, new[] { -0.352, 0.339, -0.643, 0.643 }, new[] { -0.325, 0.339, -0.696, 0.696 } },
            // res3
            new[] { new[] { -0.500, 0.500, -0.499, 0.499 }, new[] { -0.500, 0.500, -0.489, 0.489 }, new[] { -0.575, 0.700, -0.575, 0.575 }, new[] { -0.405, 0.430, -0.663, 0.663 }, new[] { -0.444, 0.551, -0.750, 0.750 }, new[] { -0.529, 0.697, -0.617, 0.617 } },
            // com1
            new[] { new[] { -0.500, 0.500, -0.470, 0.470 }, new[] { -0.485, 0.485, -0.500, 0.500 }, new[] { -0.500, 0.500, -0.405, 0.405 }, new[] { -0.500, 0.500, -0.467, 0.467 }, new[] { -0.500, 0.500, -0.438, 0.438 }, new[] { -0.500, 0.500, -0.408, 0.408 }, new[] { -0.475, 0.475, -0.500, 0.500 }, new[] { -0.572, 0.580, -0.580, 0.580 }, new[] { -0.492, 0.496, -0.576, 0.576 }, new[] { -0.547, 0.580, -0.454, 0.454 }, new[] { -0.580, 0.580, -0.580, 0.580 }, new[] { -0.543, 0.404, -0.484, 0.572 } },
            // com2
            new[] { new[] { -0.307, 0.307, -0.500, 0.500 }, new[] { -0.226, 0.226, -0.500, 0.500 }, new[] { -0.500, 0.500, -0.476, 0.476 }, new[] { -0.574, 0.591, -0.591, 0.591 }, new[] { -0.570, 0.591, -0.591, 0.591 }, new[] { -0.580, 0.591, -0.591, 0.591 }, new[] { -0.498, 0.591, -0.591, 0.591 }, new[] { -0.519, 0.591, -0.591, 0.591 } },
            // com3
            new[] { new[] { -0.392, 0.392, -0.500, 0.500 }, new[] { -0.500, 0.500, -0.500, 0.500 }, new[] { -0.500, 0.500, -0.500, 0.500 }, new[] { -0.500, 0.500, -0.461, 0.461 }, new[] { -0.500, 0.500, -0.461, 0.461 }, new[] { -0.480, 0.480, -0.500, 0.500 }, new[] { -0.890, 0.917, -0.917, 0.917 }, new[] { -0.805, 0.917, -0.917, 0.917 }, new[] { -0.911, 0.918, -0.917, 0.918 }, new[] { -0.911, 0.918, -0.918, 0.890 } },
            // ind1
            new[] { new[] { -0.496, 0.496, -0.500, 0.500 }, new[] { -0.500, 0.500, -0.395, 0.395 }, new[] { -0.500, 0.500, -0.395, 0.395 }, new[] { -0.351, 0.351, -0.500, 0.500 }, new[] { -0.500, 0.500, -0.356, 0.356 }, new[] { -0.500, 0.500, -0.311, 0.311 }, new[] { -0.551, 0.580, -0.580, 0.580 }, new[] { -0.568, 0.580, -0.580, 0.580 }, new[] { -0.564, 0.585, -0.580, 0.580 } },
            // ind2
            new[] { new[] { -0.382, 0.382, -0.500, 0.500 }, new[] { -0.295, 0.295, -0.500, 0.500 }, new[] { -0.216, 0.216, -0.500, 0.500 }, new[] { -0.383, 0.383, -0.500, 0.500 }, new[] { -0.500, 0.500, -0.387, 0.387 }, new[] { -0.404, 0.404, -0.500, 0.500 }, new[] { -0.298, 0.298, -0.500, 0.500 }, new[] { -0.572, 0.591, -0.591, 0.591 }, new[] { -0.582, 0.591, -0.591, 0.591 } },
            // ind3
            new[] { new[] { -0.500, 0.500, -0.445, 0.445 }, new[] { -0.449, 0.449, -0.500, 0.500 }, new[] { -0.414, 0.414, -0.500, 0.500 }, new[] { -0.256, 0.256, -0.500, 0.500 }, new[] { -0.303, 0.303, -0.500, 0.500 }, new[] { -0.358, 0.358, -0.500, 0.500 }, new[] { -0.584, 0.596, -0.596, 0.596 }, new[] { -0.585, 0.596, -0.596, 0.596 }, new[] { -0.589, 0.596, -0.596, 0.596 } },
        };

        /// <summary>The level of each model, in the same order.</summary>
        public static readonly int[][] Levels =
        {
            // res1
            new[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 2, 2 },
            // res2
            new[] { 0, 0, 0, 0, 1, 1, 1, 2, 2 },
            // res3
            new[] { 2, 0, 2, 1, 2, 0 },
            // com1
            new[] { 1, 1, 0, 2, 1, 2, 2, 0, 0, 0, 0, 0 },
            // com2
            new[] { 0, 1, 2, 0, 0, 0, 1, 2 },
            // com3
            new[] { 1, 2, 2, 2, 2, 2, 1, 1, 0, 0 },
            // ind1
            new[] { 0, 0, 1, 1, 2, 2, 0, 0, 0 },
            // ind2
            new[] { 1, 0, 0, 2, 2, 1, 2, 0, 1 },
            // ind3
            new[] { 1, 2, 0, 0, 1, 2, 1, 2, 0 },
        };

        /// <summary>Whether each model is one of the kits' own (the rest are made in code).</summary>
        public static readonly bool[][] Kit =
        {
            // res1
            new[] { true, true, true, true, true, true, true, true, true, true, false, false, false, false },
            // res2
            new[] { true, true, true, true, false, false, false, false, false },
            // res3
            new[] { true, true, false, false, false, false },
            // com1
            new[] { true, true, true, true, true, true, true, false, false, false, false, false },
            // com2
            new[] { true, true, true, false, false, false, false, false },
            // com3
            new[] { true, true, true, true, true, true, false, false, false, false },
            // ind1
            new[] { true, true, true, true, true, true, false, false, false },
            // ind2
            new[] { true, true, true, true, true, true, true, false, false },
            // ind3
            new[] { true, true, true, true, true, true, false, false, false },
        };

        private static int Slot(ZoneKind kind, int size)
        {
            return ((int)kind - 1) * 3 + Math.Max(1, Math.Min(size, 3)) - 1;
        }

        /// <summary>The highest level a lot of this zone and size can reach.</summary>
        public static int Highest(ZoneKind kind, int size)
        {
            int most = 0;
            foreach (int level in Levels[Slot(kind, size)]) most = Math.Max(most, level);
            return most;
        }

        /// <summary>
        /// Which model stands on a lot of this zone and size at this level, by the lot's own number:
        /// its place among the models of that zone and size, or -1 if there are none. Where no
        /// model has the level asked for, the nearest below it.
        /// </summary>
        public static int Pick(ZoneKind kind, int size, int level, int seed)
        {
            int[] levels = Levels[Slot(kind, size)];
            if (levels.Length == 0) return -1;
            for (int l = Math.Min(level, Highest(kind, size)); l >= 0; l--)
            {
                int count = 0;
                foreach (int x in levels) if (x == l) count++;
                if (count == 0) continue;
                int nth = seed % count;
                for (int i = 0; i < levels.Length; i++) if (levels[i] == l && nth-- == 0) return i;
            }
            return seed % levels.Length;
        }

        /// <summary>The ground the building on a lot covers at one level. A unit square if there are no models.</summary>
        public static double[] At(ZoneKind kind, int size, int level, int seed)
        {
            int pick = Pick(kind, size, level, seed);
            return pick < 0 ? Plain : All[Slot(kind, size)][pick];
        }

        /// <summary>
        /// The ground a lot's building covers at any level it can reach: driveways and parking
        /// places are laid clear of all of it, so that nothing has to move when the building grows.
        /// </summary>
        public static double[] Of(ZoneKind kind, int size, int seed)
        {
            double[] most = (double[])At(kind, size, 0, seed).Clone();
            for (int level = 1; level <= Highest(kind, size); level++)
            {
                double[] at = At(kind, size, level, seed);
                most[0] = Math.Min(most[0], at[0]);
                most[1] = Math.Max(most[1], at[1]);
                most[2] = Math.Min(most[2], at[2]);
                most[3] = Math.Max(most[3], at[3]);
            }
            return most;
        }

        private static readonly double[] Plain = { -0.5, 0.5, -0.5, 0.5 };
    }
}
