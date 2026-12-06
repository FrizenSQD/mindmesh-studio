using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using MindMesh.Core.Models;
using MindMesh.Core.Parsing;

namespace MindMesh.Core.Storage;

public sealed record WorkspaceData(
    List<NoteNode> Notes,
    List<FocusSession> Sessions);

/// <summary>
/// 100% local-first workspace persistence storing notes as standard Markdown (.md) files
/// with YAML frontmatter alongside .mindmesh/layout.json and .mindmesh/focus-log.json.
/// </summary>
public sealed class WorkspaceRepository
{
    private const string MetaFolderName = ".mindmesh";
    private const string LayoutFileName = "layout.json";
    private const string FocusLogFileName = "focus-log.json";

    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly Dictionary<string, string> _fileByNoteId = new(StringComparer.Ordinal);

    public WorkspaceRepository(string workspaceDirectory)
    {
        if (string.IsNullOrWhiteSpace(workspaceDirectory))
        {
            throw new ArgumentException("Workspace directory must not be empty.", nameof(workspaceDirectory));
        }

        WorkspaceDirectory = Path.GetFullPath(workspaceDirectory);
        MetadataDirectory = Path.Combine(WorkspaceDirectory, MetaFolderName);
        LayoutFilePath = Path.Combine(MetadataDirectory, LayoutFileName);
        FocusLogFilePath = Path.Combine(MetadataDirectory, FocusLogFileName);
    }

    public string WorkspaceDirectory { get; }

    public string MetadataDirectory { get; }

    public string LayoutFilePath { get; }

    public string FocusLogFilePath { get; }

    public string WorkspaceName => Path.GetFileName(WorkspaceDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

    public static string GetDefaultWorkspacePath()
    {
        var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (string.IsNullOrWhiteSpace(docs))
        {
            docs = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        }

        return Path.Combine(docs, "MindMeshStudio", "Workspace");
    }

    /// <summary>
    /// Ensures the workspace folders exist and optionally seeds the 8-note starter knowledge mesh
    /// when the directory contains no Markdown files yet.
    /// </summary>
    public bool EnsureInitialized(bool seedIfEmpty = true)
    {
        Directory.CreateDirectory(WorkspaceDirectory);
        Directory.CreateDirectory(MetadataDirectory);

        var existingMarkdownFiles = Directory.GetFiles(WorkspaceDirectory, "*.md", SearchOption.TopDirectoryOnly);
        if (existingMarkdownFiles.Length > 0 || !seedIfEmpty)
        {
            return false;
        }

        var (starterNotes, starterSessions) = DemoWorkspaceSeeder.CreateStarterKnowledgeMesh();
        foreach (var note in starterNotes)
        {
            SaveNote(note);
        }

        SaveLayout(starterNotes);
        SaveFocusSessions(starterSessions);
        return true;
    }

    /// <summary>
    /// Loads all Markdown notes, restores saved graph layout coordinates, and loads focus sprint logs.
    /// </summary>
    public WorkspaceData LoadWorkspace()
    {
        Directory.CreateDirectory(WorkspaceDirectory);
        Directory.CreateDirectory(MetadataDirectory);

        _fileByNoteId.Clear();

        var layoutMap = LoadLayoutMap();
        var notes = new List<NoteNode>();
        var seenIds = new HashSet<string>(StringComparer.Ordinal);

        var mdFiles = Directory.GetFiles(WorkspaceDirectory, "*.md", SearchOption.TopDirectoryOnly)
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase);

        foreach (var filePath in mdFiles)
        {
            var raw = File.ReadAllText(filePath, Encoding.UTF8);
            var fileBase = Path.GetFileNameWithoutExtension(filePath);
            var note = FrontmatterSerializer.Parse(raw, fileBase);

            if (!seenIds.Add(note.Id))
            {
                note.Id = $"{note.Id}-{Guid.NewGuid().ToString("N")[..6]}";
                seenIds.Add(note.Id);
            }

            if (layoutMap.TryGetValue(note.Id, out var savedPos) &&
                double.IsFinite(savedPos.X) && double.IsFinite(savedPos.Y))
            {
                note.X = savedPos.X;
                note.Y = savedPos.Y;
                note.Pinned = savedPos.Pinned;
                note.HasExplicitPosition = true;
            }

            _fileByNoteId[note.Id] = filePath;
            notes.Add(note);
        }

        var sessions = LoadFocusSessions();
        return new WorkspaceData(notes, sessions);
    }

    /// <summary>
    /// Saves a note to disk as a Markdown file with YAML frontmatter. Handles slug renames cleanly.
    /// </summary>
    public string SaveNote(NoteNode note)
    {
        ArgumentNullException.ThrowIfNull(note);
        Directory.CreateDirectory(WorkspaceDirectory);

        note.Slug = SlugHelper.ToSlug(note.Title);
        note.NormalizeTags();
        note.ColorHex = NoteNode.NormalizeHexColor(note.ColorHex);

        var targetPath = ResolveUniqueFilePath(note);
        var serialized = FrontmatterSerializer.Serialize(note);

        if (_fileByNoteId.TryGetValue(note.Id, out var previousPath) &&
            !string.Equals(previousPath, targetPath, StringComparison.OrdinalIgnoreCase) &&
            File.Exists(previousPath))
        {
            File.WriteAllText(targetPath, serialized, Utf8NoBom);
            File.Delete(previousPath);
        }
        else
        {
            File.WriteAllText(targetPath, serialized, Utf8NoBom);
        }

        _fileByNoteId[note.Id] = targetPath;
        return targetPath;
    }

    /// <summary>
    /// Deletes a note's Markdown file from the workspace directory.
    /// </summary>
    public bool DeleteNote(NoteNode note)
    {
        ArgumentNullException.ThrowIfNull(note);

        string? filePath = null;
        if (_fileByNoteId.TryGetValue(note.Id, out var mappedPath))
        {
            filePath = mappedPath;
            _fileByNoteId.Remove(note.Id);
        }
        else
        {
            var candidate = Path.Combine(WorkspaceDirectory, $"{SlugHelper.ToSlug(note.Title)}.md");
            if (File.Exists(candidate))
            {
                filePath = candidate;
            }
        }

        if (filePath is not null && File.Exists(filePath))
        {
            File.Delete(filePath);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Persists node positions and pinned anchors to .mindmesh/layout.json.
    /// </summary>
    public void SaveLayout(IEnumerable<NoteNode> notes)
    {
        Directory.CreateDirectory(MetadataDirectory);

        var doc = new LayoutDocument
        {
            UpdatedAt = DateTimeOffset.UtcNow,
            Nodes = []
        };

        foreach (var note in notes)
        {
            if (!double.IsFinite(note.X) || !double.IsFinite(note.Y))
            {
                continue;
            }

            doc.Nodes[note.Id] = new NodeLayoutEntry
            {
                X = Math.Round(note.X, 2),
                Y = Math.Round(note.Y, 2),
                Pinned = note.Pinned
            };
        }

        var json = JsonSerializer.Serialize(doc, JsonOptions);
        File.WriteAllText(LayoutFilePath, json, Utf8NoBom);
    }

    /// <summary>
    /// Persists focus sprint session logs to .mindmesh/focus-log.json.
    /// </summary>
    public void SaveFocusSessions(IEnumerable<FocusSession> sessions)
    {
        Directory.CreateDirectory(MetadataDirectory);
        var list = sessions.ToList();
        var json = JsonSerializer.Serialize(list, JsonOptions);
        File.WriteAllText(FocusLogFilePath, json, Utf8NoBom);
    }

    /// <summary>
    /// Loads focus sprint session history from .mindmesh/focus-log.json.
    /// </summary>
    public List<FocusSession> LoadFocusSessions()
    {
        if (!File.Exists(FocusLogFilePath))
        {
            return [];
        }

        try
        {
            var json = File.ReadAllText(FocusLogFilePath, Encoding.UTF8);
            return JsonSerializer.Deserialize<List<FocusSession>>(json, JsonOptions) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    public string? GetNoteFilePath(string noteId)
    {
        return _fileByNoteId.TryGetValue(noteId, out var path) ? path : null;
    }

    private Dictionary<string, NodeLayoutEntry> LoadLayoutMap()
    {
        if (!File.Exists(LayoutFilePath))
        {
            return new Dictionary<string, NodeLayoutEntry>(StringComparer.Ordinal);
        }

        try
        {
            var json = File.ReadAllText(LayoutFilePath, Encoding.UTF8);
            var doc = JsonSerializer.Deserialize<LayoutDocument>(json, JsonOptions);
            return doc?.Nodes is not null
                ? new Dictionary<string, NodeLayoutEntry>(doc.Nodes, StringComparer.Ordinal)
                : new Dictionary<string, NodeLayoutEntry>(StringComparer.Ordinal);
        }
        catch (JsonException)
        {
            return new Dictionary<string, NodeLayoutEntry>(StringComparer.Ordinal);
        }
    }

    private string ResolveUniqueFilePath(NoteNode note)
    {
        var baseSlug = string.IsNullOrWhiteSpace(note.Slug) ? SlugHelper.ToSlug(note.Title) : note.Slug;
        var candidate = Path.Combine(WorkspaceDirectory, $"{baseSlug}.md");

        if (_fileByNoteId.TryGetValue(note.Id, out var existingForThisNote) &&
            string.Equals(existingForThisNote, candidate, StringComparison.OrdinalIgnoreCase))
        {
            return candidate;
        }

        var claimedByOther = _fileByNoteId.Any(kvp =>
            !string.Equals(kvp.Key, note.Id, StringComparison.Ordinal) &&
            string.Equals(kvp.Value, candidate, StringComparison.OrdinalIgnoreCase));

        if (!claimedByOther && !File.Exists(candidate))
        {
            return candidate;
        }

        if (!claimedByOther && File.Exists(candidate))
        {
            // Check if the file on disk actually belongs to this note ID
            var parsed = FrontmatterSerializer.Parse(File.ReadAllText(candidate, Encoding.UTF8), baseSlug);
            if (string.Equals(parsed.Id, note.Id, StringComparison.Ordinal))
            {
                return candidate;
            }
        }

        var safeSuffix = SlugHelper.ToSlug(note.Id);
        if (safeSuffix.Length > 8)
        {
            safeSuffix = safeSuffix[^8..];
        }

        return Path.Combine(WorkspaceDirectory, $"{baseSlug}-{safeSuffix}.md");
    }

    private sealed class LayoutDocument
    {
        public DateTimeOffset UpdatedAt { get; set; }

        public Dictionary<string, NodeLayoutEntry> Nodes { get; set; } = [];
    }

    private sealed class NodeLayoutEntry
    {
        public double X { get; set; }

        public double Y { get; set; }

        public bool Pinned { get; set; }
    }
}
