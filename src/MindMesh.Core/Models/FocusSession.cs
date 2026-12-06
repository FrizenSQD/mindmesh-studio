namespace MindMesh.Core.Models;

/// <summary>
/// Represents a recorded deep-work focus sprint attached to a note.
/// </summary>
public sealed class FocusSession
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];

    public string NoteId { get; set; } = string.Empty;

    public string NoteTitle { get; set; } = string.Empty;

    public DateTimeOffset StartedAt { get; set; }

    public DateTimeOffset CompletedAt { get; set; }

    public double PlannedMinutes { get; set; }

    public double CompletedMinutes { get; set; }

    public bool WasCompletedFully { get; set; }

    public string? ReflectionNote { get; set; }
}
