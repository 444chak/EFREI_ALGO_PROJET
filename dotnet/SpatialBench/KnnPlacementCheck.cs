using System;
using System.Collections.Generic;
using System.Diagnostics;
using Spatial;

namespace SpatialBench;

/// <summary>
/// Mesure complémentaire pour les 10 plus proches voisins dans les scènes en amas :
/// on compare des requêtes tirées n'importe où dans le monde (comme le banc principal,
/// où la plupart tombent entre les amas) à des requêtes faites dans un amas, à côté d'un objet.
///   dotnet run -c Release --project dotnet/SpatialBench -- knn-amas
/// </summary>
static class KnnPlacementCheck
{
    const int QueryCount = 2000;
    const int K = 10;
    const int Repetitions = 7;

    public static void Run()
    {
        Console.WriteLine("10 plus proches voisins, scène en amas, tailles homogènes (médiane de 7, temps moyen par requête)");
        Console.WriteLine();
        Console.WriteLine("       N | algorithme  |   n'importe où (µs, tests) |   dans un amas (µs, tests)");

        foreach (int n in new[] { 2000, 5000, 20000, 100000 })
        {
            Scene scene = SceneGenerator.Generate(new SceneConfig { Count = n, Distribution = Distribution.Clustered, Seed = 42 });
            float w = scene.Bounds.Width;
            var rng = new Rng(7);
            var anywhere = new Vec2[QueryCount];
            var inCluster = new Vec2[QueryCount];
            for (int i = 0; i < QueryCount; i++)
            {
                anywhere[i] = new Vec2(rng.Range(0f, w), rng.Range(0f, w));
                // Une position dans un amas : à moins d'une unité d'un objet tiré au hasard
                Vec2 p = scene.Entities[rng.Range(0, n)].Pos;
                inCluster[i] = new Vec2(p.X + rng.Range(-1f, 1f), p.Y + rng.Range(-1f, 1f));
            }

            foreach (string name in new[] { "UniformGrid", "Quadtree" })
            {
                ISpatialIndex index = IndexCatalog.Create(name);
                index.Build(scene.Entities, scene.Count);
                var (tAny, testsAny) = Measure(index, anywhere);
                var (tIn, testsIn) = Measure(index, inCluster);
                Console.WriteLine($"{n,8} | {name,-11} | {tAny,10:F2} µs {testsAny,8:F0} | {tIn,10:F2} µs {testsIn,8:F0}");
            }
        }
    }

    static (double microseconds, double tests) Measure(ISpatialIndex index, Vec2[] points)
    {
        var results = new List<int>();
        long before = Geometry.TestCount;
        foreach (Vec2 p in points) index.KNearest(p, K, results);
        double tests = (Geometry.TestCount - before) / (double)points.Length;

        var times = new double[Repetitions];
        for (int r = 0; r < Repetitions; r++)
        {
            var sw = Stopwatch.StartNew();
            foreach (Vec2 p in points) index.KNearest(p, K, results);
            times[r] = sw.Elapsed.TotalMilliseconds * 1000.0 / points.Length;
        }
        Array.Sort(times);
        return (times[Repetitions / 2], tests);
    }
}
