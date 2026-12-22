using System.Drawing;
using System.Windows.Forms;
using PFMonitor.Setup.Core;

namespace PFMonitor.Setup;

internal sealed partial class WizardForm : Form, IUiScaleProvider
{
    private const int PageWelcome = 0;
    private const int PageConfig = 1;
    private const int PagePawnIo = 2;
    private const int PageInstall = 3;
    private const int PageFingerprint = 4;
    private const int PageNext = 5;
    private const int PageSteps = 6;
    private const int PageMaintenance = 7;
    private const int PageCount = 8;
    private const int ContentWidth = 1120;

    private readonly SetupPaths _paths;
    private readonly WindowsSystemProbe _probe;
    private readonly TokenVault _tokenVault = new();
    private readonly PawnIoDownloadService _pawnIoDownloadService = new();
    private readonly ToolTip _toolTip = new();
    private readonly Icon _appIcon;

    private readonly WizardPage[] _pages = new WizardPage[PageCount];

    // Shell.
    private Panel _rootPanel = null!;
    private Panel _headerPanel = null!;
    private BrandMark _brandMark = null!;
    private Label _headerKickerLabel = null!;
    private Label _headerTitleLabel = null!;
    private Label _headerSubtitleLabel = null!;
    private ServiceStatusPill _servicePill = null!;
    private WizardStepper _stepper = null!;
    private Panel _contentHost = null!;
    private Panel _footerPanel = null!;
    private WizardButton _backButton = null!;
    private WizardButton _nextButton = null!;
    private Label _footerStatusLabel = null!;
    private int _headerHeight;
    private int _stepperHeight;
    private int _footerHeight;
    private bool _layingOutShell;

    // Pagina 1: prerequisiti.
    private Label _welcomeIntroLabel = null!;
    private StatusBanner _welcomeActionBanner = null!;
    private WizardCard _prereqChecklistCard = null!;
    private Label _prereqChecklistTitleLabel = null!;
    private ChecklistRow _prereqPackageRow = null!;
    private ChecklistRow _prereqHostRow = null!;
    private ChecklistRow _prereqNetworkRow = null!;
    private ChecklistRow _prereqPawnIoRow = null!;
    private ChecklistRow _prereqInstalledRow = null!;
    private ChecklistRow _prereqOptionalRow = null!;
    private WizardButton _refreshPrereqButton = null!;
    private CollapsibleSection _prereqLogSection = null!;
    private TextBox _prereqBox = null!;

    // Pagina 2: configurazione.
    private StatusBanner _configActionBanner = null!;
    private WizardCard _configFormCard = null!;
    private Label _configFormTitleLabel = null!;
    private WizardBadge _configRequiredBadge = null!;
    private Label _panelIpLabel = null!;
    private Label _panelIpHintLabel = null!;
    private FieldFrame _panelIpFrame = null!;
    private TextBox _panelIpBox = null!;
    private Label _listenLabel = null!;
    private Label _listenHintLabel = null!;
    private ComboBox _listenCombo = null!;
    private FieldFrame _listenFrame = null!;
    private Label _panelUserLabel = null!;
    private Label _panelUserHintLabel = null!;
    private FieldFrame _panelUserFrame = null!;
    private TextBox _panelUserBox = null!;
    private Label _portLabel = null!;
    private Label _portHintLabel = null!;
    private FieldFrame _portFrame = null!;
    private NumericUpDown _portNumeric = null!;
    private WizardCard _configTokenCard = null!;
    private Label _configTokenTitleLabel = null!;
    private WizardCheckBox _generateTokenCheck = null!;
    private Label _tokenChoiceHintLabel = null!;
    private WizardCard _configNetworkCard = null!;
    private Label _configNetworkTitleLabel = null!;
    private Label _configNetworkHelpLabel = null!;
    private Label _networkSummaryLabel = null!;
    private ChecklistRow _networkCheckRow = null!;
    private WizardButton _checkConfigButton = null!;

    // Pagina 3: PawnIO.
    private StatusBanner _pawnIoActionBanner = null!;
    private WizardCard _pawnIoInstallCard = null!;
    private RadioButton _pawnIoInstallRadio = null!;
    private Label _pawnIoInstallSubtitleLabel = null!;
    private Panel _pawnIoInstallPanel = null!;
    private Label _pawnIoExplanationLabel = null!;
    private Label _pawnIoReferencesTitleLabel = null!;
    private LinkLabel _pawnIoRepoLink = null!;
    private LinkLabel _pawnIoWikiLink = null!;
    private Label _pawnIoVerifiedTitleLabel = null!;
    private Label _pawnIoDataLabel = null!;
    private WizardButton _downloadPawnIoButton = null!;
    private Label _pawnIoDownloadStatusLabel = null!;
    private Label _pawnIoManualLabel = null!;
    private FieldFrame _pawnIoPathFrame = null!;
    private TextBox _pawnIoPathBox = null!;
    private WizardButton _browsePawnIoButton = null!;
    private WizardButton _verifyPawnIoButton = null!;
    private Label _pawnIoVerifyLabel = null!;
    private WizardButton _installPawnIoButton = null!;
    private Label _pawnIoInstallStatusLabel = null!;
    private WizardCard _pawnIoSkippedCard = null!;
    private RadioButton _pawnIoSkippedRadio = null!;
    private Label _pawnIoSkippedSubtitleLabel = null!;
    private Panel _pawnIoSkippedPanel = null!;
    private Label _pawnIoSkippedInfoLabel = null!;
    private StatusBanner _pawnIoDeviceNoticeBanner = null!;
    private WizardCard _pawnIoDeviceCard = null!;
    private Label _pawnIoDeviceTitleLabel = null!;
    private Label _pawnIoDeviceStatusLabel = null!;

    // Pagina 4: installazione.
    private StatusBanner _installActionBanner = null!;
    private WizardCard _installSummaryCard = null!;
    private Label _installSummaryTitleLabel = null!;
    private ChecklistRow _installSummaryOperationRow = null!;
    private ChecklistRow _installSummaryTokenRow = null!;
    private ChecklistRow _installSummaryPawnIoRow = null!;
    private ChecklistRow _installSummaryChecksRow = null!;
    private WizardButton _runInstallButton = null!;
    private WizardButton _runVerifyButton = null!;
    private ProgressBar _installProgressBar = null!;
    private StatusBanner _installBanner = null!;
    private WizardCard _installWidgetCard = null!;
    private Label _installWidgetTitleLabel = null!;
    private Label _addressLabel = null!;
    private FieldFrame _addressFrame = null!;
    private TextBox _addressBox = null!;
    private WizardButton _copyAddressButton = null!;
    private Label _tokenLabel = null!;
    private FieldFrame _tokenFrame = null!;
    private TextBox _tokenBox = null!;
    private WizardButton _copyTokenButton = null!;
    private Label _tokenHintLabel = null!;
    private WizardCard _verifyResultsCard = null!;
    private Label _verifyResultsTitleLabel = null!;
    private FieldFrame _verifyResultsFrame = null!;
    private TextBox _verifyResultsBox = null!;
    private CollapsibleSection _installLogSection = null!;
    private TextBox _installLogBox = null!;

    // Pagina 5: impronta.
    private StatusBanner _fingerprintActionBanner = null!;
    private WizardCard _fingerprintInfoCard = null!;
    private Label _fingerprintWhyTitleLabel = null!;
    private Label _fingerprintInfoLabel = null!;
    private WizardCard _fingerprintCard = null!;
    private Label _fingerprintTitleLabel = null!;
    private Label _fingerprintSubtitleLabel = null!;
    private FieldFrame _fingerprintFrame = null!;
    private TextBox _fingerprintBox = null!;
    private Label _fingerprintValidityLabel = null!;
    private WizardButton _copyFingerprintButton = null!;
    private WizardButton _refreshFingerprintButton = null!;
    private WizardCard _fingerprintStepsCard = null!;
    private Label _fingerprintStepsTitleLabel = null!;
    private ChecklistRow _fingerprintStep1Row = null!;
    private ChecklistRow _fingerprintStep2Row = null!;
    private ChecklistRow _fingerprintStep3Row = null!;
    private Label _fingerprintRenewLabel = null!;
    private WizardButton _openPanelButtonFingerprint = null!;
    private CollapsibleSection _fingerprintLegacySection = null!;
    private TextBox _fingerprintLegacyBox = null!;

    // Pagina 6: verifica finale / HomeCanvas.
    private StatusBanner _nextActionBanner = null!;
    private WizardCard _nextWidgetCard = null!;
    private Label _nextWidgetTitleLabel = null!;
    private Label _nextAddressLabel = null!;
    private FieldFrame _nextAddressFrame = null!;
    private TextBox _nextAddressBox = null!;
    private WizardButton _copyNextAddressButton = null!;
    private Label _nextTokenLabel = null!;
    private FieldFrame _nextTokenFrame = null!;
    private TextBox _nextTokenBox = null!;
    private WizardButton _copyNextTokenButton = null!;
    private Label _nextTokenHintLabel = null!;
    private Label _nextFingerprintLabel = null!;
    private FieldFrame _nextFingerprintFrame = null!;
    private TextBox _nextFingerprintBox = null!;
    private WizardButton _copyNextFingerprintButton = null!;
    private WizardCard _finalVerifyCard = null!;
    private Label _finalVerifyTitleLabel = null!;
    private Label _finalVerifyDescriptionLabel = null!;
    private WizardButton _finalVerifyButton = null!;
    private WizardButton _openPanelButtonNext = null!;
    private FieldFrame _finalVerifyFrame = null!;
    private TextBox _finalVerifyBox = null!;

    // Pagina 7: passi HomeCanvas e riepilogo.
    private StatusBanner _stepsActionBanner = null!;
    private WizardCard _stepsChecklistCard = null!;
    private Label _stepsChecklistTitleLabel = null!;
    private Label _stepsProgressLabel = null!;
    private WizardStepItem[] _stepItems = Array.Empty<WizardStepItem>();
    private WizardCard _stepsSummaryCard = null!;
    private Label _stepsSummaryTitleLabel = null!;
    private CollapsibleSection _stepsSummarySection = null!;
    private TextBox _nextStepsBox = null!;
    private WizardButton _copySummaryButton = null!;
    private WizardButton _openPanelButtonSteps = null!;
    private WizardButton _goMaintenanceButton = null!;

    // Pagina 8: manutenzione.
    private StatusBanner _maintActionBanner = null!;
    private WizardCard _maintInfoCard = null!;
    private Label _maintInfoLabel = null!;
    private WizardCard _maintActionsCard = null!;
    private Label _maintActionsTitleLabel = null!;
    private WizardButton _maintVerifyButton = null!;
    private WizardButton _maintRotateTokenButton = null!;
    private WizardButton _maintRenewCertButton = null!;
    private WizardButton _maintRestartPawnIoButton = null!;
    private WizardButton _maintGoToFingerprintButton = null!;
    private WizardCard _maintTokenCard = null!;
    private Label _maintTokenTitleLabel = null!;
    private Label _maintTokenLabel = null!;
    private FieldFrame _maintTokenFrame = null!;
    private TextBox _maintTokenBox = null!;
    private WizardButton _copyMaintTokenButton = null!;
    private Label _maintTokenHintLabel = null!;
    private StatusBanner _maintBanner = null!;
    private WizardCard _maintDangerCard = null!;
    private Label _maintDangerTitleLabel = null!;
    private WizardCheckBox _maintRemoveDataCheck = null!;
    private WizardButton _maintUninstallButton = null!;
    private CollapsibleSection _maintLogSection = null!;
    private TextBox _maintLogBox = null!;

    public WizardForm(string packageRoot, bool startOnMaintenance = false)
    {
        _paths = new SetupPaths(packageRoot);
        _probe = new WindowsSystemProbe(_paths);
        _appIcon = WizardTheme.CreateAppIcon();

        Text = WizardStrings.WindowTitle;
        Icon = _appIcon;
        ClientSize = new Size(1180, 820);
        MinimumSize = new Size(760, 500);
        StartPosition = FormStartPosition.CenterScreen;
        Font = WizardTheme.BodyFont;
        ForeColor = WizardTheme.TextPrimary;
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = WizardTheme.WindowBack;
        KeyPreview = false;
        DoubleBuffered = true;

        BuildShell();

        _inspection = _probe.CollectInspection();
        _metadata = InstallMetadata.TryRead(SetupPaths.DataDirectory);
        _lastCertificateFingerprint = _metadata?.CertificateFingerprint ?? string.Empty;
        _networkSnapshot = _probe.GetNetworkSnapshot();

        BuildPages();
        InitializeFieldsFromInspectionAndMetadata();
        SetVerificationSummary(_verificationSummaryText);
        UpdateServicePill();

        ShowPage(startOnMaintenance ? PageMaintenance : PageWelcome);
    }

    internal int CurrentPage => _currentPage;

    public float UiScale => _testScaleOverride ?? Math.Max(1f, DeviceDpi / 96f);

    private int S(int logical) => (int)Math.Round(logical * UiScale, MidpointRounding.AwayFromZero);

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        if (_rootPanel is not null)
            LayoutShell();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        LayoutShell();
        foreach (var page in _pages)
            page?.Relayout();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            DiscardDownloadedPawnIoFile();
            _toolTip.Dispose();
            _appIcon.Dispose();
            if (_testScaledFonts is not null)
            {
                foreach (var font in _testScaledFonts)
                    font.Dispose();
                _testScaledFonts.Clear();
            }
        }
        base.Dispose(disposing);
    }

    private void BuildShell()
    {
        _rootPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = WizardTheme.WindowBack,
            Margin = new Padding(0),
        };
        Controls.Add(_rootPanel);

        _headerPanel = new Panel
        {
            BackColor = WizardTheme.HeaderBack,
            Margin = new Padding(0),
            TabIndex = 0,
        };
        _headerPanel.Paint += (_, e) =>
        {
            var height = Math.Max(2, S(3));
            using var accent = new SolidBrush(WizardTheme.Accent);
            e.Graphics.FillRectangle(accent, 0, _headerPanel.Height - height, _headerPanel.Width, height);
        };
        _rootPanel.Controls.Add(_headerPanel);

        _brandMark = new BrandMark();
        _headerPanel.Controls.Add(_brandMark);
        _headerKickerLabel = MakeLabel(WizardStrings.HeaderKicker, WizardTheme.KickerFont, WizardTheme.HeaderSubtle, header: true);
        _headerTitleLabel = MakeLabel(WizardStrings.PageTitles[PageWelcome], WizardTheme.TitleFont, WizardTheme.HeaderText, header: true);
        _headerSubtitleLabel = MakeLabel(WizardStrings.PageSubtitles[PageWelcome], WizardTheme.BodyFont, WizardTheme.HeaderSubtle, header: true);
        _headerPanel.Controls.Add(_headerKickerLabel);
        _headerPanel.Controls.Add(_headerTitleLabel);
        _headerPanel.Controls.Add(_headerSubtitleLabel);

        _servicePill = new ServiceStatusPill { Font = WizardTheme.SmallBoldFont };
        _toolTip.SetToolTip(_servicePill, WizardStrings.ServicePillTip);
        _headerPanel.Controls.Add(_servicePill);

        _stepper = new WizardStepper(WizardStrings.StepLabels) { Font = WizardTheme.SmallFont, TabIndex = 1 };
        _rootPanel.Controls.Add(_stepper);

        _contentHost = new Panel
        {
            BackColor = WizardTheme.WindowBack,
            Margin = new Padding(0),
            TabIndex = 2,
        };
        _rootPanel.Controls.Add(_contentHost);

        _footerPanel = new Panel
        {
            BackColor = WizardTheme.Surface,
            Margin = new Padding(0),
            TabIndex = 3,
        };
        _footerPanel.Paint += (_, e) =>
        {
            using var pen = new Pen(WizardTheme.Divider, 1f);
            e.Graphics.DrawLine(pen, 0, 0, _footerPanel.Width, 0);
        };
        _rootPanel.Controls.Add(_footerPanel);

        _backButton = MakeButton(WizardStrings.Back, WizardButtonKind.Secondary, onCard: true);
        _backButton.TabIndex = 0;
        _backButton.Click += (_, _) => ShowPage(_currentPage - 1);
        _footerPanel.Controls.Add(_backButton);

        _nextButton = MakeButton(WizardStrings.Next, WizardButtonKind.Primary, onCard: true);
        _nextButton.TabIndex = 1;
        _nextButton.Click += (_, _) => OnNextClicked();
        _footerPanel.Controls.Add(_nextButton);

        _footerStatusLabel = new Label
        {
            AutoSize = false,
            UseMnemonic = false,
            Font = WizardTheme.SmallFont,
            ForeColor = WizardTheme.TextSecondary,
            BackColor = WizardTheme.Surface,
            TextAlign = ContentAlignment.MiddleCenter,
            AutoEllipsis = true,
            TabStop = false,
            AccessibleRole = AccessibleRole.StaticText,
        };
        _footerPanel.Controls.Add(_footerStatusLabel);

        LayoutShell();
    }

    private void LayoutShell()
    {
        if (_layingOutShell || _rootPanel is null || _headerPanel is null)
            return;
        _layingOutShell = true;
        try
        {
            var minSize = new Size(S(760), S(500));
            if (MinimumSize != minSize)
                MinimumSize = minSize;
            var width = Math.Max(S(400), ClientSize.Width);
            var height = Math.Max(S(320), ClientSize.Height);
            var padX = S(24);
            var padY = S(14);

            // Header.
            var brandSize = S(42);
            var headerLeft = padX + brandSize + S(16);
            var pillWidth = _servicePill.MeasureWidth();
            var pillHeight = S(32);
            var rightReserved = pillWidth + S(32);
            var textWidth = Math.Max(S(220), width - headerLeft - rightReserved);
            var kickerHeight = SingleLineHeight(_headerKickerLabel.Font);
            var titleHeight = WrappedHeight(_headerTitleLabel.Text, _headerTitleLabel.Font, textWidth);
            var subtitleHeight = WrappedHeight(_headerSubtitleLabel.Text, _headerSubtitleLabel.Font, textWidth);
            _headerHeight = Math.Max(S(100), padY + kickerHeight + S(2) + titleHeight + S(4) + subtitleHeight + padY + S(4));
            _headerPanel.Bounds = new Rectangle(0, 0, width, _headerHeight);
            _brandMark.Bounds = new Rectangle(padX, Math.Max(padY, (_headerHeight - S(4) - brandSize) / 2), brandSize, brandSize);
            _headerKickerLabel.Bounds = new Rectangle(headerLeft, padY, textWidth, kickerHeight + 2);
            _headerTitleLabel.Bounds = new Rectangle(headerLeft, padY + kickerHeight + S(2), textWidth, titleHeight + 2);
            _headerSubtitleLabel.Bounds = new Rectangle(headerLeft, padY + kickerHeight + S(2) + titleHeight + S(4), textWidth, subtitleHeight + 2);
            _servicePill.Bounds = new Rectangle(width - padX - pillWidth, S(18), pillWidth, pillHeight);

            // Stepper.
            _stepperHeight = _stepper.PreferredHeight;
            _stepper.Bounds = new Rectangle(0, _headerHeight, width, _stepperHeight);

            // Footer.
            var buttonHeight = S(40);
            var footerTextHeight = SingleLineHeight(_footerStatusLabel.Font);
            _footerHeight = Math.Max(S(68), buttonHeight + S(24));
            var footerTop = Math.Max(0, height - _footerHeight);
            _footerPanel.Bounds = new Rectangle(0, footerTop, width, _footerHeight);
            var backWidth = Math.Max(S(120), _backButton.MeasureContentWidth());
            var nextWidth = Math.Max(S(140), _nextButton.MeasureContentWidth());
            var buttonY = (int)Math.Round((_footerHeight - buttonHeight) / 2f);
            _backButton.Bounds = new Rectangle(padX, buttonY, backWidth, buttonHeight);
            _nextButton.Bounds = new Rectangle(width - padX - nextWidth, buttonY, nextWidth, buttonHeight);
            var statusLeft = padX + backWidth + S(16);
            var statusRight = width - padX - nextWidth - S(16);
            var statusWidth = Math.Max(0, statusRight - statusLeft);
            _footerStatusLabel.Visible = statusWidth > S(40);
            _footerStatusLabel.Bounds = new Rectangle(statusLeft, buttonY, statusWidth, buttonHeight);

            // Content.
            var contentTop = _headerHeight + _stepperHeight;
            var contentHeight = Math.Max(0, footerTop - contentTop);
            _contentHost.Bounds = new Rectangle(0, contentTop, width, contentHeight);
            foreach (var page in _pages)
            {
                if (page is null)
                    continue;
                var pageBounds = new Rectangle(0, 0, _contentHost.Width, _contentHost.Height);
                if (page.Bounds == pageBounds)
                    continue;
                page.Bounds = pageBounds;
                page.Relayout();
            }
        }
        finally
        {
            _layingOutShell = false;
        }
    }

    private static Label MakeLabel(string text, Font font, Color color, bool header = false)
        => new()
        {
            AutoSize = false,
            UseMnemonic = false,
            Text = text,
            Font = font,
            ForeColor = color,
            BackColor = Color.Transparent,
            TabStop = false,
            AccessibleRole = AccessibleRole.StaticText,
        };

    private static WizardButton MakeButton(string text, WizardButtonKind kind, bool onCard = true, Font? font = null)
    {
        return new WizardButton
        {
            Text = text,
            Kind = kind,
            Font = font ?? WizardTheme.BodyFont,
            BackColor = onCard ? WizardTheme.Surface : WizardTheme.WindowBack,
            UseMnemonic = false,
        };
    }

    private static TextBox MakeTextBox(string? placeholder = null, int maxLength = 0, bool readOnly = false, bool mono = false, Font? font = null)
    {
        var box = new TextBox
        {
            BorderStyle = BorderStyle.None,
            Font = font ?? (mono ? WizardTheme.MonoFont : WizardTheme.BodyFont),
            BackColor = WizardTheme.Surface,
            ForeColor = WizardTheme.TextPrimary,
            ReadOnly = readOnly,
        };
        if (maxLength > 0)
            box.MaxLength = maxLength;
        if (!string.IsNullOrEmpty(placeholder))
            box.PlaceholderText = placeholder;
        return box;
    }

    private static TextBox MakeMultilineBox(Font font, bool wordWrap = true, ScrollBars bars = ScrollBars.Vertical)
        => new()
        {
            Multiline = true,
            ReadOnly = true,
            WordWrap = wordWrap,
            ScrollBars = bars,
            BorderStyle = BorderStyle.None,
            Font = font,
            BackColor = WizardTheme.Surface,
            ForeColor = WizardTheme.TextPrimary,
        };

    private static WizardCard MakeCard() => new()
    {
        BackColor = WizardTheme.Surface,
        BorderColor = WizardTheme.CardBorder,
    };

    private WizardPage NewPage() => new()
    {
        Dock = DockStyle.Fill,
        Size = new Size(1180, 600),
        Visible = false,
        HorizontalMargin = 24,
        MaxContentWidth = ContentWidth,
    };

    private void BuildPages()
    {
        _pages[PageWelcome] = BuildWelcomePage();
        _pages[PageConfig] = BuildConfigPage();
        _pages[PagePawnIo] = BuildPawnIoPage();
        _pages[PageInstall] = BuildInstallPage();
        _pages[PageFingerprint] = BuildFingerprintPage();
        _pages[PageNext] = BuildNextStepsPage();
        _pages[PageSteps] = BuildStepsPage();
        _pages[PageMaintenance] = BuildMaintenancePage();

        for (var i = 0; i < PageCount; i++)
        {
            _pages[i].Visible = false;
            _contentHost.Controls.Add(_pages[i]);
        }
    }

    private WizardPage BuildWelcomePage()
    {
        var page = NewPage();
        var content = page.Content;

        _welcomeIntroLabel = MakeLabel(WizardStrings.WelcomeIntro, WizardTheme.BodyFont, WizardTheme.TextSecondary);
        content.Controls.Add(_welcomeIntroLabel);

        _welcomeActionBanner = new StatusBanner { Font = WizardTheme.BodyFont };
        _welcomeActionBanner.Set(BannerKind.Info, WizardStrings.WhatToDoNow, WizardStrings.WelcomeAction, BadgeKind.Required, WizardStrings.BadgeRequired);
        content.Controls.Add(_welcomeActionBanner);

        _prereqChecklistCard = MakeCard();
        _prereqChecklistTitleLabel = MakeLabel(WizardStrings.PrereqChecklistTitle, WizardTheme.SectionFont, WizardTheme.TextPrimary);
        _prereqChecklistCard.Controls.Add(_prereqChecklistTitleLabel);
        _prereqPackageRow = new ChecklistRow { Font = WizardTheme.BodyFont };
        _prereqHostRow = new ChecklistRow { Font = WizardTheme.BodyFont };
        _prereqNetworkRow = new ChecklistRow { Font = WizardTheme.BodyFont };
        _prereqPawnIoRow = new ChecklistRow { Font = WizardTheme.BodyFont };
        _prereqInstalledRow = new ChecklistRow { Font = WizardTheme.BodyFont };
        _prereqOptionalRow = new ChecklistRow { Font = WizardTheme.BodyFont, Visible = false };
        foreach (var row in new[] { _prereqPackageRow, _prereqHostRow, _prereqNetworkRow, _prereqPawnIoRow, _prereqInstalledRow, _prereqOptionalRow })
            _prereqChecklistCard.Controls.Add(row);
        _refreshPrereqButton = MakeButton(WizardStrings.RefreshPrereq, WizardButtonKind.Secondary);
        _refreshPrereqButton.Click += (_, _) => RefreshPrerequisites();
        _prereqChecklistCard.Controls.Add(_refreshPrereqButton);
        content.Controls.Add(_prereqChecklistCard);

        _prereqBox = MakeMultilineBox(WizardTheme.MonoSmallFont);
        _prereqBox.AccessibleName = WizardStrings.TechnicalDetailsHeader;
        _prereqLogSection = new CollapsibleSection(
            WizardStrings.TechnicalDetailsHeader,
            WizardStrings.TechnicalDetailsHeader,
            WizardStrings.TechnicalDetailsAccessible,
            _prereqBox,
            bodyLogicalHeight: 190);
        _prereqLogSection.ExpandedChanged += (_, _) => _pages[PageWelcome].Relayout();
        content.Controls.Add(_prereqLogSection);

        page.LayoutPageContent = LayoutWelcomePage;
        return page;
    }

    private WizardPage BuildConfigPage()
    {
        var page = NewPage();
        var content = page.Content;

        _configActionBanner = new StatusBanner { Font = WizardTheme.BodyFont };
        _configActionBanner.Set(BannerKind.Info, WizardStrings.WhatToDoNow, WizardStrings.ConfigAction, BadgeKind.Required, WizardStrings.BadgeRequired);
        content.Controls.Add(_configActionBanner);

        // Card reti private in evidenza.
        _configNetworkCard = MakeCard();
        _configNetworkCard.BackColor = WizardTheme.InfoBack;
        _configNetworkCard.BorderColor = WizardTheme.AccentBorder;
        _configNetworkTitleLabel = MakeLabel(WizardStrings.ConfigNetworkTitle, WizardTheme.SectionFont, WizardTheme.InfoText);
        _configNetworkHelpLabel = MakeLabel(WizardStrings.ConfigNetworkHelp, WizardTheme.SmallFont, WizardTheme.TextSecondary);
        _networkSummaryLabel = MakeLabel("", WizardTheme.SmallFont, WizardTheme.TextPrimary);
        _networkCheckRow = new ChecklistRow { Font = WizardTheme.BodyFont };
        _checkConfigButton = MakeButton(WizardStrings.RecheckNetwork, WizardButtonKind.Secondary);
        _checkConfigButton.BackColor = WizardTheme.InfoBack;
        _checkConfigButton.Click += (_, _) => RefreshNetworkAndEvaluate();
        _configNetworkCard.Controls.Add(_configNetworkTitleLabel);
        _configNetworkCard.Controls.Add(_configNetworkHelpLabel);
        _configNetworkCard.Controls.Add(_networkSummaryLabel);
        _configNetworkCard.Controls.Add(_networkCheckRow);
        _configNetworkCard.Controls.Add(_checkConfigButton);
        content.Controls.Add(_configNetworkCard);

        _configFormCard = MakeCard();
        _configFormTitleLabel = MakeLabel(WizardStrings.ConfigFormTitle, WizardTheme.SectionFont, WizardTheme.TextPrimary);
        _configRequiredBadge = new WizardBadge();
        _configRequiredBadge.Set(BadgeKind.Required, WizardStrings.RequiredLegend);
        _configFormCard.Controls.Add(_configFormTitleLabel);
        _configFormCard.Controls.Add(_configRequiredBadge);

        _panelIpLabel = MakeLabel(WizardStrings.ConfigPanelIpLabel, WizardTheme.SmallBoldFont, WizardTheme.TextPrimary);
        _panelIpHintLabel = MakeLabel(WizardStrings.ConfigPanelIpHint, WizardTheme.SmallFont, WizardTheme.TextSecondary);
        _panelIpBox = MakeTextBox(WizardStrings.ConfigPanelIpPlaceholder, maxLength: 15);
        _panelIpBox.AccessibleName = WizardStrings.AccessiblePanelIp;
        _panelIpFrame = new FieldFrame(_panelIpBox);
        _configFormCard.Controls.Add(_panelIpLabel);
        _configFormCard.Controls.Add(_panelIpFrame);
        _configFormCard.Controls.Add(_panelIpHintLabel);

        _listenLabel = MakeLabel(WizardStrings.ConfigListenLabel, WizardTheme.SmallBoldFont, WizardTheme.TextPrimary);
        _listenHintLabel = MakeLabel(WizardStrings.ConfigListenHint, WizardTheme.SmallFont, WizardTheme.TextSecondary);
        _listenCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDown,
            FlatStyle = FlatStyle.Flat,
            Font = WizardTheme.BodyFont,
            BackColor = WizardTheme.Surface,
            ForeColor = WizardTheme.TextPrimary,
            MaxLength = 15,
            IntegralHeight = false,
            AccessibleName = WizardStrings.AccessibleListenAddress,
        };
        _listenFrame = new FieldFrame(_listenCombo);
        _configFormCard.Controls.Add(_listenLabel);
        _configFormCard.Controls.Add(_listenFrame);
        _configFormCard.Controls.Add(_listenHintLabel);

        _panelUserLabel = MakeLabel(WizardStrings.ConfigPanelUserLabel, WizardTheme.SmallBoldFont, WizardTheme.TextPrimary);
        _panelUserHintLabel = MakeLabel(WizardStrings.ConfigPanelUserHint, WizardTheme.SmallFont, WizardTheme.TextSecondary);
        _panelUserBox = MakeTextBox(maxLength: 64);
        _panelUserBox.Text = WizardInput.DefaultPanelUser;
        _panelUserBox.AccessibleName = WizardStrings.AccessiblePanelUser;
        _panelUserFrame = new FieldFrame(_panelUserBox);
        _configFormCard.Controls.Add(_panelUserLabel);
        _configFormCard.Controls.Add(_panelUserFrame);
        _configFormCard.Controls.Add(_panelUserHintLabel);

        _portLabel = MakeLabel(WizardStrings.ConfigPortLabel, WizardTheme.SmallBoldFont, WizardTheme.TextPrimary);
        _portHintLabel = MakeLabel(WizardStrings.ConfigPortHint, WizardTheme.SmallFont, WizardTheme.TextSecondary);
        _portNumeric = new NumericUpDown
        {
            Minimum = 1,
            Maximum = 65535,
            Value = WizardInput.DefaultPort,
            Font = WizardTheme.BodyFont,
            BackColor = WizardTheme.Surface,
            ForeColor = WizardTheme.TextPrimary,
            ThousandsSeparator = false,
            AccessibleName = WizardStrings.AccessiblePort,
        };
        _portFrame = new FieldFrame(_portNumeric);
        _configFormCard.Controls.Add(_portLabel);
        _configFormCard.Controls.Add(_portFrame);
        _configFormCard.Controls.Add(_portHintLabel);
        content.Controls.Add(_configFormCard);

        _configTokenCard = MakeCard();
        _configTokenTitleLabel = MakeLabel(WizardStrings.ConfigTokenTitle, WizardTheme.SectionFont, WizardTheme.TextPrimary);
        _generateTokenCheck = new WizardCheckBox
        {
            Text = WizardStrings.ConfigTokenCheck,
            Font = WizardTheme.BodyFont,
            BackColor = WizardTheme.Surface,
        };
        _generateTokenCheck.AccessibleRole = AccessibleRole.CheckButton;
        _tokenChoiceHintLabel = MakeLabel("", WizardTheme.SmallFont, WizardTheme.TextSecondary);
        _configTokenCard.Controls.Add(_configTokenTitleLabel);
        _configTokenCard.Controls.Add(_generateTokenCheck);
        _configTokenCard.Controls.Add(_tokenChoiceHintLabel);
        content.Controls.Add(_configTokenCard);

        _panelIpBox.TextChanged += OnConfigChanged;
        _listenCombo.TextChanged += OnConfigChanged;
        _listenCombo.SelectedIndexChanged += OnConfigChanged;
        _panelUserBox.TextChanged += OnConfigChanged;
        _portNumeric.ValueChanged += OnConfigChanged;
        _generateTokenCheck.CheckedChanged += OnConfigChanged;

        page.LayoutPageContent = LayoutConfigPage;
        return page;
    }

    private WizardPage BuildPawnIoPage()
    {
        var page = NewPage();
        var content = page.Content;

        _pawnIoActionBanner = new StatusBanner { Font = WizardTheme.BodyFont };
        _pawnIoActionBanner.Set(BannerKind.Info, WizardStrings.WhatToDoNow, WizardStrings.PawnIoAction, BadgeKind.Choice, WizardStrings.BadgeChoice);
        content.Controls.Add(_pawnIoActionBanner);

        _pawnIoInstallCard = MakeCard();
        _pawnIoInstallSubtitleLabel = MakeLabel(WizardStrings.PawnIoInstallChoiceSubtitle, WizardTheme.SmallFont, WizardTheme.TextSecondary);
        _pawnIoInstallCard.Controls.Add(_pawnIoInstallSubtitleLabel);
        _pawnIoInstallPanel = new Panel { BackColor = WizardTheme.Surface };
        _pawnIoInstallCard.Controls.Add(_pawnIoInstallPanel);
        content.Controls.Add(_pawnIoInstallCard);

        _pawnIoExplanationLabel = MakeLabel(PawnIoPolicy.BuildExplanationText(), WizardTheme.SmallFont, WizardTheme.TextPrimary);
        _pawnIoReferencesTitleLabel = MakeLabel(WizardStrings.PawnIoReferencesTitle, WizardTheme.SmallBoldFont, WizardTheme.TextPrimary);
        _pawnIoRepoLink = new LinkLabel
        {
            Text = WizardStrings.PawnIoRepoLink,
            AutoSize = true,
            Font = WizardTheme.SmallFont,
            LinkColor = WizardTheme.Accent,
            ActiveLinkColor = WizardTheme.AccentPressed,
            VisitedLinkColor = WizardTheme.Accent,
            LinkBehavior = LinkBehavior.HoverUnderline,
            BackColor = WizardTheme.Surface,
        };
        _pawnIoRepoLink.LinkClicked += (_, _) => OpenUrlSafe(PawnIoPolicy.OfficialRepositoryUrl);
        _pawnIoWikiLink = new LinkLabel
        {
            Text = WizardStrings.PawnIoWikiLink,
            AutoSize = true,
            Font = WizardTheme.SmallFont,
            LinkColor = WizardTheme.Accent,
            ActiveLinkColor = WizardTheme.AccentPressed,
            VisitedLinkColor = WizardTheme.Accent,
            LinkBehavior = LinkBehavior.HoverUnderline,
            BackColor = WizardTheme.Surface,
        };
        _pawnIoWikiLink.LinkClicked += (_, _) => OpenUrlSafe(PawnIoPolicy.OfficialWikiUrl);
        _pawnIoVerifiedTitleLabel = MakeLabel(WizardStrings.PawnIoVerifiedTitle, WizardTheme.SmallBoldFont, WizardTheme.TextPrimary);
        _pawnIoDataLabel = MakeLabel(PawnIoPolicy.BuildVerifiedDataText(), WizardTheme.SmallFont, WizardTheme.TextSecondary);
        _downloadPawnIoButton = MakeButton(WizardStrings.PawnIoDownloadButton, WizardButtonKind.Secondary, onCard: true, font: WizardTheme.SmallBoldFont);
        _downloadPawnIoButton.Click += (_, _) => _ = SafeAsync(DownloadPawnIoAsync);
        _pawnIoDownloadStatusLabel = MakeLabel(WizardStrings.PawnIoDownloadIdle, WizardTheme.SmallFont, WizardTheme.TextSecondary);
        _pawnIoManualLabel = MakeLabel(WizardStrings.PawnIoManualLabel, WizardTheme.SmallFont, WizardTheme.TextSecondary);
        _pawnIoPathBox = MakeTextBox(readOnly: true, font: WizardTheme.SmallFont);
        _pawnIoPathBox.AccessibleName = WizardStrings.AccessiblePawnIoPath;
        _pawnIoPathFrame = new FieldFrame(_pawnIoPathBox);
        _browsePawnIoButton = MakeButton(WizardStrings.PawnIoBrowse, WizardButtonKind.Secondary, onCard: true, font: WizardTheme.SmallFont);
        _browsePawnIoButton.Click += (_, _) => BrowsePawnIo();
        _verifyPawnIoButton = MakeButton(WizardStrings.PawnIoVerify, WizardButtonKind.Secondary, onCard: true, font: WizardTheme.SmallFont);
        _verifyPawnIoButton.Click += (_, _) => _ = SafeAsync(VerifyPawnIoAsync);
        _pawnIoVerifyLabel = MakeLabel(WizardStrings.PawnIoVerifyIdle, WizardTheme.SmallFont, WizardTheme.TextSecondary);
        _installPawnIoButton = MakeButton(WizardStrings.PawnIoInstallButton, WizardButtonKind.Primary, onCard: true, font: WizardTheme.SmallBoldFont);
        _installPawnIoButton.Click += (_, _) => _ = SafeAsync(InstallPawnIoAsync);
        _pawnIoInstallStatusLabel = MakeLabel(WizardStrings.PawnIoInstallIdle, WizardTheme.SmallFont, WizardTheme.TextSecondary);

        foreach (var control in new Control[]
                 {
                     _pawnIoExplanationLabel, _pawnIoReferencesTitleLabel, _pawnIoRepoLink, _pawnIoWikiLink,
                     _pawnIoVerifiedTitleLabel, _pawnIoDataLabel, _downloadPawnIoButton, _pawnIoDownloadStatusLabel,
                     _pawnIoManualLabel, _pawnIoPathFrame, _browsePawnIoButton, _verifyPawnIoButton, _pawnIoVerifyLabel,
                     _installPawnIoButton, _pawnIoInstallStatusLabel,
                 })
        {
            _pawnIoInstallPanel.Controls.Add(control);
        }

        _pawnIoInstallRadio = new RadioButton
        {
            Text = WizardStrings.PawnIoInstallChoiceTitle,
            AutoSize = false,
            UseMnemonic = false,
            Font = WizardTheme.BodyBoldFont,
            ForeColor = WizardTheme.TextPrimary,
            BackColor = WizardTheme.Surface,
            Checked = false,
            AccessibleRole = AccessibleRole.RadioButton,
            AccessibleDescription = WizardStrings.PawnIoChoiceAccessibleDescription,
        };
        _pawnIoInstallRadio.CheckedChanged += OnPawnIoChoiceChanged;
        _pawnIoInstallCard.Controls.Add(_pawnIoInstallRadio);
        _pawnIoInstallCard.Click += (_, _) => SelectPawnIoChoice(_pawnIoInstallRadio);
        _pawnIoInstallSubtitleLabel.Click += (_, _) => SelectPawnIoChoice(_pawnIoInstallRadio);

        _pawnIoSkippedCard = MakeCard();
        _pawnIoSkippedSubtitleLabel = MakeLabel(WizardStrings.PawnIoSkippedChoiceSubtitle, WizardTheme.SmallFont, WizardTheme.TextSecondary);
        _pawnIoSkippedCard.Controls.Add(_pawnIoSkippedSubtitleLabel);
        _pawnIoSkippedPanel = new Panel { BackColor = WizardTheme.Surface };
        _pawnIoSkippedCard.Controls.Add(_pawnIoSkippedPanel);
        _pawnIoSkippedInfoLabel = MakeLabel(PawnIoPolicy.BuildWithoutPawnIoText(), WizardTheme.SmallFont, WizardTheme.TextPrimary);
        _pawnIoDeviceNoticeBanner = new StatusBanner { Font = WizardTheme.BodyFont };
        _pawnIoSkippedPanel.Controls.Add(_pawnIoSkippedInfoLabel);
        _pawnIoSkippedPanel.Controls.Add(_pawnIoDeviceNoticeBanner);
        content.Controls.Add(_pawnIoSkippedCard);

        _pawnIoSkippedRadio = new RadioButton
        {
            Text = WizardStrings.PawnIoSkippedChoiceTitle,
            AutoSize = false,
            UseMnemonic = false,
            Font = WizardTheme.BodyBoldFont,
            ForeColor = WizardTheme.TextPrimary,
            BackColor = WizardTheme.Surface,
            Checked = true,
            AccessibleRole = AccessibleRole.RadioButton,
            AccessibleDescription = WizardStrings.PawnIoChoiceAccessibleDescription,
        };
        _pawnIoSkippedRadio.CheckedChanged += OnPawnIoChoiceChanged;
        _pawnIoSkippedCard.Controls.Add(_pawnIoSkippedRadio);
        _pawnIoSkippedCard.Click += (_, _) => SelectPawnIoChoice(_pawnIoSkippedRadio);
        _pawnIoSkippedSubtitleLabel.Click += (_, _) => SelectPawnIoChoice(_pawnIoSkippedRadio);

        _pawnIoDeviceCard = MakeCard();
        _pawnIoDeviceTitleLabel = MakeLabel(WizardStrings.PawnIoDeviceTitle, WizardTheme.SectionFont, WizardTheme.TextPrimary);
        _pawnIoDeviceStatusLabel = MakeLabel("", WizardTheme.SmallFont, WizardTheme.TextSecondary);
        _pawnIoDeviceCard.Controls.Add(_pawnIoDeviceTitleLabel);
        _pawnIoDeviceCard.Controls.Add(_pawnIoDeviceStatusLabel);
        content.Controls.Add(_pawnIoDeviceCard);

        page.LayoutPageContent = LayoutPawnIoPage;
        return page;
    }

    private void SelectPawnIoChoice(RadioButton radio)
    {
        if (_busy)
            return;
        if (!radio.Checked)
            radio.Checked = true;
    }

    private WizardPage BuildInstallPage()
    {
        var page = NewPage();
        var content = page.Content;

        _installActionBanner = new StatusBanner { Font = WizardTheme.BodyFont };
        _installActionBanner.Set(BannerKind.Info, WizardStrings.WhatToDoNow, WizardStrings.InstallAction, BadgeKind.Required, WizardStrings.BadgeRequired);
        content.Controls.Add(_installActionBanner);

        _installSummaryCard = MakeCard();
        _installSummaryTitleLabel = MakeLabel(WizardStrings.InstallSummaryTitle, WizardTheme.SectionFont, WizardTheme.TextPrimary);
        _installSummaryOperationRow = new ChecklistRow { Font = WizardTheme.BodyFont };
        _installSummaryTokenRow = new ChecklistRow { Font = WizardTheme.BodyFont };
        _installSummaryPawnIoRow = new ChecklistRow { Font = WizardTheme.BodyFont };
        _installSummaryChecksRow = new ChecklistRow { Font = WizardTheme.BodyFont };
        _runInstallButton = MakeButton(WizardStrings.RunInstall, WizardButtonKind.Primary);
        _runInstallButton.Click += (_, _) => _ = SafeAsync(RunHostInstallAsync);
        _runVerifyButton = MakeButton(WizardStrings.RunVerify, WizardButtonKind.Secondary);
        _runVerifyButton.Click += (_, _) => _ = SafeAsync(RunInstallPageVerifyAsync);
        _installProgressBar = new ProgressBar
        {
            Style = ProgressBarStyle.Marquee,
            MarqueeAnimationSpeed = 30,
            Visible = false,
            AccessibleName = WizardStrings.AccessibleOperationInProgress,
        };
        _installBanner = new StatusBanner { Font = WizardTheme.BodyFont };
        foreach (var control in new Control[]
                 {
                     _installSummaryTitleLabel, _installSummaryOperationRow, _installSummaryTokenRow,
                     _installSummaryPawnIoRow, _installSummaryChecksRow, _runInstallButton, _runVerifyButton,
                     _installProgressBar, _installBanner,
                 })
        {
            _installSummaryCard.Controls.Add(control);
        }
        content.Controls.Add(_installSummaryCard);

        _installWidgetCard = MakeCard();
        _installWidgetTitleLabel = MakeLabel(WizardStrings.InstallWidgetDataTitle, WizardTheme.SectionFont, WizardTheme.TextPrimary);
        _addressLabel = MakeLabel(WizardStrings.AddressLabel, WizardTheme.SmallBoldFont, WizardTheme.TextPrimary);
        _addressBox = MakeTextBox(readOnly: true, font: WizardTheme.MonoSmallFont);
        _addressBox.AccessibleName = WizardStrings.AccessibleAddress;
        _addressFrame = new FieldFrame(_addressBox);
        _copyAddressButton = MakeButton(WizardStrings.CopyAddress, WizardButtonKind.Secondary);
        _copyAddressButton.Click += (_, _) => CopyToClipboardAndReport(_addressBox.Text, WizardStrings.InstallAddressCopied);
        _tokenLabel = MakeLabel(WizardStrings.TokenLabel, WizardTheme.SmallBoldFont, WizardTheme.TextPrimary);
        _tokenBox = MakeTextBox(readOnly: true, maxLength: 64, font: WizardTheme.MonoSmallFont);
        _tokenBox.ShortcutsEnabled = false;
        _tokenBox.AccessibleName = WizardStrings.AccessibleTokenMasked;
        _tokenFrame = new FieldFrame(_tokenBox);
        _copyTokenButton = MakeButton(WizardStrings.CopyToken, WizardButtonKind.Secondary);
        _copyTokenButton.Click += (_, _) => CopyTokenToClipboard();
        _tokenHintLabel = MakeLabel("", WizardTheme.SmallFont, WizardTheme.TextSecondary);
        foreach (var control in new Control[]
                 {
                     _installWidgetTitleLabel, _addressLabel, _addressFrame, _copyAddressButton,
                     _tokenLabel, _tokenFrame, _copyTokenButton, _tokenHintLabel,
                 })
        {
            _installWidgetCard.Controls.Add(control);
        }
        content.Controls.Add(_installWidgetCard);

        _verifyResultsCard = MakeCard();
        _verifyResultsTitleLabel = MakeLabel(WizardStrings.InstallResultsTitle, WizardTheme.SectionFont, WizardTheme.TextPrimary);
        _verifyResultsBox = MakeMultilineBox(WizardTheme.SmallFont);
        _verifyResultsBox.AccessibleName = WizardStrings.InstallResultsTitle;
        _verifyResultsFrame = new FieldFrame(_verifyResultsBox, multiline: true);
        _verifyResultsCard.Controls.Add(_verifyResultsTitleLabel);
        _verifyResultsCard.Controls.Add(_verifyResultsFrame);
        content.Controls.Add(_verifyResultsCard);

        _installLogBox = MakeMultilineBox(WizardTheme.MonoSmallFont);
        _installLogBox.AccessibleName = WizardStrings.InstallLogTitle;
        _installLogSection = new CollapsibleSection(
            WizardStrings.TechnicalDetailsHeader,
            WizardStrings.TechnicalDetailsHeader,
            WizardStrings.TechnicalDetailsAccessible,
            _installLogBox,
            bodyLogicalHeight: 180);
        _installLogSection.ExpandedChanged += (_, _) => _pages[PageInstall].Relayout();
        content.Controls.Add(_installLogSection);

        page.LayoutPageContent = LayoutInstallPage;
        return page;
    }

    private WizardPage BuildFingerprintPage()
    {
        var page = NewPage();
        var content = page.Content;

        _fingerprintActionBanner = new StatusBanner { Font = WizardTheme.BodyFont };
        _fingerprintActionBanner.Set(BannerKind.Info, WizardStrings.WhatToDoNow, WizardStrings.FingerprintAction, BadgeKind.Action, WizardStrings.BadgeAction);
        content.Controls.Add(_fingerprintActionBanner);

        _fingerprintInfoCard = MakeCard();
        _fingerprintInfoCard.BackColor = WizardTheme.InfoBack;
        _fingerprintInfoCard.BorderColor = WizardTheme.InfoBorder;
        _fingerprintWhyTitleLabel = MakeLabel(WizardStrings.FingerprintWhyTitle, WizardTheme.SectionFont, WizardTheme.InfoText);
        _fingerprintInfoLabel = MakeLabel(WizardStrings.FingerprintWhyText, WizardTheme.BodyFont, WizardTheme.TextPrimary);
        _fingerprintInfoCard.Controls.Add(_fingerprintWhyTitleLabel);
        _fingerprintInfoCard.Controls.Add(_fingerprintInfoLabel);
        content.Controls.Add(_fingerprintInfoCard);

        _fingerprintCard = MakeCard();
        _fingerprintTitleLabel = MakeLabel(WizardStrings.FingerprintCardTitle, WizardTheme.SectionFont, WizardTheme.TextPrimary);
        _fingerprintSubtitleLabel = MakeLabel(WizardStrings.FingerprintCardSubtitle, WizardTheme.SmallFont, WizardTheme.TextSecondary);
        _fingerprintBox = MakeTextBox(readOnly: true, mono: true, font: WizardTheme.MonoFont);
        _fingerprintBox.AccessibleName = WizardStrings.AccessibleFingerprint;
        _fingerprintFrame = new FieldFrame(_fingerprintBox);
        _fingerprintValidityLabel = MakeLabel("", WizardTheme.SmallFont, WizardTheme.TextSecondary);
        _copyFingerprintButton = MakeButton(WizardStrings.CopyFingerprint, WizardButtonKind.Primary, font: WizardTheme.BodyFont);
        _copyFingerprintButton.Click += (_, _) => CopyToClipboardAndReport(_fingerprintBox.Text, WizardStrings.InstallFingerprintCopied);
        _refreshFingerprintButton = MakeButton(WizardStrings.Refresh, WizardButtonKind.Secondary);
        _refreshFingerprintButton.Click += (_, _) =>
        {
            _metadata = InstallMetadata.TryRead(SetupPaths.DataDirectory) ?? _metadata;
            if (_metadata is not null && _metadata.HasCertificateFingerprint)
                _lastCertificateFingerprint = _metadata.CertificateFingerprint;
            RefreshFingerprintPage();
            UpdateNavigation();
        };
        foreach (var control in new Control[]
                 {
                     _fingerprintTitleLabel, _fingerprintSubtitleLabel, _fingerprintFrame,
                     _copyFingerprintButton, _refreshFingerprintButton, _fingerprintValidityLabel,
                 })
        {
            _fingerprintCard.Controls.Add(control);
        }
        content.Controls.Add(_fingerprintCard);

        _fingerprintStepsCard = MakeCard();
        _fingerprintStepsTitleLabel = MakeLabel(WizardStrings.FingerprintStepsTitle, WizardTheme.SectionFont, WizardTheme.TextPrimary);
        _fingerprintStep1Row = new ChecklistRow { Font = WizardTheme.BodyFont };
        _fingerprintStep1Row.Set(RowState.Info, WizardStrings.FingerprintStep1Title, WizardStrings.FingerprintStep1Detail);
        _fingerprintStep2Row = new ChecklistRow { Font = WizardTheme.BodyFont };
        _fingerprintStep2Row.Set(RowState.Info, WizardStrings.FingerprintStep2Title, WizardStrings.FingerprintStep2Detail("http://<IP_PI>:8090"));
        _fingerprintStep3Row = new ChecklistRow { Font = WizardTheme.BodyFont };
        _fingerprintStep3Row.Set(RowState.Info, WizardStrings.FingerprintStep3Title, WizardStrings.FingerprintStep3Detail("https://<IP_PC>:<porta>"));
        _fingerprintRenewLabel = MakeLabel(WizardStrings.FingerprintRenewNote, WizardTheme.SmallFont, WizardTheme.TextSecondary);
        _openPanelButtonFingerprint = MakeButton(WizardStrings.OpenHomeCanvas, WizardButtonKind.Secondary);
        _openPanelButtonFingerprint.Enabled = false;
        _openPanelButtonFingerprint.Click += (_, _) => OpenPanelEditorFromFingerprint();
        foreach (var control in new Control[]
                 {
                     _fingerprintStepsTitleLabel, _fingerprintStep1Row, _fingerprintStep2Row, _fingerprintStep3Row,
                     _fingerprintRenewLabel, _openPanelButtonFingerprint,
                 })
        {
            _fingerprintStepsCard.Controls.Add(control);
        }
        content.Controls.Add(_fingerprintStepsCard);

        _fingerprintLegacyBox = MakeMultilineBox(WizardTheme.MonoSmallFont);
        _fingerprintLegacyBox.AccessibleName = WizardStrings.FingerprintLegacyShow;
        _fingerprintLegacySection = new CollapsibleSection(
            WizardStrings.FingerprintLegacyShow,
            WizardStrings.FingerprintLegacyHide,
            WizardStrings.FingerprintLegacyAccessible,
            _fingerprintLegacyBox,
            bodyLogicalHeight: 120);
        _fingerprintLegacySection.ExpandedChanged += (_, _) => _pages[PageFingerprint].Relayout();
        content.Controls.Add(_fingerprintLegacySection);

        page.LayoutPageContent = LayoutFingerprintPage;
        return page;
    }

    private WizardPage BuildNextStepsPage()
    {
        var page = NewPage();
        var content = page.Content;

        _nextActionBanner = new StatusBanner { Font = WizardTheme.BodyFont };
        _nextActionBanner.Set(BannerKind.Info, WizardStrings.WhatToDoNow, WizardStrings.NextAction, BadgeKind.Action, WizardStrings.BadgeAction);
        content.Controls.Add(_nextActionBanner);

        _nextWidgetCard = MakeCard();
        _nextWidgetTitleLabel = MakeLabel(WizardStrings.InstallWidgetDataTitle, WizardTheme.SectionFont, WizardTheme.TextPrimary);
        _nextAddressLabel = MakeLabel(WizardStrings.AddressLabel, WizardTheme.SmallBoldFont, WizardTheme.TextPrimary);
        _nextAddressBox = MakeTextBox(readOnly: true, font: WizardTheme.MonoSmallFont);
        _nextAddressBox.AccessibleName = WizardStrings.AccessibleAddress;
        _nextAddressFrame = new FieldFrame(_nextAddressBox);
        _copyNextAddressButton = MakeButton(WizardStrings.CopyAddress, WizardButtonKind.Secondary);
        _copyNextAddressButton.Click += (_, _) => CopyToClipboardAndReport(_nextAddressBox.Text, WizardStrings.InstallAddressCopied);
        _nextTokenLabel = MakeLabel(WizardStrings.TokenLabel, WizardTheme.SmallBoldFont, WizardTheme.TextPrimary);
        _nextTokenBox = MakeTextBox(readOnly: true, maxLength: 64, font: WizardTheme.MonoSmallFont);
        _nextTokenBox.ShortcutsEnabled = false;
        _nextTokenBox.AccessibleName = WizardStrings.AccessibleTokenMasked;
        _nextTokenFrame = new FieldFrame(_nextTokenBox);
        _copyNextTokenButton = MakeButton(WizardStrings.CopyToken, WizardButtonKind.Secondary);
        _copyNextTokenButton.Click += (_, _) => CopyTokenToClipboard();
        _nextTokenHintLabel = MakeLabel("", WizardTheme.SmallFont, WizardTheme.TextSecondary);
        _nextFingerprintLabel = MakeLabel(WizardStrings.FingerprintOptionLabel, WizardTheme.SmallBoldFont, WizardTheme.TextPrimary);
        _nextFingerprintBox = MakeTextBox(readOnly: true, mono: true, font: WizardTheme.MonoSmallFont);
        _nextFingerprintBox.AccessibleName = WizardStrings.AccessibleFingerprint;
        _nextFingerprintFrame = new FieldFrame(_nextFingerprintBox);
        _copyNextFingerprintButton = MakeButton(WizardStrings.CopyFingerprint, WizardButtonKind.Secondary);
        _copyNextFingerprintButton.Click += (_, _) => CopyToClipboardAndReport(_nextFingerprintBox.Text, WizardStrings.InstallFingerprintClipboard);
        foreach (var control in new Control[]
                 {
                     _nextWidgetTitleLabel, _nextAddressLabel, _nextAddressFrame, _copyNextAddressButton,
                     _nextTokenLabel, _nextTokenFrame, _copyNextTokenButton, _nextTokenHintLabel,
                     _nextFingerprintLabel, _nextFingerprintFrame, _copyNextFingerprintButton,
                 })
        {
            _nextWidgetCard.Controls.Add(control);
        }
        content.Controls.Add(_nextWidgetCard);

        _finalVerifyCard = MakeCard();
        _finalVerifyTitleLabel = MakeLabel(WizardStrings.NextVerifyTitle, WizardTheme.SectionFont, WizardTheme.TextPrimary);
        _finalVerifyDescriptionLabel = MakeLabel(WizardStrings.NextFinalVerifyDescription, WizardTheme.SmallFont, WizardTheme.TextSecondary);
        _finalVerifyButton = MakeButton(WizardStrings.RunVerify, WizardButtonKind.Primary);
        _finalVerifyButton.Click += (_, _) => _ = SafeAsync(RunFinalPageVerifyAsync);
        _openPanelButtonNext = MakeButton(WizardStrings.OpenHomeCanvas, WizardButtonKind.Secondary);
        _openPanelButtonNext.Click += (_, _) => OpenPanelEditorFromNext();
        _finalVerifyBox = MakeMultilineBox(WizardTheme.SmallFont);
        _finalVerifyBox.AccessibleName = WizardStrings.NextVerifyTitle;
        _finalVerifyFrame = new FieldFrame(_finalVerifyBox, multiline: true);
        foreach (var control in new Control[]
                 {
                     _finalVerifyTitleLabel, _finalVerifyDescriptionLabel, _finalVerifyButton,
                     _openPanelButtonNext, _finalVerifyFrame,
                 })
        {
            _finalVerifyCard.Controls.Add(control);
        }
        content.Controls.Add(_finalVerifyCard);

        page.LayoutPageContent = LayoutNextStepsPage;
        return page;
    }

    private WizardPage BuildStepsPage()
    {
        var page = NewPage();
        var content = page.Content;

        _stepsActionBanner = new StatusBanner { Font = WizardTheme.BodyFont };
        _stepsActionBanner.Set(BannerKind.Info, WizardStrings.WhatToDoNow, WizardStrings.StepsAction, BadgeKind.Action, WizardStrings.BadgeAction);
        content.Controls.Add(_stepsActionBanner);

        _stepsChecklistCard = MakeCard();
        _stepsChecklistTitleLabel = MakeLabel(WizardStrings.StepsChecklistTitle, WizardTheme.SectionFont, WizardTheme.TextPrimary);
        _stepsProgressLabel = MakeLabel(WizardStrings.StepsProgress(0, 7), WizardTheme.SmallBoldFont, WizardTheme.TextSecondary);
        _stepsChecklistCard.Controls.Add(_stepsChecklistTitleLabel);
        _stepsChecklistCard.Controls.Add(_stepsProgressLabel);
        _stepItems = new[]
        {
            CreateStepItem(StepImportance.Required, WizardStrings.BadgeRequired, WizardStrings.StepDartTitle, WizardStrings.StepDartDetail),
            CreateStepItem(StepImportance.Required, WizardStrings.BadgeRequired, WizardStrings.StepOpenTitle, WizardStrings.StepOpenDetail("http://<IP_PI>:8090")),
            CreateStepItem(StepImportance.Recommended, WizardStrings.BadgeRecommended, WizardStrings.StepInstallTitle, WizardStrings.StepInstallDetail),
            CreateStepItem(StepImportance.Required, WizardStrings.BadgeRequired, WizardStrings.StepTileTitle, WizardStrings.StepTileDetail("https://<IP_PC>:<porta>")),
            CreateStepItem(StepImportance.Recommended, WizardStrings.BadgeRecommended, WizardStrings.StepCheckTitle, WizardStrings.StepCheckDetail),
            CreateStepItem(StepImportance.Optional, WizardStrings.BadgeOptional, WizardStrings.StepCleanupTitle, WizardStrings.StepCleanupDetail),
            CreateStepItem(StepImportance.Optional, WizardStrings.BadgeOptional, WizardStrings.StepSummaryTitle, WizardStrings.StepSummaryDetail),
        };
        foreach (var item in _stepItems)
            _stepsChecklistCard.Controls.Add(item);
        content.Controls.Add(_stepsChecklistCard);

        _stepsSummaryCard = MakeCard();
        _stepsSummaryTitleLabel = MakeLabel(WizardStrings.StepsSummaryCardTitle, WizardTheme.SectionFont, WizardTheme.TextPrimary);
        _nextStepsBox = MakeMultilineBox(WizardTheme.SmallFont);
        _nextStepsBox.AccessibleName = WizardStrings.AccessibleNextSteps;
        _stepsSummarySection = new CollapsibleSection(
            WizardStrings.StepsSummaryShow,
            WizardStrings.StepsSummaryHide,
            WizardStrings.StepsSummaryAccessible,
            _nextStepsBox,
            bodyLogicalHeight: 260);
        _stepsSummarySection.ExpandedChanged += (_, _) => _pages[PageSteps].Relayout();
        _copySummaryButton = MakeButton(WizardStrings.CopySummary, WizardButtonKind.Primary);
        _copySummaryButton.Click += (_, _) => CopyToClipboardAndReport(_nextStepsBox.Text, WizardStrings.InstallSummaryCopied);
        _openPanelButtonSteps = MakeButton(WizardStrings.OpenHomeCanvas, WizardButtonKind.Secondary);
        _openPanelButtonSteps.Click += (_, _) => OpenPanelEditorFromNext();
        _goMaintenanceButton = MakeButton(WizardStrings.GoToMaintenance, WizardButtonKind.Secondary);
        _goMaintenanceButton.Click += (_, _) => ShowPage(PageMaintenance);
        foreach (var control in new Control[]
                 {
                     _stepsSummaryTitleLabel, _stepsSummarySection, _copySummaryButton,
                     _openPanelButtonSteps, _goMaintenanceButton,
                 })
        {
            _stepsSummaryCard.Controls.Add(control);
        }
        content.Controls.Add(_stepsSummaryCard);

        page.LayoutPageContent = LayoutStepsPage;
        return page;
    }

    private WizardStepItem CreateStepItem(StepImportance importance, string badge, string title, string detail)
    {
        var item = new WizardStepItem { Font = WizardTheme.BodyFont, BackColor = WizardTheme.Surface };
        item.Configure(importance, badge, title, detail);
        item.CheckedChanged += OnStepCheckedChanged;
        return item;
    }


    private WizardPage BuildMaintenancePage()
    {
        var page = NewPage();
        var content = page.Content;

        _maintActionBanner = new StatusBanner { Font = WizardTheme.BodyFont };
        _maintActionBanner.Set(BannerKind.Info, WizardStrings.WhatToDoNow, WizardStrings.MaintAction, BadgeKind.Optional, WizardStrings.BadgeOptional);
        content.Controls.Add(_maintActionBanner);

        _maintInfoCard = MakeCard();
        _maintInfoLabel = MakeLabel("", WizardTheme.SmallFont, WizardTheme.TextSecondary);
        _maintInfoCard.Controls.Add(_maintInfoLabel);
        content.Controls.Add(_maintInfoCard);

        _maintActionsCard = MakeCard();
        _maintActionsTitleLabel = MakeLabel(WizardStrings.MaintActionsTitle, WizardTheme.SectionFont, WizardTheme.TextPrimary);
        _maintVerifyButton = MakeButton(WizardStrings.MaintVerify, WizardButtonKind.Secondary);
        _maintVerifyButton.Click += (_, _) => _ = SafeAsync(RunMaintenanceVerifyAsync);
        _maintRotateTokenButton = MakeButton(WizardStrings.MaintRotateToken, WizardButtonKind.Secondary);
        _maintRotateTokenButton.Click += (_, _) => _ = SafeAsync(RotateTokenAsync);
        _maintRenewCertButton = MakeButton(WizardStrings.MaintRenewCert, WizardButtonKind.Secondary);
        _maintRenewCertButton.Click += (_, _) => _ = SafeAsync(RenewServerCertificateAsync);
        _maintRestartPawnIoButton = MakeButton(WizardStrings.MaintRestartPawnIo, WizardButtonKind.Secondary);
        _maintRestartPawnIoButton.Click += (_, _) => _ = SafeAsync(RestartPawnIoAsync);
        _maintGoToFingerprintButton = MakeButton(WizardStrings.MaintGoFingerprint, WizardButtonKind.Secondary);
        _maintGoToFingerprintButton.Click += (_, _) => ShowPage(PageFingerprint);
        foreach (var control in new Control[]
                 {
                     _maintActionsTitleLabel, _maintVerifyButton, _maintRotateTokenButton, _maintRenewCertButton,
                     _maintRestartPawnIoButton, _maintGoToFingerprintButton,
                 })
        {
            _maintActionsCard.Controls.Add(control);
        }
        content.Controls.Add(_maintActionsCard);

        _maintTokenCard = MakeCard();
        _maintTokenTitleLabel = MakeLabel(WizardStrings.MaintTokenCardTitle, WizardTheme.SectionFont, WizardTheme.TextPrimary);
        _maintTokenLabel = MakeLabel(WizardStrings.TokenLabel, WizardTheme.SmallBoldFont, WizardTheme.TextPrimary);
        _maintTokenBox = MakeTextBox(readOnly: true, maxLength: 64, font: WizardTheme.MonoSmallFont);
        _maintTokenBox.ShortcutsEnabled = false;
        _maintTokenBox.AccessibleName = WizardStrings.AccessibleMaintToken;
        _maintTokenFrame = new FieldFrame(_maintTokenBox);
        _copyMaintTokenButton = MakeButton(WizardStrings.CopyToken, WizardButtonKind.Secondary);
        _copyMaintTokenButton.Click += (_, _) => CopyTokenToClipboard();
        _maintTokenHintLabel = MakeLabel("", WizardTheme.SmallFont, WizardTheme.TextSecondary);
        _maintBanner = new StatusBanner { Font = WizardTheme.BodyFont };
        foreach (var control in new Control[]
                 {
                     _maintTokenTitleLabel, _maintTokenLabel, _maintTokenFrame, _copyMaintTokenButton,
                     _maintTokenHintLabel, _maintBanner,
                 })
        {
            _maintTokenCard.Controls.Add(control);
        }
        content.Controls.Add(_maintTokenCard);

        _maintDangerCard = MakeCard();
        _maintDangerCard.BorderColor = WizardTheme.ErrorBorder;
        _maintDangerTitleLabel = MakeLabel(WizardStrings.MaintDangerTitle, WizardTheme.SectionFont, WizardTheme.ErrorText);
        _maintRemoveDataCheck = new WizardCheckBox
        {
            Text = WizardStrings.MaintRemoveDataCheck,
            Font = WizardTheme.BodyFont,
            BackColor = WizardTheme.Surface,
            AccessibleRole = AccessibleRole.CheckButton,
        };
        _maintUninstallButton = MakeButton(WizardStrings.MaintUninstall, WizardButtonKind.DangerOutline);
        _maintUninstallButton.Click += (_, _) => _ = SafeAsync(UninstallHostAsync);
        _maintDangerCard.Controls.Add(_maintDangerTitleLabel);
        _maintDangerCard.Controls.Add(_maintRemoveDataCheck);
        _maintDangerCard.Controls.Add(_maintUninstallButton);
        content.Controls.Add(_maintDangerCard);

        _maintLogBox = MakeMultilineBox(WizardTheme.MonoSmallFont);
        _maintLogBox.AccessibleName = WizardStrings.MaintLogTitle;
        _maintLogSection = new CollapsibleSection(
            WizardStrings.TechnicalDetailsHeader,
            WizardStrings.TechnicalDetailsHeader,
            WizardStrings.TechnicalDetailsAccessible,
            _maintLogBox,
            bodyLogicalHeight: 190);
        _maintLogSection.ExpandedChanged += (_, _) => _pages[PageMaintenance].Relayout();
        content.Controls.Add(_maintLogSection);

        page.LayoutPageContent = LayoutMaintenancePage;
        return page;
    }
}
