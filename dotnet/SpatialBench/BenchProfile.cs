namespace SpatialBench;

/// <summary>Quelles scènes mesurer, et avec quelle rigueur.</summary>
sealed class BenchProfile
{
    /// <summary>Nombres d'objets testés.</summary>
    public int[] Counts;

    /// <summary>Nombre de répétitions par mesure (on garde la médiane).</summary>
    public int Repetitions;

    /// <summary>Nombre de requêtes de chaque type (rectangle, cercle, k plus proches).</summary>
    public int Queries;

    /// <summary>Nombre d'images simulées pour mesurer la mise à jour.</summary>
    public int UpdateFrames;

    /// <summary>Au-delà de ce N, on ne mesure pas les paires de la force brute (trop long en O(n²)).</summary>
    public int BruteForcePairsMaxN;

    /// <summary>k pour la requête des k plus proches voisins.</summary>
    public int K = 10;

    public static BenchProfile FromName(string name) => name switch
    {
        "quick" => new BenchProfile
        {
            Counts = new[] { 500, 1000, 2000, 5000, 10000 },
            Repetitions = 3,
            Queries = 500,
            UpdateFrames = 10,
            BruteForcePairsMaxN = 10000,
        },
        "full" => new BenchProfile
        {
            Counts = new[] { 500, 1000, 2000, 5000, 10000, 20000, 50000, 100000 },
            Repetitions = 7,
            Queries = 2000,
            UpdateFrames = 30,
            BruteForcePairsMaxN = 20000,
        },
        _ => null,
    };
}
