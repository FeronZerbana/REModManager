using REModManager.Core.Games;
using REModManager.Infrastructure;
using REModManager.Infrastructure.Deployment;
using REModManager.Infrastructure.Games;
using REModManager.Infrastructure.Loader;
using REModManager.Infrastructure.Mods;
using REModManager.Infrastructure.Storage;

namespace REModManager.App.Services;

/// <summary>Composition root.</summary>
public sealed record AppServices(
    DataPaths Paths,
    SettingsStore Settings,
    GameProfileStore Profiles,
    SteamLocator Steam,
    IPeInspector Inspector,
    IGameProcessProbe Processes,
    ModManager Manager,
    LoaderService Loader,
    OverviewBuilder Overviews,
    OperationLog Log)
{
    public static AppServices Create(DataPaths paths, SteamLocator? steam = null)
    {
        var processes = new GameProcessProbe();
        var inspector = new PeInspector();
        var library = new ModLibrary(paths, inspector);
        var manager = new ModManager(library, new GameStateStore(paths), new DeploymentExecutor(paths, library), processes);
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        var loader = new LoaderService(paths, inspector, new GitHubReleaseSource(client), processes);
        return new AppServices(
            paths,
            new SettingsStore(paths),
            new GameProfileStore(paths),
            steam ?? new SteamLocator(),
            inspector,
            processes,
            manager,
            loader,
            new OverviewBuilder(manager, library, loader),
            new OperationLog(paths));
    }
}
