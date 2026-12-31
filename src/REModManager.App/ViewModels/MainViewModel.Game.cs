using CommunityToolkit.Mvvm.Input;
using REModManager.App.Services;
using REModManager.Core.Loader;
using REModManager.Infrastructure;

namespace REModManager.App.ViewModels;

/// <summary>Game folder and loader commands.</summary>
public sealed partial class MainViewModel
{
    [RelayCommand]
    private async Task AddGameAsync()
    {
        var existingIds = Games.Select(game => game.Id).ToList();
        var result = await dialogs.AddGameAsync(services.Inspector, existingIds);
        if (result is null) return;

        await SaveGameAsync(result, $"Added game \"{result.Profile.Name}\" ({result.Profile.ProxyDll}).");
    }

    [RelayCommand]
    private async Task EditGameAsync()
    {
        if (SelectedGame is not { } current || services.Profiles.IsBuiltIn(current.Id)) return;
        var existingIds = Games.Select(game => game.Id).ToList();
        var result = await dialogs.AddGameAsync(services.Inspector, existingIds, current, GamePath);
        if (result is null) return;

        await SaveGameAsync(result, $"Updated game \"{result.Profile.Name}\" ({result.Profile.ProxyDll}).");
    }

    [RelayCommand]
    private async Task RemoveGameAsync()
    {
        if (SelectedGame is not { } current || services.Profiles.IsBuiltIn(current.Id)) return;
        var confirmed = await dialogs.ConfirmAsync(
            "Remove game",
            $"Remove \"{current.Name}\" from the game list? Your mod library and backups on disk are kept.",
            "Remove",
            isDestructive: true);
        if (!confirmed) return;

        await RunAsync(async () =>
        {
            services.Profiles.Delete(current.Id);
            var paths = new Dictionary<string, string>(_settings.GamePaths);
            paths.Remove(current.Id);
            SaveSettings(_settings with { GamePaths = paths });

            var loaded = services.Profiles.Load();
            Games.Clear();
            foreach (var profile in loaded.Profiles) Games.Add(profile);
            SelectedGame = Games.FirstOrDefault();
            GamePath = SelectedGame is { } next
                ? _settings.GamePaths.GetValueOrDefault(next.Id) ?? services.Steam.Find(next) ?? string.Empty
                : string.Empty;
            Report($"Removed game \"{current.Name}\".", isError: false);
            await RefreshAsync();
        });
    }

    private Task SaveGameAsync(AddGameResult result, string message) => RunAsync(async () =>
    {
        services.Profiles.Save(result.Profile);
        RememberPath(result.Profile, result.GamePath);

        var loaded = services.Profiles.Load();
        Games.Clear();
        foreach (var profile in loaded.Profiles) Games.Add(profile);
        SelectedGame = Games.FirstOrDefault(game => game.Id == result.Profile.Id);
        GamePath = result.GamePath;
        Report(message, isError: false);
        await RefreshAsync();
    });

    [RelayCommand]
    private Task BrowseGameFolderAsync() => RunAsync(async () =>
    {
        if (SelectedGame is not { } game) return;
        var folder = await dialogs.PickFolderAsync($"Select the folder that contains {game.Executable}");
        if (folder is null) return;
        if (!File.Exists(Path.Combine(folder, game.Executable)))
        {
            Report($"{game.Executable} was not found in {folder}.", isError: true);
            return;
        }

        GamePath = folder;
        RememberPath(game, folder);
        Report($"Game folder set to {folder}.", isError: false);
        await RefreshAsync();
    });

    [RelayCommand]
    private Task ReloadAsync() => RunAsync(async () =>
    {
        await RefreshAsync();
        Report("Reloaded.", isError: false);
    });

    [RelayCommand]
    private void LaunchGame()
    {
        if (SelectedGame is not { } game || !HasGame) return;
        if (services.Processes.IsRunning(game))
        {
            Report($"{game.Name} is already running.", isError: false);
            return;
        }

        var exePath = Path.Combine(GamePath, game.Executable);
        if (!File.Exists(exePath))
        {
            Report($"{game.Executable} was not found in {GamePath}.", isError: true);
            return;
        }

        try
        {
            dialogs.OpenExternally(exePath);
            Report($"Launched {game.Name}.", isError: false);
            UpdateRunningState();
        }
        catch (Core.Common.ModManagerException exception)
        {
            Report(exception.Message, isError: true);
        }
    }

    [RelayCommand]
    private void OpenGameFolder() => Open(GamePath);

    [RelayCommand]
    private void OpenDataFolder() => Open(services.Paths.Root);

    [RelayCommand]
    private Task CheckLoaderAsync() => RunAsync(async () =>
    {
        if (SelectedGame is not { } game) return;
        Report("Checking the latest loader release.", isError: false);
        var release = await services.Loader.CheckLatestAsync(game, CancellationToken.None);
        var versions = new Dictionary<string, string>(_settings.LatestLoaderVersions) { [game.Id] = release.Version.ToString() };
        SaveSettings(_settings with { LatestLoaderVersions = versions });
        await RefreshAsync();
        Report($"Latest loader release is {release.Version}.", isError: false);
    });

    [RelayCommand]
    private Task PrepareGameAsync() => RunAsync(async () =>
    {
        if (SelectedGame is not { } game || !HasGame) return;
        var path = GamePath;

        if (_loaderCondition is LoaderCondition.Installed or LoaderCondition.Outdated)
        {
            await Task.Run(() => services.Loader.EnsurePluginFolder(game, path));
            Report($"Created the {game.PluginFolder} folder.", isError: false);
            await RefreshAsync();
            return;
        }

        if (_loaderCondition == LoaderCondition.ForeignDll)
        {
            var choice = await dialogs.ChooseAsync(
                "Prepare game",
                $"Another {game.ProxyDll} is already in {path}.\n\n" +
                $"Adopt as chained proxy: moves it to {game.ChainedDll} and manages it in the library while installing Ultimate ASI Loader.\n" +
                "Back up and replace: backs it up and installs Ultimate ASI Loader in its place.\n" +
                "Replace without backup: permanently overwrites the existing DLL without creating a backup.",
                "Adopt as chained proxy",
                "Back up and replace",
                "Replace without backup");
            if (choice == DialogChoice.Cancel) return;

            if (choice == DialogChoice.Primary)
            {
                var result = await Task.Run(() => services.Manager.AdoptForeignProxy(game, path, services.Loader));
                Report($"Adopted {game.ProxyDll} as {game.ChainedDll} and installed the loader. The previous DLL was saved to {result.BackupPath}.", isError: false);
            }
            else if (choice == DialogChoice.Secondary)
            {
                var backup = await Task.Run(() => services.Loader.InstallBundled(game, path));
                ReportInstalled(backup);
            }
            else if (choice == DialogChoice.Destructive)
            {
                await Task.Run(() => services.Loader.InstallBundled(game, path, backupExisting: false));
                Report($"Loader installed. The previous {game.ProxyDll} was replaced without a backup.", isError: false);
            }

            await RefreshAsync();
            return;
        }

        var architecture = game.Architecture.ToString().ToLowerInvariant();
        var confirmed = await dialogs.ConfirmAsync(
            "Prepare game",
            $"Install the bundled {architecture} Ultimate ASI Loader as {game.ProxyDll} in {path} and create the {game.PluginFolder} folder?",
            "Prepare");
        if (!confirmed) return;

        var replacedBackup = await Task.Run(() => services.Loader.InstallBundled(game, path));
        ReportInstalled(replacedBackup);
        await RefreshAsync();
    });

    [RelayCommand]
    private Task InstallLoaderAsync() => RunAsync(async () =>
    {
        if (SelectedGame is not { } game || !HasGame) return;
        var confirmed = await dialogs.ConfirmAsync(
            "Download and install the loader",
            $"Download Ultimate ASI Loader from GitHub and install it as {game.ProxyDll} in {GamePath}. An existing {game.ProxyDll} is backed up first.",
            "Download and install");
        if (!confirmed) return;

        Report("Downloading the loader.", isError: false);
        var backup = await services.Loader.InstallLatestAsync(game, GamePath, CancellationToken.None);
        ReportInstalled(backup);
        await RefreshAsync();
    });

    [RelayCommand]
    private Task InstallLoaderFromFileAsync() => RunAsync(async () =>
    {
        if (SelectedGame is not { } game || !HasGame) return;
        var file = await dialogs.PickFileAsync("Select the loader DLL or release archive", string.Empty, "*.dll", "*.zip");
        if (file is null) return;

        var path = GamePath;
        var backup = await Task.Run(() => services.Loader.InstallFromFile(game, path, file));
        ReportInstalled(backup);
        await RefreshAsync();
    });

    private void ReportInstalled(string? backup) =>
        Report(backup is null ? "Loader installed." : $"Loader installed. The previous DLL was saved to {backup}.", isError: false);

    private void Open(string path)
    {
        if (!Directory.Exists(path)) return;
        try
        {
            dialogs.OpenExternally(path);
        }
        catch (Core.Common.ModManagerException exception)
        {
            Report(exception.Message, isError: true);
        }
    }

    private static string Describe(LoaderStatus status)
    {
        var version = status.InstalledVersion is { } installed ? $" {installed}" : string.Empty;
        return status.Condition switch
        {
            LoaderCondition.Installed => $"Loader{version} ({status.Architecture.ToString().ToLowerInvariant()})",
            LoaderCondition.Outdated => $"Loader{version}, {status.LatestVersion} available",
            LoaderCondition.WrongArchitecture => "Loader has the wrong architecture",
            LoaderCondition.ForeignDll => "Another DLL is in the loader's place",
            _ => "Loader not installed",
        };
    }

    private static string DescribePreparation(GameOverview overview)
    {
        var profile = overview.Profile;
        if (overview.IsReady) return string.Empty;

        return overview.Loader.Condition switch
        {
            LoaderCondition.ForeignDll =>
                $"Another {profile.ProxyDll} is in the loader's place. Prepare the game to adopt it as {profile.ChainedDll} or back it up and replace it.",
            LoaderCondition.WrongArchitecture =>
                $"The installed loader has the wrong architecture. Prepare the game to replace it with the {profile.Architecture.ToString().ToLowerInvariant()} loader.",
            LoaderCondition.Installed or LoaderCondition.Outdated when !overview.PluginFolderExists =>
                $"The {profile.PluginFolder} folder does not exist yet. Prepare the game to create it.",
            _ =>
                $"{profile.ProxyDll} (Ultimate ASI Loader) is not installed. Prepare the game to install it and create the {profile.PluginFolder} folder.",
        };
    }
}
