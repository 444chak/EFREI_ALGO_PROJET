using System.Collections.Generic;
using System.Diagnostics;
using Spatial;

/// <summary>
/// Mesure tous les algorithmes sur la scène affichée, pour les comparer en direct dans Unity.
/// Appelé environ une fois par seconde (pas à chaque image : ce serait trop lent).
/// </summary>
public sealed class AlgorithmComparer
{
    public sealed class Result
    {
        public string Name;
        public double RebuildMs;
        public double PairsMs = double.NaN;  // NaN = non mesuré (force brute trop lente)
        public long PairsTests;
        public bool PairsTestsComputed;      // vrai : calculé avec la formule n(n-1)/2 au lieu d'être mesuré
    }

    /// <summary>Au-delà, on ne lance pas la recherche de paires de la force brute (O(n²) : l'image se figerait).</summary>
    public const int BruteForcePairsMaxN = 5000;

    public readonly Result[] Results;
    readonly ISpatialIndex[] indexes;
    readonly List<Pair> pairs = new List<Pair>();
    readonly Stopwatch stopwatch = new Stopwatch();

    public bool HasResults { get; private set; }

    public AlgorithmComparer()
    {
        int n = IndexCatalog.Names.Length;
        indexes = new ISpatialIndex[n];
        Results = new Result[n];
        for (int i = 0; i < n; i++)
        {
            indexes[i] = IndexCatalog.Create(IndexCatalog.Names[i]);
            Results[i] = new Result { Name = IndexCatalog.Names[i] };
        }
    }

    public void Measure(Scene scene)
    {
        int n = scene.Count;
        for (int i = 0; i < indexes.Length; i++)
        {
            ISpatialIndex index = indexes[i];
            Result r = Results[i];

            // Reconstruction (c'est aussi ce que coûte la mise à jour quand tout bouge)
            stopwatch.Restart();
            index.Build(scene.Entities, n);
            stopwatch.Stop();
            r.RebuildMs = stopwatch.Elapsed.TotalMilliseconds;

            if (index is BruteForce && n > BruteForcePairsMaxN)
            {
                // Trop lent à mesurer, mais le nombre de tests est connu exactement : une paire sur deux objets
                r.PairsMs = double.NaN;
                r.PairsTests = (long)n * (n - 1) / 2;
                r.PairsTestsComputed = true;
                continue;
            }

            long before = Geometry.TestCount;
            stopwatch.Restart();
            index.FindAllPairs(pairs);
            stopwatch.Stop();
            r.PairsMs = stopwatch.Elapsed.TotalMilliseconds;
            r.PairsTests = Geometry.TestCount - before;
            r.PairsTestsComputed = false;
        }
        HasResults = true;
    }
}
