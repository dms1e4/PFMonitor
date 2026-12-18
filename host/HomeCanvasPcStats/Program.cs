namespace HomeCanvasPcStats;

/// <summary>
/// Scheletro dell'eseguibile host (Fase 1). Servizio Windows, API HTTPS, CLI
/// <c>--once</c>/<c>--rotate-token</c> e installer sono previsti dalle Fasi 2 e 3.
/// </summary>
public static class Program
{
    public static int Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "--version")
        {
            Console.WriteLine(HostInfo.Banner);
            return 0;
        }

        if (args.Length == 1 && args[0] is "--help" or "-h")
        {
            PrintUsage();
            return 0;
        }

        PrintUsage();
        return 2;
    }

    public static void PrintUsage()
    {
        Console.WriteLine(HostInfo.Banner);
        Console.WriteLine("Fase 1: scheletro dell'host; servizio e API non ancora implementati.");
        Console.WriteLine("Uso:");
        Console.WriteLine("  HomeCanvasPcStats --version");
        Console.WriteLine("  HomeCanvasPcStats --help");
    }
}
