using System;

namespace EmberCrpg.Simulation.Forge
{
    /// <summary>
    /// DPM-Solver++ (2M) on Karras noise levels: the way to a picture with Stable Diffusion weights that were not
    /// distilled for a handful of steps. A dozen steps are enough.
    /// </summary>
    public static class DpmSolver
    {
        private const int TrainSteps = 1000;

        /// <summary>How much noise each training step stands for, the same for Stable Diffusion 1.5 and XL.</summary>
        public static double[] NoiseLevels()
        {
            double start = Math.Sqrt(0.00085), end = Math.Sqrt(0.012), kept = 1.0;
            var levels = new double[TrainSteps];
            for (int t = 0; t < TrainSteps; t++)
            {
                double root = start + (end - start) * t / (TrainSteps - 1);
                kept *= 1.0 - root * root;
                levels[t] = Math.Sqrt((1.0 - kept) / kept);
            }
            return levels;
        }

        /// <param name="noise">Unit noise in the size of the picture.</param>
        /// <param name="predict">The model: it gets the scaled picture and the training step and names the noise in it.</param>
        public static float[] Sample(float[] noise, int steps, Func<float[], float, float[]> predict)
        {
            var levels = NoiseLevels();
            var sigmas = Karras(levels[0], levels[TrainSteps - 1], steps);
            var x = new float[noise.Length];
            for (int i = 0; i < x.Length; i++) x[i] = (float)(noise[i] * sigmas[0]);

            float[] before = null;
            for (int step = 0; step < steps; step++)
            {
                double sigma = sigmas[step], next = sigmas[step + 1], scale = 1.0 / Math.Sqrt(sigma * sigma + 1.0);
                var scaled = new float[x.Length];
                for (int i = 0; i < x.Length; i++) scaled[i] = (float)(x[i] * scale);
                var clean = predict(scaled, TrainStep(levels, sigma));
                for (int i = 0; i < x.Length; i++) clean[i] = (float)(x[i] - sigma * clean[i]);
                if (next <= 0.0) return clean;

                // Second order: carry on in the direction in which the last two guesses moved.
                double ahead = before == null ? 0.0 : Math.Log(sigma / next) / (2.0 * Math.Log(sigmas[step - 1] / sigma));
                double stay = next / sigma;
                for (int i = 0; i < x.Length; i++)
                {
                    double guess = before == null ? clean[i] : clean[i] + ahead * (clean[i] - before[i]);
                    x[i] = (float)(stay * x[i] + (1.0 - stay) * guess);
                }
                before = clean;
            }
            return x;
        }

        private static double[] Karras(double low, double high, int steps)
        {
            var sigmas = new double[steps + 1]; // the last one stays 0
            double from = Math.Pow(high, 1.0 / 7.0), to = Math.Pow(low, 1.0 / 7.0);
            for (int i = 0; i < steps; i++)
                sigmas[i] = Math.Pow(from + (to - from) * i / Math.Max(1, steps - 1), 7.0);
            return sigmas;
        }

        private static float TrainStep(double[] levels, double sigma)
        {
            int above = Array.BinarySearch(levels, sigma);
            if (above >= 0) return above;
            above = ~above;
            if (above == 0) return 0f;
            if (above >= levels.Length) return levels.Length - 1;
            double low = Math.Log(levels[above - 1]), high = Math.Log(levels[above]);
            return (float)(above - 1 + (Math.Log(sigma) - low) / (high - low));
        }
    }
}
