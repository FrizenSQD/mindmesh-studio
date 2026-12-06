using MindMesh.Core.Models;
using MindMesh.Desktop.Controls;
using MindMesh.Desktop.Theme;

namespace MindMesh.Desktop.Forms;

/// <summary>
/// Modal dialog for selecting source and target notes to compute and highlight the BFS shortest path.
/// </summary>
public sealed class ShortestPathDialog : Form
{
    private readonly ComboBox _fromBox;
    private readonly ComboBox _toBox;
    private readonly CheckBox _includeSharedTagsCheck;

    public ShortestPathDialog(IReadOnlyList<NoteNode> notes, string? defaultFromId = null)
    {
        Text = "Find Shortest Path Between Ideas";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(420, 218);
        BackColor = StudioTheme.Panel;
        ForeColor = StudioTheme.TextPrimary;
        Font = StudioTheme.CreateUiFont(9f);

        var sorted = notes.OrderBy(n => n.Title, StringComparer.OrdinalIgnoreCase).ToList();

        var fromLabel = new Label
        {
            Text = "Start Idea:",
            ForeColor = StudioTheme.TextSecondary,
            Location = new Point(20, 18),
            AutoSize = true
        };

        _fromBox = CreateComboBox(sorted, 20, 40, 380);
        if (!string.IsNullOrEmpty(defaultFromId))
        {
            var idx = sorted.FindIndex(n => string.Equals(n.Id, defaultFromId, StringComparison.Ordinal));
            if (idx >= 0)
            {
                _fromBox.SelectedIndex = idx;
            }
        }

        var toLabel = new Label
        {
            Text = "Target Idea:",
            ForeColor = StudioTheme.TextSecondary,
            Location = new Point(20, 78),
            AutoSize = true
        };

        _toBox = CreateComboBox(sorted, 20, 100, 380);
        if (sorted.Count > 1)
        {
            _toBox.SelectedIndex = _fromBox.SelectedIndex == 0 ? 1 : 0;
        }

        _includeSharedTagsCheck = new CheckBox
        {
            Text = "Traverse semantic shared-tag edges as bridges",
            ForeColor = StudioTheme.TextSecondary,
            BackColor = StudioTheme.Panel,
            Location = new Point(20, 136),
            AutoSize = true
        };

        var findBtn = new StudioButton
        {
            Text = "Highlight Path",
            Variant = StudioButtonVariant.Primary,
            AccentColor = StudioTheme.AccentAmber,
            Location = new Point(198, 170),
            Size = new Size(118, 32),
            Font = StudioTheme.CreateUiFont(9f, FontStyle.Bold)
        };
        findBtn.Click += (_, _) =>
        {
            DialogResult = DialogResult.OK;
            Close();
        };

        var cancelBtn = new StudioButton
        {
            Text = "Cancel",
            Variant = StudioButtonVariant.Secondary,
            Location = new Point(324, 170),
            Size = new Size(76, 32)
        };
        cancelBtn.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        Controls.AddRange([fromLabel, _fromBox, toLabel, _toBox, _includeSharedTagsCheck, findBtn, cancelBtn]);
    }

    public string? SelectedFromId => (_fromBox.SelectedItem as NoteItem)?.Note.Id;

    public string? SelectedToId => (_toBox.SelectedItem as NoteItem)?.Note.Id;

    public bool IncludeSharedTagEdges => _includeSharedTagsCheck.Checked;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        DarkWindowChrome.ApplyToForm(this);
    }

    private static ComboBox CreateComboBox(List<NoteNode> notes, int x, int y, int width)
    {
        var combo = new ComboBox
        {
            Location = new Point(x, y),
            Width = width,
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = StudioTheme.InputSurface,
            ForeColor = StudioTheme.TextPrimary,
            FlatStyle = FlatStyle.Flat
        };

        foreach (var note in notes)
        {
            combo.Items.Add(new NoteItem(note));
        }

        if (combo.Items.Count > 0)
        {
            combo.SelectedIndex = 0;
        }

        return combo;
    }

    private sealed record NoteItem(NoteNode Note)
    {
        public override string ToString() => Note.Title;
    }
}
