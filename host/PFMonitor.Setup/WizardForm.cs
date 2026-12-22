using System.Diagnostics;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using PFMonitor.Setup.Core;

namespace PFMonitor.Setup;

internal sealed class WizardForm : Form
{
    private const int PageWelcome = 0;
    private const int PageConfig = 1;
    private const int PagePawnIo = 2;
    private const int PageInstall = 3;
    private const int PageFingerprint = 4;
    private const int PageNext = 5;
    private const int PageMaintenance = 6;
    private const int PageCount = 7;
    private const int ContentWidth = 1060;

    private static readonly Color OkColor = Color.FromArgb(20, 110, 45);
    private static readonly Color ErrorColor = Color.FromArgb(170, 30, 30);
    private static readonly Color WarnColor = Color.FromArgb(150, 95, 0);
    private static readonly Color TextColor = Color.FromArgb(35, 35, 40);
    private static readonly Color PanelBack = Color.FromArgb(248, 249, 252);

    private readonly SetupPaths _paths;
    private readonly WindowsSystemProbe _probe;
    private readonly TokenVault _tokenVault = new();
    private readonly PawnIoDownloadService _pawnIoDownloadService = new();
    private readonly Font _titleFont = new("Segoe UI", 14F, FontStyle.Bold);
    private readonly Font _boldFont = new("Segoe UI", 9.5F, FontStyle.Bold);
    private readonly Font _monoFont = new("Consolas", 9F);

    private readonly Panel[] _pages = new Panel[PageCount];
    private readonly Label _pageTitleLabel = new();
    private readonly Label _footerStatusLabel = new();
    private readonly Button _backButton = new();
    private readonly Button _nextButton = new();
    private readonly Panel _contentHost = new();

    private TextBox _prereqBox = null!;
    private Button _refreshPrereqButton = null!;

    private TextBox _panelIpBox = null!;
    private ComboBox _listenCombo = null!;
    private TextBox _panelUserBox = null!;
    private NumericUpDown _portNumeric = null!;
    private CheckBox _generateTokenCheck = null!;
    private Label _tokenChoiceHintLabel = null!;
    private Label _networkSummaryLabel = null!;
    private Label _configErrorsLabel = null!;
    private Button _checkConfigButton = null!;

    private RadioButton _pawnIoInstallRadio = null!;
    private RadioButton _pawnIoSkippedRadio = null!;
    private Panel _pawnIoInstallPanel = null!;
    private Panel _pawnIoSkippedPanel = null!;
    private Button _downloadPawnIoButton = null!;
    private Label _pawnIoDownloadStatusLabel = null!;
    private TextBox _pawnIoPathBox = null!;
    private Button _browsePawnIoButton = null!;
    private Button _verifyPawnIoButton = null!;
    private Button _installPawnIoButton = null!;
    private Label _pawnIoVerifyLabel = null!;
    private Label _pawnIoInstallStatusLabel = null!;
    private Label _pawnIoDeviceStatusLabel = null!;
    private Label _pawnIoSkippedInfoLabel = null!;

    private Label _installSummaryLabel = null!;
    private Button _runInstallButton = null!;
    private Button _runVerifyButton = null!;
    private ProgressBar _installProgressBar = null!;
    private Label _installStatusLabel = null!;
    private TextBox _addressBox = null!;
    private Button _copyAddressButton = null!;
    private TextBox _tokenBox = null!;
    private Button _copyTokenButton = null!;
    private Label _tokenHintLabel = null!;
    private TextBox _verifyResultsBox = null!;
    private TextBox _installLogBox = null!;

    private Label _fingerprintInfoLabel = null!;
    private TextBox _fingerprintBox = null!;
    private Button _copyFingerprintButton = null!;
    private TextBox _fingerprintInstructionsBox = null!;
    private Button _openPanelButtonFingerprint = null!;
    private Button _refreshFingerprintButton = null!;

    private TextBox _nextAddressBox = null!;
    private Button _copyNextAddressButton = null!;
    private TextBox _nextTokenBox = null!;
    private Button _copyNextTokenButton = null!;
    private Label _nextTokenHintLabel = null!;
    private TextBox _nextFingerprintBox = null!;
    private Button _copyNextFingerprintButton = null!;
    private TextBox _nextStepsBox = null!;
    private Button _finalVerifyButton = null!;
    private Button _openPanelButtonNext = null!;
    private Button _copySummaryButton = null!;
    private Button _goMaintenanceButton = null!;
    private TextBox _finalVerifyBox = null!;

    private Label _maintInfoLabel = null!;
    private Button _maintVerifyButton = null!;
    private Button _maintRotateTokenButton = null!;
    private Button _maintRenewCertButton = null!;
    private Button _maintRestartPawnIoButton = null!;
    private Button _maintGoToFingerprintButton = null!;
    private Button _maintUninstallButton = null!;
    private CheckBox _maintRemoveDataCheck = null!;
    private TextBox _maintTokenBox = null!;
    private Button _copyMaintTokenButton = null!;
    private Label _maintTokenHintLabel = null!;
    private Label _maintStatusLabel = null!;
    private TextBox _maintLogBox = null!;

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
    private string _verificationSummaryText = "Nessuna verifica eseguita in questa sessione.";
    private bool _updatingConfig;
    private bool _busy;
    private int _currentPage = PageWelcome;

    public WizardForm(string packageRoot, bool startOnMaintenance = false)
    {
        _paths = new SetupPaths(packageRoot);
        _probe = new WindowsSystemProbe(_paths);

        Text = "PFMonitor Setup — Wizard installazione PC stats (0.1.0)";
        ClientSize = new Size(1120, 840);
        MinimumSize = new Size(1000, 700);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9.5F);
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = PanelBack;
        KeyPreview = false;

        BuildShell();

        _inspection = _probe.CollectInspection();
        _metadata = InstallMetadata.TryRead(SetupPaths.DataDirectory);
        _lastCertificateFingerprint = _metadata?.CertificateFingerprint ?? string.Empty;
        _networkSnapshot = _probe.GetNetworkSnapshot();

        BuildPages();
        InitializeFieldsFromInspectionAndMetadata();
        SetVerificationSummary(_verificationSummaryText);

        ShowPage(startOnMaintenance ? PageMaintenance : PageWelcome);
    }

    internal int CurrentPage => _currentPage;

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            DiscardDownloadedPawnIoFile();
            _titleFont.Dispose();
            _boldFont.Dispose();
            _monoFont.Dispose();
        }
        base.Dispose(disposing);
    }

    private void BuildShell()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = PanelBack,
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 82F));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62F));

        var header = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(30, 55, 88),
            Margin = new Padding(0),
        };
        _pageTitleLabel.AutoSize = false;
        _pageTitleLabel.Location = new Point(22, 10);
        _pageTitleLabel.Size = new Size(1070, 34);
        _pageTitleLabel.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        _pageTitleLabel.Font = _titleFont;
        _pageTitleLabel.ForeColor = Color.White;
        _pageTitleLabel.Text = "Benvenuto";
        header.Controls.Add(_pageTitleLabel);

        var subtitle = new Label
        {
            AutoSize = false,
            Location = new Point(24, 46),
            Size = new Size(1070, 26),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            ForeColor = Color.FromArgb(220, 230, 242),
            Text = "Installazione guidata dell'host Windows, certificato self-signed con impronta SHA-256 e scelta PawnIO. Nessun segreto viene scritto in log, file o riepiloghi.",
        };
        header.Controls.Add(subtitle);

        _contentHost.Dock = DockStyle.Fill;
        _contentHost.BackColor = PanelBack;
        _contentHost.Margin = new Padding(0);

        var footer = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(235, 238, 244),
            Margin = new Padding(0),
        };
        var footerLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Padding = new Padding(12, 8, 12, 8),
            BackColor = Color.Transparent,
        };
        footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130F));
        footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150F));
        footerLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        _backButton.Text = "< Indietro";
        _backButton.Dock = DockStyle.Fill;
        _backButton.Margin = new Padding(0, 0, 8, 0);
        _backButton.Click += (_, _) => ShowPage(_currentPage - 1);
        _footerStatusLabel.Dock = DockStyle.Fill;
        _footerStatusLabel.TextAlign = ContentAlignment.MiddleCenter;
        _footerStatusLabel.ForeColor = Color.FromArgb(70, 80, 95);
        _footerStatusLabel.AutoEllipsis = true;
        _nextButton.Text = "Avanti >";
        _nextButton.Dock = DockStyle.Fill;
        _nextButton.Margin = new Padding(8, 0, 0, 0);
        _nextButton.Click += (_, _) => OnNextClicked();

        footerLayout.Controls.Add(_backButton, 0, 0);
        footerLayout.Controls.Add(_footerStatusLabel, 1, 0);
        footerLayout.Controls.Add(_nextButton, 2, 0);
        footer.Controls.Add(footerLayout);

        root.Controls.Add(header, 0, 0);
        root.Controls.Add(_contentHost, 0, 1);
        root.Controls.Add(footer, 0, 2);
        Controls.Add(root);
        root.Size = ClientSize;
        root.PerformLayout();
        _contentHost.PerformLayout();
    }

    private Panel NewPage() => new()
    {
        BackColor = PanelBack,
        Size = new Size(1120, 696),
        AutoScroll = true,
        AutoScrollMinSize = new Size(1100, 696),
    };

    private void BuildPages()
    {
        _pages[PageWelcome] = BuildWelcomePage();
        _pages[PageConfig] = BuildConfigPage();
        _pages[PagePawnIo] = BuildPawnIoPage();
        _pages[PageInstall] = BuildInstallPage();
        _pages[PageFingerprint] = BuildFingerprintPage();
        _pages[PageNext] = BuildNextStepsPage();
        _pages[PageMaintenance] = BuildMaintenancePage();

        for (var i = 0; i < PageCount; i++)
        {
            _pages[i].Dock = DockStyle.Fill;
            _pages[i].Visible = false;
            _contentHost.Controls.Add(_pages[i]);
        }
    }

    private static T AddTo<T>(Panel page, T control, int x, int y, int w, int h, AnchorStyles anchor = AnchorStyles.Top | AnchorStyles.Left)
        where T : Control
    {
        control.Location = new Point(x, y);
        control.Size = new Size(w, h);
        control.Anchor = anchor;
        page.Controls.Add(control);
        return control;
    }

    private Label MakeLabel(string text, bool bold = false, int x = 0, int y = 0, int w = 100, int h = 20, AnchorStyles anchor = AnchorStyles.Top | AnchorStyles.Left)
    {
        var label = new Label
        {
            Text = text,
            AutoSize = false,
            UseMnemonic = false,
            ForeColor = TextColor,
            Font = bold ? _boldFont : Font,
        };
        return label;
    }

    private TextBox MakeReadOnlyBox(string text = "", bool multiline = false, bool mono = false, bool wordWrap = true)
    {
        var box = new TextBox
        {
            Text = text,
            ReadOnly = true,
            Multiline = multiline,
            WordWrap = wordWrap,
            BackColor = Color.White,
            ForeColor = TextColor,
        };
        if (multiline)
            box.ScrollBars = wordWrap ? ScrollBars.Vertical : ScrollBars.Both;
        if (mono)
            box.Font = _monoFont;
        return box;
    }

    private Panel BuildWelcomePage()
    {
        var page = NewPage();

        AddTo(page, MakeLabel("Benvenuto nel wizard di installazione del lato PC di HomeCanvas \"PC stats\"", true, 20, 10, ContentWidth, 24), 20, 10, ContentWidth, 24);
        var intro = MakeLabel(
            "Questo wizard accompagna l'installazione e la manutenzione del servizio Windows HomeCanvasPcStats, del certificato server self-signed, del firewall ristretto all'IP esatto del Raspberry Pi e del token, e mostra l'impronta SHA-256 del certificato da incollare nell'opzione Certificate fingerprint (SHA-256) del tile. " +
            "Riusa gli script già verificati del pacchetto (host\\install.ps1, Installer*.ps1, InstallerVerify.ps1, uninstall.ps1) senza allentare le regole di sicurezza; il widget non richiede alcuna CA installata sul Pi. La dashboard HomeCanvas resta lo strumento per installare e configurare il widget.",
            x: 20, y: 42, w: ContentWidth, h: 58);
        AddTo(page, intro, 20, 42, ContentWidth, 58);

        _prereqBox = MakeReadOnlyBox(multiline: true, mono: true);
        AddTo(page, _prereqBox, 20, 106, ContentWidth, 354, AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right);

        _refreshPrereqButton = new Button { Text = "Rileggi prerequisiti, rete e stato host" };
        AddTo(page, _refreshPrereqButton, 20, 470, 300, 32);
        _refreshPrereqButton.Click += (_, _) => RefreshPrerequisites();

        var hint = MakeLabel(
            "Percorso consigliato: 1) prerequisiti e rete privata con IP stabile; 2) configurazione (IP del Pi, IP del PC, porta, utente SSH per l'eventuale pulizia CA); 3) scelta esplicita PawnIO oppure continuare senza (cpu.temp n/d); " +
            "4) installazione/aggiornamento host con verifica; 5) impronta SHA-256 del certificato del PC pronta da copiare nel tile; 6) verifica finale e passi HomeCanvas; 7) manutenzione (verifica, rotazione token, rinnovo esplicito certificato, riavvio device PawnIO/servizio, disinstallazione).\n\n" +
            "Sicurezza: solo HTTPS con verifica TLS e pinning dell'impronta SHA-256 del certificato server (nessuna CA sul Pi), firewall ristretto all'IP esatto del Pi e profilo Private, nessuna apertura alla subnet, nessun port forwarding, servizio non amministratore NT SERVICE\\HomeCanvasPcStats, nessuna modifica a HVCI o blocklist driver. " +
            "Il wizard non include PawnIO nel pacchetto e non scarica nulla senza consenso: l'installer ufficiale 2.2.0 può essere scaricato dal wizard solo dopo un'azione e una conferma esplicita, oppure scelto manualmente; in ogni caso hash SHA-256, versione e firma Authenticode vengono verificati e l'esecuzione richiede una conferma separata (predefinita No).",
            x: 20, y: 512, w: ContentWidth, h: 174);
        hint.ForeColor = Color.FromArgb(65, 75, 90);
        AddTo(page, hint, 20, 512, ContentWidth, 174, AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right);
        return page;
    }

    private Panel BuildConfigPage()
    {
        var page = NewPage();

        AddTo(page, MakeLabel("Configurazione rete, IP e utente SSH", true, 20, 10, ContentWidth, 24), 20, 10, ContentWidth, 24);
        AddTo(page, MakeLabel("Indicare l'IP esatto del pannello (Pi) e l'IP privato del PC su cui il servizio ascolta. I campi sono validati con le stesse regole di install.ps1; il wizard non modifica il profilo di rete né il router.", false, 20, 40, ContentWidth, 34), 20, 40, ContentWidth, 34);

        AddTo(page, MakeLabel("IP del pannello (Raspberry Pi) *", true, 20, 84, 220, 20), 20, 84, 220, 20);
        _panelIpBox = new TextBox { MaxLength = 15, PlaceholderText = "es. 192.168.1.221" };
        AddTo(page, _panelIpBox, 20, 106, 230, 26);
        AddTo(page, MakeLabel("Solo IPv4 privato (10/8, 172.16/12 o 192.168/16). È l'unico IP autorizzato dal firewall del PC: mantenerlo stabile con prenotazione DHCP.", false, 270, 108, 790, 24), 270, 108, 790, 24);

        AddTo(page, MakeLabel("IP del PC (ascolto del servizio) *", true, 20, 144, 220, 20), 20, 144, 220, 20);
        _listenCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown, MaxLength = 15 };
        AddTo(page, _listenCombo, 20, 166, 230, 26);
        AddTo(page, MakeLabel("Selezionare tra gli IP privati attivi rilevati (o digitare quello corretto). Se il profilo di rete non è Private, il wizard indica il comando per correggerlo.", false, 270, 168, 790, 28), 270, 168, 790, 28);

        AddTo(page, MakeLabel("Utente SSH del Pi *", true, 20, 204, 220, 20), 20, 204, 220, 20);
        _panelUserBox = new TextBox { MaxLength = 64, Text = WizardInput.DefaultPanelUser };
        AddTo(page, _panelUserBox, 20, 226, 230, 26);
        AddTo(page, MakeLabel("Solo lettere, cifre, punto, trattino o underscore (predefinito pi). Usato solo nel comando manuale di pulizia di una vecchia CA sul Pi (non necessario per il widget).", false, 270, 228, 790, 24), 270, 228, 790, 24);

        AddTo(page, MakeLabel("Porta HTTPS *", true, 20, 264, 180, 20), 20, 264, 180, 20);
        _portNumeric = new NumericUpDown { Minimum = 1, Maximum = 65535, Value = WizardInput.DefaultPort, Width = 120 };
        AddTo(page, _portNumeric, 20, 286, 140, 26);
        AddTo(page, MakeLabel("Predefinita 8765. Se è occupata da un altro programma il wizard lo segnala: usare la stessa porta scelta nell'opzione Address del widget.", false, 270, 288, 790, 24), 270, 288, 790, 24);

        _generateTokenCheck = new CheckBox
        {
            Text = "Genera un nuovo token (mostrato una sola volta, mascherato, con pulsante di copia)",
            AutoSize = false,
            Location = new Point(20, 326),
            Size = new Size(ContentWidth, 26),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
        };
        page.Controls.Add(_generateTokenCheck);
        _tokenChoiceHintLabel = MakeLabel("", false, 34, 356, ContentWidth - 20, 38);
        _tokenChoiceHintLabel.ForeColor = Color.FromArgb(70, 80, 95);
        AddTo(page, _tokenChoiceHintLabel, 34, 356, ContentWidth - 20, 38, AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right);

        AddTo(page, MakeLabel("Rete e profili rilevati sul PC:", true, 20, 398, 400, 20), 20, 398, 400, 20);
        _networkSummaryLabel = MakeLabel("", false, 20, 420, ContentWidth, 58);
        _networkSummaryLabel.BorderStyle = BorderStyle.FixedSingle;
        _networkSummaryLabel.BackColor = Color.White;
        _networkSummaryLabel.Padding = new Padding(4);
        AddTo(page, _networkSummaryLabel, 20, 420, ContentWidth, 58, AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right);

        _checkConfigButton = new Button { Text = "Ricontrolla rete e porta" };
        AddTo(page, _checkConfigButton, 20, 488, 220, 32);
        _checkConfigButton.Click += (_, _) => RefreshNetworkAndEvaluate();

        _configErrorsLabel = MakeLabel("", false, 20, 528, ContentWidth, 162);
        _configErrorsLabel.ForeColor = ErrorColor;
        _configErrorsLabel.BorderStyle = BorderStyle.FixedSingle;
        _configErrorsLabel.BackColor = Color.White;
        _configErrorsLabel.Padding = new Padding(6);
        AddTo(page, _configErrorsLabel, 20, 528, ContentWidth, 162, AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right);

        _panelIpBox.TextChanged += OnConfigChanged;
        _listenCombo.TextChanged += OnConfigChanged;
        _listenCombo.SelectedIndexChanged += OnConfigChanged;
        _panelUserBox.TextChanged += OnConfigChanged;
        _portNumeric.ValueChanged += OnConfigChanged;
        _generateTokenCheck.CheckedChanged += OnConfigChanged;
        return page;
    }

    private Panel BuildPawnIoPage()
    {
        var page = NewPage();
        AddTo(page, MakeLabel("Scegliere come gestire la temperatura CPU (PawnIO)", true, 20, 10, ContentWidth, 24), 20, 10, ContentWidth, 24);
        AddTo(page, MakeLabel(
            "La temperatura CPU richiede il driver di terze parti PawnIO. La scelta è esplicita e non blocca il wizard: è possibile scaricarlo dal wizard solo con consenso esplicito oppure scegliere un installer già scaricato, verificarlo e installarlo dopo conferma separata; oppure continuare senza e accettare cpu.temp: n/d (codice cpu_temp_unavailable).",
            false, 20, 40, ContentWidth, 38), 20, 40, ContentWidth, 38);

        _pawnIoInstallRadio = new RadioButton
        {
            Text = "Installa PawnIO (per la temperatura CPU) — download o file locale, verifica obbligatoria e consenso esplicito",
            AutoSize = false,
            Location = new Point(20, 84),
            Size = new Size(ContentWidth, 24),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
        };
        _pawnIoInstallRadio.CheckedChanged += OnPawnIoChoiceChanged;
        page.Controls.Add(_pawnIoInstallRadio);

        _pawnIoInstallPanel = new Panel
        {
            Location = new Point(20, 112),
            Size = new Size(ContentWidth, 374),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
        };
        AddTo(_pawnIoInstallPanel, MakeLabel(PawnIoPolicy.BuildExplanationText(), false, 12, 8, ContentWidth - 48, 70), 12, 8, ContentWidth - 48, 70);

        var repoLink = new LinkLabel
        {
            Text = "Repository ufficiale PawnIO (GitHub)",
            AutoSize = true,
            Location = new Point(12, 80),
        };
        repoLink.LinkClicked += (_, _) => OpenUrlSafe(PawnIoPolicy.OfficialRepositoryUrl);
        _pawnIoInstallPanel.Controls.Add(repoLink);

        var wikiLink = new LinkLabel
        {
            Text = "Wiki LibreHardwareMonitor — PawnIO",
            AutoSize = true,
            Location = new Point(270, 80),
        };
        wikiLink.LinkClicked += (_, _) => OpenUrlSafe(PawnIoPolicy.OfficialWikiUrl);
        _pawnIoInstallPanel.Controls.Add(wikiLink);

        AddTo(_pawnIoInstallPanel, MakeLabel(PawnIoPolicy.BuildVerifiedDataText(), false, 12, 100, ContentWidth - 48, 54), 12, 100, ContentWidth - 48, 54);

        _downloadPawnIoButton = new Button { Text = "Scarica installer ufficiale 2.2.0..." };
        AddTo(_pawnIoInstallPanel, _downloadPawnIoButton, 12, 160, 300, 29);
        _downloadPawnIoButton.Click += (_, _) => _ = SafeAsync(DownloadPawnIoAsync);
        _pawnIoDownloadStatusLabel = MakeLabel("Download facoltativo: nessun download parte senza azione e conferma esplicita.", false, 324, 162, ContentWidth - 360, 32);
        _pawnIoDownloadStatusLabel.ForeColor = Color.FromArgb(70, 80, 95);
        AddTo(_pawnIoInstallPanel, _pawnIoDownloadStatusLabel, 324, 162, ContentWidth - 360, 32);

        AddTo(_pawnIoInstallPanel, MakeLabel("Oppure selezionare un installer PawnIO_setup.exe 2.2.0 già scaricato dalla fonte ufficiale:", false, 12, 194, ContentWidth - 48, 18), 12, 194, ContentWidth - 48, 18);
        _pawnIoPathBox = MakeReadOnlyBox();
        AddTo(_pawnIoInstallPanel, _pawnIoPathBox, 12, 216, 790, 26);
        _browsePawnIoButton = new Button { Text = "Sfoglia..." };
        AddTo(_pawnIoInstallPanel, _browsePawnIoButton, 810, 214, 90, 29);
        _browsePawnIoButton.Click += (_, _) => BrowsePawnIo();
        _verifyPawnIoButton = new Button { Text = "Verifica artefatto" };
        AddTo(_pawnIoInstallPanel, _verifyPawnIoButton, 908, 214, 120, 29);
        _verifyPawnIoButton.Click += (_, _) => _ = SafeAsync(VerifyPawnIoAsync);

        _pawnIoVerifyLabel = MakeLabel("Scaricare l'installer ufficiale PawnIO_setup.exe 2.2.0 con 'Scarica installer ufficiale 2.2.0...' (solo dopo consenso esplicito) oppure selezionare un file già scaricato dalla fonte ufficiale e premere 'Verifica artefatto'. Il download non parte e il file non viene eseguito senza conferma.", false, 12, 248, ContentWidth - 48, 78);
        _pawnIoVerifyLabel.BorderStyle = BorderStyle.FixedSingle;
        _pawnIoVerifyLabel.Padding = new Padding(5);
        _pawnIoVerifyLabel.BackColor = Color.FromArgb(248, 248, 250);
        AddTo(_pawnIoInstallPanel, _pawnIoVerifyLabel, 12, 248, ContentWidth - 48, 78);

        _installPawnIoButton = new Button { Text = "Installa PawnIO (con conferma)..." };
        AddTo(_pawnIoInstallPanel, _installPawnIoButton, 12, 332, 260, 30);
        _installPawnIoButton.Click += (_, _) => _ = SafeAsync(InstallPawnIoAsync);
        _pawnIoInstallStatusLabel = MakeLabel("Nessuna installazione PawnIO eseguita dal wizard.", false, 284, 334, ContentWidth - 310, 30);
        AddTo(_pawnIoInstallPanel, _pawnIoInstallStatusLabel, 284, 334, ContentWidth - 310, 30);
        page.Controls.Add(_pawnIoInstallPanel);

        _pawnIoSkippedRadio = new RadioButton
        {
            Text = "Continua senza PawnIO (cpu.temp resterà n/d con cpu_temp_unavailable finché non verrà installato)",
            AutoSize = false,
            Location = new Point(20, 494),
            Size = new Size(ContentWidth, 24),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            Checked = true,
        };
        _pawnIoSkippedRadio.CheckedChanged += OnPawnIoChoiceChanged;
        page.Controls.Add(_pawnIoSkippedRadio);

        _pawnIoSkippedPanel = new Panel
        {
            Location = new Point(34, 520),
            Size = new Size(ContentWidth - 14, 102),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
        };
        _pawnIoSkippedInfoLabel = MakeLabel(PawnIoPolicy.BuildWithoutPawnIoText(), false, 10, 6, ContentWidth - 50, 90);
        AddTo(_pawnIoSkippedPanel, _pawnIoSkippedInfoLabel, 10, 6, ContentWidth - 50, 90);
        page.Controls.Add(_pawnIoSkippedPanel);

        _pawnIoDeviceStatusLabel = MakeLabel("", false, 20, 628, ContentWidth, 68);
        _pawnIoDeviceStatusLabel.BorderStyle = BorderStyle.FixedSingle;
        _pawnIoDeviceStatusLabel.BackColor = Color.FromArgb(248, 248, 250);
        _pawnIoDeviceStatusLabel.Padding = new Padding(6);
        AddTo(page, _pawnIoDeviceStatusLabel, 20, 628, ContentWidth, 68, AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right);
        return page;
    }

    private Panel BuildInstallPage()
    {
        var page = NewPage();
        AddTo(page, MakeLabel("Installa o aggiorna l'host Windows (servizio, firewall, certificato self-signed, token)", true, 20, 10, ContentWidth, 24), 20, 10, ContentWidth, 24);

        _installSummaryLabel = MakeLabel("", false, 20, 40, ContentWidth, 66);
        _installSummaryLabel.BorderStyle = BorderStyle.FixedSingle;
        _installSummaryLabel.BackColor = Color.White;
        _installSummaryLabel.Padding = new Padding(6);
        AddTo(page, _installSummaryLabel, 20, 40, ContentWidth, 66, AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right);

        _runInstallButton = new Button { Text = "Installa / aggiorna host" };
        AddTo(page, _runInstallButton, 20, 116, 260, 34);
        _runInstallButton.Click += (_, _) => _ = SafeAsync(RunHostInstallAsync);
        _runVerifyButton = new Button { Text = "Esegui verifica (-Verify)" };
        AddTo(page, _runVerifyButton, 292, 116, 220, 34);
        _runVerifyButton.Click += (_, _) => _ = SafeAsync(RunInstallPageVerifyAsync);

        _installProgressBar = new ProgressBar
        {
            Location = new Point(20, 160),
            Size = new Size(ContentWidth, 14),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            Style = ProgressBarStyle.Marquee,
            MarqueeAnimationSpeed = 30,
            Visible = false,
        };
        page.Controls.Add(_installProgressBar);

        _installStatusLabel = MakeLabel("", false, 20, 180, ContentWidth, 24);
        AddTo(page, _installStatusLabel, 20, 180, ContentWidth, 24, AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right);

        AddTo(page, MakeLabel("Address widget:", true, 20, 214, 150, 22), 20, 214, 150, 22);
        _addressBox = MakeReadOnlyBox();
        AddTo(page, _addressBox, 172, 212, 450, 26);
        _copyAddressButton = new Button { Text = "Copia Address" };
        AddTo(page, _copyAddressButton, 634, 210, 130, 29);
        _copyAddressButton.Click += (_, _) => CopyToClipboardAndReport(_addressBox.Text, "Address copiato negli appunti.");

        AddTo(page, MakeLabel("Token (mascherato):", true, 20, 250, 150, 22), 20, 250, 150, 22);
        _tokenBox = MakeReadOnlyBox();
        _tokenBox.MaxLength = 64;
        _tokenBox.ShortcutsEnabled = false;
        AddTo(page, _tokenBox, 172, 248, 450, 26);
        _copyTokenButton = new Button { Text = "Copia token" };
        AddTo(page, _copyTokenButton, 634, 246, 130, 29);
        _copyTokenButton.Click += (_, _) => CopyTokenToClipboard();
        _tokenHintLabel = MakeLabel("", false, 172, 276, 888, 22);
        _tokenHintLabel.ForeColor = Color.FromArgb(70, 80, 95);
        AddTo(page, _tokenHintLabel, 172, 276, 888, 22, AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right);

        AddTo(page, MakeLabel("Verifica post-installazione (leggibile):", true, 20, 304, 400, 20), 20, 304, 400, 20);
        _verifyResultsBox = MakeReadOnlyBox(multiline: true, mono: true);
        AddTo(page, _verifyResultsBox, 20, 324, ContentWidth, 100, AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right);

        AddTo(page, MakeLabel("Output sanitizzato (il token non viene mai mostrato in questo riquadro):", true, 20, 430, 700, 20), 20, 430, 700, 20);
        _installLogBox = MakeReadOnlyBox(multiline: true, mono: true);
        AddTo(page, _installLogBox, 20, 450, ContentWidth, 236, AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right);
        return page;
    }

    private Panel BuildFingerprintPage()
    {
        var page = NewPage();
        AddTo(page, MakeLabel("Impronta SHA-256 del certificato server del PC", true, 20, 10, ContentWidth, 24), 20, 10, ContentWidth, 24);

        _fingerprintInfoLabel = MakeLabel("", false, 20, 38, ContentWidth, 148);
        _fingerprintInfoLabel.ForeColor = Color.FromArgb(55, 65, 80);
        AddTo(page, _fingerprintInfoLabel, 20, 38, ContentWidth, 148, AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right);

        AddTo(page, MakeLabel("Certificate fingerprint (SHA-256):", true, 20, 192, 300, 20), 20, 192, 300, 20);
        _fingerprintBox = MakeReadOnlyBox(mono: true);
        AddTo(page, _fingerprintBox, 20, 212, 760, 26);
        _copyFingerprintButton = new Button { Text = "Copia impronta", Enabled = false };
        AddTo(page, _copyFingerprintButton, 790, 210, 140, 29);
        _copyFingerprintButton.Click += (_, _) => CopyToClipboardAndReport(_fingerprintBox.Text, "Impronta SHA-256 del certificato copiata negli appunti: incollarla nell'opzione Certificate fingerprint (SHA-256) del tile.");
        _refreshFingerprintButton = new Button { Text = "Aggiorna" };
        AddTo(page, _refreshFingerprintButton, 940, 210, 120, 29);
        _refreshFingerprintButton.Click += (_, _) =>
        {
            _metadata = InstallMetadata.TryRead(SetupPaths.DataDirectory) ?? _metadata;
            if (_metadata is not null && _metadata.HasCertificateFingerprint)
                _lastCertificateFingerprint = _metadata.CertificateFingerprint;
            RefreshFingerprintPage();
            UpdateNavigation();
        };

        AddTo(page, MakeLabel("Istruzioni per il tile HomeCanvas e pulizia di una CA installata in precedenza sul Pi:", true, 20, 248, 700, 20), 20, 248, 700, 20);
        _fingerprintInstructionsBox = MakeReadOnlyBox(multiline: true, mono: true);
        AddTo(page, _fingerprintInstructionsBox, 20, 268, ContentWidth, 232, AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right);

        _openPanelButtonFingerprint = new Button { Text = "Apri HomeCanvas nel browser", Enabled = false };
        AddTo(page, _openPanelButtonFingerprint, 20, 512, 300, 32);
        _openPanelButtonFingerprint.Click += (_, _) => OpenPanelEditorFromFingerprint();
        return page;
    }

    private Panel BuildNextStepsPage()
    {
        var page = NewPage();
        AddTo(page, MakeLabel("Verifica finale, riepilogo e configurazione del widget in HomeCanvas", true, 20, 10, ContentWidth, 24), 20, 10, ContentWidth, 24);

        AddTo(page, MakeLabel("Address widget:", true, 20, 44, 150, 22), 20, 44, 150, 22);
        _nextAddressBox = MakeReadOnlyBox();
        AddTo(page, _nextAddressBox, 172, 42, 450, 26);
        _copyNextAddressButton = new Button { Text = "Copia Address" };
        AddTo(page, _copyNextAddressButton, 634, 40, 130, 29);
        _copyNextAddressButton.Click += (_, _) => CopyToClipboardAndReport(_nextAddressBox.Text, "Address copiato negli appunti.");

        AddTo(page, MakeLabel("Token (mascherato):", true, 20, 82, 150, 22), 20, 82, 150, 22);
        _nextTokenBox = MakeReadOnlyBox();
        _nextTokenBox.MaxLength = 64;
        _nextTokenBox.ShortcutsEnabled = false;
        AddTo(page, _nextTokenBox, 172, 80, 450, 26);
        _copyNextTokenButton = new Button { Text = "Copia token" };
        AddTo(page, _copyNextTokenButton, 634, 78, 130, 29);
        _copyNextTokenButton.Click += (_, _) => CopyTokenToClipboard();
        _nextTokenHintLabel = MakeLabel("", false, 172, 110, 888, 22);
        _nextTokenHintLabel.ForeColor = Color.FromArgb(70, 80, 95);
        AddTo(page, _nextTokenHintLabel, 172, 110, 888, 22, AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right);

        AddTo(page, MakeLabel("Certificate fingerprint (SHA-256):", true, 20, 142, 280, 22), 20, 142, 280, 22);
        _nextFingerprintBox = MakeReadOnlyBox(mono: true);
        AddTo(page, _nextFingerprintBox, 302, 140, 320, 26);
        _copyNextFingerprintButton = new Button { Text = "Copia impronta" };
        AddTo(page, _copyNextFingerprintButton, 634, 138, 140, 29);
        _copyNextFingerprintButton.Click += (_, _) => CopyToClipboardAndReport(_nextFingerprintBox.Text, "Impronta SHA-256 copiata negli appunti: incollarla nell'opzione Certificate fingerprint (SHA-256) del tile.");

        _nextStepsBox = MakeReadOnlyBox(multiline: true);
        AddTo(page, _nextStepsBox, 20, 172, ContentWidth, 350, AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right);

        _finalVerifyButton = new Button { Text = "Esegui verifica (-Verify)" };
        AddTo(page, _finalVerifyButton, 20, 528, 220, 32);
        _finalVerifyButton.Click += (_, _) => _ = SafeAsync(RunFinalPageVerifyAsync);
        _openPanelButtonNext = new Button { Text = "Apri HomeCanvas nel browser" };
        AddTo(page, _openPanelButtonNext, 250, 528, 260, 32);
        _openPanelButtonNext.Click += (_, _) => OpenPanelEditorFromNext();
        _copySummaryButton = new Button { Text = "Copia riepilogo (senza token)" };
        AddTo(page, _copySummaryButton, 520, 528, 250, 32);
        _copySummaryButton.Click += (_, _) => CopyToClipboardAndReport(_nextStepsBox.Text, "Riepilogo copiato negli appunti (senza token).");
        _goMaintenanceButton = new Button { Text = "Manutenzione..." };
        AddTo(page, _goMaintenanceButton, 780, 528, 280, 32);
        _goMaintenanceButton.Click += (_, _) => ShowPage(PageMaintenance);

        AddTo(page, MakeLabel("Esito verifica finale:", true, 20, 566, 400, 18), 20, 566, 400, 18);
        _finalVerifyBox = MakeReadOnlyBox(multiline: true, mono: true);
        AddTo(page, _finalVerifyBox, 20, 586, ContentWidth, 96, AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right);
        return page;
    }

    private Panel BuildMaintenancePage()
    {
        var page = NewPage();
        AddTo(page, MakeLabel("Manutenzione dell'host (riusa install.ps1, uninstall.ps1 e --rotate-token)", true, 20, 10, ContentWidth, 24), 20, 10, ContentWidth, 24);

        _maintInfoLabel = MakeLabel("", false, 20, 40, ContentWidth, 48);
        AddTo(page, _maintInfoLabel, 20, 40, ContentWidth, 48, AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right);

        _maintVerifyButton = new Button { Text = "Verifica (-Verify)" };
        AddTo(page, _maintVerifyButton, 20, 96, 240, 34);
        _maintVerifyButton.Click += (_, _) => _ = SafeAsync(RunMaintenanceVerifyAsync);
        _maintRotateTokenButton = new Button { Text = "Ruota token (--rotate-token)" };
        AddTo(page, _maintRotateTokenButton, 270, 96, 250, 34);
        _maintRotateTokenButton.Click += (_, _) => _ = SafeAsync(RotateTokenAsync);
        _maintRenewCertButton = new Button { Text = "Rinnova certificato server" };
        AddTo(page, _maintRenewCertButton, 530, 96, 260, 34);
        _maintRenewCertButton.Click += (_, _) => _ = SafeAsync(RenewServerCertificateAsync);

        _maintRestartPawnIoButton = new Button { Text = "Riavvia device PawnIO e servizio" };
        AddTo(page, _maintRestartPawnIoButton, 20, 140, 300, 34);
        _maintRestartPawnIoButton.Click += (_, _) => _ = SafeAsync(RestartPawnIoAsync);
        _maintGoToFingerprintButton = new Button { Text = "Vai all'impronta del certificato" };
        AddTo(page, _maintGoToFingerprintButton, 330, 140, 280, 34);
        _maintGoToFingerprintButton.Click += (_, _) => ShowPage(PageFingerprint);
        _maintUninstallButton = new Button { Text = "Disinstalla host (uninstall.ps1)..." };
        AddTo(page, _maintUninstallButton, 620, 140, 280, 34);
        _maintUninstallButton.Click += (_, _) => _ = SafeAsync(UninstallHostAsync);

        _maintRemoveDataCheck = new CheckBox
        {
            Text = "Rimuovi anche tutti i dati con -RemoveData (irreversibile: elimina certificato server, chiave privata, configurazione e token; PawnIO non viene disinstallato)",
            AutoSize = false,
            Location = new Point(20, 184),
            Size = new Size(ContentWidth, 24),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
        };
        page.Controls.Add(_maintRemoveDataCheck);

        AddTo(page, MakeLabel("Token corrente (mascherato):", true, 20, 220, 150, 22), 20, 220, 150, 22);
        _maintTokenBox = MakeReadOnlyBox();
        _maintTokenBox.MaxLength = 64;
        _maintTokenBox.ShortcutsEnabled = false;
        AddTo(page, _maintTokenBox, 172, 218, 450, 26);
        _copyMaintTokenButton = new Button { Text = "Copia token" };
        AddTo(page, _copyMaintTokenButton, 634, 216, 130, 29);
        _copyMaintTokenButton.Click += (_, _) => CopyTokenToClipboard();
        _maintTokenHintLabel = MakeLabel("", false, 172, 246, 888, 22);
        _maintTokenHintLabel.ForeColor = Color.FromArgb(70, 80, 95);
        AddTo(page, _maintTokenHintLabel, 172, 246, 888, 22, AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right);

        _maintStatusLabel = MakeLabel("", false, 20, 272, ContentWidth, 24);
        AddTo(page, _maintStatusLabel, 20, 272, ContentWidth, 24, AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right);

        _maintLogBox = MakeReadOnlyBox(multiline: true, mono: true);
        AddTo(page, _maintLogBox, 20, 300, ContentWidth, 386, AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right);
        return page;
    }

    private void InitializeFieldsFromInspectionAndMetadata()
    {
        _updatingConfig = true;
        try
        {
            _panelIpBox.Text = _metadata?.PanelIp ?? string.Empty;
            _panelUserBox.Text = _metadata?.PanelUser ?? WizardInput.DefaultPanelUser;
            var port = _metadata?.Port ?? WizardInput.DefaultPort;
            if (port < _portNumeric.Minimum) port = (int)_portNumeric.Minimum;
            if (port > _portNumeric.Maximum) port = (int)_portNumeric.Maximum;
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
            _tokenChoiceHintLabel.Text = "Verrà generato un nuovo token casuale (32 byte): mostrato una sola volta, mascherato, con pulsante di copia; nessuna scrittura in log, file o riepiloghi. Se esiste già un token, il precedente viene invalidato subito.";
            _tokenChoiceHintLabel.ForeColor = Color.FromArgb(70, 80, 95);
        }
        else if (SetupPaths.HasExistingTokenFile())
        {
            _tokenChoiceHintLabel.Text = "Token esistente conservato e non ristampato: il widget continua a usare quello configurato. Per un nuovo token selezionare la casella oppure usare Manutenzione → Ruota token.";
            _tokenChoiceHintLabel.ForeColor = Color.FromArgb(70, 80, 95);
        }
        else
        {
            _tokenChoiceHintLabel.Text = "Nessun token verrà configurato: l'API richiederà solo HTTPS e firewall ristretto all'IP del Pi. Il token è opzionale ma consigliato come difesa aggiuntiva.";
            _tokenChoiceHintLabel.ForeColor = WarnColor;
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
    }

    private void UpdateNetworkSummaryLabel()
    {
        var candidates = GetPrivateCandidates();
        var lines = new List<string>();
        if (candidates.Count == 0)
        {
            lines.Add("Nessun indirizzo IPv4 privato attivo rilevato (10/8, 172.16/12 o 192.168/16).");
        }
        else
        {
            foreach (var address in _networkSnapshot.Addresses.Where(a => SetupInputRules.IsPrivateIPv4(a.IpAddress)))
            {
                lines.Add($"- {address.IpAddress} — {address.InterfaceAlias} (interfaccia {address.InterfaceIndex}), profilo {address.NetworkCategory}, {(address.AdapterUp ? "attiva" : "non attiva")}");
            }
            if (candidates.Count > 1)
                lines.Add("Più indirizzi privati attivi: selezionare sopra l'IP del PC sulla stessa rete del pannello.");
        }
        _networkSummaryLabel.Text = string.Join(Environment.NewLine, lines);
    }

    private void UpdateConfigFeedback()
    {
        if (_preflight is null)
            return;
        var warnings = _preflight.Warnings.Count > 0
            ? "AVVISI:" + Environment.NewLine + "- " + string.Join(Environment.NewLine + "- ", _preflight.Warnings) + Environment.NewLine
            : string.Empty;
        if (_preflight.CanProceed)
        {
            _configErrorsLabel.ForeColor = OkColor;
            _configErrorsLabel.Text = "Configurazione valida: il wizard può procedere con la scelta PawnIO e l'installazione." +
                                      (warnings.Length > 0 ? Environment.NewLine + warnings : string.Empty);
        }
        else
        {
            _configErrorsLabel.ForeColor = ErrorColor;
            _configErrorsLabel.Text = "Configurazione da correggere:" + Environment.NewLine + "- " +
                                      string.Join(Environment.NewLine + "- ", _preflight.Errors) +
                                      (warnings.Length > 0 ? Environment.NewLine + warnings : string.Empty);
        }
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
        _footerStatusLabel.Text = "Rete, porta e prerequisiti riletti.";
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
        _footerStatusLabel.Text = "Prerequisiti riletti.";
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
            builder.AppendLine($"     Versione: {(_inspection.HostVersion ?? "n/d")}; SHA-256: {(_inspection.HostSha256 ?? "n/d")}");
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
    }

    private void OnPawnIoChoiceChanged(object? sender, EventArgs e)
    {
        if (_updatingConfig)
            return;
        UpdatePawnIoUi();
        UpdateNavigation();
    }

    private void UpdatePawnIoUi()
    {
        if (_pawnIoInstallPanel is null)
            return;
        var installChosen = _pawnIoInstallRadio.Checked;
        var skippedChosen = _pawnIoSkippedRadio.Checked;
        _pawnIoInstallPanel.Enabled = installChosen;
        _pawnIoSkippedPanel.Enabled = skippedChosen;
        _downloadPawnIoButton.Enabled = installChosen && !_busy;
        _browsePawnIoButton.Enabled = installChosen && !_busy;
        _verifyPawnIoButton.Enabled = installChosen && !_busy && !string.IsNullOrWhiteSpace(_pawnIoPathBox.Text);
        _installPawnIoButton.Enabled = installChosen && !_busy && _pawnIoValidation?.IsValid == true && !_pawnIoInstalledByWizard;

        var devicePresent = _probe.IsPawnIoDevicePresent();
        if (devicePresent != _inspection.PawnIoDevicePresent)
            _inspection = _inspection with { PawnIoDevicePresent = devicePresent };

        _pawnIoSkippedInfoLabel.Text = PawnIoPolicy.BuildWithoutPawnIoText() +
            (devicePresent
                ? Environment.NewLine + Environment.NewLine + "Device PawnIO già rilevato su questo PC: scegliendo questa opzione non viene installato nulla; install.ps1 applicherà/verificherà comunque l'ACL ristretta al service account."
                : string.Empty);

        _pawnIoDeviceStatusLabel.Text = devicePresent
            ? "Device PawnIO (ROOT\\PAWNIO\\0000) rilevato su questo PC. L'ACL viene applicata/verificata da install.ps1 (solo SYSTEM, Administrators e NT SERVICE\\HomeCanvasPcStats); se dopo l'installazione cpu.temp resta n/d, in Manutenzione è disponibile il riavvio di device e servizio oppure riavviare il PC. HVCI e blocklist driver non vengono modificati."
            : "Device PawnIO (ROOT\\PAWNIO\\0000) non rilevato. Senza PawnIO il widget mostra CPU %, GPU % e temperatura GPU, mentre cpu.temp resta n/d con cpu_temp_unavailable: non è un errore bloccante. PawnIO non viene scaricato né installato automaticamente.";

        if (_pawnIoValidation is not null)
        {
            if (_pawnIoValidation.IsValid)
            {
                _pawnIoVerifyLabel.ForeColor = OkColor;
                _pawnIoVerifyLabel.Text = _pawnIoValidation.Summary + Environment.NewLine + "Pronto per l'installazione: verrà chiesta conferma esplicita prima di eseguire l'installer.";
            }
            else
            {
                _pawnIoVerifyLabel.ForeColor = ErrorColor;
                _pawnIoVerifyLabel.Text = "Verifica non riuscita: il file NON verrà eseguito." + Environment.NewLine + "- " + string.Join(Environment.NewLine + "- ", _pawnIoValidation.Problems);
            }
        }
        else if (!string.IsNullOrWhiteSpace(_pawnIoNoticeText))
        {
            _pawnIoVerifyLabel.ForeColor = _pawnIoNoticeIsError ? ErrorColor : Color.FromArgb(70, 80, 95);
            _pawnIoVerifyLabel.Text = _pawnIoNoticeText;
        }
        else
        {
            _pawnIoVerifyLabel.ForeColor = Color.FromArgb(70, 80, 95);
            _pawnIoVerifyLabel.Text = "Scaricare l'installer ufficiale PawnIO_setup.exe 2.2.0 con 'Scarica installer ufficiale 2.2.0...' (solo dopo consenso esplicito) oppure selezionare un file già scaricato dalla fonte ufficiale e premere 'Verifica artefatto'. Il download non parte e il file non viene eseguito senza conferma.";
        }

        if (_pawnIoInstalledByWizard)
        {
            _pawnIoInstallStatusLabel.ForeColor = OkColor;
            _pawnIoInstallStatusLabel.Text = devicePresent
                ? "PawnIO installato. L'ACL del device sarà applicata da install.ps1 al passaggio successivo."
                : "Installer PawnIO terminato con codice 0, ma device non ancora rilevato: riavviare il PC e verificare; install.ps1 segnalerà il device assente.";
        }
        else if (_pawnIoValidation is not null && _pawnIoValidation.IsValid)
        {
            _pawnIoInstallStatusLabel.ForeColor = OkColor;
            _pawnIoInstallStatusLabel.Text = "Artefatto verificato: pronto per l'installazione con conferma esplicita.";
        }
        else if (_pawnIoValidation is not null)
        {
            _pawnIoInstallStatusLabel.ForeColor = ErrorColor;
            _pawnIoInstallStatusLabel.Text = "Verifica non riuscita: nessuna installazione eseguita.";
        }
        else if (_pawnIoNoticeIsError)
        {
            _pawnIoInstallStatusLabel.ForeColor = ErrorColor;
            _pawnIoInstallStatusLabel.Text = "Download o verifica non riuscita: nessuna installazione eseguita.";
        }
        else if (installChosen)
        {
            _pawnIoInstallStatusLabel.ForeColor = Color.FromArgb(70, 80, 95);
            _pawnIoInstallStatusLabel.Text = "Scaricare o selezionare e verificare l'installer PawnIO ufficiale 2.2.0, poi confermare l'installazione.";
        }
        else
        {
            _pawnIoInstallStatusLabel.ForeColor = Color.FromArgb(70, 80, 95);
            _pawnIoInstallStatusLabel.Text = "Nessuna installazione PawnIO eseguita dal wizard.";
        }
    }

    private void BrowsePawnIo()
    {
        if (_busy || !_pawnIoInstallRadio.Checked)
            return;
        using var dialog = new OpenFileDialog
        {
            Title = "Selezionare l'installer ufficiale PawnIO 2.2.0 (PawnIO_setup.exe)",
            Filter = "PawnIO_setup.exe|PawnIO_setup.exe|Eseguibili (*.exe)|*.exe|Tutti i file (*.*)|*.*",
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
        _pawnIoDownloadStatusLabel.ForeColor = Color.FromArgb(70, 80, 95);
        _pawnIoDownloadStatusLabel.Text = "File locale selezionato: premere 'Verifica artefatto'.";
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
            MessageBox.Show(this, "Selezionare prima il file ufficiale PawnIO_setup.exe 2.2.0 con 'Sfoglia...' oppure usare 'Scarica installer ufficiale 2.2.0...' con consenso esplicito.", "PawnIO", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        SetBusy(true, "Verifica hash, versione e firma dell'installer PawnIO...");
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
            _footerStatusLabel.Text = _pawnIoValidation.IsValid
                ? "Artefatto PawnIO verificato: hash, versione e firma corrispondono."
                : "Verifica PawnIO non riuscita: il file non deve essere eseguito.";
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
        if (MessageBox.Show(this, consentText, "Conferma download ufficiale PawnIO 2.2.0", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
        {
            _footerStatusLabel.Text = "Download PawnIO annullato: nessun download eseguito.";
            return;
        }

        DiscardDownloadedPawnIoFile();
        _pawnIoArtifact = null;
        _pawnIoValidation = null;
        _pawnIoNoticeText = null;
        _pawnIoNoticeIsError = false;
        _pawnIoInstalledByWizard = false;
        _pawnIoPathBox.Text = string.Empty;
        _pawnIoDownloadStatusLabel.ForeColor = Color.FromArgb(70, 80, 95);
        _pawnIoDownloadStatusLabel.Text = "Download in corso...";
        _pawnIoVerifyLabel.ForeColor = Color.FromArgb(70, 80, 95);
        _pawnIoVerifyLabel.Text = "Download dell'installer ufficiale PawnIO 2.2.0 in corso dall'URL ufficiale fisso...";
        SetBusy(true, "Download installer ufficiale PawnIO 2.2.0...");
        try
        {
            var progress = new Progress<PawnIoDownloadProgress>(p =>
            {
                var total = p.TotalBytes is > 0 ? $" / {p.TotalBytes.Value / 1024} KB" : string.Empty;
                _pawnIoDownloadStatusLabel.Text = $"Download in corso: {p.BytesReceived / 1024} KB{total}";
            });
            var result = await _pawnIoDownloadService.DownloadAsync(destinationPath, progress);
            if (!result.Success)
            {
                _pawnIoNoticeText = "Download non riuscito: il file NON verrà eseguito." + Environment.NewLine + "- " + result.ProblemText;
                _pawnIoNoticeIsError = true;
                _pawnIoDownloadStatusLabel.ForeColor = ErrorColor;
                _pawnIoDownloadStatusLabel.Text = "Download non riuscito: nessun file eseguito.";
                _footerStatusLabel.Text = "Download PawnIO non riuscito.";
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
                _pawnIoNoticeText = "Verifica non riuscita: il file scaricato è stato eliminato e NON verrà eseguito." + Environment.NewLine + "- " + problems;
                _pawnIoNoticeIsError = true;
                _pawnIoDownloadStatusLabel.ForeColor = ErrorColor;
                _pawnIoDownloadStatusLabel.Text = "Download completato ma verifica non riuscita: file eliminato.";
                _footerStatusLabel.Text = "Verifica PawnIO non riuscita.";
                return;
            }

            _pawnIoNoticeText = null;
            _pawnIoNoticeIsError = false;
            _pawnIoDownloadStatusLabel.ForeColor = OkColor;
            _pawnIoDownloadStatusLabel.Text = "Download completato: SHA-256, versione e firma verificati; pronto per la conferma di installazione.";
            _footerStatusLabel.Text = "Installer PawnIO 2.2.0 scaricato e verificato.";
        }
        catch (Exception ex)
        {
            DiscardDownloadedPawnIoFile();
            _pawnIoArtifact = null;
            _pawnIoValidation = null;
            _pawnIoPathBox.Text = string.Empty;
            var message = _tokenVault.Redact(ex.Message);
            _pawnIoNoticeText = "Errore imprevisto durante il download: " + message + Environment.NewLine + "Riprovare oppure scaricare manualmente PawnIO 2.2.0 dalla fonte ufficiale e usare Sfoglia... / Verifica artefatto.";
            _pawnIoNoticeIsError = true;
            _pawnIoDownloadStatusLabel.ForeColor = ErrorColor;
            _pawnIoDownloadStatusLabel.Text = "Download non riuscito: nessun file eseguito.";
            _footerStatusLabel.Text = "Download PawnIO non riuscito.";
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
            MessageBox.Show(this, "Verificare prima l'installer PawnIO: hash SHA-256, versione 2.2.0.0 e firma Authenticode namazso.eu devono corrispondere.", "PawnIO", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var path = _pawnIoArtifact.FilePath;
        var confirm =
            "Installare PawnIO 2.2.0 con l'installer ufficiale verificato?\n\n" +
            $"File: {path}\n" +
            $"SHA-256: {_pawnIoArtifact.Sha256}\n" +
            $"Versione file: {_pawnIoArtifact.FileVersion}\n" +
            $"Firma Authenticode: {_pawnIoArtifact.SignatureStatus} ({_pawnIoArtifact.SignerSubject})\n\n" +
            "PawnIO è un driver di terze parti open source e firmato, usato da LibreHardwareMonitor per la temperatura CPU. Non è un programma malevolo, ma l'esecuzione richiede il tuo consenso esplicito e privilegi di amministratore.\n" +
            "L'installer può mostrare una propria finestra. Il wizard non disabilita HVCI né la blocklist driver e non include l'artefatto nel pacchetto.\n\n" +
            "Vuoi procedere con l'installazione di PawnIO?";
        if (MessageBox.Show(this, confirm, "Conferma installazione PawnIO", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;

        SetBusy(true, "Installazione PawnIO in corso (seguire l'eventuale finestra dell'installer)...");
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
                _footerStatusLabel.Text = "Installer PawnIO completato.";
                if (!devicePresent)
                    MessageBox.Show(this, "L'installer PawnIO è terminato con codice 0 ma il device ROOT\\PAWNIO\\0000 non è ancora rilevato. Riavviare il PC e verificare; install.ps1 segnalerà il device assente se manca.", "PawnIO", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            else
            {
                _pawnIoInstalledByWizard = false;
                _footerStatusLabel.Text = "Installazione PawnIO non completata.";
                MessageBox.Show(this,
                    $"Installazione PawnIO non completata (codice {exitCode}). È possibile scegliere 'Continua senza PawnIO' e riprovare più tardi: non è un errore bloccante.",
                    "PawnIO",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
        }
        finally
        {
            SetBusy(false);
            UpdatePawnIoUi();
            UpdateNavigation();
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
            return _pawnIoInstalledByWizard ? "installa PawnIO (installato dal wizard dopo verifica e conferma)" : "installa PawnIO (arrestato: installer non ancora eseguito)";
        return _inspection.PawnIoDevicePresent ? "continua senza installare PawnIO (device già presente: ACL applicata da install.ps1)" : "continua senza PawnIO (cpu.temp n/d / cpu_temp_unavailable)";
    }

    private void UpdateInstallSummaryLabel()
    {
        if (_installSummaryLabel is null)
            return;
        var input = ReadInput().Normalized();
        var validation = WizardInputValidator.Validate(input);
        if (!validation.IsValid)
        {
            _installSummaryLabel.Text = "Configurazione non valida: correggere IP del Pi, IP del PC, porta o utente SSH nella pagina Configurazione.";
            return;
        }
        var lines = new List<string>
        {
            $"Operazione: host\\install.ps1 -PanelIp {input.PanelIp} -ListenAddress {input.ListenAddress} -Port {input.Port} -PanelUser {input.PanelUser}{(input.GenerateToken ? " -GenerateToken" : string.Empty)}",
            $"Token: {(input.GenerateToken ? "nuovo token generato e mostrato una sola volta nel campo mascherato" : "token esistente conservato, nessun nuovo token mostrato")}.",
            $"PawnIO: {DescribePawnIoChoice()}.",
            "Verifica automatica di servizio, firewall ristretto all'IP esatto del Pi, ACL PawnIO, certificato server self-signed con impronta SHA-256 e GET /v1/health in HTTPS con pinning TLS.",
        };
        _installSummaryLabel.Text = string.Join(Environment.NewLine, lines);
    }

    private void RefreshInstallPage()
    {
        _runInstallButton.Enabled = !_busy;
        var currentValid = GetCurrentValidInputOrNull() is not null;
        _runVerifyButton.Enabled = !_busy && (currentValid || _metadata is not null);
        _installProgressBar.Visible = _busy;
        UpdateInstallSummaryLabel();

        var display = GetCurrentValidInputOrNull() ?? _metadata?.ToWizardInput();
        var address = display is not null ? HomeCanvasInstructions.BuildWidgetAddress(display.ListenAddress, display.Port) : string.Empty;
        _addressBox.Text = address;
        _copyAddressButton.Enabled = address.Length > 0 && !_busy;
        UpdateTokenPresentation(_tokenBox, _copyTokenButton, _tokenHintLabel);

        if (string.IsNullOrEmpty(_installStatusLabel.Text))
        {
            if (_metadata is not null)
            {
                _installStatusLabel.ForeColor = Color.FromArgb(70, 80, 95);
                _installStatusLabel.Text = "Host già configurato: è possibile eseguire la verifica, reinstallare/aggiornare oppure procedere.";
            }
            else
            {
                _installStatusLabel.ForeColor = Color.FromArgb(70, 80, 95);
                _installStatusLabel.Text = "Nessuna installazione eseguita in questa sessione: premere 'Installa / aggiorna host'.";
            }
        }
    }

    private void UpdateTokenPresentation(TextBox tokenBox, Button copyButton, Label hintLabel)
    {
        tokenBox.Text = _tokenVault.HasToken ? _tokenVault.MaskedDisplay : string.Empty;
        copyButton.Enabled = _tokenVault.HasToken && !_busy;
        hintLabel.Text = _tokenVault.HasToken
            ? "Token disponibile solo in questa sessione, mascherato: premere 'Copia token' e incollarlo nel widget. Non viene salvato in log, file o riepiloghi."
            : "Nessun token generato o ruotato in questa sessione: usare quello esistente oppure Manutenzione → Ruota token.";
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
            MessageBox.Show(this, "Configurazione non valida:\n" + validation.ErrorText, "Configurazione", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            ShowPage(PageConfig);
            return;
        }
        var portOccupied = _probe.IsPortOccupiedByOtherProcess(input.ListenAddress, input.Port);
        var preflight = NetworkPreflight.Evaluate(_networkSnapshot, input, portOccupied);
        _preflight = preflight;
        UpdateConfigFeedback();
        if (!preflight.CanProceed)
        {
            MessageBox.Show(this, "Preflight non superato:\n\n" + preflight.ErrorText, "Configurazione", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            ShowPage(PageConfig);
            return;
        }

        var confirm =
            "Procedere con l'installazione/aggiornamento dell'host HomeCanvasPcStats?\n\n" +
            $"IP pannello: {input.PanelIp}\nIP PC (ascolto): {input.ListenAddress}\nPorta: {input.Port}\nUtente SSH Pi: {input.PanelUser}\n" +
            $"Token: {(input.GenerateToken ? "nuovo token generato (mostrato una sola volta, mascherato)" : "token esistente conservato")}\n" +
            $"PawnIO: {DescribePawnIoChoice()}\n\n" +
            "Verranno configurati servizio Windows con account NT SERVICE\\HomeCanvasPcStats, firewall ristretto all'IP esatto del Pi e profilo Private, certificato server self-signed con SAN IP e impronta SHA-256, eventuale token e verifica HTTPS con pinning TLS. " +
            "PawnIO non viene installato da questo passaggio.";
        if (MessageBox.Show(this, confirm, "Conferma installazione host", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;

        SetBusy(true, "Installazione host in corso...");
        _installAttemptFailed = true;
        _lastInstallSucceeded = false;
        _installLogBox.Text = string.Empty;
        SetVerificationSummary("Installazione in corso...");
        _installStatusLabel.ForeColor = Color.FromArgb(70, 80, 95);
        _installStatusLabel.Text = "Installazione host in corso...";
        try
        {
            var call = CommandBuilder.BuildInstall(_paths, input);
            var process = CommandBuilder.ToPowerShellProcess(call);
            var logLines = new List<string> { "Esecuzione: host\\install.ps1 " + FormatCallArgumentsForDisplay(call) };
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
                _installStatusLabel.ForeColor = OkColor;
                _installStatusLabel.Text = "Installazione e verifica post-installazione completate: OK.";
                _footerStatusLabel.Text = "Installazione completata.";
                UpdateInstallSummaryLabel();
                UpdateTokenPresentation(_tokenBox, _copyTokenButton, _tokenHintLabel);
                UpdatePrereqText();
                RefreshFingerprintPage();
                RefreshMaintenancePage();
            }
            else
            {
                _lastInstallSucceeded = false;
                _installAttemptFailed = true;
                _installStatusLabel.ForeColor = ErrorColor;
                _installStatusLabel.Text = $"Installazione non riuscita (codice {result.ExitCode}{(result.TimedOut ? ", timeout" : string.Empty)}): correggere gli errori mostrati e riprovare.";
                _footerStatusLabel.Text = "Installazione non riuscita.";
            }
        }
        catch (Exception ex)
        {
            _installAttemptFailed = true;
            var message = _tokenVault.Redact(ex.Message);
            ShowLog(_installLogBox, new[] { "ERRORE: eccezione durante l'installazione: " + message });
            _installStatusLabel.ForeColor = ErrorColor;
            _installStatusLabel.Text = "Installazione non riuscita per un errore imprevisto: vedere il log sanitizzato.";
            _footerStatusLabel.Text = "Installazione non riuscita.";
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
            SetVerificationSummary("Verifica non eseguita: configurazione non valida.\n- " + string.Join("\n- ", validation.Errors));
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
        var lines = new List<string> { header + "host\\install.ps1 " + FormatCallArgumentsForDisplay(call) };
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
            MessageBox.Show(this, "Configurazione non valida: correggere i campi prima di eseguire la verifica.", "Verifica", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        SetBusy(true, "Verifica post-installazione in corso...");
        _installStatusLabel.ForeColor = Color.FromArgb(70, 80, 95);
        _installStatusLabel.Text = "Verifica (-Verify) in corso...";
        try
        {
            var ok = await RunVerifyCoreAsync(input, _installLogBox, "Esecuzione: ");
            _installStatusLabel.ForeColor = ok ? OkColor : ErrorColor;
            _installStatusLabel.Text = ok ? "Verifica post-installazione completata: OK." : "Verifica non riuscita: vedere il riepilogo e il log sanitizzato.";
            _footerStatusLabel.Text = ok ? "Verifica completata: OK." : "Verifica non riuscita.";
        }
        catch (Exception ex)
        {
            var message = _tokenVault.Redact(ex.Message);
            ShowLog(_installLogBox, new[] { "ERRORE: verifica non riuscita: " + message });
            _installStatusLabel.ForeColor = ErrorColor;
            _installStatusLabel.Text = "Verifica non riuscita per un errore imprevisto.";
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
        _fingerprintInstructionsBox.Text = string.Empty;
        _copyFingerprintButton.Enabled = false;
        _openPanelButtonFingerprint.Enabled = false;
        _refreshFingerprintButton.Enabled = !_busy;

        var metadata = _metadata;
        if (metadata is null)
        {
            _fingerprintInfoLabel.ForeColor = Color.FromArgb(70, 80, 95);
            _fingerprintInfoLabel.Text = "Eseguire prima l'installazione dell'host (pagina 'Installa o aggiorna host Windows'): qui compariranno l'impronta SHA-256 del certificato server del PC e le istruzioni per copiarla nel tile HomeCanvas.";
            _fingerprintInstructionsBox.Text = HomeCanvasInstructions.BuildLegacyCaCleanupText(null, null);
            return;
        }

        if (SetupInputRules.IsPrivateIPv4(metadata.PanelIp))
            _openPanelButtonFingerprint.Enabled = !_busy;
        _openPanelButtonFingerprint.Text = $"Apri HomeCanvas (http://{metadata.PanelIp}:8090)";

        var fingerprint = CertificateFingerprint.Normalize(metadata.CertificateFingerprint)
            ?? CertificateFingerprint.Normalize(_lastCertificateFingerprint);
        var expires = string.IsNullOrWhiteSpace(metadata.ServerExpiresUtc) ? string.Empty : metadata.ServerExpiresUtc;
        if (fingerprint is null)
        {
            _fingerprintInfoLabel.ForeColor = WarnColor;
            _fingerprintInfoLabel.Text = "Impronta SHA-256 non ancora disponibile in install.json: eseguire 'Esegui verifica (-Verify)' oppure reinstallare/aggiornare l'host per calcolarla.";
            _fingerprintBox.Text = string.Empty;
            _copyFingerprintButton.Enabled = false;
        }
        else
        {
            _fingerprintInfoLabel.ForeColor = Color.FromArgb(55, 65, 80);
            _fingerprintInfoLabel.Text = HomeCanvasInstructions.BuildFingerprintText(
                fingerprint,
                expires,
                metadata.ListenAddress,
                metadata.Port,
                metadata.ExternalCertificate);
            _fingerprintBox.Text = fingerprint;
            _copyFingerprintButton.Enabled = !_busy;
        }

        var instructions = new List<string>
        {
            "1. Nel tile HomeCanvas aprire il Widget panel e impostare:",
            $"   Address = {HomeCanvasInstructions.BuildWidgetAddress(metadata.ListenAddress, metadata.Port)}",
            "   Certificate fingerprint (SHA-256) = impronta qui sopra (pulsante 'Copia impronta')",
            "   Token = solo se l'host lo richiede; poi 'Save to panel'.",
            "2. Il widget accetta solo il certificato del PC con questa impronta durante l'handshake TLS: non serve installare alcuna CA sul Raspberry Pi.",
            "3. Se il certificato viene rigenerato (-RenewCertificate) o cambia l'IP del PC, l'impronta cambia: copiarla di nuovo nel tile.",
            string.Empty,
            HomeCanvasInstructions.BuildLegacyCaCleanupText(metadata.PanelIp, metadata.PanelUser),
        };
        _fingerprintInstructionsBox.Text = string.Join(Environment.NewLine, instructions);
        _fingerprintInstructionsBox.SelectionStart = 0;
        _fingerprintInstructionsBox.ScrollToCaret();
    }

    private void RefreshNextStepsPage()
    {
        var configured = _metadata?.ToWizardInput();
        var address = configured is not null ? HomeCanvasInstructions.BuildWidgetAddress(configured.ListenAddress, configured.Port) : string.Empty;
        _nextAddressBox.Text = address;
        _copyNextAddressButton.Enabled = !_busy && address.Length > 0;
        UpdateTokenPresentation(_nextTokenBox, _copyNextTokenButton, _nextTokenHintLabel);
        var fingerprint = CertificateFingerprint.Normalize(_metadata?.CertificateFingerprint)
            ?? CertificateFingerprint.Normalize(_lastCertificateFingerprint);
        _nextFingerprintBox.Text = fingerprint ?? string.Empty;
        _copyNextFingerprintButton.Enabled = !_busy && fingerprint is not null;

        if (configured is null)
        {
            _nextStepsBox.Text = "Completare prima l'installazione dell'host dalla pagina 'Installa o aggiorna host Windows': qui compariranno Address, l'impronta SHA-256 del certificato, i passi HomeCanvas e il riepilogo finale senza segreti.";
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
        }
        _finalVerifyBox.Text = _verificationSummaryText;
        _finalVerifyButton.Enabled = !_busy && configured is not null;
        _openPanelButtonNext.Enabled = !_busy && configured is not null;
        _copySummaryButton.Enabled = !_busy && configured is not null;
        _goMaintenanceButton.Enabled = !_busy;
    }

    private async Task RunFinalPageVerifyAsync()
    {
        if (_busy)
            return;
        var input = _metadata?.ToWizardInput() ?? GetCurrentValidInputOrNull();
        if (input is null)
        {
            MessageBox.Show(this, "Nessuna configurazione disponibile: completare prima l'installazione.", "Verifica finale", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        SetBusy(true, "Verifica finale in corso...");
        try
        {
            var ok = await RunVerifyCoreAsync(input, null, "Esecuzione: ");
            _footerStatusLabel.Text = ok ? "Verifica finale completata: OK." : "Verifica finale non riuscita: vedere l'esito.";
            _finalVerifyBox.Text = _verificationSummaryText;
        }
        catch (Exception ex)
        {
            var message = _tokenVault.Redact(ex.Message);
            SetVerificationSummary("ERRORE: verifica finale non riuscita: " + message);
            _footerStatusLabel.Text = "Verifica finale non riuscita.";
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
            _maintInfoLabel.ForeColor = ErrorColor;
            _maintInfoLabel.Text = "Host non installato o install.json assente: eseguire prima l'installazione guidata. Le azioni di manutenzione si abilitano dopo l'installazione.";
            foreach (var button in new[]
                     {
                         _maintVerifyButton, _maintRotateTokenButton, _maintRenewCertButton,
                         _maintRestartPawnIoButton, _maintGoToFingerprintButton, _maintUninstallButton,
                     })
            {
                button.Enabled = false;
            }
            _maintRemoveDataCheck.Enabled = false;
            return;
        }

        _maintInfoLabel.ForeColor = Color.FromArgb(55, 65, 80);
        var maintFingerprint = CertificateFingerprint.Normalize(_metadata.CertificateFingerprint)
            ?? CertificateFingerprint.Normalize(_lastCertificateFingerprint);
        var trayInstalled = File.Exists(SetupPaths.InstalledTrayExe);
        _maintInfoLabel.Text =
            $"Host configurato: https://{_metadata.ListenAddress}:{_metadata.Port} — IP pannello {_metadata.PanelIp}, utente SSH {_metadata.PanelUser}, certificato: {(_metadata.ExternalCertificate ? "esterno" : "self-signed")}, impronta SHA-256: {(maintFingerprint ?? "n/d")}, servizio: {_inspection.ServiceState ?? "n/d"}, indicatore tray: {(trayInstalled ? "installato (avvio al logon)" : "non trovato")}.\n" +
            "Le azioni riusano host\\install.ps1, -Verify, host\\uninstall.ps1 e HomeCanvasPcStats.exe --rotate-token. Il token resta sempre mascherato e non viene scritto in log o file. Il rinnovo esplicito del certificato cambia l'impronta SHA-256 da aggiornare nel tile.";
        foreach (var button in new[]
                 {
                     _maintVerifyButton, _maintRotateTokenButton, _maintRenewCertButton,
                     _maintRestartPawnIoButton, _maintGoToFingerprintButton, _maintUninstallButton,
                 })
        {
            button.Enabled = !_busy;
        }
        _maintRemoveDataCheck.Enabled = !_busy;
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
            MessageBox.Show(this, "Host non configurato: eseguire prima l'installazione guidata.", "Manutenzione", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        SetBusy(true, "Verifica post-installazione in corso...");
        _maintStatusLabel.ForeColor = Color.FromArgb(70, 80, 95);
        _maintStatusLabel.Text = "Verifica (-Verify) in corso...";
        try
        {
            var ok = await RunVerifyCoreAsync(input, _maintLogBox, "Esecuzione: ");
            _maintStatusLabel.ForeColor = ok ? OkColor : ErrorColor;
            _maintStatusLabel.Text = ok ? "Verifica post-installazione completata: OK." : "Verifica non riuscita: vedere il log e i messaggi azionabili.";
            _footerStatusLabel.Text = ok ? "Verifica completata: OK." : "Verifica non riuscita.";
            if (ok)
                _inspection = _probe.CollectInspection();
        }
        finally
        {
            SetBusy(false);
            RefreshMaintenancePage();
            UpdateNavigation();
        }
    }

    private async Task RotateTokenAsync()
    {
        if (_busy)
            return;
        var exe = SetupPaths.InstalledHostExe;
        if (!File.Exists(exe))
        {
            MessageBox.Show(this, "Eseguibile installato non trovato: " + exe + ". Eseguire prima l'installazione dell'host.", "Manutenzione", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (MessageBox.Show(this,
                "Ruotare il token dell'API?\n\nIl token precedente verrà invalidato immediatamente (senza riavvio del servizio); il nuovo token verrà mostrato solo nel campo mascherato del wizard e dovrà essere incollato subito nell'opzione Token del tile. Procedere?",
                "Ruota token",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;

        SetBusy(true, "Rotazione token in corso...");
        _maintStatusLabel.ForeColor = Color.FromArgb(70, 80, 95);
        _maintStatusLabel.Text = "Rotazione token in corso...";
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
                extra.Add("Azione: il token non è configurato; usare install.ps1 -GenerateToken o reinstallare dal wizard con 'Genera un nuovo token'.");
            ShowLog(_maintLogBox, new[] { "Esecuzione: HomeCanvasPcStats.exe --rotate-token" }.Concat(parsed.Lines).Concat(extra));
            if (ok)
            {
                _maintStatusLabel.ForeColor = OkColor;
                _maintStatusLabel.Text = "Nuovo token generato: mostrato solo nel campo mascherato qui sopra. Aggiornare subito l'opzione Token del widget e salvare.";
                _footerStatusLabel.Text = "Token ruotato: aggiornare il tile.";
            }
            else
            {
                _maintStatusLabel.ForeColor = ErrorColor;
                _maintStatusLabel.Text = "Rotazione token non riuscita: vedere il log e i messaggi azionabili.";
                _footerStatusLabel.Text = "Rotazione token non riuscita.";
            }
        }
        catch (Exception ex)
        {
            var message = _tokenVault.Redact(ex.Message);
            ShowLog(_maintLogBox, new[] { "ERRORE: rotazione token non riuscita: " + message });
            _maintStatusLabel.ForeColor = ErrorColor;
            _maintStatusLabel.Text = "Rotazione token non riuscita per un errore imprevisto.";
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
            MessageBox.Show(this, "Host non configurato: eseguire prima l'installazione guidata.", "Manutenzione", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (MessageBox.Show(this,
                "Rigenerare il certificato server self-signed?\n\nVerrà creata una nuova chiave e un nuovo certificato: l'impronta SHA-256 cambierà e dovrà essere aggiornata nell'opzione Certificate fingerprint (SHA-256) del tile HomeCanvas, altrimenti il widget rifiuterà il TLS. Il token esistente non viene modificato né mostrato. Procedere?",
                "Rinnova certificato server",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;

        SetBusy(true, "Rinnovo certificato server in corso...");
        _maintStatusLabel.ForeColor = Color.FromArgb(70, 80, 95);
        _maintStatusLabel.Text = "Rinnovo certificato server in corso...";
        _maintLogBox.Text = string.Empty;
        try
        {
            var call = CommandBuilder.BuildRenewCertificate(_paths, input);
            var outcome = await RunMaintenanceInstallScriptAsync(call, "Esecuzione: ");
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
                _maintStatusLabel.ForeColor = OkColor;
                _maintStatusLabel.Text = $"Certificato server rigenerato: nuova impronta SHA-256 {fingerprintText}. Aggiornare l'opzione Certificate fingerprint (SHA-256) nel tile e salvare. Verifica post-installazione OK.";
                _footerStatusLabel.Text = "Certificato rinnovato: aggiornare l'impronta nel tile.";
                RefreshFingerprintPage();
                MessageBox.Show(this,
                    "Certificato server rigenerato con successo.\n\nNuova impronta SHA-256:\n" + fingerprintText +
                    "\n\nCopiarla nella pagina 'Impronta del certificato' e incollarla nell'opzione Certificate fingerprint (SHA-256) del tile HomeCanvas, poi salvare. Fino all'aggiornamento il widget rifiuterà il TLS.",
                    "Certificato rinnovato",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            else
            {
                _maintStatusLabel.ForeColor = ErrorColor;
                _maintStatusLabel.Text = $"Rinnovo certificato server non riuscito (codice {outcome.Result.ExitCode}): vedere il log e l'esito.";
                _footerStatusLabel.Text = "Rinnovo certificato non riuscito.";
            }
        }
        catch (Exception ex)
        {
            ShowLog(_maintLogBox, new[] { "ERRORE: rinnovo certificato non riuscito: " + _tokenVault.Redact(ex.Message) });
            _maintStatusLabel.ForeColor = ErrorColor;
            _maintStatusLabel.Text = "Rinnovo certificato non riuscito per un errore imprevisto.";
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
            MessageBox.Show(this,
                "Device PawnIO (ROOT\\PAWNIO\\0000) non rilevato su questo PC: non c'è nulla da riavviare. Se si vuole la temperatura CPU, installare PawnIO dalla pagina dedicata con consenso e verifica, poi eseguire install.ps1/verifica.",
                "Riavvio PawnIO",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }
        if (MessageBox.Show(this,
                "Riavviare il device PawnIO (ROOT\\PAWNIO\\0000) e il servizio HomeCanvasPcStats?\n\nServe se dopo l'installazione dell'ACL la temperatura CPU resta n/d. In alternativa riavviare il PC. Procedere?",
                "Riavvio device PawnIO e servizio",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button1) != DialogResult.Yes)
            return;

        SetBusy(true, "Riavvio device PawnIO e servizio...");
        _maintStatusLabel.ForeColor = Color.FromArgb(70, 80, 95);
        _maintStatusLabel.Text = "Riavvio device PawnIO e servizio in corso...";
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
                _maintStatusLabel.ForeColor = OkColor;
                _maintStatusLabel.Text = "Device PawnIO e servizio HomeCanvasPcStats riavviati. Verificare cpu.temp nel widget; in alternativa riavviare il PC.";
                _footerStatusLabel.Text = "Device PawnIO e servizio riavviati.";
            }
            else
            {
                _maintStatusLabel.ForeColor = ErrorColor;
                _maintStatusLabel.Text = "Riavvio non completato: riavviare il PC oppure eseguire i comandi pnputil/Restart-Service da PowerShell amministratore.";
                _footerStatusLabel.Text = "Riavvio PawnIO/servizio non completato.";
            }
            _inspection = _probe.CollectInspection();
        }
        catch (Exception ex)
        {
            log.Add("ERRORE: riavvio non riuscito: " + _tokenVault.Redact(ex.Message));
            ShowLog(_maintLogBox, log);
            _maintStatusLabel.ForeColor = ErrorColor;
            _maintStatusLabel.Text = "Riavvio non riuscito per un errore imprevisto.";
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
        var confirm = "Disinstallare l'host HomeCanvasPcStats?\n\n" +
                      "Verranno rimossi il servizio Windows HomeCanvasPcStats e la sola regola firewall 'HomeCanvasPcStats HTTPS'; l'ACL del device PawnIO verrà ripristinata alla security descriptor predefinita (SYSTEM/Administrators). PawnIO NON viene disinstallato.\n" +
                      (removeData
                          ? "È selezionato -RemoveData: verranno eliminati anche tutti i dati in C:\\ProgramData\\HomeCanvasPcStats (certificato server, chiave privata, configurazione e hash del token): operazione irreversibile."
                          : "I dati in C:\\ProgramData\\HomeCanvasPcStats resteranno sul PC (certificato server, chiave privata, configurazione e hash del token).") +
                      "\n\nProcedere?";
        if (MessageBox.Show(this, confirm, "Disinstalla host", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;
        if (removeData && MessageBox.Show(this,
                "Conferma definitiva di -RemoveData?\n\nCertificato server, chiave privata, configurazione e hash del token verranno eliminati senza possibilità di recupero. Il token non sarà più recuperabile. Procedere?",
                "Conferma rimozione dati",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;

        SetBusy(true, "Disinstallazione host in corso...");
        _maintStatusLabel.ForeColor = Color.FromArgb(70, 80, 95);
        _maintStatusLabel.Text = "Disinstallazione host in corso...";
        _maintLogBox.Text = string.Empty;
        try
        {
            var call = CommandBuilder.BuildUninstall(_paths, removeData);
            var process = CommandBuilder.ToPowerShellProcess(call);
            var result = await Task.Run(() => ProcessRunner.Run(process.FileName, process.Arguments, _paths.PackageRoot, 180000));
            var parsed = OutputParser.ParseUninstallOutput(result.StdOut, result.StdErr);
            var extra = BuildProcessExtraErrors(result, parsed, "disinstallazione");
            var lines = new List<string> { "Esecuzione: host\\uninstall.ps1" + (removeData ? " -RemoveData" : string.Empty) };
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
                _maintStatusLabel.ForeColor = OkColor;
                _maintStatusLabel.Text = removeData
                    ? "Servizio, regola firewall e dati rimossi; ACL PawnIO ripristinata. PawnIO non è stato disinstallato. Per rimuovere l'eventuale CA pubblica installata in precedenza sul Pi seguire docs/install.md (sezione pulizia CA)."
                    : "Servizio e regola firewall rimossi; ACL PawnIO ripristinata; dati lasciati sul PC. PawnIO non è stato disinstallato. Per rimuovere l'eventuale CA pubblica installata in precedenza sul Pi seguire docs/install.md (sezione pulizia CA).";
                _footerStatusLabel.Text = "Disinstallazione completata.";
                _installStatusLabel.Text = string.Empty;
                _installLogBox.Text = string.Empty;
                _maintRemoveDataCheck.Checked = false;
                SetVerificationSummary("Nessuna verifica eseguita in questa sessione.");
                UpdatePrereqText();
                RefreshInstallPage();
                RefreshFingerprintPage();
                RefreshNextStepsPage();
            }
            else
            {
                _maintStatusLabel.ForeColor = ErrorColor;
                _maintStatusLabel.Text = $"Disinstallazione non riuscita (codice {result.ExitCode}): vedere il log e i messaggi azionabili.";
                _footerStatusLabel.Text = "Disinstallazione non riuscita.";
            }
        }
        catch (Exception ex)
        {
            ShowLog(_maintLogBox, new[] { "ERRORE: disinstallazione non riuscita: " + _tokenVault.Redact(ex.Message) });
            _maintStatusLabel.ForeColor = ErrorColor;
            _maintStatusLabel.Text = "Disinstallazione non riuscita per un errore imprevisto.";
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
                MessageBox.Show(this, "Nessun token disponibile in questa sessione: non è stato generato né ruotato un nuovo token. Usare quello configurato in precedenza oppure Manutenzione → Ruota token.", "Token", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            _footerStatusLabel.Text = "Token copiato negli appunti (mascherato): incollarlo nel campo Token del widget e non salvarlo in file non sicuri.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Copia del token negli appunti non riuscita: " + ex.Message, "Token", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void CopyToClipboardAndReport(string text, string confirmation)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;
        try
        {
            Clipboard.SetText(text);
            _footerStatusLabel.Text = confirmation;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Copia negli appunti non riuscita: " + ex.Message, "Appunti", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
            MessageBox.Show(this, ex.Message, "Browser", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void OpenPanelEditorFromFingerprint() => OpenPanelEditorFromInput(_metadata?.ToWizardInput());

    private void OpenPanelEditorFromNext() => OpenPanelEditorFromInput(_metadata?.ToWizardInput());

    private void OpenPanelEditorFromInput(WizardInput? input)
    {
        if (input is null)
        {
            MessageBox.Show(this, "Installare prima l'host e completare la configurazione: l'indirizzo dell'editor HomeCanvas dipende dall'IP del pannello.", "Apri HomeCanvas", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        OpenUrlSafe(HomeCanvasInstructions.BuildPanelEditorUrl(input.PanelIp));
    }

    private void SetBusy(bool busy, string? status = null)
    {
        _busy = busy;
        Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
        if (!string.IsNullOrWhiteSpace(status))
            _footerStatusLabel.Text = status;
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
            MessageBox.Show(this, "Errore imprevisto del wizard: " + _tokenVault.Redact(ex.Message) + "\nNessun segreto viene scritto su disco. Riavviare il wizard o usare i comandi manuali di docs/install.md.", "PFMonitor Setup", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
        _pageTitleLabel.Text = _currentPage switch
        {
            PageWelcome => "Benvenuto e prerequisiti",
            PageConfig => "Configurazione rete, IP e utente SSH",
            PagePawnIo => "Scelta PawnIO per la temperatura CPU",
            PageInstall => "Installa o aggiorna l'host Windows",
            PageFingerprint => "Impronta SHA-256 del certificato del PC",
            PageNext => "Verifica finale e configurazione HomeCanvas",
            PageMaintenance => "Manutenzione",
            _ => "PFMonitor Setup",
        };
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
        UpdateNavigation();
    }

    private void RefreshCurrentPage()
    {
        switch (_currentPage)
        {
            case PageWelcome:
                UpdatePrereqText();
                break;
            case PageConfig:
                _networkSnapshot = _probe.GetNetworkSnapshot();
                UpdateListenComboItems(preserveCurrent: true);
                EvaluateConfig(probePort: true);
                break;
            case PagePawnIo:
                UpdatePawnIoUi();
                break;
            case PageInstall:
                RefreshInstallPage();
                break;
            case PageFingerprint:
                RefreshFingerprintPage();
                break;
            case PageNext:
                RefreshNextStepsPage();
                break;
            case PageMaintenance:
                _metadata = _metadata is null ? null : (InstallMetadata.TryRead(SetupPaths.DataDirectory) ?? _metadata);
                if (_metadata is not null && _metadata.HasCertificateFingerprint)
                    _lastCertificateFingerprint = _metadata.CertificateFingerprint;
                _inspection = _probe.CollectInspection();
                RefreshMaintenancePage();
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
            PageNext => "Manutenzione >",
            PageMaintenance => "Chiudi",
            _ => "Avanti >",
        };
        _nextButton.Enabled = !_busy && CanGoNext(_currentPage);
    }
}
