using System.Globalization;
using System.Text;
using MindMesh.Core.Models;
using MindMesh.Core.Parsing;

namespace MindMesh.Core.Storage;

/// <summary>
/// Serializes and parses human-readable Markdown notes with YAML frontmatter.
/// </summary>
public static class FrontmatterSerializer
{
    public static string Serialize(NoteNode note)
    {
        ArgumentNullException.ThrowIfNull(note);
        note.NormalizeTags();
        note.ColorHex = NoteNode.NormalizeHexColor(note.ColorHex);
        if (string.IsNullOrWhiteSpace(note.Slug))
        {
            note.Slug = SlugHelper.ToSlug(note.Title);
        }

        var sb = new StringBuilder();
        sb.AppendLine("---");
        sb.Append("id: ").AppendLine(EscapeYamlString(note.Id));
        sb.Append("title: ").AppendLine(EscapeYamlString(note.Title));
        sb.Append("tags: [").Append(string.Join(", ", note.Tags)).AppendLine("]");
        sb.Append("color: ").AppendLine(EscapeYamlString(note.ColorHex));
        sb.Append("created: ").AppendLine(note.CreatedAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
        sb.Append("updated: ").AppendLine(note.UpdatedAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
        sb.Append("focus_minutes: ").AppendLine(note.FocusMinutesLogged.ToString("0.##", CultureInfo.InvariantCulture));
        sb.AppendLine("---");
        sb.AppendLine();

        var normalizedBody = (note.MarkdownBody ?? string.Empty).Replace("\r\n", "\n").TrimEnd('\n');
        if (normalizedBody.Length > 0)
        {
            sb.Append(normalizedBody);
            sb.Append('\n');
        }

        return sb.ToString().Replace("\r\n", "\n");
    }

    public static NoteNode Parse(string markdownContent, string? fallbackFileNameWithoutExt = null)
    {
        var content = (markdownContent ?? string.Empty)
            .TrimStart('\uFEFF')
            .Replace("\r\n", "\n");

        var metadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var listTags = new List<string>();
        var body = content;

        if (content.StartsWith("---\n", StringComparison.Ordinal))
        {
            var closingIndex = content.IndexOf("\n---\n", 4, StringComparison.Ordinal);
            var endOfFileClosing = false;
            if (closingIndex < 0 && content.EndsWith("\n---", StringComparison.Ordinal))
            {
                closingIndex = content.Length - 4;
                endOfFileClosing = true;
            }

            if (closingIndex >= 0)
            {
                var frontmatterBlock = content[4..closingIndex];
                ParseFrontmatterBlock(frontmatterBlock, metadata, listTags);

                body = endOfFileClosing
                    ? string.Empty
                    : content[(closingIndex + 5)..].TrimStart('\n');
            }
        }

        var title = metadata.TryGetValue("title", out var rawTitle) && !string.IsNullOrWhiteSpace(rawTitle)
            ? UnescapeYamlString(rawTitle)
            : ExtractFallbackTitle(body, fallbackFileNameWithoutExt);

        var slug = !string.IsNullOrWhiteSpace(fallbackFileNameWithoutExt)
            ? SlugHelper.ToSlug(fallbackFileNameWithoutExt)
            : SlugHelper.ToSlug(title);

        var id = metadata.TryGetValue("id", out var rawId) && !string.IsNullOrWhiteSpace(rawId)
            ? UnescapeYamlString(rawId)
            : $"note-{slug}";

        var tags = new List<string>();
        if (metadata.TryGetValue("tags", out var rawTags) && !string.IsNullOrWhiteSpace(rawTags))
        {
            var cleaned = rawTags.Trim();
            if (cleaned.StartsWith('[') && cleaned.EndsWith(']'))
            {
                cleaned = cleaned[1..^1];
            }

            foreach (var part in cleaned.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                tags.Add(UnescapeYamlString(part.Trim()));
            }
        }

        tags.AddRange(listTags);

        if (tags.Count == 0)
        {
            tags.AddRange(WikiLinkParser.ExtractInlineTags(body));
        }

        var color = metadata.TryGetValue("color", out var rawColor)
            ? NoteNode.NormalizeHexColor(UnescapeYamlString(rawColor))
            : NoteNode.DefaultColorHex;

        var now = DateTimeOffset.UtcNow;
        var created = metadata.TryGetValue("created", out var rawCreated) &&
                      DateTimeOffset.TryParse(UnescapeYamlString(rawCreated), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsedCreated)
            ? parsedCreated
            : now;

        var updated = metadata.TryGetValue("updated", out var rawUpdated) &&
                      DateTimeOffset.TryParse(UnescapeYamlString(rawUpdated), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsedUpdated)
            ? parsedUpdated
            : created;

        var focusMinutes = metadata.TryGetValue("focus_minutes", out var rawFocus) &&
                           double.TryParse(UnescapeYamlString(rawFocus), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedFocus) &&
                           double.IsFinite(parsedFocus) && parsedFocus >= 0
            ? parsedFocus
            : 0.0;

        var node = new NoteNode
        {
            Id = id,
            Slug = SlugHelper.ToSlug(title),
            Title = title,
            MarkdownBody = body.TrimEnd('\n'),
            Tags = tags,
            ColorHex = color,
            CreatedAt = created,
            UpdatedAt = updated,
            FocusMinutesLogged = focusMinutes
        };
        node.NormalizeTags();
        return node;
    }

    private static void ParseFrontmatterBlock(
        string block,
        Dictionary<string, string> metadata,
        List<string> listTags)
    {
        var lines = block.Split('\n');
        var inTagList = false;

        foreach (var rawLine in lines)
        {
            var line = rawLine.TrimEnd();
            if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith('#'))
            {
                continue;
            }

            if (inTagList && line.TrimStart().StartsWith("- ", StringComparison.Ordinal))
            {
                var tagItem = line.TrimStart()[2..].Trim();
                if (!string.IsNullOrEmpty(tagItem))
                {
                    listTags.Add(UnescapeYamlString(tagItem));
                }
                continue;
            }

            inTagList = false;
            var colonIdx = line.IndexOf(':');
            if (colonIdx <= 0)
            {
                continue;
            }

            var key = line[..colonIdx].Trim();
            var val = line[(colonIdx + 1)..].Trim();

            if (string.Equals(key, "tags", StringComparison.OrdinalIgnoreCase) && val.Length == 0)
            {
                inTagList = true;
                continue;
            }

            metadata[key] = val;
        }
    }

    private static string ExtractFallbackTitle(string body, string? fallbackFileName)
    {
        foreach (var rawLine in body.Split('\n'))
        {
            var trimmed = rawLine.Trim();
            if (trimmed.StartsWith("# ", StringComparison.Ordinal) && trimmed.Length > 2)
            {
                return trimmed[2..].Trim();
            }
        }

        if (!string.IsNullOrWhiteSpace(fallbackFileName))
        {
            return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(
                fallbackFileName.Replace('-', ' ').Replace('_', ' '));
        }

        return "Untitled Note";
    }

    private static string EscapeYamlString(string value)
    {
        var escaped = (value ?? string.Empty)
            .Replace("\\", "\\\\")
            .Replace("\"", "\\\"")
            .Replace("\r", string.Empty)
            .Replace("\n", " ");
        return $"\"{escaped}\"";
    }

    private static string UnescapeYamlString(string value)
    {
        var trimmed = value.Trim();
        if (trimmed.Length >= 2 &&
            ((trimmed.StartsWith('"') && trimmed.EndsWith('"')) ||
             (trimmed.StartsWith('\'') && trimmed.EndsWith('\''))))
        {
            trimmed = trimmed[1..^1];
        }

        return trimmed
            .Replace("\\\"", "\"")
            .Replace("\\\\", "\\");
    }
}
