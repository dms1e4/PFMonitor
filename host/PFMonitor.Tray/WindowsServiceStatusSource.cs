using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using PFMonitor.Tray.Core;

namespace PFMonitor.Tray;

/// <summary>
/// Legge solo lo stato del servizio Windows con OpenSCManager/OpenService/
/// QueryServiceStatusEx (SC_MANAGER_CONNECT + SERVICE_QUERY_STATUS): nessuna
/// modifica al servizio e nessun accesso a token, chiavi o file di dati.
/// Se la DACL del servizio nega l'apertura in lettura a un utente standard,
/// usa in fallback la chiave di installazione HKLM e il processo del servizio
/// in sessione 0, senza modificare il servizio o i suoi permessi.
/// </summary>
internal sealed class WindowsServiceStatusSource : IServiceStatusSource
{
    private const uint ScManagerConnect = 0x0001;
    private const uint ServiceQueryStatus = 0x0004;
    private const int ScStatusProcessInfo = 0;
    private const int ErrorAccessDenied = 5;

    private readonly string _serviceName;
    private readonly string _processName;

    public WindowsServiceStatusSource(
        string serviceName = ServiceStatusPolicy.ServiceName,
        string? processName = null)
    {
        if (string.IsNullOrWhiteSpace(serviceName))
            throw new ArgumentException("Nome servizio mancante.", nameof(serviceName));
        _serviceName = serviceName;
        _processName = string.IsNullOrWhiteSpace(processName) ? serviceName : processName;
    }

    public ServiceStatusSnapshot Query()
    {
        var now = DateTimeOffset.UtcNow;
        if (!OperatingSystem.IsWindows())
            return ServiceStatusSnapshot.UnavailableAt(now);

        var scm = OpenSCManager(null, null, ScManagerConnect);
        if (scm == IntPtr.Zero)
            return ServiceStatusSnapshot.UnavailableAt(now);
        try
        {
            var service = OpenService(scm, _serviceName, ServiceQueryStatus);
            if (service == IntPtr.Zero)
            {
                var error = Marshal.GetLastWin32Error();
                if (error == ErrorAccessDenied)
                    return QueryAccessDeniedFallback(now);
                return new ServiceStatusSnapshot(ServiceStatusPolicy.MapOpenServiceError(error), now);
            }
            try
            {
                var status = new ServiceStatusProcess();
                var size = Marshal.SizeOf<ServiceStatusProcess>();
                if (!QueryServiceStatusEx(service, ScStatusProcessInfo, ref status, size, out _))
                    return ServiceStatusSnapshot.UnavailableAt(now);
                return new ServiceStatusSnapshot(ServiceStatusPolicy.MapWin32State(status.CurrentState), now);
            }
            finally
            {
                _ = CloseServiceHandle(service);
            }
        }
        finally
        {
            _ = CloseServiceHandle(scm);
        }
    }

    private ServiceStatusSnapshot QueryAccessDeniedFallback(DateTimeOffset now)
    {
        bool installed;
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Services\" + _serviceName,
                writable: false);
            installed = key is not null;
        }
        catch
        {
            return ServiceStatusSnapshot.UnavailableAt(now);
        }

        var kind = ServiceStatusPolicy.FromAccessDeniedFallback(installed, IsServiceProcessRunningInSessionZero());
        return new ServiceStatusSnapshot(kind, now);
    }

    private bool IsServiceProcessRunningInSessionZero()
    {
        try
        {
            var processes = Process.GetProcessesByName(_processName);
            try
            {
                foreach (var process in processes)
                {
                    try
                    {
                        if (process.SessionId == 0)
                            return true;
                    }
                    catch
                    {
                        // Processo non interrogabile: ignorato.
                    }
                }
                return false;
            }
            finally
            {
                foreach (var process in processes)
                    process.Dispose();
            }
        }
        catch
        {
            return false;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ServiceStatusProcess
    {
        public uint ServiceType;
        public uint CurrentState;
        public uint ControlsAccepted;
        public uint Win32ExitCode;
        public uint ServiceSpecificExitCode;
        public uint CheckPoint;
        public uint WaitHint;
        public uint ProcessId;
        public uint ServiceFlags;
    }

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr OpenSCManager(string? machineName, string? databaseName, uint desiredAccess);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr OpenService(IntPtr scm, string serviceName, uint desiredAccess);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryServiceStatusEx(
        IntPtr service,
        int infoLevel,
        ref ServiceStatusProcess buffer,
        int bufferSize,
        out int bytesNeeded);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseServiceHandle(IntPtr handle);
}
