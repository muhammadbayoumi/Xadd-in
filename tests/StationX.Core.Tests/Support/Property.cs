using System;

namespace StationX.Core.Tests.Support
{
    /// <summary>
    /// SplitMix64 (Steele, Lea and Flood, 2014): a tiny generator written here so a seed gives the same cases on every
    /// runtime, which System.Random does not promise.
    /// </summary>
    internal sealed class SplitMix64
    {
        private ulong _state;

        public SplitMix64(ulong seed)
        {
            _state = seed;
        }

        public ulong Next()
        {
            ulong z = _state += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        /// <summary>Uniform in [0, 1).</summary>
        public double NextDouble()
        {
            return (Next() >> 11) * (1.0 / 9007199254740992.0);
        }

        /// <summary>Uniform in [lo, hi).</summary>
        public double Range(double lo, double hi)
        {
            return lo + (hi - lo) * NextDouble();
        }

        /// <summary>Uniform integer in [lo, hi].</summary>
        public int Int(int lo, int hi)
        {
            return lo + (int)(Next() % (ulong)(hi - lo + 1));
        }

        public bool Coin()
        {
            return (Next() & 1UL) == 1UL;
        }

        /// <summary>A radius between <paramref name="min"/> and <paramref name="max"/>, log-uniform, as a curvature of either sign.</summary>
        public double Curvature(double min, double max)
        {
            double radius = Math.Exp(Range(Math.Log(min), Math.Log(max)));
            return (Coin() ? 1.0 : -1.0) / radius;
        }
    }

    /// <summary>Runs a property over seeded cases (design 4.8: 200 cases each, the seed printed on failure).</summary>
    internal static class Property
    {
        public const int Cases = 200;

        public static void ForAll(string name, ulong seed, Action<SplitMix64> body)
        {
            var seeds = new SplitMix64(seed);
            for (int i = 0; i < Cases; i++)
            {
                ulong caseSeed = seeds.Next();
                try
                {
                    body(new SplitMix64(caseSeed));
                }
                catch (Exception e)
                {
                    throw new InvalidOperationException(
                        name + ": case " + i + " failed; rerun it with seed 0x" + caseSeed.ToString("X16") + ". "
                        + e.Message, e);
                }
            }
        }
    }
}
