namespace HomeCanvasPcStats.Core.Sampling;

/// <summary>
/// Valori cumulativi dei tempi CPU restituiti da <c>GetSystemTimes</c>
/// (idle, kernel e user in unità di 100 ns).
/// </summary>
public readonly record struct CpuTimes(ulong Idle, ulong Kernel, ulong User);

/// <summary>Esito di un aggiornamento del tracker CPU: baseline senza percentuale oppure valore valido.</summary>
public readonly record struct CpuUsageUpdate(bool Baseline, double? Usage)
{
    public bool HasUsage => Usage is not null;
}

/// <summary>
/// Calcola l'utilizzo CPU come delta tra due letture consecutive.
/// La prima lettura, un salto temporale troppo ampio (sleep/inattività), contatori
/// non monotoni o un delta totale nullo producono una nuova baseline senza percentuale.
/// </summary>
/// <remarks>
/// <c>GetSystemTimes</c> su Windows con più di 64 processori copre solo il processor group
/// del thread chiamante. Il limite è rilevato dall'host tramite
/// <see cref="IHostEnvironment.ProcessorGroupCount"/> e il campionamento CPU viene
/// dichiarato non disponibile in quel caso.
/// </remarks>
public sealed class CpuUsageTracker
{
    public static readonly TimeSpan DefaultMaxGap = TimeSpan.FromSeconds(5);

    private readonly TimeSpan _maxGap;
    private bool _hasBaseline;
    private CpuTimes _previous;

    public CpuUsageTracker(TimeSpan? maxGap = null)
    {
        _maxGap = maxGap ?? DefaultMaxGap;
        if (_maxGap <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(maxGap), "maxGap must be positive.");
    }

    public bool HasBaseline => _hasBaseline;

    public void Reset() => _hasBaseline = false;

    public CpuUsageUpdate Update(CpuTimes current, TimeSpan elapsedSincePrevious)
    {
        if (!_hasBaseline || elapsedSincePrevious <= TimeSpan.Zero || elapsedSincePrevious > _maxGap)
        {
            SetBaseline(current);
            return new CpuUsageUpdate(Baseline: true, Usage: null);
        }

        if (!TryCompute(_previous, current, out var usage))
        {
            SetBaseline(current);
            return new CpuUsageUpdate(Baseline: true, Usage: null);
        }

        _previous = current;
        return new CpuUsageUpdate(Baseline: false, Usage: usage);
    }

    /// <summary>Calcolo puro del delta di utilizzo in percentuale, senza modificare stato.</summary>
    public static bool TryCompute(CpuTimes previous, CpuTimes current, out double usage)
    {
        usage = 0;

        if (current.Idle < previous.Idle ||
            current.Kernel < previous.Kernel ||
            current.User < previous.User)
        {
            return false;
        }

        UInt128 kernelDelta = (UInt128)(current.Kernel - previous.Kernel);
        UInt128 userDelta = (UInt128)(current.User - previous.User);
        UInt128 idleDelta = (UInt128)(current.Idle - previous.Idle);
        UInt128 total = kernelDelta + userDelta;

        // Kernel include anche l'idle: il busy è (kernel + user) - idle.
        if (total == 0 || idleDelta > total)
            return false;

        double value = (double)(total - idleDelta) / (double)total * 100.0;
        if (!double.IsFinite(value))
            return false;

        usage = Math.Clamp(value, 0.0, 100.0);
        return true;
    }

    private void SetBaseline(CpuTimes current)
    {
        _previous = current;
        _hasBaseline = true;
    }
}
