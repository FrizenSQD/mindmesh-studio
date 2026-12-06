using MindMesh.Core.Focus;
using MindMesh.Core.Models;

namespace MindMesh.Tests;

internal static class FocusSprintTrackerTests
{
    public static IEnumerable<TestCase> GetTests() =>
    [
        new("FocusSprintTracker", nameof(StartTickAndComplete_CreditsNoteMinutesAndRaisesEvent), StartTickAndComplete_CreditsNoteMinutesAndRaisesEvent),
        new("FocusSprintTracker", nameof(PauseResumeAndReset_RespectsLifecycleStates), PauseResumeAndReset_RespectsLifecycleStates),
        new("FocusSprintTracker", nameof(CompleteEarly_CreditsAboveThresholdAndResetsBelowThreshold), CompleteEarly_CreditsAboveThresholdAndResetsBelowThreshold),
        new("FocusSprintTracker", nameof(GetCurrentStreakDays_HandlesTodayYesterdayAndBrokenStreaks), GetCurrentStreakDays_HandlesTodayYesterdayAndBrokenStreaks),
        new("FocusSprintTracker", nameof(AnalyticsAndValidation_ComputesTotalsAndRejectsInvalidDurations), AnalyticsAndValidation_ComputesTotalsAndRejectsInvalidDurations)
    ];

    private static void StartTickAndComplete_CreditsNoteMinutesAndRaisesEvent()
    {
        var now = new DateTimeOffset(2026, 6, 15, 10, 0, 0, TimeSpan.Zero);
        var tracker = new FocusSprintTracker(() => now);
        var note = new NoteNode { Id = "note-1", Title = "Graph Physics", FocusMinutesLogged = 10.0 };

        FocusSession? eventSession = null;
        tracker.SprintCompleted += s => eventSession = s;

        tracker.Start(note, durationMinutes: 25);
        Assert.Equal(FocusSprintState.Running, tracker.State);
        Assert.Equal("note-1", tracker.ActiveNoteId);
        Assert.Close(0.0, tracker.Progress);

        now = now.AddMinutes(10);
        Assert.Null(tracker.Tick(TimeSpan.FromMinutes(10)));
        Assert.Close(0.4, tracker.Progress, 1e-4);
        Assert.Equal(TimeSpan.FromMinutes(15), tracker.Remaining);

        now = now.AddMinutes(15);
        var completed = tracker.Tick(TimeSpan.FromMinutes(15), reflectionNote: "  Finished physics draft  ");
        Assert.NotNull(completed);
        Assert.Equal(FocusSprintState.Completed, tracker.State);
        Assert.True(completed!.WasCompletedFully);
        Assert.Close(25.0, completed.CompletedMinutes);
        Assert.Equal("Finished physics draft", completed.ReflectionNote);
        Assert.Close(35.0, note.FocusMinutesLogged);
        Assert.NotNull(eventSession);
        Assert.Equal(completed.Id, eventSession!.Id);
    }

    private static void PauseResumeAndReset_RespectsLifecycleStates()
    {
        var now = new DateTimeOffset(2026, 6, 15, 11, 0, 0, TimeSpan.Zero);
        var tracker = new FocusSprintTracker(() => now);
        var note = new NoteNode { Id = "note-2", Title = "Deep Work" };

        tracker.Start(note, durationMinutes: 45);
        tracker.Tick(TimeSpan.FromMinutes(5));
        tracker.Pause();
        Assert.Equal(FocusSprintState.Paused, tracker.State);

        // Ticking while paused does not advance the timer.
        Assert.Null(tracker.Tick(TimeSpan.FromMinutes(10)));
        Assert.Equal(TimeSpan.FromMinutes(40), tracker.Remaining);

        tracker.Resume();
        Assert.Equal(FocusSprintState.Running, tracker.State);
        tracker.Tick(TimeSpan.FromMinutes(10));
        Assert.Equal(TimeSpan.FromMinutes(30), tracker.Remaining);

        tracker.Reset();
        Assert.Equal(FocusSprintState.Idle, tracker.State);
        Assert.Equal(TimeSpan.FromMinutes(45), tracker.Remaining);

        tracker.SetPresetDuration(60);
        Assert.Equal(TimeSpan.FromMinutes(60), tracker.PlannedDuration);
        Assert.Equal(TimeSpan.FromMinutes(60), tracker.Remaining);
    }

    private static void CompleteEarly_CreditsAboveThresholdAndResetsBelowThreshold()
    {
        var now = new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);
        var tracker = new FocusSprintTracker(() => now);
        var note = new NoteNode { Id = "note-3", Title = "Synthesis" };

        // Below 30-second minimum credit -> discarded and reset.
        tracker.Start(note, durationMinutes: 25);
        tracker.Tick(TimeSpan.FromSeconds(20));
        var discarded = tracker.CompleteEarly();
        Assert.Null(discarded);
        Assert.Equal(FocusSprintState.Idle, tracker.State);
        Assert.Equal(0, tracker.Sessions.Count);

        // Above minimum credit -> recorded as partial session.
        tracker.Start(note, durationMinutes: 25);
        now = now.AddMinutes(12);
        tracker.Tick(TimeSpan.FromMinutes(12));
        tracker.Pause();
        var partial = tracker.CompleteEarly(reflectionNote: "Wrapped up early");
        Assert.NotNull(partial);
        Assert.False(partial!.WasCompletedFully);
        Assert.Close(12.0, partial.CompletedMinutes);
        Assert.Close(12.0, note.FocusMinutesLogged);
        Assert.Equal(1, tracker.Sessions.Count);
    }

    private static void GetCurrentStreakDays_HandlesTodayYesterdayAndBrokenStreaks()
    {
        var reference = new DateTimeOffset(2026, 6, 20, 15, 0, 0, TimeSpan.Zero);
        var tracker = new FocusSprintTracker(() => reference);

        // 3-day consecutive streak ending today (June 18, 19, 20)
        tracker.LoadSessions(
        [
            new FocusSession { NoteId = "a", CompletedAt = reference.AddDays(-2), CompletedMinutes = 25 },
            new FocusSession { NoteId = "a", CompletedAt = reference.AddDays(-1), CompletedMinutes = 45 },
            new FocusSession { NoteId = "b", CompletedAt = reference, CompletedMinutes = 25 }
        ]);
        Assert.Equal(3, tracker.GetCurrentStreakDays(reference));

        // 2-day streak ending yesterday (no session yet today -> streak still alive)
        tracker.LoadSessions(
        [
            new FocusSession { NoteId = "a", CompletedAt = reference.AddDays(-2), CompletedMinutes = 25 },
            new FocusSession { NoteId = "a", CompletedAt = reference.AddDays(-1), CompletedMinutes = 45 }
        ]);
        Assert.Equal(2, tracker.GetCurrentStreakDays(reference));

        // Gap of 2 days (last session 2 days ago) -> streak is broken (0)
        tracker.LoadSessions(
        [
            new FocusSession { NoteId = "a", CompletedAt = reference.AddDays(-3), CompletedMinutes = 25 },
            new FocusSession { NoteId = "a", CompletedAt = reference.AddDays(-2), CompletedMinutes = 25 }
        ]);
        Assert.Equal(0, tracker.GetCurrentStreakDays(reference));
    }

    private static void AnalyticsAndValidation_ComputesTotalsAndRejectsInvalidDurations()
    {
        var reference = new DateTimeOffset(2026, 6, 20, 16, 0, 0, TimeSpan.Zero);
        var tracker = new FocusSprintTracker(() => reference);
        var note = new NoteNode { Id = "n1", Title = "Note 1" };

        Assert.Throws<ArgumentOutOfRangeException>(() => tracker.Start(note, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => tracker.Start(note, 241));
        Assert.Throws<ArgumentOutOfRangeException>(() => tracker.SetPresetDuration(-5));

        tracker.LoadSessions(
        [
            new FocusSession { NoteId = "n1", CompletedAt = reference.AddDays(-1), CompletedMinutes = 45 },
            new FocusSession { NoteId = "n1", CompletedAt = reference.AddHours(-2), CompletedMinutes = 25 },
            new FocusSession { NoteId = "n2", CompletedAt = reference.AddHours(-1), CompletedMinutes = 15 }
        ]);

        Assert.Close(40.0, tracker.GetTodayFocusMinutes(reference));
        Assert.Close(85.0, tracker.GetTotalFocusMinutes());
        Assert.Close(70.0, tracker.GetFocusMinutesForNote("n1"));
        Assert.Close(15.0, tracker.GetFocusMinutesForNote("n2"));
    }
}
