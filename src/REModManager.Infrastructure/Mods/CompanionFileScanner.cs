using System.Text;
using System.Text.RegularExpressions;

namespace REModManager.Infrastructure.Mods;

/// <summary>
/// Finds the .ini and .log names a plugin mentions. Some mods write them to the game folder
/// instead of their own, so the names are the only way to find them again.
/// </summary>
public static partial class CompanionFileScanner
{
    private const long MaximumScanned = 64 * 1024 * 1024;

    private static readonly HashSet<string> Shared = new(StringComparer.OrdinalIgnoreCase)
    {
        "global.ini", "desktop.ini", "dinput8.ini", "version.ini", "winmm.ini", "wndmode.ini",
    };

    public static IReadOnlyList<string> Scan(string path)
    {
        if (new FileInfo(path).Length > MaximumScanned) return [];

        var bytes = File.ReadAllBytes(path);
        // Narrow strings, then UTF-16 strings at both alignments.
        string[] views =
        [
            Encoding.Latin1.GetString(bytes),
            Encoding.Unicode.GetString(bytes),
            Encoding.Unicode.GetString(bytes, 1, Math.Max(0, bytes.Length - 1)),
        ];
        return views
            .SelectMany(text => NamePattern().Matches(text))
            .Select(match => match.Value)
            .Where(name => !Shared.Contains(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .Take(20)
            .ToList();
    }

    [GeneratedRegex(@"(?<![A-Za-z0-9_\-.%])[A-Za-z0-9_\-]{3,64}\.(ini|log)(?![A-Za-z0-9_])")]
    private static partial Regex NamePattern();
}
