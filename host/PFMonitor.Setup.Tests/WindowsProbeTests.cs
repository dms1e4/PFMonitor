using System.Net;
using System.Net.Sockets;
using System.Windows.Forms;
using PFMonitor.Setup.Core;

namespace PFMonitor.Setup.Tests;

public class WindowsProbeTests
{
    private sealed class TempPackage : IDisposable
    {
        public TempPackage()
        {
            Root = Path.Combine(Path.GetTempPath(), "pfmonitor-probe-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);
            Paths = new SetupPaths(Root);
        }

        public string Root { get; }
        public SetupPaths Paths { get; }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(Root))
                    Directory.Delete(Root, true);
            }
            catch
            {
                // Pulizia best effort.
            }
        }
    }

    [Fact]
    public void GetNetworkSnapshot_NonLanciaENonRestituisceNull()
    {
        using var package = new TempPackage();
        var probe = new WindowsSystemProbe(package.Paths);
        var snapshot = probe.GetNetworkSnapshot();
        Assert.NotNull(snapshot);
        Assert.NotNull(snapshot.Addresses);
        Assert.All(snapshot.Addresses, a =>
        {
            Assert.True(SetupInputRules.IsPrivateIPv4(a.IpAddress));
            Assert.False(string.IsNullOrWhiteSpace(a.NetworkCategory));
        });
    }

    [Fact]
    public void InspectPawnIoArtifact_CalcolaHashEAlternativaNonValida()
    {
        using var package = new TempPackage();
        var probe = new WindowsSystemProbe(package.Paths);
        var file = Path.Combine(package.Root, "PawnIO_setup.exe");
        File.WriteAllBytes(file, new byte[] { 0x4D, 0x5A, 0x01, 0x02, 0x03 });

        var info = probe.InspectPawnIoArtifact(file);
        Assert.Equal(file, info.FilePath);
        Assert.Equal(WindowsSystemProbe.TryComputeSha256(file), info.Sha256);
        Assert.NotEqual(PawnIoPolicy.ExpectedSha256, info.Sha256);
        var validation = PawnIoPolicy.Validate(info);
        Assert.False(validation.IsValid);
        Assert.Contains(validation.Problems, p => p.Contains("Hash SHA-256 non corrispondente", StringComparison.Ordinal));

        var missing = probe.InspectPawnIoArtifact(Path.Combine(package.Root, "assente.exe"));
        Assert.Null(missing.Sha256);
        Assert.Null(missing.SignatureStatus);
        Assert.False(PawnIoPolicy.Validate(missing).IsValid);
    }

    [Fact]
    public void InspectPawnIoArtifact_LeggeFirmaAuthenticodeDiUnFileDiSistema()
    {
        var powershell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
        if (!File.Exists(powershell))
            return;
        using var package = new TempPackage();
        var probe = new WindowsSystemProbe(package.Paths);
        var info = probe.InspectPawnIoArtifact(powershell);
        Assert.Equal(WindowsSystemProbe.TryComputeSha256(powershell), info.Sha256);
        Assert.Equal("Valid", info.SignatureStatus);
        Assert.False(string.IsNullOrWhiteSpace(info.SignerSubject));
        Assert.False(string.IsNullOrWhiteSpace(info.SignerName));
        Assert.False(PawnIoPolicy.Validate(info).IsValid);
    }

    [Fact]
    public void IsPortOccupiedByOtherProcess_RilevaListenerEsternoEsulRilascio()
    {
        using var package = new TempPackage();
        var probe = new WindowsSystemProbe(package.Paths);
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Server.ExclusiveAddressUse = true;
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        try
        {
            if (OperatingSystem.IsWindows() && System.Diagnostics.Process.GetProcessesByName("HomeCanvasPcStats").Length > 0)
                return; // Su un PC con il servizio in esecuzione il test evita interferenze.
            Assert.True(probe.IsPortOccupiedByOtherProcess("127.0.0.1", port));
        }
        finally
        {
            listener.Stop();
        }
        Assert.False(probe.IsPortOccupiedByOtherProcess("127.0.0.1", port));
    }

    [Fact]
    public void CollectInspection_NonLanciaERiportaStatoPacchetto()
    {
        using var package = new TempPackage();
        var probe = new WindowsSystemProbe(package.Paths);
        var inspection = probe.CollectInspection();
        Assert.Equal(package.Root, inspection.PackageRoot);
        Assert.NotEmpty(inspection.MissingRequiredFiles);
        Assert.NotNull(inspection.MissingOptionalFiles);
        Assert.False(inspection.PackageOk);
        Assert.False(inspection.HostExeExists);
    }

    [Fact]
    public void CollectInspection_RiconoscePacchettoEstrattoSeIndicato()
    {
        // Usato dalla verifica CI/di pacchetto: se la variabile è impostata, il probe
        // deve riconoscere il pacchetto estratto con host 0.1.0 e hash coerente.
        var root = Environment.GetEnvironmentVariable("PFMONITOR_PACKAGE_TEST_ROOT");
        if (string.IsNullOrWhiteSpace(root))
            return;
        var probe = new WindowsSystemProbe(new SetupPaths(root));
        var inspection = probe.CollectInspection();
        Assert.Empty(inspection.MissingRequiredFiles);
        Assert.Empty(inspection.MissingOptionalFiles);
        Assert.True(inspection.PackageOk);
        Assert.True(inspection.HostExeExists);
        Assert.Null(inspection.HostVersionError);
        Assert.Equal("0.1.0", inspection.HostVersion);
        Assert.Equal(WindowsSystemProbe.TryComputeSha256(inspection.HostExePath!), inspection.HostSha256);
        Assert.False(string.IsNullOrWhiteSpace(inspection.HostSha256));
    }

    [Fact]
    public void BuildRotateTokenArgs_NonContieneToken()
    {
        var command = CommandBuilder.BuildRotateToken(@"C:\Program Files\HomeCanvasPcStats\HomeCanvasPcStats.exe");
        var all = string.Join(" ", command.Arguments);
        Assert.Equal("--rotate-token", all);
    }

    [Fact]
    public void WizardForm_SiCostruisceSenzaEccezioni()
    {
        var root = FindRepositoryRoot();
        Assert.NotNull(root);
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                using var form = new WizardForm(root!);
                Assert.Contains("PFMonitor Setup", form.Text, StringComparison.Ordinal);
                form.CreateControl();
                form.PerformLayout();
                var contentHost = (Panel)typeof(WizardForm)
                    .GetField("_contentHost", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                    .GetValue(form)!;
                Assert.Equal(1120, contentHost.Width);
                Assert.True(contentHost.Height > 600, $"altezza contenuto inattesa: {contentHost.Height}");

                // I suggerimenti sul token devono essere visibili per intero (testo lungo, larghezza piena).
                var longestHint = "Token disponibile solo in questa sessione, mascherato: premere 'Copia token' e incollarlo nel widget. Non viene salvato in log, file o riepiloghi.";
                foreach (var fieldName in new[] { "_tokenHintLabel", "_nextTokenHintLabel", "_maintTokenHintLabel" })
                {
                    var hint = (Label)typeof(WizardForm)
                        .GetField(fieldName, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                        .GetValue(form)!;
                    var measured = TextRenderer.MeasureText(longestHint, hint.Font, new Size(hint.Width, int.MaxValue), TextFormatFlags.WordBreak);
                    Assert.True(measured.Height <= hint.Height + 2,
                        $"{fieldName}: testo token tagliato in altezza (measured={measured.Width}x{measured.Height}, label={hint.Width}x{hint.Height})");
                    Assert.True(measured.Width <= hint.Width + 2,
                        $"{fieldName}: testo token tagliato in larghezza (measured={measured.Width}x{measured.Height}, label={hint.Width}x{hint.Height})");
                }
                var fingerprintBox = (TextBox)typeof(WizardForm)
                    .GetField("_fingerprintBox", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                    .GetValue(form)!;
                Assert.True(fingerprintBox.ReadOnly);
                Assert.Equal(string.Empty, fingerprintBox.Text);
                var copyFingerprintButton = (Button)typeof(WizardForm)
                    .GetField("_copyFingerprintButton", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                    .GetValue(form)!;
                Assert.Equal("Copia impronta", copyFingerprintButton.Text);
                Assert.False(copyFingerprintButton.Enabled);

                var downloadButton = (Button)typeof(WizardForm)
                    .GetField("_downloadPawnIoButton", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                    .GetValue(form)!;
                Assert.Equal("Scarica installer ufficiale 2.2.0...", downloadButton.Text);
                Assert.False(downloadButton.Enabled);
                var installRadio = (RadioButton)typeof(WizardForm)
                    .GetField("_pawnIoInstallRadio", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                    .GetValue(form)!;
                installRadio.Checked = true;
                Assert.True(downloadButton.Enabled, "pulsante download abilitato solo scegliendo Installa PawnIO");
                var downloadStatus = (Label)typeof(WizardForm)
                    .GetField("_pawnIoDownloadStatusLabel", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                    .GetValue(form)!;
                Assert.Contains("senza azione e conferma esplicita", downloadStatus.Text);
                var pawnIoPanel = (Panel)typeof(WizardForm)
                    .GetField("_pawnIoInstallPanel", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                    .GetValue(form)!;
                foreach (var control in pawnIoPanel.Controls.OfType<Control>())
                {
                    Assert.True(control.Right <= pawnIoPanel.ClientSize.Width + 2,
                        $"controllo {control.GetType().Name} oltre il bordo destro del pannello PawnIO: Right={control.Right}, PanelWidth={pawnIoPanel.ClientSize.Width}, Text={control.Text}");
                    Assert.True(control.Bottom <= pawnIoPanel.ClientSize.Height + 2,
                        $"controllo {control.GetType().Name} oltre il bordo inferiore del pannello PawnIO: Bottom={control.Bottom}, PanelHeight={pawnIoPanel.ClientSize.Height}, Text={control.Text}");
                }
                foreach (var page in contentHost.Controls.OfType<Panel>())
                {
                    foreach (var control in page.Controls.OfType<Control>())
                    {
                        Assert.True(control.Right <= page.ClientSize.Width + 2,
                            $"controllo {control.GetType().Name} oltre il bordo destro: Right={control.Right}, PageWidth={page.ClientSize.Width}, Text={control.Text}");
                        Assert.True(control.Bottom <= page.ClientSize.Height + 2,
                            $"controllo {control.GetType().Name} oltre il bordo inferiore: Bottom={control.Bottom}, PageHeight={page.ClientSize.Height}, Text={control.Text}");
                    }
                }

                form.Size = form.MinimumSize;
                form.PerformLayout();
                contentHost.PerformLayout();
                foreach (var page in contentHost.Controls.OfType<Panel>())
                {
                    page.PerformLayout();
                    Assert.True(page.AutoScroll, "pagina con scorrimento per schermi piccoli");
                    var display = page.DisplayRectangle;
                    foreach (var control in page.Controls.OfType<Control>())
                    {
                        Assert.True(control.Right <= display.Width + 2,
                            $"controllo {control.GetType().Name} oltre il bordo destro a dimensione minima: Right={control.Right}, DisplayWidth={display.Width}, Text={control.Text}");
                        Assert.True(control.Bottom <= display.Height + 2,
                            $"controllo {control.GetType().Name} oltre il bordo inferiore a dimensione minima: Bottom={control.Bottom}, DisplayHeight={display.Height}, Text={control.Text}");
                    }
                }
            }
            catch (Exception ex)
            {
                error = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "costruzione del form bloccata");
        Assert.Null(error);
    }

    [Fact]
    public void WizardForm_PuoAprireDirettamenteLaPaginaManutenzione()
    {
        var root = FindRepositoryRoot();
        Assert.NotNull(root);
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                using var form = new WizardForm(root!, startOnMaintenance: true);
                Assert.Equal(6, form.CurrentPage);
                form.CreateControl();
                form.PerformLayout();
                var backButton = (Button)typeof(WizardForm)
                    .GetField("_backButton", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                    .GetValue(form)!;
                var nextButton = (Button)typeof(WizardForm)
                    .GetField("_nextButton", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                    .GetValue(form)!;
                Assert.Equal("Chiudi", nextButton.Text);
                Assert.True(backButton.Enabled);
            }
            catch (Exception ex)
            {
                error = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "costruzione del form bloccata");
        Assert.Null(error);
    }

    private static string? FindRepositoryRoot()
    {
        var current = AppContext.BaseDirectory;
        for (var i = 0; i < 10 && !string.IsNullOrEmpty(current); i++)
        {
            if (File.Exists(Path.Combine(current, "host", "install.ps1")) &&
                Directory.Exists(Path.Combine(current, "host", "PFMonitor.Setup")))
                return current;
            var parent = Directory.GetParent(current)?.FullName;
            if (string.IsNullOrEmpty(parent) || string.Equals(parent, current, StringComparison.OrdinalIgnoreCase))
                break;
            current = parent;
        }
        return null;
    }
}
