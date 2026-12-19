using System.Runtime.InteropServices;
using HomeCanvasPcStats.Core.Sampling;

namespace HomeCanvasPcStats.Sampling;

/// <summary>Ambiente host Windows: nome macchina e numero di processor group attivi.</summary>
public sealed class WindowsHostEnvironment : IHostEnvironment
{
    public string HostName => Environment.MachineName;

    public int ProcessorGroupCount => GetActiveProcessorGroupCount();

    [DllImport("kernel32.dll")]
    private static extern ushort GetActiveProcessorGroupCount();
}

/// <summary>Lettura dei tempi CPU cumulativi con <c>GetSystemTimes</c>.</summary>
public sealed class WindowsCpuTimesProvider : ICpuTimesProvider
{
    public CpuTimes Read()
    {
        if (!GetSystemTimes(out var idle, out var kernel, out var user))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());

        return new CpuTimes(ToUInt64(idle), ToUInt64(kernel), ToUInt64(user));
    }

    private static ulong ToUInt64(FILETIME value) =>
        ((ulong)value.High << 32) | value.Low;

    [StructLayout(LayoutKind.Sequential)]
    private struct FILETIME
    {
        public uint Low;
        public uint High;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out FILETIME idleTime, out FILETIME kernelTime, out FILETIME userTime);
}
