using MindMesh.Core.Models;
using MindMesh.Core.Parsing;

namespace MindMesh.Tests;

internal static class WikiLinkParserTests
{
    public static IEnumerable<TestCase> GetTests() =>
    [
        new("WikiLinkParser", nameof(ExtractWikiLinks_ParsesTargetsAliasesAndSectionAnchors), ExtractWikiLinks_ParsesTargetsAliasesAndSectionAnchors),
        new("WikiLinkParser", nameof(ExtractWikiLinks_IgnoresFencedCodeBlocksAndInlineCode), ExtractWikiLinks_IgnoresFencedCodeBlocksAndInlineCode),
        new("WikiLinkParser", nameof(ExtractInlineTags_ExtractsValidTagsAndIgnoresCodeAndHexColors), ExtractInlineTags_ExtractsValidTagsAndIgnoresCodeAndHexColors),
        new("WikiLinkParser", nameof(BuildGraphEdges_ResolvesByIdTitleSlugAndSkipsSelfLinks), BuildGraphEdges_ResolvesByIdTitleSlugAndSkipsSelfLinks),
        new("WikiLinkParser", nameof(GetBacklinksOutgoingAndUnresolved_ReturnsExpectedConnections), GetBacklinksOutgoingAndUnresolved_ReturnsExpectedConnections),
        new("WikiLinkParser", nameof(FindOrphanNotes_IdentifiesNotesWithoutWikiEdges), FindOrphanNotes_IdentifiesNotesWithoutWikiEdges),
        new("WikiLinkParser", nameof(FindShortestPath_SupportsUndirectedDirectedAndSharedTagTraversal), FindShortestPath_SupportsUndirectedDirectedAndSharedTagTraversal),
        new("WikiLinkParser", nameof(ComputeMetricsAndSlugHelper_ReturnsAccurateTopologyStats), ComputeMetricsAndSlugHelper_ReturnsAccurateTopologyStats),
        new("WikiLinkParser", nameof(RewriteLinksOnRename_PreservesEdgesAndIgnoresFencedCode), RewriteLinksOnRename_PreservesEdgesAndIgnoresFencedCode)
    ];

    private static void ExtractWikiLinks_ParsesTargetsAliasesAndSectionAnchors()
    {
        const string markdown = "See [[Local-First Software]], [[Zettelkasten Method|Zettelkasten]], and [[Systems Thinking#Feedback Loops|Loops]].";
        var links = WikiLinkParser.ExtractWikiLinks(markdown);

        Assert.Equal(3, links.Count);

        Assert.Equal("Local-First Software", links[0].NormalizedTarget);
        Assert.Null(links[0].Alias);
        Assert.Equal("Local-First Software", links[0].DisplayText);
        Assert.Equal("[[Local-First Software]]", markdown.Substring(links[0].StartIndex, links[0].Length));

        Assert.Equal("Zettelkasten Method", links[1].NormalizedTarget);
        Assert.Equal("Zettelkasten", links[1].Alias);
        Assert.Equal("Zettelkasten", links[1].DisplayText);

        Assert.Equal("Systems Thinking#Feedback Loops", links[2].RawTarget);
        Assert.Equal("Systems Thinking", links[2].NormalizedTarget);
        Assert.Equal("Loops", links[2].Alias);
        Assert.Equal("Loops", links[2].DisplayText);
    }

    private static void ExtractWikiLinks_IgnoresFencedCodeBlocksAndInlineCode()
    {
        const string markdown = """
            Real link: [[First Note]]
            Inline code: `[[Inline Ignored]]` and ``[[Double Tick Ignored]]``

            ```markdown
            [[Fenced Backtick Ignored]]
            ```

            ~~~text
            [[Fenced Tilde Ignored]]
            ~~~

            After code: [[Second Note|Alias]]
            """;

        var links = WikiLinkParser.ExtractWikiLinks(markdown);

        Assert.Equal(2, links.Count);
        Assert.Equal("First Note", links[0].NormalizedTarget);
        Assert.Equal("Second Note", links[1].NormalizedTarget);
        Assert.Equal("Alias", links[1].Alias);
        Assert.Equal("[[Second Note|Alias]]", markdown.Substring(links[1].StartIndex, links[1].Length));
    }

    private static void ExtractInlineTags_ExtractsValidTagsAndIgnoresCodeAndHexColors()
    {
        const string markdown = """
            # Main Heading

            Explore #pkm, #Deep-Work, #ace, and #ai/synthesis alongside colors #F5B971, #AABBCC, #6EA8FE, and #FFF.
            Duplicate #PKM should deduplicate.
            Inline `#ignored-inline` and fenced:

            ```
            #ignored-fenced
            ```
            """;

        var tags = WikiLinkParser.ExtractInlineTags(markdown);

        Assert.Equal(4, tags.Count);
        Assert.Equal("pkm", tags[0]);
        Assert.Equal("deep-work", tags[1]);
        Assert.Equal("ace", tags[2]);
        Assert.Equal("ai/synthesis", tags[3]);
    }

    private static void BuildGraphEdges_ResolvesByIdTitleSlugAndSkipsSelfLinks()
    {
        var a = new NoteNode
        {
            Id = "n-alpha",
            Title = "Alpha Hub",
            Slug = "alpha-hub",
            Tags = ["pkm"],
            MarkdownBody = "Self [[Alpha Hub]], by id [[n-beta]], duplicate [[Beta Note]], by slug [[gamma-ideas|Gamma]]."
        };
        var b = new NoteNode
        {
            Id = "n-beta",
            Title = "Beta Note",
            Slug = "beta-note",
            Tags = ["pkm", "systems"],
            MarkdownBody = "Standalone body."
        };
        var c = new NoteNode
        {
            Id = "n-gamma",
            Title = "Gamma Ideas",
            Slug = "gamma-ideas",
            Tags = ["systems"],
            MarkdownBody = "Links nowhere."
        };

        var notes = new[] { a, b, c };
        var edges = WikiLinkParser.BuildGraphEdges(notes, includeSharedTagEdges: true);

        var wikiEdges = edges.Where(e => e.Kind == EdgeKind.WikiLink).ToList();
        var tagEdges = edges.Where(e => e.Kind == EdgeKind.SharedTag).ToList();

        Assert.Equal(2, wikiEdges.Count);
        Assert.True(wikiEdges.Any(e => e.SourceId == "n-alpha" && e.TargetId == "n-beta"));
        Assert.True(wikiEdges.Any(e => e.SourceId == "n-alpha" && e.TargetId == "n-gamma" && e.Label == "Gamma"));

        // B and C share #systems without a WikiLink, whereas A and B already have a WikiLink so no SharedTag edge should be added between A and B.
        Assert.Equal(1, tagEdges.Count);
        Assert.Equal("n-beta", tagEdges[0].SourceId);
        Assert.Equal("n-gamma", tagEdges[0].TargetId);
        Assert.Equal("#systems", tagEdges[0].Label);
    }

    private static void GetBacklinksOutgoingAndUnresolved_ReturnsExpectedConnections()
    {
        var hub = new NoteNode { Id = "hub", Title = "Hub", Slug = "hub", MarkdownBody = "To [[Child]] and [[Missing Note]] and [[Missing Note]]." };
        var child = new NoteNode { Id = "child", Title = "Child", Slug = "child", MarkdownBody = "Back to [[Hub]]." };
        var leaf = new NoteNode { Id = "leaf", Title = "Leaf", Slug = "leaf", MarkdownBody = "Points to [[Hub]]." };

        var notes = new[] { hub, child, leaf };
        var edges = WikiLinkParser.BuildGraphEdges(notes, includeSharedTagEdges: false);

        var hubBacklinks = WikiLinkParser.GetBacklinks("hub", notes, edges);
        var hubOutgoing = WikiLinkParser.GetOutgoingLinks("hub", notes, edges);
        var unresolved = WikiLinkParser.GetUnresolvedTargetsForNote(hub, notes);

        Assert.Equal(2, hubBacklinks.Count);
        Assert.True(hubBacklinks.Any(n => n.Id == "child"));
        Assert.True(hubBacklinks.Any(n => n.Id == "leaf"));

        Assert.Equal(1, hubOutgoing.Count);
        Assert.Equal("child", hubOutgoing[0].Id);

        Assert.Equal(1, unresolved.Count);
        Assert.Equal("Missing Note", unresolved[0]);
    }

    private static void FindOrphanNotes_IdentifiesNotesWithoutWikiEdges()
    {
        var n1 = new NoteNode { Id = "n1", Title = "One", Tags = ["shared"], MarkdownBody = "Links to [[Two]]." };
        var n2 = new NoteNode { Id = "n2", Title = "Two", Tags = ["shared"], MarkdownBody = "No links." };
        var orphan = new NoteNode { Id = "n3", Title = "Lonely", Tags = ["shared"], MarkdownBody = "Shares tag only." };

        var notes = new[] { n1, n2, orphan };
        var edges = WikiLinkParser.BuildGraphEdges(notes, includeSharedTagEdges: true);
        var orphans = WikiLinkParser.FindOrphanNotes(notes, edges);

        Assert.Equal(1, orphans.Count);
        Assert.Equal("n3", orphans[0].Id);
    }

    private static void FindShortestPath_SupportsUndirectedDirectedAndSharedTagTraversal()
    {
        var n1 = new NoteNode { Id = "n1", Title = "Start", Tags = ["alpha"], MarkdownBody = "-> [[Middle]]" };
        var n2 = new NoteNode { Id = "n2", Title = "Middle", Tags = ["beta"], MarkdownBody = "-> [[End]]" };
        var n3 = new NoteNode { Id = "n3", Title = "End", Tags = ["gamma"], MarkdownBody = "" };
        var n4 = new NoteNode { Id = "n4", Title = "TagNeighbor", Tags = ["gamma"], MarkdownBody = "" };
        var isolated = new NoteNode { Id = "n5", Title = "Island", Tags = ["isolated"], MarkdownBody = "" };

        var notes = new[] { n1, n2, n3, n4, isolated };
        var edges = WikiLinkParser.BuildGraphEdges(notes, includeSharedTagEdges: true);

        var forward = WikiLinkParser.FindShortestPath("n1", "n3", notes, edges, directed: true);
        Assert.Equal(3, forward.Count);
        Assert.Equal("n1", forward[0]);
        Assert.Equal("n2", forward[1]);
        Assert.Equal("n3", forward[2]);

        var reverseDirected = WikiLinkParser.FindShortestPath("n3", "n1", notes, edges, directed: true);
        Assert.Equal(0, reverseDirected.Count);

        var reverseUndirected = WikiLinkParser.FindShortestPath("n3", "n1", notes, edges, directed: false);
        Assert.Equal(3, reverseUndirected.Count);

        var wikiOnlyToTagNeighbor = WikiLinkParser.FindShortestPath("n1", "n4", notes, edges, directed: false, includeSharedTagEdges: false);
        Assert.Equal(0, wikiOnlyToTagNeighbor.Count);

        var withTagBridge = WikiLinkParser.FindShortestPath("n1", "n4", notes, edges, directed: false, includeSharedTagEdges: true);
        Assert.Equal(4, withTagBridge.Count);
        Assert.Equal("n4", withTagBridge[3]);

        var selfPath = WikiLinkParser.FindShortestPath("n1", "n1", notes, edges);
        Assert.Equal(1, selfPath.Count);
        Assert.Equal("n1", selfPath[0]);

        var unreachable = WikiLinkParser.FindShortestPath("n1", "n5", notes, edges, includeSharedTagEdges: true);
        Assert.Equal(0, unreachable.Count);
    }

    private static void ComputeMetricsAndSlugHelper_ReturnsAccurateTopologyStats()
    {
        Assert.Equal("zettelkasten-wiki-links", SlugHelper.ToSlug("Zettelkasten & Wiki-Links"));
        Assert.Equal("cafe-notes", SlugHelper.ToSlug("Café Notes!"));
        Assert.Equal("untitled-note", SlugHelper.ToSlug("   "));

        var a = new NoteNode { Id = "a", Title = "A", FocusMinutesLogged = 25.5, MarkdownBody = "[[B]]" };
        var b = new NoteNode { Id = "b", Title = "B", FocusMinutesLogged = 45.0, MarkdownBody = "" };
        var c = new NoteNode { Id = "c", Title = "C", FocusMinutesLogged = 10.25, MarkdownBody = "" };

        var notes = new[] { a, b, c };
        var edges = WikiLinkParser.BuildGraphEdges(notes, includeSharedTagEdges: false);
        var metrics = WikiLinkParser.ComputeMetrics(notes, edges);

        Assert.Equal(3, metrics.NodeCount);
        Assert.Equal(1, metrics.WikiEdgeCount);
        Assert.Equal(0, metrics.SharedTagEdgeCount);
        Assert.Equal(1, metrics.OrphanCount);
        Assert.Close(80.75, metrics.TotalFocusMinutes);
        Assert.Equal(1, metrics.OutgoingCounts["a"]);
        Assert.Equal(1, metrics.BacklinkCounts["b"]);
        Assert.Equal(0, metrics.TotalDegrees["c"]);
    }

    private static void RewriteLinksOnRename_PreservesEdgesAndIgnoresFencedCode()
    {
        var target = new NoteNode { Id = "note-1", Title = "Old Name", Slug = "old-name", MarkdownBody = "# Old Name" };
        var linker = new NoteNode
        {
            Id = "note-2",
            Title = "Linker",
            Slug = "linker",
            MarkdownBody = "See [[Old Name]] and [[note-1|Old Name]].\n```\n[[Old Name]]\n```\n"
        };

        var oldTitle = target.Title;
        target.Title = "Renamed Concept";
        target.Slug = SlugHelper.ToSlug(target.Title);
        linker.MarkdownBody = WikiLinkParser.RewriteLinksOnRename(linker.MarkdownBody, target.Id, oldTitle, target.Title);

        Assert.True(linker.MarkdownBody.Contains("[[Renamed Concept]]"), "Plain title link should be updated");
        Assert.True(linker.MarkdownBody.Contains("[[note-1|Renamed Concept]]"), "ID+alias link should update alias");
        Assert.True(linker.MarkdownBody.Contains("```\n[[Old Name]]\n```"), "Fenced code block must remain untouched");

        var edges = WikiLinkParser.BuildGraphEdges(new[] { target, linker }, includeSharedTagEdges: false);
        Assert.Equal(1, edges.Count);
        Assert.Equal("note-2", edges[0].SourceId);
        Assert.Equal("note-1", edges[0].TargetId);
    }
}
