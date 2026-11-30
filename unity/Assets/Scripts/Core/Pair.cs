using System;

namespace Spatial
{
    /// <summary>
    /// Une paire d'objets en collision. Toujours rangée avec A &lt; B :
    /// ainsi (3, 7) et (7, 3) sont la même paire, ce qui simplifie les comparaisons.
    /// </summary>
    public readonly struct Pair : IEquatable<Pair>, IComparable<Pair>
    {
        public readonly int A;
        public readonly int B;

        public Pair(int a, int b)
        {
            if (a < b) { A = a; B = b; }
            else { A = b; B = a; }
        }

        public bool Equals(Pair other) => A == other.A && B == other.B;
        public override bool Equals(object obj) => obj is Pair p && Equals(p);
        public override int GetHashCode() => HashCode.Combine(A, B);

        public int CompareTo(Pair other) => A != other.A ? A.CompareTo(other.A) : B.CompareTo(other.B);

        public override string ToString() => "(" + A + ", " + B + ")";
    }
}
