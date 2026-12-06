using MindMesh.Core.Models;
using MindMesh.Core.Parsing;
using MindMesh.Core.Storage;

namespace MindMesh.Tests;

internal static class WorkspaceRepositoryTests
{
    public static IEnumerable<TestCase> GetTests() =>
    [
        new("WorkspaceRepository", nameof(FrontmatterSerializer_RoundtripsMetadataQuotesTagsAndBody), FrontmatterSerializer_RoundtripsMetadataQuotesTagsAndBody),
        new("WorkspaceRepository", nameof(FrontmatterSerializer_ParsesYamlBlockTagListAndFallbackHeading), FrontmatterSerializer_ParsesYamlBlockTagListAndFallbackHeading),
        new("WorkspaceRepository", nameof(EnsureInitialized_SeedsStarter8NoteMeshOnce), EnsureInitialized_SeedsStarter8NoteMeshOnce),
        new("WorkspaceRepository", nameof(LoadWorkspace_RestoresNotesLayoutPinnedAndFocusHistory), LoadWorkspace_RestoresNotesLayoutPinnedAndFocusHistory),
        new("WorkspaceRepository", nameof(SaveNote_HandlesRenameAndSlugCollision), SaveNote_HandlesRenameAndSlugCollision),
        new("WorkspaceRepository", nameof(DeleteNote_RemovesMarkdownFileFromDisk), DeleteNote_RemovesMarkdownFileFromDisk),
        new("WorkspaceRepository", nameof(DemoWorkspaceSeeder_ProducesConnectedFiniteStarterGraph), DemoWorkspaceSeeder_ProducesConnectedFiniteStarterGraph)
    ];

    private static void FrontmatterSerializer_RoundtripsMetadataQuotesTagsAndBody()
    {
        var original = new NoteNode
        {
            Id = "note-rt-01",
            Title = "Notes on \"Local-First\" Architecture",
            Tags = ["Architecture", "#PKM", "pkm", "Deep Work"],
            ColorHex = "5ad8a6",
            CreatedAt = new DateTimeOffset(2026, 5, 1, 9, 30, 0, TimeSpan.Zero),
            UpdatedAt = new DateTimeOffset(2026, 5, 2, 14, 15, 0, TimeSpan.Zero),
            FocusMinutesLogged = 72.5,
            MarkdownBody = "# Heading\n\nConnect to [[MindMesh Studio Hub]]."
        };

        var serialized = FrontmatterSerializer.Serialize(original);
        var parsed = FrontmatterSerializer.Parse(serialized, "fallback-name");

        Assert.Equal(original.Id, parsed.Id);
        Assert.Equal(original.Title, parsed.Title);
        Assert.Equal("#5AD8A6", parsed.ColorHex);
        Assert.Equal(3, parsed.Tags.Count);
        Assert.Equal("architecture", parsed.Tags[0]);
        Assert.Equal("pkm", parsed.Tags[1]);
        Assert.Equal("deep-work", parsed.Tags[2]);
        Assert.Equal(original.CreatedAt, parsed.CreatedAt);
        Assert.Equal(original.UpdatedAt, parsed.UpdatedAt);
        Assert.Close(72.5, parsed.FocusMinutesLogged);
        Assert.Equal(original.MarkdownBody, parsed.MarkdownBody);
    }

    private static void FrontmatterSerializer_ParsesYamlBlockTagListAndFallbackHeading()
    {
        const string yamlBlockList = """
            ---
            id: custom-id
            tags:
              - Systems
              - "Mental Models"
            color: "#F5B971"
            ---

            # Extracted Heading Title

            Body text with [[Target]].
            """;

        var parsed = FrontmatterSerializer.Parse(yamlBlockList, "file-slug");
        Assert.Equal("custom-id", parsed.Id);
        Assert.Equal("Extracted Heading Title", parsed.Title);
        Assert.Equal("#F5B971", parsed.ColorHex);
        Assert.Equal(2, parsed.Tags.Count);
        Assert.Equal("systems", parsed.Tags[0]);
        Assert.Equal("mental-models", parsed.Tags[1]);

        const string plainMarkdown = "Plain paragraph without frontmatter or H1 #solo-tag";
        var plainParsed = FrontmatterSerializer.Parse(plainMarkdown, "my-scratch-note");
        Assert.Equal("My Scratch Note", plainParsed.Title);
        Assert.Equal(1, plainParsed.Tags.Count);
        Assert.Equal("solo-tag", plainParsed.Tags[0]);
    }

    private static void EnsureInitialized_SeedsStarter8NoteMeshOnce()
    {
        WithTempDirectory(dir =>
        {
            var repo = new WorkspaceRepository(dir);

            var seededFirst = repo.EnsureInitialized(seedIfEmpty: true);
            Assert.True(seededFirst);
            Assert.True(File.Exists(repo.LayoutFilePath));
            Assert.True(File.Exists(repo.FocusLogFilePath));

            var mdFiles = Directory.GetFiles(dir, "*.md");
            Assert.Equal(8, mdFiles.Length);

            var seededSecond = repo.EnsureInitialized(seedIfEmpty: true);
            Assert.False(seededSecond);
        });
    }

    private static void LoadWorkspace_RestoresNotesLayoutPinnedAndFocusHistory()
    {
        WithTempDirectory(dir =>
        {
            var writer = new WorkspaceRepository(dir);
            writer.EnsureInitialized(seedIfEmpty: false);

            var noteA = new NoteNode
            {
                Id = "n-a",
                Title = "Alpha",
                Tags = ["core"],
                ColorHex = "#6EA8FE",
                X = 142.75,
                Y = -88.25,
                Pinned = true,
                FocusMinutesLogged = 45,
                MarkdownBody = "Links to [[Beta]]."
            };
            var noteB = new NoteNode
            {
                Id = "n-b",
                Title = "Beta",
                Tags = ["core"],
                ColorHex = "#5AD8A6",
                X = -210.5,
                Y = 64.0,
                Pinned = false,
                MarkdownBody = "Referenced by [[Alpha]]."
            };

            writer.SaveNote(noteA);
            writer.SaveNote(noteB);
            writer.SaveLayout([noteA, noteB]);
            writer.SaveFocusSessions(
            [
                new FocusSession
                {
                    Id = "s-1",
                    NoteId = "n-a",
                    NoteTitle = "Alpha",
                    StartedAt = new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero),
                    CompletedAt = new DateTimeOffset(2026, 6, 1, 9, 45, 0, TimeSpan.Zero),
                    PlannedMinutes = 45,
                    CompletedMinutes = 45,
                    WasCompletedFully = true,
                    ReflectionNote = "Deep focus block"
                }
            ]);

            var reader = new WorkspaceRepository(dir);
            var loaded = reader.LoadWorkspace();

            Assert.Equal(2, loaded.Notes.Count);
            Assert.Equal(1, loaded.Sessions.Count);

            var loadedA = loaded.Notes.Single(n => n.Id == "n-a");
            Assert.Close(142.75, loadedA.X, 1e-2);
            Assert.Close(-88.25, loadedA.Y, 1e-2);
            Assert.True(loadedA.Pinned);
            Assert.True(loadedA.HasExplicitPosition);
            Assert.Equal("Deep focus block", loaded.Sessions[0].ReflectionNote);
        });
    }

    private static void SaveNote_HandlesRenameAndSlugCollision()
    {
        WithTempDirectory(dir =>
        {
            var repo = new WorkspaceRepository(dir);
            var note1 = new NoteNode { Id = "id-first123", Title = "Draft Title", MarkdownBody = "v1" };
            var oldPath = repo.SaveNote(note1);
            Assert.True(File.Exists(oldPath));

            note1.Title = "Renamed Title";
            var renamedPath = repo.SaveNote(note1);
            Assert.True(File.Exists(renamedPath));
            Assert.False(File.Exists(oldPath), "Old file should be removed after title rename.");
            Assert.Equal("renamed-title.md", Path.GetFileName(renamedPath));

            // Second distinct note with identical title gets a unique suffixed filename.
            var note2 = new NoteNode { Id = "id-second99", Title = "Renamed Title", MarkdownBody = "v2" };
            var collisionPath = repo.SaveNote(note2);
            Assert.NotEqual(renamedPath, collisionPath);
            Assert.True(File.Exists(renamedPath));
            Assert.True(File.Exists(collisionPath));
        });
    }

    private static void DeleteNote_RemovesMarkdownFileFromDisk()
    {
        WithTempDirectory(dir =>
        {
            var repo = new WorkspaceRepository(dir);
            var note = new NoteNode { Id = "del-1", Title = "Ephemeral Idea", MarkdownBody = "Temp" };
            var path = repo.SaveNote(note);
            Assert.True(File.Exists(path));

            var deleted = repo.DeleteNote(note);
            Assert.True(deleted);
            Assert.False(File.Exists(path));
            Assert.False(repo.DeleteNote(note));
        });
    }

    private static void DemoWorkspaceSeeder_ProducesConnectedFiniteStarterGraph()
    {
        var refTime = new DateTimeOffset(2026, 6, 15, 18, 0, 0, TimeSpan.Zero);
        var (notes, sessions) = DemoWorkspaceSeeder.CreateStarterKnowledgeMesh(refTime);

        Assert.Equal(8, notes.Count);
        Assert.Equal(3, sessions.Count);
        Assert.True(notes.All(n => double.IsFinite(n.X) && double.IsFinite(n.Y)));

        var edges = WikiLinkParser.BuildGraphEdges(notes, includeSharedTagEdges: true);
        var metrics = WikiLinkParser.ComputeMetrics(notes, edges);

        Assert.Equal(8, metrics.NodeCount);
        Assert.True(metrics.WikiEdgeCount >= 14, $"Expected rich starter graph edges, got {metrics.WikiEdgeCount}.");
        Assert.Equal(0, metrics.OrphanCount);

        // Code-block link in Local-First Software must be ignored as unresolved target.
        var localFirst = notes.Single(n => n.Id == "note-local-first");
        var unresolved = WikiLinkParser.GetUnresolvedTargetsForNote(localFirst, notes);
        Assert.Equal(0, unresolved.Count);

        var path = WikiLinkParser.FindShortestPath("note-physics", "note-ritual", notes, edges);
        Assert.True(path.Count >= 2);
        Assert.Equal("note-physics", path[0]);
        Assert.Equal("note-ritual", path[^1]);
    }

    private static void WithTempDirectory(Action<string> action)
    {
        var path = Path.Combine(Path.GetTempPath(), $"mindmesh-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        try
        {
            action(path);
        }
        finally
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
    }
}
