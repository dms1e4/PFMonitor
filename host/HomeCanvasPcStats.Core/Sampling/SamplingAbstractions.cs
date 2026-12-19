namespace HomeCanvasPcStats.Core.Sampling;

/// <summary>Lettura dei tempi cumulativi di sistema per il calcolo CPU.</summary>
public interface ICpuTimesProvider
{
    CpuTimes Read();
}

/// <summary>Lettura dei sensori hardware (implementata dall'host tramite LHM).</summary>
public interface IHardwareSensorProvider
{
    HardwareSensorSnapshot Read();
}

/// <summary>Enumerazione degli adattatori grafici (implementata dall'host tramite DXGI).</summary>
public interface IGpuAdapterProvider
{
    IReadOnlyList<GpuAdapterInfo> Read();
}

/// <summary>Lettura grezza dei contatori PDH <c>GPU Engine</c>.</summary>
public interface IGpuEngineUsageProvider
{
    IReadOnlyList<GpuEngineCounter> Read();
}

/// <summary>Informazioni sull'ambiente host necessarie al campionamento.</summary>
public interface IHostEnvironment
{
    string HostName { get; }

    /// <summary>Numero di processor group attivi; oltre 1 <c>GetSystemTimes</c> non copre tutti i processori.</summary>
    int ProcessorGroupCount { get; }
}

/// <summary>Orologio e delay iniettabili per test deterministici di cache e baseline.</summary>
public interface ISamplingClock
{
    DateTimeOffset UtcNow { get; }

    /// <summary>Tempo monotono (non wall-clock) usato per gap, cache e rilevamento sleep.</summary>
    TimeSpan Monotonic { get; }

    Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken);
}
