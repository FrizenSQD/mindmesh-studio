using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using MindMesh.Core.Models;
using MindMesh.Desktop.Theme;

namespace MindMesh.Desktop.Controls;

public sealed record NoteListItem(
    NoteNode Note,
    int OutgoingCount,
    int BacklinkCount);

/// <summary>
/// Custom owner-drawn note list showing node color dots, link/backlink badges, pin status, and logged focus time.
/// </summary>
public sealed class NoteListControl : ListBox
{
    private readonly Font _titleFont;
    private readonly Font _metaFont;
    private int _hoveredIndex = -1;

    public NoteListControl()
    {
        DrawMode = DrawMode.OwnerDrawFixed;
        ItemHeight = 56;
        BorderStyle = BorderStyle.None;
        BackColor = StudioTheme.Panel;
        ForeColor = StudioTheme.TextPrimary;
        IntegralHeight = false;
        DoubleBuffered = true;

        _titleFont = StudioTheme.CreateUiFont(9.5f, FontStyle.Bold);
        _metaFont = StudioTheme.CreateUiFont(8.1f, FontStyle.Regular);
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public NoteNode? SelectedNote => SelectedItem is NoteListItem item ? item.Note : null;

    public void SetItems(IEnumerable<NoteListItem> items, string? selectedNoteId)
    {
        BeginUpdate();
        try
        {
            Items.Clear();
            var selectedIdx = -1;
            var idx = 0;

            foreach (var item in items)
            {
                Items.Add(item);
                if (selectedNoteId is not null && string.Equals(item.Note.Id, selectedNoteId, StringComparison.Ordinal))
                {
                    selectedIdx = idx;
                }
                idx++;
            }

            if (selectedIdx >= 0)
            {
                SelectedIndex = selectedIdx;
            }
        }
        finally
        {
            EndUpdate();
        }
    }

    public void SelectNoteById(string? noteId)
    {
        if (string.IsNullOrEmpty(noteId))
        {
            SelectedIndex = -1;
            return;
        }

        for (var i = 0; i < Items.Count; i++)
        {
            if (Items[i] is NoteListItem item && string.Equals(item.Note.Id, noteId, StringComparison.Ordinal))
            {
                if (SelectedIndex != i)
                {
                    SelectedIndex = i;
                }
                return;
            }
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var idx = IndexFromPoint(e.Location);
        if (idx != _hoveredIndex)
        {
            _hoveredIndex = idx;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoveredIndex != -1)
        {
            _hoveredIndex = -1;
            Invalidate();
        }
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= Items.Count || Items[e.Index] is not NoteListItem item)
        {
            return;
        }

        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var isSelected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        var isHovered = e.Index == _hoveredIndex;

        using var outerBg = new SolidBrush(StudioTheme.Panel);
        g.FillRectangle(outerBg, e.Bounds);

        var cardRect = new RectangleF(
            e.Bounds.X + 4,
            e.Bounds.Y + 3,
            Math.Max(10, e.Bounds.Width - 10),
            Math.Max(10, e.Bounds.Height - 6));

        var nodeColor = StudioTheme.ParseHex(item.Note.ColorHex, StudioTheme.AccentCobalt);
        var cardFill = isSelected
            ? StudioTheme.ActiveSurface
            : isHovered
                ? StudioTheme.HoverSurface
                : StudioTheme.PanelElevated;
        var cardBorder = isSelected
            ? StudioTheme.WithAlpha(nodeColor, 185)
            : StudioTheme.Border;

        using var cardPath = StudioTheme.CreateRoundedRect(cardRect, 7f);
        using var cardBrush = new SolidBrush(cardFill);
        using var cardPen = new Pen(cardBorder, 1f);
        g.FillPath(cardBrush, cardPath);
        g.DrawPath(cardPen, cardPath);

        if (isSelected)
        {
            using var accentBar = new SolidBrush(nodeColor);
            g.FillRectangle(accentBar, cardRect.X + 1, cardRect.Y + 8, 3, cardRect.Height - 16);
        }

        // Node color dot
        var dotX = cardRect.X + 12;
        var dotY = cardRect.Y + 11;
        using (var dotBrush = new SolidBrush(nodeColor))
        {
            g.FillEllipse(dotBrush, dotX, dotY, 9, 9);
        }

        if (item.Note.Pinned)
        {
            using var pinPen = new Pen(StudioTheme.AccentAmber, 1.3f);
            g.DrawEllipse(pinPen, dotX - 2, dotY - 2, 13, 13);
        }

        // Title
        var titleRect = new Rectangle(
            (int)(cardRect.X + 28),
            (int)(cardRect.Y + 6),
            Math.Max(10, (int)(cardRect.Width - 36)),
            20);
        TextRenderer.DrawText(
            g,
            item.Note.Title,
            _titleFont,
            titleRect,
            StudioTheme.TextPrimary,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        // Badges row: outgoing, backlinks, focus minutes
        var badgeX = (int)(cardRect.X + 28);
        var badgeY = (int)(cardRect.Y + 28);

        badgeX = DrawBadge(g, $"-> {item.OutgoingCount}", badgeX, badgeY, StudioTheme.TextSecondary, StudioTheme.InputSurface);
        badgeX = DrawBadge(g, $"<- {item.BacklinkCount}", badgeX + 5, badgeY, StudioTheme.AccentCobalt, StudioTheme.WithAlpha(StudioTheme.AccentCobalt, 26));

        if (item.Note.FocusMinutesLogged > 0)
        {
            DrawBadge(
                g,
                $"{item.Note.FocusMinutesLogged:0.#}m",
                badgeX + 5,
                badgeY,
                StudioTheme.AccentAmber,
                StudioTheme.WithAlpha(StudioTheme.AccentAmber, 28));
        }
    }

    private int DrawBadge(Graphics g, string text, int x, int y, Color textColor, Color fillColor)
    {
        var textSize = TextRenderer.MeasureText(text, _metaFont);
        var width = textSize.Width + 6;
        var height = 17;
        var rect = new RectangleF(x, y, width, height);

        using var path = StudioTheme.CreateRoundedRect(rect, 4f);
        using var fill = new SolidBrush(fillColor);
        g.FillPath(fill, path);

        TextRenderer.DrawText(
            g,
            text,
            _metaFont,
            new Rectangle(x, y, width, height),
            textColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

        return x + width;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _titleFont.Dispose();
            _metaFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
