using System.Collections.Generic;

namespace Spatial
{
    /// <summary>
    /// Le contrat commun aux algorithmes (force brute, grille, quadtree).
    /// Le banc de test, les tests et la visualisation ne connaissent que cette interface :
    /// ajouter un algorithme = écrire une classe qui l'implémente + l'ajouter à IndexCatalog.
    ///
    /// Conventions :
    ///  - les objets sont des cercles, et entities[i].Id == i ;
    ///  - les listes de résultats sont vidées par la méthode avant d'être remplies
    ///    (on les réutilise d'un appel à l'autre pour éviter les allocations).
    /// </summary>
    public interface ISpatialIndex
    {
        /// <summary>Nom court (utilisé dans le CSV et dans l'interface Unity).</summary>
        string Name { get; }

        /// <summary>Construit la structure à partir de zéro.</summary>
        void Build(Entity[] entities, int count);

        /// <summary>Remet la structure à jour après que les objets ont bougé (même nombre d'objets).</summary>
        void Update(Entity[] entities, int count);

        /// <summary>Objets dont le cercle touche le rectangle.</summary>
        void QueryRect(Aabb rect, List<int> results);

        /// <summary>Objets dont le cercle touche le cercle (center, radius).</summary>
        void QueryCircle(Vec2 center, float radius, List<int> results);

        /// <summary>
        /// Les k objets dont le centre est le plus proche de point, triés du plus proche au plus lointain
        /// (à distance égale : le plus petit id d'abord). Renvoie moins de k objets s'il n'y en a pas assez.
        /// </summary>
        void KNearest(Vec2 point, int k, List<int> results);

        /// <summary>Toutes les paires de cercles qui se touchent, chaque paire une seule fois (ordre quelconque).</summary>
        void FindAllPairs(List<Pair> pairs);

        /// <summary>Mémoire occupée par la structure, en octets (hors tableau des objets, commun à tous).</summary>
        long MemoryBytes();

        /// <summary>Dessine la structure (cases, nœuds...) pour la visualisation.</summary>
        void DebugDraw(IDebugDrawer drawer);
    }
}
