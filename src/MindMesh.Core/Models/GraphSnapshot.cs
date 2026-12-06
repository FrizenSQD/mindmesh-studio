namespace MindMesh.Core.Models;

/// <summary>
/// Computed topology and focus telemetry for a knowledge graph.
/// </summary>
public sealed record GraphMetrics(
    int NodeCount,
    int WikiEdgeCount,
    int SharedTagEdgeCount,
    int OrphanCount,
    double TotalFocusMinutes,
    IReadOnlyDictionary<string, int> OutgoingCounts,
    IReadOnlyDictionary<string, int> BacklinkCounts,
    IReadOnlyDictionary<string, int> TotalDegrees);

/// <summary>
/// Immutable point-in-time snapshot of the graph suitable for rendering or standalone export.
/// </summary>
public sealed record GraphSnapshot(
    string WorkspaceName,
    DateTimeOffset GeneratedAt,
    IReadOnlyList<NoteNode> Nodes,
    IReadOnlyList<GraphEdge> Edges,
    GraphMetrics Metrics);
