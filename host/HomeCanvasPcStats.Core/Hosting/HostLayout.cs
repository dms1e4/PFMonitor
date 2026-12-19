namespace HomeCanvasPcStats.Core.Hosting;

/// <summary>Nomi e percorsi fissi dei file di configurazione nella cartella dati dell'host.</summary>
public static class HostLayout
{
    public const string ConfigFileName = "config.json";
    public const string CertificateFileName = "server.crt";
    public const string PrivateKeyFileName = "server.key";
    public const string TokenFileName = "token.json";

    public static string ConfigPath(string dataDirectory) => Path.Combine(dataDirectory, ConfigFileName);

    public static string CertificatePath(string dataDirectory) => Path.Combine(dataDirectory, CertificateFileName);

    public static string PrivateKeyPath(string dataDirectory) => Path.Combine(dataDirectory, PrivateKeyFileName);

    public static string TokenPath(string dataDirectory) => Path.Combine(dataDirectory, TokenFileName);
}
