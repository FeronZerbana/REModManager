using REModManager.Core.Common;
using REModManager.Core.Games;
using REModManager.Core.Mods;

namespace REModManager.Core.Deployment;

public sealed record DesiredFile(string GamePath, string LibraryPath, string Sha256);

public sealed record DesiredMod(string ModId, string? Folder, IReadOnlyList<DesiredFile> Files);

/// <summary>Maps library files to their location in the game folder.</summary>
public static class DeploymentLayout
{
    public const int MaximumMods = 999;

    // The loader does not sort plugins. It walks the plugin folder's direct sub folders in the order
    // Windows lists them, which is alphabetical on NTFS, so a fixed-width prefix sets the load order.
    public static string FolderFor(GameProfile profile, int position, string modId)
    {
        if (position is < 1 or > MaximumMods)
            throw new ModManagerException($"A game can have at most {MaximumMods} mods.");
        return $"{profile.PluginFolder}/{position:D3}-{modId}";
    }

    public static DesiredMod Describe(GameProfile profile, LibraryMod mod, int position)
    {
        var folder = mod.Manifest.Mode == DeploymentMode.Plugin
            ? FolderFor(profile, position, mod.Manifest.Id)
            : null;
        var files = mod.Files
            .Select(file => new DesiredFile(GamePathOf(profile, mod.Manifest, folder, file.Path), file.Path, file.Sha256))
            .ToList();
        return new DesiredMod(mod.Manifest.Id, folder, files);
    }

    private static string GamePathOf(GameProfile profile, ModManifest manifest, string? folder, string libraryPath)
    {
        var isEntry = libraryPath.Equals(manifest.EntryFile, StringComparison.OrdinalIgnoreCase);
        if (folder is null) return isEntry ? profile.ChainedDll : libraryPath;

        if (manifest.ConfigTarget == ConfigTarget.Root
            && manifest.ConfigFile is not null
            && libraryPath.Equals(manifest.ConfigFile, StringComparison.OrdinalIgnoreCase))
        {
            return RelativePath.FileName(libraryPath);
        }

        // Keeping the original base name preserves "<module name>.ini" lookups.
        return isEntry ? $"{folder}/{Path.ChangeExtension(libraryPath, ".asi")}" : $"{folder}/{libraryPath}";
    }
}
