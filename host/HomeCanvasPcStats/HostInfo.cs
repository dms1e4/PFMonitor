using System.Reflection;

namespace HomeCanvasPcStats;

/// <summary>Identità e versione dell'host. Il servizio, l'API e l'installer arrivano nella Fase 3.</summary>
public static class HostInfo
{
    public const string Product = "HomeCanvasPcStats";

    public static string Version
    {
        get
        {
            var assembly = typeof(HostInfo).Assembly;
            var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            if (!string.IsNullOrWhiteSpace(informational))
            {
                var plus = informational.IndexOf('+');
                return plus >= 0 ? informational[..plus] : informational;
            }

            return assembly.GetName().Version?.ToString(3) ?? "0.0.0";
        }
    }

    public static string Banner => $"{Product} {Version}";
}
