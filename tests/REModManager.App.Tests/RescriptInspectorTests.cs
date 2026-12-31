using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using REModManager.App.Services;
using REModManager.App.ViewModels;
using REModManager.App.Views;
using REModManager.Core.Mods;
using REModManager.Core.Tests;
using REModManager.Infrastructure.Games;
using REModManager.Infrastructure.Storage;
using REModManager.Rescript;

namespace REModManager.App.Tests;

public sealed class RescriptInspectorTests : IDisposable
{
    private static readonly byte[] OnePixelPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    private readonly string _root = Path.Combine(Path.GetTempPath(), "remm-inspector-tests", Guid.NewGuid().ToString("N"));
    private readonly FakeDialogs _dialogs = new();

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private string BuildPackage()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_root, "src")).FullName;
        File.WriteAllText(
            Path.Combine(folder, RescriptYaml.FileName),
            RescriptYaml.Serialize(new RescriptManifest("DemoMod", "1.0.0", "preview.png", "demo.ini", ConfigTarget.Plugin, "Initial")));
        File.WriteAllBytes(Path.Combine(folder, "dinput8.dll"), TestPe.Build(payload: "demo"));
        File.WriteAllBytes(Path.Combine(folder, "preview.png"), OnePixelPng);
        File.WriteAllBytes(Path.Combine(folder, "inside.png"), OnePixelPng);
        File.WriteAllText(Path.Combine(folder, "demo.ini"), "[General]\nenabled = true\n");

        var output = Path.Combine(_root, "DemoMod.rescript");
        RescriptPackage.Pack(folder, output, overwrite: true);
        return output;
    }

    [Fact]
    public void ParsesStartupOptionsForManagerAndInspector()
    {
        var none = StartupOptions.Parse([]);
        Assert.Null(none.RescriptFile);

        var file = Path.Combine(_root, "a.rescript");
        var onlyFile = StartupOptions.Parse([file]);
        Assert.Equal(Path.GetFullPath(file), onlyFile.RescriptFile);

        var dataDir = Path.Combine(_root, "data");
        var both = StartupOptions.Parse(["--data-dir", dataDir, file]);
        Assert.Equal(dataDir, both.DataPaths.Root);
        Assert.Equal(Path.GetFullPath(file), both.RescriptFile);
    }

    [AvaloniaFact]
    public async Task InspectorExtractsToTempDirAllowsPickingInternalAndExternalFilesAndCleansUpOnSave()
    {
        var package = BuildPackage();
        var externalIni = Path.Combine(_root, "custom.ini");
        File.WriteAllText(externalIni, "[General]\nenabled = false\n");

        using var viewModel = new RescriptInspectorViewModel(package, _dialogs);
        var window = new RescriptInspectorWindow { DataContext = viewModel };
        window.Show();
        viewModel.Load();
        Dispatcher.UIThread.RunJobs();

        var workingDir = viewModel.WorkingDirectory!;
        Assert.NotNull(workingDir);
        Assert.True(Directory.Exists(workingDir));
        Assert.True(File.Exists(Path.Combine(workingDir, "inside.png")));

        // User can also drop a brand-new file straight into the extracted temp directory.
        File.WriteAllBytes(Path.Combine(workingDir, "extra.png"), OnePixelPng);

        // Pick an image that already exists inside the extracted package folder.
        _dialogs.File = Path.Combine(workingDir, "inside.png");
        await viewModel.BrowsePreviewImageCommand.ExecuteAsync(null);
        Assert.Equal(workingDir, _dialogs.LastStartFolder);
        Assert.Equal("inside.png", viewModel.PreviewImage);

        // Pick an external INI: copied into the working directory and packed on save.
        _dialogs.File = externalIni;
        await viewModel.BrowseConfigCommand.ExecuteAsync(null);
        Assert.Equal(workingDir, _dialogs.LastStartFolder);
        Assert.Equal("custom.ini", viewModel.Config);

        viewModel.Name = "DemoModPro";
        viewModel.Version = "2.1.0";
        viewModel.Description = "Updated description";
        viewModel.ConfigTarget = ConfigTarget.Root;
        Assert.True(viewModel.HasUnsavedChanges);

        await viewModel.SaveCommand.ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();

        Assert.False(viewModel.MessageIsError);
        Assert.False(viewModel.HasUnsavedChanges);
        Assert.Null(viewModel.WorkingDirectory);
        Assert.False(Directory.Exists(workingDir));

        var saved = RescriptPackage.ReadManifest(package);
        Assert.Equal("DemoModPro", saved.Name);
        Assert.Equal("2.1.0", saved.Version);
        Assert.Equal("Updated description", saved.Description);
        Assert.Equal("inside.png", saved.PreviewImage);
        Assert.Equal("custom.ini", saved.Config);
        Assert.Equal(ConfigTarget.Root, saved.ConfigTarget);
        Assert.Contains("extra.png", RescriptPackage.ListEntries(package));

        window.Close();
    }

    [Fact]
    public void InspectorGameOptionsIncludeAllBuiltInMtFrameworkGames()
    {
        var package = BuildPackage();
        var profiles = new GameProfileStore(new DataPaths(Path.Combine(_root, "data"))).Load().Profiles;
        using var viewModel = new RescriptInspectorViewModel(package, _dialogs, profiles);

        // "(None)" + 6 built-in Resident Evil MT Framework titles
        Assert.Equal(7, viewModel.GameOptions.Count);
        Assert.Contains(viewModel.GameOptions, option => option.Id == "resident-evil-0-hd-remaster");
        Assert.Contains(viewModel.GameOptions, option => option.Id == "resident-evil-5");
        Assert.Contains(viewModel.GameOptions, option => option.Id == "resident-evil-6");
        Assert.Contains(viewModel.GameOptions, option => option.Id == "resident-evil-hd-remaster");
        Assert.Contains(viewModel.GameOptions, option => option.Id == "resident-evil-revelations");
        Assert.Contains(viewModel.GameOptions, option => option.Id == "resident-evil-revelations-2");
    }
}
