using System.Diagnostics;
using System.Text;
using System.Windows.Forms;
using PFMonitor.Setup.Core;

namespace PFMonitor.Setup;

internal sealed partial class WizardForm
{
    private PackageInspection _inspection = null!;
    private NetworkSnapshot _networkSnapshot = new(Array.Empty<NetworkAddressInfo>());
    private PreflightResult? _preflight;
    private InstallMetadata? _metadata;
    private WizardInput? _installedInput;
    private bool _installAttemptFailed;
    private bool _lastInstallSucceeded;
    private PawnIoArtifactInfo? _pawnIoArtifact;
    private PawnIoValidationResult? _pawnIoValidation;
    private string? _pawnIoNoticeText;
    private bool _pawnIoNoticeIsError;
    private bool _pawnIoInstalledByWizard;
    private string? _pawnIoDownloadedTempPath;
    private string _lastCertificateFingerprint = string.Empty;
    private string _verificationSummaryText = WizardStrings.VerificationSummaryNone;
    private bool _updatingConfig;
    private bool _busy;
    private int _currentPage = PageWelcome;
    private bool _prereqOptionalVisible;
    private float? _testScaleOverride;
    private readonly List<Font> _testScaledFonts = new();

    private void InitializeFieldsFromInspectionAndMetadata()
    {
        _updatingConfig = true;
        try
        {
            _panelIpBox.Text = _metadata?.PanelIp ?? string.Empty;
            _panelUserBox.Text = _metadata?.PanelUser ?? WizardInput.DefaultPanelUser;
            var port = _metadata?.Port ?? WizardInput.DefaultPort;
            if (port < _portNumeric.Minimum)
                port = (int)_portNumeric.Minimum;
            if (port > _portNumeric.Maximum)
                port = (int)_portNumeric.Maximum;
            _portNumeric.Value = port;

            UpdateListenComboItems(preserveCurrent: false);
            if (_metadata is not null)
            {
                _listenCombo.Text = _metadata.ListenAddress;
            }
            else
            {
                var candidates = GetPrivateCandidates();
                if (candidates.Count == 1)
                    _listenCombo.Text = candidates[0];
            }

            _generateTokenCheck.Checked = !SetupPaths.HasExistingTokenFile();
            _installedInput = _metadata?.ToWizardInput();
        }
        finally
        {
            _updatingConfig = false;
        }

        UpdateTokenChoiceHint();
        UpdatePrereqText();
        UpdatePawnIoUi();
        EvaluateConfig(probePort: true);
        RefreshInstallPage();
        RefreshFingerprintPage();
        RefreshNextStepsPage();
        RefreshMaintenancePage();
    }

    private IReadOnlyList<string> GetPrivateCandidates()
    {
        return _networkSnapshot.Addresses
            .Where(a => a.AdapterUp && SetupInputRules.IsPrivateIPv4(a.IpAddress))
            .Select(a => a.IpAddress.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    private void UpdateListenComboItems(bool preserveCurrent)
    {
        var previousUpdating = _updatingConfig;
        var current = preserveCurrent ? _listenCombo.Text : string.Empty;
        _updatingConfig = true;
        try
        {
            _listenCombo.Items.Clear();
            foreach (var candidate in GetPrivateCandidates())
                _listenCombo.Items.Add(candidate);
            if (preserveCurrent)
            {
                _listenCombo.Text = current;
                if (string.IsNullOrWhiteSpace(current) && _listenCombo.Items.Count == 1)
                    _listenCombo.Text = (string)_listenCombo.Items[0]!;
            }
        }
        finally
        {
            _updatingConfig = previousUpdating;
        }
    }

    private WizardInput ReadInput() => new()
    {
        PanelIp = _panelIpBox.Text,
        ListenAddress = _listenCombo.Text,
        Port = (int)_portNumeric.Value,
        PanelUser = _panelUserBox.Text,
        GenerateToken = _generateTokenCheck.Checked,
    };

    private WizardInput? GetCurrentValidInputOrNull()
    {
        var input = ReadInput().Normalized();
        return WizardInputValidator.Validate(input).IsValid ? input : null;
    }

    private WizardInput? GetConfiguredInput() => _metadata?.ToWizardInput() ?? GetCurrentValidInputOrNull();

    private static bool SameInstalledBase(WizardInput a, WizardInput b)
    {
        var left = a.Normalized();
        var right = b.Normalized();
        return string.Equals(left.PanelIp, right.PanelIp, StringComparison.Ordinal) &&
               string.Equals(left.ListenAddress, right.ListenAddress, StringComparison.Ordinal) &&
               left.Port == right.Port &&
               string.Equals(left.PanelUser, right.PanelUser, StringComparison.Ordinal);
    }

    private bool IsInstalledInputCurrent()
    {
        if (_installedInput is null)
            return false;
        var current = GetCurrentValidInputOrNull();
        return current is not null && SameInstalledBase(current, _installedInput);
    }

    private void OnConfigChanged(object? sender, EventArgs e)
    {
        if (_updatingConfig)
            return;
        UpdateTokenChoiceHint();
        EvaluateConfig(probePort: true);
        UpdateInstallSummaryLabel();
    }

    private void UpdateTokenChoiceHint()
    {
        if (_generateTokenCheck.Checked)
        {
            _tokenChoiceHintLabel.Text = WizardStrings.ConfigTokenHintNew;
            _tokenChoiceHintLabel.ForeColor = WizardTheme.TextSecondary;
        }
        else if (SetupPaths.HasExistingTokenFile())
        {
            _tokenChoiceHintLabel.Text = WizardStrings.ConfigTokenHintExisting;
            _tokenChoiceHintLabel.ForeColor = WizardTheme.TextSecondary;
        }
        else
        {
            _tokenChoiceHintLabel.Text = WizardStrings.ConfigTokenHintNone;
            _tokenChoiceHintLabel.ForeColor = WizardTheme.WarningText;
        }
    }

    private void EvaluateConfig(bool probePort)
    {
        var input = ReadInput();
        var validation = WizardInputValidator.Validate(input);
        var portOccupied = false;
        if (probePort && validation.IsValid)
        {
            var normalized = input.Normalized();
            portOccupied = _probe.IsPortOccupiedByOtherProcess(normalized.ListenAddress, normalized.Port);
        }
        _preflight = NetworkPreflight.Evaluate(_networkSnapshot, input, portOccupied);
        UpdateNetworkSummaryLabel();
        UpdateConfigFeedback();
        if (_currentPage == PageInstall)
            UpdateInstallSummaryLabel();
        UpdateNavigation();
        RelayoutPage(PageConfig);
    }

    private void UpdateNetworkSummaryLabel()
    {
        var candidates = GetPrivateCandidates();
        var lines = new List<string>();
        if (candidates.Count == 0)
        {
            lines.Add(WizardStrings.ConfigNetworkNone);
        }
        else
        {
            foreach (var address in _networkSnapshot.Addresses.Where(a => SetupInputRules.IsPrivateIPv4(a.IpAddress)))
            {
                lines.Add(WizardStrings.ConfigNetworkLine(address.IpAddress, address.InterfaceAlias, address.InterfaceIndex, address.NetworkCategory, address.AdapterUp));
            }
            if (candidates.Count > 1)
                lines.Add(WizardStrings.ConfigNetworkMultipleHint);
        }
        _networkSummaryLabel.Text = string.Join(Environment.NewLine, lines);
    }

    private void UpdateConfigFeedback()
    {
        if (_preflight is null)
            return;
        var validation = WizardInputValidator.Validate(ReadInput());
        var errors = _preflight.Errors;
        var warnings = _preflight.Warnings;
        if (_preflight.CanProceed)
        {
            if (warnings.Count > 0)
            {
                var body = WizardStrings.ConfigPreflightWarnings + Environment.NewLine + string.Join(Environment.NewLine, warnings.Select(WizardStrings.ConfigWarningLine));
                _networkCheckRow.Set(RowState.Warning, WizardStrings.ConfigNetworkCheckWarnTitle, body);
            }
            else
            {
                _networkCheckRow.Set(RowState.Ok, WizardStrings.ConfigNetworkCheckOkTitle, WizardStrings.ConfigNetworkCheckOkDetail);
            }
        }
        else
        {
            var body = string.Join(Environment.NewLine, errors.Select(WizardStrings.ConfigErrorLine));
            if (warnings.Count > 0)
                body += Environment.NewLine + WizardStrings.ConfigPreflightWarnings + Environment.NewLine + string.Join(Environment.NewLine, warnings.Select(WizardStrings.ConfigWarningLine));
            _networkCheckRow.Set(RowState.Error, WizardStrings.ConfigNetworkCheckErrorTitle, body);
        }

        var errorText = string.Join(" ", errors);
        _panelIpFrame.ShowError = validation.Errors.Any(e => e.Contains("pannello", StringComparison.OrdinalIgnoreCase) || e.Contains("diversi", StringComparison.OrdinalIgnoreCase));
        _portFrame.ShowError = validation.Errors.Any(e => e.Contains("porta", StringComparison.OrdinalIgnoreCase)) || errorText.Contains("porta TCP", StringComparison.OrdinalIgnoreCase) && errorText.Contains("occupata", StringComparison.OrdinalIgnoreCase);
        _panelUserFrame.ShowError = validation.Errors.Any(e => e.Contains("utente SSH", StringComparison.OrdinalIgnoreCase));
    }

    private void RefreshNetworkAndEvaluate()
    {
        if (_busy)
            return;
        _inspection = _probe.CollectInspection();
        _metadata = InstallMetadata.TryRead(SetupPaths.DataDirectory) ?? _metadata;
        _networkSnapshot = _probe.GetNetworkSnapshot();
        UpdateListenComboItems(preserveCurrent: true);
        UpdatePrereqText();
        UpdatePawnIoUi();
        EvaluateConfig(probePort: true);
        UpdateServicePill();
        SetFooterStatus(_preflight?.CanProceed == true ? WizardStrings.FooterNetworkCheckOk : WizardStrings.FooterNetworkCheckFailed);
    }

    private void RefreshPrerequisites()
    {
        if (_busy)
            return;
        _inspection = _probe.CollectInspection();
        _metadata = InstallMetadata.TryRead(SetupPaths.DataDirectory) ?? _metadata;
        _networkSnapshot = _probe.GetNetworkSnapshot();
        UpdateListenComboItems(preserveCurrent: true);
        UpdatePrereqText();
        UpdatePawnIoUi();
        EvaluateConfig(probePort: true);
        UpdateServicePill();
        SetFooterStatus(WizardStrings.FooterPrereqRefreshed);
        UpdateNavigation();
    }

    private void UpdatePrereqText()
    {
        var builder = new StringBuilder();
        builder.AppendLine("Percorso pacchetto: " + _paths.PackageRoot);
        builder.AppendLine("Wizard: PFMonitor.Setup 0.1.0 (richiede privilegi di amministratore/UAC). Script riusati: host\\install.ps1, host\\Installer*.ps1, host\\InstallerVerify.ps1, host\\uninstall.ps1.");
        builder.AppendLine();
        if (_inspection.MissingRequiredFiles.Count > 0)
        {
            builder.AppendLine("[FAIL] File obbligatori mancanti nel pacchetto: " + string.Join(", ", _inspection.MissingRequiredFiles));
            builder.AppendLine("  Azione: usare il pacchetto PFMonitor completo (release pubblica) oppure pubblicare l'host con host\\build.ps1.");
        }
        else
        {
            builder.AppendLine("[OK] File obbligatori del pacchetto presenti (script PowerShell ed eseguibile host).");
        }

        if (_inspection.MissingOptionalFiles.Count > 0)
            builder.AppendLine("[WARN] File opzionale mancante: " + string.Join(", ", _inspection.MissingOptionalFiles) + ". Per il widget Custom single-file usare il pacchetto completo o rigenerarlo con python3 tools\\export_custom_widget.py.");

        if (_inspection.HostExeExists)
        {
            builder.AppendLine($"[OK] Host pubblicato: {_inspection.HostExePath}");
            builder.AppendLine($"     Versione: {_inspection.HostVersion ?? "n/d"}; SHA-256: {_inspection.HostSha256 ?? "n/d"}");
            if (!string.IsNullOrWhiteSpace(_inspection.HostVersionError))
                builder.AppendLine("[WARN] " + _inspection.HostVersionError);
            builder.AppendLine("     L'hash va confrontato con quello pubblicato dal pacchetto/release/CI: nessun aggiornamento automatico.");
        }
        else
        {
            builder.AppendLine("[FAIL] HomeCanvasPcStats.exe non trovato in host\\artifacts\\publish\\win-x64\\: eseguire host\\build.ps1 oppure usare il pacchetto completo.");
        }

        if (_metadata is not null)
        {
            var port = _metadata.Port;
            builder.AppendLine($"[OK] Host configurato in install.json: https://{_metadata.ListenAddress}:{port}, IP pannello {_metadata.PanelIp}, utente SSH {_metadata.PanelUser} (solo pulizia manuale CA), certificato: {(_metadata.ExternalCertificate ? "esterno" : "self-signed")}.");
            if (_metadata.HasCertificateFingerprint)
                builder.AppendLine("     Certificate fingerprint (SHA-256): " + _metadata.CertificateFingerprint);
            else
                builder.AppendLine("     Impronta SHA-256 non presente in install.json: eseguire l'installazione o -Verify per calcolarla.");
            if (!string.IsNullOrWhiteSpace(_metadata.ServerExpiresUtc))
                builder.AppendLine("     Scadenza certificato server: " + _metadata.ServerExpiresUtc);
        }
        else if (File.Exists(SetupPaths.InstalledHostExe) || _inspection.ServiceState is not null)
        {
            builder.AppendLine("[WARN] Servizio/eseguibile presente ma install.json non leggibile: eseguire l'installazione/aggiornamento o -Verify.");
        }
        else
        {
            builder.AppendLine("[INFO] Host non ancora installato: procedere con configurazione, scelta PawnIO e installazione guidata.");
        }

        builder.AppendLine("[INFO] Il widget usa l'impronta SHA-256 del certificato server (pinning TLS): non serve installare alcuna CA sul Raspberry Pi.");
        builder.AppendLine(_inspection.PawnIoDevicePresent
            ? "[INFO] Device PawnIO ROOT\\PAWNIO\\0000 rilevato: l'installer applica/verifica l'ACL ristretta a SYSTEM, Administrators e NT SERVICE\\HomeCanvasPcStats."
            : "[INFO] Device PawnIO ROOT\\PAWNIO\\0000 non rilevato: la temperatura CPU resterà n/d con cpu_temp_unavailable finché non si sceglie di installare PawnIO con consenso e verifica.");

        builder.AppendLine("Rete: " + (_networkSnapshot.Addresses.Count(a => a.AdapterUp && SetupInputRules.IsPrivateIPv4(a.IpAddress)) is var count && count > 0
            ? $"{count} indirizzi IPv4 privati attivi rilevati (se il profilo è Public, il wizard indica il comando per impostarlo Private)."
            : "nessun indirizzo IPv4 privato attivo rilevato."));
        builder.AppendLine("Sicurezza: solo HTTPS con verifica TLS e pinning dell'impronta SHA-256 del certificato server; firewall TCP/porta/programma/profilo Private/IP esatto del Pi; nessun port forwarding; nessuna apertura alla subnet; servizio non amministratore; nessuna modifica a HVCI o blocklist driver; il wizard non include PawnIO nel pacchetto e non scarica nulla senza consenso esplicito (l'eventuale download guidato ufficiale 2.2.0 richiede verifica obbligatoria di hash, versione e firma e una conferma separata prima dell'esecuzione).");
        builder.AppendLine("Segreti: il token generato/ruotato resta solo in memoria, viene mostrato mascherato con pulsante di copia e non viene scritto in log, file o riepiloghi. L'impronta SHA-256 del certificato pubblico è un dato non segreto da incollare nel tile.");

        _prereqBox.Text = builder.ToString();
        _prereqBox.SelectionStart = 0;
        _prereqBox.ScrollToCaret();

        // Righe leggibili della checklist.
        if (_inspection.MissingRequiredFiles.Count > 0)
            _prereqPackageRow.Set(RowState.Error, WizardStrings.PrereqPackageMissingTitle, WizardStrings.PrereqPackageMissingDetail(_inspection.MissingRequiredFiles));
        else
            _prereqPackageRow.Set(RowState.Ok, WizardStrings.PrereqPackageOkTitle, WizardStrings.PrereqPackageOkDetail);

        if (_inspection.HostExeExists)
        {
            var hostDetail = WizardStrings.PrereqHostOkDetail(_inspection.HostVersion ?? "n/d", _inspection.HostSha256 ?? "n/d");
            if (!string.IsNullOrWhiteSpace(_inspection.HostVersionError))
                hostDetail += Environment.NewLine + WizardStrings.PrereqHostOkTitle + ": " + _inspection.HostVersionError;
            _prereqHostRow.Set(RowState.Ok, WizardStrings.PrereqHostOkTitle, hostDetail);
        }
        else
        {
            _prereqHostRow.Set(RowState.Error, WizardStrings.PrereqHostMissingTitle, WizardStrings.PrereqHostMissingDetail);
        }

        var activePrivate = _networkSnapshot.Addresses.Count(a => a.AdapterUp && SetupInputRules.IsPrivateIPv4(a.IpAddress));
        _prereqNetworkRow.Set(activePrivate > 0 ? RowState.Ok : RowState.Warning, WizardStrings.PrereqNetworkTitle, WizardStrings.PrereqNetworkActive(activePrivate));

        _prereqPawnIoRow.Set(RowState.Info, WizardStrings.PrereqPawnIoTitle,
            _inspection.PawnIoDevicePresent ? WizardStrings.PrereqPawnIoPresent : WizardStrings.PrereqPawnIoAbsent);

        if (_metadata is not null)
        {
            var fingerprint = CertificateFingerprint.Normalize(_metadata.CertificateFingerprint);
            _prereqInstalledRow.Set(RowState.Info, WizardStrings.PrereqInstalledTitle,
                WizardStrings.PrereqInstalledDetail(_metadata.PanelIp, _metadata.ListenAddress, _metadata.Port, _metadata.PanelUser, _metadata.ExternalCertificate, fingerprint, _metadata.ServerExpiresUtc));
        }
        else if (File.Exists(SetupPaths.InstalledHostExe) || _inspection.ServiceState is not null)
        {
            _prereqInstalledRow.Set(RowState.Warning, WizardStrings.PrereqMetadataUnreadableTitle, WizardStrings.PrereqMetadataUnreadableDetail);
        }
        else
        {
            _prereqInstalledRow.Set(RowState.Info, WizardStrings.PrereqNotInstalledTitle, WizardStrings.PrereqNotInstalledDetail);
        }

        _prereqOptionalVisible = _inspection.MissingOptionalFiles.Count > 0;
        if (_prereqOptionalVisible)
        {
            _prereqOptionalRow.Visible = true;
            _prereqOptionalRow.Set(RowState.Warning, WizardStrings.PrereqOptionalRowTitle, WizardStrings.PrereqOptionalWarning(_inspection.MissingOptionalFiles));
        }
        else
        {
            _prereqOptionalRow.Visible = false;
        }

        RelayoutPage(PageWelcome);
        RelayoutPage(PageConfig);
    }

    private void OnPawnIoChoiceChanged(object? sender, EventArgs e)
    {
        if (_updatingConfig)
            return;
        // I due RadioButton sono in card distinte per un layout pulito: mantenere la scelta mutuamente esclusiva.
        if (ReferenceEquals(sender, _pawnIoInstallRadio) && _pawnIoInstallRadio.Checked && _pawnIoSkippedRadio.Checked)
        {
            _updatingConfig = true;
            try
            {
                _pawnIoSkippedRadio.Checked = false;
            }
            finally
            {
                _updatingConfig = false;
            }
        }
        else if (ReferenceEquals(sender, _pawnIoSkippedRadio) && _pawnIoSkippedRadio.Checked && _pawnIoInstallRadio.Checked)
        {
            _updatingConfig = true;
            try
            {
                _pawnIoInstallRadio.Checked = false;
            }
            finally
            {
                _updatingConfig = false;
            }
        }
        UpdatePawnIoUi();
        UpdateNavigation();
        RelayoutPage(PagePawnIo);
    }

    private void UpdatePawnIoUi()
    {
        if (_pawnIoInstallPanel is null)
            return;
        var installChosen = _pawnIoInstallRadio.Checked;
        var skippedChosen = _pawnIoSkippedRadio.Checked;
        _pawnIoInstallPanel.Enabled = true;
        _pawnIoSkippedPanel.Enabled = true;
        _pawnIoInstallCard.BorderColor = installChosen ? WizardTheme.Accent : WizardTheme.CardBorder;
        _pawnIoSkippedCard.BorderColor = skippedChosen ? WizardTheme.Accent : WizardTheme.CardBorder;
        _downloadPawnIoButton.Enabled = installChosen && !_busy;
        _browsePawnIoButton.Enabled = installChosen && !_busy;
        _verifyPawnIoButton.Enabled = installChosen && !_busy && !string.IsNullOrWhiteSpace(_pawnIoPathBox.Text);
        _installPawnIoButton.Enabled = installChosen && !_busy && _pawnIoValidation?.IsValid == true && !_pawnIoInstalledByWizard;

        var devicePresent = _probe.IsPawnIoDevicePresent();
        if (devicePresent != _inspection.PawnIoDevicePresent)
            _inspection = _inspection with { PawnIoDevicePresent = devicePresent };

        _pawnIoSkippedInfoLabel.Text = PawnIoPolicy.BuildWithoutPawnIoText();
        SetPawnIoDeviceNotice(devicePresent);

        _pawnIoDeviceStatusLabel.Text = devicePresent
            ? WizardStrings.PawnIoDevicePresentDetail
            : WizardStrings.PawnIoDeviceAbsentDetail;

        if (_pawnIoValidation is not null)
        {
            if (_pawnIoValidation.IsValid)
            {
                _pawnIoVerifyLabel.ForeColor = WizardTheme.Success;
                _pawnIoVerifyLabel.Text = _pawnIoValidation.Summary + Environment.NewLine + WizardStrings.PawnIoVerifyReadySuffix;
            }
            else
            {
                _pawnIoVerifyLabel.ForeColor = WizardTheme.Error;
                _pawnIoVerifyLabel.Text = WizardStrings.PawnIoVerifyFailPrefix + Environment.NewLine + "- " + string.Join(Environment.NewLine + "- ", _pawnIoValidation.Problems);
            }
        }
        else if (!string.IsNullOrWhiteSpace(_pawnIoNoticeText))
        {
            _pawnIoVerifyLabel.ForeColor = _pawnIoNoticeIsError ? WizardTheme.Error : WizardTheme.TextSecondary;
            _pawnIoVerifyLabel.Text = _pawnIoNoticeText;
        }
        else
        {
            _pawnIoVerifyLabel.ForeColor = WizardTheme.TextSecondary;
            _pawnIoVerifyLabel.Text = WizardStrings.PawnIoVerifyIdle;
        }

        if (_pawnIoInstalledByWizard)
        {
            _pawnIoInstallStatusLabel.ForeColor = WizardTheme.Success;
            _pawnIoInstallStatusLabel.Text = devicePresent
                ? WizardStrings.PawnIoInstalledOkDetail
                : WizardStrings.PawnIoInstalledNoDeviceDetail;
        }
        else if (_pawnIoValidation is not null && _pawnIoValidation.IsValid)
        {
            _pawnIoInstallStatusLabel.ForeColor = WizardTheme.Success;
            _pawnIoInstallStatusLabel.Text = WizardStrings.PawnIoVerifiedReady;
        }
        else if (_pawnIoValidation is not null)
        {
            _pawnIoInstallStatusLabel.ForeColor = WizardTheme.Error;
            _pawnIoInstallStatusLabel.Text = WizardStrings.PawnIoInstallVerifyFailed;
        }
        else if (_pawnIoNoticeIsError)
        {
            _pawnIoInstallStatusLabel.ForeColor = WizardTheme.Error;
            _pawnIoInstallStatusLabel.Text = WizardStrings.PawnIoDownloadOrVerifyFailed;
        }
        else if (installChosen)
        {
            _pawnIoInstallStatusLabel.ForeColor = WizardTheme.TextSecondary;
            _pawnIoInstallStatusLabel.Text = WizardStrings.PawnIoInstallNeedVerify;
        }
        else
        {
            _pawnIoInstallStatusLabel.ForeColor = WizardTheme.TextSecondary;
            _pawnIoInstallStatusLabel.Text = WizardStrings.PawnIoInstallIdle;
        }

        RelayoutPage(PagePawnIo);
    }

    // Aggiorna in modo evidente l'avviso "device PawnIO già rilevato" nella scelta Continua senza PawnIO.
    private void SetPawnIoDeviceNotice(bool devicePresent)
    {
        if (devicePresent)
        {
            _pawnIoDeviceNoticeBanner.Set(BannerKind.Success, WizardStrings.PawnIoDeviceNoticeTitle, WizardStrings.PawnIoDeviceNoticeBody);
            _pawnIoDeviceCard.BackColor = WizardTheme.SuccessBack;
            _pawnIoDeviceCard.BorderColor = WizardTheme.SuccessBorder;
            _pawnIoDeviceStatusLabel.ForeColor = WizardTheme.SuccessText;
        }
        else
        {
            _pawnIoDeviceNoticeBanner.Clear();
            _pawnIoDeviceCard.BackColor = WizardTheme.Surface;
            _pawnIoDeviceCard.BorderColor = WizardTheme.CardBorder;
            _pawnIoDeviceStatusLabel.ForeColor = WizardTheme.TextSecondary;
        }
        _pawnIoDeviceCard.Invalidate(true);
    }

    private void BrowsePawnIo()
    {
        if (_busy || !_pawnIoInstallRadio.Checked)
            return;
        using var dialog = new OpenFileDialog
        {
            Title = WizardStrings.PawnIoBrowseTitle,
            Filter = WizardStrings.PawnIoBrowseFilter,
            CheckFileExists = true,
            Multiselect = false,
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;
        _pawnIoPathBox.Text = dialog.FileName;
        DiscardDownloadedPawnIoFile();
        _pawnIoArtifact = null;
        _pawnIoValidation = null;
        _pawnIoNoticeText = null;
        _pawnIoNoticeIsError = false;
        _pawnIoInstalledByWizard = false;
        _pawnIoDownloadStatusLabel.ForeColor = WizardTheme.TextSecondary;
        _pawnIoDownloadStatusLabel.Text = WizardStrings.PawnIoLocalSelected;
        UpdatePawnIoUi();
        UpdateNavigation();
    }

    private async Task VerifyPawnIoAsync()
    {
        if (_busy)
            return;
        var path = _pawnIoPathBox.Text.Trim();
        if (string.IsNullOrEmpty(path))
        {
            WizardDialog.ShowMessage(this, WizardStrings.PawnIoCheckFailedTitle, WizardStrings.PawnIoNoFileSelected, WizardDialogKind.Info);
            return;
        }
        SetBusy(true, WizardStrings.BusyVerifyPawnIo);
        try
        {
            _pawnIoNoticeText = null;
            _pawnIoNoticeIsError = false;
            var info = await Task.Run(() => _probe.InspectPawnIoArtifact(path));
            _pawnIoArtifact = info;
            _pawnIoValidation = PawnIoPolicy.Validate(info);
            if (!_pawnIoValidation.IsValid && string.Equals(path, _pawnIoDownloadedTempPath, StringComparison.OrdinalIgnoreCase))
            {
                DiscardDownloadedPawnIoFile();
                _pawnIoArtifact = null;
                _pawnIoPathBox.Text = string.Empty;
            }
            SetFooterStatus(_pawnIoValidation.IsValid
                ? WizardStrings.FooterPawnIoVerified
                : WizardStrings.FooterPawnIoVerifyFailed);
        }
        finally
        {
            SetBusy(false);
            UpdatePawnIoUi();
            UpdateNavigation();
        }
    }

    private async Task DownloadPawnIoAsync()
    {
        if (_busy || !_pawnIoInstallRadio.Checked)
            return;
        var destinationPath = PawnIoDownloadPolicy.BuildTempDestinationPath();
        var consentText = PawnIoDownloadPolicy.BuildConsentText(destinationPath);
        if (!WizardDialog.Confirm(
                this,
                WizardStrings.PawnIoDownloadConsentTitle,
                WizardStrings.PawnIoDownloadConfirmHeadline,
                consentText,
                WizardStrings.PawnIoDownloadConfirmLabel))
        {
            SetFooterStatus(WizardStrings.FooterPawnIoDownloadCancelled);
            return;
        }

        DiscardDownloadedPawnIoFile();
        _pawnIoArtifact = null;
        _pawnIoValidation = null;
        _pawnIoNoticeText = null;
        _pawnIoNoticeIsError = false;
        _pawnIoInstalledByWizard = false;
        _pawnIoPathBox.Text = string.Empty;
        _pawnIoDownloadStatusLabel.ForeColor = WizardTheme.TextSecondary;
        _pawnIoDownloadStatusLabel.Text = WizardStrings.PawnIoDownloadBusy;
        _pawnIoVerifyLabel.ForeColor = WizardTheme.TextSecondary;
        _pawnIoVerifyLabel.Text = WizardStrings.PawnIoDownloadInProgress;
        SetBusy(true, WizardStrings.BusyPawnIoDownload);
        try
        {
            var progress = new Progress<PawnIoDownloadProgress>(p =>
            {
                _pawnIoDownloadStatusLabel.Text = WizardStrings.PawnIoDownloadProgress(p.BytesReceived, p.TotalBytes);
                RelayoutPage(PagePawnIo);
            });
            var result = await _pawnIoDownloadService.DownloadAsync(destinationPath, progress);
            if (!result.Success)
            {
                _pawnIoNoticeText = WizardStrings.PawnIoDownloadErrorDetails(result.ProblemText);
                _pawnIoNoticeIsError = true;
                _pawnIoDownloadStatusLabel.ForeColor = WizardTheme.Error;
                _pawnIoDownloadStatusLabel.Text = WizardStrings.PawnIoDownloadFailedStatus;
                SetFooterStatus(WizardStrings.FooterPawnIoDownloadFailed);
                return;
            }

            _pawnIoDownloadedTempPath = destinationPath;
            _pawnIoPathBox.Text = destinationPath;
            var info = await Task.Run(() => _probe.InspectPawnIoArtifact(destinationPath));
            _pawnIoArtifact = info;
            _pawnIoValidation = PawnIoPolicy.Validate(info);
            if (!_pawnIoValidation.IsValid)
            {
                var problems = string.Join(Environment.NewLine + "- ", _pawnIoValidation.Problems);
                DiscardDownloadedPawnIoFile();
                _pawnIoArtifact = null;
                _pawnIoValidation = null;
                _pawnIoPathBox.Text = string.Empty;
                _pawnIoNoticeText = WizardStrings.PawnIoDownloadInvalidMessage(problems);
                _pawnIoNoticeIsError = true;
                _pawnIoDownloadStatusLabel.ForeColor = WizardTheme.Error;
                _pawnIoDownloadStatusLabel.Text = WizardStrings.PawnIoDownloadVerifyFailedStatus;
                SetFooterStatus(WizardStrings.FooterPawnIoVerifyFailed);
                return;
            }

            _pawnIoNoticeText = null;
            _pawnIoNoticeIsError = false;
            _pawnIoDownloadStatusLabel.ForeColor = WizardTheme.Success;
            _pawnIoDownloadStatusLabel.Text = WizardStrings.PawnIoDownloadOkStatus;
            SetFooterStatus(WizardStrings.FooterPawnIoDownloaded);
        }
        catch (Exception ex)
        {
            DiscardDownloadedPawnIoFile();
            _pawnIoArtifact = null;
            _pawnIoValidation = null;
            _pawnIoPathBox.Text = string.Empty;
            var message = _tokenVault.Redact(ex.Message);
            _pawnIoNoticeText = WizardStrings.PawnIoDownloadUnexpectedError(message);
            _pawnIoNoticeIsError = true;
            _pawnIoDownloadStatusLabel.ForeColor = WizardTheme.Error;
            _pawnIoDownloadStatusLabel.Text = WizardStrings.PawnIoDownloadFailedStatus;
            SetFooterStatus(WizardStrings.FooterPawnIoDownloadFailed);
        }
        finally
        {
            SetBusy(false);
            UpdatePawnIoUi();
            UpdateNavigation();
        }
    }

    private void DiscardDownloadedPawnIoFile()
    {
        var path = _pawnIoDownloadedTempPath;
        _pawnIoDownloadedTempPath = null;
        if (string.IsNullOrWhiteSpace(path))
            return;
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // Pulizia best effort del file temporaneo scaricato dal wizard.
        }
    }

    private async Task InstallPawnIoAsync()
    {
        if (_busy)
            return;
        if (_pawnIoArtifact is null || _pawnIoValidation is null || !_pawnIoValidation.IsValid)
        {
            WizardDialog.ShowMessage(this, WizardStrings.PawnIoCheckFailedTitle, WizardStrings.PawnIoButtonVerifyFirst, WizardDialogKind.Warning);
            return;
        }
        var path = _pawnIoArtifact.FilePath;
        var details = WizardStrings.PawnIoInstallConfirmDetails(path, _pawnIoArtifact.Sha256, _pawnIoArtifact.FileVersion, _pawnIoArtifact.SignatureStatus, _pawnIoArtifact.SignerSubject);
        if (!WizardDialog.Confirm(
                this,
                WizardStrings.PawnIoInstallConfirmTitle,
                WizardStrings.PawnIoInstallConfirmHeadline,
                WizardStrings.PawnIoInstallConfirmMessage(path, _pawnIoArtifact.Sha256, _pawnIoArtifact.FileVersion, _pawnIoArtifact.SignatureStatus, _pawnIoArtifact.SignerSubject),
                WizardStrings.PawnIoInstallConfirmLabel,
                details))
            return;

        SetBusy(true, WizardStrings.BusyInstallPawnIo);
        try
        {
            var exitCode = await Task.Run(() => _probe.RunPawnIoInstaller(path));
            var devicePresent = _probe.IsPawnIoDevicePresent();
            _inspection = _inspection with { PawnIoDevicePresent = devicePresent };
            if (exitCode == 0)
            {
                _pawnIoInstalledByWizard = true;
                if (string.Equals(path, _pawnIoDownloadedTempPath, StringComparison.OrdinalIgnoreCase))
                    DiscardDownloadedPawnIoFile();
                SetFooterStatus(WizardStrings.PawnIoInstallerCompleted);
                if (!devicePresent)
                    WizardDialog.ShowMessage(this, WizardStrings.PawnIoInstalledMissingTitle, WizardStrings.PawnIoInstalledMissingMessage, WizardDialogKind.Warning);
            }
            else
            {
                _pawnIoInstalledByWizard = false;
                SetFooterStatus(WizardStrings.PawnIoInstallNotCompleted);
                WizardDialog.ShowMessage(this, WizardStrings.PawnIoInstalledMissingTitle, WizardStrings.PawnIoInstallFailedMessage(exitCode), WizardDialogKind.Warning);
            }
        }
        finally
        {
            SetBusy(false);
            UpdatePawnIoUi();
            UpdateNavigation();
            UpdateServicePill();
        }
    }

    private bool CanProceedFromPawnIo()
    {
        if (_pawnIoInstallRadio.Checked)
            return _pawnIoInstalledByWizard;
        return _pawnIoSkippedRadio.Checked;
    }

    private string DescribePawnIoChoice()
    {
        if (_pawnIoInstallRadio.Checked)
            return _pawnIoInstalledByWizard ? WizardStrings.PawnIoInstallDoneByWizard : WizardStrings.PawnIoInstallNotStarted;
        return _inspection.PawnIoDevicePresent ? WizardStrings.PawnIoSkippedDevicePresent : WizardStrings.PawnIoSkipped;
    }

    private void UpdateInstallSummaryLabel()
    {
        if (_installSummaryOperationRow is null)
            return;
        var input = ReadInput().Normalized();
        var validation = WizardInputValidator.Validate(input);
        if (!validation.IsValid)
        {
            _installSummaryOperationRow.Set(RowState.Error, WizardStrings.InstallSummaryInvalidTitle, WizardStrings.InstallConfigInvalid);
            _installSummaryTokenRow.Set(RowState.Info, string.Empty, string.Empty);
            _installSummaryPawnIoRow.Set(RowState.Info, string.Empty, string.Empty);
            _installSummaryChecksRow.Set(RowState.Info, string.Empty, string.Empty);
            if (_currentPage == PageInstall)
                RelayoutPage(PageInstall);
            return;
        }
        _installSummaryOperationRow.Set(RowState.Info, WizardStrings.InstallSummaryOperationTitle,
            WizardStrings.InstallSummaryOperationValue(input.PanelIp, input.ListenAddress, input.Port, input.PanelUser, input.GenerateToken));
        _installSummaryTokenRow.Set(RowState.Info, WizardStrings.InstallSummaryTokenTitle, WizardStrings.InstallSummaryTokenValue(input.GenerateToken));
        _installSummaryPawnIoRow.Set(RowState.Info, WizardStrings.InstallSummaryPawnIoTitle, WizardStrings.InstallSummaryPawnIoValue(DescribePawnIoChoice()));
        _installSummaryChecksRow.Set(RowState.Info, WizardStrings.InstallSummaryChecksTitle, WizardStrings.InstallSummaryChecks);
        if (_currentPage == PageInstall)
            RelayoutPage(PageInstall);
    }

    private void RefreshInstallPage()
    {
        if (_runInstallButton is null)
            return;
        _runInstallButton.Enabled = !_busy;
        var currentValid = GetCurrentValidInputOrNull() is not null;
        _runVerifyButton.Enabled = !_busy && (currentValid || _metadata is not null);
        _installProgressBar.Visible = _busy && _currentPage == PageInstall;
        UpdateInstallSummaryLabel();

        var display = GetCurrentValidInputOrNull() ?? _metadata?.ToWizardInput();
        var address = display is not null ? HomeCanvasInstructions.BuildWidgetAddress(display.ListenAddress, display.Port) : string.Empty;
        _addressBox.Text = address;
        _copyAddressButton.Enabled = address.Length > 0 && !_busy;
        UpdateTokenPresentation(_tokenBox, _copyTokenButton, _tokenHintLabel);

        if (!_installBanner.HasContent)
        {
            if (_metadata is not null)
                _installBanner.Set(BannerKind.Info, WizardStrings.InstallExisting);
            else
                _installBanner.Set(BannerKind.Info, WizardStrings.InstallNoSession);
        }
        _verifyResultsBox.Text = _verificationSummaryText;
        RelayoutPage(PageInstall);
    }

    private void UpdateTokenPresentation(TextBox tokenBox, Button copyButton, Label hintLabel)
    {
        tokenBox.Text = _tokenVault.HasToken ? _tokenVault.MaskedDisplay : string.Empty;
        copyButton.Enabled = _tokenVault.HasToken && !_busy;
        hintLabel.Text = _tokenVault.HasToken
            ? WizardStrings.InstallTokenAvailableHint
            : WizardStrings.InstallTokenMissingHint;
    }

    private static string FormatCallArgumentsForDisplay(PowerShellScriptCall call)
    {
        var parts = new List<string>();
        foreach (var argument in call.Arguments)
        {
            parts.Add(argument.Value is null ? argument.Name : $"{argument.Name} {argument.Value}");
        }
        return string.Join(" ", parts);
    }

    private static List<string> BuildProcessExtraErrors(ProcessResult result, ParsedOperationOutput parsed, string label)
    {
        var extra = new List<string>();
        if (!result.Started)
            extra.Add("ERRORE: avvio di PowerShell non riuscito: " + result.StartError);
        if (result.TimedOut)
            extra.Add($"ERRORE: {label} scaduta per timeout.");
        if (result.Started && !result.TimedOut && result.ExitCode != 0 && !parsed.HasProblems)
            extra.Add($"ERRORE: {label} terminata con codice {result.ExitCode} senza dettagli; controllare l'output o rieseguire.");
        return extra;
    }

    private static string BuildVerificationText(ParsedOperationOutput parsed, ProcessResult result, bool isVerify, IReadOnlyList<string> extra)
    {
        var lines = new List<string>();
        foreach (var entry in parsed.Entries)
        {
            switch (entry.Level)
            {
                case OutputLevel.Ok:
                    lines.Add("[OK] " + entry.Message);
                    break;
                case OutputLevel.Warn:
                    lines.Add("[WARN] " + entry.Message);
                    break;
                case OutputLevel.Fail:
                    lines.Add("[FAIL] " + entry.Message);
                    break;
                case OutputLevel.Error:
                    lines.Add("ERRORE: " + entry.Message);
                    break;
            }
        }
        if (parsed.VerificationCompleted)
            lines.Add("Verifica post-installazione completata: OK.");
        if (!isVerify && parsed.Completed)
            lines.Add("Installazione completata.");
        lines.AddRange(extra);
        if (result.Started && !result.TimedOut && result.ExitCode != 0 && !parsed.HasProblems && extra.Count == 0)
            lines.Add($"Esito: codice di uscita {result.ExitCode}.");
        if (lines.Count == 0)
            lines.Add("Nessun esito disponibile (output vuoto o inatteso).");
        return string.Join(Environment.NewLine, lines.Distinct(StringComparer.Ordinal));
    }

    private void SetVerificationSummary(string text)
    {
        var safe = _tokenVault.Redact(text);
        _verificationSummaryText = safe;
        if (_verifyResultsBox is not null)
            _verifyResultsBox.Text = safe;
        if (_finalVerifyBox is not null)
            _finalVerifyBox.Text = safe;
    }

    private void ShowLog(TextBox box, IEnumerable<string> lines)
    {
        var safe = lines.Select(line => _tokenVault.Redact(line)).ToList();
        box.Text = string.Join(Environment.NewLine, safe);
        box.SelectionStart = box.TextLength;
        box.ScrollToCaret();
    }

    private async Task RunHostInstallAsync()
    {
        if (_busy)
            return;
        var input = ReadInput().Normalized();
        var validation = WizardInputValidator.Validate(input);
        if (!validation.IsValid)
        {
            WizardDialog.ShowMessage(this, WizardStrings.InstallInvalidTitle, WizardStrings.ConfigIncompleteMessage + validation.ErrorText, WizardDialogKind.Warning);
            ShowPage(PageConfig);
            return;
        }
        var portOccupied = _probe.IsPortOccupiedByOtherProcess(input.ListenAddress, input.Port);
        var preflight = NetworkPreflight.Evaluate(_networkSnapshot, input, portOccupied);
        _preflight = preflight;
        UpdateConfigFeedback();
        if (!preflight.CanProceed)
        {
            WizardDialog.ShowMessage(this, WizardStrings.InstallPreflightTitle, WizardStrings.InstallPreflightFailed(preflight.ErrorText), WizardDialogKind.Warning);
            ShowPage(PageConfig);
            return;
        }

        var details = WizardStrings.InstallConfirmDetails(input.PanelIp, input.ListenAddress, input.Port, input.PanelUser, input.GenerateToken, DescribePawnIoChoice());
        if (!WizardDialog.Confirm(
                this,
                WizardStrings.InstallConfirmTitle,
                WizardStrings.InstallConfirmHeadline,
                WizardStrings.InstallConfirmMessage,
                WizardStrings.InstallConfirmLabel,
                details))
            return;

        SetBusy(true, WizardStrings.InstallBusy);
        _installAttemptFailed = true;
        _lastInstallSucceeded = false;
        _installLogBox.Text = string.Empty;
        SetVerificationSummary(WizardStrings.InstallInProgressSummary);
        _installBanner.Set(BannerKind.Info, WizardStrings.InstallBusy);
        _installLogSection.Expanded = false;
        try
        {
            var call = CommandBuilder.BuildInstall(_paths, input);
            var process = CommandBuilder.ToPowerShellProcess(call);
            var logLines = new List<string> { WizardStrings.InstallExecutedPrefix + FormatCallArgumentsForDisplay(call) };
            var result = await Task.Run(() => ProcessRunner.Run(process.FileName, process.Arguments, _paths.PackageRoot, 600000));
            var parsed = OutputParser.ParseInstallOutput(result.StdOut, result.StdErr);
            if (!string.IsNullOrWhiteSpace(parsed.Token))
                _tokenVault.Set(parsed.Token);
            if (!string.IsNullOrWhiteSpace(parsed.CertificateFingerprint))
                _lastCertificateFingerprint = parsed.CertificateFingerprint;
            var extra = BuildProcessExtraErrors(result, parsed, "installazione");
            var success = result.Started && !result.TimedOut && result.ExitCode == 0 && !parsed.HasProblems && parsed.Completed && parsed.VerificationCompleted;
            logLines.AddRange(parsed.Lines);
            logLines.AddRange(extra);
            ShowLog(_installLogBox, logLines);
            SetVerificationSummary(BuildVerificationText(parsed, result, isVerify: false, extra));

            if (success)
            {
                _lastInstallSucceeded = true;
                _installAttemptFailed = false;
                _installedInput = input;
                var readMetadata = InstallMetadata.TryRead(SetupPaths.DataDirectory);
                _metadata = readMetadata ??
                            new InstallMetadata(input.ListenAddress, input.Port, input.PanelIp, input.PanelUser, _lastCertificateFingerprint, string.Empty);
                if (_metadata.HasCertificateFingerprint)
                    _lastCertificateFingerprint = _metadata.CertificateFingerprint;
                _inspection = _probe.CollectInspection();
                _installBanner.Set(BannerKind.Success, WizardStrings.InstallCompleted);
                SetFooterStatus(WizardStrings.FooterInstallCompleted);
                UpdateInstallSummaryLabel();
                UpdateTokenPresentation(_tokenBox, _copyTokenButton, _tokenHintLabel);
                UpdatePrereqText();
                RefreshFingerprintPage();
                RefreshNextStepsPage();
                RefreshMaintenancePage();
                UpdateServicePill();
            }
            else
            {
                _lastInstallSucceeded = false;
                _installAttemptFailed = true;
                _installBanner.Set(BannerKind.Error, WizardStrings.InstallProgressStatus(result.ExitCode, result.TimedOut));
                SetFooterStatus(WizardStrings.FooterInstallFailed);
                _installLogSection.Expanded = true;
            }
        }
        catch (Exception ex)
        {
            _installAttemptFailed = true;
            var message = _tokenVault.Redact(ex.Message);
            ShowLog(_installLogBox, new[] { WizardStrings.InstallExceptionLog(message) });
            _installBanner.Set(BannerKind.Error, WizardStrings.InstallUnexpectedError);
            SetFooterStatus(WizardStrings.FooterInstallFailed);
            _installLogSection.Expanded = true;
        }
        finally
        {
            SetBusy(false);
            RefreshInstallPage();
            UpdateNavigation();
        }
    }

    private async Task<bool> RunVerifyCoreAsync(WizardInput input, TextBox? logBox, string header)
    {
        var validation = WizardInputValidator.Validate(input);
        if (!validation.IsValid)
        {
            SetVerificationSummary(WizardStrings.InstallVerifyInputInvalid(validation.ErrorText));
            return false;
        }
        var normalized = input.Normalized();
        var call = CommandBuilder.BuildVerify(_paths, normalized);
        var process = CommandBuilder.ToPowerShellProcess(call);
        var result = await Task.Run(() => ProcessRunner.Run(process.FileName, process.Arguments, _paths.PackageRoot, 180000));
        var parsed = OutputParser.ParseVerifyOutput(result.StdOut, result.StdErr);
        if (!string.IsNullOrWhiteSpace(parsed.CertificateFingerprint))
            _lastCertificateFingerprint = parsed.CertificateFingerprint;
        var extra = BuildProcessExtraErrors(result, parsed, "verifica");
        var lines = new List<string> { WizardStrings.VerificationHeader(header, FormatCallArgumentsForDisplay(call)) };
        lines.AddRange(parsed.Lines);
        lines.AddRange(extra);
        if (logBox is not null)
            ShowLog(logBox, lines);
        SetVerificationSummary(BuildVerificationText(parsed, result, isVerify: true, extra));
        var ok = result.Started && !result.TimedOut && result.ExitCode == 0 && !parsed.HasProblems && parsed.VerificationCompleted;
        if (ok)
        {
            var meta = InstallMetadata.TryRead(SetupPaths.DataDirectory);
            if (meta is not null)
            {
                _metadata = meta;
                _installedInput ??= meta.ToWizardInput();
            }
            _installAttemptFailed = false;
            _lastInstallSucceeded = _installedInput is not null;
        }
        return ok;
    }

    private async Task RunInstallPageVerifyAsync()
    {
        if (_busy)
            return;
        var input = GetCurrentValidInputOrNull() ?? _metadata?.ToWizardInput();
        if (input is null)
        {
            WizardDialog.ShowMessage(this, WizardStrings.InstallVerifyTitle, WizardStrings.InstallVerifyNoConfig, WizardDialogKind.Warning);
            return;
        }
        SetBusy(true, WizardStrings.InstallRunningVerify);
        _installBanner.Set(BannerKind.Info, WizardStrings.InstallRunningVerify);
        try
        {
            var ok = await RunVerifyCoreAsync(input, _installLogBox, WizardStrings.VerifyExecutedPrefix);
            _installBanner.Set(ok ? BannerKind.Success : BannerKind.Error, ok ? WizardStrings.InstallVerifyOk : WizardStrings.InstallVerifyFailed);
            SetFooterStatus(ok ? WizardStrings.FooterVerifyOk : WizardStrings.FooterVerifyFailed);
            if (!ok)
                _installLogSection.Expanded = true;
            if (ok)
                _inspection = _probe.CollectInspection();
            UpdateServicePill();
            RefreshFingerprintPage();
            RefreshNextStepsPage();
        }
        catch (Exception ex)
        {
            var message = _tokenVault.Redact(ex.Message);
            ShowLog(_installLogBox, new[] { WizardStrings.VerifyExceptionLog(message) });
            _installBanner.Set(BannerKind.Error, WizardStrings.VerifyUnexpectedError);
            _installLogSection.Expanded = true;
        }
        finally
        {
            SetBusy(false);
            RefreshInstallPage();
            UpdateNavigation();
        }
    }

    private void RefreshFingerprintPage()
    {
        if (_fingerprintInfoLabel is null)
            return;
        _fingerprintBox.Text = string.Empty;
        _copyFingerprintButton.Enabled = false;
        _openPanelButtonFingerprint.Enabled = false;
        _refreshFingerprintButton.Enabled = !_busy;
        _fingerprintInfoLabel.ForeColor = WizardTheme.TextPrimary;
        _fingerprintInfoLabel.Text = WizardStrings.FingerprintWhyText;
        _fingerprintValidityLabel.ForeColor = WizardTheme.TextSecondary;
        _fingerprintValidityLabel.Text = string.Empty;
        _fingerprintStep1Row.Set(RowState.Info, WizardStrings.FingerprintStep1Title, WizardStrings.FingerprintStep1Detail);

        var metadata = _metadata;
        if (metadata is null)
        {
            _fingerprintValidityLabel.Text = WizardStrings.FingerprintNoMetadata;
            _fingerprintStep2Row.Set(RowState.Info, WizardStrings.FingerprintStep2Title, WizardStrings.FingerprintStep2Detail("http://<IP_PI>:8090"));
            _fingerprintStep3Row.Set(RowState.Info, WizardStrings.FingerprintStep3Title, WizardStrings.FingerprintStep3Detail("https://<IP_PC>:<porta>"));
            _fingerprintLegacyBox.Text = HomeCanvasInstructions.BuildLegacyCaCleanupText(null, null);
            _fingerprintLegacyBox.SelectionStart = 0;
            _fingerprintLegacyBox.ScrollToCaret();
            RelayoutPage(PageFingerprint);
            return;
        }

        if (SetupInputRules.IsPrivateIPv4(metadata.PanelIp))
            _openPanelButtonFingerprint.Enabled = !_busy;
        _openPanelButtonFingerprint.Text = WizardStrings.FingerprintOpenPanelPrefix + metadata.PanelIp + ":8090)";
        var editorUrl = HomeCanvasInstructions.BuildPanelEditorUrl(metadata.PanelIp);
        var widgetAddress = HomeCanvasInstructions.BuildWidgetAddress(metadata.ListenAddress, metadata.Port);
        _fingerprintStep2Row.Set(RowState.Info, WizardStrings.FingerprintStep2Title, WizardStrings.FingerprintStep2Detail(editorUrl));
        _fingerprintStep3Row.Set(RowState.Info, WizardStrings.FingerprintStep3Title, WizardStrings.FingerprintStep3Detail(widgetAddress));

        var fingerprint = CertificateFingerprint.Normalize(metadata.CertificateFingerprint)
            ?? CertificateFingerprint.Normalize(_lastCertificateFingerprint);
        var expires = string.IsNullOrWhiteSpace(metadata.ServerExpiresUtc) ? string.Empty : metadata.ServerExpiresUtc.Trim();
        if (fingerprint is null)
        {
            _fingerprintValidityLabel.ForeColor = WizardTheme.Warning;
            _fingerprintValidityLabel.Text = WizardStrings.FingerprintMissing;
        }
        else
        {
            _fingerprintBox.Text = fingerprint;
            _copyFingerprintButton.Enabled = !_busy;
            _fingerprintValidityLabel.ForeColor = WizardTheme.TextSecondary;
            _fingerprintValidityLabel.Text = expires.Length == 0
                ? WizardStrings.FingerprintValidityUnknown
                : metadata.ExternalCertificate
                    ? WizardStrings.FingerprintExternalValidity(expires)
                    : WizardStrings.FingerprintValidity(expires);
        }

        _fingerprintLegacyBox.Text = HomeCanvasInstructions.BuildLegacyCaCleanupText(metadata.PanelIp, metadata.PanelUser);
        _fingerprintLegacyBox.SelectionStart = 0;
        _fingerprintLegacyBox.ScrollToCaret();
        RelayoutPage(PageFingerprint);
    }

    private void RefreshNextStepsPage()
    {
        if (_nextAddressBox is null)
            return;
        var configured = _metadata?.ToWizardInput();
        var address = configured is not null ? HomeCanvasInstructions.BuildWidgetAddress(configured.ListenAddress, configured.Port) : string.Empty;
        _nextAddressBox.Text = address;
        _copyNextAddressButton.Enabled = !_busy && address.Length > 0;
        UpdateTokenPresentation(_nextTokenBox, _copyNextTokenButton, _nextTokenHintLabel);
        var fingerprint = CertificateFingerprint.Normalize(_metadata?.CertificateFingerprint)
            ?? CertificateFingerprint.Normalize(_lastCertificateFingerprint);
        _nextFingerprintBox.Text = fingerprint ?? string.Empty;
        _copyNextFingerprintButton.Enabled = !_busy && fingerprint is not null;

        var editorUrl = configured is not null ? HomeCanvasInstructions.BuildPanelEditorUrl(configured.PanelIp) : "http://<IP_PI>:8090";
        var widgetAddress = configured is not null ? HomeCanvasInstructions.BuildWidgetAddress(configured.ListenAddress, configured.Port) : "https://<IP_PC>:<porta>";
        if (_stepItems.Length >= 4)
        {
            _stepItems[1].Configure(StepImportance.Required, WizardStrings.BadgeRequired, WizardStrings.StepOpenTitle, WizardStrings.StepOpenDetail(editorUrl));
            _stepItems[3].Configure(StepImportance.Required, WizardStrings.BadgeRequired, WizardStrings.StepTileTitle, WizardStrings.StepTileDetail(widgetAddress));
        }
        UpdateStepsProgressLabel();

        if (configured is null)
        {
            _nextStepsBox.Text = WizardStrings.StepsNoMetadataSummary;
        }
        else
        {
            var devicePresent = _probe.IsPawnIoDevicePresent() || _inspection.PawnIoDevicePresent;
            var model = new SummaryModel(
                configured.ListenAddress,
                configured.Port,
                configured.PanelIp,
                configured.PanelUser,
                fingerprint,
                _metadata?.ExternalCertificate ?? false,
                _tokenVault.HasToken,
                devicePresent,
                _pawnIoInstallRadio.Checked && _pawnIoInstalledByWizard,
                _inspection.HostVersion);
            _nextStepsBox.Text = HomeCanvasInstructions.BuildNextStepsText(model);
            _nextStepsBox.SelectionStart = 0;
            _nextStepsBox.ScrollToCaret();
        }
        _finalVerifyBox.Text = _verificationSummaryText;
        _finalVerifyButton.Enabled = !_busy && configured is not null;
        _openPanelButtonNext.Enabled = !_busy && configured is not null;
        _copySummaryButton.Enabled = !_busy && configured is not null;
        _openPanelButtonSteps.Enabled = !_busy && configured is not null;
        _goMaintenanceButton.Enabled = !_busy;
        var openText = configured is not null
            ? WizardStrings.OpenHomeCanvas + " (http://" + configured.PanelIp + ":8090)"
            : WizardStrings.OpenHomeCanvas;
        _openPanelButtonNext.Text = openText;
        _openPanelButtonSteps.Text = openText;
        RelayoutPage(PageNext);
        RelayoutPage(PageSteps);
    }

    private void UpdateStepsProgressLabel()
    {
        if (_stepsProgressLabel is null || _stepItems.Length == 0)
            return;
        var done = _stepItems.Count(item => item.Checked);
        _stepsProgressLabel.Text = WizardStrings.StepsProgress(done, _stepItems.Length);
    }

    private void OnStepCheckedChanged(object? sender, EventArgs e)
    {
        UpdateStepsProgressLabel();
        RelayoutPage(PageSteps);
    }

    private async Task RunFinalPageVerifyAsync()
    {
        if (_busy)
            return;
        var input = _metadata?.ToWizardInput() ?? GetCurrentValidInputOrNull();
        if (input is null)
        {
            WizardDialog.ShowMessage(this, WizardStrings.NextVerifyTitleDialog, WizardStrings.NextNoConfig, WizardDialogKind.Warning);
            return;
        }
        SetBusy(true, WizardStrings.BusyFinalVerify);
        try
        {
            var ok = await RunVerifyCoreAsync(input, null, WizardStrings.VerifyExecutedPrefix);
            SetFooterStatus(ok ? WizardStrings.FooterFinalVerifyOk : WizardStrings.FooterFinalVerifyFailedDetail);
            _finalVerifyBox.Text = _verificationSummaryText;
            if (ok)
            {
                _inspection = _probe.CollectInspection();
                RefreshFingerprintPage();
            }
            UpdateServicePill();
        }
        catch (Exception ex)
        {
            var message = _tokenVault.Redact(ex.Message);
            SetVerificationSummary("ERRORE: verifica finale non riuscita: " + message);
            SetFooterStatus(WizardStrings.FooterFinalVerifyFailed);
        }
        finally
        {
            SetBusy(false);
            RefreshNextStepsPage();
            UpdateNavigation();
        }
    }

    private void RefreshMaintenancePage()
    {
        if (_maintInfoLabel is null)
            return;
        UpdateTokenPresentation(_maintTokenBox, _copyMaintTokenButton, _maintTokenHintLabel);
        if (_metadata is null)
        {
            _maintInfoLabel.ForeColor = WizardTheme.Error;
            _maintInfoLabel.Text = WizardStrings.MaintNotInstalled;
            foreach (var button in new[]
                     {
                         _maintVerifyButton, _maintRotateTokenButton, _maintRenewCertButton,
                         _maintRestartPawnIoButton, _maintGoToFingerprintButton, _maintUninstallButton,
                     })
            {
                button.Enabled = false;
            }
            _maintRemoveDataCheck.Enabled = false;
            RelayoutPage(PageMaintenance);
            return;
        }

        _maintInfoLabel.ForeColor = WizardTheme.TextSecondary;
        var maintFingerprint = CertificateFingerprint.Normalize(_metadata.CertificateFingerprint)
            ?? CertificateFingerprint.Normalize(_lastCertificateFingerprint);
        var trayInstalled = File.Exists(SetupPaths.InstalledTrayExe);
        _maintInfoLabel.Text = WizardStrings.MaintInfo(
            _metadata.ListenAddress,
            _metadata.Port,
            _metadata.PanelIp,
            _metadata.PanelUser,
            _metadata.ExternalCertificate,
            maintFingerprint,
            _inspection.ServiceState,
            trayInstalled);
        foreach (var button in new[]
                 {
                     _maintVerifyButton, _maintRotateTokenButton, _maintRenewCertButton,
                     _maintRestartPawnIoButton, _maintGoToFingerprintButton, _maintUninstallButton,
                 })
        {
            button.Enabled = !_busy;
        }
        _maintRemoveDataCheck.Enabled = !_busy;
        RelayoutPage(PageMaintenance);
    }

    private WizardInput? GetMaintenanceInput()
    {
        if (_metadata is not null)
            return _metadata.ToWizardInput();
        return GetCurrentValidInputOrNull();
    }

    private async Task RunMaintenanceVerifyAsync()
    {
        if (_busy)
            return;
        var input = GetMaintenanceInput();
        if (input is null)
        {
            WizardDialog.ShowMessage(this, WizardStrings.MainTitle, WizardStrings.MaintNoHost, WizardDialogKind.Warning);
            return;
        }
        SetBusy(true, WizardStrings.MaintVerifyRunning);
        _maintBanner.Set(BannerKind.Info, WizardStrings.MaintVerifyRunning);
        try
        {
            var ok = await RunVerifyCoreAsync(input, _maintLogBox, WizardStrings.VerifyExecutedPrefix);
            _maintBanner.Set(ok ? BannerKind.Success : BannerKind.Error, ok ? WizardStrings.MaintVerifyOk : WizardStrings.MaintVerifyFailed);
            SetFooterStatus(ok ? WizardStrings.FooterVerifyOk : WizardStrings.FooterVerifyFailed);
            if (ok)
                _inspection = _probe.CollectInspection();
            if (!ok)
                _maintLogSection.Expanded = true;
            UpdateServicePill();
            RefreshPrerequisitesForMaintenance();
        }
        finally
        {
            SetBusy(false);
            RefreshMaintenancePage();
            UpdateNavigation();
        }
    }

    private void RefreshPrerequisitesForMaintenance()
    {
        UpdatePrereqText();
        RefreshFingerprintPage();
        RefreshNextStepsPage();
    }

    private async Task RotateTokenAsync()
    {
        if (_busy)
            return;
        var exe = SetupPaths.InstalledHostExe;
        if (!File.Exists(exe))
        {
            WizardDialog.ShowMessage(this, WizardStrings.MainTitle, WizardStrings.MaintExecutableMissing(exe), WizardDialogKind.Warning);
            return;
        }
        if (!WizardDialog.Confirm(
                this,
                WizardStrings.MaintRotateTitle,
                WizardStrings.MaintRotateHeadline,
                WizardStrings.MaintRotateMessage,
                WizardStrings.MaintRotateConfirmLabel))
            return;

        SetBusy(true, WizardStrings.MaintRotateBusy);
        _maintBanner.Set(BannerKind.Info, WizardStrings.MaintRotateBusy);
        _maintLogBox.Text = string.Empty;
        try
        {
            var command = CommandBuilder.BuildRotateToken(exe);
            var result = await Task.Run(() => ProcessRunner.Run(command.FileName, command.Arguments, _paths.PackageRoot, 60000));
            var parsed = OutputParser.ParseRotateTokenOutput(result.StdOut, result.StdErr);
            var extra = new List<string>();
            if (!result.Started)
                extra.Add("ERRORE: avvio di HomeCanvasPcStats.exe non riuscito: " + result.StartError);
            if (result.TimedOut)
                extra.Add("ERRORE: rotazione token scaduta per timeout.");
            var ok = result.Started && !result.TimedOut && result.ExitCode == 0 && parsed.Token is not null;
            if (ok)
                _tokenVault.Set(parsed.Token);
            if (result.Started && !result.TimedOut && result.ExitCode != 0 && !parsed.HasProblems && extra.Count == 0)
                extra.Add($"ERRORE: --rotate-token terminato con codice {result.ExitCode}.");
            if (parsed.Errors.Any(e => e.Contains("Token non configurato", StringComparison.OrdinalIgnoreCase)))
                extra.Add(WizardStrings.RotateActionHint);
            ShowLog(_maintLogBox, new[] { WizardStrings.RotateExecuted }.Concat(parsed.Lines).Concat(extra));
            if (ok)
            {
                _maintBanner.Set(BannerKind.Success, WizardStrings.MaintRotateOk);
                SetFooterStatus(WizardStrings.FooterTokenRotated);
            }
            else
            {
                _maintBanner.Set(BannerKind.Error, WizardStrings.MaintRotateFailed);
                SetFooterStatus(WizardStrings.FooterTokenRotateFailed);
                _maintLogSection.Expanded = true;
            }
        }
        catch (Exception ex)
        {
            var message = _tokenVault.Redact(ex.Message);
            ShowLog(_maintLogBox, new[] { WizardStrings.RotateLog(message) });
            _maintBanner.Set(BannerKind.Error, WizardStrings.MaintRotateUnexpected);
            _maintLogSection.Expanded = true;
        }
        finally
        {
            SetBusy(false);
            RefreshMaintenancePage();
            UpdateNavigation();
        }
    }

    private async Task<(bool Ok, ParsedOperationOutput Parsed, ProcessResult Result)> RunMaintenanceInstallScriptAsync(PowerShellScriptCall call, string header)
    {
        var process = CommandBuilder.ToPowerShellProcess(call);
        var result = await Task.Run(() => ProcessRunner.Run(process.FileName, process.Arguments, _paths.PackageRoot, 600000));
        var parsed = OutputParser.ParseInstallOutput(result.StdOut, result.StdErr);
        if (!string.IsNullOrWhiteSpace(parsed.Token))
            _tokenVault.Set(parsed.Token);
        var extra = BuildProcessExtraErrors(result, parsed, "operazione");
        var lines = new List<string> { header + "host\\install.ps1 " + FormatCallArgumentsForDisplay(call) };
        lines.AddRange(parsed.Lines);
        lines.AddRange(extra);
        ShowLog(_maintLogBox, lines);
        SetVerificationSummary(BuildVerificationText(parsed, result, isVerify: false, extra));
        var ok = result.Started && !result.TimedOut && result.ExitCode == 0 && !parsed.HasProblems && parsed.Completed && parsed.VerificationCompleted;
        return (ok, parsed, result);
    }

    private async Task RenewServerCertificateAsync()
    {
        if (_busy)
            return;
        var input = GetMaintenanceInput();
        if (input is null)
        {
            WizardDialog.ShowMessage(this, WizardStrings.MainTitle, WizardStrings.MaintNoHost, WizardDialogKind.Warning);
            return;
        }
        if (!WizardDialog.Confirm(
                this,
                WizardStrings.MaintRenewTitle,
                WizardStrings.MaintRenewHeadline,
                WizardStrings.MaintRenewMessage,
                WizardStrings.MaintRenewConfirmLabel))
            return;

        SetBusy(true, WizardStrings.MaintRenewBusy);
        _maintBanner.Set(BannerKind.Info, WizardStrings.MaintRenewBusy);
        _maintLogBox.Text = string.Empty;
        try
        {
            var call = CommandBuilder.BuildRenewCertificate(_paths, input);
            var outcome = await RunMaintenanceInstallScriptAsync(call, WizardStrings.RenewExecutedPrefix);
            if (outcome.Ok)
            {
                _metadata = InstallMetadata.TryRead(SetupPaths.DataDirectory) ?? _metadata;
                if (!string.IsNullOrWhiteSpace(outcome.Parsed.CertificateFingerprint))
                    _lastCertificateFingerprint = outcome.Parsed.CertificateFingerprint;
                if (_metadata is not null && _metadata.HasCertificateFingerprint)
                    _lastCertificateFingerprint = _metadata.CertificateFingerprint;
                _installAttemptFailed = false;
                _inspection = _probe.CollectInspection();
                var fingerprintText = string.IsNullOrWhiteSpace(_lastCertificateFingerprint) ? "n/d" : _lastCertificateFingerprint;
                _maintBanner.Set(BannerKind.Success, WizardStrings.MaintRenewOkStatus(fingerprintText));
                SetFooterStatus(WizardStrings.FooterCertRenewed);
                RefreshFingerprintPage();
                RefreshNextStepsPage();
                UpdateServicePill();
                WizardDialog.ShowMessage(
                    this,
                    WizardStrings.MaintRenewOkTitle,
                    WizardStrings.MaintRenewOkMessage,
                    WizardDialogKind.Success,
                    headline: WizardStrings.MaintRenewOkHeadline,
                    details: WizardStrings.MaintRenewSuccessDetail(fingerprintText));
            }
            else
            {
                _maintBanner.Set(BannerKind.Error, WizardStrings.MaintRenewStatusFailed("Rinnovo certificato server", outcome.Result.ExitCode, outcome.Result.TimedOut));
                SetFooterStatus(WizardStrings.FooterCertRenewFailed);
                _maintLogSection.Expanded = true;
            }
        }
        catch (Exception ex)
        {
            ShowLog(_maintLogBox, new[] { WizardStrings.RenewLog(_tokenVault.Redact(ex.Message)) });
            _maintBanner.Set(BannerKind.Error, WizardStrings.MaintRenewUnexpected);
            _maintLogSection.Expanded = true;
        }
        finally
        {
            SetBusy(false);
            RefreshMaintenancePage();
            UpdateNavigation();
        }
    }

    private async Task RestartPawnIoAsync()
    {
        if (_busy)
            return;
        if (!_probe.IsPawnIoDevicePresent())
        {
            WizardDialog.ShowMessage(this, WizardStrings.MaintRestartTitle, WizardStrings.MaintRestartNoDeviceMessage, WizardDialogKind.Info);
            return;
        }
        if (!WizardDialog.Confirm(
                this,
                WizardStrings.MaintRestartConfirmTitle,
                WizardStrings.MaintRestartHeadline,
                WizardStrings.MaintRestartMessage,
                WizardStrings.MaintRestartConfirmLabel))
            return;

        SetBusy(true, WizardStrings.MaintRestartBusy);
        _maintBanner.Set(BannerKind.Info, WizardStrings.MaintRestartBusy);
        var log = new List<string>();
        try
        {
            var deviceCommand = CommandBuilder.BuildRestartPawnIoDevice();
            var deviceResult = await Task.Run(() => ProcessRunner.Run(deviceCommand.FileName, deviceCommand.Arguments, _paths.PackageRoot, 60000));
            log.Add("Esecuzione: pnputil /restart-device \"ROOT\\PAWNIO\\0000\"");
            log.AddRange(OutputParser.SplitLines(deviceResult.StdOut + "\n" + deviceResult.StdErr));
            if (!deviceResult.Started)
                log.Add("ERRORE: avvio pnputil non riuscito: " + deviceResult.StartError);
            if (deviceResult.TimedOut)
                log.Add("ERRORE: pnputil scaduto per timeout.");
            var deviceOk = deviceResult.Started && !deviceResult.TimedOut && deviceResult.ExitCode == 0;
            var serviceOk = false;
            if (deviceOk)
            {
                var serviceCommand = CommandBuilder.BuildRestartService();
                var serviceResult = await Task.Run(() => ProcessRunner.Run(serviceCommand.FileName, serviceCommand.Arguments, _paths.PackageRoot, 60000));
                log.Add("Esecuzione: Restart-Service -Name 'HomeCanvasPcStats' -ErrorAction Stop");
                log.AddRange(OutputParser.SplitLines(serviceResult.StdOut + "\n" + serviceResult.StdErr));
                if (!serviceResult.Started)
                    log.Add("ERRORE: avvio PowerShell non riuscito: " + serviceResult.StartError);
                serviceOk = serviceResult.Started && !serviceResult.TimedOut && serviceResult.ExitCode == 0;
            }
            ShowLog(_maintLogBox, log);
            if (deviceOk && serviceOk)
            {
                _maintBanner.Set(BannerKind.Success, WizardStrings.MaintRestartOk);
                SetFooterStatus(WizardStrings.FooterPawnIoRestarted);
            }
            else
            {
                _maintBanner.Set(BannerKind.Error, WizardStrings.MaintRestartFailed);
                SetFooterStatus(WizardStrings.FooterPawnIoRestartFailed);
                _maintLogSection.Expanded = true;
            }
            _inspection = _probe.CollectInspection();
            UpdateServicePill();
        }
        catch (Exception ex)
        {
            log.Add(WizardStrings.RestartLog(_tokenVault.Redact(ex.Message)));
            ShowLog(_maintLogBox, log);
            _maintBanner.Set(BannerKind.Error, WizardStrings.MaintRestartUnexpected);
            _maintLogSection.Expanded = true;
        }
        finally
        {
            SetBusy(false);
            RefreshMaintenancePage();
            UpdateNavigation();
        }
    }

    private async Task UninstallHostAsync()
    {
        if (_busy)
            return;
        var removeData = _maintRemoveDataCheck.Checked;
        if (!WizardDialog.Confirm(
                this,
                WizardStrings.MaintUninstallTitle,
                WizardStrings.MaintUninstallHeadline,
                WizardStrings.MaintUninstallConfirmMessage(removeData),
                WizardStrings.MaintUninstallConfirmLabel,
                destructive: true))
            return;
        if (removeData && !WizardDialog.Confirm(
                this,
                WizardStrings.MaintUninstallRemoveDataConfirmTitle,
                WizardStrings.MaintUninstallRemoveDataHeadline,
                WizardStrings.MaintUninstallRemoveDataMessage,
                WizardStrings.MaintUninstallRemoveDataConfirmLabel,
                destructive: true))
            return;

        SetBusy(true, WizardStrings.MaintUninstallBusy);
        _maintBanner.Set(BannerKind.Info, WizardStrings.MaintUninstallBusy);
        _maintLogBox.Text = string.Empty;
        try
        {
            var call = CommandBuilder.BuildUninstall(_paths, removeData);
            var process = CommandBuilder.ToPowerShellProcess(call);
            var result = await Task.Run(() => ProcessRunner.Run(process.FileName, process.Arguments, _paths.PackageRoot, 180000));
            var parsed = OutputParser.ParseUninstallOutput(result.StdOut, result.StdErr);
            var extra = BuildProcessExtraErrors(result, parsed, "disinstallazione");
            var lines = new List<string> { WizardStrings.UninstallExecuted(removeData) };
            lines.AddRange(parsed.Lines);
            lines.AddRange(extra);
            ShowLog(_maintLogBox, lines);
            var ok = result.Started && !result.TimedOut && result.ExitCode == 0 && !parsed.HasProblems;
            if (ok)
            {
                _tokenVault.Clear();
                _metadata = null;
                _installedInput = null;
                _lastInstallSucceeded = false;
                _installAttemptFailed = true;
                _lastCertificateFingerprint = string.Empty;
                _inspection = _probe.CollectInspection();
                _maintBanner.Set(BannerKind.Success, removeData ? WizardStrings.MaintUninstallOkRemoveData : WizardStrings.MaintUninstallOkKeepData);
                SetFooterStatus(WizardStrings.FooterUninstallCompleted);
                _installBanner.Clear();
                _installLogBox.Text = string.Empty;
                _maintRemoveDataCheck.Checked = false;
                SetVerificationSummary(WizardStrings.VerificationSummaryNone);
                UpdatePrereqText();
                RefreshInstallPage();
                RefreshFingerprintPage();
                RefreshNextStepsPage();
                RefreshMaintenancePage();
                UpdateServicePill();
                RelayoutPage(PageMaintenance);
            }
            else
            {
                _maintBanner.Set(BannerKind.Error, WizardStrings.MaintStatus("Disinstallazione", result.ExitCode, result.TimedOut));
                SetFooterStatus(WizardStrings.FooterUninstallFailed);
                _maintLogSection.Expanded = true;
            }
        }
        catch (Exception ex)
        {
            ShowLog(_maintLogBox, new[] { WizardStrings.UninstallLog(_tokenVault.Redact(ex.Message)) });
            _maintBanner.Set(BannerKind.Error, WizardStrings.MaintUninstallUnexpected);
            _maintLogSection.Expanded = true;
        }
        finally
        {
            SetBusy(false);
            RefreshMaintenancePage();
            UpdateNavigation();
        }
    }

    private void CopyTokenToClipboard()
    {
        try
        {
            if (!_tokenVault.TryCopyTo(Clipboard.SetText))
            {
                WizardDialog.ShowMessage(this, WizardStrings.TokenNoneTitle, WizardStrings.TokenNoneMessage + " " + WizardStrings.MaintTokenCopyAction, WizardDialogKind.Info);
                return;
            }
            SetFooterStatus(WizardStrings.InstallTokenCopied);
        }
        catch (Exception ex)
        {
            WizardDialog.ShowMessage(this, WizardStrings.TokenNoneTitle, WizardStrings.CopyTokenFailed(ex.Message), WizardDialogKind.Warning);
        }
    }

    private void CopyToClipboardAndReport(string text, string confirmation)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;
        try
        {
            Clipboard.SetText(text);
            SetFooterStatus(confirmation);
        }
        catch (Exception ex)
        {
            WizardDialog.ShowMessage(this, WizardStrings.ClipboardErrorTitle, WizardStrings.CopyFailed(ex.Message), WizardDialogKind.Warning);
        }
    }

    private void OpenUrlSafe(string url)
    {
        try
        {
            _probe.OpenUrl(url);
        }
        catch (Exception ex)
        {
            WizardDialog.ShowMessage(this, WizardStrings.BrowserErrorTitle, ex.Message, WizardDialogKind.Warning);
        }
    }

    private void OpenPanelEditorFromFingerprint() => OpenPanelEditorFromInput(_metadata?.ToWizardInput());

    private void OpenPanelEditorFromNext() => OpenPanelEditorFromInput(_metadata?.ToWizardInput());

    private void OpenPanelEditorFromInput(WizardInput? input)
    {
        if (input is null)
        {
            WizardDialog.ShowMessage(this, WizardStrings.OpenHomeCanvasTitle, WizardStrings.OpenHomeCanvasMessage, WizardDialogKind.Info);
            return;
        }
        OpenUrlSafe(HomeCanvasInstructions.BuildPanelEditorUrl(input.PanelIp));
    }

    private void SetFooterStatus(string text)
    {
        if (_footerStatusLabel is null)
            return;
        _footerStatusLabel.Text = text;
        _toolTip.SetToolTip(_footerStatusLabel, text);
        _footerStatusLabel.AccessibleDescription = text;
    }

    private void UpdateServicePill()
    {
        if (_servicePill is null)
            return;
        ServicePillState state;
        var service = _inspection?.ServiceState;
        if (string.Equals(service, "Running", StringComparison.OrdinalIgnoreCase))
            state = ServicePillState.Running;
        else if (string.Equals(service, "Stopped", StringComparison.OrdinalIgnoreCase))
            state = ServicePillState.Stopped;
        else if (!string.IsNullOrWhiteSpace(service))
            state = ServicePillState.Pending;
        else if (_metadata is null && (_inspection is null || !_inspection.HostInstalled))
            state = ServicePillState.NotInstalled;
        else
            state = ServicePillState.Unknown;
        _servicePill.SetState(state);
        LayoutShell();
    }

    private void RelayoutPage(int pageIndex)
    {
        if (pageIndex < 0 || pageIndex >= PageCount)
            return;
        _pages[pageIndex]?.Relayout();
    }

    private void SetBusy(bool busy, string? status = null)
    {
        _busy = busy;
        Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
        if (!string.IsNullOrWhiteSpace(status))
            SetFooterStatus(status);
        if (_installProgressBar is not null)
            _installProgressBar.Visible = busy && _currentPage == PageInstall;
        UpdateNavigation();
    }

    private async Task SafeAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            if (_busy)
                SetBusy(false);
            WizardDialog.ShowMessage(this, WizardStrings.UnexpectedErrorTitle, WizardStrings.UnexpectedWizardError(_tokenVault.Redact(ex.Message)), WizardDialogKind.Error);
            UpdateNavigation();
        }
    }

    private bool CanGoNext(int page)
    {
        return page switch
        {
            PageWelcome => _inspection.MissingRequiredFiles.Count == 0,
            PageConfig => _preflight is { CanProceed: true },
            PagePawnIo => CanProceedFromPawnIo(),
            PageInstall => CanProceedFromInstall(),
            PageFingerprint => true,
            PageNext => true,
            PageSteps => true,
            PageMaintenance => true,
            _ => false,
        };
    }

    private bool CanProceedFromInstall()
    {
        if (_busy)
            return false;
        return _metadata is not null && IsInstalledInputCurrent() && !_installAttemptFailed;
    }

    private void OnNextClicked()
    {
        if (_busy)
            return;
        if (_currentPage == PageMaintenance)
        {
            Close();
            return;
        }
        if (_currentPage + 1 < PageCount)
            ShowPage(_currentPage + 1);
    }

    private void UpdateHeader()
    {
        _headerTitleLabel.Text = WizardStrings.PageTitles[_currentPage];
        _headerSubtitleLabel.Text = WizardStrings.PageSubtitles[_currentPage];
        _stepper.CurrentIndex = _currentPage;
        LayoutShell();
    }

    private void ShowPage(int index)
    {
        if (_busy && index != _currentPage)
            return;
        if (index < 0 || index >= PageCount)
            return;
        _currentPage = index;
        for (var i = 0; i < PageCount; i++)
        {
            _pages[i].Visible = i == index;
            if (i == index)
                _pages[i].BringToFront();
        }
        UpdateHeader();
        RefreshCurrentPage();
        RelayoutPage(index);
        _pages[index].ScrollToTop();
        UpdateNavigation();
    }

    private void RefreshCurrentPage()
    {
        switch (_currentPage)
        {
            case PageWelcome:
                UpdatePrereqText();
                UpdateServicePill();
                break;
            case PageConfig:
                _networkSnapshot = _probe.GetNetworkSnapshot();
                UpdateListenComboItems(preserveCurrent: true);
                EvaluateConfig(probePort: true);
                UpdateServicePill();
                break;
            case PagePawnIo:
                UpdatePawnIoUi();
                UpdateServicePill();
                break;
            case PageInstall:
                RefreshInstallPage();
                UpdateServicePill();
                break;
            case PageFingerprint:
                RefreshFingerprintPage();
                UpdateServicePill();
                break;
            case PageNext:
            case PageSteps:
                RefreshNextStepsPage();
                UpdateServicePill();
                break;
            case PageMaintenance:
                _metadata = _metadata is null ? null : (InstallMetadata.TryRead(SetupPaths.DataDirectory) ?? _metadata);
                if (_metadata is not null && _metadata.HasCertificateFingerprint)
                    _lastCertificateFingerprint = _metadata.CertificateFingerprint;
                _inspection = _probe.CollectInspection();
                RefreshMaintenancePage();
                UpdateServicePill();
                break;
        }
    }

    private void UpdateNavigation()
    {
        if (_backButton is null || _nextButton is null)
            return;
        _backButton.Enabled = !_busy && _currentPage > PageWelcome;
        _nextButton.Text = _currentPage switch
        {
            PageNext => WizardStrings.NextStepsNextButton,
            PageSteps => WizardStrings.NextMaintenance,
            PageMaintenance => WizardStrings.Close,
            _ => WizardStrings.Next,
        };
        _nextButton.Kind = WizardButtonKind.Primary;
        _nextButton.Enabled = !_busy && CanGoNext(_currentPage);
        LayoutShell();
    }

    // Hook di test: simula uno scaling DPI/text scaling scalando i font e i fattori di spaziatura.
    internal void SetTestScale(float factor)
    {
        _testScaleOverride = factor;
        foreach (Control child in _rootPanel.Controls)
            ScaleFontTree(child, factor);
        LayoutShell();
        foreach (var page in _pages)
            page.Relayout();
    }

    private void ScaleFontTree(Control control, float factor)
    {
        var scaled = new Font(control.Font.FontFamily, control.Font.Size * factor, control.Font.Style, GraphicsUnit.Point);
        _testScaledFonts.Add(scaled);
        control.Font = scaled;
        foreach (Control child in control.Controls)
            ScaleFontTree(child, factor);
    }
}
