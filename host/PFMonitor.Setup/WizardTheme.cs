using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Runtime.InteropServices;

namespace PFMonitor.Setup;

/// <summary>Fornisce il fattore di scala UI corrente (DPI o override di test).</summary>
internal interface IUiScaleProvider
{
    float UiScale { get; }
}

internal enum BadgeKind
{
    None,
    Required,
    Choice,
    Action,
    Optional,
    Recommended,
}

/// <summary>
/// Tema visivo del wizard (#45): palette "Blu Fluent/HomeCanvas" approvata dall'utente,
/// font di sistema (nessun asset o font esterno) e helper di contrasto e disegno.
/// </summary>
internal static class WizardTheme
{
    // Palette approvata per #45 (Opzione A - Blu Fluent/HomeCanvas).
    public static readonly Color HeaderBack = Color.FromArgb(0x17, 0x32, 0x4F);
    public static readonly Color HeaderPillBack = Color.FromArgb(0x24, 0x45, 0x6A);
    public static readonly Color HeaderPillBorder = Color.FromArgb(0x3B, 0x5E, 0x86);
    public static readonly Color HeaderText = Color.White;
    public static readonly Color HeaderSubtle = Color.FromArgb(0xD7, 0xE4, 0xF2);
    public static readonly Color HeaderGlyph = Color.FromArgb(0x7F, 0xD1, 0xFF);

    public static readonly Color Accent = Color.FromArgb(0x0F, 0x6C, 0xBD);
    public static readonly Color AccentHover = Color.FromArgb(0x0C, 0x5D, 0xA5);
    public static readonly Color AccentPressed = Color.FromArgb(0x09, 0x4E, 0x8A);
    public static readonly Color AccentSoft = Color.FromArgb(0xE7, 0xF1, 0xFB);
    public static readonly Color AccentBorder = Color.FromArgb(0xA9, 0xCC, 0xEE);

    public static readonly Color WindowBack = Color.FromArgb(0xF3, 0xF6, 0xFA);
    public static readonly Color Surface = Color.White;
    public static readonly Color SurfaceSubtle = Color.FromArgb(0xEE, 0xF3, 0xF9);
    public static readonly Color CardBorder = Color.FromArgb(0xD5, 0xDE, 0xE9);
    public static readonly Color Divider = Color.FromArgb(0xE3, 0xE9, 0xF1);
    public static readonly Color ControlBorder = Color.FromArgb(0x7B, 0x89, 0x9E);
    public static readonly Color ControlBorderHover = Color.FromArgb(0x5E, 0x6E, 0x84);

    public static readonly Color TextPrimary = Color.FromArgb(0x1B, 0x24, 0x30);
    public static readonly Color TextSecondary = Color.FromArgb(0x46, 0x53, 0x66);
    public static readonly Color TextMuted = Color.FromArgb(0x5F, 0x6B, 0x7C);

    public static readonly Color Success = Color.FromArgb(0x10, 0x7C, 0x41);
    public static readonly Color SuccessHover = Color.FromArgb(0x0C, 0x64, 0x34);
    public static readonly Color SuccessPressed = Color.FromArgb(0x09, 0x4F, 0x2A);
    public static readonly Color SuccessBack = Color.FromArgb(0xE7, 0xF4, 0xEC);
    public static readonly Color SuccessBorder = Color.FromArgb(0xB7, 0xDC, 0xC6);
    public static readonly Color SuccessText = Color.FromArgb(0x0B, 0x52, 0x2B);

    public static readonly Color Warning = Color.FromArgb(0x8A, 0x5A, 0x00);
    public static readonly Color WarningBack = Color.FromArgb(0xFF, 0xF4, 0xD6);
    public static readonly Color WarningBorder = Color.FromArgb(0xE8, 0xD0, 0x8A);
    public static readonly Color WarningText = Color.FromArgb(0x6B, 0x44, 0x00);

    public static readonly Color Error = Color.FromArgb(0xC4, 0x2B, 0x1C);
    public static readonly Color ErrorHover = Color.FromArgb(0xA3, 0x21, 0x16);
    public static readonly Color ErrorPressed = Color.FromArgb(0x84, 0x1A, 0x11);
    public static readonly Color ErrorBack = Color.FromArgb(0xFD, 0xEC, 0xEA);
    public static readonly Color ErrorBorder = Color.FromArgb(0xF2, 0xB8, 0xB2);
    public static readonly Color ErrorText = Color.FromArgb(0x8A, 0x1B, 0x12);

    public static readonly Color InfoBack = Color.FromArgb(0xE7, 0xF1, 0xFB);
    public static readonly Color InfoBorder = Color.FromArgb(0xA9, 0xCC, 0xEE);
    public static readonly Color InfoText = Color.FromArgb(0x0B, 0x4A, 0x85);

    public const string UiFontFamily = "Segoe UI";
    public const string MonoFontFamily = "Consolas";

    public static readonly Font BodyFont = new(UiFontFamily, 10F, FontStyle.Regular, GraphicsUnit.Point);
    public static readonly Font BodyBoldFont = new(UiFontFamily, 10F, FontStyle.Bold, GraphicsUnit.Point);
    public static readonly Font SmallFont = new(UiFontFamily, 9F, FontStyle.Regular, GraphicsUnit.Point);
    public static readonly Font SmallBoldFont = new(UiFontFamily, 9F, FontStyle.Bold, GraphicsUnit.Point);
    public static readonly Font TitleFont = new(UiFontFamily, 17F, FontStyle.Bold, GraphicsUnit.Point);
    public static readonly Font SectionFont = new(UiFontFamily, 11.5F, FontStyle.Bold, GraphicsUnit.Point);
    public static readonly Font DialogTitleFont = new(UiFontFamily, 13.5F, FontStyle.Bold, GraphicsUnit.Point);
    public static readonly Font KickerFont = new(UiFontFamily, 8.5F, FontStyle.Bold, GraphicsUnit.Point);
    public static readonly Font BrandFont = new(UiFontFamily, 9.5F, FontStyle.Bold, GraphicsUnit.Point);
    public static readonly Font MonoFont = new(MonoFontFamily, 9F, FontStyle.Regular, GraphicsUnit.Point);
    public static readonly Font MonoSmallFont = new(MonoFontFamily, 9F, FontStyle.Regular, GraphicsUnit.Point);

    public static float ScaleOf(Control control)
    {
        for (Control? current = control; current is not null; current = current.Parent)
        {
            if (current is IUiScaleProvider provider)
                return provider.UiScale;
        }
        return Math.Max(1f, control.DeviceDpi / 96f);
    }

    public static int S(Control control, int pixels)
        => (int)Math.Round(pixels * ScaleOf(control), MidpointRounding.AwayFromZero);

    public static float SF(Control control, float pixels)
        => pixels * ScaleOf(control);

    public static (Color Back, Color Fore, Color Border) BannerColors(BadgeKind kind) => kind switch
    {
        BadgeKind.Required => (Color.FromArgb(0xA3, 0x21, 0x16), Color.White, Color.FromArgb(0x84, 0x1A, 0x11)),
        BadgeKind.Choice => (Color.FromArgb(0x7A, 0x51, 0x00), Color.White, Color.FromArgb(0x60, 0x3F, 0x00)),
        BadgeKind.Action => (Color.FromArgb(0x0B, 0x5F, 0x78), Color.White, Color.FromArgb(0x08, 0x4B, 0x5F)),
        BadgeKind.Optional => (Color.FromArgb(0x4A, 0x55, 0x65), Color.White, Color.FromArgb(0x39, 0x42, 0x50)),
        BadgeKind.Recommended => (Color.FromArgb(0x0B, 0x5C, 0xAB), Color.White, Color.FromArgb(0x09, 0x4A, 0x8A)),
        _ => (Color.FromArgb(0x4A, 0x55, 0x65), Color.White, Color.FromArgb(0x39, 0x42, 0x50)),
    };

    public static GraphicsPath RoundedRect(RectangleF rect, float radius)
    {
        var path = new GraphicsPath();
        if (rect.Width <= 0 || rect.Height <= 0)
        {
            path.AddRectangle(new RectangleF(rect.X, rect.Y, Math.Max(0f, rect.Width), Math.Max(0f, rect.Height)));
            return path;
        }
        var r = Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2f);
        if (r <= 0.5f)
        {
            path.AddRectangle(rect);
            return path;
        }
        var d = r * 2f;
        path.AddArc(rect.X, rect.Y, d, d, 180f, 90f);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270f, 90f);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0f, 90f);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90f, 90f);
        path.CloseFigure();
        return path;
    }

    public static double RelativeLuminance(Color color)
    {
        static double Channel(int value)
        {
            var srgb = value / 255d;
            return srgb <= 0.03928 ? srgb / 12.92 : Math.Pow((srgb + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Channel(color.R) + 0.7152 * Channel(color.G) + 0.0722 * Channel(color.B);
    }

    public static double ContrastRatio(Color first, Color second)
    {
        var l1 = RelativeLuminance(first);
        var l2 = RelativeLuminance(second);
        if (l1 < l2)
            (l1, l2) = (l2, l1);
        return (l1 + 0.05) / (l2 + 0.05);
    }

    public static Color WithAlpha(Color color, int alpha)
        => Color.FromArgb(Math.Clamp(alpha, 0, 255), color.R, color.G, color.B);

    public static string FormatInvariant(string format, params object[] args)
        => string.Format(CultureInfo.InvariantCulture, format, args);

    public static Icon CreateAppIcon()
    {
        using var bitmap = new Bitmap(32, 32);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.Clear(Color.Transparent);
            using var background = new SolidBrush(HeaderBack);
            using var path = RoundedRect(new RectangleF(1f, 1f, 30f, 30f), 7f);
            graphics.FillPath(background, path);
            using var white = new Pen(Color.White, 2.2f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
            graphics.DrawRoundedRectangle(white, new RectangleF(7f, 8f, 18f, 12f), 2f);
            graphics.DrawLine(white, 16f, 20f, 16f, 24f);
            graphics.DrawLine(white, 11.5f, 24f, 20.5f, 24f);
            using var pulse = new Pen(HeaderGlyph, 2.2f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
            graphics.DrawLines(pulse, new[]
            {
                new PointF(9.5f, 14.5f),
                new PointF(13f, 14.5f),
                new PointF(15f, 11.5f),
                new PointF(17f, 17f),
                new PointF(19f, 14.5f),
                new PointF(22.5f, 14.5f),
            });
        }

        var handle = bitmap.GetHicon();
        try
        {
            using var temporary = Icon.FromHandle(handle);
            return (Icon)temporary.Clone();
        }
        finally
        {
            DestroyIcon(handle);
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr handle);

    private static void DrawRoundedRectangle(this Graphics graphics, Pen pen, RectangleF rect, float radius)
    {
        using var path = RoundedRect(rect, radius);
        graphics.DrawPath(pen, path);
    }
}
