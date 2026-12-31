using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using REModManager.App.Services;
using REModManager.App.ViewModels;
using REModManager.App.Views;
using REModManager.Core.Mods;
using REModManager.Core.Tests;
using REModManager.Infrastructure.Games;
using REModManager.Infrastructure.Storage;
using REModManager.Rescript;

namespace REModManager.App.Tests;

public sealed class RescriptUiTests : IDisposable
{
    private static readonly byte[] OnePixelPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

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

    private string BuildRescript(string archiveName, string version, string? game = "resident-evil-6", string? executable = "BH6.exe")
    {
        var folder = Directory.CreateDirectory(Path.Combine(_root, "pkg", $"{archiveName}-{version}")).FullName;
        File.WriteAllText(
            Path.Combine(folder, RescriptYaml.FileName),
            RescriptYaml.Serialize(new RescriptManifest("GoreMod", version, "preview.png", "gore.ini", ConfigTarget.Plugin, $"Release {version}", game, executable)));
        File.WriteAllBytes(Path.Combine(folder, "dinput8.dll"), TestPe.Build(payload: $"gore-{version}"));
        File.WriteAllBytes(Path.Combine(folder, "preview.png"), OnePixelPng);
        File.WriteAllBytes(Path.Combine(folder, "shot2.png"), OnePixelPng);
        File.WriteAllText(Path.Combine(folder, "gore.ini"), "[General]\nenabled = true\nport = 7766\n");

        var output = Path.Combine(_root, archiveName);
        RescriptPackage.Pack(folder, output, overwrite: true);
        return output;
    }

    [AvaloniaFact]
    public async Task DroppingRescriptShowsPreviewAndPromptsOnUpgradeAndDowngrade()
    {
        var (_, viewModel, game) = await OpenPreparedAsync();
        var v1 = BuildRescript("Gore-1.0.rescript", "1.0.0");
        var v2 = BuildRescript("Gore-2.0.rescript", "2.0.0");

        await viewModel.ImportDroppedFileAsync(v1);
        Dispatcher.UIThread.RunJobs();

        var mod = Assert.Single(viewModel.Mods);
        Assert.Equal("GoreMod", mod.Name);
        Assert.Equal("1.0.0", mod.Version);
        Assert.Equal("Release 1.0.0", mod.Description);
        Assert.True(mod.HasDescription);
        Assert.True(mod.HasPreview);
        Assert.True(mod.HasGallery);
        Assert.True(mod.HasMultipleGalleryImages);
        Assert.Equal("1 / 2", mod.GalleryPositionText);
        mod.NextImageCommand.Execute(null);
        Assert.Equal("2 / 2", mod.GalleryPositionText);
        mod.PreviousImageCommand.Execute(null);
        Assert.Equal("1 / 2", mod.GalleryPositionText);
        Assert.True(File.Exists(Path.Combine(game, "scripts", "001-goremod", "GoreMod.asi")));

        _dialogs.Confirm = false;
        await viewModel.ImportDroppedFileAsync(v2);
        Assert.Equal(1, _dialogs.Confirmations);
        Assert.Equal("1.0.0", Assert.Single(viewModel.Mods).Version);

        _dialogs.Confirm = true;
        await viewModel.ImportDroppedFileAsync(v2);
        Assert.Equal(2, _dialogs.Confirmations);
        Assert.Equal("2.0.0", Assert.Single(viewModel.Mods).Version);

        _dialogs.Confirm = false;
        await viewModel.ImportDroppedFileAsync(v1);
        Assert.Equal(3, _dialogs.Confirmations);
        Assert.Equal("2.0.0", Assert.Single(viewModel.Mods).Version);
    }

    [AvaloniaFact]
    public void ConfigWindowTogglesBooleansAndPreservesOtherSettings()
    {
        Directory.CreateDirectory(_root);
        var iniPath = Path.Combine(_root, "test.ini");
        File.WriteAllText(iniPath, "; keep\n[General]\nenabled = true\ntuner_web_port = 7766\nhot_reload = false\n");

        var owner = new Window();
        owner.Show();
        var configWindow = new ConfigWindow("Edit test.ini", iniPath);
        var result = configWindow.ShowDialog<bool>(owner);
        Dispatcher.UIThread.RunJobs();

        var checkboxes = configWindow.GetVisualDescendants().OfType<CheckBox>().ToList();
        Assert.Equal(2, checkboxes.Count);
        checkboxes[0].IsChecked = false;
        checkboxes[1].IsChecked = true;

        configWindow.FindControl<Button>("SaveButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.True(result.Result);
        var saved = File.ReadAllText(iniPath);
        Assert.Contains("; keep", saved);
        Assert.Contains("enabled = false", saved);
        Assert.Contains("tuner_web_port = 7766", saved);
        Assert.Contains("hot_reload = true", saved);
        owner.Close();
    }

    [AvaloniaFact]
    public async Task UnsignedAndMismatchedRescriptsShowExpectedWarnings()
    {
        var (_, viewModel, _) = await OpenPreparedAsync();
        var unsigned = BuildRescript("Unsigned.rescript", "1.0.0", game: null, executable: null);
        _dialogs.Confirm = false;

        await viewModel.ImportDroppedFileAsync(unsigned);
        Assert.Equal(1, _dialogs.Confirmations);
        Assert.False(_dialogs.LastConfirmDestructive);
        Assert.Contains("does not have an executable signature", _dialogs.LastConfirmMessage);
        Assert.Empty(viewModel.Mods);

        var wrongGame = BuildRescript("Wrong.rescript", "1.0.0", game: "resident-evil-revelations-2", executable: "rerev2.exe");
        await viewModel.ImportDroppedFileAsync(wrongGame);
        Assert.Equal(2, _dialogs.Confirmations);
        Assert.True(_dialogs.LastConfirmDestructive);
        Assert.Contains("probably not work with your game", _dialogs.LastConfirmMessage);
        Assert.Empty(viewModel.Mods);

        _dialogs.Confirm = true;
        await viewModel.ImportDroppedFileAsync(wrongGame);
        Assert.Single(viewModel.Mods);
        Assert.True(viewModel.Mods.Single().HasWarning);
    }
}
