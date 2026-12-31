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

        Assert.Equal(6, mainVm.GameSelectorItems.Count);
        Assert.DoesNotContain(mainVm.GameSelectorItems, item => item.IsSeparator);

        _dialogs.NewGame = result;
        await mainVm.AddGameCommand.ExecuteAsync(null);
        while (mainVm.IsBusy) await Task.Delay(10, TestContext.Current.CancellationToken);

        Assert.Equal("my-x64-game", mainVm.SelectedGame?.Id);
        Assert.Equal("my-x64-game", mainVm.SelectedGameItem?.Profile?.Id);
        Assert.Equal(8, mainVm.GameSelectorItems.Count);
        Assert.True(mainVm.GameSelectorItems[6].IsSeparator);
        Assert.Equal("my-x64-game", mainVm.GameSelectorItems[7].Profile?.Id);
        Assert.True(File.Exists(Path.Combine(paths.Profiles, "my-x64-game.json")));
        Assert.True(mainVm.NeedsPreparation);
        Assert.True(mainVm.CanManageSelectedGame);

        // Edit custom game (including SteamAppId) and preserve id.
        var editVm = new AddGameViewModel(_dialogs, new PeInspector(), ["resident-evil-6", "my-x64-game"], result.Profile, gameDir);
        Assert.True(editVm.IsEditing);
        editVm.SteamAppId = "21690";
        editVm.ProxyDll = "version.dll";
        var edited = editVm.TryBuildResult();
        Assert.NotNull(edited);
        Assert.Equal("my-x64-game", edited.Profile.Id);
        Assert.Equal(21690, edited.Profile.SteamAppId);
        Assert.Equal("version.dll", edited.Profile.ProxyDll);

        _dialogs.NewGame = edited;
        await mainVm.EditGameCommand.ExecuteAsync(null);
        while (mainVm.IsBusy) await Task.Delay(10, TestContext.Current.CancellationToken);
        Assert.Equal("version.dll", mainVm.SelectedGame?.ProxyDll);

        // Remove custom game.
        _dialogs.Confirm = true;
        await mainVm.RemoveGameCommand.ExecuteAsync(null);
        while (mainVm.IsBusy) await Task.Delay(10, TestContext.Current.CancellationToken);
        Assert.False(File.Exists(Path.Combine(paths.Profiles, "my-x64-game.json")));
        Assert.DoesNotContain(mainVm.Games, game => game.Id == "my-x64-game");
        Assert.Equal(6, mainVm.GameSelectorItems.Count);
        Assert.DoesNotContain(mainVm.GameSelectorItems, item => item.IsSeparator);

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
