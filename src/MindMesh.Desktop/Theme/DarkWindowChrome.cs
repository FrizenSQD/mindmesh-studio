using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace MindMesh.Desktop.Theme;

/// <summary>
/// Applies native Windows 10/11 dark title-bar styling via DWM and generates the vector app icon.
/// </summary>
public static class DarkWindowChrome
{
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaBorderColor = 34;
    private const int DwmwaCaptionColor = 35;

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(
        nint hwnd,
        int dwAttribute,
        ref int pvAttribute,
        int cbAttribute);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(nint hIcon);

    public static void ApplyToForm(Form form)
    {
        if (form.Handle == nint.Zero)
        {
            return;
        }

        try
        {
            var useDark = 1;
            _ = DwmSetWindowAttribute(form.Handle, DwmwaUseImmersiveDarkMode, ref useDark, sizeof(int));

            var captionBgr = ToColorRef(StudioTheme.Panel);
            _ = DwmSetWindowAttribute(form.Handle, DwmwaCaptionColor, ref captionBgr, sizeof(int));

            var borderBgr = ToColorRef(StudioTheme.Border);
            _ = DwmSetWindowAttribute(form.Handle, DwmwaBorderColor, ref borderBgr, sizeof(int));
        }
        catch
        {
            // Gracefully ignore on older Windows builds that do not support DWM caption color attributes.
        }
    }

    public static Icon CreateAppIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            using var bgPath = StudioTheme.CreateRoundedRect(new RectangleF(1, 1, 30, 30), 7);
            using var bgBrush = new SolidBrush(StudioTheme.Background);
            using var borderPen = new Pen(StudioTheme.BorderStrong, 1.2f);
            g.FillPath(bgBrush, bgPath);
            g.DrawPath(borderPen, bgPath);

            var p1 = new PointF(10, 22);
            var p2 = new PointF(16, 10);
            var p3 = new PointF(23, 20);

            using var edgePen = new Pen(StudioTheme.WithAlpha(StudioTheme.AccentCobalt, 185), 1.8f);
            g.DrawLine(edgePen, p1, p2);
            g.DrawLine(edgePen, p2, p3);
            g.DrawLine(edgePen, p1, p3);

            DrawDot(g, p1, 3.6f, StudioTheme.AccentMint);
            DrawDot(g, p2, 4.3f, StudioTheme.AccentCobalt);
            DrawDot(g, p3, 3.6f, StudioTheme.AccentAmber);
        }

        var hIcon = bmp.GetHicon();
        try
        {
            using var rawIcon = Icon.FromHandle(hIcon);
            return (Icon)rawIcon.Clone();
        }
        finally
        {
            _ = DestroyIcon(hIcon);
        }
    }

    private static void DrawDot(Graphics g, PointF center, float radius, Color color)
    {
        using var glowBrush = new SolidBrush(StudioTheme.WithAlpha(color, 70));
        g.FillEllipse(glowBrush, center.X - radius - 2f, center.Y - radius - 2f, (radius + 2f) * 2f, (radius + 2f) * 2f);

        using var brush = new SolidBrush(color);
        g.FillEllipse(brush, center.X - radius, center.Y - radius, radius * 2f, radius * 2f);
    }

    private static int ToColorRef(Color color)
    {
        return color.R | (color.G << 8) | (color.B << 16);
    }
}
