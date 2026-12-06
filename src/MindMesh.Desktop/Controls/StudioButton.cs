using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using MindMesh.Desktop.Theme;

namespace MindMesh.Desktop.Controls;

public enum StudioButtonVariant
{
    Secondary = 0,
    Primary = 1,
    Toggle = 2,
    Danger = 3,
    Chip = 4
}

/// <summary>
/// Custom owner-painted dark editorial button eliminating legacy WinForms 3D chrome.
/// </summary>
public sealed class StudioButton : Control
{
    private bool _isHovered;
    private bool _isPressed;
    private bool _isActive;
    private StudioButtonVariant _variant = StudioButtonVariant.Secondary;
    private float _cornerRadius = 6f;
    private Color _accentColor = StudioTheme.AccentCobalt;

    public StudioButton()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw |
            ControlStyles.SupportsTransparentBackColor,
            true);

        Cursor = Cursors.Hand;
        Font = StudioTheme.CreateUiFont(9f, FontStyle.Regular);
        ForeColor = StudioTheme.TextPrimary;
        BackColor = Color.Transparent;
        Height = 30;
        Width = 92;
        Padding = new Padding(10, 4, 10, 4);
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public StudioButtonVariant Variant
    {
        get => _variant;
        set { _variant = value; Invalidate(); }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsActive
    {
        get => _isActive;
        set { _isActive = value; Invalidate(); }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public float CornerRadius
    {
        get => _cornerRadius;
        set { _cornerRadius = value; Invalidate(); }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color AccentColor
    {
        get => _accentColor;
        set { _accentColor = value; Invalidate(); }
    }

    public void SizeToFitText(int horizontalPadding = 22, int minWidth = 52)
    {
        var measured = TextRenderer.MeasureText(Text, Font);
        Width = Math.Max(minWidth, measured.Width + horizontalPadding);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _isHovered = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _isHovered = false;
        _isPressed = false;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left)
        {
            _isPressed = true;
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_isPressed)
        {
            _isPressed = false;
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var rect = new RectangleF(0.5f, 0.5f, Math.Max(1f, Width - 1.5f), Math.Max(1f, Height - 1.5f));
        var (fill, border, textColor) = ResolveColors();

        using var path = StudioTheme.CreateRoundedRect(rect, _cornerRadius);
        using var fillBrush = new SolidBrush(fill);
        using var borderPen = new Pen(border, 1f);

        g.FillPath(fillBrush, path);
        g.DrawPath(borderPen, path);

        var textRect = new Rectangle(4, 0, Math.Max(1, Width - 8), Height);
        TextRenderer.DrawText(
            g,
            Text,
            Font,
            textRect,
            Enabled ? textColor : StudioTheme.TextMuted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    private (Color Fill, Color Border, Color Text) ResolveColors()
    {
        if (!Enabled)
        {
            return (StudioTheme.InputSurface, StudioTheme.Border, StudioTheme.TextMuted);
        }

        return _variant switch
        {
            StudioButtonVariant.Primary => (
                _isPressed ? ControlPaint.Dark(_accentColor, 0.15f)
                : _isHovered ? ControlPaint.Light(_accentColor, 0.08f)
                : _accentColor,
                _accentColor,
                StudioTheme.Background),

            StudioButtonVariant.Danger => (
                _isPressed ? StudioTheme.WithAlpha(StudioTheme.AccentCoral, 75)
                : _isHovered ? StudioTheme.WithAlpha(StudioTheme.AccentCoral, 45)
                : StudioTheme.PanelElevated,
                _isHovered ? StudioTheme.AccentCoral : StudioTheme.Border,
                _isHovered ? StudioTheme.AccentCoral : StudioTheme.TextSecondary),

            StudioButtonVariant.Toggle or StudioButtonVariant.Chip => _isActive
                ? (
                    StudioTheme.WithAlpha(_accentColor, 46),
                    StudioTheme.WithAlpha(_accentColor, 195),
                    _accentColor)
                : (
                    _isPressed ? StudioTheme.ActiveSurface
                    : _isHovered ? StudioTheme.HoverSurface
                    : StudioTheme.PanelElevated,
                    _isHovered ? StudioTheme.BorderStrong : StudioTheme.Border,
                    _isHovered ? StudioTheme.TextPrimary : StudioTheme.TextSecondary),

            _ => (
                _isPressed ? StudioTheme.ActiveSurface
                : _isHovered ? StudioTheme.HoverSurface
                : StudioTheme.PanelElevated,
                _isHovered ? StudioTheme.BorderStrong : StudioTheme.Border,
                StudioTheme.TextPrimary)
        };
    }
}
