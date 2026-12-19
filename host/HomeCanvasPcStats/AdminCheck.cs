using System.Security.Principal;

namespace HomeCanvasPcStats;

/// <summary>Controllo dei privilegi amministrativi richiesti dalla rotazione del token.</summary>
public static class AdminCheck
{
    public static bool IsAdministrator()
    {
        if (!OperatingSystem.IsWindows())
            return false;

        using var identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }
}
