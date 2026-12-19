using System.Diagnostics;
using System.ServiceProcess;
using HomeCanvasPcStats.Hosting;

namespace HomeCanvasPcStats;

/// <summary>Servizio Windows senza GUI; l'account virtuale e' configurato dall'installer.</summary>
public sealed class PcStatsWindowsService : ServiceBase
{
    public const string ServiceNameValue = "HomeCanvasPcStats";
    public const string EventSourceName = "HomeCanvasPcStats";

    private HostRuntime? _runtime;

    public PcStatsWindowsService()
    {
        ServiceName = ServiceNameValue;
        CanStop = true;
        CanShutdown = true;
        AutoLog = false;
    }

    protected override void OnStart(string[] args)
    {
        try
        {
            _runtime = HostRuntime.StartAsync(HostPaths.DataDirectory, HostInfo.Version, TryWriteError)
                .GetAwaiter()
                .GetResult();
        }
        catch (Exception ex)
        {
            TryWriteError($"Avvio non riuscito ({ex.GetType().Name}). Verificare configurazione, token e certificato.");
            throw;
        }
    }

    protected override void OnStop()
    {
        var runtime = Interlocked.Exchange(ref _runtime, null);
        if (runtime is null)
            return;

        try
        {
            runtime.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            TryWriteError($"Arresto non completato correttamente ({ex.GetType().Name}).");
        }
    }

    protected override void OnShutdown() => OnStop();

    private static void TryWriteError(string message)
    {
        try
        {
            if (EventLog.SourceExists(EventSourceName))
                EventLog.WriteEntry(EventSourceName, message, EventLogEntryType.Error);
        }
        catch (Exception)
        {
            // L'Event Log puo' non essere disponibile o accessibile.
        }
    }
}
