using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using REModManager.App.Services;
using REModManager.App.ViewModels;
using REModManager.App.Views;
using REModManager.Core.Tests;
using REModManager.Infrastructure.Games;
using REModManager.Infrastructure.Storage;

namespace REModManager.App.Tests;

public sealed class DragDropImportTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "remm-tests", Guid.NewGuid().ToString("N"));
    private readonly FakeDialogs _dialogs = new();

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private async Task<(MainWindow, MainViewModel, string)> OpenPreparedAsync()
    {
        var game = Directory.CreateDirectory(Path.Combine(_root, "game", "scripts")).Parent!.FullName;
        File.WriteAllBytes(Path.Combine(game, "BH6.exe"), TestPe.Build());
        File.WriteAllBytes(Path.Combine(game, "dinput8.dll"), TestPe.Build(false, "loader", "IsUltimateASILoader"));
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
    public async Task DroppingADllPromptsForNameRenamesToAsiAndDeploys()
    {
        var (_, viewModel, game) = await OpenPreparedAsync();
        var dll = Path.Combine(_root, "dinput8.dll");
        File.WriteAllBytes(dll, TestPe.Build(payload: "gore"));
        _dialogs.Name = "GoreMod";

        await viewModel.ImportDroppedDllAsync(dll);
        Dispatcher.UIThread.RunJobs();

        var mod = Assert.Single(viewModel.Mods);
        Assert.Equal("GoreMod", mod.Name);
        Assert.True(mod.Enabled);
        Assert.True(File.Exists(Path.Combine(game, "scripts", "001-goremod", "GoreMod.asi")));
        Assert.False(viewModel.MessageIsError);
    }

    [AvaloniaFact]
    public async Task CancellingTheNamePromptImportsNothing()
    {
        var (_, viewModel, _) = await OpenPreparedAsync();
        var dll = Path.Combine(_root, "dinput8.dll");
        File.WriteAllBytes(dll, TestPe.Build(payload: "gore"));
        _dialogs.Name = null;

        await viewModel.ImportDroppedDllAsync(dll);

        Assert.Empty(viewModel.Mods);
    }

    [AvaloniaFact]
    public async Task DroppingANonDllOrInvalidNameReportsAnError()
    {
        var (_, viewModel, _) = await OpenPreparedAsync();
        var txt = Path.Combine(_root, "notes.txt");
        File.WriteAllText(txt, "hello");

        await viewModel.ImportDroppedDllAsync(txt);
        Assert.True(viewModel.MessageIsError);
        Assert.Empty(viewModel.Mods);

        var dll = Path.Combine(_root, "dinput8.dll");
        File.WriteAllBytes(dll, TestPe.Build(payload: "gore"));
        _dialogs.Name = "bad/name";

        await viewModel.ImportDroppedDllAsync(dll);
        Assert.True(viewModel.MessageIsError);
        Assert.Empty(viewModel.Mods);
    }
}
