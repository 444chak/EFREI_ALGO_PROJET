using System;
using System.Collections.Generic;

namespace Spatial
{
    /// <summary>
    /// Quadtree : le monde est un carré, recoupé en 4 là où il y a beaucoup d'objets.
    /// Les zones denses sont découpées finement et les zones vides restent un seul nœud,
    /// si bien que la structure s'adapte à la répartition des objets.
    ///
    /// Chaque objet est rangé une seule fois, dans le plus petit nœud qui contient entièrement
    /// sa boîte. Un objet à cheval sur une ligne de coupe reste donc dans un nœud plus haut.
    /// Un nœud est découpé au-delà de "capacity" objets, sauf à la profondeur maximale
    /// (sinon 300 objets au même point feraient découper à l'infini).
    ///
    /// Les objets d'un nœud sont items[ItemStart .. ItemStart + ItemCount - 1], suivis de ceux
    /// de ses 4 enfants : tous les objets d'un sous-arbre sont contigus.
    /// Seuls les tests d'objets sont comptés dans Geometry.TestCount, pas ceux des nœuds.
    /// </summary>
    public sealed class Quadtree : ISpatialIndex
    {
        struct Node
        {
            public Aabb Region;     // carré couvert par le nœud
            public int FirstChild;  // indice du 1er des 4 enfants (rangés à la suite), -1 = feuille
            public int ItemStart;   // objets propres au nœud : items[ItemStart .. ItemStart + ItemCount - 1]
            public int ItemCount;
            public int Depth;
        }

        // Numérotation des enfants : 0 = bas-gauche, 1 = bas-droite, 2 = haut-gauche, 3 = haut-droite
        const int StaysHere = -1;

        readonly int capacity;
        readonly int maxDepth;

        Entity[] entities;
        int count;

        Node[] nodes = new Node[16];
        int nodeCount;
        int[] items = new int[0];       // ids des objets, regroupés nœud par nœud
        int[] scratch = new int[0];     // tampon pour le tri par comptage pendant la construction
        int[] quadrantOf = new int[0];  // quadrantOf[id] = enfant choisi pendant la construction

        readonly KnnCollector knn = new KnnCollector();

        /// <param name="capacity">Nombre d'objets au-delà duquel un nœud est découpé.</param>
        /// <param name="maxDepth">Profondeur maximale (0 = un seul nœud, équivalent à la force brute).</param>
        public Quadtree(int capacity = 8, int maxDepth = 16)
        {
            this.capacity = Math.Max(1, capacity);
            this.maxDepth = Math.Max(0, maxDepth);
        }

        public string Name => "Quadtree";
        public int NodeCount => nodeCount;

        // ------------------------------------------------------------------
        // Construction
        // ------------------------------------------------------------------

        public void Build(Entity[] entities, int count)
        {
            this.entities = entities;
            this.count = count;

            if (items.Length < count)
            {
                items = new int[count];
                scratch = new int[count];
                quadrantOf = new int[count];
            }
            for (int i = 0; i < count; i++) items[i] = i;

            nodeCount = 0;
            int root = NewNode(RootRegion(), 0);
            BuildNode(root, 0, count);
        }

        /// <summary>
        /// Les objets ont bougé : on reconstruit. C'est simple et déjà en O(n log n) ;
        /// les tableaux sont réutilisés, donc aucune allocation d'une image à l'autre.
        /// (Une mise à jour incrémentale serait plus rapide quand peu d'objets changent de nœud.)
        /// </summary>
        public void Update(Entity[] entities, int count) => Build(entities, count);

        /// <summary>Un carré qui contient tous les objets (carré : les enfants restent carrés).</summary>
        Aabb RootRegion()
        {
            if (count == 0) return new Aabb(new Vec2(0f, 0f), new Vec2(1f, 1f));

            Aabb bounds = Aabb.Empty;
            for (int i = 0; i < count; i++) bounds = Aabb.Union(bounds, entities[i].Bounds);

            float side = MathF.Max(bounds.Width, bounds.Height);
            if (!(side > 0f)) side = 1f;
            return new Aabb(bounds.Min, new Vec2(bounds.Min.X + side, bounds.Min.Y + side));
        }

        int NewNode(Aabb region, int depth)
        {
            if (nodeCount == nodes.Length) Array.Resize(ref nodes, nodes.Length * 2);
            nodes[nodeCount] = new Node { Region = region, FirstChild = -1, Depth = depth };
            return nodeCount++;
        }

        /// <summary>
        /// Construit le nœud à partir des objets items[start .. end - 1] (qui tiennent tous dans son carré).
        /// Attention : on utilise des indices de nœuds et pas des références, car le tableau
        /// nodes peut être réalloué quand on crée des enfants.
        /// </summary>
        void BuildNode(int nodeIndex, int start, int end)
        {
            int n = end - start;
            nodes[nodeIndex].ItemStart = start;
            nodes[nodeIndex].ItemCount = n;

            // Assez peu d'objets, ou trop profond : c'est une feuille
            if (n <= capacity || nodes[nodeIndex].Depth >= maxDepth) return;

            Aabb region = nodes[nodeIndex].Region;
            Vec2 mid = region.Center;

            // 1. Pour chaque objet : reste ici (-1) ou descend dans l'enfant 0..3 ?
            //    (stackalloc : petit tableau sur la pile, aucune allocation pour le ramasse-miettes)
            Span<int> bucketSize = stackalloc int[5]; // case 0 = reste ici, cases 1..4 = enfants 0..3
            for (int i = start; i < end; i++)
            {
                int id = items[i];
                int q = ChildFor(entities[id].Bounds, mid);
                quadrantOf[id] = q;
                bucketSize[q + 1]++;
            }

            // Personne ne peut descendre (tous à cheval sur les lignes de coupe) : inutile de découper
            if (bucketSize[0] == n) return;

            // 2. Tri par comptage : d'abord ceux qui restent ici, puis ceux de l'enfant 0, 1, 2, 3
            Span<int> bucketStart = stackalloc int[6];
            bucketStart[0] = start;
            for (int b = 0; b < 5; b++) bucketStart[b + 1] = bucketStart[b] + bucketSize[b];

            Span<int> next = stackalloc int[5];
            for (int b = 0; b < 5; b++) next[b] = bucketStart[b];
            for (int i = start; i < end; i++)
            {
                int id = items[i];
                scratch[next[quadrantOf[id] + 1]++] = id;
            }
            Array.Copy(scratch, start, items, start, n);

            nodes[nodeIndex].ItemCount = bucketSize[0];

            // 3. Les 4 enfants sont créés à la suite, puis construits chacun avec sa part des objets
            int depth = nodes[nodeIndex].Depth;
            int first = nodeCount;
            for (int q = 0; q < 4; q++) NewNode(ChildRegion(region, mid, q), depth + 1);
            nodes[nodeIndex].FirstChild = first;

            for (int q = 0; q < 4; q++)
                BuildNode(first + q, bucketStart[q + 1], bucketStart[q + 2]);
        }

        /// <summary>
        /// Enfant qui contient entièrement la boîte, ou StaysHere si elle touche une ligne de coupe.
        /// Les comparaisons sont strictes : deux objets rangés dans deux enfants différents
        /// ne peuvent donc pas se toucher (ce qui rend la recherche de paires juste).
        /// </summary>
        static int ChildFor(Aabb box, Vec2 mid)
        {
            int col = box.Max.X < mid.X ? 0 : (box.Min.X > mid.X ? 1 : -1);
            int row = box.Max.Y < mid.Y ? 0 : (box.Min.Y > mid.Y ? 1 : -1);
            if (col < 0 || row < 0) return StaysHere;
            return row * 2 + col;
        }

        static Aabb ChildRegion(Aabb region, Vec2 mid, int q)
        {
            bool right = (q & 1) != 0;
            bool top = (q & 2) != 0;
            return new Aabb(
                new Vec2(right ? mid.X : region.Min.X, top ? mid.Y : region.Min.Y),
                new Vec2(right ? region.Max.X : mid.X, top ? region.Max.Y : mid.Y));
        }

        // ------------------------------------------------------------------
        // Requêtes : on descend seulement dans les nœuds qui touchent la zone cherchée.
        // C'est juste car chaque objet est entièrement contenu dans le carré de son nœud.
        // ------------------------------------------------------------------

        public void QueryRect(Aabb rect, List<int> results)
        {
            results.Clear();
            if (count > 0) CollectRect(0, rect, results);
        }

        void CollectRect(int nodeIndex, Aabb rect, List<int> results)
        {
            Node node = nodes[nodeIndex];
            if (!node.Region.Overlaps(rect)) return;

            for (int i = node.ItemStart; i < node.ItemStart + node.ItemCount; i++)
            {
                Entity e = entities[items[i]];
                if (Geometry.CircleOverlapsRect(e.Pos, e.Radius, rect))
                    results.Add(e.Id);
            }

            if (node.FirstChild >= 0)
                for (int q = 0; q < 4; q++) CollectRect(node.FirstChild + q, rect, results);
        }

        public void QueryCircle(Vec2 center, float radius, List<int> results)
        {
            results.Clear();
            if (count > 0) CollectCircle(0, center, radius, results);
        }

        void CollectCircle(int nodeIndex, Vec2 center, float radius, List<int> results)
        {
            Node node = nodes[nodeIndex];
            if (node.Region.DistanceSquaredTo(center) > radius * radius) return;

            for (int i = node.ItemStart; i < node.ItemStart + node.ItemCount; i++)
            {
                Entity e = entities[items[i]];
                if (Geometry.CirclesOverlap(center, radius, e.Pos, e.Radius))
                    results.Add(e.Id);
            }

            if (node.FirstChild >= 0)
                for (int q = 0; q < 4; q++) CollectCircle(node.FirstChild + q, center, radius, results);
        }

        /// <summary>
        /// Parcours en profondeur avec élagage : on ignore un nœud dont le carré est plus loin
        /// que le k-ième meilleur candidat. Les enfants sont visités du plus proche au plus lointain,
        /// pour trouver vite de bons candidats et élaguer davantage la suite.
        /// </summary>
        public void KNearest(Vec2 point, int k, List<int> results)
        {
            results.Clear();
            if (k <= 0 || count == 0) return;

            knn.Reset(Math.Min(k, count));
            SearchNearest(0, point);
            knn.PopAllSorted(results);
        }

        void SearchNearest(int nodeIndex, Vec2 point)
        {
            Node node = nodes[nodeIndex];
            // Strictement plus loin : à distance égale, un id plus petit pourrait encore gagner
            if (node.Region.DistanceSquaredTo(point) > knn.WorstDistanceSquared) return;

            for (int i = node.ItemStart; i < node.ItemStart + node.ItemCount; i++)
            {
                int id = items[i];
                knn.Offer(id, Geometry.MeasureDistanceSquared(point, entities[id].Pos));
            }

            if (node.FirstChild < 0) return;

            // Trier les 4 enfants par distance au point (tri par insertion, 4 éléments)
            Span<int> order = stackalloc int[4];
            Span<float> dist = stackalloc float[4];
            for (int q = 0; q < 4; q++)
            {
                float d = nodes[node.FirstChild + q].Region.DistanceSquaredTo(point);
                int j = q;
                while (j > 0 && dist[j - 1] > d)
                {
                    dist[j] = dist[j - 1];
                    order[j] = order[j - 1];
                    j--;
                }
                dist[j] = d;
                order[j] = q;
            }

            for (int j = 0; j < 4; j++) SearchNearest(node.FirstChild + order[j], point);
        }

        /// <summary>
        /// Paires en collision. Deux objets ne peuvent se toucher que si l'un est rangé dans le nœud
        /// de l'autre ou dans un de ses descendants (deux enfants différents ne se touchent pas).
        /// Donc, pour chaque objet : on le teste contre les objets suivants de son nœud, puis contre
        /// ceux des sous-arbres en dessous (en élaguant les nœuds que sa boîte ne touche pas).
        /// Chaque paire est trouvée exactement une fois, depuis l'objet rangé le plus haut.
        /// </summary>
        public void FindAllPairs(List<Pair> pairs)
        {
            pairs.Clear();
            for (int nodeIndex = 0; nodeIndex < nodeCount; nodeIndex++)
            {
                Node node = nodes[nodeIndex];
                int end = node.ItemStart + node.ItemCount;
                for (int i = node.ItemStart; i < end; i++)
                {
                    Entity a = entities[items[i]];

                    // Contre les autres objets du même nœud
                    for (int j = i + 1; j < end; j++)
                    {
                        Entity b = entities[items[j]];
                        if (Geometry.CirclesOverlap(a.Pos, a.Radius, b.Pos, b.Radius))
                            pairs.Add(new Pair(a.Id, b.Id));
                    }

                    // Contre les objets rangés plus bas
                    if (node.FirstChild >= 0)
                    {
                        Aabb box = a.Bounds;
                        for (int q = 0; q < 4; q++) PairsBelow(a, box, node.FirstChild + q, pairs);
                    }
                }
            }
        }

        void PairsBelow(Entity a, Aabb box, int nodeIndex, List<Pair> pairs)
        {
            Node node = nodes[nodeIndex];
            if (!node.Region.Overlaps(box)) return;

            for (int i = node.ItemStart; i < node.ItemStart + node.ItemCount; i++)
            {
                Entity b = entities[items[i]];
                if (Geometry.CirclesOverlap(a.Pos, a.Radius, b.Pos, b.Radius))
                    pairs.Add(new Pair(a.Id, b.Id));
            }

            if (node.FirstChild >= 0)
                for (int q = 0; q < 4; q++) PairsBelow(a, box, node.FirstChild + q, pairs);
        }

        // ------------------------------------------------------------------
        // Mémoire et dessin
        // ------------------------------------------------------------------

        /// <summary>Un nœud = Aabb (16 octets) + 4 entiers (16 octets).</summary>
        const int NodeBytes = 32;

        public long MemoryBytes() =>
            (long)NodeBytes * nodes.Length
            + 4L * (items.Length + scratch.Length + quadrantOf.Length)
            + knn.MemoryBytes();

        public void DebugDraw(IDebugDrawer drawer)
        {
            var outline = new DebugColor(0.35f, 0.85f, 0.65f, 0.30f); // vert d'eau : la couleur du quadtree
            for (int i = 0; i < nodeCount; i++)
            {
                Node node = nodes[i];

                // Nœuds qui contiennent des objets, d'autant plus visibles qu'ils en ont
                if (node.ItemCount > 0)
                {
                    float fill = MathF.Min(1f, node.ItemCount / (float)capacity);
                    drawer.FillRect(node.Region, new DebugColor(0.10f, 0.62f, 0.44f, 0.06f + 0.30f * fill));
                }
                drawer.DrawRect(node.Region, outline);
            }
        }
    }
}
