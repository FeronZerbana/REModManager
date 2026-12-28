using REModManager.Core.Games;
using REModManager.Core.Loader;

namespace REModManager.Infrastructure.Loader;

/// <summary>Reads [GlobalSets] with the same file precedence the loader uses: later files win.</summary>
public static class LoaderSettingsReader
{
    public static LoaderSettings Read(string gamePath, GameProfile profile)
    {
        string[] files =
        [
            Path.ChangeExtension(profile.ProxyDll, ".ini"),
            "global.ini",
            Path.Combine("scripts", "global.ini"),
            Path.Combine("plugins", "global.ini"),
            Path.Combine("update", "global.ini"),
        ];
        var settings = new LoaderSettings();
        foreach (var file in files.Select(name => Path.Combine(gamePath, name)).Where(File.Exists))
            settings = Apply(settings, File.ReadAllLines(file));
        return settings;
    }

    private static LoaderSettings Apply(LoaderSettings settings, IEnumerable<string> lines)
    {
        var inGlobalSets = false;
        foreach (var line in lines.Select(line => line.Trim()))
        {
            if (line.StartsWith('['))
            {
                inGlobalSets = line.StartsWith("[GlobalSets]", StringComparison.OrdinalIgnoreCase);
                continue;
            }

            var parts = line.Split('=', 2);
            if (!inGlobalSets || parts.Length != 2) continue;

            var enabled = parts[1].Split(';')[0].Trim() != "0";
            if (parts[0].Trim().Equals("LoadPlugins", StringComparison.OrdinalIgnoreCase))
                settings = settings with { LoadPlugins = enabled };
            else if (parts[0].Trim().Equals("LoadRecursively", StringComparison.OrdinalIgnoreCase))
                settings = settings with { LoadRecursively = enabled };
        }

        return settings;
    }
}
