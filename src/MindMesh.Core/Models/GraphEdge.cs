namespace MindMesh.Core.Models;

/// <summary>
/// Distinguishes explicit author-created wiki-links from semantic shared-tag relationships.
/// </summary>
public enum EdgeKind
{
    WikiLink = 0,
    SharedTag = 1
}

/// <summary>
/// Represents a directed (WikiLink) or semantic (SharedTag) relationship between two notes.
/// </summary>
public sealed record GraphEdge(
    string SourceId,
    string TargetId,
    EdgeKind Kind,
    string? Label = null,
    double Weight = 1.0);
