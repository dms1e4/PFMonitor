using HomeCanvasPcStats.Core.Hosting;

namespace HomeCanvasPcStats.Hosting;

/// <summary>Percorsi fissi di installazione e dati dell'host Windows.</summary>
public static class HostPaths
{
    public const string ProductDirectoryName = "HomeCanvasPcStats";
    public const string ExecutableFileName = "HomeCanvasPcStats.exe";

    public static string DataDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), ProductDirectoryName);

    public static string InstallDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), ProductDirectoryName);

    public static string ExecutablePath => Path.Combine(InstallDirectory, ExecutableFileName);

    public static string TokenFilePath => HostLayout.TokenPath(DataDirectory);
}
