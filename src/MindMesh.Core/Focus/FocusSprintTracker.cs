using MindMesh.Core.Models;

namespace MindMesh.Core.Focus;

public enum FocusSprintState
{
    Idle = 0,
    Running = 1,
    Paused = 2,
    Completed = 3
}

/// <summary>
/// Deep Work Focus Sprint engine supporting 25/45/60/custom-minute sprints attached to notes,
/// pause/resume/complete lifecycle, session journaling, and daily focus/streak analytics.
/// </summary>
public sealed class FocusSprintTracker
{
    public static readonly int[] DefaultPresetsMinutes = [25, 45, 60];

    private readonly Func<DateTimeOffset> _clock;
    private readonly List<FocusSession> _sessions = [];
    private NoteNode? _activeNote;
    private DateTimeOffset _startedAt;

    public FocusSprintTracker(Func<DateTimeOffset>? clock = null)
    {
        _clock = clock ?? (() => DateTimeOffset.Now);
        PlannedDuration = TimeSpan.FromMinutes(25);
        Remaining = PlannedDuration;
    }

    public FocusSprintState State { get; private set; } = FocusSprintState.Idle;

    public string? ActiveNoteId => _activeNote?.Id;

    public string? ActiveNoteTitle => _activeNote?.Title;

    public TimeSpan PlannedDuration { get; private set; }

    public TimeSpan Remaining { get; private set; }

    public TimeSpan Elapsed => PlannedDuration - Remaining;

    public double Progress => PlannedDuration.TotalSeconds <= 0
        ? 0.0
        : Math.Clamp(Elapsed.TotalSeconds / PlannedDuration.TotalSeconds, 0.0, 1.0);

    public IReadOnlyList<FocusSession> Sessions => _sessions;

    public event Action<FocusSession>? SprintCompleted;

    public void LoadSessions(IEnumerable<FocusSession> sessions)
    {
        _sessions.Clear();
        foreach (var session in sessions.OrderBy(s => s.CompletedAt))
        {
            _sessions.Add(session);
        }
    }

    public void Start(NoteNode note, int durationMinutes = 25)
    {
        ArgumentNullException.ThrowIfNull(note);
        if (durationMinutes < 1 || durationMinutes > 240)
        {
            throw new ArgumentOutOfRangeException(
                nameof(durationMinutes),
                "Sprint duration must be between 1 and 240 minutes.");
        }

        _activeNote = note;
        PlannedDuration = TimeSpan.FromMinutes(durationMinutes);
        Remaining = PlannedDuration;
        _startedAt = _clock();
        State = FocusSprintState.Running;
    }

    public void SetPresetDuration(int durationMinutes)
    {
        if (durationMinutes < 1 || durationMinutes > 240)
        {
            throw new ArgumentOutOfRangeException(
                nameof(durationMinutes),
                "Sprint duration must be between 1 and 240 minutes.");
        }

        if (State is FocusSprintState.Idle or FocusSprintState.Completed)
        {
            PlannedDuration = TimeSpan.FromMinutes(durationMinutes);
            Remaining = PlannedDuration;
            if (State == FocusSprintState.Completed)
            {
                State = FocusSprintState.Idle;
            }
        }
    }

    public void AttachNoteIfIdle(NoteNode? note)
    {
        if (State is FocusSprintState.Idle or FocusSprintState.Completed)
        {
            _activeNote = note;
        }
    }

    public void Pause()
    {
        if (State == FocusSprintState.Running)
        {
            State = FocusSprintState.Paused;
        }
    }

    public void Resume()
    {
        if (State == FocusSprintState.Paused)
        {
            State = FocusSprintState.Running;
        }
    }

    public void Reset()
    {
        Remaining = PlannedDuration;
        State = FocusSprintState.Idle;
    }

    /// <summary>
    /// Advances the active sprint timer by delta. If the timer reaches zero, records the session
    /// and credits the completed focus minutes directly onto the attached NoteNode.
    /// </summary>
    public FocusSession? Tick(TimeSpan delta, string? reflectionNote = null)
    {
        if (State != FocusSprintState.Running || delta <= TimeSpan.Zero)
        {
            return null;
        }

        Remaining -= delta;
        if (Remaining > TimeSpan.Zero)
        {
            return null;
        }

        Remaining = TimeSpan.Zero;
        return FinalizeSession(wasCompletedFully: true, reflectionNote);
    }

    /// <summary>
    /// Completes an active or paused sprint early and logs elapsed minutes if at least minCreditSeconds elapsed.
    /// </summary>
    public FocusSession? CompleteEarly(string? reflectionNote = null, double minCreditSeconds = 30.0)
    {
        if (State is not (FocusSprintState.Running or FocusSprintState.Paused))
        {
            return null;
        }

        if (Elapsed.TotalSeconds < minCreditSeconds)
        {
            Reset();
            return null;
        }

        return FinalizeSession(wasCompletedFully: false, reflectionNote);
    }

    public double GetTodayFocusMinutes(DateTimeOffset? referenceTime = null)
    {
        var today = (referenceTime ?? _clock()).Date;
        var total = _sessions
            .Where(s => s.CompletedAt.Date == today)
            .Sum(s => s.CompletedMinutes);
        return Math.Round(total, 2);
    }

    public double GetTotalFocusMinutes()
    {
        return Math.Round(_sessions.Sum(s => s.CompletedMinutes), 2);
    }

    public double GetFocusMinutesForNote(string noteId)
    {
        var total = _sessions
            .Where(s => string.Equals(s.NoteId, noteId, StringComparison.Ordinal))
            .Sum(s => s.CompletedMinutes);
        return Math.Round(total, 2);
    }

    /// <summary>
    /// Computes the consecutive daily focus streak ending today (or yesterday if today has no logged sprint yet).
    /// </summary>
    public int GetCurrentStreakDays(DateTimeOffset? referenceTime = null)
    {
        if (_sessions.Count == 0)
        {
            return 0;
        }

        var activeDays = _sessions
            .Where(s => s.CompletedMinutes > 0)
            .Select(s => DateOnly.FromDateTime(s.CompletedAt.Date))
            .ToHashSet();

        if (activeDays.Count == 0)
        {
            return 0;
        }

        var today = DateOnly.FromDateTime((referenceTime ?? _clock()).Date);
        var cursor = activeDays.Contains(today) ? today : today.AddDays(-1);
        if (!activeDays.Contains(cursor))
        {
            return 0;
        }

        var streak = 0;
        while (activeDays.Contains(cursor))
        {
            streak++;
            cursor = cursor.AddDays(-1);
        }

        return streak;
    }

    private FocusSession FinalizeSession(bool wasCompletedFully, string? reflectionNote)
    {
        var completedAt = _clock();
        var minutes = wasCompletedFully
            ? Math.Round(PlannedDuration.TotalMinutes, 2)
            : Math.Round(Elapsed.TotalMinutes, 2);

        var session = new FocusSession
        {
            Id = Guid.NewGuid().ToString("N")[..12],
            NoteId = _activeNote?.Id ?? string.Empty,
            NoteTitle = _activeNote?.Title ?? "General Focus",
            StartedAt = _startedAt,
            CompletedAt = completedAt,
            PlannedMinutes = Math.Round(PlannedDuration.TotalMinutes, 2),
            CompletedMinutes = minutes,
            WasCompletedFully = wasCompletedFully,
            ReflectionNote = string.IsNullOrWhiteSpace(reflectionNote) ? null : reflectionNote.Trim()
        };

        if (_activeNote is not null)
        {
            _activeNote.FocusMinutesLogged = Math.Round(_activeNote.FocusMinutesLogged + minutes, 2);
            _activeNote.UpdatedAt = completedAt;
        }

        _sessions.Add(session);
        State = FocusSprintState.Completed;
        SprintCompleted?.Invoke(session);
        return session;
    }
}
