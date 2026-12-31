using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using REModManager.App.Services;
using REModManager.App.ViewModels;
using REModManager.App.Views;
using REModManager.Core.Games;
using REModManager.Core.Mods;
using REModManager.Core.Tests;
using REModManager.Infrastructure.Games;
using REModManager.Infrastructure.Storage;
using REModManager.Rescript;

namespace REModManager.App.Tests;

public sealed class QualityOfLifeTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "remm-tests", Guid.NewGuid().ToString("N"));
    private readonly FakeDialogs _dialogs = new();

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private sealed class FakeProcessProbe : IGameProcessProbe
    {
        public bool Running { get; set; }

        public bool IsRunning(GameProfile profile) => Running;
    }

    private async Task<(MainWindow, MainViewModel)> OpenPreparedAsync(IGameProcessProbe? probe = null)
    {
        var game = Directory.CreateDirectory(Path.Combine(_root, "game", "scripts")).Parent!.FullName;
        File.WriteAllBytes(Path.Combine(game, "BH6.exe"), TestPe.Build());
        File.WriteAllBytes(Path.Combine(game, "dinput8.dll"), TestPe.Build(false, "loader", "IsUltimateASILoader"));
        var paths = new DataPaths(Path.Combine(_root, "data"));
        new SettingsStore(paths).Save(new AppSettings { SelectedGameId = "resident-evil-6", GamePaths = { ["resident-evil-6"] = game } });

        var services = AppServices.Create(paths, new SteamLocator(() => []));
        if (probe is not null) services = services with { Processes = probe };

        var viewModel = new MainViewModel(services, _dialogs);
        var window = new MainWindow { DataContext = viewModel };
        window.Show();
        await viewModel.InitializeAsync();
        while (viewModel.IsBusy) await Task.Delay(10, TestContext.Current.CancellationToken);
        Dispatcher.UIThread.RunJobs();
        return (window, viewModel);
    }

    private string BuildRescript(string archiveName, string name, string description)
    {
        var folder = Directory.CreateDirectory(Path.Combine(_root, "pkg", name)).FullName;
        File.WriteAllText(
            Path.Combine(folder, RescriptYaml.FileName),
            RescriptYaml.Serialize(new RescriptManifest(name, "1.0.0", null, null, ConfigTarget.Plugin, description, "resident-evil-6", "BH6.exe")));
        File.WriteAllBytes(Path.Combine(folder, "dinput8.dll"), TestPe.Build(payload: name));

        var output = Path.Combine(_root, archiveName);
        RescriptPackage.Pack(folder, output, overwrite: true);
        return output;
    }

    [AvaloniaFact]
    public void ConfigWindowFiltersByKeyAndSectionWhilePreservingChanges()
    {
        Directory.CreateDirectory(_root);
        var iniPath = Path.Combine(_root, "settings.ini");
        File.WriteAllText(iniPath, "[General]\nenabled = true\nhot_reload = false\n\n[Audio]\nmute_music = false\nport = 7766\n");

        var owner = new Window();
        owner.Show();
        var configWindow = new ConfigWindow("Edit settings.ini", iniPath);
        var result = configWindow.ShowDialog<bool>(owner);
        Dispatcher.UIThread.RunJobs();

        var filterBox = configWindow.FindControl<TextBox>("FilterBox")!;
        var entriesScroll = configWindow.FindControl<ScrollViewer>("EntriesScroll")!;
        var emptyText = configWindow.FindControl<TextBlock>("EmptyText")!;

        Assert.True(filterBox.IsVisible);
        Assert.Equal(3, configWindow.GetVisualDescendants().OfType<CheckBox>().Count());

        filterBox.Text = "hot";
        Dispatcher.UIThread.RunJobs();
        var hotReload = Assert.Single(configWindow.GetVisualDescendants().OfType<CheckBox>());
        Assert.Equal("hot_reload", hotReload.Content);
        hotReload.IsChecked = true;

        filterBox.Text = "audio";
        Dispatcher.UIThread.RunJobs();
        var muteMusic = Assert.Single(configWindow.GetVisualDescendants().OfType<CheckBox>());
        Assert.Equal("mute_music", muteMusic.Content);
        muteMusic.IsChecked = true;

        filterBox.Text = "missing";
        Dispatcher.UIThread.RunJobs();
        Assert.False(entriesScroll.IsVisible);
        Assert.True(emptyText.IsVisible);
        Assert.Equal("No settings match the filter.", emptyText.Text);

        filterBox.Text = string.Empty;
        Dispatcher.UIThread.RunJobs();
        Assert.True(entriesScroll.IsVisible);
        Assert.False(emptyText.IsVisible);
        var all = configWindow.GetVisualDescendants().OfType<CheckBox>().ToList();
        Assert.Equal(3, all.Count);
        Assert.Equal(true, all.Single(box => (string?)box.Content == "hot_reload").IsChecked);
        Assert.Equal(true, all.Single(box => (string?)box.Content == "mute_music").IsChecked);

        configWindow.FindControl<Button>("SaveButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.True(result.Result);
        var saved = File.ReadAllText(iniPath);
        Assert.Contains("enabled = true", saved);
        Assert.Contains("hot_reload = true", saved);
        Assert.Contains("mute_music = true", saved);
        Assert.Contains("port = 7766", saved);
        owner.Close();
    }

    [AvaloniaFact]
    public void ConfigWindowHidesFilterBoxWhenNoEditableSettingsExist()
    {
        Directory.CreateDirectory(_root);
        var iniPath = Path.Combine(_root, "empty.ini");
        File.WriteAllText(iniPath, "; comments only\n[General]\n");

        var owner = new Window();
        owner.Show();
        var configWindow = new ConfigWindow("Edit empty.ini", iniPath);
        _ = configWindow.ShowDialog<bool>(owner);
        Dispatcher.UIThread.RunJobs();

        Assert.False(configWindow.FindControl<TextBox>("FilterBox")!.IsVisible);
        Assert.False(configWindow.FindControl<Button>("SaveButton")!.IsEnabled);
        var emptyText = configWindow.FindControl<TextBlock>("EmptyText")!;
        Assert.True(emptyText.IsVisible);
        Assert.Contains("No editable settings were found", emptyText.Text);
        configWindow.Close();
        owner.Close();
    }

    [AvaloniaFact]
    public void ConfigWindowEditsNumbersAndTextAndRejectsInvalidNumbers()
    {
        Directory.CreateDirectory(_root);
        var iniPath = Path.Combine(_root, "typed.ini");
        File.WriteAllText(iniPath, "; keep\n[General]\nport = 7766\nmode = auto\n");

        var owner = new Window();
        owner.Show();
        var configWindow = new ConfigWindow("Edit typed.ini", iniPath);
        var result = configWindow.ShowDialog<bool>(owner);
        Dispatcher.UIThread.RunJobs();

        var boxes = configWindow.GetVisualDescendants().OfType<TextBox>()
            .Where(box => box.Name != "FilterBox")
            .ToList();
        Assert.Equal(2, boxes.Count);

        boxes[0].Text = "not-a-number";
        configWindow.FindControl<Button>("SaveButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        var errorText = configWindow.FindControl<TextBlock>("ErrorText")!;
        Assert.True(errorText.IsVisible);
        Assert.Contains("Invalid number", errorText.Text);
        Assert.False(result.IsCompleted);

        boxes[0].Text = "8888";
        boxes[1].Text = "manual";
        configWindow.FindControl<Button>("SaveButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.True(result.Result);
        var saved = File.ReadAllText(iniPath);
        Assert.Contains("; keep", saved);
        Assert.Contains("port = 8888", saved);
        Assert.Contains("mode = manual", saved);
        owner.Close();
    }

    [AvaloniaFact]
    public async Task MainWindowFiltersModsByNameIdAndDescription()
    {
        var (window, viewModel) = await OpenPreparedAsync();
        await viewModel.ImportDroppedFileAsync(BuildRescript("gore.rescript", "GoreMod", "Blood tweaks"));
        await viewModel.ImportDroppedFileAsync(BuildRescript("cam.rescript", "CameraFix", "Wide FOV camera"));
        Dispatcher.UIThread.RunJobs();

        var filterBox = window.FindControl<TextBox>("ModFilterBox")!;
        var modList = window.FindControl<ListBox>("ModList")!;
        Assert.Equal(2, viewModel.FilteredMods.Count);
        Assert.Equal(2, modList.ItemCount);
        Assert.False(viewModel.HasNoFilterMatches);

        filterBox.Text = "gore";
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("GoreMod", Assert.Single(viewModel.FilteredMods).Name);
        Assert.Equal(1, modList.ItemCount);

        viewModel.ModFilter = "fov";
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("CameraFix", Assert.Single(viewModel.FilteredMods).Name);

        viewModel.ModFilter = "camerafix";
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("CameraFix", Assert.Single(viewModel.FilteredMods).Name);

        viewModel.ModFilter = "nonexistent";
        Dispatcher.UIThread.RunJobs();
        Assert.Empty(viewModel.FilteredMods);
        Assert.Equal(2, viewModel.Mods.Count);
        Assert.False(viewModel.HasNoMods);
        Assert.True(viewModel.HasNoFilterMatches);

        filterBox.Text = string.Empty;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(2, viewModel.FilteredMods.Count);
        Assert.False(viewModel.HasNoFilterMatches);
    }

    [AvaloniaFact]
    public async Task LaunchButtonReflectsRunningStateAndDisablesWhileRunning()
    {
        var probe = new FakeProcessProbe { Running = false };
        var (window, viewModel) = await OpenPreparedAsync(probe);
        var launchButton = window.FindControl<Button>("LaunchButton")!;

        Assert.False(viewModel.IsGameRunning);
        Assert.Equal("Launch", viewModel.LaunchButtonText);
        Assert.True(viewModel.CanLaunchGame);
        Assert.Equal("Launch", launchButton.Content);
        Assert.True(launchButton.IsEnabled);

        probe.Running = true;
        viewModel.UpdateRunningState();
        Dispatcher.UIThread.RunJobs();

        Assert.True(viewModel.IsGameRunning);
        Assert.Equal("Running", viewModel.LaunchButtonText);
        Assert.False(viewModel.CanLaunchGame);
        Assert.Equal("Running", launchButton.Content);
        Assert.False(launchButton.IsEnabled);

        probe.Running = false;
        viewModel.UpdateRunningState();
        Dispatcher.UIThread.RunJobs();

        Assert.False(viewModel.IsGameRunning);
        Assert.Equal("Launch", viewModel.LaunchButtonText);
        Assert.True(viewModel.CanLaunchGame);
        Assert.Equal("Launch", launchButton.Content);
        Assert.True(launchButton.IsEnabled);
    }
}
