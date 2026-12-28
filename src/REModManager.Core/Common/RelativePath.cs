namespace REModManager.Core.Common;

/// <summary>Relative paths are stored with forward slashes so state files are portable.</summary>
public static class RelativePath
{
    private static readonly char[] InvalidCharacters = ['<', '>', ':', '"', '|', '?', '*'];

    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    public static string Normalize(string path) => path.Replace('\\', '/');

    /// <summary>True when the path cannot leave the folder it is combined with.</summary>
    public static bool IsSafe(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        return Normalize(path).Split('/').All(IsSafeSegment);
    }

    public static string Require(string path)
    {
        if (!IsSafe(path)) throw new ModManagerException($"The path \"{path}\" is not allowed.");
        return Normalize(path);
    }

    public static string FileName(string path)
    {
        var normalized = Normalize(path);
        return normalized[(normalized.LastIndexOf('/') + 1)..];
    }

    // Windows drops trailing dots and spaces, so "a. " and "a" would name the same file.
    private static bool IsSafeSegment(string segment) =>
        segment.Length > 0
        && !segment.EndsWith('.')
        && !segment.EndsWith(' ')
        && segment.IndexOfAny(InvalidCharacters) < 0
        && !segment.Any(char.IsControl)
        && !ReservedNames.Contains(segment.Split('.')[0]);
}
