using PFMonitor.Tray.Core;

namespace PFMonitor.Tray;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        var options = TrayArguments.Parse(args);
        var packageRoot = TrayPaths.NormalizePackageRoot(options.PackageRoot);
        if (packageRoot is null && string.IsNullOrWhiteSpace(options.PackageRoot))
        {
            packageRoot = TrayPaths.FindPackageRoot(new[]
            {
                AppContext.BaseDirectory,
                Environment.CurrentDirectory,
            });
        }

        using var mutex = new Mutex(true, @"Local\PFMonitor.Tray", out var createdNew);
        if (!createdNew)
            return;

        using var context = new TrayApplicationContext(new WindowsServiceStatusSource(), packageRoot);
        Application.Run(context);
    }
}
