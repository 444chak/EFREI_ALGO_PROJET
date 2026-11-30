using System;
using System.Collections.Generic;

namespace Spatial
{
    /// <summary>
    /// Force brute : aucune structure, on teste tous les objets.
    /// C'est la référence : simple donc forcément juste, les tests comparent
    /// tous les autres algorithmes à elle.
    ///
    /// Complexités : construction O(1), requête O(n), k plus proches O(n log k),
    /// toutes les paires O(n²), mise à jour O(1).
    /// </summary>
    public sealed class BruteForce : ISpatialIndex
    {
        Entity[] entities;
        int count;
        readonly KnnCollector knn = new KnnCollector();

        public string Name => "BruteForce";

        public void Build(Entity[] entities, int count)
        {
            this.entities = entities;
            this.count = count;
        }

        public void Update(Entity[] entities, int count) => Build(entities, count);

        public void QueryRect(Aabb rect, List<int> results)
        {
            results.Clear();
            for (int i = 0; i < count; i++)
            {
                Entity e = entities[i];
                if (Geometry.CircleOverlapsRect(e.Pos, e.Radius, rect))
                    results.Add(i);
            }
        }

        public void QueryCircle(Vec2 center, float radius, List<int> results)
        {
            results.Clear();
            for (int i = 0; i < count; i++)
            {
                Entity e = entities[i];
                if (Geometry.CirclesOverlap(center, radius, e.Pos, e.Radius))
                    results.Add(i);
            }
        }

        public void KNearest(Vec2 point, int k, List<int> results)
        {
            results.Clear();
            if (k <= 0 || count == 0) return;

            knn.Reset(Math.Min(k, count));
            for (int i = 0; i < count; i++)
                knn.Offer(i, Geometry.MeasureDistanceSquared(point, entities[i].Pos));
            knn.PopAllSorted(results);
        }

        public void FindAllPairs(List<Pair> pairs)
        {
            pairs.Clear();
            for (int i = 0; i < count; i++)
            {
                Entity a = entities[i];
                for (int j = i + 1; j < count; j++)
                {
                    Entity b = entities[j];
                    if (Geometry.CirclesOverlap(a.Pos, a.Radius, b.Pos, b.Radius))
                        pairs.Add(new Pair(i, j));
                }
            }
        }

        public long MemoryBytes() => knn.MemoryBytes();

        public void DebugDraw(IDebugDrawer drawer)
        {
            // Rien à dessiner : pas de structure.
        }
    }
}
