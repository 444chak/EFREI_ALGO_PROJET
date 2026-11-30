using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace SpatialBench;

/// <summary>
/// Point d'entrée du banc de test.
///   dotnet run -c Release --project dotnet/SpatialBench -- quick   (quelques secondes, pour vérifier)
///   dotnet run -c Release --project dotnet/SpatialBench -- full    (matrice complète, pour le rapport)
///   dotnet run -c Release --project dotnet/SpatialBench -- knn-amas (plus proches voisins : requête dans un amas ou non)
/// </summary>
static class Program
{
    static int Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Console.OutputEncoding = Encoding.UTF8;

        string mode = args.Length > 0 ? args[0].ToLowerInvariant() : "quick";

#if DEBUG
        Console.WriteLine("Attention : compilé en Debug, les temps ne sont pas représentatifs. Relance avec -c Release.");
#endif

        if (mode == "knn-amas")
        {
            KnnPlacementCheck.Run();
            return 0;
        }

        BenchProfile profile = BenchProfile.FromName(mode);
        if (profile == null)
        {
            Console.Error.WriteLine("Usage : dotnet run -c Release --project dotnet/SpatialBench -- [quick|full|knn-amas]");
            return 1;
        }

        string root = MachineInfo.FindRepoRoot();
        MachineInfo machine = MachineInfo.Collect(root);
        string dir = Path.Combine(root, "results");
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, $"{machine.SafeName}_{DateTime.Now:yyyyMMdd-HHmmss}_{mode}.csv");

        Console.WriteLine($"Machine : {machine.Cpu} ({machine.Cores} cœurs), {machine.Os}, {machine.Runtime}");
        Console.WriteLine($"Profil  : {mode}");

        using (var csv = new CsvResultWriter(file, machine, mode))
            new BenchmarkRunner(profile, csv).Run();

        Console.WriteLine();
        Console.WriteLine($"Résultats écrits dans : {file}");
        return 0;
    }
}
