using REModManager.Core.Conflicts;
using REModManager.Core.Games;
using REModManager.Core.Loader;
using REModManager.Core.Mods;
using REModManager.Core.State;
using REModManager.Infrastructure.Deployment;
using REModManager.Infrastructure.Loader;
using REModManager.Infrastructure.Mods;
using REModManager.Infrastructure.Storage;

namespace REModManager.Infrastructure;

/// <summary>Collects what the window shows for one game. Changes nothing.</summary>
public sealed class OverviewBuilder(ModManager manager, ModLibrary library, LoaderService loader)
{
    public GameOverview Build(GameProfile profile, string gamePath, Version? latestLoader)
    {
        var state = manager.LoadState(profile, gamePath);
        var mods = library.Load(profile.Id).ToDictionary(mod => mod.Manifest.Id);
        var unmanaged = GameFolder.FindUnmanaged(profile, gamePath, state.Deployments);
        var status = loader.GetStatus(profile, gamePath, latestLoader);
        var pluginFolderExists = Directory.Exists(Path.Combine(gamePath, profile.PluginFolder));
        var enabled = state.Mods.Where(entry => entry.Enabled).Select(entry => mods[entry.ModId]).ToList();
        var conflicts = ConflictAnalyzer
            .Analyze(new ConflictInput(profile, enabled, unmanaged, LoaderSettingsReader.Read(gamePath, profile)))
            .ToList();
        if (enabled.Count > 0 && status.Condition is not (LoaderCondition.Installed or LoaderCondition.Outdated))
            conflicts.Add(new Conflict(ConflictSeverity.Error, "Enabled mods will not load until the loader is installed.", []));

        var views = state.Mods.Select(entry => View(profile, gamePath, mods[entry.ModId], entry, state, conflicts)).ToList();
        var sets = ModSets.All(state).Select(set => new SetView(set.Name, ModSets.Matches(set, state.Mods))).ToList();
        return new GameOverview(profile, gamePath, status, pluginFolderExists, views, sets, unmanaged, conflicts);
    }

    private ModView View(
        GameProfile profile, string gamePath, LibraryMod mod, ModStateEntry entry,
        GameState state, IReadOnlyList<Conflict> conflicts)
    {
        var deployment = state.Deployments.FirstOrDefault(item => item.ModId == entry.ModId);
        // Deployed copies are the ones the game reads; library copies are shown while the mod is disabled.
        var own = deployment switch
        {
            null => FileSystem.ListFiles(library.FilesFolder(profile.Id, entry.ModId))
                .Select(path => FileSystem.Resolve(library.FilesFolder(profile.Id, entry.ModId), path)),
            { Folder: { } folder } => deployment.Files
                .Select(file => FileSystem.Resolve(gamePath, file.GamePath))
                .Concat(FileSystem.ListFiles(FileSystem.Resolve(gamePath, folder))
                    .Select(path => FileSystem.Resolve(gamePath, $"{folder}/{path}"))),
            _ => deployment.Files.Select(file => FileSystem.Resolve(gamePath, file.GamePath)),
        };
        var companions = mod.Manifest.CompanionFiles.Select(path => FileSystem.Resolve(gamePath, path));
        var files = own.Concat(companions).Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        return new ModView(
            mod,
            entry.Enabled,
            deployment,
            conflicts.Where(conflict => conflict.ModIds.Contains(entry.ModId)).ToList(),
            files.Where(path => path.EndsWith(".ini", StringComparison.OrdinalIgnoreCase)).ToList(),
            files.Where(path => path.EndsWith(".log", StringComparison.OrdinalIgnoreCase)).ToList(),
            library.PreviewPath(profile.Id, entry.ModId, mod.Manifest),
            library.GalleryPaths(profile.Id, entry.ModId, mod.Manifest));
    }
}
