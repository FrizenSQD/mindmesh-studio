using MindMesh.Core.Focus;
using MindMesh.Core.Models;
using MindMesh.Core.Parsing;
using MindMesh.Core.Physics;
using MindMesh.Core.Storage;
using MindMesh.Desktop.Controls;
using MindMesh.Desktop.Theme;

namespace MindMesh.Desktop.Forms;

/// <summary>
/// Primary three-pane local-first editorial thinking studio window combining the searchable note
/// sidebar, live 60fps force-directed knowledge graph canvas, live [[Wiki-Link]] Markdown editor,
/// backlinks navigator, and docked Deep Focus Sprint tracker.
/// </summary>
public sealed class MainStudioForm : Form
{
    private WorkspaceRepository _repository;
    private readonly ForceGraphEngine _physicsEngine = new();
    private readonly FocusSprintTracker _focusTracker = new();

    private List<NoteNode> _notes = [];
    private IReadOnlyList<GraphEdge> _edges = [];
    private GraphMetrics _metrics = WikiLinkParser.ComputeMetrics([], []);
    private NoteNode? _activeNote;

    private bool _includeSharedTagEdges = true;
    private string _selectedTagFilter = TagPillBar.AllFilter;
    private bool _suppressEditorEvents;
    private bool _suppressListEvents;
    private bool _hasActivePathHighlight;

    private readonly System.Windows.Forms.Timer _autoSaveTimer;

    // Toolbar controls
    private readonly Label _workspaceBadgeLabel;
    private readonly StudioButton _tagEdgesBtn;
    private readonly StudioButton _physicsBtn;
    private readonly StudioButton _pathBtn;

    // Left sidebar controls
    private readonly TextBox _searchBox;
    private readonly TagPillBar _tagPillBar;
    private readonly NoteListControl _noteList;
    private readonly Label _sidebarSummaryLabel;

    // Center canvas
    private readonly GraphCanvasControl _graphCanvas;

    // Right editor controls
    private readonly TextBox _titleBox;
    private readonly TextBox _tagsBox;
    private readonly TextBox _markdownBox;
    private readonly StudioButton _pinBtn;
    private readonly StudioButton _deleteBtn;
    private readonly List<Panel> _colorSwatches = [];
    private readonly FlowLayoutPanel _connectionsPanel;
    private readonly Label _connectionsHeaderLabel;
    private readonly FocusSprintWidget _focusWidget;

    // Status bar
    private readonly Label _statusLabel;

    public MainStudioForm(string? workspaceDirectory = null)
    {
        var initialDir = string.IsNullOrWhiteSpace(workspaceDirectory)
            ? WorkspaceRepository.GetDefaultWorkspacePath()
            : workspaceDirectory;
        _repository = new WorkspaceRepository(initialDir);

        Text = "MindMesh Studio — Local-First Knowledge Graph & Focus Studio";
        MinimumSize = new Size(1080, 680);
        Size = new Size(1440, 880);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = StudioTheme.Background;
        ForeColor = StudioTheme.TextPrimary;
        Font = StudioTheme.CreateUiFont(9.2f);
        KeyPreview = true;
        Icon = DarkWindowChrome.CreateAppIcon();

        _autoSaveTimer = new System.Windows.Forms.Timer { Interval = 260 };
        _autoSaveTimer.Tick += OnAutoSaveTick;

        // ===== 1. TOP TOOLBAR =====
        var toolbar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 52,
            BackColor = StudioTheme.Panel,
            Padding = new Padding(14, 10, 14, 10)
        };
        toolbar.Paint += (_, pe) =>
        {
            using var pen = new Pen(StudioTheme.Border, 1f);
            pe.Graphics.DrawLine(pen, 0, toolbar.Height - 1, toolbar.Width, toolbar.Height - 1);
        };

        var brandDot = new Panel
        {
            Size = new Size(10, 10),
            Location = new Point(16, 21),
            BackColor = StudioTheme.AccentCobalt
        };
        brandDot.Paint += (_, pe) =>
        {
            pe.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            pe.Graphics.Clear(StudioTheme.Panel);
            using var b = new SolidBrush(StudioTheme.AccentCobalt);
            pe.Graphics.FillEllipse(b, 0, 0, 9, 9);
        };

        var brandTitle = new Label
        {
            Text = "MindMesh Studio",
            ForeColor = StudioTheme.TextPrimary,
            Font = StudioTheme.CreateUiFont(11f, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(34, 14)
        };

        _workspaceBadgeLabel = new Label
        {
            Text = _repository.WorkspaceName,
            ForeColor = StudioTheme.TextSecondary,
            BackColor = StudioTheme.PanelElevated,
            Font = StudioTheme.CreateUiFont(8.4f, FontStyle.Regular),
            AutoSize = true,
            Padding = new Padding(8, 3, 8, 3),
            Location = new Point(176, 15)
        };

        var toolbarButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            Width = 710,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = StudioTheme.Panel,
            Padding = new Padding(0, 1, 0, 0)
        };

        var openFolderBtn = CreateToolbarButton("Open Folder", StudioButtonVariant.Secondary, StudioTheme.AccentCobalt, OnOpenFolderClicked);
        var exportHtmlBtn = CreateToolbarButton("Export HTML", StudioButtonVariant.Secondary, StudioTheme.AccentMint, OnExportHtmlClicked);
        _pathBtn = CreateToolbarButton("Find Path", StudioButtonVariant.Toggle, StudioTheme.AccentAmber, OnFindPathClicked);
        var fitViewBtn = CreateToolbarButton("Fit View", StudioButtonVariant.Secondary, StudioTheme.AccentCobalt, (_, _) => _graphCanvas?.FitGraphToView());
        _physicsBtn = CreateToolbarButton("Physics: On", StudioButtonVariant.Toggle, StudioTheme.AccentMint, OnTogglePhysicsClicked);
        _physicsBtn.IsActive = true;
        _tagEdgesBtn = CreateToolbarButton("Tag Edges", StudioButtonVariant.Toggle, StudioTheme.AccentCobalt, OnToggleTagEdgesClicked);
        _tagEdgesBtn.IsActive = true;
        var newNoteBtn = CreateToolbarButton("+ New Note", StudioButtonVariant.Primary, StudioTheme.AccentCobalt, (_, _) => CreateNewNote());
        newNoteBtn.Font = StudioTheme.CreateUiFont(8.8f, FontStyle.Bold);
        newNoteBtn.SizeToFitText(24, 96);

        toolbarButtons.Controls.AddRange(
        [
            openFolderBtn,
            exportHtmlBtn,
            _pathBtn,
            fitViewBtn,
            _physicsBtn,
            _tagEdgesBtn,
            newNoteBtn
        ]);

        toolbar.Controls.AddRange([brandDot, brandTitle, _workspaceBadgeLabel, toolbarButtons]);

        // ===== 2. STATUS BAR =====
        var statusBar = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 26,
            BackColor = StudioTheme.Panel,
            Padding = new Padding(12, 4, 12, 4)
        };
        statusBar.Paint += (_, pe) =>
        {
            using var pen = new Pen(StudioTheme.Border, 1f);
            pe.Graphics.DrawLine(pen, 0, 0, statusBar.Width, 0);
        };

        _statusLabel = new Label
        {
            Dock = DockStyle.Fill,
            ForeColor = StudioTheme.TextSecondary,
            Font = StudioTheme.CreateUiFont(8.2f),
            TextAlign = ContentAlignment.MiddleLeft,
            Text = "Ready."
        };
        statusBar.Controls.Add(_statusLabel);

        // ===== 3. LEFT SIDEBAR =====
        var leftSidebar = new Panel
        {
            Dock = DockStyle.Left,
            Width = 272,
            BackColor = StudioTheme.Panel,
            Padding = new Padding(10, 10, 10, 8)
        };

        var searchWrap = CreateInputWrapper(height: 32);
        searchWrap.Dock = DockStyle.Top;
        _searchBox = new TextBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            BackColor = StudioTheme.InputSurface,
            ForeColor = StudioTheme.TextPrimary,
            Font = StudioTheme.CreateUiFont(9.2f),
            PlaceholderText = "Search notes, #tags, [[links]]..."
        };
        _searchBox.TextChanged += (_, _) => ApplyFilterAndRefreshSidebar();
        searchWrap.Controls.Add(_searchBox);

        var tagSectionLabel = CreateSectionHeader("FILTER BY TAG", topPadding: 10);
        _tagPillBar = new TagPillBar
        {
            Dock = DockStyle.Top,
            Height = 84
        };
        _tagPillBar.FilterSelected += filter =>
        {
            _selectedTagFilter = filter;
            ApplyFilterAndRefreshSidebar();
        };

        var notesSectionLabel = CreateSectionHeader("KNOWLEDGE NOTES", topPadding: 8);

        _sidebarSummaryLabel = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 24,
            ForeColor = StudioTheme.TextMuted,
            Font = StudioTheme.CreateUiFont(8.1f),
            TextAlign = ContentAlignment.MiddleLeft
        };

        _noteList = new NoteListControl
        {
            Dock = DockStyle.Fill
        };
        _noteList.SelectedIndexChanged += (_, _) =>
        {
            if (_suppressListEvents)
            {
                return;
            }

            if (_noteList.SelectedNote is { } selected)
            {
                SelectNote(selected, centerCamera: false);
            }
        };

        leftSidebar.Controls.Add(_noteList);
        leftSidebar.Controls.Add(notesSectionLabel);
        leftSidebar.Controls.Add(_tagPillBar);
        leftSidebar.Controls.Add(tagSectionLabel);
        leftSidebar.Controls.Add(searchWrap);
        leftSidebar.Controls.Add(_sidebarSummaryLabel);

        // ===== 4. RIGHT EDITOR & FOCUS PANEL =====
        var rightPanel = new Panel
        {
            Dock = DockStyle.Right,
            Width = 396,
            BackColor = StudioTheme.Panel,
            Padding = new Padding(0)
        };

        // Top metadata editor header
        var editorHeader = new Panel
        {
            Dock = DockStyle.Top,
            Height = 124,
            BackColor = StudioTheme.Panel,
            Padding = new Padding(12, 10, 12, 6)
        };

        var titleWrap = CreateInputWrapper(height: 36);
        titleWrap.Dock = DockStyle.Top;
        _titleBox = new TextBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            BackColor = StudioTheme.InputSurface,
            ForeColor = StudioTheme.TextPrimary,
            Font = StudioTheme.CreateUiFont(12f, FontStyle.Bold),
            PlaceholderText = "Note title..."
        };
        _titleBox.TextChanged += OnEditorContentChanged;
        titleWrap.Controls.Add(_titleBox);

        var actionsRow = new Panel
        {
            Dock = DockStyle.Top,
            Height = 36,
            BackColor = StudioTheme.Panel,
            Padding = new Padding(0, 6, 0, 4)
        };

        var swatchX = 0;
        foreach (var (_, hex) in StudioTheme.NodeColorPalette)
        {
            var swatchColor = StudioTheme.ParseHex(hex, StudioTheme.AccentCobalt);
            var swatch = new Panel
            {
                Size = new Size(20, 20),
                Location = new Point(swatchX, 8),
                Cursor = Cursors.Hand,
                Tag = hex,
                BackColor = StudioTheme.Panel
            };
            swatch.Paint += (s, pe) =>
            {
                if (s is not Panel p)
                {
                    return;
                }

                pe.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                var isCurrent = _activeNote is not null &&
                                string.Equals(_activeNote.ColorHex, p.Tag as string, StringComparison.OrdinalIgnoreCase);

                using var b = new SolidBrush(swatchColor);
                pe.Graphics.FillEllipse(b, 3, 3, 14, 14);

                if (isCurrent)
                {
                    using var ring = new Pen(Color.White, 1.8f);
                    pe.Graphics.DrawEllipse(ring, 1, 1, 17, 17);
                }
            };
            swatch.Click += (_, _) => SetActiveNoteColor(hex);
            _colorSwatches.Add(swatch);
            actionsRow.Controls.Add(swatch);
            swatchX += 24;
        }

        _deleteBtn = new StudioButton
        {
            Text = "Delete",
            Variant = StudioButtonVariant.Danger,
            Dock = DockStyle.Right,
            Width = 68,
            Height = 26,
            Font = StudioTheme.CreateUiFont(8.4f)
        };
        _deleteBtn.Click += OnDeleteNoteClicked;

        var actionSpacer = new Panel { Dock = DockStyle.Right, Width = 6, BackColor = StudioTheme.Panel };

        _pinBtn = new StudioButton
        {
            Text = "Pin",
            Variant = StudioButtonVariant.Toggle,
            AccentColor = StudioTheme.AccentAmber,
            Dock = DockStyle.Right,
            Width = 64,
            Height = 26,
            Font = StudioTheme.CreateUiFont(8.4f)
        };
        _pinBtn.Click += OnTogglePinClicked;

        actionsRow.Controls.Add(_pinBtn);
        actionsRow.Controls.Add(actionSpacer);
        actionsRow.Controls.Add(_deleteBtn);

        var tagsWrap = CreateInputWrapper(height: 30);
        tagsWrap.Dock = DockStyle.Top;
        _tagsBox = new TextBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            BackColor = StudioTheme.InputSurface,
            ForeColor = StudioTheme.AccentCobalt,
            Font = StudioTheme.CreateUiFont(8.8f),
            PlaceholderText = "tags: architecture, pkm, synthesis"
        };
        _tagsBox.TextChanged += OnEditorContentChanged;
        tagsWrap.Controls.Add(_tagsBox);

        editorHeader.Controls.Add(tagsWrap);
        editorHeader.Controls.Add(actionsRow);
        editorHeader.Controls.Add(titleWrap);

        // Focus Sprint docked widget at bottom
        _focusWidget = new FocusSprintWidget(_focusTracker)
        {
            Dock = DockStyle.Bottom
        };
        _focusWidget.ProgressChanged += (noteId, progress) =>
        {
            _graphCanvas?.SetActiveSprintIndicator(noteId, progress);
        };
        _focusWidget.SessionRecorded += OnFocusSessionRecorded;

        // Connections (Backlinks, Outgoing, Unresolved +Create) panel
        var connectionsContainer = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 114,
            BackColor = StudioTheme.Panel,
            Padding = new Padding(12, 6, 12, 6)
        };
        connectionsContainer.Paint += (_, pe) =>
        {
            using var pen = new Pen(StudioTheme.Border, 1f);
            pe.Graphics.DrawLine(pen, 0, 0, connectionsContainer.Width, 0);
        };

        _connectionsHeaderLabel = new Label
        {
            Text = "CONNECTIONS (BACKLINKS & WIKI-LINKS)",
            Dock = DockStyle.Top,
            Height = 18,
            ForeColor = StudioTheme.TextMuted,
            Font = StudioTheme.CreateUiFont(7.7f, FontStyle.Bold)
        };

        _connectionsPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            WrapContents = true,
            BackColor = StudioTheme.Panel,
            Padding = new Padding(0, 4, 0, 0)
        };

        connectionsContainer.Controls.Add(_connectionsPanel);
        connectionsContainer.Controls.Add(_connectionsHeaderLabel);

        // Markdown editor body
        var markdownOuter = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = StudioTheme.Panel,
            Padding = new Padding(12, 4, 12, 8)
        };

        var markdownBorder = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = StudioTheme.InputSurface,
            Padding = new Padding(10, 8, 6, 8)
        };
        markdownBorder.Paint += (_, pe) =>
        {
            using var pen = new Pen(StudioTheme.Border, 1f);
            pe.Graphics.DrawRectangle(pen, 0, 0, markdownBorder.Width - 1, markdownBorder.Height - 1);
        };

        _markdownBox = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            AcceptsTab = true,
            WordWrap = true,
            ScrollBars = ScrollBars.Vertical,
            BorderStyle = BorderStyle.None,
            BackColor = StudioTheme.InputSurface,
            ForeColor = StudioTheme.TextPrimary,
            Font = StudioTheme.CreateMonoFont(9.6f)
        };
        _markdownBox.TextChanged += OnEditorContentChanged;
        markdownBorder.Controls.Add(_markdownBox);
        markdownOuter.Controls.Add(markdownBorder);

        rightPanel.Controls.Add(markdownOuter);
        rightPanel.Controls.Add(editorHeader);
        rightPanel.Controls.Add(connectionsContainer);
        rightPanel.Controls.Add(_focusWidget);

        // ===== 5. CENTER CANVAS & SPLITTERS =====
        _graphCanvas = new GraphCanvasControl(_physicsEngine)
        {
            Dock = DockStyle.Fill
        };
        _graphCanvas.NodeSelected += node => SelectNote(node, centerCamera: false);
        _graphCanvas.NodePinToggled += node =>
        {
            if (_activeNote is not null && string.Equals(_activeNote.Id, node.Id, StringComparison.Ordinal))
            {
                _pinBtn.IsActive = node.Pinned;
                _pinBtn.Text = node.Pinned ? "Pinned" : "Pin";
            }
            ApplyFilterAndRefreshSidebar();
            SetStatus(node.Pinned ? $"Pinned '{node.Title}'." : $"Unpinned '{node.Title}'.");
        };
        _graphCanvas.LayoutChanged += () => _repository.SaveLayout(_notes);
        _graphCanvas.CreateNoteRequestedAt += (wx, wy) => CreateNewNote(worldPos: (wx, wy));

        var leftSplitter = new Splitter
        {
            Dock = DockStyle.Left,
            Width = 4,
            BackColor = StudioTheme.Border,
            MinSize = 210,
            MinExtra = 320
        };

        var rightSplitter = new Splitter
        {
            Dock = DockStyle.Right,
            Width = 4,
            BackColor = StudioTheme.Border,
            MinSize = 310,
            MinExtra = 320
        };

        // Add in Dock order: Fill first, then Left/Right/Splitters, then Top/Bottom
        Controls.Add(_graphCanvas);
        Controls.Add(leftSplitter);
        Controls.Add(leftSidebar);
        Controls.Add(rightSplitter);
        Controls.Add(rightPanel);
        Controls.Add(toolbar);
        Controls.Add(statusBar);

        LoadWorkspaceAndRefresh(seedIfEmpty: true);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        DarkWindowChrome.ApplyToForm(this);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _graphCanvas.FitGraphToView();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        if (e.Control && e.KeyCode == Keys.N)
        {
            e.SuppressKeyPress = true;
            CreateNewNote();
        }
        else if (e.Control && e.KeyCode == Keys.F)
        {
            e.SuppressKeyPress = true;
            _searchBox.Focus();
            _searchBox.SelectAll();
        }
        else if (e.Control && e.KeyCode == Keys.S)
        {
            e.SuppressKeyPress = true;
            FlushActiveNoteChanges();
            _repository.SaveLayout(_notes);
            SetStatus("Saved note and graph layout.");
        }
        else if (e.Control && e.KeyCode == Keys.D0)
        {
            e.SuppressKeyPress = true;
            _graphCanvas.FitGraphToView();
        }
        else if (e.KeyCode == Keys.Escape && _hasActivePathHighlight)
        {
            ClearPathHighlight();
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        FlushActiveNoteChanges();
        _repository.SaveLayout(_notes);
        _repository.SaveFocusSessions(_focusTracker.Sessions);
        base.OnFormClosing(e);
    }

    private void LoadWorkspaceAndRefresh(bool seedIfEmpty)
    {
        var seeded = _repository.EnsureInitialized(seedIfEmpty);
        var data = _repository.LoadWorkspace();
        _notes = data.Notes;
        _focusTracker.LoadSessions(data.Sessions);

        if (_notes.Any(n => !n.HasExplicitPosition))
        {
            _physicsEngine.InitializeLayout(_notes, seed: 2026, baseRadius: 220.0, forceReset: false);
        }

        _workspaceBadgeLabel.Text = _repository.WorkspaceName;
        _selectedTagFilter = TagPillBar.AllFilter;
        ClearPathHighlight();

        RebuildGraphTopology(wakePhysics: true);
        RefreshTagPills();
        ApplyFilterAndRefreshSidebar();

        if (_notes.Count > 0)
        {
            SelectNote(_notes[0], centerCamera: false);
        }
        else
        {
            SelectNote(null, centerCamera: false);
        }

        _focusWidget.RefreshStats();
        _graphCanvas.FitGraphToView();

        var suffix = seeded ? " (seeded starter 8-note knowledge mesh)" : string.Empty;
        SetStatus($"Loaded {_notes.Count} notes from {_repository.WorkspaceDirectory}{suffix}");
    }

    private void RebuildGraphTopology(bool wakePhysics)
    {
        _edges = WikiLinkParser.BuildGraphEdges(_notes, _includeSharedTagEdges);
        _metrics = WikiLinkParser.ComputeMetrics(_notes, _edges);
        _graphCanvas.SetGraphData(_notes, _edges, _metrics.TotalDegrees, wakePhysics);
        _sidebarSummaryLabel.Text = $"{_metrics.NodeCount} notes  |  {_metrics.WikiEdgeCount} wiki-links  |  {_metrics.OrphanCount} orphans";
    }

    private void RefreshTagPills()
    {
        var allTags = _notes
            .SelectMany(WikiLinkParser.GetEffectiveTags)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(t => t, StringComparer.OrdinalIgnoreCase)
            .ToList();

        _tagPillBar.SetTags(allTags, _metrics.OrphanCount);
        _tagPillBar.SelectedFilter = _selectedTagFilter;
    }

    private void ApplyFilterAndRefreshSidebar()
    {
        var query = _searchBox.Text.Trim();
        var orphanIds = _selectedTagFilter == TagPillBar.OrphansFilter
            ? WikiLinkParser.FindOrphanNotes(_notes, _edges).Select(n => n.Id).ToHashSet(StringComparer.Ordinal)
            : null;

        var filtered = new List<NoteNode>();
        foreach (var note in _notes)
        {
            if (orphanIds is not null && !orphanIds.Contains(note.Id))
            {
                continue;
            }

            if (_selectedTagFilter is not (TagPillBar.AllFilter or TagPillBar.OrphansFilter))
            {
                var tags = WikiLinkParser.GetEffectiveTags(note);
                if (!tags.Contains(_selectedTagFilter, StringComparer.OrdinalIgnoreCase))
                {
                    continue;
                }
            }

            if (query.Length > 0)
            {
                var q = query.TrimStart('#');
                var hitTitle = note.Title.Contains(query, StringComparison.OrdinalIgnoreCase);
                var hitBody = note.MarkdownBody.Contains(query, StringComparison.OrdinalIgnoreCase);
                var hitTag = WikiLinkParser.GetEffectiveTags(note)
                    .Any(t => t.Contains(q, StringComparison.OrdinalIgnoreCase));

                if (!hitTitle && !hitBody && !hitTag)
                {
                    continue;
                }
            }

            filtered.Add(note);
        }

        var ordered = filtered
            .OrderByDescending(n => n.Pinned)
            .ThenByDescending(n => _metrics.BacklinkCounts.TryGetValue(n.Id, out var b) ? b : 0)
            .ThenBy(n => n.Title, StringComparer.OrdinalIgnoreCase)
            .Select(n => new NoteListItem(
                n,
                _metrics.OutgoingCounts.TryGetValue(n.Id, out var o) ? o : 0,
                _metrics.BacklinkCounts.TryGetValue(n.Id, out var b) ? b : 0))
            .ToList();

        _suppressListEvents = true;
        try
        {
            _noteList.SetItems(ordered, _activeNote?.Id);
        }
        finally
        {
            _suppressListEvents = false;
        }

        var isFiltering = query.Length > 0 || _selectedTagFilter != TagPillBar.AllFilter;
        _graphCanvas.SetFilterMatchIds(isFiltering
            ? filtered.Select(n => n.Id).ToHashSet(StringComparer.Ordinal)
            : null);
    }

    private void SelectNote(NoteNode? note, bool centerCamera)
    {
        if (_activeNote is not null && !ReferenceEquals(_activeNote, note))
        {
            FlushActiveNoteChanges();
        }

        _activeNote = note;
        _graphCanvas.SelectedNodeId = note?.Id;

        _suppressListEvents = true;
        try
        {
            _noteList.SelectNoteById(note?.Id);
        }
        finally
        {
            _suppressListEvents = false;
        }

        _suppressEditorEvents = true;
        try
        {
            var hasNote = note is not null;
            _titleBox.Enabled = hasNote;
            _tagsBox.Enabled = hasNote;
            _markdownBox.Enabled = hasNote;
            _pinBtn.Enabled = hasNote;
            _deleteBtn.Enabled = hasNote;

            if (note is not null)
            {
                _titleBox.Text = note.Title;
                _tagsBox.Text = string.Join(", ", note.Tags);
                _markdownBox.Text = note.MarkdownBody.Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
                _pinBtn.IsActive = note.Pinned;
                _pinBtn.Text = note.Pinned ? "Pinned" : "Pin";
            }
            else
            {
                _titleBox.Text = string.Empty;
                _tagsBox.Text = string.Empty;
                _markdownBox.Text = string.Empty;
                _pinBtn.IsActive = false;
                _pinBtn.Text = "Pin";
            }
        }
        finally
        {
            _suppressEditorEvents = false;
        }

        foreach (var swatch in _colorSwatches)
        {
            swatch.Invalidate();
        }

        _focusWidget.SetActiveNote(note);
        RefreshConnectionsPanel();

        if (note is not null && centerCamera)
        {
            _graphCanvas.CenterOnNode(note);
        }
    }

    private void RefreshConnectionsPanel()
    {
        _connectionsPanel.SuspendLayout();
        try
        {
            foreach (Control c in _connectionsPanel.Controls)
            {
                c.Dispose();
            }
            _connectionsPanel.Controls.Clear();

            if (_activeNote is null)
            {
                _connectionsHeaderLabel.Text = "CONNECTIONS";
                return;
            }

            var backlinks = WikiLinkParser.GetBacklinks(_activeNote.Id, _notes, _edges);
            var outgoing = WikiLinkParser.GetOutgoingLinks(_activeNote.Id, _notes, _edges);
            var unresolved = WikiLinkParser.GetUnresolvedTargetsForNote(_activeNote, _notes);

            _connectionsHeaderLabel.Text = $"CONNECTIONS  |  {backlinks.Count} backlinks  |  {outgoing.Count} outgoing";

            foreach (var bl in backlinks)
            {
                AddConnectionChip($"<- {bl.Title}", StudioTheme.AccentCobalt, () => SelectNote(bl, centerCamera: true));
            }

            foreach (var outNote in outgoing)
            {
                AddConnectionChip($"-> {outNote.Title}", StudioTheme.AccentMint, () => SelectNote(outNote, centerCamera: true));
            }

            foreach (var missingTitle in unresolved)
            {
                var captured = missingTitle;
                AddConnectionChip($"+ Create \"{captured}\"", StudioTheme.AccentAmber, () => CreateNewNote(customTitle: captured, linkFrom: _activeNote));
            }

            if (backlinks.Count == 0 && outgoing.Count == 0 && unresolved.Count == 0)
            {
                var hint = new Label
                {
                    Text = "Type [[Note Title]] in Markdown to create live graph links.",
                    ForeColor = StudioTheme.TextMuted,
                    Font = StudioTheme.CreateUiFont(8.2f),
                    AutoSize = true,
                    Margin = new Padding(0, 4, 0, 0)
                };
                _connectionsPanel.Controls.Add(hint);
            }
        }
        finally
        {
            _connectionsPanel.ResumeLayout(true);
        }
    }

    private void AddConnectionChip(string text, Color accent, Action onClick)
    {
        var chip = new StudioButton
        {
            Text = text,
            Variant = StudioButtonVariant.Chip,
            AccentColor = accent,
            IsActive = true,
            CornerRadius = 6f,
            Height = 24,
            Font = StudioTheme.CreateUiFont(8.1f),
            Margin = new Padding(0, 0, 6, 6)
        };
        chip.SizeToFitText(18, 56);
        chip.Click += (_, _) => onClick();
        _connectionsPanel.Controls.Add(chip);
    }

    private void OnEditorContentChanged(object? sender, EventArgs e)
    {
        if (_suppressEditorEvents || _activeNote is null)
        {
            return;
        }

        _autoSaveTimer.Stop();
        _autoSaveTimer.Start();
    }

    private void OnAutoSaveTick(object? sender, EventArgs e)
    {
        _autoSaveTimer.Stop();
        FlushActiveNoteChanges();
    }

    private void FlushActiveNoteChanges()
    {
        if (_activeNote is null)
        {
            return;
        }

        _autoSaveTimer.Stop();

        var newTitle = _titleBox.Text.Trim();
        if (newTitle.Length == 0)
        {
            newTitle = "Untitled Note";
        }

        var parsedTags = _tagsBox.Text
            .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries)
            .Select(NoteNode.NormalizeSingleTag)
            .Where(t => !string.IsNullOrEmpty(t))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var newBody = _markdownBox.Text.Replace("\r\n", "\n");

        var changed = !string.Equals(_activeNote.Title, newTitle, StringComparison.Ordinal) ||
                      !string.Equals(_activeNote.MarkdownBody, newBody, StringComparison.Ordinal) ||
                      !_activeNote.Tags.SequenceEqual(parsedTags, StringComparer.OrdinalIgnoreCase);

        if (!changed)
        {
            return;
        }

        var oldTitle = _activeNote.Title;
        var titleChanged = !string.Equals(oldTitle, newTitle, StringComparison.Ordinal);

        _activeNote.Title = newTitle;
        _activeNote.Slug = SlugHelper.ToSlug(newTitle);
        _activeNote.Tags = parsedTags;
        _activeNote.MarkdownBody = newBody;
        _activeNote.UpdatedAt = DateTimeOffset.UtcNow;

        var savedPath = _repository.SaveNote(_activeNote);

        if (titleChanged)
        {
            foreach (var other in _notes)
            {
                if (ReferenceEquals(other, _activeNote) || string.IsNullOrEmpty(other.MarkdownBody))
                {
                    continue;
                }

                var updatedBody = WikiLinkParser.RewriteLinksOnRename(
                    other.MarkdownBody, _activeNote.Id, oldTitle, newTitle);
                if (!string.Equals(updatedBody, other.MarkdownBody, StringComparison.Ordinal))
                {
                    other.MarkdownBody = updatedBody;
                    other.UpdatedAt = DateTimeOffset.UtcNow;
                    _repository.SaveNote(other);
                }
            }
        }

        RebuildGraphTopology(wakePhysics: true);
        RefreshTagPills();
        ApplyFilterAndRefreshSidebar();
        RefreshConnectionsPanel();
        SetStatus($"Auto-saved {Path.GetFileName(savedPath)}");
    }

    private void CreateNewNote(string? customTitle = null, (double X, double Y)? worldPos = null, NoteNode? linkFrom = null)
    {
        FlushActiveNoteChanges();

        var baseTitle = string.IsNullOrWhiteSpace(customTitle)
            ? $"New Idea {_notes.Count + 1}"
            : customTitle.Trim();

        var uniqueTitle = baseTitle;
        var suffix = 2;
        while (_notes.Any(n => string.Equals(n.Title, uniqueTitle, StringComparison.OrdinalIgnoreCase)))
        {
            uniqueTitle = $"{baseTitle} {suffix++}";
        }

        var colorPalette = StudioTheme.NodeColorPalette;
        var pickedHex = colorPalette[_notes.Count % colorPalette.Length].Hex;
        var now = DateTimeOffset.UtcNow;

        var x = worldPos?.X ?? (_activeNote is not null ? _activeNote.X + 115.0 : 0.0);
        var y = worldPos?.Y ?? (_activeNote is not null ? _activeNote.Y + 45.0 : 0.0);

        var body = linkFrom is not null
            ? $"# {uniqueTitle}\n\nConnected from [[{linkFrom.Id}|{linkFrom.Title}]].\n\n"
            : $"# {uniqueTitle}\n\nCapture your thoughts here and connect ideas using [[Wiki-Links]].\n";

        var note = new NoteNode
        {
            Id = "note-" + Guid.NewGuid().ToString("N")[..8],
            Title = uniqueTitle,
            Slug = SlugHelper.ToSlug(uniqueTitle),
            MarkdownBody = body,
            Tags = ["idea"],
            ColorHex = pickedHex,
            X = x,
            Y = y,
            HasExplicitPosition = true,
            CreatedAt = now,
            UpdatedAt = now
        };

        _notes.Add(note);
        _repository.SaveNote(note);
        _repository.SaveLayout(_notes);

        RebuildGraphTopology(wakePhysics: true);
        RefreshTagPills();
        ApplyFilterAndRefreshSidebar();
        SelectNote(note, centerCamera: true);

        _titleBox.Focus();
        _titleBox.SelectAll();
        SetStatus($"Created note '{note.Title}'.");
    }

    private void SetActiveNoteColor(string hex)
    {
        if (_activeNote is null)
        {
            return;
        }

        _activeNote.ColorHex = NoteNode.NormalizeHexColor(hex);
        _activeNote.UpdatedAt = DateTimeOffset.UtcNow;
        _repository.SaveNote(_activeNote);

        foreach (var swatch in _colorSwatches)
        {
            swatch.Invalidate();
        }

        ApplyFilterAndRefreshSidebar();
        _graphCanvas.Invalidate();
        SetStatus($"Updated color for '{_activeNote.Title}'.");
    }

    private void OnTogglePinClicked(object? sender, EventArgs e)
    {
        if (_activeNote is null)
        {
            return;
        }

        _activeNote.Pinned = !_activeNote.Pinned;
        _activeNote.Vx = 0;
        _activeNote.Vy = 0;
        _pinBtn.IsActive = _activeNote.Pinned;
        _pinBtn.Text = _activeNote.Pinned ? "Pinned" : "Pin";

        _repository.SaveLayout(_notes);
        ApplyFilterAndRefreshSidebar();
        _graphCanvas.Invalidate();
        SetStatus(_activeNote.Pinned ? $"Pinned '{_activeNote.Title}'." : $"Unpinned '{_activeNote.Title}'.");
    }

    private void OnDeleteNoteClicked(object? sender, EventArgs e)
    {
        if (_activeNote is null)
        {
            return;
        }

        var target = _activeNote;
        var confirm = MessageBox.Show(
            this,
            $"Delete note \"{target.Title}\" from disk?",
            "Delete Note",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning);

        if (confirm != DialogResult.Yes)
        {
            return;
        }

        _autoSaveTimer.Stop();
        _repository.DeleteNote(target);
        _notes.Remove(target);
        _activeNote = null;
        _repository.SaveLayout(_notes);

        RebuildGraphTopology(wakePhysics: true);
        RefreshTagPills();
        ApplyFilterAndRefreshSidebar();
        SelectNote(_notes.FirstOrDefault(), centerCamera: false);
        SetStatus($"Deleted '{target.Title}'.");
    }

    private void OnToggleTagEdgesClicked(object? sender, EventArgs e)
    {
        _includeSharedTagEdges = !_includeSharedTagEdges;
        _tagEdgesBtn.IsActive = _includeSharedTagEdges;
        RebuildGraphTopology(wakePhysics: true);
        SetStatus(_includeSharedTagEdges ? "Shared-tag semantic edges enabled." : "Showing explicit [[Wiki-Link]] edges only.");
    }

    private void OnTogglePhysicsClicked(object? sender, EventArgs e)
    {
        _graphCanvas.PhysicsEnabled = !_graphCanvas.PhysicsEnabled;
        _physicsBtn.IsActive = _graphCanvas.PhysicsEnabled;
        _physicsBtn.Text = _graphCanvas.PhysicsEnabled ? "Physics: On" : "Physics: Paused";
        SetStatus(_graphCanvas.PhysicsEnabled ? "Force simulation resumed." : "Force simulation paused.");
    }

    private void OnFindPathClicked(object? sender, EventArgs e)
    {
        if (_hasActivePathHighlight)
        {
            ClearPathHighlight();
            SetStatus("Cleared shortest-path highlight.");
            return;
        }

        if (_notes.Count < 2)
        {
            SetStatus("Create at least two notes to compute a shortest path.");
            return;
        }

        using var dialog = new ShortestPathDialog(_notes, _activeNote?.Id);
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var fromId = dialog.SelectedFromId;
        var toId = dialog.SelectedToId;
        if (string.IsNullOrEmpty(fromId) || string.IsNullOrEmpty(toId))
        {
            return;
        }

        var edgesForSearch = dialog.IncludeSharedTagEdges
            ? WikiLinkParser.BuildGraphEdges(_notes, includeSharedTagEdges: true)
            : _edges;

        var path = WikiLinkParser.FindShortestPath(
            fromId,
            toId,
            _notes,
            edgesForSearch,
            directed: false,
            includeSharedTagEdges: dialog.IncludeSharedTagEdges);

        if (path.Count < 2)
        {
            MessageBox.Show(
                this,
                "No path connects these two notes yet. Add a [[Wiki-Link]] bridge or enable shared-tag traversal.",
                "No Path Found",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        _hasActivePathHighlight = true;
        _pathBtn.IsActive = true;
        _pathBtn.Text = "Clear Path";
        _graphCanvas.SetHighlightedPath(path);
        SetStatus($"Highlighted shortest path ({path.Count - 1} hops). Press Esc or click Clear Path to dismiss.");
    }

    private void ClearPathHighlight()
    {
        _hasActivePathHighlight = false;
        _pathBtn.IsActive = false;
        _pathBtn.Text = "Find Path";
        _graphCanvas.SetHighlightedPath([]);
    }

    private void OnExportHtmlClicked(object? sender, EventArgs e)
    {
        FlushActiveNoteChanges();
        using var dialog = new SaveFileDialog
        {
            Title = "Export Standalone Interactive HTML Knowledge Graph",
            Filter = "HTML Files (*.html)|*.html",
            FileName = $"{SlugHelper.ToSlug(_repository.WorkspaceName)}-graph.html"
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var snapshot = WikiLinkParser.CreateSnapshot(_repository.WorkspaceName, _notes, _includeSharedTagEdges);
        GraphHtmlExporter.ExportToFile(snapshot, dialog.FileName);
        SetStatus($"Exported interactive HTML graph snapshot to {dialog.FileName}");
    }

    private void OnOpenFolderClicked(object? sender, EventArgs e)
    {
        FlushActiveNoteChanges();
        _repository.SaveLayout(_notes);
        _repository.SaveFocusSessions(_focusTracker.Sessions);

        using var dialog = new FolderBrowserDialog
        {
            Description = "Select a local Markdown workspace folder for MindMesh Studio",
            InitialDirectory = _repository.WorkspaceDirectory,
            UseDescriptionForTitle = true
        };

        if (dialog.ShowDialog(this) != DialogResult.OK || string.IsNullOrWhiteSpace(dialog.SelectedPath))
        {
            return;
        }

        _repository = new WorkspaceRepository(dialog.SelectedPath);
        LoadWorkspaceAndRefresh(seedIfEmpty: true);
    }

    private void OnFocusSessionRecorded(FocusSession session)
    {
        var target = _notes.FirstOrDefault(n => string.Equals(n.Id, session.NoteId, StringComparison.Ordinal));
        if (target is not null)
        {
            _repository.SaveNote(target);
        }

        _repository.SaveFocusSessions(_focusTracker.Sessions);
        RebuildGraphTopology(wakePhysics: false);
        ApplyFilterAndRefreshSidebar();
        _focusWidget.RefreshStats();
        SetStatus($"Focus sprint logged: +{session.CompletedMinutes:0.#}m on '{session.NoteTitle}'.");
    }

    private void SetStatus(string message)
    {
        _statusLabel.Text = message;
    }

    private static StudioButton CreateToolbarButton(
        string text,
        StudioButtonVariant variant,
        Color accent,
        EventHandler onClick)
    {
        var btn = new StudioButton
        {
            Text = text,
            Variant = variant,
            AccentColor = accent,
            Height = 30,
            Margin = new Padding(6, 0, 0, 0),
            Font = StudioTheme.CreateUiFont(8.5f)
        };
        btn.SizeToFitText(20, 74);
        btn.Click += onClick;
        return btn;
    }

    private static Panel CreateInputWrapper(int height)
    {
        var wrapper = new Panel
        {
            Height = height,
            BackColor = StudioTheme.InputSurface,
            Padding = new Padding(8, 6, 8, 5)
        };
        wrapper.Paint += (_, pe) =>
        {
            using var pen = new Pen(StudioTheme.Border, 1f);
            pe.Graphics.DrawRectangle(pen, 0, 0, wrapper.Width - 1, wrapper.Height - 1);
        };
        return wrapper;
    }

    private static Label CreateSectionHeader(string text, int topPadding)
    {
        return new Label
        {
            Text = text,
            Dock = DockStyle.Top,
            Height = 18 + topPadding,
            Padding = new Padding(2, topPadding, 0, 2),
            ForeColor = StudioTheme.TextMuted,
            Font = StudioTheme.CreateUiFont(7.7f, FontStyle.Bold)
        };
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _autoSaveTimer.Stop();
            _autoSaveTimer.Dispose();
        }
        base.Dispose(disposing);
    }
}
