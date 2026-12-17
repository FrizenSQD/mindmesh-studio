using System.Text.RegularExpressions;
using MindMesh.Core.Models;

namespace MindMesh.Core.Parsing;

/// <summary>
/// Represents a single parsed [[Target]] or [[Target|Alias]] occurrence inside Markdown text.
/// </summary>
public sealed record WikiLinkMatch(
    string RawTarget,
    string NormalizedTarget,
    string? Alias,
    int StartIndex,
    int Length)
{
    public string DisplayText => string.IsNullOrWhiteSpace(Alias) ? RawTarget : Alias;
}

/// <summary>
/// Extracts [[Wiki-Links]], inline #tags, backlinks, orphan notes, and shortest idea paths (BFS).
/// Ignores fenced code blocks and inline code spans.
/// </summary>
public static class WikiLinkParser
{
    private static readonly Regex WikiLinkRegex = new(
        @"\[\[([^\[\]\r\n]+?)\]\]",
        RegexOptions.Compiled);

    private static readonly Regex InlineTagRegex = new(
        @"(?<=^|[\s(\[,;>])#([A-Za-z][A-Za-z0-9_\-/]{1,39})(?=$|[\s)\],.;:!?\r\n])",
        RegexOptions.Compiled);

    /// <summary>
    /// Replaces fenced code blocks (``` / ~~~) and inline code spans (`...`) with spaces while
    /// preserving original string length and line breaks so match offsets remain exact.
    /// </summary>
    public static string StripCodeSegments(string? markdown)
    {
        if (string.IsNullOrEmpty(markdown))
        {
            return string.Empty;
        }

        var buffer = markdown.ToCharArray();
        var len = buffer.Length;
        var i = 0;

        // Pass 1: Mask fenced code blocks (``` or ~~~)
        var inFence = false;
        char fenceChar = '\0';
        var fenceLen = 0;

        while (i < len)
        {
            var lineStart = i;
            var lineEnd = lineStart;
            while (lineEnd < len && buffer[lineEnd] != '\n')
            {
                lineEnd++;
            }

            var contentEnd = lineEnd;
            if (contentEnd > lineStart && buffer[contentEnd - 1] == '\r')
            {
                contentEnd--;
            }

            var scan = lineStart;
            var indent = 0;
            while (scan < contentEnd && buffer[scan] == ' ' && indent < 3)
            {
                scan++;
                indent++;
            }

            var isFenceLine = false;
            if (scan < contentEnd && (buffer[scan] == '`' || buffer[scan] == '~'))
            {
                var ch = buffer[scan];
                var count = 0;
                while (scan + count < contentEnd && buffer[scan + count] == ch)
                {
                    count++;
                }

                if (count >= 3)
                {
                    if (!inFence)
                    {
                        inFence = true;
                        fenceChar = ch;
                        fenceLen = count;
                        isFenceLine = true;
                    }
                    else if (ch == fenceChar && count >= fenceLen)
                    {
                        var restIdx = scan + count;
                        var onlyWhitespace = true;
                        while (restIdx < contentEnd)
                        {
                            if (!char.IsWhiteSpace(buffer[restIdx]))
                            {
                                onlyWhitespace = false;
                                break;
                            }
                            restIdx++;
                        }

                        if (onlyWhitespace)
                        {
                            isFenceLine = true;
                            inFence = false;
                        }
                    }
                }
            }

            if (inFence || isFenceLine)
            {
                for (var k = lineStart; k < contentEnd; k++)
                {
                    buffer[k] = ' ';
                }
            }

            i = lineEnd < len ? lineEnd + 1 : len;
        }

        // Pass 2: Mask inline code spans (`...`, ``...``, etc.)
        i = 0;
        while (i < len)
        {
            if (buffer[i] != '`')
            {
                i++;
                continue;
            }

            var tickStart = i;
            var tickCount = 0;
            while (i < len && buffer[i] == '`')
            {
                tickCount++;
                i++;
            }

            // Search for matching closing sequence of exact tickCount backticks
            var search = i;
            var closeStart = -1;
            while (search < len)
            {
                if (buffer[search] == '`')
                {
                    var runStart = search;
                    var runCount = 0;
                    while (search < len && buffer[search] == '`')
                    {
                        runCount++;
                        search++;
                    }

                    if (runCount == tickCount)
                    {
                        closeStart = runStart;
                        break;
                    }
                }
                else
                {
                    search++;
                }
            }

            if (closeStart >= 0)
            {
                var closeEnd = closeStart + tickCount;
                for (var k = tickStart; k < closeEnd; k++)
                {
                    if (buffer[k] != '\r' && buffer[k] != '\n')
                    {
                        buffer[k] = ' ';
                    }
                }

                i = closeEnd;
            }
        }

        return new string(buffer);
    }

    /// <summary>
    /// Extracts all [[Target]] and [[Target|Alias]] links outside code blocks and inline code.
    /// </summary>
    public static IReadOnlyList<WikiLinkMatch> ExtractWikiLinks(string? markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return [];
        }

        var cleaned = StripCodeSegments(markdown);
        var matches = WikiLinkRegex.Matches(cleaned);
        if (matches.Count == 0)
        {
            return [];
        }

        var results = new List<WikiLinkMatch>(matches.Count);
        foreach (Match match in matches)
        {
            var inner = match.Groups[1].Value.Trim();
            if (inner.Length == 0)
            {
                continue;
            }

            string rawTarget;
            string? alias = null;

            var pipeIndex = inner.IndexOf('|');
            if (pipeIndex >= 0)
            {
                rawTarget = inner[..pipeIndex].Trim();
                var rawAlias = inner[(pipeIndex + 1)..].Trim();
                alias = rawAlias.Length > 0 ? rawAlias : null;
            }
            else
            {
                rawTarget = inner;
            }

            if (rawTarget.Length == 0)
            {
                continue;
            }

            // Support section anchors like [[Systems Thinking#Feedback Loops|Feedback]]
            var hashIndex = rawTarget.IndexOf('#');
            var targetWithoutAnchor = hashIndex >= 0 ? rawTarget[..hashIndex].Trim() : rawTarget;
            if (targetWithoutAnchor.Length == 0)
            {
                continue;
            }

            results.Add(new WikiLinkMatch(
                RawTarget: rawTarget,
                NormalizedTarget: targetWithoutAnchor,
                Alias: alias,
                StartIndex: match.Index,
                Length: match.Length));
        }

        return results;
    }

    /// <summary>
    /// Extracts inline #tags outside code segments, ignoring Markdown headings and hex color codes.
    /// </summary>
    public static IReadOnlyList<string> ExtractInlineTags(string? markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return [];
        }

        var cleaned = StripCodeSegments(markdown);
        var matches = InlineTagRegex.Matches(cleaned);
        if (matches.Count == 0)
        {
            return [];
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var tags = new List<string>(matches.Count);

        foreach (Match match in matches)
        {
            var rawTag = match.Groups[1].Value;
            if (LooksLikeHexColor(rawTag))
            {
                continue;
            }

            var normalized = NoteNode.NormalizeSingleTag(rawTag);
            if (!string.IsNullOrEmpty(normalized) && seen.Add(normalized))
            {
                tags.Add(normalized);
            }
        }

        return tags;
    }

    /// <summary>
    /// Returns the deduplicated union of frontmatter tags and inline Markdown #tags for a note.
    /// </summary>
    public static IReadOnlyList<string> GetEffectiveTags(NoteNode note)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<string>(note.Tags.Count + 4);

        foreach (var t in note.Tags)
        {
            var normalized = NoteNode.NormalizeSingleTag(t);
            if (!string.IsNullOrEmpty(normalized) && seen.Add(normalized))
            {
                result.Add(normalized);
            }
        }

        foreach (var inlineTag in ExtractInlineTags(note.MarkdownBody))
        {
            if (seen.Add(inlineTag))
            {
                result.Add(inlineTag);
            }
        }

        return result;
    }

    /// <summary>
    /// Resolves a [[target]] reference against a collection of notes by ID, title, or slug.
    /// </summary>
    public static NoteNode? ResolveTarget(string target, IReadOnlyList<NoteNode> notes)
    {
        if (string.IsNullOrWhiteSpace(target) || notes.Count == 0)
        {
            return null;
        }

        var trimmed = target.Trim();
        var targetSlug = SlugHelper.ToSlug(trimmed);

        foreach (var note in notes)
        {
            if (string.Equals(note.Id, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return note;
            }
        }

        foreach (var note in notes)
        {
            if (string.Equals(note.Title.Trim(), trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return note;
            }
        }

        foreach (var note in notes)
        {
            var noteSlug = string.IsNullOrWhiteSpace(note.Slug) ? SlugHelper.ToSlug(note.Title) : note.Slug;
            if (string.Equals(noteSlug, targetSlug, StringComparison.OrdinalIgnoreCase))
            {
                return note;
            }
        }

        return null;
    }

    /// <summary>
    /// Builds all explicit directed [[Wiki-Link]] edges and optional semantic shared-tag edges.
    /// </summary>
    public static IReadOnlyList<GraphEdge> BuildGraphEdges(
        IReadOnlyList<NoteNode> notes,
        bool includeSharedTagEdges = true)
    {
        if (notes.Count == 0)
        {
            return [];
        }

        var byId = new Dictionary<string, NoteNode>(StringComparer.OrdinalIgnoreCase);
        var byTitle = new Dictionary<string, NoteNode>(StringComparer.OrdinalIgnoreCase);
        var bySlug = new Dictionary<string, NoteNode>(StringComparer.OrdinalIgnoreCase);

        foreach (var note in notes)
        {
            byId.TryAdd(note.Id, note);
            if (!string.IsNullOrWhiteSpace(note.Title))
            {
                byTitle.TryAdd(note.Title.Trim(), note);
            }

            var slug = string.IsNullOrWhiteSpace(note.Slug) ? SlugHelper.ToSlug(note.Title) : note.Slug;
            bySlug.TryAdd(slug, note);
        }

        var edges = new List<GraphEdge>();
        var wikiEdgePairs = new HashSet<(string Source, string Target)>();
        var undirectedWikiPairs = new HashSet<(string A, string B)>();

        foreach (var source in notes)
        {
            var links = ExtractWikiLinks(source.MarkdownBody);
            foreach (var link in links)
            {
                NoteNode? target = null;
                if (!byId.TryGetValue(link.NormalizedTarget, out target) &&
                    !byTitle.TryGetValue(link.NormalizedTarget, out target))
                {
                    var slug = SlugHelper.ToSlug(link.NormalizedTarget);
                    bySlug.TryGetValue(slug, out target);
                }

                if (target is null || string.Equals(source.Id, target.Id, StringComparison.Ordinal))
                {
                    continue;
                }

                if (wikiEdgePairs.Add((source.Id, target.Id)))
                {
                    edges.Add(new GraphEdge(
                        SourceId: source.Id,
                        TargetId: target.Id,
                        Kind: EdgeKind.WikiLink,
                        Label: link.Alias,
                        Weight: 1.0));

                    var orderedPair = OrderPair(source.Id, target.Id);
                    undirectedWikiPairs.Add(orderedPair);
                }
            }
        }

        if (includeSharedTagEdges && notes.Count > 1)
        {
            var noteTags = new Dictionary<string, HashSet<string>>(notes.Count, StringComparer.Ordinal);
            foreach (var note in notes)
            {
                noteTags[note.Id] = new HashSet<string>(GetEffectiveTags(note), StringComparer.OrdinalIgnoreCase);
            }

            for (var i = 0; i < notes.Count; i++)
            {
                var a = notes[i];
                var tagsA = noteTags[a.Id];
                if (tagsA.Count == 0)
                {
                    continue;
                }

                for (var j = i + 1; j < notes.Count; j++)
                {
                    var b = notes[j];
                    var pair = OrderPair(a.Id, b.Id);
                    if (undirectedWikiPairs.Contains(pair))
                    {
                        continue;
                    }

                    var tagsB = noteTags[b.Id];
                    if (tagsB.Count == 0)
                    {
                        continue;
                    }

                    var shared = tagsA.Where(tagsB.Contains).OrderBy(t => t, StringComparer.Ordinal).ToList();
                    if (shared.Count > 0)
                    {
                        var weight = Math.Min(0.75, 0.25 + (shared.Count * 0.12));
                        edges.Add(new GraphEdge(
                            SourceId: pair.A,
                            TargetId: pair.B,
                            Kind: EdgeKind.SharedTag,
                            Label: "#" + string.Join(", #", shared.Take(2)),
                            Weight: weight));
                    }
                }
            }
        }

        return edges;
    }

    /// <summary>
    /// Returns all notes that explicitly link to the target note via [[Wiki-Links]].
    /// </summary>
    public static IReadOnlyList<NoteNode> GetBacklinks(
        string targetNoteId,
        IReadOnlyList<NoteNode> notes,
        IReadOnlyList<GraphEdge> edges)
    {
        var noteById = notes.ToDictionary(n => n.Id, StringComparer.Ordinal);
        var result = new List<NoteNode>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var edge in edges)
        {
            if (edge.Kind == EdgeKind.WikiLink &&
                string.Equals(edge.TargetId, targetNoteId, StringComparison.Ordinal) &&
                seen.Add(edge.SourceId) &&
                noteById.TryGetValue(edge.SourceId, out var sourceNode))
            {
                result.Add(sourceNode);
            }
        }

        return result;
    }

    /// <summary>
    /// Returns all notes explicitly referenced by the source note via [[Wiki-Links]].
    /// </summary>
    public static IReadOnlyList<NoteNode> GetOutgoingLinks(
        string sourceNoteId,
        IReadOnlyList<NoteNode> notes,
        IReadOnlyList<GraphEdge> edges)
    {
        var noteById = notes.ToDictionary(n => n.Id, StringComparer.Ordinal);
        var result = new List<NoteNode>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var edge in edges)
        {
            if (edge.Kind == EdgeKind.WikiLink &&
                string.Equals(edge.SourceId, sourceNoteId, StringComparison.Ordinal) &&
                seen.Add(edge.TargetId) &&
                noteById.TryGetValue(edge.TargetId, out var targetNode))
            {
                result.Add(targetNode);
            }
        }

        return result;
    }

    /// <summary>
    /// Returns wiki-link targets inside a single note that do not resolve to any existing note yet.
    /// </summary>
    public static IReadOnlyList<string> GetUnresolvedTargetsForNote(NoteNode note, IReadOnlyList<NoteNode> allNotes)
    {
        var unresolved = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var link in ExtractWikiLinks(note.MarkdownBody))
        {
            var resolved = ResolveTarget(link.NormalizedTarget, allNotes);
            if (resolved is null && seen.Add(link.NormalizedTarget))
            {
                unresolved.Add(link.NormalizedTarget);
            }
        }

        return unresolved;
    }

    /// <summary>
    /// Identifies isolated notes that have neither incoming nor outgoing [[Wiki-Link]] edges.
    /// </summary>
    public static IReadOnlyList<NoteNode> FindOrphanNotes(
        IReadOnlyList<NoteNode> notes,
        IReadOnlyList<GraphEdge> edges)
    {
        var connected = new HashSet<string>(StringComparer.Ordinal);
        foreach (var edge in edges)
        {
            if (edge.Kind == EdgeKind.WikiLink)
            {
                connected.Add(edge.SourceId);
                connected.Add(edge.TargetId);
            }
        }

        return notes.Where(n => !connected.Contains(n.Id)).ToList();
    }

    /// <summary>
    /// Computes the shortest path (BFS) between two notes by note ID.
    /// Returns an ordered list of note IDs from startNoteId to endNoteId, or empty if unreachable.
    /// </summary>
    public static IReadOnlyList<string> FindShortestPath(
        string startNoteId,
        string endNoteId,
        IReadOnlyList<NoteNode> notes,
        IReadOnlyList<GraphEdge> edges,
        bool directed = false,
        bool includeSharedTagEdges = false)
    {
        if (string.IsNullOrWhiteSpace(startNoteId) || string.IsNullOrWhiteSpace(endNoteId))
        {
            return [];
        }

        var validIds = new HashSet<string>(notes.Select(n => n.Id), StringComparer.Ordinal);
        if (!validIds.Contains(startNoteId) || !validIds.Contains(endNoteId))
        {
            return [];
        }

        if (string.Equals(startNoteId, endNoteId, StringComparison.Ordinal))
        {
            return [startNoteId];
        }

        var adjacency = new Dictionary<string, List<string>>(notes.Count, StringComparer.Ordinal);
        foreach (var note in notes)
        {
            adjacency[note.Id] = [];
        }

        foreach (var edge in edges)
        {
            if (edge.Kind == EdgeKind.SharedTag && !includeSharedTagEdges)
            {
                continue;
            }

            if (!adjacency.TryGetValue(edge.SourceId, out var srcList) ||
                !adjacency.TryGetValue(edge.TargetId, out var tgtList))
            {
                continue;
            }

            srcList.Add(edge.TargetId);
            if (!directed || edge.Kind == EdgeKind.SharedTag)
            {
                tgtList.Add(edge.SourceId);
            }
        }

        var visited = new HashSet<string>(StringComparer.Ordinal) { startNoteId };
        var parent = new Dictionary<string, string>(StringComparer.Ordinal);
        var queue = new Queue<string>();
        queue.Enqueue(startNoteId);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (!adjacency.TryGetValue(current, out var neighbors))
            {
                continue;
            }

            foreach (var next in neighbors)
            {
                if (!visited.Add(next))
                {
                    continue;
                }

                parent[next] = current;
                if (string.Equals(next, endNoteId, StringComparison.Ordinal))
                {
                    var path = new List<string>();
                    var cursor = endNoteId;
                    while (true)
                    {
                        path.Add(cursor);
                        if (string.Equals(cursor, startNoteId, StringComparison.Ordinal))
                        {
                            break;
                        }
                        cursor = parent[cursor];
                    }

                    path.Reverse();
                    return path;
                }

                queue.Enqueue(next);
            }
        }

        return [];
    }

    /// <summary>
    /// Computes degree counts, backlinks, orphans, and focus metrics for a graph.
    /// </summary>
    public static GraphMetrics ComputeMetrics(IReadOnlyList<NoteNode> notes, IReadOnlyList<GraphEdge> edges)
    {
        var outgoing = new Dictionary<string, int>(notes.Count, StringComparer.Ordinal);
        var backlinks = new Dictionary<string, int>(notes.Count, StringComparer.Ordinal);
        var totalDegree = new Dictionary<string, int>(notes.Count, StringComparer.Ordinal);

        foreach (var note in notes)
        {
            outgoing[note.Id] = 0;
            backlinks[note.Id] = 0;
            totalDegree[note.Id] = 0;
        }

        var wikiCount = 0;
        var tagCount = 0;

        foreach (var edge in edges)
        {
            if (edge.Kind == EdgeKind.WikiLink)
            {
                wikiCount++;
                if (outgoing.ContainsKey(edge.SourceId))
                {
                    outgoing[edge.SourceId]++;
                }
                if (backlinks.ContainsKey(edge.TargetId))
                {
                    backlinks[edge.TargetId]++;
                }
            }
            else
            {
                tagCount++;
            }

            if (totalDegree.ContainsKey(edge.SourceId))
            {
                totalDegree[edge.SourceId]++;
            }
            if (totalDegree.ContainsKey(edge.TargetId))
            {
                totalDegree[edge.TargetId]++;
            }
        }

        var orphanCount = FindOrphanNotes(notes, edges).Count;
        var totalFocus = notes.Sum(n => n.FocusMinutesLogged);

        return new GraphMetrics(
            NodeCount: notes.Count,
            WikiEdgeCount: wikiCount,
            SharedTagEdgeCount: tagCount,
            OrphanCount: orphanCount,
            TotalFocusMinutes: Math.Round(totalFocus, 2),
            OutgoingCounts: outgoing,
            BacklinkCounts: backlinks,
            TotalDegrees: totalDegree);
    }

    /// <summary>
    /// Builds an immutable GraphSnapshot from the given notes and options.
    /// </summary>
    public static GraphSnapshot CreateSnapshot(
        string workspaceName,
        IReadOnlyList<NoteNode> notes,
        bool includeSharedTagEdges = true)
    {
        var edges = BuildGraphEdges(notes, includeSharedTagEdges);
        var metrics = ComputeMetrics(notes, edges);
        return new GraphSnapshot(
            WorkspaceName: workspaceName,
            GeneratedAt: DateTimeOffset.UtcNow,
            Nodes: notes.Select(n => n.Clone()).ToList(),
            Edges: edges,
            Metrics: metrics);
    }

    private static (string A, string B) OrderPair(string id1, string id2)
    {
        return string.CompareOrdinal(id1, id2) <= 0 ? (id1, id2) : (id2, id1);
    }

    /// <summary>
    /// Updates incoming [[OldTitle]] / [[old-slug]] / [[id|OldTitle]] links when a note is renamed,
    /// leaving fenced code blocks and inline code spans untouched.
    /// </summary>
    public static string RewriteLinksOnRename(string markdown, string noteId, string oldTitle, string newTitle)
    {
        if (string.IsNullOrEmpty(markdown) || string.IsNullOrWhiteSpace(oldTitle) || string.IsNullOrWhiteSpace(newTitle))
        {
            return markdown;
        }

        var trimmedOld = oldTitle.Trim();
        var trimmedNew = newTitle.Trim();
        if (string.Equals(trimmedOld, trimmedNew, StringComparison.Ordinal))
        {
            return markdown;
        }

        var oldSlug = SlugHelper.ToSlug(trimmedOld);
        var links = ExtractWikiLinks(markdown);
        if (links.Count == 0)
        {
            return markdown;
        }

        var sb = new System.Text.StringBuilder(markdown);
        for (var i = links.Count - 1; i >= 0; i--)
        {
            var link = links[i];
            var target = link.NormalizedTarget.Trim();
            var hashIdx = link.RawTarget.IndexOf('#');
            var anchor = hashIdx >= 0 ? link.RawTarget[hashIdx..] : string.Empty;

            if (!string.IsNullOrWhiteSpace(noteId) &&
                string.Equals(target, noteId, StringComparison.OrdinalIgnoreCase))
            {
                if (!string.IsNullOrWhiteSpace(link.Alias) &&
                    string.Equals(link.Alias.Trim(), trimmedOld, StringComparison.OrdinalIgnoreCase))
                {
                    var replacement = $"[[{noteId}{anchor}|{trimmedNew}]]";
                    sb.Remove(link.StartIndex, link.Length);
                    sb.Insert(link.StartIndex, replacement);
                }
                continue;
            }

            if (string.Equals(target, trimmedOld, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(SlugHelper.ToSlug(target), oldSlug, StringComparison.OrdinalIgnoreCase))
            {
                var replacement = string.IsNullOrWhiteSpace(link.Alias)
                    ? $"[[{trimmedNew}{anchor}]]"
                    : $"[[{trimmedNew}{anchor}|{link.Alias}]]";
                sb.Remove(link.StartIndex, link.Length);
                sb.Insert(link.StartIndex, replacement);
            }
        }

        return sb.ToString();
    }

    private static bool LooksLikeHexColor(string value)
    {
        if (value.Length is not (3 or 6))
        {
            return false;
        }

        var hasDigit = false;
        var allUpperHex = true;

        foreach (var ch in value)
        {
            var isDigit = ch is >= '0' and <= '9';
            var isUpperHex = ch is >= 'A' and <= 'F';
            var isLowerHex = ch is >= 'a' and <= 'f';

            if (!isDigit && !isUpperHex && !isLowerHex)
            {
                return false;
            }

            if (isDigit)
            {
                hasDigit = true;
            }

            if (isLowerHex)
            {
                allUpperHex = false;
            }
        }

        return hasDigit || allUpperHex;
    }
}
