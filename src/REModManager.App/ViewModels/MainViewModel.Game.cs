using CommunityToolkit.Mvvm.Input;
using REModManager.Core.Loader;

namespace REModManager.App.ViewModels;

/// <summary>Game folder and loader commands.</summary>
public sealed partial class MainViewModel
{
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
}
