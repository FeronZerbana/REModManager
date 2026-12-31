using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using REModManager.App.Services;
using REModManager.App.ViewModels;
using REModManager.App.Views;
using REModManager.Core.Tests;
using REModManager.Infrastructure;
using REModManager.Infrastructure.Games;
using REModManager.Infrastructure.Storage;

[assembly: AvaloniaTestApplication(typeof(REModManager.App.Tests.TestAppBuilder))]

namespace REModManager.App.Tests;

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
}

internal sealed class FakeDialogs : IDialogs
{
    public bool Confirm { get; set; }

    public int Confirmations { get; private set; }

    public bool LastConfirmDestructive { get; private set; }

    public string? LastConfirmMessage { get; private set; }

    public DialogChoice Choice { get; set; } = DialogChoice.Cancel;

    public int Choices { get; private set; }

    public string? Name { get; set; }

    public string? File { get; set; }

    public string? SaveFile { get; set; }

    public string? LastStartFolder { get; private set; }

    public Task<string?> PickFileAsync(string title, string startFolder, params string[] patterns)
    {
        LastStartFolder = startFolder;
        return Task.FromResult(File);
    }

    public Task<string?> SaveFileAsync(string title, string suggestedFileName, string extension, string fileTypeName) =>
        Task.FromResult(SaveFile);

    public Task<string?> PickFolderAsync(string title) => Task.FromResult<string?>(null);

    public Task<bool> ConfirmAsync(string title, string message, string confirmLabel, bool isDestructive = false)
    {
        Confirmations++;
        LastConfirmDestructive = isDestructive;
        LastConfirmMessage = message;
        return Task.FromResult(Confirm);
    }

    public Task<DialogChoice> ChooseAsync(string title, string message, string primaryLabel, string secondaryLabel, string? destructiveLabel = null)
    {
        Choices++;
        return Task.FromResult(Choice);
    }

    public AddGameResult? NewGame { get; set; }

    public Task<bool> EditConfigAsync(string title, string filePath) => Task.FromResult(false);

    public Task<AddGameResult?> AddGameAsync(
        IPeInspector inspector,
        IReadOnlyCollection<string> existingIds,
        Core.Games.GameProfile? existingProfile = null,
        string? existingGamePath = null) =>
        Task.FromResult(NewGame);

    public Task<string?> PromptAsync(string title, string message, string confirmLabel) => Task.FromResult(Name);

    public void OpenExternally(string path)
    {
    }

    public void ShowLog(string path)
    {
    }
}

public sealed class MainWindowTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "remm-tests", Guid.NewGuid().ToString("N"));
    private readonly FakeDialogs _dialogs = new();

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private async Task<(MainWindow, MainViewModel)> OpenAsync()
    {
        var game = Directory.CreateDirectory(Path.Combine(_root, "game", "scripts")).Parent!.FullName;
        File.WriteAllBytes(Path.Combine(game, "BH6.exe"), []);
        File.WriteAllBytes(Path.Combine(game, "scripts", "Manual.asi"), [1, 2, 3]);
        var paths = new DataPaths(Path.Combine(_root, "data"));
        // Without a saved path the real Steam library would be searched.
        new SettingsStore(paths).Save(new AppSettings { SelectedGameId = "resident-evil-6", GamePaths = { ["resident-evil-6"] = game } });

        var viewModel = new MainViewModel(AppServices.Create(paths, new SteamLocator(() => [])), _dialogs);
        var window = new MainWindow { DataContext = viewModel };
        window.Show();
        await viewModel.InitializeAsync();
        while (viewModel.IsBusy) await Task.Delay(10, TestContext.Current.CancellationToken);
        Dispatcher.UIThread.RunJobs();
        return (window, viewModel);
    }

    [AvaloniaFact]
    public async Task ShowsTheGameItsLoaderStateAndUnmanagedPlugins()
    {
        var (window, viewModel) = await OpenAsync();

        Assert.Equal("Resident Evil 6", viewModel.SelectedGame?.Name);
        Assert.Equal("Loader not installed", window.FindControl<TextBlock>("LoaderText")!.Text);
        Assert.Equal("scripts/Manual.asi", Assert.Single(viewModel.Unmanaged).GamePath);
        var buttons = window.GetVisualDescendants().OfType<Button>().Select(button => button.Content as string);
        Assert.Contains("Adopt...", buttons);
    }

    [AvaloniaFact]
    public async Task AdoptingAsksFirst()
    {
        var (_, viewModel) = await OpenAsync();
        var unmanaged = viewModel.Unmanaged.Single();

        await viewModel.AdoptCommand.ExecuteAsync(unmanaged);

        Assert.Equal(1, _dialogs.Confirmations);
        Assert.Empty(viewModel.Mods);
        Assert.True(File.Exists(Path.Combine(_root, "game", "scripts", "Manual.asi")));
    }

    [AvaloniaFact]
    public async Task AFailedImportIsReportedInTheStatusBar()
    {
        var (window, viewModel) = await OpenAsync();

        await viewModel.ImportAsync(Path.Combine(_root, "missing.asi"));
        Dispatcher.UIThread.RunJobs();

        Assert.True(viewModel.MessageIsError);
        Assert.Contains("does not exist", window.FindControl<TextBlock>("MessageText")!.Text);
    }

    [AvaloniaFact]
    public async Task LoadingAHookManifestListsTheHooksAndAsksBeforeReplacingThem()
    {
        var (_, viewModel) = await OpenAsync();
        var plugin = Path.Combine(_root, "Gore.asi");
        File.WriteAllBytes(plugin, TestPe.Build(payload: "gore"));
        await viewModel.ImportAsync(plugin);
        _dialogs.File = Path.Combine(_root, "hooks.json");
        File.WriteAllText(_dialogs.File, """{ "schema": 1, "hooks": [ { "address": "0x01162560" } ] }""");

        await viewModel.LoadHookManifestCommand.ExecuteAsync(null);

        Assert.Equal(0, _dialogs.Confirmations);
        Assert.Equal("0x01162560, 5 bytes", Assert.Single(viewModel.SelectedMod!.Hooks));

        File.WriteAllText(_dialogs.File, """{ "schema": 1, "hooks": [] }""");
        await viewModel.LoadHookManifestCommand.ExecuteAsync(null);

        Assert.Equal(1, _dialogs.Confirmations);
        Assert.True(viewModel.SelectedMod!.HasHooks);
    }

    [AvaloniaFact]
    public async Task ASavedSetIsSelectedAndStaysSelectedAfterAChange()
    {
        var (window, viewModel) = await OpenAsync();
        _dialogs.Name = "Campaign";

        await viewModel.SaveSetCommand.ExecuteAsync(null);
        await viewModel.ReloadCommand.ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("Campaign", viewModel.SelectedSet?.Name);
        Assert.Equal("Campaign", (window.FindControl<ComboBox>("SetSelector")!.SelectedItem as SetView)?.Name);
        Assert.Equal("Current mods match Vanilla, Campaign.", window.FindControl<TextBlock>("SetStatusText")!.Text);
        Assert.True(viewModel.CanEditSet);
    }

    [AvaloniaFact]
    public async Task DeletingASetAsksFirst()
    {
        var (_, viewModel) = await OpenAsync();
        _dialogs.Name = "Campaign";
        await viewModel.SaveSetCommand.ExecuteAsync(null);

        await viewModel.DeleteSetCommand.ExecuteAsync(null);

        Assert.Equal(1, _dialogs.Confirmations);
        Assert.Equal(["Vanilla", "Campaign"], viewModel.Sets.Select(set => set.Name));

        _dialogs.Confirm = true;
        await viewModel.DeleteSetCommand.ExecuteAsync(null);

        Assert.Equal("Vanilla", Assert.Single(viewModel.Sets).Name);
        Assert.False(viewModel.CanEditSet);
    }

    [AvaloniaFact]
    public void TheNamePromptReturnsTheTypedName()
    {
        var owner = new Window();
        owner.Show();
        var prompt = new NamePromptWindow("Save set", "Name:", "Save", 40);
        var result = prompt.ShowDialog<string?>(owner);
        Dispatcher.UIThread.RunJobs();

        prompt.FindControl<TextBox>("NameBox")!.Text = "Campaign";
        prompt.FindControl<Button>("ConfirmButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("Campaign", result.Result);
        owner.Close();
    }

    [AvaloniaFact]
    public void TheLogViewerReadsAFileThatIsStillBeingWritten()
    {
        Directory.CreateDirectory(_root);
        var path = Path.Combine(_root, "game.log");
        using var writer = new StreamWriter(new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read)) { AutoFlush = true };
        writer.Write("first line");

        var window = new LogWindow(path);
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("first line", window.FindControl<TextBox>("LogText")!.Text);
        window.Close();
    }

    [AvaloniaFact]
    public void TheLogViewerExplainsALogThatDeniesReaders()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "File sharing is only enforced on Windows.");
        Directory.CreateDirectory(_root);
        var path = Path.Combine(_root, "game.log");
        using var writer = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);

        var window = new LogWindow(path);
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Contains("without sharing it", window.FindControl<TextBox>("LogText")!.Text);
        window.Close();
    }
}
