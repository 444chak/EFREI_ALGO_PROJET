using System;

namespace Spatial
{
    /// <summary>
    /// La liste de tous les algorithmes disponibles.
    /// Ajouter un algorithme ici suffit pour qu'il apparaisse dans les tests,
    /// le banc de test et l'interface Unity.
    /// </summary>
    public static class IndexCatalog
    {
        public static readonly string[] Names = { "BruteForce", "UniformGrid", "Quadtree" };

        public static ISpatialIndex Create(string name)
        {
            switch (name)
            {
                case "BruteForce": return new BruteForce();
                case "UniformGrid": return new UniformGrid();
                case "Quadtree": return new Quadtree();
                default: throw new ArgumentException("Algorithme inconnu : " + name);
            }
        }
    }
}
