using System.Globalization;

namespace REModManager.Core.Mods;

public enum IniValueKind
{
    Boolean,
    Number,
    Text,
}

public sealed record IniEntry(int LineIndex, string Section, string Key, IniValueKind Kind, string Value);

/// <summary>Parses and updates boolean, numeric and text entries in .ini files while preserving formatting and comments.</summary>
public static class IniDocument
{
    public static IReadOnlyList<IniEntry> ParseEntries(string content)
    {
        var lines = SplitLines(content, out _);
        var result = new List<IniEntry>();
        var section = string.Empty;

        for (var i = 0; i < lines.Count; i++)
        {
            if (TryReadSection(lines[i], out var nextSection))
            {
                section = nextSection;
                continue;
            }

            if (TryParseEntryLine(lines[i], out var parsed))
                result.Add(new IniEntry(i, section, parsed.Key, parsed.Kind, parsed.Value));
        }

        return result;
    }

    public static bool IsValidNumber(string value)
    {
        var trimmed = value.Trim();
        if (trimmed.Length == 0) return false;
        if (long.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out _)) return true;
        return double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
            && double.IsFinite(parsed);
    }

    public static string ApplyChanges(string content, IReadOnlyDictionary<int, string> changes)
    {
        if (changes.Count == 0) return content;

        var lines = SplitLines(content, out var lineEnding);
        foreach (var (lineIndex, rawNewValue) in changes)
        {
            if (lineIndex < 0 || lineIndex >= lines.Count) continue;
            if (!TryParseEntryLine(lines[lineIndex], out var parsed)) continue;

            var line = lines[lineIndex];
            string replacement;
            if (parsed.Kind == IniValueKind.Boolean)
            {
                if (!bool.TryParse(rawNewValue.Trim(), out var newBool)) continue;
                var currentBool = parsed.Value.Equals("true", StringComparison.OrdinalIgnoreCase);
                if (currentBool == newBool) continue;
                replacement = FormatBoolean(parsed.Value, newBool);
            }
            else if (parsed.Kind == IniValueKind.Number)
            {
                var trimmed = rawNewValue.Trim();
                if (!IsValidNumber(trimmed) || string.Equals(parsed.Value, trimmed, StringComparison.Ordinal)) continue;
                replacement = trimmed;
            }
            else
            {
                var sanitized = rawNewValue.Replace("\r", string.Empty, StringComparison.Ordinal)
                    .Replace("\n", string.Empty, StringComparison.Ordinal);
                if (string.Equals(parsed.Value, sanitized, StringComparison.Ordinal)) continue;
                replacement = sanitized;
            }

            if (parsed.ValueLength == 0 && parsed.HasTrailingComment)
                replacement += " ";

            lines[lineIndex] = string.Concat(
                line.AsSpan(0, parsed.ValueStart),
                replacement,
                line.AsSpan(parsed.ValueStart + parsed.ValueLength));
        }

        return string.Join(lineEnding, lines);
    }

    private static List<string> SplitLines(string content, out string lineEnding)
    {
        lineEnding = content.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        return [.. content.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n')];
    }

    private static bool TryReadSection(string line, out string section)
    {
        section = string.Empty;
        var trimmed = line.Trim();
        if (trimmed.Length < 2 || trimmed[0] != '[') return false;
        var close = trimmed.IndexOf(']');
        if (close <= 1) return false;
        var after = trimmed[(close + 1)..].TrimStart();
        if (after.Length > 0 && after[0] is not (';' or '#')) return false;
        section = trimmed[1..close].Trim();
        return true;
    }

    private static bool TryParseEntryLine(string line, out ParsedEntry parsed)
    {
        parsed = default;

        var trimmedStart = line.AsSpan().TrimStart();
        if (trimmedStart.Length == 0 || trimmedStart[0] is ';' or '#' or '[') return false;

        var equals = line.IndexOf('=');
        if (equals <= 0) return false;
        var key = line[..equals].Trim();
        if (key.Length == 0) return false;

        var start = equals + 1;
        while (start < line.Length && char.IsWhiteSpace(line[start])) start++;

        var rest = line[start..];
        var commentIndex = FindCommentStart(rest);
        var valueSlice = (commentIndex >= 0 ? rest[..commentIndex] : rest).TrimEnd();
        var kind = ClassifyValue(valueSlice);

        parsed = new ParsedEntry(key, kind, valueSlice, start, valueSlice.Length, commentIndex >= 0);
        return true;
    }

    private static int FindCommentStart(string text)
    {
        if (text.Length == 0) return -1;
        if (text[0] is '"' or '\'')
        {
            var quote = text[0];
            var escaped = false;
            for (var i = 1; i < text.Length; i++)
            {
                if (escaped)
                {
                    escaped = false;
                    continue;
                }

                if (text[i] == '\\')
                {
                    escaped = true;
                    continue;
                }

                if (text[i] == quote)
                {
                    var afterQuote = text[(i + 1)..];
                    var comment = afterQuote.IndexOfAny([';', '#']);
                    return comment >= 0 ? i + 1 + comment : -1;
                }
            }

            return -1;
        }

        return text.IndexOfAny([';', '#']);
    }

    private static IniValueKind ClassifyValue(string value)
    {
        if (value.Equals("true", StringComparison.OrdinalIgnoreCase)
            || value.Equals("false", StringComparison.OrdinalIgnoreCase))
            return IniValueKind.Boolean;

        if (IsValidNumber(value))
            return IniValueKind.Number;

        return IniValueKind.Text;
    }

    private static string FormatBoolean(string originalToken, bool newValue)
    {
        if (originalToken.All(char.IsUpper)) return newValue ? "TRUE" : "FALSE";
        if (char.IsUpper(originalToken[0])) return newValue ? "True" : "False";
        return newValue ? "true" : "false";
    }

    private readonly record struct ParsedEntry(
        string Key,
        IniValueKind Kind,
        string Value,
        int ValueStart,
        int ValueLength,
        bool HasTrailingComment);
}
