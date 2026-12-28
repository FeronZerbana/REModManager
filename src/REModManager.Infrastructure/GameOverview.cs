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
    IReadOnlyList<string> LogFiles);

/// <param name="Mods">In load order.</param>
public sealed record GameOverview(
    GameProfile Profile,
    string GamePath,
    LoaderStatus Loader,
    IReadOnlyList<ModView> Mods,
    IReadOnlyList<UnmanagedMod> Unmanaged,
    IReadOnlyList<Conflict> Conflicts);
