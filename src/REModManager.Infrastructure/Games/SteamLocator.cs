using System.Text.RegularExpressions;
using Microsoft.Win32;
using REModManager.Core.Games;

namespace REModManager.Infrastructure.Games;

public sealed partial class SteamLocator(Func<IEnumerable<string>>? steamRoots = null)
{
    private readonly Func<IEnumerable<string>> _steamRoots = steamRoots ?? DefaultRoots;

    /// <summary>The game folder reported by Steam, or null when it cannot be found.</summary>
    public string? Find(GameProfile profile)
    {
        if (profile.SteamAppId is not { } appId) return null;

        foreach (var library in _steamRoots().SelectMany(Libraries).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var manifest = Path.Combine(library, "steamapps", $"appmanifest_{appId}.acf");
            if (!File.Exists(manifest)) continue;

            var folder = Values(File.ReadAllText(manifest), "installdir").FirstOrDefault();
            if (folder is null) continue;

            var game = Path.Combine(library, "steamapps", "common", folder);
            if (File.Exists(Path.Combine(game, profile.Executable))) return Path.GetFullPath(game);
        }

        return null;
    }

    private static IEnumerable<string> Libraries(string steamRoot)
    {
        if (!Directory.Exists(steamRoot)) return [];
        var index = Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf");
        return File.Exists(index) ? Values(File.ReadAllText(index), "path").Prepend(steamRoot) : [steamRoot];
    }

    private static IEnumerable<string> Values(string vdf, string key) =>
        PairPattern().Matches(vdf)
            .Where(match => match.Groups["key"].Value.Equals(key, StringComparison.OrdinalIgnoreCase))
            .Select(match => match.Groups["value"].Value.Replace(@"\\", @"\"));

    private static IEnumerable<string> DefaultRoots()
    {
        if (OperatingSystem.IsWindows())
        {
            if (Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) is string path)
                yield return path;
            yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam");
        }
        else
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            yield return Path.Combine(home, ".steam", "steam");
            yield return Path.Combine(home, ".local", "share", "Steam");
        }
    }

    [GeneratedRegex("\"(?<key>[^\"]+)\"[ \t]+\"(?<value>[^\"]*)\"")]
    private static partial Regex PairPattern();
}
