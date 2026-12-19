using System.ServiceProcess;
using HomeCanvasPcStats.Core;
using HomeCanvasPcStats.Core.Hosting;
using HomeCanvasPcStats.Hosting;
using HomeCanvasPcStats.Sampling;

namespace HomeCanvasPcStats;

/// <summary>
/// Punto di ingresso dell'host: servizio Windows, campione singolo e rotazione token.
/// Il servizio viene avviato dal gestore servizi con il parametro interno <c>--service</c>.
/// </summary>
public static class Program
{
    private const int AdminRequiredExitCode = 5;

    public static int Main(string[] args)
    {
        if (args.Length == 1)
        {
            switch (args[0])
            {
                case "--version":
                    Console.WriteLine(HostInfo.Banner);
                    return 0;
                case "--help":
                case "-h":
                    PrintUsage();
                    return 0;
                case "--once":
                    return RunOnce();
                case "--rotate-token":
                    return RotateToken();
                case "--service":
                    return RunService();
            }
        }

        PrintUsage();
        return 2;
    }

    public static void PrintUsage()
    {
        Console.WriteLine(HostInfo.Banner);
        Console.WriteLine("Uso:");
        Console.WriteLine("  HomeCanvasPcStats --version");
        Console.WriteLine("  HomeCanvasPcStats --help");
        Console.WriteLine("  HomeCanvasPcStats --once          Stampa un campione JSON schema 1 su stdout");
        Console.WriteLine("  HomeCanvasPcStats --rotate-token  Genera un nuovo token (richiede privilegi amministrativi)");
    }

    private static int RunService()
    {
        if (Environment.UserInteractive)
        {
            Console.Error.WriteLine("Il parametro --service e' riservato al gestore dei servizi Windows.");
            return 2;
        }

        ServiceBase.Run(new PcStatsWindowsService());
        return 0;
    }

    private static int RunOnce()
    {
        try
        {
            using var sampling = new HostSamplingService();
            var snapshot = sampling.Sampler.GetSnapshotAsync().GetAwaiter().GetResult();
            Console.WriteLine(StatsJson.Serialize(snapshot));
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Campionamento non riuscito ({ex.GetType().Name}).");
            return 1;
        }
    }

    private static int RotateToken()
    {
        if (!AdminCheck.IsAdministrator())
        {
            Console.Error.WriteLine("--rotate-token richiede privilegi amministrativi.");
            return AdminRequiredExitCode;
        }

        try
        {
            var config = HostConfigStore.Load(HostPaths.DataDirectory);
            if (!config.TokenRequired)
            {
                Console.Error.WriteLine("Token non configurato: usare install.ps1 -GenerateToken.");
                return 1;
            }

            var store = new TokenFileStore(HostPaths.TokenFilePath);
            var token = store.Rotate();
            Console.WriteLine(token);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Rotazione del token non riuscita ({ex.GetType().Name}).");
            return 1;
        }
    }
}
