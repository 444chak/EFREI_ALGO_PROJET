using System;

namespace Spatial
{
    /// <summary>
    /// Vecteur 2D. C'est une struct : elle est copiée par valeur (comme un int),
    /// ce qui est idéal pour un petit objet mathématique.
    /// </summary>
    public struct Vec2
    {
        public float X;
        public float Y;

        public Vec2(float x, float y)
        {
            X = x;
            Y = y;
        }

        public static Vec2 operator +(Vec2 a, Vec2 b) => new Vec2(a.X + b.X, a.Y + b.Y);
        public static Vec2 operator -(Vec2 a, Vec2 b) => new Vec2(a.X - b.X, a.Y - b.Y);
        public static Vec2 operator *(Vec2 a, float k) => new Vec2(a.X * k, a.Y * k);

        public float LengthSquared() => X * X + Y * Y;
        public float Length() => MathF.Sqrt(LengthSquared());

        /// <summary>Distance au carré : on évite la racine carrée quand on veut juste comparer.</summary>
        public static float DistanceSquared(Vec2 a, Vec2 b)
        {
            float dx = a.X - b.X;
            float dy = a.Y - b.Y;
            return dx * dx + dy * dy;
        }

        public override string ToString() => "(" + X.ToString("0.##") + ", " + Y.ToString("0.##") + ")";
    }
}
