using System.Text;
using REModManager.Core.Common;
using REModManager.Core.Games;
using REModManager.Infrastructure;
using REModManager.Infrastructure.Deployment;
using REModManager.Infrastructure.Games;
using REModManager.Infrastructure.Loader;
using REModManager.Infrastructure.Mods;
using REModManager.Infrastructure.Storage;

namespace REModManager.Cli;

internal sealed record CliContext(
    DataPaths Paths,
    SettingsStore Settings,
    GameProfileStore Profiles,
    PeInspector Inspector,
    ModLibrary Library,
    ModManager Manager,
    LoaderService Loader,
    GameProcessProbe Processes)
{
    public static CliContext Create(string? dataDir)
    {
        var paths = string.IsNullOrWhiteSpace(dataDir) ? DataPaths.Default() : new DataPaths(dataDir);
        var processes = new GameProcessProbe();
        var inspector = new PeInspector();
        var library = new ModLibrary(paths, inspector);
        var manager = new ModManager(library, new GameStateStore(paths), new DeploymentExecutor(paths, library), processes);
        var loader = new LoaderService(paths, inspector, new GitHubReleaseSource(new HttpClient()), processes);
        return new CliContext(paths, new SettingsStore(paths), new GameProfileStore(paths), inspector, library, manager, loader, processes);
    }

    public IDisposable AcquireLock()
    {
        Directory.CreateDirectory(Paths.Root);
        try
        {
            return new FileStream(Path.Combine(Paths.Root, "instance.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException exception)
        {
            throw new ModManagerException(
                "REModManager is currently running. Close it before changing game mods from the CLI.",
                exception);
        }
    }

    public bool TryResolveGame(string? gameDirArg, string? gameIdArg, out GameProfile? profile, out string gamePath)
    {
        try
        {
            var resolved = ResolveGame(gameDirArg, gameIdArg);
            profile = resolved.Profile;
            gamePath = resolved.GamePath;
            return true;
        }
        catch (ModManagerException)
        {
            profile = null;
            gamePath = string.Empty;
            return false;
        }
    }

    public (GameProfile Profile, string GamePath) ResolveGame(string? gameDirArg, string? gameIdArg)
    {
        var settings = Settings.Load();
        var profiles = Profiles.Load().Profiles;
        var gamePath = !string.IsNullOrWhiteSpace(gameDirArg)
            ? Path.GetFullPath(gameDirArg)
            : gameIdArg is not null && settings.GamePaths.TryGetValue(gameIdArg, out var saved)
                ? Path.GetFullPath(saved)
                : Environment.CurrentDirectory;

        if (!string.IsNullOrWhiteSpace(gameIdArg))
        {
            var found = profiles.FirstOrDefault(item => item.Id.Equals(gameIdArg, StringComparison.OrdinalIgnoreCase))
                ?? throw new ModManagerException($"Game profile \"{gameIdArg}\" was not found.");
            return (found, gamePath);
        }

        var bySaved = settings.GamePaths.FirstOrDefault(pair => SamePath(pair.Value, gamePath));
        if (bySaved.Key is not null)
        {
            var found = profiles.FirstOrDefault(item => item.Id == bySaved.Key);
            if (found is not null) return (found, gamePath);
        }

        var byExe = profiles.FirstOrDefault(item => File.Exists(Path.Combine(gamePath, item.Executable)));
        if (byExe is not null) return (byExe, gamePath);

        throw new ModManagerException(
            $"No game profile matches {gamePath}. Run \"rescript prepare-directory\" first or pass --game <id>.");
    }

    public GameProfile ResolveOrCreateProfile(
        string gamePath, string? gameIdArg, string? exeArg, string? binEntryName)
    {
        var settings = Settings.Load();
        var profiles = Profiles.Load().Profiles;

        if (!string.IsNullOrWhiteSpace(gameIdArg))
        {
            var existing = profiles.FirstOrDefault(item => item.Id.Equals(gameIdArg, StringComparison.OrdinalIgnoreCase));
            if (existing is not null) return existing;
        }

        var bySaved = settings.GamePaths.FirstOrDefault(pair => SamePath(pair.Value, gamePath));
        if (bySaved.Key is not null)
        {
            var existing = profiles.FirstOrDefault(item => item.Id == bySaved.Key);
            if (existing is not null) return existing;
        }

        var byExe = profiles.FirstOrDefault(item => File.Exists(Path.Combine(gamePath, item.Executable)));
        if (byExe is not null) return byExe;

        var exePath = !string.IsNullOrWhiteSpace(exeArg)
            ? Path.Combine(gamePath, Path.GetFileName(exeArg))
            : Directory.EnumerateFiles(gamePath, "*.exe").Order(StringComparer.OrdinalIgnoreCase).FirstOrDefault()
                ?? throw new ModManagerException($"No .exe was found in {gamePath}. Pass --exe <file.exe>.");
        if (!File.Exists(exePath))
            throw new ModManagerException($"Executable \"{exePath}\" was not found.");

        var info = Inspector.Inspect(exePath);
        if (info.Architecture == BinaryArchitecture.Unknown)
            throw new ModManagerException($"Could not determine architecture of {Path.GetFileName(exePath)}.");

        var folderName = Path.GetFileName(Path.TrimEndingDirectorySeparator(gamePath));
        var profile = new GameProfile
        {
            Id = string.IsNullOrWhiteSpace(gameIdArg) ? Slugify(folderName) : gameIdArg.Trim().ToLowerInvariant(),
            Name = folderName,
            Executable = Path.GetFileName(exePath),
            Architecture = info.Architecture,
            ProxyDll = binEntryName ?? "dinput8.dll",
            PluginFolder = "scripts",
        };
        profile.Validate();
        SaveProfileOverride(profile);
        return profile;
    }

    public void SaveProfileOverride(GameProfile profile) =>
        JsonFile.Write(Path.Combine(Paths.Profiles, profile.Id + ".json"), profile);

    public void RememberGamePath(GameProfile profile, string gamePath)
    {
        var current = Settings.Load();
        var updated = new Dictionary<string, string>(current.GamePaths) { [profile.Id] = gamePath };
        Settings.Save(current with { GamePaths = updated });
    }

    private static string Slugify(string value)
    {
        var slug = new StringBuilder();
        foreach (var ch in value.ToLowerInvariant())
        {
            if (char.IsAsciiLetterOrDigit(ch)) slug.Append(ch);
            else if (slug.Length > 0 && slug[^1] != '-') slug.Append('-');
        }

        var result = slug.ToString().Trim('-');
        return result.Length == 0 ? "game" : result;
    }

    private static bool SamePath(string first, string second) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(first)).Equals(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(second)),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
}
