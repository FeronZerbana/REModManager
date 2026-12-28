using System.IO.Compression;
using REModManager.Core.Games;
using REModManager.Core.Loader;
using REModManager.Infrastructure;
using REModManager.Infrastructure.Deployment;
using REModManager.Infrastructure.Games;
using REModManager.Infrastructure.Loader;
using REModManager.Infrastructure.Mods;
using REModManager.Infrastructure.Storage;

namespace REModManager.Core.Tests;

/// <summary>A fake game folder and data folder in a temporary directory.</summary>
public sealed class Sandbox : IDisposable, IGameProcessProbe, ILoaderReleaseSource
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "remm-tests", Guid.NewGuid().ToString("N"));

    public Sandbox()
    {
        Game = Directory.CreateDirectory(Path.Combine(_root, "game")).FullName;
        Sources = Directory.CreateDirectory(Path.Combine(_root, "sources")).FullName;
        Paths = new DataPaths(Path.Combine(_root, "data"));
        Profile = new GameProfileStore(Paths).Load().Profiles.Single(profile => profile.Id == "resident-evil-6");
        Inspector = new PeInspector();
        Library = new ModLibrary(Paths, Inspector);
        Manager = new ModManager(Library, new GameStateStore(Paths), new DeploymentExecutor(Paths, Library), this);
        Loader = new LoaderService(Paths, Inspector, this, this);
        Overviews = new OverviewBuilder(Manager, Library, Loader);
        Write(Game, "BH6.exe", TestPe.Build());
    }

    public string Game { get; }

    public string Sources { get; }

    public DataPaths Paths { get; }

    public GameProfile Profile { get; }

    public PeInspector Inspector { get; }

    public ModLibrary Library { get; }

    public ModManager Manager { get; }

    public LoaderService Loader { get; }

    public OverviewBuilder Overviews { get; }

    public bool GameRunning { get; set; }

    public LoaderRelease Release { get; set; } = new(new Version(10, 1, 4), "dinput8-Win32.zip", new Uri("https://example.invalid"), "");

    public byte[] Download { get; set; } = [];

    public static byte[] LoaderDll(bool x64 = false) => TestPe.Build(x64, "loader", "IsUltimateASILoader");

    public static byte[] PluginDll(string marker, bool x64 = false) => TestPe.Build(x64, marker);

    public static string Write(string folder, string relativePath, byte[] content)
    {
        var path = Path.Combine(folder, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, content);
        return path;
    }

    public static string Write(string folder, string relativePath, string content) =>
        Write(folder, relativePath, System.Text.Encoding.UTF8.GetBytes(content));

    public string Source(string name, byte[] content) => Write(Sources, name, content);

    public string Zip(string name, params (string Name, byte[] Content)[] entries)
    {
        var path = Path.Combine(Sources, name);
        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (entryName, content) in entries)
        {
            using var stream = archive.CreateEntry(entryName).Open();
            stream.Write(content);
        }

        return path;
    }

    public string GameFile(string relativePath) => Path.Combine(Game, relativePath);

    public bool InGame(string relativePath) => File.Exists(GameFile(relativePath));

    public string ImportPlugin(string name) =>
        Manager.Import(Profile, Game, Source($"{name}.asi", PluginDll(name))).Manifest.Id;

    public void Enable(string modId, bool enabled = true) => Manager.SetEnabled(Profile, Game, modId, enabled);

    public GameOverview Overview() => Overviews.Build(Profile, Game, null);

    public bool IsRunning(GameProfile profile) => GameRunning;

    public Task<LoaderRelease> GetLatestAsync(GameProfile profile, CancellationToken cancellationToken) =>
        Task.FromResult(Release);

    public Task DownloadAsync(LoaderRelease release, string destination, CancellationToken cancellationToken) =>
        File.WriteAllBytesAsync(destination, Download, cancellationToken);

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }
}
