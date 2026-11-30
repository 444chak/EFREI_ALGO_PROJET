using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace SpatialBench;

/// <summary>
/// Décrit la machine qui a produit les mesures. Les temps changent d'un PC à l'autre :
/// on les garde donc toujours avec la description de la machine (et le commit Git du code).
/// </summary>
sealed class MachineInfo
{
    public string Name;
    public string Cpu;
    public int Cores;
    public string Os;
    public string Runtime;
    public string Commit;

    /// <summary>Nom de machine utilisable dans un nom de fichier.</summary>
    public string SafeName => new string(Name.Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray());

    public static MachineInfo Collect(string repoRoot) => new MachineInfo
    {
        Name = Environment.MachineName,
        Cpu = ReadCpuName(),
        Cores = Environment.ProcessorCount,
        Os = RuntimeInformation.OSDescription,
        Runtime = RuntimeInformation.FrameworkDescription,
        Commit = ReadGitCommit(repoRoot),
    };

    /// <summary>Remonte les dossiers jusqu'à trouver global.json (la racine du dépôt).</summary>
    public static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "global.json"))) return dir.FullName;
            dir = dir.Parent;
        }
        return Directory.GetCurrentDirectory();
    }

    static string ReadCpuName()
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                using RegistryKey key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
                string name = key?.GetValue("ProcessorNameString")?.ToString();
                if (!string.IsNullOrWhiteSpace(name)) return name.Trim();
            }
            if (OperatingSystem.IsLinux())
            {
                string line = File.ReadLines("/proc/cpuinfo").FirstOrDefault(l => l.StartsWith("model name"));
                if (line != null) return line.Substring(line.IndexOf(':') + 1).Trim();
            }
            if (OperatingSystem.IsMacOS())
            {
                string name = Run("sysctl", "-n machdep.cpu.brand_string", null);
                if (!string.IsNullOrWhiteSpace(name)) return name;
            }
        }
        catch
        {
            // Pas grave : on écrira "inconnu"
        }
        return "inconnu";
    }

    static string ReadGitCommit(string repoRoot)
    {
        string commit = Run("git", "rev-parse --short HEAD", repoRoot);
        if (string.IsNullOrWhiteSpace(commit)) return "aucun";
        string status = Run("git", "status --porcelain", repoRoot);
        return string.IsNullOrWhiteSpace(status) ? commit : commit + " (modifications non commitées)";
    }

    static string Run(string program, string arguments, string workingDirectory)
    {
        try
        {
            var info = new ProcessStartInfo(program, arguments)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            if (workingDirectory != null) info.WorkingDirectory = workingDirectory;
            using Process p = Process.Start(info);
            string output = p.StandardOutput.ReadToEnd().Trim();
            p.WaitForExit();
            return p.ExitCode == 0 ? output : null;
        }
        catch
        {
            return null;
        }
    }
}
