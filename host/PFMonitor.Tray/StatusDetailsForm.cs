using PFMonitor.Tray.Core;

namespace PFMonitor.Tray;

internal sealed class StatusDetailsForm : Form
{
    private static readonly Color OkColor = Color.FromArgb(20, 110, 45);
    private static readonly Color ErrorColor = Color.FromArgb(170, 30, 30);
    private static readonly Color WarnColor = Color.FromArgb(150, 95, 0);
    private static readonly Color NeutralColor = Color.FromArgb(55, 65, 80);
    private static readonly Color PanelBack = Color.FromArgb(248, 249, 252);

    private readonly Func<ServiceStatusSnapshot> _refresh;
    private readonly Label _headlineLabel = new();
    private readonly Label _detailsLabel = new();
    private readonly Label _descriptionLabel = new();
    private readonly Label _securityLabel = new();
    private readonly Label _manualHintLabel = new();
    private readonly Button _wizardButton = new();
    private readonly Button _servicesButton = new();
    private readonly Button _refreshButton = new();
    private readonly Button _closeButton = new();
    private ServiceStatusSnapshot _snapshot;

    public StatusDetailsForm(
        ServiceStatusSnapshot initial,
        Func<ServiceStatusSnapshot> refresh,
        Action openWizard,
        Action openServices)
    {
        _snapshot = initial ?? throw new ArgumentNullException(nameof(initial));
        _refresh = refresh ?? throw new ArgumentNullException(nameof(refresh));

        Text = "PFMonitor — Stato del servizio HomeCanvasPcStats";
        ClientSize = new Size(640, 410);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = PanelBack;
        Font = new Font("Segoe UI", 9.5F);
        AutoScaleMode = AutoScaleMode.Dpi;

        _headlineLabel.AutoSize = false;
        _headlineLabel.Location = new Point(20, 16);
        _headlineLabel.Size = new Size(600, 28);
        _headlineLabel.Font = new Font("Segoe UI", 12F, FontStyle.Bold);
        _headlineLabel.ForeColor = NeutralColor;
        Controls.Add(_headlineLabel);

        _detailsLabel.AutoSize = false;
        _detailsLabel.Location = new Point(20, 52);
        _detailsLabel.Size = new Size(600, 86);
        _detailsLabel.BorderStyle = BorderStyle.FixedSingle;
        _detailsLabel.BackColor = Color.White;
        _detailsLabel.Padding = new Padding(8);
        Controls.Add(_detailsLabel);

        _descriptionLabel.AutoSize = false;
        _descriptionLabel.Location = new Point(20, 152);
        _descriptionLabel.Size = new Size(600, 58);
        _descriptionLabel.ForeColor = Color.FromArgb(35, 35, 40);
        Controls.Add(_descriptionLabel);

        _securityLabel.AutoSize = false;
        _securityLabel.Location = new Point(20, 224);
        _securityLabel.Size = new Size(600, 48);
        _securityLabel.ForeColor = Color.FromArgb(70, 80, 95);
        _securityLabel.Text = ServiceStatusPolicy.SecurityNote;
        Controls.Add(_securityLabel);

        _manualHintLabel.AutoSize = false;
        _manualHintLabel.Location = new Point(20, 280);
        _manualHintLabel.Size = new Size(600, 42);
        _manualHintLabel.ForeColor = Color.FromArgb(70, 80, 95);
        _manualHintLabel.Text = ServiceStatusPolicy.ManualCheckHint;
        Controls.Add(_manualHintLabel);

        _wizardButton.Text = "Apri wizard di manutenzione...";
        _wizardButton.Location = new Point(20, 348);
        _wizardButton.Size = new Size(230, 34);
        _wizardButton.Click += (_, _) => openWizard();
        Controls.Add(_wizardButton);

        _servicesButton.Text = "Apri Servizi Windows";
        _servicesButton.Location = new Point(258, 348);
        _servicesButton.Size = new Size(170, 34);
        _servicesButton.Click += (_, _) => openServices();
        Controls.Add(_servicesButton);

        _refreshButton.Text = "Aggiorna";
        _refreshButton.Location = new Point(436, 348);
        _refreshButton.Size = new Size(100, 34);
        _refreshButton.Click += (_, _) => RefreshFromSource();
        Controls.Add(_refreshButton);

        _closeButton.Text = "Chiudi";
        _closeButton.Location = new Point(544, 348);
        _closeButton.Size = new Size(76, 34);
        _closeButton.Click += (_, _) => Close();
        Controls.Add(_closeButton);
        CancelButton = _closeButton;

        UpdateSnapshot(initial);
    }

    internal string HeadlineText => _headlineLabel.Text;
    internal string DetailsText => _detailsLabel.Text;
    internal string DescriptionText => _descriptionLabel.Text;
    internal string SecurityText => _securityLabel.Text;
    internal string ManualHintText => _manualHintLabel.Text;
    internal Button WizardButton => _wizardButton;
    internal Button ServicesButton => _servicesButton;
    internal Button RefreshButton => _refreshButton;
    internal Button CloseButton => _closeButton;

    public void UpdateSnapshot(ServiceStatusSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        _snapshot = snapshot;
        if (IsDisposed)
            return;
        _headlineLabel.Text = ServiceStatusPolicy.Label(snapshot.Kind);
        _headlineLabel.ForeColor = snapshot.Kind switch
        {
            ServiceStatusKind.Running => OkColor,
            ServiceStatusKind.Stopped => ErrorColor,
            ServiceStatusKind.NotInstalled => NeutralColor,
            ServiceStatusKind.Unavailable => ErrorColor,
            _ => WarnColor,
        };
        _detailsLabel.Text = string.Join(Environment.NewLine, ServiceStatusPolicy.DetailLines(snapshot));
        _descriptionLabel.Text = ServiceStatusPolicy.Description(snapshot.Kind);
    }

    private void RefreshFromSource()
    {
        ServiceStatusSnapshot snapshot;
        try
        {
            snapshot = _refresh();
        }
        catch
        {
            snapshot = ServiceStatusSnapshot.UnavailableAt(DateTimeOffset.UtcNow);
        }
        UpdateSnapshot(snapshot);
    }
}
