using System.Windows.Forms;
using PFMonitor.Tray.Core;
using Xunit.Abstractions;

namespace PFMonitor.Tray.Tests;

public class TrayTests
{
    private readonly ITestOutputHelper _output;

    public TrayTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private sealed class FakeStatusSource : IServiceStatusSource
    {
        public ServiceStatusKind Kind { get; set; } = ServiceStatusKind.Running;
        public DateTimeOffset CheckedAtUtc { get; set; } = DateTimeOffset.Parse("2026-12-22T10:11:12Z");
        public Exception? Error { get; set; }

        public ServiceStatusSnapshot Query()
        {
            if (Error is not null)
                throw Error;
            return new ServiceStatusSnapshot(Kind, CheckedAtUtc);
        }
    }

    private static void RunSta(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                error = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "thread STA bloccato");
        Assert.Null(error);
    }

    [Fact]
    public void WindowsServiceStatusSource_ServizioInesistenteNonInstallato()
    {
        var source = new WindowsServiceStatusSource("PFMonitor-Nonexistent-" + Guid.NewGuid().ToString("N"));
        var snapshot = source.Query();
        Assert.Equal(ServiceStatusKind.NotInstalled, snapshot.Kind);
        Assert.True(snapshot.CheckedAtUtc > DateTimeOffset.UtcNow.AddMinutes(-1));
    }

    [Fact]
    public void WindowsServiceStatusSource_NomeNonValidoRifiutato()
    {
        Assert.Throws<ArgumentException>(() => new WindowsServiceStatusSource(" "));
    }

    [Fact]
    public void TargetProbe_HomeCanvasPcStatsStatusWhenRequested()
    {
        var requested = Environment.GetEnvironmentVariable("PFMONITOR_TRAY_TARGET_STATUS_TEST");
        if (string.IsNullOrWhiteSpace(requested))
            return;
        var source = new WindowsServiceStatusSource(ServiceStatusPolicy.ServiceName, "HomeCanvasPcStats");
        var snapshot = source.Query();
        _output.WriteLine($"TargetServiceStatus={snapshot.Kind};Label={ServiceStatusPolicy.Label(snapshot.Kind)};Tooltip={ServiceStatusPolicy.TooltipText(snapshot.Kind)}");
        Assert.NotEqual(ServiceStatusKind.Unavailable, snapshot.Kind);
    }

    [Fact]
    public void WindowsServiceStatusSource_HomeCanvasPcStatsRestituisceUnoStatoCoerente()
    {
        // Sul PC di sviluppo il servizio può esistere con DACL ristretta (fallback)
        // oppure non essere installato (1060): in entrambi i casi lo stato è uno
        // di quelli previsti e la lettura non richiede privilegi elevate.
        var source = new WindowsServiceStatusSource(ServiceStatusPolicy.ServiceName, "HomeCanvasPcStats");
        var snapshot = source.Query();
        Assert.True(snapshot.Kind is ServiceStatusKind.Running or ServiceStatusKind.Stopped or
            ServiceStatusKind.NotInstalled or ServiceStatusKind.Unavailable or
            ServiceStatusKind.StartPending or ServiceStatusKind.StopPending or
            ServiceStatusKind.PausePending or ServiceStatusKind.ContinuePending or
            ServiceStatusKind.Paused);
        Assert.Contains(ServiceStatusPolicy.Label(snapshot.Kind), new[]
        {
            "In esecuzione", "Fermo", "Non installato", "Avvio in corso", "Arresto in corso",
            "Pausa in corso", "Ripresa in corso", "In pausa", "Stato non disponibile",
        });
    }

    [Fact]
    public void TrayIconSet_CreaIconeDistintePerOgniStato()
    {
        using var set = new TrayIconSet();
        var handles = new HashSet<IntPtr>();
        foreach (var kind in Enum.GetValues<TrayIconKind>())
        {
            var icon = set.Get(kind);
            Assert.NotNull(icon);
            handles.Add(icon.Handle);
        }
        Assert.Equal(Enum.GetValues<TrayIconKind>().Length, handles.Count);
    }

    [Fact]
    public void TrayContext_AggiornaStatoEIconaETooltip()
    {
        RunSta(() =>
        {
            var source = new FakeStatusSource { Kind = ServiceStatusKind.Running };
            using var context = new TrayApplicationContext(source, null);
            Assert.Equal(ServiceStatusKind.Running, context.CurrentStatus.Kind);
            Assert.Equal("HomeCanvasPcStats: in esecuzione", context.NotifyIcon.Text);
            Assert.Equal("HomeCanvasPcStats: In esecuzione", context.StatusMenuItem.Text);
            Assert.Equal(5000, TrayApplicationContext.RefreshIntervalMilliseconds);
            Assert.Equal("Dettagli stato...", context.DetailsMenuItem.Text);
            Assert.Equal("Apri wizard di manutenzione...", context.WizardMenuItem.Text);
            Assert.Equal("Apri Servizi Windows", context.ServicesMenuItem.Text);
            Assert.Equal("Aggiorna stato", context.RefreshMenuItem.Text);
            Assert.Equal("Esci dall'indicatore", context.ExitMenuItem.Text);
            Assert.True(context.NotifyIcon.Visible);
            var runningHandle = context.NotifyIcon.Icon!.Handle;

            source.Kind = ServiceStatusKind.Stopped;
            context.RefreshStatus();
            Assert.Equal(ServiceStatusKind.Stopped, context.CurrentStatus.Kind);
            Assert.Equal("HomeCanvasPcStats: fermo", context.NotifyIcon.Text);
            Assert.Equal("HomeCanvasPcStats: Fermo", context.StatusMenuItem.Text);
            Assert.NotEqual(runningHandle, context.NotifyIcon.Icon!.Handle);

            source.Kind = ServiceStatusKind.NotInstalled;
            context.RefreshStatus();
            Assert.Equal("HomeCanvasPcStats: non installato", context.NotifyIcon.Text);

            source.Error = new InvalidOperationException("errore finto");
            context.RefreshStatus();
            Assert.Equal(ServiceStatusKind.Unavailable, context.CurrentStatus.Kind);
            Assert.Equal("HomeCanvasPcStats: stato non disponibile", context.NotifyIcon.Text);

            context.ExitApplication();
        });
    }

    [Fact]
    public void StatusDetailsForm_MostraDettagliSenzaSegretiENessunTestoTagliato()
    {
        RunSta(() =>
        {
            var source = new FakeStatusSource { Kind = ServiceStatusKind.Running };
            using var form = new StatusDetailsForm(
                new ServiceStatusSnapshot(source.Kind, source.CheckedAtUtc),
                () => new ServiceStatusSnapshot(source.Kind, source.CheckedAtUtc),
                () => { },
                () => { });
            form.CreateControl();
            form.PerformLayout();

            Assert.Equal("In esecuzione", form.HeadlineText);
            Assert.Contains("Servizio: HomeCanvasPcStats", form.DetailsText);
            Assert.Contains("Stato: In esecuzione", form.DetailsText);
            Assert.Contains(@"Account: NT SERVICE\HomeCanvasPcStats", form.DetailsText);
            Assert.Contains("Servizi Windows", form.ManualHintText);
            Assert.Contains("Get-Service HomeCanvasPcStats", form.ManualHintText);
            Assert.Contains("non richiede privilegi di amministratore", form.SecurityText);
            Assert.Equal("Apri wizard di manutenzione...", form.WizardButton.Text);
            Assert.Equal("Apri Servizi Windows", form.ServicesButton.Text);
            Assert.Equal("Aggiorna", form.RefreshButton.Text);
            Assert.Equal("Chiudi", form.CloseButton.Text);

            foreach (var label in new[] { "Dettagli", "Descrizione" })
            {
                var control = label == "Dettagli"
                    ? form.Controls.OfType<Label>().Single(l => l.Text.StartsWith("Servizio:", StringComparison.Ordinal))
                    : form.Controls.OfType<Label>().Single(l => l.Text.Contains("HomeCanvasPcStats è", StringComparison.Ordinal) || l.Text.Contains("HomeCanvasPcStats non", StringComparison.Ordinal));
                var measured = TextRenderer.MeasureText(control.Text, control.Font, new Size(control.Width, int.MaxValue), TextFormatFlags.WordBreak);
                Assert.True(measured.Height <= control.Height + 2, $"{label}: testo tagliato ({measured.Height} > {control.Height})");
            }

            foreach (Control control in form.Controls)
            {
                Assert.True(control.Right <= form.ClientSize.Width + 2, $"controllo oltre il bordo destro: {control.Text}");
                Assert.True(control.Bottom <= form.ClientSize.Height + 2, $"controllo oltre il bordo inferiore: {control.Text}");
            }

            var allText = string.Join("\n", form.Controls.OfType<Label>().Select(l => l.Text)) + "\n" +
                          string.Join("\n", form.Controls.OfType<Button>().Select(b => b.Text));
            Assert.DoesNotContain("token.json", allText, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("server.key", allText, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("server.crt", allText, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("PRIVATE KEY", allText, StringComparison.OrdinalIgnoreCase);

            form.UpdateSnapshot(new ServiceStatusSnapshot(ServiceStatusKind.Stopped, source.CheckedAtUtc));
            Assert.Equal("Fermo", form.HeadlineText);
            Assert.Contains("Stato: Fermo", form.DetailsText);
            Assert.Contains("installato ma fermo", form.DescriptionText);

            form.UpdateSnapshot(new ServiceStatusSnapshot(ServiceStatusKind.NotInstalled, source.CheckedAtUtc));
            Assert.Equal("Non installato", form.HeadlineText);
            Assert.Contains("non è installato", form.DescriptionText);

            form.UpdateSnapshot(new ServiceStatusSnapshot(ServiceStatusKind.Unavailable, source.CheckedAtUtc));
            Assert.Equal("Stato non disponibile", form.HeadlineText);
            Assert.Contains("Stato non disponibile", form.DescriptionText);
        });
    }

    [Fact]
    public void AppManifest_NonRichiedePrivilegiDiAmministratore()
    {
        var manifest = File.ReadAllText(FindHostFile("PFMonitor.Tray", "app.manifest"));
        Assert.Contains("level=\"asInvoker\"", manifest);
        Assert.DoesNotContain("requireAdministrator", manifest);
    }

    private static string FindHostFile(params string[] parts)
    {
        var current = AppContext.BaseDirectory;
        for (var i = 0; i < 10 && !string.IsNullOrEmpty(current); i++)
        {
            var candidate = Path.Combine(new[] { current, "host" }.Concat(parts).ToArray());
            if (File.Exists(candidate))
                return candidate;
            var parent = Directory.GetParent(current)?.FullName;
            if (string.IsNullOrEmpty(parent) || string.Equals(parent, current, StringComparison.OrdinalIgnoreCase))
                break;
            current = parent;
        }
        throw new FileNotFoundException("File non trovato: " + string.Join("/", parts));
    }
}
