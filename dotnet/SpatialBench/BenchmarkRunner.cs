using System;
using System.Collections.Generic;
using System.Diagnostics;
using Spatial;

namespace SpatialBench;

/// <summary>Les résultats d'un algorithme sur une scène.</summary>
sealed class Measurement
{
    public string Algo;
    public double BuildMs;
    public long MemoryBytes;        // calculée par la structure elle-même
    public long AllocatedBytes;     // mesurée par le GC pendant une construction (vérification croisée)
    public double RectUs, CircleUs, KnnUs;            // temps moyen par requête, en microsecondes
    public double RectTests, CircleTests, KnnTests;   // tests d'intersection moyens par requête
    public double PairsMs = double.NaN;               // NaN = non mesuré (force brute trop lente)
    public long PairsTests = -1;
    public long PairCount = -1;
    public double UpdateMs;
}

/// <summary>Les mêmes requêtes aléatoires pour tous les algorithmes (comparaison équitable).</summary>
sealed class QuerySet
{
    public Aabb[] Rects;
    public Vec2[] CircleCenters;
    public float CircleRadius;
    public Vec2[] Points;

    public static QuerySet Create(Scene scene, int count, ulong seed)
    {
        var rng = new Rng(seed);
        float w = scene.Bounds.Width;
        float half = 0.025f * w;   // rectangles de 5 % du monde
        var q = new QuerySet
        {
            Rects = new Aabb[count],
            CircleCenters = new Vec2[count],
            CircleRadius = 0.025f * w,
            Points = new Vec2[count],
        };
        for (int i = 0; i < count; i++)
        {
            var c = new Vec2(rng.Range(0f, w), rng.Range(0f, w));
            q.Rects[i] = new Aabb(new Vec2(c.X - half, c.Y - half), new Vec2(c.X + half, c.Y + half));
            q.CircleCenters[i] = new Vec2(rng.Range(0f, w), rng.Range(0f, w));
            q.Points[i] = new Vec2(rng.Range(0f, w), rng.Range(0f, w));
        }
        return q;
    }
}

/// <summary>Parcourt toutes les scènes du profil et mesure chaque algorithme.</summary>
sealed class BenchmarkRunner
{
    readonly BenchProfile profile;
    readonly CsvResultWriter csv;

    public BenchmarkRunner(BenchProfile profile, CsvResultWriter csv)
    {
        this.profile = profile;
        this.csv = csv;
    }

    public void Run()
    {
        foreach (int n in profile.Counts)
            foreach (Distribution distribution in Enum.GetValues<Distribution>())
                foreach (SizeMode sizes in Enum.GetValues<SizeMode>())
                {
                    var config = new SceneConfig { Count = n, Distribution = distribution, Sizes = sizes, Seed = 42 };
                    Scene scene = SceneGenerator.Generate(config);
                    QuerySet queries = QuerySet.Create(scene, profile.Queries, seed: 7);

                    Console.WriteLine();
                    Console.WriteLine($"=== {config} ===");
                    ConsoleTable.PrintHeader();

                    foreach (string algo in IndexCatalog.Names)
                    {
                        Measurement m = MeasureOne(algo, scene, queries);
                        ConsoleTable.PrintRow(m);
                        csv.Write(config, m);
                    }
                }
    }

    Measurement MeasureOne(string algo, Scene scene, QuerySet queries)
    {
        var m = new Measurement { Algo = algo };
        int reps = profile.Repetitions;

        // --- Construction (une structure neuve à chaque fois : on mesure aussi les allocations) ---
        ISpatialIndex index = null;
        m.BuildMs = Timing.MedianMs(reps, () =>
        {
            index = IndexCatalog.Create(algo);
            index.Build(scene.Entities, scene.Count);
        });
        m.MemoryBytes = index.MemoryBytes();

        long before = GC.GetAllocatedBytesForCurrentThread();
        IndexCatalog.Create(algo).Build(scene.Entities, scene.Count);
        m.AllocatedBytes = GC.GetAllocatedBytesForCurrentThread() - before;

        // --- Requêtes ---
        var results = new List<int>(256);
        int q = queries.Rects.Length;

        Action rect = () => { for (int i = 0; i < q; i++) index.QueryRect(queries.Rects[i], results); };
        Action circle = () => { for (int i = 0; i < q; i++) index.QueryCircle(queries.CircleCenters[i], queries.CircleRadius, results); };
        Action knn = () => { for (int i = 0; i < q; i++) index.KNearest(queries.Points[i], profile.K, results); };

        m.RectUs = Timing.MedianMs(reps, rect) * 1000.0 / q;
        m.RectTests = (double)Timing.CountTests(rect) / q;
        m.CircleUs = Timing.MedianMs(reps, circle) * 1000.0 / q;
        m.CircleTests = (double)Timing.CountTests(circle) / q;
        m.KnnUs = Timing.MedianMs(reps, knn) * 1000.0 / q;
        m.KnnTests = (double)Timing.CountTests(knn) / q;

        // --- Toutes les paires ---
        bool tooSlow = algo == "BruteForce" && scene.Count > profile.BruteForcePairsMaxN;
        if (!tooSlow)
        {
            var pairs = new List<Pair>();
            Action findPairs = () => index.FindAllPairs(pairs);
            m.PairsMs = Timing.MedianMs(reps, findPairs);
            m.PairsTests = Timing.CountTests(findPairs);
            m.PairCount = pairs.Count;
        }

        // --- Mise à jour : les objets bougent pendant quelques images ---
        // (copie des objets pour que chaque algorithme voie exactement le même mouvement)
        var moving = new Scene { Entities = (Entity[])scene.Entities.Clone(), Count = scene.Count, Bounds = scene.Bounds };
        ISpatialIndex dynamicIndex = IndexCatalog.Create(algo);
        dynamicIndex.Build(moving.Entities, moving.Count);
        var frameTimes = new double[profile.UpdateFrames];
        for (int f = 0; f < profile.UpdateFrames; f++)
        {
            Mover.Step(moving, 1f / 60f); // non mesuré : c'est le "jeu" qui fait bouger les objets
            var sw = Stopwatch.StartNew();
            dynamicIndex.Update(moving.Entities, moving.Count);
            sw.Stop();
            frameTimes[f] = sw.Elapsed.TotalMilliseconds;
        }
        Array.Sort(frameTimes);
        m.UpdateMs = frameTimes[frameTimes.Length / 2];

        return m;
    }
}

/// <summary>Outils de mesure.</summary>
static class Timing
{
    /// <summary>Exécute action plusieurs fois et renvoie la durée médiane en millisecondes.</summary>
    public static double MedianMs(int repetitions, Action action)
    {
        action(); // échauffement : le JIT compile le code au premier appel

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        var times = new double[repetitions];
        for (int i = 0; i < repetitions; i++)
        {
            var sw = Stopwatch.StartNew();
            action();
            sw.Stop();
            times[i] = sw.Elapsed.TotalMilliseconds;
        }
        Array.Sort(times);
        return times[repetitions / 2];
    }

    /// <summary>Nombre de tests d'intersection effectués par action (identique sur tous les PC).</summary>
    public static long CountTests(Action action)
    {
        Geometry.TestCount = 0;
        action();
        return Geometry.TestCount;
    }
}
