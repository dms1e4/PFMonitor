using HomeCanvasPcStats.Core.Sampling;
using LibreHardwareMonitor.Hardware;
using Microsoft.Win32;

namespace HomeCanvasPcStats.Sampling;

/// <summary>
/// Lettura dei sensori CPU/GPU tramite LibreHardwareMonitorLib.
/// Le letture sono serializzate dal chiamante (<see cref="StatsSampler"/>).
/// </summary>
public sealed class LhmSensorProvider : IHardwareSensorProvider, IDisposable
{
    private readonly Computer _computer = new()
    {
        IsCpuEnabled = true,
        IsGpuEnabled = true,
    };

    private bool _opened;
    private bool _disposed;

    public HardwareSensorSnapshot Read()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!_opened)
        {
            _computer.Open();
            _opened = true;
        }

        string? cpuName = null;
        var cpuTemps = new List<SensorReading>();
        var gpus = new List<GpuSensorSet>();

        foreach (var hardware in _computer.Hardware)
        {
            try
            {
                hardware.Update();

                if (hardware.HardwareType == HardwareType.Cpu)
                {
                    var collected = CollectSensors(hardware);
                    cpuName = ResolveCpuName(hardware.Name);
                    AddReadings(cpuTemps, collected, SensorType.Temperature);
                }
                else if (IsGpu(hardware.HardwareType))
                {
                    var collected = CollectSensors(hardware);
                    var loads = new List<SensorReading>();
                    var temperatures = new List<SensorReading>();
                    AddReadings(loads, collected, SensorType.Load);
                    AddReadings(temperatures, collected, SensorType.Temperature);
                    gpus.Add(new GpuSensorSet(hardware.Name, loads, temperatures));
                }
            }
            catch (Exception)
            {
                // Un errore su un hardware non deve impedire la lettura degli altri.
            }
        }

        return new HardwareSensorSnapshot(cpuName, cpuTemps, gpus);
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        if (_opened)
        {
            try
            {
                _computer.Close();
            }
            catch (Exception)
            {
                // La chiusura di un driver può fallire dopo sleep/rimozione hardware.
            }
        }

        _computer.IsCpuEnabled = false;
        _computer.IsGpuEnabled = false;
    }

    private static bool IsGpu(HardwareType type) =>
        type.ToString().StartsWith("Gpu", StringComparison.Ordinal);

    private static List<ISensor> CollectSensors(IHardware hardware)
    {
        var sensors = new List<ISensor>();
        Collect(hardware, sensors);
        return sensors;

        static void Collect(IHardware current, List<ISensor> result)
        {
            result.AddRange(current.Sensors);
            foreach (var sub in current.SubHardware)
                Collect(sub, result);
        }
    }

    private static void AddReadings(List<SensorReading> target, IEnumerable<ISensor> sensors, SensorType type)
    {
        foreach (var sensor in sensors)
        {
            if (sensor.SensorType != type)
                continue;
            double? value = sensor.Value is { } raw && float.IsFinite(raw) ? raw : null;
            target.Add(new SensorReading(sensor.Name, value));
        }
    }

    private static string? ResolveCpuName(string? fallback)
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            if (key?.GetValue("ProcessorNameString") is string name && !string.IsNullOrWhiteSpace(name))
                return name.Trim();
        }
        catch (Exception)
        {
            // Fallback al nome esposto da LHM.
        }

        return string.IsNullOrWhiteSpace(fallback) ? null : fallback.Trim();
    }
}
