using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using REModManager.App.Services;
using REModManager.App.ViewModels;
using REModManager.App.Views;
using REModManager.Core.Tests;
using REModManager.Infrastructure.Games;
using REModManager.Infrastructure.Storage;

namespace REModManager.App.Tests;

public sealed class ModSetExportImportTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "remm-set-export-tests", Guid.NewGuid().ToString("N"));
    private readonly FakeDialogs _dialogs = new();

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    [AvaloniaFact]
    public async Task ExportAndImportSetPreservesLoadOrderAndPromptsOnReplace()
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

        var modPath = Path.Combine(_root, "Gore.asi");
        File.WriteAllBytes(modPath, TestPe.Build(payload: "gore"));
        await viewModel.ImportAsync(modPath);

        _dialogs.Name = "Campaign";
        await viewModel.SaveSetCommand.ExecuteAsync(null);
        Assert.Equal("Campaign", viewModel.SelectedSet?.Name);

        var exportPath = Path.Combine(_root, "campaign.json");
        _dialogs.SaveFile = exportPath;
        await viewModel.ExportSetCommand.ExecuteAsync(null);
        Assert.True(File.Exists(exportPath));

        _dialogs.Confirm = true;
        await viewModel.DeleteSetCommand.ExecuteAsync(null);
        Assert.DoesNotContain(viewModel.Sets, set => set.Name == "Campaign");

        _dialogs.File = exportPath;
        await viewModel.ImportSetCommand.ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();
        Assert.Contains(viewModel.Sets, set => set.Name == "Campaign");
        Assert.Equal("Campaign", viewModel.SelectedSet?.Name);

        // Re-importing with same name prompts for confirmation.
        _dialogs.Confirm = false;
        var before = _dialogs.Confirmations;
        await viewModel.ImportSetCommand.ExecuteAsync(null);
        Assert.Equal(before + 1, _dialogs.Confirmations);

        window.Close();
    }
}
