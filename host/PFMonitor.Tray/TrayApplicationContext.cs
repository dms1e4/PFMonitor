using System.ComponentModel;
using System.Diagnostics;
using PFMonitor.Tray.Core;

namespace PFMonitor.Tray;

/// <summary>
/// Indicatore non amministratore nell'area di notifica: legge solo lo stato del
/// servizio HomeCanvasPcStats, mostra dettagli e apre il wizard di manutenzione
/// (con UAC) o Servizi Windows. Non modifica il servizio e non tratta segreti.
/// </summary>
internal sealed class TrayApplicationContext : ApplicationContext
{
    internal const int RefreshIntervalMilliseconds = 5000;

    private readonly IServiceStatusSource _statusSource;
    private readonly string? _packageRoot;
    private readonly TrayIconSet _icons = new();
    private readonly Font _boldFont;
    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _statusItem;
    private readonly ToolStripMenuItem _detailsItem;
    private readonly ToolStripMenuItem _wizardItem;
    private readonly ToolStripMenuItem _servicesItem;
    private readonly ToolStripMenuItem _refreshItem;
    private readonly ToolStripMenuItem _exitItem;
    private readonly System.Windows.Forms.Timer _timer;
    private ServiceStatusSnapshot _snapshot;
    private TrayIconKind? _currentIconKind;
    private StatusDetailsForm? _detailsForm;
    private bool _cleaned;

    public TrayApplicationContext(IServiceStatusSource statusSource, string? packageRoot)
    {
        _statusSource = statusSource ?? throw new ArgumentNullException(nameof(statusSource));
        _packageRoot = string.IsNullOrWhiteSpace(packageRoot) ? null : packageRoot;

        _boldFont = new Font(SystemFonts.MenuFont ?? SystemFonts.DefaultFont, FontStyle.Bold);
        _statusItem = new ToolStripMenuItem { Enabled = false, Font = _boldFont };
        _detailsItem = new ToolStripMenuItem("Dettagli stato...");
        _wizardItem = new ToolStripMenuItem("Apri wizard di manutenzione...");
        _servicesItem = new ToolStripMenuItem("Apri Servizi Windows");
        _refreshItem = new ToolStripMenuItem("Aggiorna stato");
        _exitItem = new ToolStripMenuItem("Esci dall'indicatore");

        _detailsItem.Click += (_, _) => ShowDetails();
        _wizardItem.Click += (_, _) => OpenWizard();
        _servicesItem.Click += (_, _) => OpenWindowsServices();
        _refreshItem.Click += (_, _) => RefreshStatus();
        _exitItem.Click += (_, _) => ExitApplication();

        _menu = new ContextMenuStrip();
        _menu.Items.AddRange(new ToolStripItem[]
        {
            _statusItem,
            new ToolStripSeparator(),
            _detailsItem,
            _wizardItem,
            _servicesItem,
            _refreshItem,
            new ToolStripSeparator(),
            _exitItem,
        });
        _menu.Opening += (_, _) => RefreshStatus();

        _notifyIcon = new NotifyIcon
        {
            ContextMenuStrip = _menu,
            Text = ServiceStatusPolicy.TooltipText(ServiceStatusKind.Unavailable),
        };
        _notifyIcon.DoubleClick += (_, _) => ShowDetails();

        _snapshot = ServiceStatusSnapshot.UnavailableAt(DateTimeOffset.UtcNow);
        _timer = new System.Windows.Forms.Timer { Interval = RefreshIntervalMilliseconds };
        _timer.Tick += (_, _) => RefreshStatus();

        RefreshStatus();
        _notifyIcon.Visible = true;
        _timer.Start();
    }

    internal NotifyIcon NotifyIcon => _notifyIcon;
    internal ContextMenuStrip Menu => _menu;
    internal ServiceStatusSnapshot CurrentStatus => _snapshot;
    internal ToolStripMenuItem StatusMenuItem => _statusItem;
    internal ToolStripMenuItem DetailsMenuItem => _detailsItem;
    internal ToolStripMenuItem WizardMenuItem => _wizardItem;
    internal ToolStripMenuItem ServicesMenuItem => _servicesItem;
    internal ToolStripMenuItem RefreshMenuItem => _refreshItem;
    internal ToolStripMenuItem ExitMenuItem => _exitItem;

    internal void RefreshStatus()
    {
        if (_cleaned)
            return;
        ServiceStatusSnapshot snapshot;
        try
        {
            snapshot = _statusSource.Query();
        }
        catch
        {
            snapshot = ServiceStatusSnapshot.UnavailableAt(DateTimeOffset.UtcNow);
        }
        _snapshot = snapshot;
        var iconKind = ServiceStatusPolicy.IconKindFor(snapshot.Kind);
        if (_currentIconKind != iconKind)
        {
            _notifyIcon.Icon = _icons.Get(iconKind);
            _currentIconKind = iconKind;
        }
        _notifyIcon.Text = ServiceStatusPolicy.TooltipText(snapshot.Kind);
        _statusItem.Text = ServiceStatusPolicy.MenuStatusText(snapshot.Kind);
        if (_detailsForm is { IsDisposed: false })
            _detailsForm.UpdateSnapshot(snapshot);
    }

    internal void ShowDetails()
    {
        RefreshStatus();
        if (_detailsForm is { IsDisposed: false })
        {
            _detailsForm.UpdateSnapshot(_snapshot);
            _detailsForm.Activate();
            return;
        }
        var form = new StatusDetailsForm(_snapshot, QuerySafe, OpenWizard, OpenWindowsServices);
        _detailsForm = form;
        form.FormClosed += (_, _) =>
        {
            if (ReferenceEquals(_detailsForm, form))
                _detailsForm = null;
            form.Dispose();
        };
        form.Show();
    }

    internal void OpenWizard()
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_packageRoot))
            {
                ShowMessage(
                    "Percorso del pacchetto PFMonitor non disponibile.\n\n" +
                    "Avviare il wizard di manutenzione dal pacchetto verificato (host\\artifacts\\publish\\wizard-win-x64\\PFMonitor.Setup.exe) " +
                    "oppure usare Servizi Windows o Get-Service HomeCanvasPcStats.",
                    "PFMonitor Tray",
                    MessageBoxIcon.Information);
                return;
            }
            var wizardExe = TrayPaths.WizardExePath(_packageRoot);
            if (!TrayPaths.LooksLikePackageRoot(_packageRoot) || !File.Exists(wizardExe))
            {
                ShowMessage(
                    "Pacchetto PFMonitor o wizard PFMonitor.Setup.exe non trovati:\n" + wizardExe + "\n\n" +
                    "Reinstallare l'host dal pacchetto completo con host\\install.ps1 o dal wizard, eseguire host\\build-wizard.ps1 oppure controllare il servizio da Servizi Windows o con Get-Service HomeCanvasPcStats.",
                    "PFMonitor Tray",
                    MessageBoxIcon.Warning);
                return;
            }
            var startInfo = new ProcessStartInfo
            {
                FileName = wizardExe,
                Arguments = TrayPaths.BuildWizardArguments(_packageRoot),
                WorkingDirectory = _packageRoot,
                UseShellExecute = true,
                Verb = "runas",
            };
            Process.Start(startInfo);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            // UAC annullato dall'utente: nessuna azione.
        }
        catch (Exception ex)
        {
            ShowMessage(
                "Impossibile aprire il wizard di manutenzione: " + ex.Message + "\n" +
                "Avviarlo manualmente dal pacchetto verificato oppure usare Servizi Windows.",
                "PFMonitor Tray",
                MessageBoxIcon.Warning);
        }
    }

    internal void OpenWindowsServices()
    {
        try
        {
            Process.Start(new ProcessStartInfo("services.msc") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ShowMessage(
                "Impossibile aprire Servizi Windows: " + ex.Message + "\n" +
                "Aprire manualmente services.msc oppure eseguire Get-Service HomeCanvasPcStats in PowerShell.",
                "PFMonitor Tray",
                MessageBoxIcon.Warning);
        }
    }

    internal void ExitApplication()
    {
        Cleanup();
        ExitThread();
    }

    private ServiceStatusSnapshot QuerySafe()
    {
        try
        {
            return _statusSource.Query();
        }
        catch
        {
            return ServiceStatusSnapshot.UnavailableAt(DateTimeOffset.UtcNow);
        }
    }

    private static void ShowMessage(string text, string title, MessageBoxIcon icon)
        => MessageBox.Show(text, title, MessageBoxButtons.OK, icon);

    private void Cleanup()
    {
        if (_cleaned)
            return;
        _cleaned = true;
        _timer.Stop();
        _timer.Dispose();
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _menu.Dispose();
        _icons.Dispose();
        _boldFont.Dispose();
        if (_detailsForm is { IsDisposed: false })
            _detailsForm.Close();
        _detailsForm?.Dispose();
        _detailsForm = null;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            Cleanup();
        base.Dispose(disposing);
    }
}
