using System.Drawing.Drawing2D;

namespace MindMesh.Desktop.Theme;

/// <summary>
/// Centralized warm-obsidian editorial color palette, node color presets, and GDI+ drawing helpers.
/// </summary>
public static class StudioTheme
{
    public static readonly Color Background = Color.FromArgb(17, 19, 24);         // #111318
    public static readonly Color Panel = Color.FromArgb(24, 28, 36);              // #181C24
    public static readonly Color PanelElevated = Color.FromArgb(30, 35, 46);      // #1E232E
    public static readonly Color InputSurface = Color.FromArgb(21, 25, 33);       // #151921
    public static readonly Color HoverSurface = Color.FromArgb(38, 45, 59);       // #262D3B
    public static readonly Color ActiveSurface = Color.FromArgb(46, 56, 74);      // #2E384A
    public static readonly Color Border = Color.FromArgb(43, 51, 68);             // #2B3344
    public static readonly Color BorderStrong = Color.FromArgb(62, 74, 98);       // #3E4A62

    public static readonly Color TextPrimary = Color.FromArgb(233, 238, 245);     // #E9EEF5
    public static readonly Color TextSecondary = Color.FromArgb(154, 165, 184);   // #9AA5B8
    public static readonly Color TextMuted = Color.FromArgb(104, 116, 138);       // #68748A

    public static readonly Color AccentCobalt = Color.FromArgb(110, 168, 254);    // #6EA8FE
    public static readonly Color AccentAmber = Color.FromArgb(245, 185, 113);     // #F5B971
    public static readonly Color AccentMint = Color.FromArgb(90, 216, 166);       // #5AD8A6
    public static readonly Color AccentCoral = Color.FromArgb(242, 116, 116);     // #F27474
    public static readonly Color AccentViolet = Color.FromArgb(179, 136, 255);    // #B388FF
    public static readonly Color AccentCyan = Color.FromArgb(86, 204, 242);       // #56CCF2

    public static readonly (string Name, string Hex)[] NodeColorPalette =
    [
        ("Cobalt", "#6EA8FE"),
        ("Mint", "#5AD8A6"),
        ("Violet", "#B388FF"),
        ("Amber", "#F5B971"),
        ("Coral", "#F27474"),
        ("Cyan", "#56CCF2")
    ];

    public static Font CreateUiFont(float size, FontStyle style = FontStyle.Regular)
    {
        return new Font("Segoe UI", size, style, GraphicsUnit.Point);
    }

    public static Font CreateMonoFont(float size, FontStyle style = FontStyle.Regular)
    {
        try
        {
            using var probe = new Font("Cascadia Code", size, style, GraphicsUnit.Point);
            if (string.Equals(probe.Name, "Cascadia Code", StringComparison.OrdinalIgnoreCase))
            {
                return new Font("Cascadia Code", size, style, GraphicsUnit.Point);
            }
        }
        catch
        {
            // Fall back to Consolas below.
        }

        return new Font("Consolas", size, style, GraphicsUnit.Point);
    }

    public static Color ParseHex(string? hex, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(hex))
        {
            return fallback;
        }

        var trimmed = hex.Trim().TrimStart('#');
        if (trimmed.Length == 6 &&
            int.TryParse(trimmed[0..2], System.Globalization.NumberStyles.HexNumber, null, out var r) &&
            int.TryParse(trimmed[2..4], System.Globalization.NumberStyles.HexNumber, null, out var g) &&
            int.TryParse(trimmed[4..6], System.Globalization.NumberStyles.HexNumber, null, out var b))
        {
            return Color.FromArgb(255, r, g, b);
        }

        return fallback;
    }

    public static Color WithAlpha(Color color, int alpha)
    {
        return Color.FromArgb(Math.Clamp(alpha, 0, 255), color.R, color.G, color.B);
    }

    public static GraphicsPath CreateRoundedRect(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        var diameter = Math.Min(radius * 2f, Math.Min(bounds.Width, bounds.Height));
        if (diameter <= 0.5f)
        {
            path.AddRectangle(bounds);
            return path;
        }

        var arc = new RectangleF(bounds.X, bounds.Y, diameter, diameter);
        path.AddArc(arc, 180, 90);
        arc.X = bounds.Right - diameter;
        path.AddArc(arc, 270, 90);
        arc.Y = bounds.Bottom - diameter;
        path.AddArc(arc, 0, 90);
        arc.X = bounds.Left;
        path.AddArc(arc, 90, 90);
        path.CloseFigure();
        return path;
    }
}
