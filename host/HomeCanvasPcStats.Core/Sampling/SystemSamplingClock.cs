using System.Diagnostics;

namespace HomeCanvasPcStats.Core.Sampling;

/// <summary>Implementazione di produzione dell'orologio di campionamento.</summary>
public sealed class SystemSamplingClock : ISamplingClock
{
    private readonly long _origin = Stopwatch.GetTimestamp();

    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;

    public TimeSpan Monotonic => Stopwatch.GetElapsedTime(_origin);

    public Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken) =>
        Task.Delay(delay, cancellationToken);
}

/// <summary>Opzioni del campionatore; i valori predefiniti seguono il piano.</summary>
public sealed record SamplingOptions
{
    /// <summary>Distanza tra le due letture del campione freddo (piano: 300–500 ms).</summary>
    public TimeSpan ColdSampleGap { get; init; } = TimeSpan.FromMilliseconds(350);

    /// <summary>Validità della cache breve, inferiore al refresh minimo del widget (2 s).</summary>
    public TimeSpan CacheDuration { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>Dopo questo tempo senza richieste la baseline decade e il campione successivo è freddo.</summary>
    public TimeSpan IdleTimeout { get; init; } = TimeSpan.FromSeconds(15);

    /// <summary>Gap massimo tra letture CPU consecutive prima di ricreare la baseline (rileva sleep brevi).</summary>
    public TimeSpan CpuBaselineMaxGap { get; init; } = CpuUsageTracker.DefaultMaxGap;

    internal void Validate()
    {
        if (ColdSampleGap <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(ColdSampleGap), "ColdSampleGap must be positive.");
        if (CacheDuration <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(CacheDuration), "CacheDuration must be positive.");
        if (IdleTimeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(IdleTimeout), "IdleTimeout must be positive.");
        if (CpuBaselineMaxGap <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(CpuBaselineMaxGap), "CpuBaselineMaxGap must be positive.");
    }
}
