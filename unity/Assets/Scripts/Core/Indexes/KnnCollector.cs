using System.Collections.Generic;

namespace Spatial
{
    /// <summary>
    /// Garde les k candidats les plus proches vus jusqu'ici (outil partagé par tous les algorithmes).
    ///
    /// C'est un tas-max de taille k : le pire des k meilleurs est toujours à la racine (indice 0).
    ///  - un candidat meilleur que la racine la remplace : O(log k) ;
    ///  - sinon il est ignoré : O(1).
    ///
    /// À distance égale, le plus petit id gagne : ainsi tous les algorithmes renvoient
    /// exactement le même résultat, ce qui permet de les comparer à la force brute.
    /// </summary>
    public sealed class KnnCollector
    {
        float[] dist = new float[16];
        int[] ids = new int[16];
        int count;
        int k;

        public int Count => count;
        public bool IsFull => count >= k;

        /// <summary>Distance² du k-ième plus proche (infini tant qu'on n'a pas encore k candidats).</summary>
        public float WorstDistanceSquared => (k > 0 && IsFull) ? dist[0] : float.PositiveInfinity;

        public long MemoryBytes() => 4L * (dist.Length + ids.Length);

        /// <summary>Prépare une nouvelle recherche des k plus proches.</summary>
        public void Reset(int k)
        {
            this.k = k;
            count = 0;
            if (dist.Length < k)
            {
                dist = new float[k];
                ids = new int[k];
            }
        }

        /// <summary>Propose un candidat (son id et sa distance au carré).</summary>
        public void Offer(int id, float distanceSquared)
        {
            if (k <= 0) return;

            if (count < k)
            {
                // Pas encore plein : on l'ajoute à la fin puis on le fait "remonter"
                dist[count] = distanceSquared;
                ids[count] = id;
                SiftUp(count);
                count++;
            }
            else if (IsCloser(distanceSquared, id, dist[0], ids[0]))
            {
                // Meilleur que le pire des k : il prend sa place, puis on le fait "descendre"
                dist[0] = distanceSquared;
                ids[0] = id;
                SiftDown(0);
            }
        }

        /// <summary>Vide le tas dans results, du plus proche au plus lointain.</summary>
        public void PopAllSorted(List<int> results)
        {
            results.Clear();
            int n = count;
            for (int i = 0; i < n; i++) results.Add(0);

            // La racine est le plus lointain restant : on remplit le résultat depuis la fin
            for (int i = n - 1; i >= 0; i--)
            {
                results[i] = ids[0];
                count--;
                dist[0] = dist[count];
                ids[0] = ids[count];
                SiftDown(0);
            }
        }

        /// <summary>a est-il plus proche que b ? (distance, puis id en cas d'égalité)</summary>
        static bool IsCloser(float distA, int idA, float distB, int idB) =>
            distA < distB || (distA == distB && idA < idB);

        void SiftUp(int i)
        {
            while (i > 0)
            {
                int parent = (i - 1) / 2;
                // Tas-max : le parent doit être plus LOIN que son enfant
                if (!IsCloser(dist[parent], ids[parent], dist[i], ids[i])) break;
                Swap(i, parent);
                i = parent;
            }
        }

        void SiftDown(int i)
        {
            while (true)
            {
                int left = 2 * i + 1;
                int right = left + 1;
                int farthest = i;
                if (left < count && IsCloser(dist[farthest], ids[farthest], dist[left], ids[left])) farthest = left;
                if (right < count && IsCloser(dist[farthest], ids[farthest], dist[right], ids[right])) farthest = right;
                if (farthest == i) break;
                Swap(i, farthest);
                i = farthest;
            }
        }

        void Swap(int a, int b)
        {
            float d = dist[a]; dist[a] = dist[b]; dist[b] = d;
            int t = ids[a]; ids[a] = ids[b]; ids[b] = t;
        }
    }
}
