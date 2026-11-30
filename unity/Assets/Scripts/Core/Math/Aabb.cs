using System;

namespace Spatial
{
    /// <summary>
    /// Boîte englobante alignée sur les axes (AABB = Axis-Aligned Bounding Box) :
    /// un rectangle défini par son coin bas-gauche (Min) et son coin haut-droit (Max).
    /// </summary>
    public struct Aabb
    {
        public Vec2 Min;
        public Vec2 Max;

        public Aabb(Vec2 min, Vec2 max)
        {
            Min = min;
            Max = max;
        }

        /// <summary>Le carré qui entoure un cercle.</summary>
        public static Aabb FromCircle(Vec2 center, float radius) =>
            new Aabb(new Vec2(center.X - radius, center.Y - radius),
                     new Vec2(center.X + radius, center.Y + radius));

        /// <summary>Boîte "vide", point de départ pour accumuler des boîtes avec Union.</summary>
        public static Aabb Empty =>
            new Aabb(new Vec2(float.PositiveInfinity, float.PositiveInfinity),
                     new Vec2(float.NegativeInfinity, float.NegativeInfinity));

        public bool IsEmpty => Min.X > Max.X || Min.Y > Max.Y;
        public float Width => Max.X - Min.X;
        public float Height => Max.Y - Min.Y;
        public Vec2 Center => new Vec2((Min.X + Max.X) * 0.5f, (Min.Y + Max.Y) * 0.5f);

        /// <summary>Les deux boîtes se touchent-elles ?</summary>
        public bool Overlaps(Aabb other) =>
            Min.X <= other.Max.X && Max.X >= other.Min.X &&
            Min.Y <= other.Max.Y && Max.Y >= other.Min.Y;

        public bool Contains(Vec2 p) =>
            p.X >= Min.X && p.X <= Max.X && p.Y >= Min.Y && p.Y <= Max.Y;

        /// <summary>
        /// Distance² entre p et le point de la boîte le plus proche de lui (0 si p est dedans).
        /// Sert à élaguer les nœuds d'un arbre ; ce n'est pas un test d'objet, il n'est donc pas compté.
        /// </summary>
        public float DistanceSquaredTo(Vec2 p)
        {
            float dx = MathF.Max(0f, MathF.Max(Min.X - p.X, p.X - Max.X));
            float dy = MathF.Max(0f, MathF.Max(Min.Y - p.Y, p.Y - Max.Y));
            return dx * dx + dy * dy;
        }

        /// <summary>La plus petite boîte qui contient a et b.</summary>
        public static Aabb Union(Aabb a, Aabb b) =>
            new Aabb(new Vec2(MathF.Min(a.Min.X, b.Min.X), MathF.Min(a.Min.Y, b.Min.Y)),
                     new Vec2(MathF.Max(a.Max.X, b.Max.X), MathF.Max(a.Max.Y, b.Max.Y)));

        public override string ToString() => "[" + Min + " -> " + Max + "]";
    }
}
