using System.ComponentModel;
using MindMesh.Desktop.Theme;

namespace MindMesh.Desktop.Controls;

/// <summary>
/// Interactive wrapping bar of tag filter pills (All, Orphans, and #tags).
/// </summary>
public sealed class TagPillBar : FlowLayoutPanel
{
    public const string AllFilter = "__ALL__";
    public const string OrphansFilter = "__ORPHANS__";

    private string _selectedFilter = AllFilter;

    public TagPillBar()
    {
        BackColor = StudioTheme.Panel;
        AutoScroll = true;
        WrapContents = true;
        FlowDirection = FlowDirection.LeftToRight;
        Padding = new Padding(0, 2, 0, 2);
        Margin = new Padding(0);
    }

    public event Action<string>? FilterSelected;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string SelectedFilter
    {
        get => _selectedFilter;
        set
        {
            _selectedFilter = string.IsNullOrWhiteSpace(value) ? AllFilter : value;
            UpdatePillHighlights();
        }
    }

    public void SetTags(IEnumerable<string> tags, int orphanCount)
    {
        SuspendLayout();
        try
        {
            foreach (Control existing in Controls)
            {
                existing.Dispose();
            }
            Controls.Clear();

            AddPill("All", AllFilter, StudioTheme.AccentCobalt);
            AddPill(orphanCount > 0 ? $"Orphans ({orphanCount})" : "Orphans", OrphansFilter, StudioTheme.AccentAmber);

            foreach (var tag in tags.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(t => t, StringComparer.OrdinalIgnoreCase))
            {
                AddPill("#" + tag, tag, StudioTheme.AccentCobalt);
            }

            UpdatePillHighlights();
        }
        finally
        {
            ResumeLayout(true);
        }
    }

    private void AddPill(string label, string filterValue, Color accent)
    {
        var btn = new StudioButton
        {
            Text = label,
            Tag = filterValue,
            Variant = StudioButtonVariant.Chip,
            AccentColor = accent,
            CornerRadius = 11f,
            Height = 24,
            Font = StudioTheme.CreateUiFont(8.2f, FontStyle.Regular),
            Margin = new Padding(0, 0, 5, 5)
        };
        btn.SizeToFitText(horizontalPadding: 16, minWidth: 38);
        btn.Click += (_, _) =>
        {
            _selectedFilter = filterValue;
            UpdatePillHighlights();
            FilterSelected?.Invoke(_selectedFilter);
        };

        Controls.Add(btn);
    }

    private void UpdatePillHighlights()
    {
        foreach (Control ctrl in Controls)
        {
            if (ctrl is StudioButton btn && btn.Tag is string filterValue)
            {
                btn.IsActive = string.Equals(filterValue, _selectedFilter, StringComparison.OrdinalIgnoreCase);
            }
        }
    }
}
