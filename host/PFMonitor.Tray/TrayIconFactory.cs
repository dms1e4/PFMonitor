using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using PFMonitor.Tray.Core;

namespace PFMonitor.Tray;

/// <summary>Icone tray disegnate a runtime: forma e colore distinti per ogni stato.</summary>
internal static class TrayIconFactory
{
    public static Icon Create(TrayIconKind kind)
    {
        using var bitmap = new Bitmap(32, 32, PixelFormat.Format32bppArgb);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        graphics.Clear(Color.Transparent);

        var background = kind switch
        {
            TrayIconKind.Running => Color.FromArgb(30, 142, 62),
            TrayIconKind.Stopped => Color.FromArgb(197, 34, 31),
            TrayIconKind.NotInstalled => Color.FromArgb(95, 99, 104),
            TrayIconKind.Pending => Color.FromArgb(176, 96, 0),
            _ => Color.FromArgb(107, 114, 128),
        };
        using var fill = new SolidBrush(background);
        graphics.FillEllipse(fill, 2f, 2f, 28f, 28f);

        using var white = new SolidBrush(Color.White);
        using var whitePen = new Pen(Color.White, 3.4f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round,
        };
        switch (kind)
        {
            case TrayIconKind.Running:
                graphics.DrawLines(whitePen, new[]
                {
                    new PointF(8f, 16.5f),
                    new PointF(13.5f, 22f),
                    new PointF(24f, 10f),
                });
                break;
            case TrayIconKind.Stopped:
                graphics.FillRectangle(white, 10f, 10f, 12f, 12f);
                break;
            case TrayIconKind.NotInstalled:
                graphics.DrawLine(whitePen, 9f, 16f, 23f, 16f);
                break;
            case TrayIconKind.Pending:
                graphics.DrawLines(whitePen, new[]
                {
                    new PointF(16f, 7.5f),
                    new PointF(16f, 16f),
                    new PointF(22f, 19.5f),
                });
                break;
            default:
                graphics.DrawLine(whitePen, 16f, 8f, 16f, 18f);
                graphics.FillEllipse(white, 14f, 22f, 4f, 4f);
                break;
        }

        var handle = bitmap.GetHicon();
        try
        {
            using var temporary = Icon.FromHandle(handle);
            return (Icon)temporary.Clone();
        }
        finally
        {
            _ = DestroyIcon(handle);
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr handle);
}

internal sealed class TrayIconSet : IDisposable
{
    private readonly Dictionary<TrayIconKind, Icon> _icons = new();
    private bool _disposed;

    public TrayIconSet()
    {
        foreach (var kind in Enum.GetValues<TrayIconKind>())
            _icons[kind] = TrayIconFactory.Create(kind);
    }

    public Icon Get(TrayIconKind kind) => _icons[kind];

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        foreach (var icon in _icons.Values)
            icon.Dispose();
        _icons.Clear();
    }
}
