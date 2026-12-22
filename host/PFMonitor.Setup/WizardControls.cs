using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PFMonitor.Setup;

internal enum BannerKind
{
    Info,
    Success,
    Warning,
    Error,
}

internal enum RowState
{
    Ok,
    Info,
    Warning,
    Error,
}

internal enum WizardButtonKind
{
    Primary,
    Secondary,
    DangerOutline,
    DangerFilled,
    Link,
}

internal enum ButtonGlyph
{
    None,
    ChevronRight,
    ChevronDown,
}

internal static class WizardIcons
{
    public static (Color Back, Color Border, Color Icon, Color Text) ColorsFor(BannerKind kind) => kind switch
    {
        BannerKind.Success => (WizardTheme.SuccessBack, WizardTheme.SuccessBorder, WizardTheme.Success, WizardTheme.SuccessText),
        BannerKind.Warning => (WizardTheme.WarningBack, WizardTheme.WarningBorder, WizardTheme.Warning, WizardTheme.WarningText),
        BannerKind.Error => (WizardTheme.ErrorBack, WizardTheme.ErrorBorder, WizardTheme.Error, WizardTheme.ErrorText),
        _ => (WizardTheme.InfoBack, WizardTheme.InfoBorder, WizardTheme.Accent, WizardTheme.InfoText),
    };

    public static RowState ToRowState(BannerKind kind) => kind switch
    {
        BannerKind.Success => RowState.Ok,
        BannerKind.Warning => RowState.Warning,
        BannerKind.Error => RowState.Error,
        _ => RowState.Info,
    };

    public static void DrawStatusGlyph(Graphics graphics, RectangleF bounds, RowState state, Color color, float scale)
    {
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var background = new SolidBrush(color);
        graphics.FillEllipse(background, bounds);
        var stroke = Math.Max(1.6f, bounds.Width * 0.12f);
        using var pen = new Pen(Color.White, stroke)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round,
        };
        var cx = bounds.X + bounds.Width / 2f;
        var cy = bounds.Y + bounds.Height / 2f;
        var unit = bounds.Width / 20f;
        switch (state)
        {
            case RowState.Ok:
                graphics.DrawLines(pen, new[]
                {
                    new PointF(cx - 5f * unit, cy + 0.2f * unit),
                    new PointF(cx - 1.4f * unit, cy + 4f * unit),
                    new PointF(cx + 5.4f * unit, cy - 3.6f * unit),
                });
                break;
            case RowState.Error:
                graphics.DrawLine(pen, cx - 4f * unit, cy - 4f * unit, cx + 4f * unit, cy + 4f * unit);
                graphics.DrawLine(pen, cx + 4f * unit, cy - 4f * unit, cx - 4f * unit, cy + 4f * unit);
                break;
            case RowState.Warning:
                graphics.DrawLine(pen, cx, cy - 4.8f * unit, cx, cy + 0.8f * unit);
                using (var dot = new SolidBrush(Color.White))
                    graphics.FillEllipse(dot, cx - 1.25f * unit, cy + 3.1f * unit, 2.5f * unit, 2.5f * unit);
                break;
            default:
                using (var dot = new SolidBrush(Color.White))
                {
                    graphics.FillEllipse(dot, cx - 1.25f * unit, cy - 5f * unit, 2.5f * unit, 2.5f * unit);
                    graphics.FillEllipse(dot, cx - 1.25f * unit, cy - 1.3f * unit, 2.5f * unit, 6.3f * unit);
                }
                break;
        }
    }

    public static Size MeasureBadge(string text, Font font, float scale)
    {
        var measured = TextRenderer.MeasureText(text, font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        return new Size(measured.Width + (int)Math.Round(14 * scale), measured.Height + (int)Math.Round(6 * scale));
    }

    public static Size DrawBadge(Graphics graphics, int x, int y, string text, Font font, BadgeKind kind, float scale)
    {
        var size = MeasureBadge(text, font, scale);
        var (back, fore, _) = WizardTheme.BannerColors(kind);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = WizardTheme.RoundedRect(new RectangleF(x, y, size.Width, size.Height), size.Height / 2f))
        using (var fill = new SolidBrush(back))
            graphics.FillPath(fill, path);
        TextRenderer.DrawText(graphics, text, font, new Rectangle(x, y, size.Width, size.Height), fore, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        return size;
    }

    public static void DrawChevron(Graphics graphics, RectangleF rect, Color color, bool down, float stroke)
    {
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(color, stroke)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round,
        };
        var cx = rect.X + rect.Width / 2f;
        var cy = rect.Y + rect.Height / 2f;
        var w = rect.Width * 0.28f;
        var h = rect.Height * 0.16f;
        if (down)
        {
            graphics.DrawLines(pen, new[]
            {
                new PointF(cx - w, cy - h),
                new PointF(cx, cy + h),
                new PointF(cx + w, cy - h),
            });
        }
        else
        {
            graphics.DrawLines(pen, new[]
            {
                new PointF(cx - h, cy - w),
                new PointF(cx + h, cy),
                new PointF(cx - h, cy + w),
            });
        }
    }

    public static void DrawCheck(Graphics graphics, RectangleF rect, Color color, float stroke)
    {
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(color, stroke)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round,
        };
        var cx = rect.X + rect.Width / 2f;
        var cy = rect.Y + rect.Height / 2f;
        var u = rect.Width / 10f;
        graphics.DrawLines(pen, new[]
        {
            new PointF(cx - 2.4f * u, cy + 0.2f * u),
            new PointF(cx - 0.6f * u, cy + 2f * u),
            new PointF(cx + 2.6f * u, cy - 2f * u),
        });
    }
}

/// <summary>Casella di controllo con testo su più righe e stato focus visibile.</summary>
internal sealed class WizardCheckBox : CheckBox
{
    public WizardCheckBox()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        AutoSize = false;
        Font = WizardTheme.BodyFont;
        BackColor = WizardTheme.Surface;
        ForeColor = WizardTheme.TextPrimary;
        UseMnemonic = false;
        AccessibleRole = AccessibleRole.CheckButton;
    }

    public int MeasureHeight(int width)
    {
        var box = WizardTheme.S(this, 20);
        var gap = WizardTheme.S(this, 10);
        var textWidth = Math.Max(WizardTheme.S(this, 40), width - box - gap);
        var height = TextRenderer.MeasureText(Text, Font, new Size(textWidth, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
        return Math.Max(box, height) + WizardTheme.S(this, 4);
    }

    protected override void OnCheckedChanged(EventArgs e)
    {
        base.OnCheckedChanged(e);
        Invalidate();
    }

    protected override void OnGotFocus(EventArgs e)
    {
        Invalidate();
        base.OnGotFocus(e);
    }

    protected override void OnLostFocus(EventArgs e)
    {
        Invalidate();
        base.OnLostFocus(e);
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Invalidate();
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        AccessibleName = Text;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width <= 0 || Height <= 0)
            return;
        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var scale = WizardTheme.ScaleOf(this);
        if (BackColor.A == 255)
        {
            using var background = new SolidBrush(BackColor);
            graphics.FillRectangle(background, ClientRectangle);
        }
        else if (Parent is not null)
        {
            using var background = new SolidBrush(Parent.BackColor);
            graphics.FillRectangle(background, ClientRectangle);
        }
        var box = WizardTheme.S(this, 20);
        var gap = WizardTheme.S(this, 10);
        var y = WizardTheme.S(this, 2);
        var boxRect = new RectangleF(1.5f, y + 0.5f, box - 2f, box - 2f);
        using (var path = WizardTheme.RoundedRect(boxRect, WizardTheme.S(this, 4)))
        {
            using var fill = new SolidBrush(Checked ? (Enabled ? WizardTheme.Accent : WizardTheme.ControlBorder) : (Enabled ? WizardTheme.Surface : WizardTheme.SurfaceSubtle));
            graphics.FillPath(fill, path);
            using var pen = new Pen(Checked ? WizardTheme.Accent : Enabled ? WizardTheme.ControlBorder : WizardTheme.CardBorder, Math.Max(1f, scale));
            graphics.DrawPath(pen, path);
        }
        if (Checked)
            WizardIcons.DrawCheck(graphics, new RectangleF(boxRect.X, boxRect.Y, boxRect.Width, boxRect.Height), Color.White, Math.Max(1.8f, WizardTheme.SF(this, 2.2f)));
        if (Focused && TabStop)
        {
            var ring = new RectangleF(0f, y - 1f, box + 1f, box + 1f);
            using var path = WizardTheme.RoundedRect(ring, WizardTheme.S(this, 6));
            using var pen = new Pen(WizardTheme.Accent, Math.Max(2f, WizardTheme.SF(this, 1.8f)));
            graphics.DrawPath(pen, path);
        }
        var textX = box + gap;
        var textWidth = Math.Max(1, Width - textX);
        var textColor = Enabled ? WizardTheme.TextPrimary : WizardTheme.TextMuted;
        TextRenderer.DrawText(graphics, Text, Font, new Rectangle(textX, 0, textWidth, Math.Max(1, Height - 1)), textColor, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.Top);
    }
}

/// <summary>Pagina scorrevole con contenuto centrato, margini scalati e layout verticale calcolato.</summary>
internal sealed class WizardPage : Panel
{
    private readonly VScrollBar _scrollBar;
    private readonly HashSet<Control> _wheelHooked = new();
    private bool _layingOut;
    private bool _updatingScroll;
    private int _offset;
    private int _contentX;
    private int _contentTop = 16;
    private int _contentBottom = 24;
    private int _contentWidth = 220;
    private int _contentHeight = 1;

    public WizardPage()
    {
        BackColor = WizardTheme.WindowBack;
        Content = new Panel { BackColor = WizardTheme.WindowBack, TabIndex = 0 };
        Controls.Add(Content);
        _scrollBar = new VScrollBar
        {
            Visible = false,
            TabIndex = 1,
            TabStop = true,
            AccessibleName = "Scorrimento verticale della pagina",
            AccessibleDescription = "Scorre il contenuto della pagina corrente.",
        };
        _scrollBar.ValueChanged += (_, _) =>
        {
            if (_updatingScroll)
                return;
            _offset = _scrollBar.Value;
            PositionContent();
        };
        Controls.Add(_scrollBar);
    }

    public Panel Content { get; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Func<int, int>? LayoutPageContent { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int HorizontalMargin { get; set; } = 24;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int MaxContentWidth { get; set; } = 1120;
    public int ScrollOffset => _offset;
    public bool HasVerticalScroll => _scrollBar.Visible;
    internal VScrollBar ScrollBar => _scrollBar;

    public void Relayout() => PerformLayout();

    public void ScrollToTop() => ScrollTo(0);

    public void ScrollTo(int offset)
    {
        var viewport = Math.Max(1, ClientSize.Height);
        var maxOffset = Math.Max(0, _contentTop + _contentHeight + _contentBottom - viewport);
        _offset = Math.Clamp(offset, 0, maxOffset);
        if (_scrollBar.Visible)
        {
            _updatingScroll = true;
            try
            {
                var maxValue = Math.Max(_scrollBar.Minimum, _scrollBar.Maximum - _scrollBar.LargeChange + 1);
                _scrollBar.Value = Math.Clamp(_offset, _scrollBar.Minimum, maxValue);
                _offset = _scrollBar.Value;
            }
            finally
            {
                _updatingScroll = false;
            }
        }
        PositionContent();
    }

    private void PositionContent()
    {
        var target = new Rectangle(_contentX, _contentTop - _offset, _contentWidth, _contentHeight);
        if (Content.Bounds != target)
            Content.Bounds = target;
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        ScrollFromWheel(e);
        base.OnMouseWheel(e);
    }

    private void ScrollFromWheel(MouseEventArgs e)
    {
        if (!_scrollBar.Visible)
            return;
        var notches = e.Delta / 120f;
        var step = Math.Max(WizardTheme.S(this, 72), _scrollBar.SmallChange * 2);
        var amount = (int)Math.Round(-notches * step);
        if (amount != 0)
            ScrollTo(_offset + amount);
        if (e is HandledMouseEventArgs handled)
            handled.Handled = true;
    }

    private void HookWheel(Control root)
    {
        if (!_wheelHooked.Add(root))
            return;
        root.MouseWheel += OnDescendantMouseWheel;
        foreach (Control child in root.Controls)
            HookWheel(child);
    }

    private void OnDescendantMouseWheel(object? sender, MouseEventArgs e)
    {
        if (e is HandledMouseEventArgs { Handled: true })
            return;
        // Le caselle di testo multiriga con barra propria (log, istruzioni, riepilogo) gestiscono il proprio scorrimento.
        if (sender is TextBox { Multiline: true, ScrollBars: not ScrollBars.None })
            return;
        ScrollFromWheel(e);
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        if (_layingOut || _scrollBar is null)
            return;
        _layingOut = true;
        try
        {
            var scale = WizardTheme.ScaleOf(this);
            int S(int px) => (int)Math.Round(px * scale, MidpointRounding.AwayFromZero);
            var top = S(16);
            var bottom = S(24);
            var margin = S(HorizontalMargin);
            var viewportHeight = Math.Max(1, ClientSize.Height);
            var scrollBarWidth = Math.Max(S(16), SystemInformation.VerticalScrollBarWidth);

            var available = Math.Max(S(160), ClientSize.Width);
            var width = Math.Min(S(MaxContentWidth), Math.Max(S(180), available - margin * 2));
            var height = LayoutPageContent?.Invoke(width) ?? 0;
            var needsScroll = top + height + bottom > viewportHeight;
            if (needsScroll && ClientSize.Width > scrollBarWidth + S(160))
            {
                available = Math.Max(S(160), ClientSize.Width - scrollBarWidth);
                width = Math.Min(S(MaxContentWidth), Math.Max(S(180), available - margin * 2));
                height = LayoutPageContent?.Invoke(width) ?? 0;
                needsScroll = top + height + bottom > viewportHeight;
            }

            _contentX = Math.Max(margin, (available - width) / 2);
            _contentTop = top;
            _contentBottom = bottom;
            _contentWidth = width;
            _contentHeight = Math.Max(1, height);

            var totalHeight = _contentTop + _contentHeight + _contentBottom;
            _scrollBar.Visible = needsScroll;
            if (needsScroll)
            {
                var maxOffset = Math.Max(0, totalHeight - viewportHeight);
                _updatingScroll = true;
                try
                {
                    _scrollBar.Bounds = new Rectangle(ClientSize.Width - scrollBarWidth, 0, scrollBarWidth, viewportHeight);
                    _scrollBar.Minimum = 0;
                    _scrollBar.Maximum = Math.Max(1, totalHeight - 1);
                    _scrollBar.LargeChange = Math.Max(1, Math.Min(viewportHeight, Math.Max(1, totalHeight - 1)));
                    _scrollBar.SmallChange = Math.Max(1, S(40));
                    var maxValue = Math.Max(_scrollBar.Minimum, _scrollBar.Maximum - _scrollBar.LargeChange + 1);
                    _offset = Math.Clamp(_offset, 0, Math.Min(maxOffset, maxValue));
                    _scrollBar.Value = Math.Clamp(_offset, _scrollBar.Minimum, maxValue);
                    _offset = _scrollBar.Value;
                }
                finally
                {
                    _updatingScroll = false;
                }
            }
            else
            {
                _offset = 0;
            }

            PositionContent();
            ApplyTabOrder(Content);
            HookWheel(Content);
        }
        finally
        {
            _layingOut = false;
        }
    }

    private static bool IsTabFocusable(Control control)
        => control.TabStop && control.Enabled &&
           (control is ButtonBase || control is TextBoxBase || control is ComboBox || control is NumericUpDown || control is LinkLabel);

    private static bool IsLeafInteractive(Control control)
        => control is ButtonBase or TextBoxBase or ComboBox or NumericUpDown or LinkLabel;

    private static (int Top, int Left) RelativeFocusPosition(Control control, Control root)
    {
        var top = 0;
        var left = 0;
        Control? current = control;
        while (current is not null && current != root)
        {
            top += current.Top;
            left += current.Left;
            current = current.Parent;
        }
        return (top, left);
    }

    private static (int Top, int Left)? MinimumFocusPosition(Control control, Control root, bool includeSelf = true)
    {
        (int Top, int Left)? best = includeSelf && IsTabFocusable(control) ? RelativeFocusPosition(control, root) : null;
        if (IsLeafInteractive(control))
            return best;
        foreach (Control child in control.Controls)
        {
            if (!child.Visible)
                continue;
            var candidate = MinimumFocusPosition(child, root);
            if (candidate is null)
                continue;
            if (best is null || candidate.Value.Top < best.Value.Top || (candidate.Value.Top == best.Value.Top && candidate.Value.Left < best.Value.Left))
                best = candidate;
        }
        return best;
    }

    /// <summary>Assegna l'ordine di tabulazione in base alla posizione visiva (alto->basso, sinistra->destra).</summary>
    internal static void ApplyTabOrder(Control container)
    {
        foreach (Control child in container.Controls)
        {
            if (!IsLeafInteractive(child))
                ApplyTabOrder(child);
        }
        var children = container.Controls.Cast<Control>().ToList();
        var ordered = children
            .Select((control, index) => new
            {
                Control = control,
                Index = index,
                Position = MinimumFocusPosition(control, container) ?? (control.Top, control.Left),
            })
            .OrderBy(item => item.Position.Top)
            .ThenBy(item => item.Position.Left)
            .ThenBy(item => item.Index)
            .ToList();
        for (var index = 0; index < ordered.Count; index++)
            ordered[index].Control.TabIndex = index;
    }
}

/// <summary>
/// Pulsante personalizzato (#45): angoli arrotondati, varianti primario/secondario/pericolo/link,
/// stati hover/pressed/focus/disabled e testo mai troncato grazie alla misura nel layout.
/// </summary>
internal sealed class WizardButton : Button
{
    private bool _hover;
    private bool _pressed;
    private bool _mouseDown;
    private WizardButtonKind _kind = WizardButtonKind.Secondary;

    public WizardButton()
    {
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw |
            ControlStyles.SupportsTransparentBackColor,
            true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false;
        Font = WizardTheme.BodyFont;
        ForeColor = WizardTheme.TextPrimary;
        BackColor = WizardTheme.WindowBack;
        TabStop = true;
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.PushButton;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public WizardButtonKind Kind
    {
        get => _kind;
        set
        {
            _kind = value;
            Invalidate();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool LeftAlign { get; set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ButtonGlyph Glyph { get; set; }

    public int MeasureContentWidth()
    {
        var flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
        var textWidth = string.IsNullOrEmpty(Text)
            ? 0
            : TextRenderer.MeasureText(Text, Font, new Size(int.MaxValue, int.MaxValue), flags).Width;
        var padding = WizardTheme.S(this, LeftAlign ? 28 : 36);
        var glyph = Glyph == ButtonGlyph.None ? 0 : WizardTheme.S(this, 20);
        return textWidth + padding + glyph + WizardTheme.S(this, 6);
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        _hover = false;
        _pressed = false;
        _mouseDown = false;
        base.OnEnabledChanged(e);
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hover = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = false;
        if (!_mouseDown)
            _pressed = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs mevent)
    {
        if (mevent.Button == MouseButtons.Left && Enabled)
        {
            _mouseDown = true;
            _pressed = true;
            Invalidate();
        }
        base.OnMouseDown(mevent);
    }

    protected override void OnMouseUp(MouseEventArgs mevent)
    {
        _mouseDown = false;
        _pressed = false;
        Invalidate();
        base.OnMouseUp(mevent);
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        if (!Capture)
        {
            _mouseDown = false;
            _pressed = false;
            Invalidate();
        }
        base.OnMouseCaptureChanged(e);
    }

    protected override void OnGotFocus(EventArgs e)
    {
        Invalidate();
        base.OnGotFocus(e);
    }

    protected override void OnLostFocus(EventArgs e)
    {
        _pressed = false;
        Invalidate();
        base.OnLostFocus(e);
    }

    protected override void OnKeyDown(KeyEventArgs kevent)
    {
        if (kevent.KeyCode is Keys.Space or Keys.Enter)
        {
            _pressed = true;
            Invalidate();
        }
        base.OnKeyDown(kevent);
    }

    protected override void OnKeyUp(KeyEventArgs kevent)
    {
        _pressed = false;
        Invalidate();
        base.OnKeyUp(kevent);
    }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        var graphics = pevent.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var scale = WizardTheme.ScaleOf(this);
        if (BackColor.A == 255)
        {
            using var background = new SolidBrush(BackColor);
            graphics.FillRectangle(background, ClientRectangle);
        }
        var (back, fore, border) = Palette();
        var bodyInset = WizardTheme.S(this, 2);
        var body = new RectangleF(bodyInset, bodyInset, Math.Max(0, Width - bodyInset * 2f - 1f), Math.Max(0, Height - bodyInset * 2f - 1f));
        var radius = WizardTheme.SF(this, 6);
        using (var path = WizardTheme.RoundedRect(body, radius))
        using (var brush = new SolidBrush(back))
            graphics.FillPath(brush, path);
        if (border != back)
        {
            using var path = WizardTheme.RoundedRect(body, radius);
            using var pen = new Pen(border, Math.Max(1f, scale));
            graphics.DrawPath(pen, path);
        }
        if (Focused && TabStop)
        {
            var ring = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using var path = WizardTheme.RoundedRect(ring, radius + 1f);
            using var pen = new Pen(WizardTheme.Accent, Math.Max(2f, WizardTheme.SF(this, 2f)));
            graphics.DrawPath(pen, path);
        }

        var glyphWidth = Glyph == ButtonGlyph.None ? 0 : WizardTheme.S(this, 18);
        var padding = WizardTheme.S(this, LeftAlign ? 12 : 14);
        var textLeft = body.X + padding + glyphWidth;
        var textWidth = Math.Max(0, body.Right - padding - textLeft);
        if (Glyph != ButtonGlyph.None)
        {
            var glyphRect = new RectangleF(body.X + padding - WizardTheme.S(this, 2), body.Y + (body.Height - WizardTheme.S(this, 12)) / 2f, WizardTheme.S(this, 12), WizardTheme.S(this, 12));
            WizardIcons.DrawChevron(graphics, glyphRect, fore, Glyph == ButtonGlyph.ChevronDown, Math.Max(1.6f, scale * 1.6f));
        }
        var flags = TextFormatFlags.NoPrefix |
                    TextFormatFlags.SingleLine |
                    TextFormatFlags.VerticalCenter |
                    TextFormatFlags.EndEllipsis |
                    TextFormatFlags.NoPadding |
                    (LeftAlign ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter);
        var textRect = new Rectangle((int)Math.Round(textLeft), (int)Math.Round(body.Y), (int)Math.Round(textWidth), (int)Math.Round(body.Height));
        TextRenderer.DrawText(graphics, Text, Font, textRect, fore, flags);
    }

    private (Color Back, Color Fore, Color Border) Palette()
    {
        if (!Enabled)
            return (WizardTheme.SurfaceSubtle, WizardTheme.TextMuted, WizardTheme.CardBorder);
        switch (Kind)
        {
            case WizardButtonKind.Primary:
                if (_pressed)
                    return (WizardTheme.AccentPressed, Color.White, WizardTheme.AccentPressed);
                if (_hover)
                    return (WizardTheme.AccentHover, Color.White, WizardTheme.AccentHover);
                return (WizardTheme.Accent, Color.White, WizardTheme.Accent);
            case WizardButtonKind.DangerOutline:
                if (_pressed)
                    return (WizardTheme.ErrorBack, WizardTheme.ErrorPressed, WizardTheme.Error);
                if (_hover)
                    return (WizardTheme.ErrorBack, WizardTheme.Error, WizardTheme.Error);
                return (WizardTheme.Surface, WizardTheme.Error, WizardTheme.Error);
            case WizardButtonKind.DangerFilled:
                if (_pressed)
                    return (WizardTheme.ErrorPressed, Color.White, WizardTheme.ErrorPressed);
                if (_hover)
                    return (WizardTheme.ErrorHover, Color.White, WizardTheme.ErrorHover);
                return (WizardTheme.Error, Color.White, WizardTheme.Error);
            case WizardButtonKind.Link:
                var parentBack = Parent?.BackColor ?? BackColor;
                if (_pressed)
                    return (WizardTheme.AccentSoft, WizardTheme.AccentPressed, WizardTheme.AccentSoft);
                if (_hover)
                    return (WizardTheme.AccentSoft, WizardTheme.AccentHover, WizardTheme.AccentSoft);
                return (parentBack, WizardTheme.Accent, parentBack);
            default:
                if (_pressed)
                    return (WizardTheme.AccentSoft, WizardTheme.TextPrimary, WizardTheme.Accent);
                if (_hover)
                    return (WizardTheme.SurfaceSubtle, WizardTheme.TextPrimary, WizardTheme.ControlBorderHover);
                return (WizardTheme.Surface, WizardTheme.TextPrimary, WizardTheme.ControlBorder);
        }
    }
}

/// <summary>Card bianca con bordo sottile e angoli arrotondati.</summary>
internal sealed class WizardCard : Panel
{
    private Color _borderColor = WizardTheme.CardBorder;
    private int _cornerRadius = 8;

    public WizardCard()
    {
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);
        BackColor = WizardTheme.Surface;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BorderColor
    {
        get => _borderColor;
        set
        {
            _borderColor = value;
            Invalidate();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int CornerRadius
    {
        get => _cornerRadius;
        set
        {
            _cornerRadius = value;
            UpdateRegion();
            Invalidate();
        }
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        UpdateRegion();
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        UpdateRegion();
    }

    private void UpdateRegion()
    {
        if (Width <= 0 || Height <= 0)
            return;
        var radius = WizardTheme.S(this, _cornerRadius);
        using var path = WizardTheme.RoundedRect(new RectangleF(0, 0, Width, Height), radius);
        var previous = Region;
        Region = new Region(path);
        previous?.Dispose();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width <= 0 || Height <= 0)
            return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var fill = new SolidBrush(BackColor))
            e.Graphics.FillRectangle(fill, ClientRectangle);
        var radius = WizardTheme.S(this, _cornerRadius);
        var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
        using var path = WizardTheme.RoundedRect(rect, radius);
        using var pen = new Pen(_borderColor, Math.Max(1f, WizardTheme.SF(this, 1f)));
        e.Graphics.DrawPath(pen, path);
    }
}

/// <summary>Banner di stato con icona, titolo e testo: Info, Successo, Attenzione, Errore.</summary>
internal sealed class StatusBanner : Control
{
    private const string EmptyText = "";

    private BannerKind _kind = BannerKind.Info;
    private string _headline = EmptyText;
    private string _body = EmptyText;
    private string _badge = EmptyText;
    private BadgeKind _badgeKind = BadgeKind.None;
    private Font? _headlineFont;
    private Font? _bodyFont;
    private Font? _badgeFont;

    public StatusBanner()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        TabStop = false;
        AccessibleRole = AccessibleRole.StaticText;
        Font = WizardTheme.BodyFont;
        BackColor = Color.Transparent;
    }

    private void RebuildFonts()
    {
        _headlineFont?.Dispose();
        _bodyFont?.Dispose();
        _badgeFont?.Dispose();
        _headlineFont = new Font(Font, FontStyle.Bold);
        _bodyFont = new Font(Font.FontFamily, Math.Max(8f, Font.Size - 1f), FontStyle.Regular, GraphicsUnit.Point);
        _badgeFont = new Font(Font.FontFamily, Math.Max(8f, Font.Size - 1.5f), FontStyle.Bold, GraphicsUnit.Point);
    }

    public BannerKind Kind => _kind;
    public string Headline => _headline;
    public string Body => _body;
    public string BadgeText => _badge;
    public BadgeKind BadgeStyle => _badgeKind;
    public bool HasContent => !string.IsNullOrEmpty(_headline) || !string.IsNullOrEmpty(_body) || !string.IsNullOrEmpty(_badge);

    public void Set(BannerKind kind, string headline, string body = "", BadgeKind badgeKind = BadgeKind.None, string? badge = null)
    {
        _kind = kind;
        _headline = headline ?? EmptyText;
        _body = body ?? EmptyText;
        _badge = badge ?? EmptyText;
        _badgeKind = _badge.Length == 0 ? BadgeKind.None : badgeKind == BadgeKind.None ? BadgeKind.Recommended : badgeKind;
        var name = _headline;
        if (_badge.Length > 0)
            name = name.Length == 0 ? _badge : $"{_badge}: {name}";
        if (_body.Length > 0)
            name = name.Length == 0 ? _body : $"{name}. {_body}";
        AccessibleName = name;
        AccessibleDescription = _kind switch
        {
            BannerKind.Success => "Esito positivo",
            BannerKind.Warning => "Avviso",
            BannerKind.Error => "Errore",
            _ => "Informazione",
        };
        Invalidate();
    }

    public void Clear()
    {
        _headline = EmptyText;
        _body = EmptyText;
        _badge = EmptyText;
        _badgeKind = BadgeKind.None;
        AccessibleName = EmptyText;
        Invalidate();
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        RebuildFonts();
        Invalidate();
    }

    private sealed record BannerTextLayout(bool BadgeInline, Size BadgeSize, int HeaderHeight, int HeadlineX, int HeadlineY, int HeadlineWidth, int HeadlineHeight, int BodyY, int BodyHeight);

    private BannerTextLayout ComputeTextLayout(int textWidth)
    {
        var scale = WizardTheme.ScaleOf(this);
        var badgeSize = _badge.Length > 0 ? WizardIcons.MeasureBadge(_badge, _badgeFont!, scale) : Size.Empty;
        var badgeGap = WizardTheme.S(this, 8);
        var lineGap = WizardTheme.S(this, 4);
        var hasHeadline = _headline.Length > 0;
        var inline = _badge.Length > 0 && hasHeadline &&
                     badgeSize.Width + badgeGap + SingleLineWidth(_headline, _headlineFont!) <= textWidth;
        var headerHeight = 0;
        var headlineX = 0;
        var headlineY = 0;
        var headlineWidth = textWidth;
        var headlineHeight = 0;
        if (inline)
        {
            headlineWidth = Math.Max(1, textWidth - badgeSize.Width - badgeGap);
            headlineHeight = Measure(_headline, _headlineFont!, headlineWidth);
            headlineX = badgeSize.Width + badgeGap;
            headlineY = Math.Max(0, (Math.Max(badgeSize.Height, headlineHeight) - headlineHeight) / 2);
            headerHeight = Math.Max(badgeSize.Height, headlineHeight);
        }
        else
        {
            var y = 0;
            if (_badge.Length > 0)
            {
                y += badgeSize.Height;
                if (hasHeadline)
                    y += lineGap;
            }
            if (hasHeadline)
            {
                headlineHeight = Measure(_headline, _headlineFont!, textWidth);
                headlineY = y;
                y += headlineHeight;
            }
            headerHeight = y;
        }
        var bodyHeight = _body.Length > 0 ? Measure(_body, _bodyFont!, textWidth) : 0;
        var bodyY = headerHeight + (bodyHeight > 0 && headerHeight > 0 ? lineGap : 0);
        return new BannerTextLayout(inline, badgeSize, headerHeight, headlineX, headlineY, headlineWidth, headlineHeight, bodyY, bodyHeight);
    }

    public int MeasureHeight(int width)
    {
        if (!HasContent)
            return 0;
        var pad = WizardTheme.S(this, 12);
        var icon = WizardTheme.S(this, 22);
        var gap = WizardTheme.S(this, 10);
        var textWidth = Math.Max(WizardTheme.S(this, 40), width - pad * 2 - icon - gap);
        var layout = ComputeTextLayout(textWidth);
        return pad * 2 + Math.Max(icon, layout.HeaderHeight + layout.BodyHeight);
    }

    private static int Measure(string text, Font font, int width)
        => TextRenderer.MeasureText(text, font, new Size(Math.Max(1, width), int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;

    private static int SingleLineWidth(string text, Font font)
        => TextRenderer.MeasureText(text, font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Width;

    protected override void OnPaint(PaintEventArgs e)
    {
        if (!HasContent || Width <= 0 || Height <= 0)
            return;
        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var scale = WizardTheme.ScaleOf(this);
        var background = Parent?.BackColor ?? WizardTheme.WindowBack;
        if (background.A == 255)
        {
            using var fill = new SolidBrush(background);
            graphics.FillRectangle(fill, ClientRectangle);
        }
        var (back, border, iconColor, textColor) = WizardIcons.ColorsFor(_kind);
        var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
        using (var path = WizardTheme.RoundedRect(rect, WizardTheme.S(this, 6)))
        using (var brush = new SolidBrush(back))
            graphics.FillPath(brush, path);
        using (var path = WizardTheme.RoundedRect(rect, WizardTheme.S(this, 6)))
        using (var pen = new Pen(border, Math.Max(1f, scale)))
            graphics.DrawPath(pen, path);

        var pad = WizardTheme.S(this, 12);
        var icon = WizardTheme.S(this, 22);
        var gap = WizardTheme.S(this, 10);
        var iconRect = new RectangleF(pad, pad, icon, icon);
        WizardIcons.DrawStatusGlyph(graphics, iconRect, WizardIcons.ToRowState(_kind), iconColor, scale);

        var textX = pad + icon + gap;
        var textWidth = Math.Max(1, Width - textX - pad);
        var layout = ComputeTextLayout(textWidth);
        if (_badge.Length > 0)
        {
            var badgeY = layout.BadgeInline ? pad + (layout.HeaderHeight - layout.BadgeSize.Height) / 2 : pad;
            WizardIcons.DrawBadge(graphics, textX, badgeY, _badge, _badgeFont!, _badgeKind, scale);
        }
        if (_headline.Length > 0)
        {
            TextRenderer.DrawText(graphics, _headline, _headlineFont!,
                new Rectangle(textX + layout.HeadlineX, pad + layout.HeadlineY, layout.HeadlineWidth, layout.HeadlineHeight + 2),
                textColor, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }
        if (_body.Length > 0)
        {
            TextRenderer.DrawText(graphics, _body, _bodyFont!,
                new Rectangle(textX, pad + layout.BodyY, textWidth, layout.BodyHeight + 2),
                WizardTheme.TextPrimary, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _headlineFont?.Dispose();
            _bodyFont?.Dispose();
            _badgeFont?.Dispose();
        }
        base.Dispose(disposing);
    }
}

/// <summary>Pillola colorata per badge di importanza (obbligatorio, scelta richiesta, azione richiesta, opzionale).</summary>
internal sealed class WizardBadge : Control
{
    private BadgeKind _kind = BadgeKind.Required;
    private string _text = string.Empty;

    public WizardBadge()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        Font = WizardTheme.SmallBoldFont;
        BackColor = Color.Transparent;
        TabStop = false;
        AccessibleRole = AccessibleRole.StaticText;
    }

    public BadgeKind Kind => _kind;
    public string BadgeText => _text;

    public void Set(BadgeKind kind, string text)
    {
        _kind = kind;
        _text = text ?? string.Empty;
        AccessibleName = _text;
        Invalidate();
    }

    public int MeasureWidth()
        => _text.Length == 0 ? 0 : WizardIcons.MeasureBadge(_text, Font, WizardTheme.ScaleOf(this)).Width;

    public int MeasureHeight()
        => _text.Length == 0 ? 0 : WizardIcons.MeasureBadge(_text, Font, WizardTheme.ScaleOf(this)).Height;

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (_text.Length == 0 || Width <= 0 || Height <= 0)
            return;
        var graphics = e.Graphics;
        var background = Parent?.BackColor ?? WizardTheme.Surface;
        if (background.A == 255)
        {
            using var fill = new SolidBrush(background);
            graphics.FillRectangle(fill, ClientRectangle);
        }
        WizardIcons.DrawBadge(graphics, 0, 0, _text, Font, _kind, WizardTheme.ScaleOf(this));
    }
}

internal enum StepImportance
{
    Required,
    Recommended,
    Optional,
}

/// <summary>Passo della checklist HomeCanvas: casella cliccabile, badge di importanza e testo con stile/colore dedicato.</summary>
internal sealed class WizardStepItem : CheckBox
{
    private StepImportance _importance = StepImportance.Required;
    private string _badgeText = string.Empty;
    private string _titleText = string.Empty;
    private string _detailText = string.Empty;
    private Font? _titleFont;
    private Font? _detailFont;
    private Font? _badgeFont;

    public WizardStepItem()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        AutoSize = false;
        Font = WizardTheme.BodyFont;
        BackColor = WizardTheme.Surface;
        UseMnemonic = false;
        AccessibleRole = AccessibleRole.CheckButton;
        Cursor = Cursors.Hand;
    }

    public StepImportance Importance => _importance;
    public string BadgeText => _badgeText;
    public string TitleText => _titleText;
    public string DetailText => _detailText;

    public void Configure(StepImportance importance, string badgeText, string titleText, string detailText)
    {
        _importance = importance;
        _badgeText = badgeText ?? string.Empty;
        _titleText = titleText ?? string.Empty;
        _detailText = detailText ?? string.Empty;
        AccessibleName = $"{_badgeText}: {_titleText}. {_detailText}";
        AccessibleDescription = importance switch
        {
            StepImportance.Required => "Passo obbligatorio",
            StepImportance.Recommended => "Passo consigliato",
            _ => "Passo opzionale",
        };
        RebuildFonts();
        Invalidate();
    }

    private void RebuildFonts()
    {
        _badgeFont?.Dispose();
        _titleFont?.Dispose();
        _detailFont?.Dispose();
        _badgeFont = new Font(Font.FontFamily, Math.Max(8f, Font.Size - 1.5f), FontStyle.Bold, GraphicsUnit.Point);
        _titleFont = _importance == StepImportance.Optional
            ? new Font(Font, FontStyle.Italic)
            : new Font(Font, FontStyle.Bold);
        _detailFont = _importance == StepImportance.Optional
            ? new Font(Font.FontFamily, Math.Max(8f, Font.Size - 1f), FontStyle.Italic, GraphicsUnit.Point)
            : new Font(Font.FontFamily, Math.Max(8f, Font.Size - 1f), FontStyle.Regular, GraphicsUnit.Point);
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        RebuildFonts();
        Invalidate();
    }

    protected override void OnCheckedChanged(EventArgs e)
    {
        base.OnCheckedChanged(e);
        Invalidate();
    }

    protected override void OnGotFocus(EventArgs e)
    {
        Invalidate();
        base.OnGotFocus(e);
    }

    protected override void OnLostFocus(EventArgs e)
    {
        Invalidate();
        base.OnLostFocus(e);
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Invalidate();
    }

    private sealed record StepLayout(
        int Padding,
        int Box,
        int Gap,
        int ContentX,
        Size BadgeSize,
        bool BadgeInline,
        int TitleWidth,
        int TitleX,
        int TitleY,
        int TitleHeight,
        int HeaderHeight,
        int DetailY,
        int DetailHeight);

    private static int MeasureWrapped(string text, Font font, int width)
        => string.IsNullOrEmpty(text)
            ? 0
            : TextRenderer.MeasureText(text, font, new Size(Math.Max(1, width), int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;

    private static int MeasureSingleLine(string text, Font font)
        => string.IsNullOrEmpty(text)
            ? 0
            : TextRenderer.MeasureText(text, font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Width;

    private StepLayout ComputeLayout(int width)
    {
        var scale = WizardTheme.ScaleOf(this);
        int S(int px) => (int)Math.Round(px * scale, MidpointRounding.AwayFromZero);
        var padding = S(8);
        var box = S(20);
        var gap = S(12);
        var contentX = box + gap;
        var contentWidth = Math.Max(S(80), width - contentX);
        var badgeSize = _badgeText.Length == 0 ? Size.Empty : WizardIcons.MeasureBadge(_badgeText, _badgeFont!, scale);
        var inline = _badgeText.Length > 0 && badgeSize.Width + S(8) + MeasureSingleLine(_titleText, _titleFont!) <= contentWidth;
        int headerHeight;
        int titleX;
        int titleY;
        int titleWidth;
        int titleHeight;
        if (inline)
        {
            titleX = badgeSize.Width + S(8);
            titleWidth = Math.Max(S(80), contentWidth - titleX);
            titleHeight = MeasureWrapped(_titleText, _titleFont!, titleWidth);
            titleY = Math.Max(0, (Math.Max(badgeSize.Height, titleHeight) - titleHeight) / 2);
            headerHeight = Math.Max(badgeSize.Height, titleHeight);
        }
        else
        {
            var y = _badgeText.Length > 0 ? badgeSize.Height + S(4) : 0;
            titleX = 0;
            titleWidth = contentWidth;
            titleHeight = MeasureWrapped(_titleText, _titleFont!, titleWidth);
            titleY = y;
            headerHeight = y + titleHeight;
        }
        var detailHeight = MeasureWrapped(_detailText, _detailFont!, contentWidth);
        var detailY = headerHeight + (detailHeight > 0 ? S(6) : 0);
        return new StepLayout(padding, box, gap, contentX, badgeSize, inline, titleWidth, titleX, titleY, titleHeight, headerHeight, detailY, detailHeight);
    }

    public int MeasureHeight(int width)
    {
        var layout = ComputeLayout(width);
        return layout.Padding * 2 + Math.Max(layout.Box, layout.HeaderHeight + (layout.DetailHeight > 0 ? WizardTheme.S(this, 6) + layout.DetailHeight : 0));
    }

    private BadgeKind BadgeKindForImportance => _importance switch
    {
        StepImportance.Required => BadgeKind.Required,
        StepImportance.Recommended => BadgeKind.Recommended,
        _ => BadgeKind.Optional,
    };

    protected override void OnPaint(PaintEventArgs pevent)
    {
        var graphics = pevent.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var scale = WizardTheme.ScaleOf(this);
        var background = Parent?.BackColor ?? WizardTheme.Surface;
        if (background.A == 255)
        {
            using var fill = new SolidBrush(background);
            graphics.FillRectangle(fill, ClientRectangle);
        }
        var layout = ComputeLayout(Width);
        var layoutHeight = layout.Padding * 2 + Math.Max(layout.Box, layout.HeaderHeight + (layout.DetailHeight > 0 ? WizardTheme.S(this, 6) + layout.DetailHeight : 0));
        if (Height > layoutHeight)
            layout = layout with { Padding = layout.Padding + (Height - layoutHeight) / 2 };

        var boxRect = new RectangleF(1.5f, layout.Padding + 0.5f, layout.Box - 2f, layout.Box - 2f);
        using (var path = WizardTheme.RoundedRect(boxRect, WizardTheme.S(this, 4)))
        {
            var boxBack = Checked ? (Enabled ? WizardTheme.Accent : WizardTheme.ControlBorder) : (Enabled ? WizardTheme.Surface : WizardTheme.SurfaceSubtle);
            using var fill = new SolidBrush(boxBack);
            graphics.FillPath(fill, path);
            using var pen = new Pen(Checked ? WizardTheme.Accent : Enabled ? WizardTheme.ControlBorder : WizardTheme.CardBorder, Math.Max(1f, scale));
            graphics.DrawPath(pen, path);
        }
        if (Checked)
            WizardIcons.DrawCheck(graphics, boxRect, Color.White, Math.Max(1.8f, WizardTheme.SF(this, 2.2f)));
        if (Focused && TabStop)
        {
            var ring = new RectangleF(0f, layout.Padding - 1f, layout.Box + 1f, layout.Box + 1f);
            using var path = WizardTheme.RoundedRect(ring, WizardTheme.S(this, 6));
            using var pen = new Pen(WizardTheme.Accent, Math.Max(2f, WizardTheme.SF(this, 1.8f)));
            graphics.DrawPath(pen, path);
        }

        var badgeTop = layout.Padding + (layout.BadgeInline ? (layout.HeaderHeight - layout.BadgeSize.Height) / 2 : 0);
        if (_badgeText.Length > 0)
            WizardIcons.DrawBadge(graphics, layout.ContentX, badgeTop, _badgeText, _badgeFont!, BadgeKindForImportance, scale);

        var titleColor = !Enabled ? WizardTheme.TextMuted : _importance switch
        {
            StepImportance.Required => WizardTheme.TextPrimary,
            StepImportance.Recommended => WizardTheme.InfoText,
            _ => WizardTheme.TextSecondary,
        };
        var titleRect = new Rectangle(layout.ContentX + layout.TitleX, layout.Padding + layout.TitleY, layout.TitleWidth, layout.TitleHeight + 2);
        TextRenderer.DrawText(graphics, _titleText, _titleFont!, titleRect, titleColor, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);

        if (_detailText.Length > 0)
        {
            var detailColor = !Enabled ? WizardTheme.TextMuted : _importance == StepImportance.Optional ? WizardTheme.TextMuted : WizardTheme.TextSecondary;
            var detailRect = new Rectangle(layout.ContentX, layout.Padding + layout.DetailY, Math.Max(WizardTheme.S(this, 80), Width - layout.ContentX), layout.DetailHeight + 2);
            TextRenderer.DrawText(graphics, _detailText, _detailFont!, detailRect, detailColor, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _badgeFont?.Dispose();
            _titleFont?.Dispose();
            _detailFont?.Dispose();
        }
        base.Dispose(disposing);
    }
}

/// <summary>Riga di elenco con icona di stato, titolo e dettaglio su più righe.</summary>
internal sealed class ChecklistRow : Control
{
    private RowState _state = RowState.Info;
    private string _title = string.Empty;
    private string _detail = string.Empty;
    private Font? _titleFont;
    private Font? _detailFont;

    public ChecklistRow()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        TabStop = false;
        AccessibleRole = AccessibleRole.StaticText;
        Font = WizardTheme.BodyFont;
        BackColor = Color.Transparent;
    }

    public RowState State => _state;
    public string TitleText => _title;
    public string DetailText => _detail;

    public void Set(RowState state, string title, string detail = "")
    {
        _state = state;
        _title = title ?? string.Empty;
        _detail = detail ?? string.Empty;
        AccessibleName = _detail.Length == 0 ? _title : $"{_title}. {_detail}";
        Invalidate();
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        _titleFont?.Dispose();
        _detailFont?.Dispose();
        _titleFont = new Font(Font, FontStyle.Bold);
        _detailFont = new Font(Font.FontFamily, Math.Max(8f, Font.Size - 1f), FontStyle.Regular, GraphicsUnit.Point);
        Invalidate();
    }

    private static int Measure(string text, Font font, int width)
        => string.IsNullOrEmpty(text)
            ? 0
            : TextRenderer.MeasureText(text, font, new Size(Math.Max(1, width), int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;

    public int MeasureHeight(int width)
    {
        var icon = WizardTheme.S(this, 20);
        var gap = WizardTheme.S(this, 10);
        var textWidth = Math.Max(WizardTheme.S(this, 40), width - icon - gap);
        var titleHeight = Measure(_title, _titleFont!, textWidth);
        var detailHeight = Measure(_detail, _detailFont!, textWidth);
        var textHeight = titleHeight + (_detail.Length > 0 ? WizardTheme.S(this, 2) + detailHeight : 0);
        return WizardTheme.S(this, 5) * 2 + Math.Max(icon, textHeight);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width <= 0 || Height <= 0)
            return;
        var graphics = e.Graphics;
        var scale = WizardTheme.ScaleOf(this);
        var background = Parent?.BackColor ?? WizardTheme.Surface;
        if (background.A == 255)
        {
            using var fill = new SolidBrush(background);
            graphics.FillRectangle(fill, ClientRectangle);
        }
        var icon = WizardTheme.S(this, 20);
        var gap = WizardTheme.S(this, 10);
        var top = WizardTheme.S(this, 5);
        var (_, _, iconColor, _) = WizardIcons.ColorsFor(_state switch
        {
            RowState.Ok => BannerKind.Success,
            RowState.Warning => BannerKind.Warning,
            RowState.Error => BannerKind.Error,
            _ => BannerKind.Info,
        });
        WizardIcons.DrawStatusGlyph(graphics, new RectangleF(0, top, icon, icon), _state, iconColor, scale);
        var textX = icon + gap;
        var textWidth = Math.Max(1, Width - textX);
        var titleHeight = Measure(_title, _titleFont!, textWidth);
        var y = top;
        if (_title.Length > 0)
        {
            TextRenderer.DrawText(graphics, _title, _titleFont!, new Rectangle(textX, y, textWidth, titleHeight + 2), WizardTheme.TextPrimary, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            y += titleHeight;
        }
        if (_detail.Length > 0)
        {
            y += WizardTheme.S(this, 2);
            var detailHeight = Measure(_detail, _detailFont!, textWidth);
            TextRenderer.DrawText(graphics, _detail, _detailFont!, new Rectangle(textX, y, textWidth, detailHeight + 2), WizardTheme.TextSecondary, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _titleFont?.Dispose();
            _detailFont?.Dispose();
        }
        base.Dispose(disposing);
    }
}

/// <summary>Indicatore di avanzamento a 8 passi con modalità compatta per finestre strette.</summary>
internal sealed class WizardStepper : Control
{
    private readonly string[] _labels;
    private int _currentIndex;
    private Font? _currentFont;

    public WizardStepper(IReadOnlyList<string> labels)
    {
        if (labels.Count == 0)
            throw new ArgumentException("Servono almeno un passo.", nameof(labels));
        _labels = labels.ToArray();
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        TabStop = false;
        AccessibleRole = AccessibleRole.StaticText;
        Font = WizardTheme.SmallFont;
        BackColor = WizardTheme.Surface;
        UpdateAccessibility();
    }

    public IReadOnlyList<string> Labels => _labels;
    public bool IsCompact { get; private set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int CurrentIndex
    {
        get => _currentIndex;
        set
        {
            var clamped = Math.Clamp(value, 0, _labels.Length - 1);
            if (_currentIndex == clamped)
                return;
            _currentIndex = clamped;
            UpdateAccessibility();
            Invalidate();
        }
    }

    public int PreferredHeight => WizardTheme.S(this, 62);

    private void UpdateAccessibility()
    {
        AccessibleName = $"Passo {_currentIndex + 1} di {_labels.Length}: {_labels[_currentIndex]}";
        AccessibleDescription = "Avanzamento del wizard: " + string.Join(", ", _labels.Select((label, index) => $"{(index < _currentIndex ? "completato" : index == _currentIndex ? "corrente" : "da fare")} {label}"));
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        _currentFont?.Dispose();
        _currentFont = new Font(Font, FontStyle.Bold);
        Invalidate();
    }

    private int MeasureStepWidth(string label, Font font)
        => TextRenderer.MeasureText(label, font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width;

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width <= 0 || Height <= 0)
            return;
        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var scale = WizardTheme.ScaleOf(this);
        using (var background = new SolidBrush(WizardTheme.Surface))
            graphics.FillRectangle(background, ClientRectangle);
        using (var divider = new Pen(WizardTheme.Divider, Math.Max(1f, scale)))
            graphics.DrawLine(divider, 0, Height - 1, Width, Height - 1);

        var pad = WizardTheme.S(this, 24);
        var diameter = WizardTheme.S(this, 24);
        var gap = WizardTheme.S(this, 8);
        var slotWidth = _labels.Length == 0 ? 0 : (Width - pad * 2) / _labels.Length;
        var maxLabelWidth = _labels.Max(label => MeasureStepWidth(label, Font));
        var currentMaxWidth = _labels.Max(label => MeasureStepWidth(label, _currentFont!));
        IsCompact = slotWidth < Math.Max(maxLabelWidth, currentMaxWidth) + WizardTheme.S(this, 12) || slotWidth < diameter + WizardTheme.S(this, 20);
        if (IsCompact || slotWidth <= 0)
        {
            PaintCompact(graphics, scale, pad);
            return;
        }

        var circleTop = WizardTheme.S(this, 10);
        var centerY = circleTop + diameter / 2f;
        using var connectorDone = new Pen(WizardTheme.Accent, Math.Max(2f, WizardTheme.SF(this, 2f)));
        using var connectorTodo = new Pen(WizardTheme.CardBorder, Math.Max(2f, WizardTheme.SF(this, 2f)));
        for (var i = 0; i < _labels.Length - 1; i++)
        {
            var fromX = pad + slotWidth * i + slotWidth / 2f + diameter / 2f + WizardTheme.S(this, 6);
            var toX = pad + slotWidth * (i + 1) + slotWidth / 2f - diameter / 2f - WizardTheme.S(this, 6);
            if (toX <= fromX)
                continue;
            var pen = i < _currentIndex ? connectorDone : connectorTodo;
            graphics.DrawLine(pen, fromX, centerY, toX, centerY);
        }

        for (var i = 0; i < _labels.Length; i++)
        {
            var centerX = pad + slotWidth * i + slotWidth / 2f;
            var circle = new RectangleF(centerX - diameter / 2f, circleTop, diameter, diameter);
            if (i < _currentIndex)
            {
                using var fill = new SolidBrush(WizardTheme.Accent);
                graphics.FillEllipse(fill, circle);
                WizardIcons.DrawCheck(graphics, circle, Color.White, Math.Max(1.8f, WizardTheme.SF(this, 2f)));
            }
            else if (i == _currentIndex)
            {
                using var fill = new SolidBrush(Color.White);
                graphics.FillEllipse(fill, circle);
                using var ring = new Pen(WizardTheme.Accent, Math.Max(2.4f, WizardTheme.SF(this, 2.4f)));
                graphics.DrawEllipse(ring, RectangleF.Inflate(circle, -1f, -1f));
                DrawCenteredNumber(graphics, circle, i + 1, _currentFont!, WizardTheme.Accent);
            }
            else
            {
                using var fill = new SolidBrush(Color.White);
                graphics.FillEllipse(fill, circle);
                using var ring = new Pen(WizardTheme.ControlBorder, Math.Max(1.4f, WizardTheme.SF(this, 1.4f)));
                graphics.DrawEllipse(ring, RectangleF.Inflate(circle, -1f, -1f));
                DrawCenteredNumber(graphics, circle, i + 1, Font, WizardTheme.TextMuted);
            }

            var font = i == _currentIndex ? _currentFont! : Font;
            var color = i == _currentIndex ? WizardTheme.TextPrimary : i < _currentIndex ? WizardTheme.TextSecondary : WizardTheme.TextMuted;
            var labelRect = new Rectangle(
                (int)Math.Round(centerX - slotWidth / 2f + WizardTheme.S(this, 4)),
                circleTop + diameter + WizardTheme.S(this, 5),
                Math.Max(1, slotWidth - WizardTheme.S(this, 8)),
                WizardTheme.S(this, 20));
            TextRenderer.DrawText(graphics, _labels[i], font, labelRect, color, TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }
    }

    private void PaintCompact(Graphics graphics, float scale, int pad)
    {
        var text = $"Passo {_currentIndex + 1} di {_labels.Length} — {_labels[_currentIndex]}";
        var top = WizardTheme.S(this, 10);
        var textHeight = TextRenderer.MeasureText(text, _currentFont!, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Height;
        TextRenderer.DrawText(graphics, text, _currentFont!, new Rectangle(pad, top, Math.Max(1, Width - pad * 2), textHeight + 2), WizardTheme.TextPrimary, TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

        var barTop = Math.Min(Height - WizardTheme.S(this, 14), top + textHeight + WizardTheme.S(this, 8));
        var barHeight = WizardTheme.S(this, 5);
        var track = new RectangleF(pad, barTop, Math.Max(1, Width - pad * 2), barHeight);
        using (var path = WizardTheme.RoundedRect(track, barHeight / 2f))
        using (var brush = new SolidBrush(WizardTheme.Divider))
            graphics.FillPath(brush, path);
        var progress = (_currentIndex + 1f) / _labels.Length;
        var fillRect = new RectangleF(track.X, track.Y, Math.Max(barHeight, track.Width * progress), track.Height);
        using (var path = WizardTheme.RoundedRect(fillRect, barHeight / 2f))
        using (var brush = new SolidBrush(WizardTheme.Accent))
            graphics.FillPath(brush, path);
    }

    private static void DrawCenteredNumber(Graphics graphics, RectangleF circle, int number, Font font, Color color)
    {
        var text = number.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var size = TextRenderer.MeasureText(text, font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        var rect = new Rectangle(
            (int)Math.Round(circle.X + (circle.Width - size.Width) / 2f),
            (int)Math.Round(circle.Y + (circle.Height - size.Height) / 2f),
            size.Width + 2,
            size.Height + 2);
        TextRenderer.DrawText(graphics, text, font, rect, color, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _currentFont?.Dispose();
        base.Dispose(disposing);
    }
}

/// <summary>Pillola di stato del servizio nell'header (verde = in esecuzione, rosso = fermo, grigio = non installato).</summary>
internal sealed class ServiceStatusPill : Control
{
    private ServicePillState _state = ServicePillState.Unknown;
    private string _statusText = WizardStrings.ServiceLabelUnavailable;

    public ServiceStatusPill()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        TabStop = false;
        AccessibleRole = AccessibleRole.StaticText;
        Font = WizardTheme.SmallBoldFont;
        BackColor = WizardTheme.HeaderBack;
    }

    public ServicePillState State => _state;
    public string StatusText => _statusText;

    public void SetState(ServicePillState state)
    {
        _state = state;
        _statusText = state switch
        {
            ServicePillState.Running => WizardStrings.ServiceLabelRunning,
            ServicePillState.Stopped => WizardStrings.ServiceLabelStopped,
            ServicePillState.NotInstalled => WizardStrings.ServiceLabelNotInstalled,
            ServicePillState.Pending => WizardStrings.ServiceLabelPending,
            _ => WizardStrings.ServiceLabelUnavailable,
        };
        AccessibleName = _statusText;
        AccessibleDescription = WizardStrings.ServicePillTip;
        Invalidate();
    }

    public int MeasureWidth()
    {
        var textWidth = TextRenderer.MeasureText(_statusText, Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width;
        return textWidth + WizardTheme.S(this, 42);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width <= 0 || Height <= 0)
            return;
        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var scale = WizardTheme.ScaleOf(this);
        if (BackColor.A == 255)
        {
            using var background = new SolidBrush(BackColor);
            graphics.FillRectangle(background, ClientRectangle);
        }
        var pill = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
        using (var path = WizardTheme.RoundedRect(pill, Height / 2f))
        using (var fill = new SolidBrush(WizardTheme.HeaderPillBack))
            graphics.FillPath(fill, path);
        using (var path = WizardTheme.RoundedRect(pill, Height / 2f))
        using (var pen = new Pen(WizardTheme.HeaderPillBorder, Math.Max(1f, scale)))
            graphics.DrawPath(pen, path);

        var dotColor = _state switch
        {
            ServicePillState.Running => Color.FromArgb(0x6B, 0xD6, 0x8F),
            ServicePillState.Stopped => Color.FromArgb(0xFF, 0x8A, 0x80),
            ServicePillState.Pending => Color.FromArgb(0xFF, 0xD1, 0x66),
            ServicePillState.NotInstalled => Color.FromArgb(0xA7, 0xB4, 0xC6),
            _ => Color.FromArgb(0xA7, 0xB4, 0xC6),
        };
        var dot = WizardTheme.S(this, 10);
        using (var brush = new SolidBrush(dotColor))
            graphics.FillEllipse(brush, WizardTheme.S(this, 13), (Height - dot) / 2f, dot, dot);
        var left = WizardTheme.S(this, 13) + dot + WizardTheme.S(this, 8);
        var textRect = new Rectangle(left, 0, Math.Max(1, Width - left - WizardTheme.S(this, 8)), Height);
        TextRenderer.DrawText(graphics, _statusText, Font, textRect, WizardTheme.HeaderText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
    }
}

internal enum ServicePillState
{
    Unknown,
    Running,
    Stopped,
    NotInstalled,
    Pending,
}

/// <summary>Marchio vettoriale PFMonitor (monitor con onda), disegnato a runtime senza asset esterni.</summary>
internal sealed class BrandMark : Control
{
    public BrandMark()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        TabStop = false;
        AccessibleRole = AccessibleRole.Graphic;
        AccessibleName = "PFMonitor";
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width <= 0 || Height <= 0)
            return;
        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var scale = WizardTheme.ScaleOf(this);
        var side = Math.Min(Width, Height);
        var x = (Width - side) / 2f;
        var y = (Height - side) / 2f;
        var box = new RectangleF(x, y, side, side);
        using (var path = WizardTheme.RoundedRect(box, side * 0.24f))
        using (var fill = new SolidBrush(WizardTheme.HeaderPillBack))
            graphics.FillPath(fill, path);
        using (var path = WizardTheme.RoundedRect(RectangleF.Inflate(box, -0.5f, -0.5f), side * 0.24f))
        using (var pen = new Pen(WizardTheme.HeaderPillBorder, Math.Max(1f, scale)))
            graphics.DrawPath(pen, path);

        var stroke = Math.Max(1.6f, side * 0.055f);
        using var white = new Pen(Color.White, stroke)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round,
        };
        var monitor = new RectangleF(x + side * 0.22f, y + side * 0.25f, side * 0.56f, side * 0.38f);
        using (var path = WizardTheme.RoundedRect(monitor, side * 0.07f))
            graphics.DrawPath(white, path);
        graphics.DrawLine(white, x + side * 0.5f, y + side * 0.63f, x + side * 0.5f, y + side * 0.76f);
        graphics.DrawLine(white, x + side * 0.36f, y + side * 0.76f, x + side * 0.64f, y + side * 0.76f);
        using var pulse = new Pen(WizardTheme.HeaderGlyph, stroke)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round,
        };
        graphics.DrawLines(pulse, new[]
        {
            new PointF(x + side * 0.3f, y + side * 0.45f),
            new PointF(x + side * 0.41f, y + side * 0.45f),
            new PointF(x + side * 0.47f, y + side * 0.35f),
            new PointF(x + side * 0.53f, y + side * 0.54f),
            new PointF(x + side * 0.59f, y + side * 0.45f),
            new PointF(x + side * 0.7f, y + side * 0.45f),
        });
    }
}

/// <summary>Sezione richiudibile per dettagli tecnici e log sanificato.</summary>
internal sealed class CollapsibleSection : Panel
{
    private readonly WizardButton _toggle;
    private readonly FieldFrame _bodyFrame;
    private readonly string _showText;
    private readonly string _hideText;
    private readonly int _bodyLogicalHeight;
    private bool _expanded;

    public CollapsibleSection(string showText, string hideText, string accessibleDescription, TextBox body, int bodyLogicalHeight)
    {
        _showText = showText;
        _hideText = hideText;
        _bodyLogicalHeight = bodyLogicalHeight;
        BackColor = WizardTheme.WindowBack;
        TabStop = false;
        _toggle = new WizardButton
        {
            Kind = WizardButtonKind.Link,
            LeftAlign = true,
            Glyph = ButtonGlyph.ChevronRight,
            Text = _showText,
            Font = WizardTheme.SmallBoldFont,
            BackColor = WizardTheme.WindowBack,
            AccessibleDescription = accessibleDescription,
        };
        _toggle.Click += (_, _) => Expanded = !Expanded;
        _bodyFrame = new FieldFrame(body, multiline: true) { Visible = false };
        Controls.Add(_toggle);
        Controls.Add(_bodyFrame);
        AccessibleDescription = accessibleDescription;
    }

    public TextBox Body => (TextBox)_bodyFrame.Inner;
    public FieldFrame BodyFrame => _bodyFrame;
    public WizardButton ToggleButton => _toggle;

    public event EventHandler? ExpandedChanged;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Expanded
    {
        get => _expanded;
        set
        {
            if (_expanded == value)
                return;
            _expanded = value;
            _toggle.Text = _expanded ? _hideText : _showText;
            _toggle.Glyph = _expanded ? ButtonGlyph.ChevronDown : ButtonGlyph.ChevronRight;
            _bodyFrame.Visible = _expanded;
            _toggle.AccessibleName = _expanded ? _hideText : _showText;
            PerformLayout();
            ExpandedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void SetSurfaceBackColor(Color color)
    {
        BackColor = color;
        _toggle.BackColor = color;
    }

    public int PreferredHeight => WizardTheme.S(this, 38) + (_expanded ? WizardTheme.S(this, 8) + WizardTheme.S(this, _bodyLogicalHeight) : 0);

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        var toggleHeight = WizardTheme.S(this, 38);
        _toggle.Bounds = new Rectangle(0, 0, Width, toggleHeight);
        if (_expanded)
        {
            var top = toggleHeight + WizardTheme.S(this, 8);
            var height = Math.Max(WizardTheme.S(this, 60), WizardTheme.S(this, _bodyLogicalHeight));
            _bodyFrame.Bounds = new Rectangle(0, top, Width, height);
        }
    }
}

/// <summary>Cornice arrotondata per campi di testo, combo numeriche e aree di testo multiriga.</summary>
internal sealed class FieldFrame : Panel
{
    private bool _focused;
    private bool _showError;
    private readonly bool _multiline;

    public FieldFrame(Control inner, bool multiline = false)
    {
        Inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _multiline = multiline;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = WizardTheme.Surface;
        if (inner is TextBox textBox)
            textBox.BorderStyle = BorderStyle.None;
        else if (inner is NumericUpDown numeric)
            numeric.BorderStyle = BorderStyle.None;
        inner.Enter += (_, _) => { _focused = true; Invalidate(); };
        inner.Leave += (_, _) => { _focused = false; Invalidate(); };
        inner.EnabledChanged += (_, _) => Invalidate();
        Controls.Add(inner);
    }

    public Control Inner { get; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool ShowError
    {
        get => _showError;
        set
        {
            if (_showError == value)
                return;
            _showError = value;
            Invalidate();
        }
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Inner.Enabled = Enabled;
        Invalidate();
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        UpdateRegion();
        LayoutInner();
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        UpdateRegion();
        LayoutInner();
    }

    private void UpdateRegion()
    {
        if (Width <= 0 || Height <= 0)
            return;
        using var path = WizardTheme.RoundedRect(new RectangleF(0, 0, Width, Height), WizardTheme.S(this, 6));
        var previous = Region;
        Region = new Region(path);
        previous?.Dispose();
    }

    private void LayoutInner()
    {
        if (Width <= 0 || Height <= 0)
            return;
        if (_multiline)
        {
            var pad = WizardTheme.S(this, 6);
            Inner.Bounds = new Rectangle(pad, pad, Math.Max(1, Width - pad * 2), Math.Max(1, Height - pad * 2));
            return;
        }
        var padX = WizardTheme.S(this, 10);
        var preferredHeight = Inner is TextBox textBox
            ? textBox.PreferredHeight
            : Inner is NumericUpDown numeric
                ? numeric.PreferredHeight
                : Inner.PreferredSize.Height;
        var innerHeight = Math.Min(Math.Max(preferredHeight, WizardTheme.S(this, 20)), Math.Max(1, Height - WizardTheme.S(this, 6)));
        Inner.Bounds = new Rectangle(padX, Math.Max(0, (Height - innerHeight) / 2), Math.Max(1, Width - padX * 2), innerHeight);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width <= 0 || Height <= 0)
            return;
        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var scale = WizardTheme.ScaleOf(this);
        var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
        using (var path = WizardTheme.RoundedRect(rect, WizardTheme.S(this, 6)))
        using (var fill = new SolidBrush(Enabled ? WizardTheme.Surface : WizardTheme.SurfaceSubtle))
            graphics.FillPath(fill, path);
        var borderColor = !Enabled ? WizardTheme.CardBorder : _showError ? WizardTheme.Error : _focused ? WizardTheme.Accent : WizardTheme.ControlBorder;
        var thickness = _focused || _showError ? Math.Max(2f, WizardTheme.SF(this, 2f)) : Math.Max(1f, scale);
        using (var path = WizardTheme.RoundedRect(RectangleF.Inflate(rect, -0.5f, -0.5f), WizardTheme.S(this, 6)))
        using (var pen = new Pen(borderColor, thickness))
            graphics.DrawPath(pen, path);
    }
}
