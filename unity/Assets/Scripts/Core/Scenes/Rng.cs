using System;

namespace Spatial
{
    /// <summary>
    /// Générateur pseudo-aléatoire SplitMix64.
    ///
    /// Pourquoi ne pas utiliser System.Random ? Pour être sûr d'obtenir exactement
    /// les mêmes nombres partout (.NET, Unity, n'importe quel PC) à partir de la même graine.
    /// Même graine = même scène = expériences reproductibles.
    /// </summary>
    public sealed class Rng
    {
        ulong state;

        public Rng(ulong seed)
        {
            state = seed;
        }

        public ulong NextULong()
        {
            state += 0x9E3779B97F4A7C15UL;
            ulong z = state;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        /// <summary>Réel dans [0, 1).</summary>
        public float NextFloat() => (NextULong() >> 40) * (1.0f / (1UL << 24));

        /// <summary>Réel dans [min, max).</summary>
        public float Range(float min, float max) => min + (max - min) * NextFloat();

        /// <summary>Entier dans [minInclusive, maxExclusive).</summary>
        public int Range(int minInclusive, int maxExclusive) =>
            minInclusive + (int)(NextULong() % (ulong)(maxExclusive - minInclusive));

        /// <summary>
        /// Tirage selon une loi normale (méthode de Box-Muller).
        /// Note : Log/Cos peuvent différer au dernier bit entre .NET et Unity,
        /// donc les amas peuvent varier de façon infime d'un environnement à l'autre.
        /// </summary>
        public float NextGaussian(float mean, float stdDev)
        {
            float u1 = 1f - NextFloat(); // dans (0, 1] pour éviter log(0)
            float u2 = NextFloat();
            float z = MathF.Sqrt(-2f * MathF.Log(u1)) * MathF.Cos(2f * MathF.PI * u2);
            return mean + stdDev * z;
        }
    }
}
