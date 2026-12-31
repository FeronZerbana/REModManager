using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using REModManager.App.Services;
using REModManager.App.ViewModels;
using REModManager.App.Views;
using REModManager.Core.Tests;
using REModManager.Infrastructure.Games;
using REModManager.Infrastructure.Storage;

namespace REModManager.App.Tests;

public sealed class GamePreparationTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "remm-tests", Guid.NewGuid().ToString("N"));
    private readonly FakeDialogs _dialogs = new();

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private async Task<(MainWindow, MainViewModel, string)> OpenAsync(bool createScripts = false)
    {
        var game = Directory.CreateDirectory(Path.Combine(_root, "game")).FullName;
        if (createScripts) Directory.CreateDirectory(Path.Combine(game, "scripts"));
        File.WriteAllBytes(Path.Combine(game, "BH6.exe"), TestPe.Build());
        var paths = new DataPaths(Path.Combine(_root, "data"));
        new SettingsStore(paths).Save(new AppSettings { SelectedGameId = "resident-evil-6", GamePaths = { ["resident-evil-6"] = game } });

        var viewModel = new MainViewModel(AppServices.Create(paths, new SteamLocator(() => [])), _dialogs);
        var window = new MainWindow { DataContext = viewModel };
        window.Show();
        await viewModel.InitializeAsync();
        while (viewModel.IsBusy) await Task.Delay(10, TestContext.Current.CancellationToken);
        Dispatcher.UIThread.RunJobs();
        return (window, viewModel, game);
    }

    [AvaloniaFact]
    public async Task ListsBuiltInGamesAndShowsPreparationBarWhenMissing()
    {
        var (window, viewModel, game) = await OpenAsync();

        Assert.Contains(viewModel.Games, profile => profile.Id == "resident-evil-6");
        Assert.Contains(viewModel.Games, profile => profile.Id == "resident-evil-revelations-2");
        Assert.True(viewModel.NeedsPreparation);
        Assert.True(window.FindControl<Border>("PreparationBar")!.IsVisible);

        _dialogs.Confirm = true;
        await viewModel.PrepareGameCommand.ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();

        Assert.False(viewModel.NeedsPreparation);
        Assert.False(window.FindControl<Border>("PreparationBar")!.IsVisible);
        Assert.True(File.Exists(Path.Combine(game, "dinput8.dll")));
        Assert.True(Directory.Exists(Path.Combine(game, "scripts")));
    }

    [AvaloniaFact]
    public async Task ForeignDllOffersCancelAdoptOrReplace()
    {
        var (_, viewModel, game) = await OpenAsync();
        var foreignBytes = TestPe.Build(payload: "coop");
        File.WriteAllBytes(Path.Combine(game, "dinput8.dll"), foreignBytes);
        await viewModel.ReloadCommand.ExecuteAsync(null);
        Assert.True(viewModel.NeedsPreparation);

        _dialogs.Choice = DialogChoice.Cancel;
        await viewModel.PrepareGameCommand.ExecuteAsync(null);
        Assert.Equal(1, _dialogs.Choices);
        Assert.Equal(foreignBytes, File.ReadAllBytes(Path.Combine(game, "dinput8.dll")));
        Assert.False(File.Exists(Path.Combine(game, "dinput8Hooked.dll")));

        _dialogs.Choice = DialogChoice.Primary;
        await viewModel.PrepareGameCommand.ExecuteAsync(null);
        Assert.Equal(2, _dialogs.Choices);
        Assert.False(viewModel.NeedsPreparation);
        Assert.Equal(foreignBytes, File.ReadAllBytes(Path.Combine(game, "dinput8Hooked.dll")));
        Assert.Single(viewModel.Mods);
        Assert.True(Directory.Exists(Path.Combine(game, "scripts")));
    }

    [AvaloniaFact]
    public async Task ForeignDllReplaceBacksUpAndInstallsLoader()
    {
        var (_, viewModel, game) = await OpenAsync();
        var foreignBytes = TestPe.Build(payload: "coop");
        File.WriteAllBytes(Path.Combine(game, "dinput8.dll"), foreignBytes);
        await viewModel.ReloadCommand.ExecuteAsync(null);

        _dialogs.Choice = DialogChoice.Secondary;
        await viewModel.PrepareGameCommand.ExecuteAsync(null);

        Assert.Equal(1, _dialogs.Choices);
        Assert.False(viewModel.NeedsPreparation);
        Assert.False(File.Exists(Path.Combine(game, "dinput8Hooked.dll")));
        Assert.NotEqual(foreignBytes, File.ReadAllBytes(Path.Combine(game, "dinput8.dll")));
        Assert.True(Directory.Exists(Path.Combine(game, "scripts")));
    }

    [AvaloniaFact]
    public async Task ForeignDllReplaceWithoutBackupInstallsLoaderWithNoBackup()
    {
        var (_, viewModel, game) = await OpenAsync();
        var foreignBytes = TestPe.Build(payload: "coop");
        File.WriteAllBytes(Path.Combine(game, "dinput8.dll"), foreignBytes);
        await viewModel.ReloadCommand.ExecuteAsync(null);

        _dialogs.Choice = DialogChoice.Destructive;
        await viewModel.PrepareGameCommand.ExecuteAsync(null);

        Assert.Equal(1, _dialogs.Choices);
        Assert.False(viewModel.NeedsPreparation);
        Assert.False(File.Exists(Path.Combine(game, "dinput8Hooked.dll")));
        Assert.NotEqual(foreignBytes, File.ReadAllBytes(Path.Combine(game, "dinput8.dll")));
        Assert.True(Directory.Exists(Path.Combine(game, "scripts")));
        var backupsDir = Path.Combine(_root, "data", "backups", "resident-evil-6");
        Assert.True(!Directory.Exists(backupsDir) || !Directory.EnumerateFiles(backupsDir).Any());
    }

    [AvaloniaFact]
    public async Task EnablingAModWithoutLoaderAsksAndRevertsIfCancelled()
    {
        var (_, viewModel, _) = await OpenAsync();
        var plugin = Path.Combine(_root, "TestMod.asi");
        File.WriteAllBytes(plugin, TestPe.Build(payload: "test"));
        await viewModel.ImportAsync(plugin);
        var mod = viewModel.Mods.Single();

        mod.Enabled = true;
        _dialogs.Confirm = false;
        await viewModel.ToggleCommand.ExecuteAsync(mod);

        Assert.Equal(1, _dialogs.Confirmations);
        Assert.False(viewModel.Mods.Single().Enabled);
    }
}
