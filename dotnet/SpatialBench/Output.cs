using System;
using System.Globalization;
using System.IO;
using Spatial;

namespace SpatialBench;

/// <summary>
/// Écrit les résultats au format CSV "long" : une ligne par mesure.
///   algo,n,distribution,sizes,metric,value
/// Les premières lignes (commençant par #) décrivent la machine.
/// En Python : pandas.read_csv(fichier, comment="#").
/// </summary>
sealed class CsvResultWriter : IDisposable
{
    readonly StreamWriter writer;

    public CsvResultWriter(string path, MachineInfo machine, string mode)
    {
        writer = new StreamWriter(path);
        writer.WriteLine($"# date: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        writer.WriteLine($"# profile: {mode}");
        writer.WriteLine($"# cpu: {machine.Cpu}");
        writer.WriteLine($"# cores: {machine.Cores}");
        writer.WriteLine($"# os: {machine.Os}");
        writer.WriteLine($"# runtime: {machine.Runtime}");
        writer.WriteLine($"# commit: {machine.Commit}");
        writer.WriteLine("algo,n,distribution,sizes,metric,value");
    }

    public void Write(SceneConfig config, Measurement m)
    {
        void Row(string metric, double value)
        {
            if (double.IsNaN(value) || value < 0) return; // non mesuré
            writer.WriteLine(string.Join(",",
                m.Algo, config.Count, config.Distribution, config.Sizes, metric,
                value.ToString("G6", CultureInfo.InvariantCulture)));
        }

        Row("build_ms", m.BuildMs);
        Row("memory_bytes", m.MemoryBytes);
        Row("allocated_bytes", m.AllocatedBytes);
        Row("update_ms", m.UpdateMs);
        Row("query_rect_us", m.RectUs);
        Row("query_rect_tests", m.RectTests);
        Row("query_circle_us", m.CircleUs);
        Row("query_circle_tests", m.CircleTests);
        Row("knn_us", m.KnnUs);
        Row("knn_tests", m.KnnTests);
        Row("pairs_ms", m.PairsMs);
        Row("pairs_tests", m.PairsTests);
        Row("pairs_count", m.PairCount);
        writer.Flush();
    }

    public void Dispose() => writer.Dispose();
}

/// <summary>Résumé lisible dans la console.</summary>
static class ConsoleTable
{
    public static void PrintHeader()
    {
        Console.WriteLine($"  {"algo",-12} {"build ms",9} {"update ms",10} {"rect µs",9} {"cercle µs",10} {"kppv µs",9} {"paires ms",10} {"paires",8} {"tests/paires",13} {"mém Ko",9}");
    }

    public static void PrintRow(Measurement m)
    {
        string pairsMs = double.IsNaN(m.PairsMs) ? "trop long" : m.PairsMs.ToString("0.000");
        string pairCount = m.PairCount < 0 ? "-" : m.PairCount.ToString();
        string pairTests = m.PairsTests < 0 ? "-" : m.PairsTests.ToString();
        Console.WriteLine($"  {m.Algo,-12} {m.BuildMs,9:0.000} {m.UpdateMs,10:0.000} {m.RectUs,9:0.00} {m.CircleUs,10:0.00} {m.KnnUs,9:0.00} {pairsMs,10} {pairCount,8} {pairTests,13} {m.MemoryBytes / 1024.0,9:0.0}");
    }
}
