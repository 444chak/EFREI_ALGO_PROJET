using System;
using System.Collections.Generic;

namespace Spatial
{
    /// <summary>
    /// Grille uniforme : le monde est découpé en cases carrées de même taille.
    /// Chaque objet est rangé dans toutes les cases que sa boîte englobante touche.
    /// Une requête ne regarde que les cases qu'elle touche, au lieu des n objets.
    ///
    /// Stockage compact (comme un tri par comptage), sans une liste par case :
    ///   les objets de la case c sont cellItems[cellStart[c]] ... cellItems[cellStart[c + 1] - 1].
    ///
    /// Complexités (densité homogène, taille de case adaptée) :
    ///   construction O(n + cases), requête O(1 + résultats), toutes les paires ~O(n),
    ///   mise à jour = reconstruction O(n + cases).
    /// Point faible : amas très denses ou objets très gros (un objet couvre beaucoup de cases).
    /// </summary>
    public sealed class UniformGrid : ISpatialIndex
    {
        readonly float requestedCellSize; // 0 = choix automatique

        Entity[] entities;
        int count;

        float cellSize;
        Vec2 origin;          // coin bas-gauche de la grille
        Aabb gridBounds;      // boîte qui contient tous les objets
        int cols, rows;

        int[] cellStart = new int[2];
        int[] cellItems = new int[0];

        // Pour ne pas renvoyer deux fois un objet présent dans plusieurs cases :
        // visitStamp[id] == currentStamp  <=>  objet déjà vu pendant la requête en cours.
        int[] visitStamp = new int[0];
        int currentStamp;

        readonly KnnCollector knn = new KnnCollector();

        /// <param name="cellSize">Côté d'une case. 0 = automatique (voir AutoCellSize).</param>
        public UniformGrid(float cellSize = 0f)
        {
            requestedCellSize = cellSize;
        }

        public string Name => "UniformGrid";
        public float CellSize => cellSize;
        public int Columns => cols;
        public int Rows => rows;

        // ------------------------------------------------------------------
        // Construction
        // ------------------------------------------------------------------

        public void Build(Entity[] entities, int count)
        {
            this.entities = entities;
            this.count = count;
            cellSize = 0f; // sera choisie dans Rebuild
            Rebuild();
        }

        public void Update(Entity[] entities, int count)
        {
            // Pour une grille, reconstruire est déjà en O(n) : c'est la mise à jour standard.
            // On garde la taille de case choisie au Build.
            this.entities = entities;
            this.count = count;
            Rebuild();
        }

        void Rebuild()
        {
            // 1. Boîte qui contient tous les objets
            Aabb bounds = Aabb.Empty;
            float radiusSum = 0f;
            for (int i = 0; i < count; i++)
            {
                bounds = Aabb.Union(bounds, entities[i].Bounds);
                radiusSum += entities[i].Radius;
            }
            if (count == 0) bounds = new Aabb(new Vec2(0f, 0f), new Vec2(1f, 1f));
            gridBounds = bounds;

            // 2. Taille des cases (choisie une seule fois, au Build)
            if (cellSize <= 0f)
                cellSize = requestedCellSize > 0f ? requestedCellSize : AutoCellSize(bounds, count, radiusSum);

            // 3. Nombre de colonnes / lignes
            ComputeDimensions(bounds);

            // 4. Rangement des objets dans les cases
            Fill();
        }

        /// <summary>
        /// Règle par défaut : environ 1 objet par case en moyenne, mais jamais moins
        /// que le diamètre moyen (sinon chaque objet occuperait beaucoup de cases).
        /// </summary>
        static float AutoCellSize(Aabb bounds, int count, float radiusSum)
        {
            if (count == 0) return 1f;
            float meanDiameter = 2f * radiusSum / count;
            float oneObjectPerCell = MathF.Sqrt(bounds.Width * bounds.Height / count);
            float size = MathF.Max(meanDiameter, oneObjectPerCell);
            return size > 1e-6f ? size : 1f;
        }

        void ComputeDimensions(Aabb bounds)
        {
            origin = bounds.Min;
            // Plafond du nombre de cases, pour ne pas exploser la mémoire si les cases sont minuscules
            long maxCells = Math.Max(1024L, 4L * count);
            while (true)
            {
                double c = Math.Max(1.0, Math.Ceiling(bounds.Width / cellSize));
                double r = Math.Max(1.0, Math.Ceiling(bounds.Height / cellSize));
                if (c * r <= maxCells)
                {
                    cols = (int)c;
                    rows = (int)r;
                    return;
                }
                cellSize *= 2f; // trop de cases : on les agrandit
            }
        }

        void Fill()
        {
            int cellCount = cols * rows;
            if (cellStart.Length < cellCount + 1) cellStart = new int[cellCount + 1];
            else Array.Clear(cellStart, 0, cellCount + 1);

            if (visitStamp.Length < count)
            {
                visitStamp = new int[count];
                currentStamp = 0;
            }

            // Passe 1 : compter combien d'objets tombent dans chaque case
            long total = 0;
            for (int id = 0; id < count; id++)
            {
                CellRange(entities[id].Bounds, out int x0, out int y0, out int x1, out int y1);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                        cellStart[y * cols + x]++;
                total += (long)(x1 - x0 + 1) * (y1 - y0 + 1);
            }
            if (total > int.MaxValue)
                throw new InvalidOperationException("Grille : trop d'entrées (cases trop petites pour des objets trop gros).");

            // Somme cumulée : cellStart[c] devient la FIN de la case c dans cellItems
            int sum = 0;
            for (int c = 0; c < cellCount; c++)
            {
                sum += cellStart[c];
                cellStart[c] = sum;
            }
            cellStart[cellCount] = sum;

            // Passe 2 : on range chaque objet en reculant depuis la fin de sa case.
            // À la fin, cellStart[c] pointe exactement sur le DÉBUT de la case c.
            if (cellItems.Length < total) cellItems = new int[total];
            for (int id = 0; id < count; id++)
            {
                CellRange(entities[id].Bounds, out int x0, out int y0, out int x1, out int y1);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        int c = y * cols + x;
                        cellStart[c]--;
                        cellItems[cellStart[c]] = id;
                    }
            }
        }

        // ------------------------------------------------------------------
        // Outils : passer d'une position du monde à une case
        // ------------------------------------------------------------------

        /// <summary>Colonne de la case qui contient x (ramenée dans la grille si x est en dehors).</summary>
        int CellX(float x)
        {
            float f = (x - origin.X) / cellSize;
            if (!(f >= 0f)) return 0;        // gère aussi NaN
            if (f >= cols) return cols - 1;
            return (int)f;
        }

        int CellY(float y)
        {
            float f = (y - origin.Y) / cellSize;
            if (!(f >= 0f)) return 0;
            if (f >= rows) return rows - 1;
            return (int)f;
        }

        /// <summary>Cases touchées par une boîte : colonnes x0..x1, lignes y0..y1.</summary>
        void CellRange(Aabb box, out int x0, out int y0, out int x1, out int y1)
        {
            x0 = CellX(box.Min.X);
            x1 = CellX(box.Max.X);
            y0 = CellY(box.Min.Y);
            y1 = CellY(box.Max.Y);
        }

        Aabb CellBox(int x, int y)
        {
            var min = new Vec2(origin.X + x * cellSize, origin.Y + y * cellSize);
            return new Aabb(min, new Vec2(min.X + cellSize, min.Y + cellSize));
        }

        void NextStamp()
        {
            currentStamp++;
            if (currentStamp == int.MaxValue)
            {
                Array.Clear(visitStamp, 0, visitStamp.Length);
                currentStamp = 1;
            }
        }

        // ------------------------------------------------------------------
        // Requêtes
        // ------------------------------------------------------------------

        public void QueryRect(Aabb rect, List<int> results)
        {
            results.Clear();
            if (count == 0 || !rect.Overlaps(gridBounds)) return;

            NextStamp();
            CellRange(rect, out int x0, out int y0, out int x1, out int y1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int c = y * cols + x;
                    for (int i = cellStart[c]; i < cellStart[c + 1]; i++)
                    {
                        int id = cellItems[i];
                        if (visitStamp[id] == currentStamp) continue; // déjà vu via une autre case
                        visitStamp[id] = currentStamp;

                        Entity e = entities[id];
                        if (Geometry.CircleOverlapsRect(e.Pos, e.Radius, rect))
                            results.Add(id);
                    }
                }
        }

        public void QueryCircle(Vec2 center, float radius, List<int> results)
        {
            results.Clear();
            Aabb box = Aabb.FromCircle(center, radius);
            if (count == 0 || !box.Overlaps(gridBounds)) return;

            NextStamp();
            CellRange(box, out int x0, out int y0, out int x1, out int y1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int c = y * cols + x;
                    for (int i = cellStart[c]; i < cellStart[c + 1]; i++)
                    {
                        int id = cellItems[i];
                        if (visitStamp[id] == currentStamp) continue;
                        visitStamp[id] = currentStamp;

                        Entity e = entities[id];
                        if (Geometry.CirclesOverlap(center, radius, e.Pos, e.Radius))
                            results.Add(id);
                    }
                }
        }

        /// <summary>
        /// Recherche par anneaux : on visite la case du point, puis l'anneau de cases autour,
        /// puis l'anneau suivant... On s'arrête dès que le k-ième meilleur candidat est plus proche
        /// que tout ce qui n'a pas encore été visité.
        /// </summary>
        public void KNearest(Vec2 point, int k, List<int> results)
        {
            results.Clear();
            if (k <= 0 || count == 0) return;

            knn.Reset(Math.Min(k, count));
            NextStamp();

            int cx = CellX(point.X);
            int cy = CellY(point.Y);
            int maxRing = Math.Max(Math.Max(cx, cols - 1 - cx), Math.Max(cy, rows - 1 - cy));

            for (int r = 0; r <= maxRing; r++)
            {
                VisitRing(point, cx, cy, r);

                if (knn.IsFull)
                {
                    float covered = CoveredRadius(point, cx, cy, r);
                    // Tout objet non visité est à une distance >= covered : on peut s'arrêter
                    if (knn.WorstDistanceSquared < covered * covered) break;
                }
            }
            knn.PopAllSorted(results);
        }

        /// <summary>Visite les cases situées exactement à r cases (bord du carré) de (cx, cy).</summary>
        void VisitRing(Vec2 point, int cx, int cy, int r)
        {
            for (int y = cy - r; y <= cy + r; y++)
            {
                if (y < 0 || y >= rows) continue;
                bool topOrBottom = (y == cy - r || y == cy + r);
                int step = topOrBottom ? 1 : 2 * r; // au milieu : seulement les cases de gauche et de droite
                for (int x = cx - r; x <= cx + r; x += step)
                {
                    if (x < 0 || x >= cols) continue;
                    int c = y * cols + x;
                    for (int i = cellStart[c]; i < cellStart[c + 1]; i++)
                    {
                        int id = cellItems[i];
                        if (visitStamp[id] == currentStamp) continue;
                        visitStamp[id] = currentStamp;
                        knn.Offer(id, Geometry.MeasureDistanceSquared(point, entities[id].Pos));
                    }
                }
            }
        }

        /// <summary>
        /// Rayon du plus grand disque centré sur point entièrement couvert par les cases déjà visitées.
        /// Un côté qui touche le bord de la grille compte comme infini (il n'y a rien au-delà).
        /// </summary>
        float CoveredRadius(Vec2 p, int cx, int cy, int r)
        {
            float covered = float.PositiveInfinity;
            if (cx - r > 0) covered = MathF.Min(covered, p.X - (origin.X + (cx - r) * cellSize));
            if (cx + r < cols - 1) covered = MathF.Min(covered, origin.X + (cx + r + 1) * cellSize - p.X);
            if (cy - r > 0) covered = MathF.Min(covered, p.Y - (origin.Y + (cy - r) * cellSize));
            if (cy + r < rows - 1) covered = MathF.Min(covered, origin.Y + (cy + r + 1) * cellSize - p.Y);
            return MathF.Max(0f, covered);
        }

        /// <summary>
        /// Paires en collision : on ne compare que les objets d'une même case.
        /// Deux objets à cheval sur plusieurs cases peuvent se retrouver ensemble dans plusieurs cases :
        /// on ne garde la paire que dans la case qui contient le coin bas-gauche de l'intersection
        /// de leurs boîtes (ce coin est dans les deux boîtes, donc cette case contient les deux objets).
        /// Résultat : chaque paire exactement une fois, sans structure annexe.
        /// </summary>
        public void FindAllPairs(List<Pair> pairs)
        {
            pairs.Clear();
            for (int cy = 0; cy < rows; cy++)
                for (int cx = 0; cx < cols; cx++)
                {
                    int c = cy * cols + cx;
                    int start = cellStart[c];
                    int end = cellStart[c + 1];
                    for (int i = start; i < end; i++)
                    {
                        Entity a = entities[cellItems[i]];
                        for (int j = i + 1; j < end; j++)
                        {
                            Entity b = entities[cellItems[j]];
                            if (!Geometry.CirclesOverlap(a.Pos, a.Radius, b.Pos, b.Radius)) continue;

                            float ix = MathF.Max(a.Pos.X - a.Radius, b.Pos.X - b.Radius);
                            float iy = MathF.Max(a.Pos.Y - a.Radius, b.Pos.Y - b.Radius);
                            if (CellX(ix) == cx && CellY(iy) == cy)
                                pairs.Add(new Pair(a.Id, b.Id));
                        }
                    }
                }
        }

        // ------------------------------------------------------------------
        // Mémoire et dessin
        // ------------------------------------------------------------------

        public long MemoryBytes() =>
            4L * (cellStart.Length + cellItems.Length + visitStamp.Length) + knn.MemoryBytes();

        public void DebugDraw(IDebugDrawer drawer)
        {
            if (cols == 0) return;

            // Cases non vides, d'autant plus visibles qu'elles sont remplies
            // (orange : la couleur de la grille dans les graphiques et dans Unity)
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < cols; x++)
                {
                    int c = y * cols + x;
                    int n = cellStart[c + 1] - cellStart[c];
                    if (n == 0) continue;
                    float fill = MathF.Min(1f, n / 8f);
                    drawer.FillRect(CellBox(x, y), new DebugColor(0.85f, 0.35f, 0.15f, 0.06f + 0.34f * fill));
                }

            // Lignes de la grille (seulement si elles restent lisibles)
            if (cols <= 400 && rows <= 400)
            {
                var line = new DebugColor(0.95f, 0.55f, 0.35f, 0.12f);
                float x0 = origin.X, y0 = origin.Y;
                float x1 = origin.X + cols * cellSize, y1 = origin.Y + rows * cellSize;
                for (int x = 0; x <= cols; x++)
                    drawer.DrawLine(new Vec2(x0 + x * cellSize, y0), new Vec2(x0 + x * cellSize, y1), line);
                for (int y = 0; y <= rows; y++)
                    drawer.DrawLine(new Vec2(x0, y0 + y * cellSize), new Vec2(x1, y0 + y * cellSize), line);
            }
        }
    }
}
