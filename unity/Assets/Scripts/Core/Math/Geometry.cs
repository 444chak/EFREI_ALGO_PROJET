using System.Collections.Generic;

namespace Spatial
{
    /// <summary>
    /// Tests d'intersection utilisés par tous les algorithmes.
    ///
    /// Chaque test incrémente <see cref="TestCount"/>. Ce compteur est une mesure
    /// indépendante de la machine : il donne exactement le même nombre sur tous les PC,
    /// contrairement aux temps en millisecondes. Il permet de vérifier la complexité
    /// théorique (ex. force brute = n(n-1)/2 tests pour trouver toutes les paires).
    /// </summary>
    public static class Geometry
    {
        /// <summary>Nombre de tests effectués depuis la dernière remise à zéro.</summary>
        public static long TestCount;

        /// <summary>
        /// Pour la visualisation uniquement : si cette liste n'est pas null, chaque test y ajoute
        /// la position de l'objet testé (on peut ainsi montrer quels objets un algorithme a examinés).
        /// Elle reste null pendant le banc de test et les tests.
        /// Convention : dans une requête, l'objet testé est le dernier cercle passé en paramètre.
        /// </summary>
        public static List<Vec2> TestedPositions;

        /// <summary>Deux cercles se touchent-ils ? (on compare des distances au carré : pas de racine)</summary>
        public static bool CirclesOverlap(Vec2 c1, float r1, Vec2 c2, float r2)
        {
            TestCount++;
            if (TestedPositions != null) TestedPositions.Add(c2);
            float r = r1 + r2;
            return Vec2.DistanceSquared(c1, c2) <= r * r;
        }

        /// <summary>
        /// Un cercle touche-t-il un rectangle ?
        /// On cherche le point du rectangle le plus proche du centre, puis on compare au rayon.
        /// </summary>
        public static bool CircleOverlapsRect(Vec2 center, float radius, Aabb rect)
        {
            TestCount++;
            if (TestedPositions != null) TestedPositions.Add(center);
            float nearestX = Clamp(center.X, rect.Min.X, rect.Max.X);
            float nearestY = Clamp(center.Y, rect.Min.Y, rect.Max.Y);
            float dx = center.X - nearestX;
            float dy = center.Y - nearestY;
            return dx * dx + dy * dy <= radius * radius;
        }

        /// <summary>Distance² entre deux points, comptée comme un test (utilisé par les k plus proches voisins).</summary>
        public static float MeasureDistanceSquared(Vec2 a, Vec2 b)
        {
            TestCount++;
            if (TestedPositions != null) TestedPositions.Add(b);
            return Vec2.DistanceSquared(a, b);
        }

        public static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
        public static int Clamp(int v, int min, int max) => v < min ? min : (v > max ? max : v);
    }
}
