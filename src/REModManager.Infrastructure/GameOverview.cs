using REModManager.Core.Conflicts;
using REModManager.Core.Games;
using REModManager.Core.Loader;
using REModManager.Core.Mods;
using REModManager.Core.State;

namespace REModManager.Infrastructure;

/// <param name="ConfigFiles">Full paths of existing .ini files that belong to the mod.</param>
/// <param name="LogFiles">Full paths of existing .log files that belong to the mod.</param>
public sealed record ModView(
    LibraryMod Mod,
    bool Enabled,
    ModDeployment? Deployment,
    IReadOnlyList<Conflict> Conflicts,
    IReadOnlyList<string> ConfigFiles,
    IReadOnlyList<string> LogFiles,
    string? PreviewImagePath = null,
    IReadOnlyList<string>? GalleryImagePaths = null);

/// <param name="Matches">The set's enabled mods and their order are the current ones.</param>
public sealed record SetView(string Name, bool Matches);

/// <param name="Mods">In load order.</param>
/// <param name="Sets">The built-in set first.</param>
public sealed record GameOverview(
    GameProfile Profile,
    string GamePath,
    LoaderStatus Loader,
    bool PluginFolderExists,
    IReadOnlyList<ModView> Mods,
    IReadOnlyList<SetView> Sets,
    IReadOnlyList<UnmanagedMod> Unmanaged,
    IReadOnlyList<Conflict> Conflicts)
{
    public bool IsReady =>
        Loader.Condition is LoaderCondition.Installed or LoaderCondition.Outdated
        && PluginFolderExists;
}
