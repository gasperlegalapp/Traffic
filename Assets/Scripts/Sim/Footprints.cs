// Written by Tools/BakeArt/bake.py from the building models. Do not edit: bake again.
namespace Traffic.Sim
{
    /// <summary>
    /// The ground each building model covers, in the model's own units (a kit building is one unit
    /// across): from back to front (x, its front toward +x) and from side to side (z). The
    /// simulation cannot read the art file, and has to know where a building's walls are to lay a
    /// driveway beside it or park a car in front of it. The models are listed in the order the
    /// game finds them in, by zone and by the squares their lot is across, so a lot's own number
    /// picks the same one here as it does where the buildings are drawn (ArtFileTests holds the two in step).
    /// </summary>
    public static class Footprints
    {
        /// <summary>By (zone - 1) * 3 + (squares across - 1), then by model: back, front, one side, the other.</summary>
        public static readonly double[][][] All =
        {
            // res1
            new[] { new[] { -0.395, 0.395, -0.500, 0.500 }, new[] { -0.400, 0.400, -0.500, 0.500 }, new[] { -0.395, 0.395, -0.500, 0.500 }, new[] { -0.406, 0.406, -0.500, 0.500 }, new[] { -0.400, 0.400, -0.500, 0.500 }, new[] { -0.334, 0.334, -0.500, 0.500 }, new[] { -0.493, 0.493, -0.500, 0.500 }, new[] { -0.405, 0.405, -0.500, 0.500 }, new[] { -0.357, 0.357, -0.500, 0.500 }, new[] { -0.352, 0.352, -0.500, 0.500 }, new[] { -0.503, 0.519, -0.623, 0.623 }, new[] { -0.509, 0.514, -0.711, 0.711 } },
            // res2
            new[] { new[] { -0.312, 0.312, -0.500, 0.500 }, new[] { -0.293, 0.293, -0.500, 0.500 }, new[] { -0.386, 0.386, -0.500, 0.500 }, new[] { -0.500, 0.500, -0.467, 0.467 }, new[] { -0.484, 0.267, -0.693, 0.693 }, new[] { -0.325, 0.381, -0.590, 0.590 }, new[] { -0.590, 0.503, -0.669, 0.669 } },
            // res3
            new[] { new[] { -0.500, 0.500, -0.499, 0.499 }, new[] { -0.500, 0.500, -0.489, 0.489 }, new[] { -0.575, 0.700, -0.575, 0.575 }, new[] { -0.405, 0.430, -0.663, 0.663 }, new[] { -0.444, 0.551, -0.750, 0.750 }, new[] { -0.529, 0.697, -0.617, 0.617 } },
            // com1
            new[] { new[] { -0.500, 0.500, -0.470, 0.470 }, new[] { -0.485, 0.485, -0.500, 0.500 }, new[] { -0.500, 0.500, -0.405, 0.405 }, new[] { -0.500, 0.500, -0.467, 0.467 }, new[] { -0.500, 0.500, -0.438, 0.438 }, new[] { -0.500, 0.500, -0.408, 0.408 }, new[] { -0.475, 0.475, -0.500, 0.500 }, new[] { -0.572, 0.580, -0.580, 0.580 }, new[] { -0.492, 0.496, -0.576, 0.576 }, new[] { -0.547, 0.580, -0.454, 0.454 }, new[] { -0.580, 0.580, -0.580, 0.580 }, new[] { -0.543, 0.404, -0.484, 0.572 } },
            // com2
            new[] { new[] { -0.307, 0.307, -0.500, 0.500 }, new[] { -0.226, 0.226, -0.500, 0.500 }, new[] { -0.500, 0.500, -0.476, 0.476 }, new[] { -0.574, 0.591, -0.591, 0.591 }, new[] { -0.570, 0.591, -0.591, 0.591 }, new[] { -0.580, 0.591, -0.591, 0.591 }, new[] { -0.498, 0.591, -0.591, 0.591 } },
            // com3
            new[] { new[] { -0.392, 0.392, -0.500, 0.500 }, new[] { -0.500, 0.500, -0.500, 0.500 }, new[] { -0.500, 0.500, -0.500, 0.500 }, new[] { -0.500, 0.500, -0.461, 0.461 }, new[] { -0.500, 0.500, -0.461, 0.461 }, new[] { -0.480, 0.480, -0.500, 0.500 }, new[] { -0.890, 0.917, -0.917, 0.917 }, new[] { -0.805, 0.917, -0.917, 0.917 } },
            // ind1
            new[] { new[] { -0.496, 0.496, -0.500, 0.500 }, new[] { -0.500, 0.500, -0.395, 0.395 }, new[] { -0.500, 0.500, -0.395, 0.395 }, new[] { -0.351, 0.351, -0.500, 0.500 }, new[] { -0.500, 0.500, -0.356, 0.356 }, new[] { -0.500, 0.500, -0.311, 0.311 }, new[] { -0.551, 0.580, -0.580, 0.580 }, new[] { -0.568, 0.580, -0.580, 0.580 }, new[] { -0.564, 0.585, -0.580, 0.580 } },
            // ind2
            new[] { new[] { -0.382, 0.382, -0.500, 0.500 }, new[] { -0.295, 0.295, -0.500, 0.500 }, new[] { -0.216, 0.216, -0.500, 0.500 }, new[] { -0.383, 0.383, -0.500, 0.500 }, new[] { -0.500, 0.500, -0.387, 0.387 }, new[] { -0.404, 0.404, -0.500, 0.500 }, new[] { -0.298, 0.298, -0.500, 0.500 }, new[] { -0.572, 0.591, -0.591, 0.591 }, new[] { -0.582, 0.591, -0.591, 0.591 } },
            // ind3
            new[] { new[] { -0.500, 0.500, -0.445, 0.445 }, new[] { -0.449, 0.449, -0.500, 0.500 }, new[] { -0.414, 0.414, -0.500, 0.500 }, new[] { -0.256, 0.256, -0.500, 0.500 }, new[] { -0.303, 0.303, -0.500, 0.500 }, new[] { -0.358, 0.358, -0.500, 0.500 }, new[] { -0.584, 0.596, -0.596, 0.596 }, new[] { -0.585, 0.596, -0.596, 0.596 }, new[] { -0.589, 0.596, -0.596, 0.596 } },
        };

        /// <summary>The ground the building on a lot of this zone and size with this number covers. A unit square if there are no models.</summary>
        public static double[] Of(ZoneKind kind, int size, int seed)
        {
            double[][] models = All[((int)kind - 1) * 3 + System.Math.Max(1, System.Math.Min(size, 3)) - 1];
            return models.Length == 0 ? Plain : models[seed % models.Length];
        }

        private static readonly double[] Plain = { -0.5, 0.5, -0.5, 0.5 };
    }
}
