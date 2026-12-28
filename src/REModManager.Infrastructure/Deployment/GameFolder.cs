using REModManager.Core.Common;
using REModManager.Core.Deployment;
using REModManager.Core.Games;
using REModManager.Core.Mods;
using REModManager.Core.State;
using REModManager.Infrastructure.Storage;

namespace REModManager.Infrastructure.Deployment;

/// <summary>Read-only views of the game folder.</summary>
public static class GameFolder
{
    /// <summary>Hashes of everything the planner needs to look at.</summary>
    public static IReadOnlyDictionary<string, string> Snapshot(
        string gamePath, IReadOnlyList<DesiredMod> desired, IReadOnlyList<ModDeployment> deployed)
    {
        var paths = desired.SelectMany(mod => mod.Files).Select(file => file.GamePath)
            .Concat(deployed.SelectMany(mod => mod.Files).Select(file => file.GamePath))
            .Concat(deployed.Where(mod => mod.Folder is not null).SelectMany(mod =>
                FileSystem.ListFiles(FileSystem.Resolve(gamePath, mod.Folder!)).Select(path => $"{mod.Folder}/{path}")))
            .Distinct(StringComparer.OrdinalIgnoreCase);

        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in paths)
        {
            var full = FileSystem.Resolve(gamePath, path);
            if (File.Exists(full)) files[path] = FileSystem.Hash(full);
        }

        return files;
    }

    /// <summary>Plugins the loader would load that this manager did not deploy.</summary>
    public static IReadOnlyList<UnmanagedMod> FindUnmanaged(
        GameProfile profile, string gamePath, IReadOnlyList<ModDeployment> deployed)
    {
        var managed = deployed.SelectMany(mod => mod.Files).Select(file => file.GamePath)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var folders = deployed.Select(mod => mod.Folder).OfType<string>().ToList();

        // The loader reads the game root, scripts, plugins and one level of sub folders.
        var candidates = PluginsIn(gamePath, string.Empty)
            .Concat(new[] { "scripts", "plugins" }.SelectMany(folder =>
                PluginsIn(gamePath, folder).Concat(SubFolders(gamePath, folder).SelectMany(sub => PluginsIn(gamePath, sub)))))
            .Where(path => !managed.Contains(path) && !folders.Any(folder => path.StartsWith(folder + "/", StringComparison.OrdinalIgnoreCase)))
            .Select(path => (path, mode: DeploymentMode.Plugin));
        if (File.Exists(Path.Combine(gamePath, profile.ChainedDll)) && !managed.Contains(profile.ChainedDll))
            candidates = candidates.Append((profile.ChainedDll, DeploymentMode.ChainedProxy));

        return candidates
            .Select(item => new UnmanagedMod(item.Item1, FileSystem.Hash(FileSystem.Resolve(gamePath, item.Item1)), item.Item2))
            .ToList();
    }

    private static IEnumerable<string> PluginsIn(string gamePath, string folder)
    {
        var full = Path.Combine(gamePath, folder);
        if (!Directory.Exists(full)) return [];
        return Directory.EnumerateFiles(full)
            .Where(file => file.EndsWith(".asi", StringComparison.OrdinalIgnoreCase))
            .Select(file => folder.Length == 0 ? Path.GetFileName(file) : $"{folder}/{Path.GetFileName(file)}")
            .Where(RelativePath.IsSafe);
    }

    private static IEnumerable<string> SubFolders(string gamePath, string folder)
    {
        var full = Path.Combine(gamePath, folder);
        if (!Directory.Exists(full)) return [];
        return Directory.EnumerateDirectories(full)
            .Select(directory => $"{folder}/{Path.GetFileName(directory)}")
            .Where(RelativePath.IsSafe);
    }
}
