using System.Text;

namespace REModManager.Core.Mods;

public sealed record IniBooleanEntry(int LineIndex, string Section, string Key, bool Value);

/// <summary>Parses and updates strict boolean (true/false) entries in .ini files while preserving all formatting and comments.</summary>
public static class IniBooleanDocument
{
    public static IReadOnlyList<IniBooleanEntry> ParseBooleans(string content)
    {
        var lines = SplitLines(content, out _);
        var result = new List<IniBooleanEntry>();
        var section = string.Empty;

        for (var i = 0; i < lines.Count; i++)
        {
            if (TryReadSection(lines[i], out var nextSection))
            {
                section = nextSection;
                continue;
            }

            if (TryParseBooleanLine(lines[i], out var key, out var value, out _, out _, out _))
                result.Add(new IniBooleanEntry(i, section, key, value));
        }

        return result;
    }

    public static string ApplyBooleanChanges(string content, IReadOnlyDictionary<int, bool> changes)
    {
        if (changes.Count == 0) return content;

        var lines = SplitLines(content, out var lineEnding);
        foreach (var (lineIndex, newValue) in changes)
        {
            if (lineIndex < 0 || lineIndex >= lines.Count) continue;
            if (!TryParseBooleanLine(lines[lineIndex], out _, out var currentValue, out var valueStart, out var valueLength, out _))
                continue;
            if (currentValue == newValue) continue;

            var line = lines[lineIndex];
            var originalToken = line.Substring(valueStart, valueLength);
            var replacement = FormatBoolean(originalToken, newValue);
            lines[lineIndex] = string.Concat(line.AsSpan(0, valueStart), replacement, line.AsSpan(valueStart + valueLength));
        }

        return string.Join(lineEnding, lines);
    }

    /// <summary>Preserves all user-edited lines and appends new sections or keys from the incoming default .ini.</summary>
    public static string MergeIni(string incomingDefault, string existingUser)
    {
        var userLines = SplitLines(existingUser, out var lineEnding);
        var existingKeys = IndexExistingKeys(userLines);
        var incomingLines = SplitLines(incomingDefault, out _);

        var additionsBySection = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var section = string.Empty;
        foreach (var raw in incomingLines)
        {
            if (TryReadSection(raw, out var nextSection))
            {
                section = nextSection;
                continue;
            }

            if (!TryReadKeyLine(raw, out var key)) continue;
            if (!existingKeys.Add((section, key))) continue;

            if (!additionsBySection.TryGetValue(section, out var list))
            {
                list = [];
                additionsBySection[section] = list;
            }

            list.Add(raw);
        }

        if (additionsBySection.Count == 0) return existingUser;

        var output = new List<string>(userLines.Count + additionsBySection.Values.Sum(items => items.Count + 2));
        var currentSection = string.Empty;
        for (var i = 0; i < userLines.Count; i++)
        {
            var line = userLines[i];
            if (TryReadSection(line, out var nextSection))
            {
                AppendSectionAdditions(output, additionsBySection, currentSection);
                currentSection = nextSection;
            }

            output.Add(line);
        }

        AppendSectionAdditions(output, additionsBySection, currentSection);
        foreach (var (missingSection, lines) in additionsBySection)
        {
            if (output.Count > 0 && !string.IsNullOrWhiteSpace(output[^1])) output.Add(string.Empty);
            if (missingSection.Length > 0) output.Add($"[{missingSection}]");
            output.AddRange(lines);
        }

        return string.Join(lineEnding, output);
    }

    private static void AppendSectionAdditions(
        List<string> output, Dictionary<string, List<string>> additions, string section)
    {
        if (!additions.Remove(section, out var lines)) return;

        var insertAt = output.Count;
        while (insertAt > 0 && string.IsNullOrWhiteSpace(output[insertAt - 1])) insertAt--;
        output.InsertRange(insertAt, lines);
    }

    private static HashSet<(string Section, string Key)> IndexExistingKeys(IReadOnlyList<string> lines)
    {
        var keys = new HashSet<(string Section, string Key)>(SectionKeyComparer.Instance);
        var section = string.Empty;
        foreach (var line in lines)
        {
            if (TryReadSection(line, out var next)) section = next;
            else if (TryReadKeyLine(line, out var key)) keys.Add((section, key));
        }

        return keys;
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

    private static bool TryReadKeyLine(string line, out string key)
    {
        key = string.Empty;
        var trimmed = line.TrimStart();
        if (trimmed.Length == 0 || trimmed[0] is ';' or '#' or '[') return false;
        var equals = trimmed.IndexOf('=');
        if (equals <= 0) return false;
        key = trimmed[..equals].Trim();
        return key.Length > 0;
    }

    private static bool TryParseBooleanLine(
        string line, out string key, out bool value, out int valueStart, out int valueLength, out bool hasTrailingComment)
    {
        key = string.Empty;
        value = false;
        valueStart = 0;
        valueLength = 0;
        hasTrailingComment = false;

        var trimmedStart = line.AsSpan().TrimStart();
        if (trimmedStart.Length == 0 || trimmedStart[0] is ';' or '#' or '[') return false;

        var equals = line.IndexOf('=');
        if (equals <= 0) return false;
        key = line[..equals].Trim();
        if (key.Length == 0) return false;

        var start = equals + 1;
        while (start < line.Length && char.IsWhiteSpace(line[start])) start++;
        if (start >= line.Length) return false;

        var rest = line[start..];
        var commentIndex = rest.IndexOfAny([';', '#']);
        var valueSlice = (commentIndex >= 0 ? rest[..commentIndex] : rest).TrimEnd();
        hasTrailingComment = commentIndex >= 0;

        if (valueSlice.Equals("true", StringComparison.OrdinalIgnoreCase)) value = true;
        else if (valueSlice.Equals("false", StringComparison.OrdinalIgnoreCase)) value = false;
        else return false;

        valueStart = start;
        valueLength = valueSlice.Length;
        return true;
    }

    private static string FormatBoolean(string originalToken, bool newValue)
    {
        if (originalToken.All(char.IsUpper)) return newValue ? "TRUE" : "FALSE";
        if (char.IsUpper(originalToken[0])) return newValue ? "True" : "False";
        return newValue ? "true" : "false";
    }

    private sealed class SectionKeyComparer : IEqualityComparer<(string Section, string Key)>
    {
        public static readonly SectionKeyComparer Instance = new();

        public bool Equals((string Section, string Key) x, (string Section, string Key) y) =>
            StringComparer.OrdinalIgnoreCase.Equals(x.Section, y.Section)
            && StringComparer.OrdinalIgnoreCase.Equals(x.Key, y.Key);

        public int GetHashCode((string Section, string Key) obj) =>
            HashCode.Combine(
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Section),
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Key));
    }
}
