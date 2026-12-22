using System.Drawing;
using System.Windows.Forms;

namespace PFMonitor.Setup;

internal enum WizardDialogKind
{
    Info,
    Success,
    Warning,
    Error,
}

/// <summary>
/// Finestra modale coerente con il wizard (#45): titolo = decisione, conseguenze chiare,
/// eventuali dettagli tecnici in blocco separato, pulsante predefinito Annulla/Chiudi.
/// </summary>
internal sealed class WizardDialog : Form
{
    private readonly Label _headlineLabel = new();
    private readonly Label _messageLabel = new();
    private readonly TextBox _detailsBox = new();
    private readonly FieldFrame? _detailsFrame;
    private readonly WizardButton _confirmButton = new();
    private readonly WizardButton _cancelButton = new();
    private readonly Icon _icon;
    private readonly string _headline;
    private readonly string _message;
    private readonly string? _details;
    private readonly string _confirmText;
    private readonly bool _confirmMode;
    private readonly WizardDialogKind _kind;
    private readonly bool _destructive;
    private bool _layouting;

    internal WizardDialog(
        string title,
        string headline,
        string message,
        string? details,
        string confirmText,
        string? cancelText,
        bool confirmMode,
        WizardDialogKind kind,
        bool destructive)
    {
        _headline = headline;
        _message = message;
        _details = string.IsNullOrWhiteSpace(details) ? null : details;
        _confirmText = confirmText;
        _confirmMode = confirmMode;
        _kind = kind;
        _destructive = destructive;
        _icon = WizardTheme.CreateAppIcon();

        Text = title;
        Icon = _icon;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = WizardTheme.BodyFont;
        BackColor = WizardTheme.WindowBack;
        AccessibleName = title;
        AccessibleDescription = message;
        KeyPreview = true;

        _headlineLabel.AutoSize = false;
        _headlineLabel.UseMnemonic = false;
        _headlineLabel.Font = WizardTheme.DialogTitleFont;
        _headlineLabel.ForeColor = _kind switch
        {
            WizardDialogKind.Error => WizardTheme.ErrorText,
            WizardDialogKind.Warning => WizardTheme.WarningText,
            WizardDialogKind.Success => WizardTheme.SuccessText,
            _ => WizardTheme.TextPrimary,
        };
        _headlineLabel.Text = headline;
        _headlineLabel.AccessibleRole = AccessibleRole.StaticText;
        Controls.Add(_headlineLabel);

        _messageLabel.AutoSize = false;
        _messageLabel.UseMnemonic = false;
        _messageLabel.Font = WizardTheme.BodyFont;
        _messageLabel.ForeColor = WizardTheme.TextPrimary;
        _messageLabel.Text = message;
        Controls.Add(_messageLabel);

        if (_details is not null)
        {
            _detailsBox.Multiline = true;
            _detailsBox.ReadOnly = true;
            _detailsBox.WordWrap = true;
            _detailsBox.ScrollBars = ScrollBars.Vertical;
            _detailsBox.Font = WizardTheme.MonoSmallFont;
            _detailsBox.BackColor = WizardTheme.Surface;
            _detailsBox.ForeColor = WizardTheme.TextPrimary;
            _detailsBox.Text = _details.Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", Environment.NewLine);
            _detailsBox.TabStop = true;
            _detailsBox.AccessibleName = WizardStrings.DialogDetailsAccessibleName;
            _detailsFrame = new FieldFrame(_detailsBox, multiline: true);
            Controls.Add(_detailsFrame);
        }

        _confirmButton.Kind = _destructive ? WizardButtonKind.DangerFilled : WizardButtonKind.Primary;
        _confirmButton.Text = confirmText;
        _confirmButton.BackColor = WizardTheme.WindowBack;
        _confirmButton.Click += (_, _) =>
        {
            DialogResult = DialogResult.Yes;
            Close();
        };
        _confirmButton.Visible = _confirmMode;
        Controls.Add(_confirmButton);

        _cancelButton.Kind = WizardButtonKind.Secondary;
        _cancelButton.Text = confirmMode ? cancelText ?? WizardStrings.DialogCancel : WizardStrings.DialogClose;
        _cancelButton.BackColor = WizardTheme.WindowBack;
        _cancelButton.DialogResult = DialogResult.Cancel;
        _cancelButton.Click += (_, _) => Close();
        Controls.Add(_cancelButton);

        // Impostazione sicura: Invio e Esc attivano Annulla/Chiudi, mai l'azione delicata.
        AcceptButton = _cancelButton;
        CancelButton = _cancelButton;
        Shown += (_, _) => _cancelButton.Focus();

        LayoutDialog();
    }

    internal bool ConfirmMode => _confirmMode;
    internal bool Destructive => _destructive;
    internal WizardButton ConfirmButtonControl => _confirmButton;
    internal WizardButton CancelButtonControl => _cancelButton;
    internal FieldFrame? DetailsFrame => _detailsFrame;
    internal bool InvokeDefault => AcceptButton == _cancelButton && CancelButton == _cancelButton;

    internal static bool Confirm(
        IWin32Window owner,
        string title,
        string headline,
        string message,
        string confirmText,
        string? details = null,
        bool destructive = false)
    {
        using var dialog = new WizardDialog(title, headline, message, details, confirmText, WizardStrings.DialogCancel, confirmMode: true, destructive ? WizardDialogKind.Warning : WizardDialogKind.Info, destructive);
        return dialog.ShowDialog(owner) == DialogResult.Yes;
    }

    internal static void ShowMessage(
        IWin32Window owner,
        string title,
        string message,
        WizardDialogKind kind = WizardDialogKind.Info,
        string? headline = null,
        string? details = null)
    {
        using var dialog = new WizardDialog(title, headline ?? title, message, details, WizardStrings.DialogClose, cancelText: null, confirmMode: false, kind, destructive: false);
        dialog.ShowDialog(owner);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        LayoutDialog();
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        LayoutDialog();
    }

    private void LayoutDialog()
    {
        if (_layouting)
            return;
        _layouting = true;
        try
        {
            LayoutDialogCore();
        }
        finally
        {
            _layouting = false;
        }
    }

    private void LayoutDialogCore()
    {
        var scale = WizardTheme.ScaleOf(this);
        int S(int value) => (int)Math.Round(value * scale, MidpointRounding.AwayFromZero);
        var workArea = (Owner is not null ? Screen.FromControl(Owner) : Screen.PrimaryScreen)?.WorkingArea ?? new Rectangle(0, 0, 1024, 768);
        var maxWidth = Math.Max(S(420), Math.Min(S(680), workArea.Width - S(48)));
        var width = Math.Min(S(640), maxWidth);
        var pad = S(24);
        var gap = S(10);
        var buttonHeight = S(38);
        var buttonGap = S(10);
        var contentWidth = Math.Max(S(200), width - pad * 2);

        var headlineHeight = Measure(_headline, _headlineLabel.Font, contentWidth);
        var messageHeight = Measure(_message, _messageLabel.Font, contentWidth);
        var detailsHeight = 0;
        if (_details is not null)
        {
            var lines = _details.Split('\n').Length;
            var lineHeight = Math.Max(S(16), _detailsBox.Font.Height + S(2));
            detailsHeight = Math.Clamp(lines * lineHeight + S(24), S(64), S(150));
        }

        _confirmButton.Font = WizardTheme.BodyFont;
        _cancelButton.Font = WizardTheme.BodyFont;
        var confirmWidth = Math.Max(S(110), _confirmButton.MeasureContentWidth() + S(10));
        var cancelWidth = Math.Max(S(110), _cancelButton.MeasureContentWidth() + S(10));
        var buttonsWidth = _confirmMode ? confirmWidth + buttonGap + cancelWidth : cancelWidth;
        width = Math.Max(width, buttonsWidth + pad * 2);
        contentWidth = Math.Max(S(200), width - pad * 2);

        var y = pad;
        _headlineLabel.Bounds = new Rectangle(pad, y, contentWidth, headlineHeight + S(2));
        y += headlineHeight + gap;
        _messageLabel.Bounds = new Rectangle(pad, y, contentWidth, messageHeight + S(2));
        y += messageHeight;
        if (_detailsFrame is not null)
        {
            y += S(14);
            _detailsFrame.Bounds = new Rectangle(pad, y, contentWidth, detailsHeight);
            y += detailsHeight;
        }
        y += S(20);

        var buttonY = y;
        if (_confirmMode)
        {
            var confirmX = width - pad - cancelWidth - buttonGap - confirmWidth;
            _confirmButton.Bounds = new Rectangle(confirmX, buttonY, confirmWidth, buttonHeight);
            _confirmButton.Visible = true;
            _confirmButton.TabIndex = 1;
        }
        _cancelButton.Bounds = new Rectangle(width - pad - cancelWidth, buttonY, cancelWidth, buttonHeight);
        _cancelButton.TabIndex = _confirmMode ? 2 : 1;
        if (_detailsBox is not null)
            _detailsBox.TabIndex = 0;

        var height = buttonY + buttonHeight + pad;
        var maxHeight = Math.Max(S(220), workArea.Height - S(48));
        var target = new Size(width, Math.Min(height, maxHeight));
        if (ClientSize != target)
            ClientSize = target;
        AutoScroll = height > maxHeight;
    }

    private static int Measure(string text, Font font, int width)
    {
        if (string.IsNullOrEmpty(text))
            return 0;
        return TextRenderer.MeasureText(text, font, new Size(Math.Max(1, width), int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _icon.Dispose();
        base.Dispose(disposing);
    }
}
