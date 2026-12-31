using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using REModManager.App.Services;
using REModManager.App.ViewModels;
using REModManager.App.Views;
using REModManager.Core.Games;
using REModManager.Core.Tests;
using REModManager.Infrastructure.Games;
using REModManager.Infrastructure.Storage;

namespace REModManager.App.Tests;

public sealed class AddGameTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "remm-addgame-tests", Guid.NewGuid().ToString("N"));
    private readonly FakeDialogs _dialogs = new();

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    [AvaloniaFact]
    public async Task AddGameViewModelDetectsArchitectureAndFiltersProxyDlls()
    {
        var gameDir = Directory.CreateDirectory(Path.Combine(_root, "MyX64Game")).FullName;
        File.WriteAllBytes(Path.Combine(gameDir, "game64.exe"), TestPe.Build(x64: true));

        var vm = new AddGameViewModel(_dialogs, new PeInspector(), ["resident-evil-6"]);
        var window = new AddGameWindow { DataContext = vm };
        window.Show();

        vm.Name = "My X64 Game";
        vm.GameFolder = gameDir;
        vm.Executable = "game64.exe";
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(BinaryArchitecture.X64, vm.Architecture);
        Assert.Contains("bink2w64.dll", vm.AvailableProxyDlls);
        Assert.DoesNotContain("xlive.dll", vm.AvailableProxyDlls);

        vm.ProxyDll = "winmm.dll";
        var result = vm.TryBuildResult();
        Assert.NotNull(result);
        Assert.Equal("my-x64-game", result.Profile.Id);
        Assert.Equal(BinaryArchitecture.X64, result.Profile.Architecture);
        Assert.Equal("winmm.dll", result.Profile.ProxyDll);

        // Save through MainViewModel and verify persistence + auto-selection.
        var paths = new DataPaths(Path.Combine(_root, "data"));
        var mainVm = new MainViewModel(AppServices.Create(paths, new SteamLocator(() => [])), _dialogs);
        await mainVm.InitializeAsync();
        while (mainVm.IsBusy) await Task.Delay(10, TestContext.Current.CancellationToken);

        _dialogs.NewGame = result;
        await mainVm.AddGameCommand.ExecuteAsync(null);
        while (mainVm.IsBusy) await Task.Delay(10, TestContext.Current.CancellationToken);

        Assert.Equal("my-x64-game", mainVm.SelectedGame?.Id);
        Assert.True(File.Exists(Path.Combine(paths.Profiles, "my-x64-game.json")));
        Assert.True(mainVm.NeedsPreparation);

        window.Close();
    }

    [Fact]
    public void SupportedProxyDllsReflectOfficialLoaderLists()
    {
        Assert.True(SupportedProxyDlls.IsSupported(BinaryArchitecture.X86, "dinput8.dll"));
        Assert.True(SupportedProxyDlls.IsSupported(BinaryArchitecture.X86, "xlive.dll"));
        Assert.False(SupportedProxyDlls.IsSupported(BinaryArchitecture.X64, "xlive.dll"));
        Assert.True(SupportedProxyDlls.IsSupported(BinaryArchitecture.X64, "bink2w64.dll"));
        Assert.False(SupportedProxyDlls.IsSupported(BinaryArchitecture.X86, "notreal.dll"));
    }
}
