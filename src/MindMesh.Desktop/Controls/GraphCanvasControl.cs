using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using MindMesh.Core.Models;
using MindMesh.Core.Physics;
using MindMesh.Desktop.Theme;

namespace MindMesh.Desktop.Controls;

/// <summary>
/// Double-buffered anti-aliased 60fps GDI+ interactive canvas rendering the live force-directed
/// knowledge graph with curved directed wiki-links, neighborhood highlighting, drag/pin, pan/zoom,
/// active focus-sprint progress halos, and BFS shortest-path highlighting.
/// </summary>
public sealed class GraphCanvasControl : Control
{
    private readonly ForceGraphEngine _engine;
    private readonly System.Windows.Forms.Timer _frameTimer;
    private readonly Font _labelFont;
    private readonly Font _labelBoldFont;
    private readonly Font _hudFont;

    private IList<NoteNode> _notes = [];
    private IReadOnlyList<GraphEdge> _edges = [];
    private IReadOnlyDictionary<string, int> _degreeMap = new Dictionary<string, int>();
    private HashSet<string>? _matchingFilterIds;
    private IReadOnlyList<string> _highlightedPath = [];

    private string? _selectedNodeId;
    private string? _hoveredNodeId;
    private string? _activeSprintNoteId;
    private double _activeSprintProgress;

    private NoteNode? _draggedNode;
    private bool _didMoveDraggedNode;
    private bool _isPanning;
    private Point _lastMousePoint;
    private bool _physicsEnabled = true;
    private double _lastEnergy = 1.0;
    private int _wakeFramesRemaining = 140;

    public GraphCanvasControl(ForceGraphEngine engine)
    {
        _engine = engine;
        Camera = new CameraTransform();

        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);

        BackColor = StudioTheme.Background;
        TabStop = true;

        _labelFont = StudioTheme.CreateUiFont(8.8f, FontStyle.Regular);
        _labelBoldFont = StudioTheme.CreateUiFont(9.0f, FontStyle.Bold);
        _hudFont = StudioTheme.CreateUiFont(8.2f, FontStyle.Regular);

        _frameTimer = new System.Windows.Forms.Timer { Interval = 16 };
        _frameTimer.Tick += OnFrameTick;
        _frameTimer.Start();
    }

    public CameraTransform Camera { get; }

    public event Action<NoteNode>? NodeSelected;

    public event Action<NoteNode>? NodePinToggled;

    public event Action? LayoutChanged;

    public event Action<double, double>? CreateNoteRequestedAt;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool PhysicsEnabled
    {
        get => _physicsEnabled;
        set
        {
            _physicsEnabled = value;
            if (value)
            {
                WakePhysics();
            }
            Invalidate();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string? SelectedNodeId
    {
        get => _selectedNodeId;
        set
        {
            _selectedNodeId = value;
            Invalidate();
        }
    }

    public void SetGraphData(
        IList<NoteNode> notes,
        IReadOnlyList<GraphEdge> edges,
        IReadOnlyDictionary<string, int> degreeMap,
        bool wakePhysics = true)
    {
        _notes = notes;
        _edges = edges;
        _degreeMap = degreeMap;
        if (wakePhysics)
        {
            WakePhysics(150);
        }
        Invalidate();
    }

    public void SetFilterMatchIds(HashSet<string>? matchingIds)
    {
        _matchingFilterIds = matchingIds;
        Invalidate();
    }

    public void SetHighlightedPath(IReadOnlyList<string> pathIds)
    {
        _highlightedPath = pathIds ?? [];
        Invalidate();
    }

    public void SetActiveSprintIndicator(string? noteId, double progress)
    {
        _activeSprintNoteId = noteId;
        _activeSprintProgress = Math.Clamp(progress, 0.0, 1.0);
        Invalidate();
    }

    public void WakePhysics(int frames = 160)
    {
        _wakeFramesRemaining = Math.Max(_wakeFramesRemaining, frames);
        _lastEnergy = Math.Max(_lastEnergy, 1.0);
    }

    public void FitGraphToView()
    {
        if (Width > 20 && Height > 20)
        {
            Camera.FitToNodes(_notes.ToList(), Width, Height, padding: 95.0);
            Invalidate();
        }
    }

    public void CenterOnNode(NoteNode node)
    {
        Camera.CenterX = node.X;
        Camera.CenterY = node.Y;
        Invalidate();
    }

    private void OnFrameTick(object? sender, EventArgs e)
    {
        if (_notes.Count == 0)
        {
            return;
        }

        if (_physicsEnabled && (_draggedNode is not null || _wakeFramesRemaining > 0 || _lastEnergy > 0.02))
        {
            _lastEnergy = _engine.Step(_notes, _edges, dt: 0.72, draggedNodeId: _draggedNode?.Id);
            if (_wakeFramesRemaining > 0)
            {
                _wakeFramesRemaining--;
            }

            Invalidate();
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        _lastMousePoint = e.Location;

        var hit = _engine.HitTest(e.X, e.Y, Width, Height, Camera, _notes.ToList(), _degreeMap);

        if (e.Button == MouseButtons.Right && hit is not null)
        {
            hit.Pinned = !hit.Pinned;
            hit.Vx = 0;
            hit.Vy = 0;
            WakePhysics(90);
            NodePinToggled?.Invoke(hit);
            LayoutChanged?.Invoke();
            Invalidate();
            return;
        }

        if (e.Button == MouseButtons.Left && hit is not null)
        {
            _draggedNode = hit;
            _didMoveDraggedNode = false;
            _selectedNodeId = hit.Id;
            Cursor = Cursors.SizeAll;
            WakePhysics(180);
            NodeSelected?.Invoke(hit);
            Invalidate();
            return;
        }

        if (e.Button is MouseButtons.Left or MouseButtons.Middle)
        {
            _isPanning = true;
            Cursor = Cursors.Hand;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);

        if (_draggedNode is not null)
        {
            var (wx, wy) = Camera.ScreenToWorld(e.X, e.Y, Width, Height);
            _draggedNode.X = wx;
            _draggedNode.Y = wy;
            _draggedNode.Vx = 0;
            _draggedNode.Vy = 0;
            _draggedNode.HasExplicitPosition = true;
            _didMoveDraggedNode = true;
            WakePhysics(160);
            Invalidate();
            return;
        }

        if (_isPanning)
        {
            var dx = e.X - _lastMousePoint.X;
            var dy = e.Y - _lastMousePoint.Y;
            Camera.PanByScreenDelta(dx, dy);
            _lastMousePoint = e.Location;
            Invalidate();
            return;
        }

        var hit = _engine.HitTest(e.X, e.Y, Width, Height, Camera, _notes.ToList(), _degreeMap);
        var nextHover = hit?.Id;
        if (!string.Equals(nextHover, _hoveredNodeId, StringComparison.Ordinal))
        {
            _hoveredNodeId = nextHover;
            Cursor = hit is not null ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);

        if (_draggedNode is not null)
        {
            var moved = _didMoveDraggedNode;
            _draggedNode = null;
            _didMoveDraggedNode = false;
            Cursor = Cursors.Default;
            if (moved)
            {
                LayoutChanged?.Invoke();
            }
        }

        if (_isPanning)
        {
            _isPanning = false;
            Cursor = Cursors.Default;
        }
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (e.Button != MouseButtons.Left)
        {
            return;
        }

        var hit = _engine.HitTest(e.X, e.Y, Width, Height, Camera, _notes.ToList(), _degreeMap);
        if (hit is null)
        {
            var (wx, wy) = Camera.ScreenToWorld(e.X, e.Y, Width, Height);
            CreateNoteRequestedAt?.Invoke(wx, wy);
        }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        var factor = e.Delta > 0 ? 1.12 : 0.89;
        Camera.ZoomAt(e.X, e.Y, factor, Width, Height);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        DrawBackgroundGrid(g);

        var noteById = new Dictionary<string, NoteNode>(_notes.Count, StringComparer.Ordinal);
        foreach (var note in _notes)
        {
            noteById[note.Id] = note;
        }

        var focusId = _hoveredNodeId ?? _selectedNodeId;
        var neighborIds = BuildNeighborSet(focusId);
        var pathNodeSet = new HashSet<string>(_highlightedPath, StringComparer.Ordinal);
        var pathEdgeSet = BuildPathEdgeSet(_highlightedPath);

        // Identify bidirectional wiki pairs so their Bezier curves gently arch apart
        var wikiPairSet = new HashSet<(string Source, string Target)>();
        foreach (var edge in _edges)
        {
            if (edge.Kind == EdgeKind.WikiLink)
            {
                wikiPairSet.Add((edge.SourceId, edge.TargetId));
            }
        }

        // 1. Draw semantic shared-tag edges first (subtle dashed arcs)
        foreach (var edge in _edges)
        {
            if (edge.Kind != EdgeKind.SharedTag)
            {
                continue;
            }

            if (!noteById.TryGetValue(edge.SourceId, out var src) ||
                !noteById.TryGetValue(edge.TargetId, out var tgt))
            {
                continue;
            }

            var isPath = IsPathEdge(pathEdgeSet, edge.SourceId, edge.TargetId);
            var isConnectedToFocus = focusId is not null &&
                                     (edge.SourceId == focusId || edge.TargetId == focusId);

            DrawSharedTagEdge(g, src, tgt, isConnectedToFocus, isPath);
        }

        // 2. Draw explicit directed [[Wiki-Link]] edges
        foreach (var edge in _edges)
        {
            if (edge.Kind != EdgeKind.WikiLink)
            {
                continue;
            }

            if (!noteById.TryGetValue(edge.SourceId, out var src) ||
                !noteById.TryGetValue(edge.TargetId, out var tgt))
            {
                continue;
            }

            var isPath = IsPathEdge(pathEdgeSet, edge.SourceId, edge.TargetId);
            var isConnectedToFocus = focusId is not null &&
                                     (edge.SourceId == focusId || edge.TargetId == focusId);
            var isBidirectional = wikiPairSet.Contains((edge.TargetId, edge.SourceId));

            DrawWikiLinkEdge(g, src, tgt, isConnectedToFocus, isPath, isBidirectional);
        }

        // 3. Draw nodes and labels
        foreach (var note in _notes)
        {
            var isSelected = string.Equals(note.Id, _selectedNodeId, StringComparison.Ordinal);
            var isHovered = string.Equals(note.Id, _hoveredNodeId, StringComparison.Ordinal);
            var isOnPath = pathNodeSet.Contains(note.Id);
            var matchesFilter = _matchingFilterIds is null || _matchingFilterIds.Contains(note.Id);
            var isDimmedByHover = _hoveredNodeId is not null &&
                                  neighborIds is not null &&
                                  !neighborIds.Contains(note.Id) &&
                                  !isOnPath;

            var opacity = !matchesFilter
                ? 0.22f
                : isDimmedByHover
                    ? 0.30f
                    : 1.0f;

            DrawNode(g, note, isSelected, isHovered, isOnPath, opacity);
        }

        DrawHudOverlay(g, noteById);
    }

    private void DrawBackgroundGrid(Graphics g)
    {
        using var bgBrush = new SolidBrush(StudioTheme.Background);
        g.FillRectangle(bgBrush, ClientRectangle);

        var worldStep = 64.0;
        var screenStep = worldStep * Camera.Zoom;
        while (screenStep < 26.0)
        {
            worldStep *= 2.0;
            screenStep = worldStep * Camera.Zoom;
        }
        while (screenStep > 110.0)
        {
            worldStep *= 0.5;
            screenStep = worldStep * Camera.Zoom;
        }

        var (minWx, minWy) = Camera.ScreenToWorld(0, 0, Width, Height);
        var (maxWx, maxWy) = Camera.ScreenToWorld(Width, Height, Width, Height);

        var startX = Math.Floor(minWx / worldStep) * worldStep;
        var startY = Math.Floor(minWy / worldStep) * worldStep;

        using var dotBrush = new SolidBrush(Color.FromArgb(32, 130, 148, 178));
        for (var wx = startX; wx <= maxWx; wx += worldStep)
        {
            for (var wy = startY; wy <= maxWy; wy += worldStep)
            {
                var (sx, sy) = Camera.WorldToScreen(wx, wy, Width, Height);
                g.FillRectangle(dotBrush, (float)sx - 0.75f, (float)sy - 0.75f, 1.8f, 1.8f);
            }
        }
    }

    private void DrawSharedTagEdge(Graphics g, NoteNode src, NoteNode tgt, bool highlighted, bool isPath)
    {
        var (x1, y1) = Camera.WorldToScreen(src.X, src.Y, Width, Height);
        var (x2, y2) = Camera.WorldToScreen(tgt.X, tgt.Y, Width, Height);

        var color = isPath
            ? StudioTheme.WithAlpha(StudioTheme.AccentAmber, 220)
            : highlighted
                ? StudioTheme.WithAlpha(StudioTheme.TextSecondary, 110)
                : StudioTheme.WithAlpha(StudioTheme.TextMuted, 48);

        using var pen = new Pen(color, isPath ? 2.4f : (highlighted ? 1.3f : 1.0f))
        {
            DashStyle = isPath ? DashStyle.Solid : DashStyle.Dot
        };

        g.DrawLine(pen, (float)x1, (float)y1, (float)x2, (float)y2);
    }

    private void DrawWikiLinkEdge(
        Graphics g,
        NoteNode src,
        NoteNode tgt,
        bool highlighted,
        bool isPath,
        bool isBidirectional)
    {
        var (x1, y1) = Camera.WorldToScreen(src.X, src.Y, Width, Height);
        var (x2, y2) = Camera.WorldToScreen(tgt.X, tgt.Y, Width, Height);

        var dx = x2 - x1;
        var dy = y2 - y1;
        var dist = Math.Sqrt((dx * dx) + (dy * dy));
        if (dist < 1.0)
        {
            return;
        }

        var srcDegree = _degreeMap.TryGetValue(src.Id, out var sd) ? sd : 0;
        var tgtDegree = _degreeMap.TryGetValue(tgt.Id, out var td) ? td : 0;
        var srcRadius = _engine.ComputeNodeRadius(srcDegree) * Camera.Zoom;
        var tgtRadius = _engine.ComputeNodeRadius(tgtDegree) * Camera.Zoom;

        if (dist <= srcRadius + tgtRadius + 4.0)
        {
            return;
        }

        // Control point offset for subtle organic curve
        var curveMagnitude = isBidirectional
            ? Math.Min(34.0, dist * 0.17)
            : Math.Min(16.0, dist * 0.08);
        var nx = -dy / dist;
        var ny = dx / dist;
        var midX = ((x1 + x2) * 0.5) + (nx * curveMagnitude);
        var midY = ((y1 + y2) * 0.5) + (ny * curveMagnitude);

        // Trim endpoints to node borders using tangent from control point
        var startVecX = midX - x1;
        var startVecY = midY - y1;
        var startLen = Math.Max(1.0, Math.Sqrt((startVecX * startVecX) + (startVecY * startVecY)));
        var sx = (float)(x1 + (startVecX / startLen * (srcRadius + 2.0)));
        var sy = (float)(y1 + (startVecY / startLen * (srcRadius + 2.0)));

        var endVecX = x2 - midX;
        var endVecY = y2 - midY;
        var endLen = Math.Max(1.0, Math.Sqrt((endVecX * endVecX) + (endVecY * endVecY)));
        var endUx = endVecX / endLen;
        var endUy = endVecY / endLen;
        var ex = (float)(x2 - (endUx * (tgtRadius + 4.0)));
        var ey = (float)(y2 - (endUy * (tgtRadius + 4.0)));

        // Convert quadratic Bezier (P0, Q, P2) to cubic Bezier (P0, C1, C2, P2)
        var c1x = sx + (2f / 3f * ((float)midX - sx));
        var c1y = sy + (2f / 3f * ((float)midY - sy));
        var c2x = ex + (2f / 3f * ((float)midX - ex));
        var c2y = ey + (2f / 3f * ((float)midY - ey));

        var srcColor = StudioTheme.ParseHex(src.ColorHex, StudioTheme.AccentCobalt);

        if (isPath)
        {
            using var glowPen = new Pen(StudioTheme.WithAlpha(StudioTheme.AccentAmber, 85), 7.5f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };
            g.DrawBezier(glowPen, sx, sy, c1x, c1y, c2x, c2y, ex, ey);
        }
        else if (highlighted)
        {
            using var glowPen = new Pen(StudioTheme.WithAlpha(srcColor, 58), 5.2f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };
            g.DrawBezier(glowPen, sx, sy, c1x, c1y, c2x, c2y, ex, ey);
        }

        var lineColor = isPath
            ? StudioTheme.AccentAmber
            : highlighted
                ? StudioTheme.WithAlpha(srcColor, 225)
                : StudioTheme.WithAlpha(StudioTheme.AccentCobalt, 92);

        var lineWidth = isPath ? 2.6f : (highlighted ? 2.0f : 1.35f);
        using var edgePen = new Pen(lineColor, lineWidth)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };
        g.DrawBezier(edgePen, sx, sy, c1x, c1y, c2x, c2y, ex, ey);

        // Directed arrowhead
        var arrowSize = (float)Math.Clamp(7.5 * Math.Sqrt(Camera.Zoom), 5.5, 11.0);
        var perpX = -endUy;
        var perpY = endUx;

        var tip = new PointF(ex, ey);
        var wing1 = new PointF(
            ex - (float)(endUx * arrowSize) + (float)(perpX * arrowSize * 0.48),
            ey - (float)(endUy * arrowSize) + (float)(perpY * arrowSize * 0.48));
        var wing2 = new PointF(
            ex - (float)(endUx * arrowSize) - (float)(perpX * arrowSize * 0.48),
            ey - (float)(endUy * arrowSize) - (float)(perpY * arrowSize * 0.48));

        using var arrowBrush = new SolidBrush(lineColor);
        g.FillPolygon(arrowBrush, [tip, wing1, wing2]);
    }

    private void DrawNode(
        Graphics g,
        NoteNode note,
        bool isSelected,
        bool isHovered,
        bool isOnPath,
        float opacity)
    {
        var (sx, sy) = Camera.WorldToScreen(note.X, note.Y, Width, Height);
        var degree = _degreeMap.TryGetValue(note.Id, out var d) ? d : 0;
        var radius = (float)(_engine.ComputeNodeRadius(degree) * Camera.Zoom);

        if (sx + radius + 120 < 0 || sx - radius - 120 > Width ||
            sy + radius + 80 < 0 || sy - radius - 80 > Height)
        {
            return;
        }

        var baseColor = StudioTheme.ParseHex(note.ColorHex, StudioTheme.AccentCobalt);
        var alpha = (int)(255 * opacity);

        // Outer glow halo for selected, hovered, or path nodes
        if (isSelected || isHovered || isOnPath)
        {
            var glowColor = isOnPath ? StudioTheme.AccentAmber : baseColor;
            for (var layer = 3; layer >= 1; layer--)
            {
                var haloR = radius + (layer * 5.0f);
                var haloAlpha = (int)((isSelected || isOnPath ? 38 : 26) * opacity);
                using var haloBrush = new SolidBrush(StudioTheme.WithAlpha(glowColor, haloAlpha));
                g.FillEllipse(haloBrush, (float)sx - haloR, (float)sy - haloR, haloR * 2f, haloR * 2f);
            }
        }

        // Active Focus Sprint live progress arc around the node
        if (string.Equals(note.Id, _activeSprintNoteId, StringComparison.Ordinal))
        {
            var arcR = radius + 6f;
            using var trackPen = new Pen(StudioTheme.WithAlpha(StudioTheme.AccentAmber, 60), 2.5f);
            g.DrawEllipse(trackPen, (float)sx - arcR, (float)sy - arcR, arcR * 2f, arcR * 2f);

            var sweep = (float)(Math.Max(0.03, _activeSprintProgress) * 360.0);
            using var arcPen = new Pen(StudioTheme.AccentAmber, 2.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawArc(arcPen, (float)sx - arcR, (float)sy - arcR, arcR * 2f, arcR * 2f, -90f, sweep);
        }

        // Node body
        var nodeRect = new RectangleF((float)sx - radius, (float)sy - radius, radius * 2f, radius * 2f);
        using (var fillBrush = new SolidBrush(StudioTheme.WithAlpha(baseColor, alpha)))
        {
            g.FillEllipse(fillBrush, nodeRect);
        }

        // Subtle inner highlight for tactile depth
        if (radius >= 8f)
        {
            var innerR = radius * 0.45f;
            using var shineBrush = new SolidBrush(Color.FromArgb((int)(52 * opacity), 255, 255, 255));
            g.FillEllipse(shineBrush, (float)sx - (radius * 0.45f), (float)sy - (radius * 0.55f), innerR, innerR * 0.8f);
        }

        // Crisp ring border
        var ringColor = isOnPath
            ? StudioTheme.AccentAmber
            : isSelected
                ? Color.White
                : isHovered
                    ? StudioTheme.TextPrimary
                    : StudioTheme.Background;
        var ringWidth = (isSelected || isOnPath) ? 2.4f : 1.5f;
        using (var ringPen = new Pen(StudioTheme.WithAlpha(ringColor, alpha), ringWidth))
        {
            g.DrawEllipse(ringPen, nodeRect);
        }

        // Pinned anchor indicator ring
        if (note.Pinned)
        {
            var pinR = radius + 3.5f;
            using var pinPen = new Pen(StudioTheme.WithAlpha(StudioTheme.AccentAmber, (int)(200 * opacity)), 1.25f)
            {
                DashStyle = DashStyle.Dash
            };
            g.DrawEllipse(pinPen, (float)sx - pinR, (float)sy - pinR, pinR * 2f, pinR * 2f);
        }

        // Readable label below node
        if (Camera.Zoom >= 0.45 || isSelected || isHovered || isOnPath)
        {
            var font = (isSelected || isHovered || isOnPath) ? _labelBoldFont : _labelFont;
            var labelText = note.Title;
            var measured = TextRenderer.MeasureText(labelText, font);
            var labelW = Math.Min(190, measured.Width + 10);
            var labelH = measured.Height + 4;
            var labelX = (int)(sx - (labelW * 0.5));
            var labelY = (int)(sy + radius + 6);

            var pillRect = new RectangleF(labelX, labelY, labelW, labelH);
            var pillAlpha = (isSelected || isHovered || isOnPath) ? (int)(220 * opacity) : (int)(150 * opacity);
            using (var pillPath = StudioTheme.CreateRoundedRect(pillRect, 4f))
            using (var pillBrush = new SolidBrush(Color.FromArgb(pillAlpha, 17, 19, 24)))
            {
                g.FillPath(pillBrush, pillPath);
            }

            var textColor = (isSelected || isHovered || isOnPath)
                ? StudioTheme.WithAlpha(StudioTheme.TextPrimary, alpha)
                : StudioTheme.WithAlpha(StudioTheme.TextSecondary, alpha);

            TextRenderer.DrawText(
                g,
                labelText,
                font,
                new Rectangle(labelX + 2, labelY, labelW - 4, labelH),
                textColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    private void DrawHudOverlay(Graphics g, Dictionary<string, NoteNode> noteById)
    {
        // Top-right telemetry pill
        var simLabel = !_physicsEnabled
            ? "Physics: Paused"
            : _lastEnergy > 0.05 || _draggedNode is not null
                ? "Physics: Live"
                : "Physics: Settled";
        var hudRightText = $"{(int)Math.Round(Camera.Zoom * 100)}%  |  {simLabel}";
        var rightSize = TextRenderer.MeasureText(hudRightText, _hudFont);
        var rightRect = new Rectangle(Width - rightSize.Width - 28, 12, rightSize.Width + 16, 26);

        DrawHudPill(g, rightRect, hudRightText, StudioTheme.TextSecondary, StudioTheme.Border);

        // Bottom-left control hints
        const string hintText = "Drag node to move  |  Right-click node to pin  |  Scroll to zoom  |  Double-click canvas for new note";
        var hintSize = TextRenderer.MeasureText(hintText, _hudFont);
        var hintWidth = Math.Min(Width - 28, hintSize.Width + 16);
        var hintRect = new Rectangle(12, Height - 36, hintWidth, 24);
        DrawHudPill(g, hintRect, hintText, StudioTheme.TextMuted, StudioTheme.Border);

        // Top-center shortest-path banner if active
        if (_highlightedPath.Count >= 2)
        {
            var names = _highlightedPath
                .Select(id => noteById.TryGetValue(id, out var n) ? n.Title : id);
            var bannerText = $"Shortest Path ({_highlightedPath.Count - 1} hops): " + string.Join(" -> ", names);
            var bannerSize = TextRenderer.MeasureText(bannerText, _hudFont);
            var bannerW = Math.Min(Math.Max(220, Width - 260), bannerSize.Width + 22);
            var bannerRect = new Rectangle(Math.Max(12, (Width - bannerW) / 2), 12, bannerW, 28);
            DrawHudPill(g, bannerRect, bannerText, StudioTheme.AccentAmber, StudioTheme.WithAlpha(StudioTheme.AccentAmber, 165));
        }
    }

    private void DrawHudPill(Graphics g, Rectangle rect, string text, Color textColor, Color borderColor)
    {
        if (rect.Width <= 10 || rect.Height <= 10)
        {
            return;
        }

        using var path = StudioTheme.CreateRoundedRect(rect, 6f);
        using var bg = new SolidBrush(Color.FromArgb(215, 24, 28, 36));
        using var pen = new Pen(borderColor, 1f);
        g.FillPath(bg, path);
        g.DrawPath(pen, path);

        TextRenderer.DrawText(
            g,
            text,
            _hudFont,
            new Rectangle(rect.X + 6, rect.Y, Math.Max(4, rect.Width - 12), rect.Height),
            textColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    private HashSet<string>? BuildNeighborSet(string? nodeId)
    {
        if (string.IsNullOrEmpty(nodeId))
        {
            return null;
        }

        var set = new HashSet<string>(StringComparer.Ordinal) { nodeId };
        foreach (var edge in _edges)
        {
            if (edge.SourceId == nodeId)
            {
                set.Add(edge.TargetId);
            }
            else if (edge.TargetId == nodeId)
            {
                set.Add(edge.SourceId);
            }
        }

        return set;
    }

    private static HashSet<(string A, string B)> BuildPathEdgeSet(IReadOnlyList<string> path)
    {
        var set = new HashSet<(string A, string B)>();
        for (var i = 0; i < path.Count - 1; i++)
        {
            var a = path[i];
            var b = path[i + 1];
            set.Add(string.CompareOrdinal(a, b) <= 0 ? (a, b) : (b, a));
        }
        return set;
    }

    private static bool IsPathEdge(HashSet<(string A, string B)> pathEdges, string id1, string id2)
    {
        if (pathEdges.Count == 0)
        {
            return false;
        }

        var pair = string.CompareOrdinal(id1, id2) <= 0 ? (id1, id2) : (id2, id1);
        return pathEdges.Contains(pair);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _frameTimer.Stop();
            _frameTimer.Dispose();
            _labelFont.Dispose();
            _labelBoldFont.Dispose();
            _hudFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
