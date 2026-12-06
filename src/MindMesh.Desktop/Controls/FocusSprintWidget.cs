using System.Drawing.Drawing2D;
using System.Drawing.Text;
using MindMesh.Core.Focus;
using MindMesh.Core.Models;
using MindMesh.Desktop.Theme;

namespace MindMesh.Desktop.Controls;

/// <summary>
/// Docked Deep Work Focus Sprint widget with 25/45/60/custom presets, Start/Pause/Reset/Finish controls,
/// custom-drawn progress bar, and live daily focus + streak telemetry.
/// </summary>
public sealed class FocusSprintWidget : Panel
{
    private readonly FocusSprintTracker _tracker;
    private readonly System.Windows.Forms.Timer _tickTimer;

    private readonly Label _headerLabel;
    private readonly Label _targetLabel;
    private readonly Label _clockLabel;
    private readonly Label _statsLabel;
    private readonly ProgressCanvas _progressBar;

    private readonly StudioButton _preset25Btn;
    private readonly StudioButton _preset45Btn;
    private readonly StudioButton _preset60Btn;
    private readonly NumericUpDown _customMinutesInput;

    private readonly StudioButton _startPauseBtn;
    private readonly StudioButton _finishBtn;
    private readonly StudioButton _resetBtn;

    private NoteNode? _currentNote;
    private int _selectedDurationMinutes = 25;

    public FocusSprintWidget(FocusSprintTracker tracker)
    {
        _tracker = tracker;
        _tracker.SprintCompleted += OnTrackerSprintCompleted;

        BackColor = StudioTheme.PanelElevated;
        Padding = new Padding(12, 10, 12, 10);
        Height = 190;

        _headerLabel = new Label
        {
            Text = "DEEP FOCUS SPRINT",
            ForeColor = StudioTheme.AccentAmber,
            Font = StudioTheme.CreateUiFont(7.8f, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(12, 9)
        };

        _targetLabel = new Label
        {
            Text = "Select a note to attach sprint",
            ForeColor = StudioTheme.TextSecondary,
            Font = StudioTheme.CreateUiFont(8.4f, FontStyle.Regular),
            AutoSize = false,
            AutoEllipsis = true,
            Location = new Point(12, 26),
            Size = new Size(340, 18),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };

        _clockLabel = new Label
        {
            Text = "25:00",
            ForeColor = StudioTheme.TextPrimary,
            Font = StudioTheme.CreateMonoFont(21f, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(10, 48)
        };

        // Preset buttons on the right of the clock
        _preset25Btn = CreatePresetButton("25m", 25, 138, 52);
        _preset45Btn = CreatePresetButton("45m", 45, 188, 52);
        _preset60Btn = CreatePresetButton("60m", 60, 238, 52);

        _customMinutesInput = new NumericUpDown
        {
            Minimum = 1,
            Maximum = 240,
            Value = 25,
            Location = new Point(290, 54),
            Size = new Size(56, 24),
            BackColor = StudioTheme.InputSurface,
            ForeColor = StudioTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            Font = StudioTheme.CreateUiFont(8.5f)
        };
        _customMinutesInput.ValueChanged += (_, _) =>
        {
            if (_tracker.State is FocusSprintState.Idle or FocusSprintState.Completed)
            {
                SelectPreset((int)_customMinutesInput.Value, syncNumeric: false);
            }
        };

        _progressBar = new ProgressCanvas
        {
            Location = new Point(12, 95),
            Size = new Size(340, 10),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };

        _startPauseBtn = new StudioButton
        {
            Text = "Start Sprint",
            Variant = StudioButtonVariant.Primary,
            AccentColor = StudioTheme.AccentAmber,
            Location = new Point(12, 114),
            Size = new Size(124, 30),
            Font = StudioTheme.CreateUiFont(8.8f, FontStyle.Bold)
        };
        _startPauseBtn.Click += OnStartPauseClicked;

        _finishBtn = new StudioButton
        {
            Text = "Log Early",
            Variant = StudioButtonVariant.Secondary,
            Location = new Point(144, 114),
            Size = new Size(92, 30),
            Enabled = false
        };
        _finishBtn.Click += OnFinishEarlyClicked;

        _resetBtn = new StudioButton
        {
            Text = "Reset",
            Variant = StudioButtonVariant.Secondary,
            Location = new Point(244, 114),
            Size = new Size(76, 30),
            Enabled = false
        };
        _resetBtn.Click += OnResetClicked;

        _statsLabel = new Label
        {
            Text = "Today: 0m  |  Streak: 0d  |  Note: 0m",
            ForeColor = StudioTheme.TextSecondary,
            Font = StudioTheme.CreateUiFont(8.2f, FontStyle.Regular),
            AutoSize = false,
            AutoEllipsis = true,
            Location = new Point(12, 155),
            Size = new Size(340, 20),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };

        Controls.AddRange(
        [
            _headerLabel,
            _targetLabel,
            _clockLabel,
            _preset25Btn,
            _preset45Btn,
            _preset60Btn,
            _customMinutesInput,
            _progressBar,
            _startPauseBtn,
            _finishBtn,
            _resetBtn,
            _statsLabel
        ]);

        _tickTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        _tickTimer.Tick += OnTimerTick;

        UpdatePresetHighlights();
        RefreshView();
    }

    public event Action<string?, double>? ProgressChanged;

    public event Action<FocusSession>? SessionRecorded;

    public void SetActiveNote(NoteNode? note)
    {
        _currentNote = note;
        _tracker.AttachNoteIfIdle(note);
        RefreshView();
    }

    public void RefreshStats()
    {
        RefreshView();
    }

    private StudioButton CreatePresetButton(string label, int minutes, int x, int y)
    {
        var btn = new StudioButton
        {
            Text = label,
            Variant = StudioButtonVariant.Chip,
            AccentColor = StudioTheme.AccentAmber,
            Location = new Point(x, y),
            Size = new Size(44, 26),
            CornerRadius = 6f,
            Font = StudioTheme.CreateUiFont(8.2f, FontStyle.Bold)
        };
        btn.Click += (_, _) => SelectPreset(minutes, syncNumeric: true);
        return btn;
    }

    private void SelectPreset(int minutes, bool syncNumeric)
    {
        _selectedDurationMinutes = Math.Clamp(minutes, 1, 240);
        if (syncNumeric && _customMinutesInput.Value != _selectedDurationMinutes)
        {
            _customMinutesInput.Value = _selectedDurationMinutes;
        }

        if (_tracker.State is FocusSprintState.Idle or FocusSprintState.Completed)
        {
            _tracker.SetPresetDuration(_selectedDurationMinutes);
        }

        UpdatePresetHighlights();
        RefreshView();
    }

    private void UpdatePresetHighlights()
    {
        _preset25Btn.IsActive = _selectedDurationMinutes == 25;
        _preset45Btn.IsActive = _selectedDurationMinutes == 45;
        _preset60Btn.IsActive = _selectedDurationMinutes == 60;
    }

    private void OnStartPauseClicked(object? sender, EventArgs e)
    {
        switch (_tracker.State)
        {
            case FocusSprintState.Idle:
            case FocusSprintState.Completed:
                if (_currentNote is null)
                {
                    return;
                }

                _tracker.Start(_currentNote, _selectedDurationMinutes);
                _tickTimer.Start();
                break;

            case FocusSprintState.Running:
                _tracker.Pause();
                _tickTimer.Stop();
                break;

            case FocusSprintState.Paused:
                _tracker.Resume();
                _tickTimer.Start();
                break;
        }

        RefreshView();
        EmitProgress();
    }

    private void OnFinishEarlyClicked(object? sender, EventArgs e)
    {
        _tickTimer.Stop();
        var session = _tracker.CompleteEarly(minCreditSeconds: 5.0);
        if (session is null)
        {
            RefreshView();
            EmitProgress();
        }
    }

    private void OnResetClicked(object? sender, EventArgs e)
    {
        _tickTimer.Stop();
        _tracker.Reset();
        RefreshView();
        EmitProgress();
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        _ = _tracker.Tick(TimeSpan.FromSeconds(1));
        RefreshView();
        EmitProgress();
    }

    private void OnTrackerSprintCompleted(FocusSession session)
    {
        _tickTimer.Stop();
        RefreshView();
        ProgressChanged?.Invoke(null, 0.0);
        SessionRecorded?.Invoke(session);
    }

    private void EmitProgress()
    {
        if (_tracker.State is FocusSprintState.Running or FocusSprintState.Paused)
        {
            ProgressChanged?.Invoke(_tracker.ActiveNoteId, _tracker.Progress);
        }
        else
        {
            ProgressChanged?.Invoke(null, 0.0);
        }
    }

    private void RefreshView()
    {
        var displayTitle = _tracker.State is FocusSprintState.Running or FocusSprintState.Paused
            ? $"Locked to: {_tracker.ActiveNoteTitle}"
            : _currentNote is not null
                ? $"Target note: {_currentNote.Title}"
                : "Select a note to start a focus sprint";

        _targetLabel.Text = displayTitle;

        var rem = _tracker.Remaining;
        var totalMinutes = (int)rem.TotalMinutes;
        _clockLabel.Text = $"{totalMinutes:00}:{rem.Seconds:00}";
        _progressBar.Progress = _tracker.Progress;

        var presetsEnabled = _tracker.State is FocusSprintState.Idle or FocusSprintState.Completed;
        _preset25Btn.Enabled = presetsEnabled;
        _preset45Btn.Enabled = presetsEnabled;
        _preset60Btn.Enabled = presetsEnabled;
        _customMinutesInput.Enabled = presetsEnabled;

        switch (_tracker.State)
        {
            case FocusSprintState.Running:
                _startPauseBtn.Text = "Pause";
                _startPauseBtn.AccentColor = StudioTheme.AccentCobalt;
                _startPauseBtn.Enabled = true;
                _finishBtn.Enabled = true;
                _resetBtn.Enabled = true;
                break;

            case FocusSprintState.Paused:
                _startPauseBtn.Text = "Resume";
                _startPauseBtn.AccentColor = StudioTheme.AccentMint;
                _startPauseBtn.Enabled = true;
                _finishBtn.Enabled = true;
                _resetBtn.Enabled = true;
                break;

            default:
                _startPauseBtn.Text = "Start Sprint";
                _startPauseBtn.AccentColor = StudioTheme.AccentAmber;
                _startPauseBtn.Enabled = _currentNote is not null;
                _finishBtn.Enabled = false;
                _resetBtn.Enabled = _tracker.State == FocusSprintState.Completed;
                break;
        }

        var todayMin = _tracker.GetTodayFocusMinutes();
        var streak = _tracker.GetCurrentStreakDays();
        var noteMin = _currentNote?.FocusMinutesLogged ?? 0.0;
        _statsLabel.Text = $"Today: {todayMin:0.#}m  |  Streak: {streak}d  |  Note: {noteMin:0.#}m";
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var topBorder = new Pen(StudioTheme.BorderStrong, 1f);
        e.Graphics.DrawLine(topBorder, 0, 0, Width, 0);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _tickTimer.Stop();
            _tickTimer.Dispose();
            _tracker.SprintCompleted -= OnTrackerSprintCompleted;
        }
        base.Dispose(disposing);
    }

    private sealed class ProgressCanvas : Control
    {
        private double _progress;

        public ProgressCanvas()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            BackColor = StudioTheme.PanelElevated;
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public double Progress
        {
            get => _progress;
            set
            {
                _progress = Math.Clamp(value, 0.0, 1.0);
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            var trackRect = new RectangleF(0, 1, Math.Max(4, Width - 1), Math.Max(4, Height - 2));
            using var trackPath = StudioTheme.CreateRoundedRect(trackRect, 4f);
            using var trackBrush = new SolidBrush(StudioTheme.InputSurface);
            g.FillPath(trackBrush, trackPath);

            if (_progress > 0.002)
            {
                var fillW = Math.Max(8f, (float)(trackRect.Width * _progress));
                var fillRect = new RectangleF(trackRect.X, trackRect.Y, Math.Min(trackRect.Width, fillW), trackRect.Height);
                using var fillPath = StudioTheme.CreateRoundedRect(fillRect, 4f);
                using var fillBrush = new LinearGradientBrush(
                    fillRect,
                    StudioTheme.AccentAmber,
                    StudioTheme.AccentCobalt,
                    LinearGradientMode.Horizontal);
                g.FillPath(fillBrush, fillPath);
            }
        }
    }
}
