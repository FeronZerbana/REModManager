using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using REModManager.App.Services;
using REModManager.App.ViewModels;
using REModManager.App.Views;
using REModManager.Core.Mods;
using REModManager.Core.Tests;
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
    public async Task InspectorLoadsEditsBrowsesInPackageDirAndSaves()
    {
        var package = BuildPackage();
        var newPng = Path.Combine(_root, "custom_preview.png");
        File.WriteAllBytes(newPng, OnePixelPng);
        var newIni = Path.Combine(_root, "custom.ini");
        File.WriteAllText(newIni, "[General]\nenabled = false\n");

        var viewModel = new RescriptInspectorViewModel(package, _dialogs);
        var window = new RescriptInspectorWindow { DataContext = viewModel };
        window.Show();
        viewModel.Load();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("DemoMod", viewModel.Name);
        Assert.Equal("1.0.0", viewModel.Version);
        Assert.Equal("Initial", viewModel.Description);
        Assert.True(viewModel.HasPreview);
        Assert.False(viewModel.HasUnsavedChanges);

        _dialogs.File = newPng;
        await viewModel.BrowsePreviewImageCommand.ExecuteAsync(null);
        Assert.Equal(_root, _dialogs.LastStartFolder);
        Assert.Equal("custom_preview.png", viewModel.PreviewImage);

        _dialogs.File = newIni;
        await viewModel.BrowseConfigCommand.ExecuteAsync(null);
        Assert.Equal(_root, _dialogs.LastStartFolder);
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

        var saved = RescriptPackage.ReadManifest(package);
        Assert.Equal("DemoModPro", saved.Name);
        Assert.Equal("2.1.0", saved.Version);
        Assert.Equal("Updated description", saved.Description);
        Assert.Equal("custom_preview.png", saved.PreviewImage);
        Assert.Equal("custom.ini", saved.Config);
        Assert.Equal(ConfigTarget.Root, saved.ConfigTarget);

        window.Close();
    }
}
