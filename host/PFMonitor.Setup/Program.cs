using System.Security.Principal;
using PFMonitor.Setup.Core;

namespace PFMonitor.Setup;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        if (!IsAdministrator())
        {
            MessageBox.Show(
                "Il wizard richiede privilegi di amministratore per configurare servizio Windows, firewall, certificati e ACL del device PawnIO.\nAvviare PFMonitor.Setup.exe con conferma UAC.",
                "PFMonitor Setup",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return;
        }

        string? explicitRoot = null;
        var startOnMaintenance = false;
        for (var i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], "--root", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                explicitRoot = args[i + 1];
                i++;
            }
            else if (string.Equals(args[i], "--maintenance", StringComparison.OrdinalIgnoreCase))
            {
                startOnMaintenance = true;
            }
        }

        var starts = new List<string> { AppContext.BaseDirectory, Environment.CurrentDirectory };
        if (!string.IsNullOrWhiteSpace(explicitRoot))
            starts.Insert(0, explicitRoot);
        var packageRoot = PackageLocator.FindRoot(starts);
        if (packageRoot is null)
        {
            MessageBox.Show(
                "Pacchetto PFMonitor non trovato.\n\n" +
                "Posizionare PFMonitor.Setup.exe nella cartella del pacchetto che contiene host\\install.ps1, host\\Installer*.ps1 e host\\artifacts\\publish\\win-x64\\HomeCanvasPcStats.exe, " +
                "oppure avviarlo con --root <cartella del pacchetto>.\n\n" +
                "Usare il pacchetto completo della release pubblica da https://github.com/dms1e4/PFMonitor: il wizard non scarica aggiornamenti automatici.",
                "PFMonitor Setup — pacchetto non trovato",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return;
        }

        try
        {
            Application.Run(new WizardForm(packageRoot, startOnMaintenance));
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Errore imprevisto del wizard: " + ex.Message + "\nNessun segreto viene scritto su disco. Riavviare il wizard o usare i comandi manuali di docs/install.md.",
                "PFMonitor Setup — errore",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private static bool IsAdministrator()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }
}
