using System.Globalization;
using System.Text;

namespace MindMesh.Core.Parsing;

/// <summary>
/// Converts human-readable note titles into deterministic filesystem-safe slugs.
/// </summary>
public static class SlugHelper
{
    public static string ToSlug(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return "untitled-note";
        }

        var normalized = input.Trim().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);
        var lastWasDash = false;

        foreach (var ch in normalized)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (category == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsLetterOrDigit(ch))
            {
                sb.Append(char.ToLowerInvariant(ch));
                lastWasDash = false;
            }
            else if (ch is ' ' or '-' or '_' or '/' or '.' or '&' or '+')
            {
                if (sb.Length > 0 && !lastWasDash)
                {
                    sb.Append('-');
                    lastWasDash = true;
                }
            }
        }

        var result = sb.ToString().Trim('-');
        return result.Length == 0 ? "untitled-note" : result;
    }
}
