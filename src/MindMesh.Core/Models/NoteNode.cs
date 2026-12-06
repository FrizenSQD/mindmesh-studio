using System.Text.RegularExpressions;

namespace MindMesh.Core.Models;

/// <summary>
/// Represents a single local-first Markdown note node in the MindMesh knowledge graph.
/// </summary>
public sealed class NoteNode
{
    public const string DefaultColorHex = "#6EA8FE";

    private static readonly Regex HexColorPattern = new("^#[0-9A-Fa-f]{6}$", RegexOptions.Compiled);

    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];

    public string Slug { get; set; } = string.Empty;

    public string Title { get; set; } = "Untitled Note";

    public string MarkdownBody { get; set; } = string.Empty;

    public List<string> Tags { get; set; } = [];

    public string ColorHex { get; set; } = DefaultColorHex;

    public double X { get; set; }

    public double Y { get; set; }

    public double Vx { get; set; }

    public double Vy { get; set; }

    public bool Pinned { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public double FocusMinutesLogged { get; set; }

    public bool HasExplicitPosition { get; set; }

    public void NormalizeTags()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var normalized = new List<string>(Tags.Count);

        foreach (var raw in Tags)
        {
            var tag = NormalizeSingleTag(raw);
            if (!string.IsNullOrEmpty(tag) && seen.Add(tag))
            {
                normalized.Add(tag);
            }
        }

        Tags = normalized;
    }

    public static string NormalizeSingleTag(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        var trimmed = raw.Trim().TrimStart('#').Trim();
        if (trimmed.Length == 0)
        {
            return string.Empty;
        }

        var chars = new char[trimmed.Length];
        var len = 0;
        foreach (var ch in trimmed)
        {
            if (char.IsLetterOrDigit(ch) || ch is '-' or '_' or '/')
            {
                chars[len++] = char.ToLowerInvariant(ch);
            }
            else if (char.IsWhiteSpace(ch))
            {
                chars[len++] = '-';
            }
        }

        return new string(chars, 0, len).Trim('-');
    }

    public static string NormalizeHexColor(string? hex)
    {
        if (!string.IsNullOrWhiteSpace(hex))
        {
            var trimmed = hex.Trim();
            if (!trimmed.StartsWith('#'))
            {
                trimmed = "#" + trimmed;
            }

            if (HexColorPattern.IsMatch(trimmed))
            {
                return trimmed.ToUpperInvariant();
            }
        }

        return DefaultColorHex;
    }

    public NoteNode Clone()
    {
        return new NoteNode
        {
            Id = Id,
            Slug = Slug,
            Title = Title,
            MarkdownBody = MarkdownBody,
            Tags = [.. Tags],
            ColorHex = ColorHex,
            X = X,
            Y = Y,
            Vx = Vx,
            Vy = Vy,
            Pinned = Pinned,
            CreatedAt = CreatedAt,
            UpdatedAt = UpdatedAt,
            FocusMinutesLogged = FocusMinutesLogged,
            HasExplicitPosition = HasExplicitPosition
        };
    }

    public override string ToString() => $"{Title} ({Slug})";
}
