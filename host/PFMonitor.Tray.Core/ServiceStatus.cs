namespace PFMonitor.Tray.Core;

public enum ServiceStatusKind
{
    Running,
    Stopped,
    StartPending,
    StopPending,
    PausePending,
    ContinuePending,
    Paused,
    NotInstalled,
    Unavailable,
}

public enum TrayIconKind
{
    Running,
    Stopped,
    NotInstalled,
    Pending,
    Unavailable,
}

public sealed record ServiceStatusSnapshot(ServiceStatusKind Kind, DateTimeOffset CheckedAtUtc)
{
    public static ServiceStatusSnapshot UnavailableAt(DateTimeOffset checkedAtUtc)
        => new(ServiceStatusKind.Unavailable, checkedAtUtc);
}

public interface IServiceStatusSource
{
    ServiceStatusSnapshot Query();
}

/// <summary>
/// Testi e regole dell'indicatore tray: nessun token, nessun percorso di chiavi o
/// certificati e nessuna azione sul servizio. Gli stati richiesti (in esecuzione,
/// fermo, non installato) hanno etichetta, suggerimento e icona distinti.
/// </summary>
public static class ServiceStatusPolicy
{
    public const string ServiceName = "HomeCanvasPcStats";
    public const string ServiceAccount = @"NT SERVICE\HomeCanvasPcStats";

    public const uint ScStatusStopped = 1;
    public const uint ScStatusStartPending = 2;
    public const uint ScStatusStopPending = 3;
    public const uint ScStatusRunning = 4;
    public const uint ScStatusContinuePending = 5;
    public const uint ScStatusPausePending = 6;
    public const uint ScStatusPaused = 7;
    public const int ErrorServiceDoesNotExist = 1060;

    public static ServiceStatusKind MapWin32State(uint state)
        => state switch
        {
            ScStatusStopped => ServiceStatusKind.Stopped,
            ScStatusStartPending => ServiceStatusKind.StartPending,
            ScStatusStopPending => ServiceStatusKind.StopPending,
            ScStatusRunning => ServiceStatusKind.Running,
            ScStatusContinuePending => ServiceStatusKind.ContinuePending,
            ScStatusPausePending => ServiceStatusKind.PausePending,
            ScStatusPaused => ServiceStatusKind.Paused,
            _ => ServiceStatusKind.Unavailable,
        };

    public static ServiceStatusKind MapOpenServiceError(int win32Error)
        => win32Error == ErrorServiceDoesNotExist
            ? ServiceStatusKind.NotInstalled
            : ServiceStatusKind.Unavailable;

    /// <summary>
    /// Fallback non amministratore quando la DACL del servizio nega l'apertura in
    /// lettura ma la chiave di installazione in HKLM è leggibile: distingue
    /// servizio non installato, processo del servizio in esecuzione (sessione 0)
    /// e servizio installato ma fermo, senza modificare la DACL del servizio.
    /// </summary>
    public static ServiceStatusKind FromAccessDeniedFallback(bool serviceInstalled, bool serviceProcessRunning)
    {
        if (!serviceInstalled)
            return ServiceStatusKind.NotInstalled;
        return serviceProcessRunning ? ServiceStatusKind.Running : ServiceStatusKind.Stopped;
    }

    public static string Label(ServiceStatusKind kind)
        => kind switch
        {
            ServiceStatusKind.Running => "In esecuzione",
            ServiceStatusKind.Stopped => "Fermo",
            ServiceStatusKind.NotInstalled => "Non installato",
            ServiceStatusKind.StartPending => "Avvio in corso",
            ServiceStatusKind.StopPending => "Arresto in corso",
            ServiceStatusKind.PausePending => "Pausa in corso",
            ServiceStatusKind.ContinuePending => "Ripresa in corso",
            ServiceStatusKind.Paused => "In pausa",
            _ => "Stato non disponibile",
        };

    public static string MenuStatusText(ServiceStatusKind kind)
        => $"{ServiceName}: {Label(kind)}";

    public static string TooltipText(ServiceStatusKind kind)
    {
        var text = kind switch
        {
            ServiceStatusKind.Running => $"{ServiceName}: in esecuzione",
            ServiceStatusKind.Stopped => $"{ServiceName}: fermo",
            ServiceStatusKind.NotInstalled => $"{ServiceName}: non installato",
            ServiceStatusKind.StartPending => $"{ServiceName}: avvio in corso",
            ServiceStatusKind.StopPending => $"{ServiceName}: arresto in corso",
            ServiceStatusKind.PausePending => $"{ServiceName}: pausa in corso",
            ServiceStatusKind.ContinuePending => $"{ServiceName}: ripresa in corso",
            ServiceStatusKind.Paused => $"{ServiceName}: in pausa",
            _ => $"{ServiceName}: stato non disponibile",
        };
        // NotifyIcon.Text accepts at most 63 characters.
        return text.Length <= 63 ? text : text[..63];
    }

    public static TrayIconKind IconKindFor(ServiceStatusKind kind)
        => kind switch
        {
            ServiceStatusKind.Running => TrayIconKind.Running,
            ServiceStatusKind.Stopped => TrayIconKind.Stopped,
            ServiceStatusKind.NotInstalled => TrayIconKind.NotInstalled,
            ServiceStatusKind.StartPending or ServiceStatusKind.StopPending or
                ServiceStatusKind.PausePending or ServiceStatusKind.ContinuePending or
                ServiceStatusKind.Paused => TrayIconKind.Pending,
            _ => TrayIconKind.Unavailable,
        };

    public static string Description(ServiceStatusKind kind)
        => kind switch
        {
            ServiceStatusKind.Running =>
                "Il servizio HomeCanvasPcStats è in esecuzione in background e risponde al pannello sulla rete privata.",
            ServiceStatusKind.Stopped =>
                "Il servizio HomeCanvasPcStats è installato ma fermo: il pannello mostra un errore di host non raggiungibile o timeout. Aprire il wizard di manutenzione e usare Verifica (-Verify) oppure controllare Servizi Windows.",
            ServiceStatusKind.NotInstalled =>
                "Il servizio HomeCanvasPcStats non è installato su questo PC. Installarlo con il wizard dal pacchetto verificato.",
            ServiceStatusKind.StartPending or ServiceStatusKind.StopPending or
                ServiceStatusKind.PausePending or ServiceStatusKind.ContinuePending or ServiceStatusKind.Paused =>
                "Stato transitorio del servizio Windows: attendere qualche secondo e premere 'Aggiorna stato'.",
            _ =>
                "Stato non disponibile: il gestore servizi non ha risposto o l'accesso è stato negato. Verificare da Servizi Windows (services.msc) o con Get-Service HomeCanvasPcStats in PowerShell.",
        };

    public static IReadOnlyList<string> DetailLines(ServiceStatusSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return new[]
        {
            $"Servizio: {ServiceName}",
            $"Stato: {Label(snapshot.Kind)}",
            $"Account: {ServiceAccount}",
            $"Ultimo controllo: {snapshot.CheckedAtUtc.ToLocalTime():HH:mm:ss}",
        };
    }

    public const string SecurityNote =
        "L'indicatore legge solo lo stato del servizio Windows: non modifica servizio, firewall, TLS o ACL PawnIO, non richiede privilegi di amministratore e non mostra token, chiavi o altri segreti.";

    public const string ManualCheckHint =
        "Verifica manuale senza indicatore: Servizi Windows (services.msc), Get-Service HomeCanvasPcStats oppure wizard Manutenzione → Verifica (-Verify).";
}
