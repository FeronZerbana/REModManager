using System.Security.Cryptography;
using REModManager.Core.Common;
using REModManager.Core.Games;
using REModManager.Core.Loader;
using REModManager.Core.Mods;
using REModManager.Infrastructure.Games;

namespace REModManager.Core.Tests;

public sealed class LoaderTests : IDisposable
{
    private readonly Sandbox _sandbox = new();

    public void Dispose() => _sandbox.Dispose();

    private LoaderCondition Condition() =>
        _sandbox.Loader.GetStatus(_sandbox.Profile, _sandbox.Game, null).Condition;

    [Fact]
    public void DetectsMissingForeignAndWrongArchitecture()
    {
        Assert.Equal(LoaderCondition.Missing, Condition());

        Sandbox.Write(_sandbox.Game, "dinput8.dll", Sandbox.PluginDll("some mod"));
        Assert.Equal(LoaderCondition.ForeignDll, Condition());

        Sandbox.Write(_sandbox.Game, "dinput8.dll", Sandbox.LoaderDll(x64: true));
        Assert.Equal(LoaderCondition.WrongArchitecture, Condition());
    }

    [Fact]
    public void InstallingFromAnArchiveBacksUpTheReplacedDll()
    {
        Sandbox.Write(_sandbox.Game, "dinput8.dll", Sandbox.PluginDll("old proxy mod"));
        var zip = _sandbox.Zip("loader.zip", ("dinput8.dll", Sandbox.LoaderDll()));

        var backup = _sandbox.Loader.InstallFromFile(_sandbox.Profile, _sandbox.Game, zip);

        Assert.Equal(LoaderCondition.Installed, Condition());
        Assert.Equal(Sandbox.PluginDll("old proxy mod"), File.ReadAllBytes(backup!));
    }

    [Fact]
    public void RefusesA64BitLoaderAndNonLoaderDlls()
    {
        var wrong = _sandbox.Source("x64.dll", Sandbox.LoaderDll(x64: true));
        var other = _sandbox.Source("other.dll", Sandbox.PluginDll("x"));

        Assert.Throws<ModManagerException>(() => _sandbox.Loader.InstallFromFile(_sandbox.Profile, _sandbox.Game, wrong));
        Assert.Throws<ModManagerException>(() => _sandbox.Loader.InstallFromFile(_sandbox.Profile, _sandbox.Game, other));
        Assert.False(_sandbox.InGame("dinput8.dll"));
    }

    [Fact]
    public async Task ADownloadWithTheWrongChecksumIsNotInstalled()
    {
        _sandbox.Download = File.ReadAllBytes(_sandbox.Zip("loader.zip", ("dinput8.dll", Sandbox.LoaderDll())));
        _sandbox.Release = _sandbox.Release with { Sha256 = new string('0', 64) };

        await Assert.ThrowsAsync<ModManagerException>(() =>
            _sandbox.Loader.InstallLatestAsync(_sandbox.Profile, _sandbox.Game, TestContext.Current.CancellationToken));
        Assert.False(_sandbox.InGame("dinput8.dll"));

        _sandbox.Release = _sandbox.Release with { Sha256 = Convert.ToHexStringLower(SHA256.HashData(_sandbox.Download)) };
        await _sandbox.Loader.InstallLatestAsync(_sandbox.Profile, _sandbox.Game, TestContext.Current.CancellationToken);
        Assert.Equal(LoaderCondition.Installed, Condition());
    }

    [Fact]
    public void BuiltInProfilesIncludeResidentEvil6AndRevelations2()
    {
        var loaded = new GameProfileStore(_sandbox.Paths).Load();
        Assert.Empty(loaded.Errors);

        var re6 = Assert.Single(loaded.Profiles, profile => profile.Id == "resident-evil-6");
        Assert.Equal("BH6.exe", re6.Executable);

        var rer2 = Assert.Single(loaded.Profiles, profile => profile.Id == "resident-evil-revelations-2");
        Assert.Equal("Resident Evil Revelations 2", rer2.Name);
        Assert.Equal("rerev2.exe", rer2.Executable);
        Assert.Equal(BinaryArchitecture.X86, rer2.Architecture);
        Assert.Equal("dinput8.dll", rer2.ProxyDll);
        Assert.Equal("scripts", rer2.PluginFolder);
        Assert.Equal(287290, rer2.SteamAppId);
    }

    [Fact]
    public void InstallingBundledLoaderInstallsOfflineAndCreatesPluginFolder()
    {
        Assert.True(_sandbox.Loader.HasBundled(BinaryArchitecture.X86));

        var backup = _sandbox.Loader.InstallBundled(_sandbox.Profile, _sandbox.Game);

        Assert.Null(backup);
        Assert.Equal(LoaderCondition.Installed, Condition());
        Assert.True(Directory.Exists(_sandbox.GameFile("scripts")));
    }

    [Fact]
    public void EnsurePluginFolderCreatesFolderAndRefusesWhileRunning()
    {
        _sandbox.GameRunning = true;
        Assert.Throws<ModManagerException>(() => _sandbox.Loader.EnsurePluginFolder(_sandbox.Profile, _sandbox.Game));

        _sandbox.GameRunning = false;
        _sandbox.Loader.EnsurePluginFolder(_sandbox.Profile, _sandbox.Game);
        Assert.True(Directory.Exists(_sandbox.GameFile("scripts")));
    }

    [Fact]
    public void AdoptingForeignProxyMovesItToChainedSlotAndInstallsLoader()
    {
        var foreignBytes = Sandbox.PluginDll("coop proxy");
        Sandbox.Write(_sandbox.Game, "dinput8.dll", foreignBytes);

        var result = _sandbox.Manager.AdoptForeignProxy(_sandbox.Profile, _sandbox.Game, _sandbox.Loader);

        Assert.Equal(DeploymentMode.ChainedProxy, result.Mod.Manifest.Mode);
        Assert.Equal(foreignBytes, File.ReadAllBytes(result.BackupPath));
        Assert.Equal(foreignBytes, File.ReadAllBytes(_sandbox.GameFile("dinput8Hooked.dll")));
        Assert.Equal(LoaderCondition.Installed, Condition());
        Assert.True(Directory.Exists(_sandbox.GameFile("scripts")));
        Assert.True(_sandbox.Overview().IsReady);
    }

    [Fact]
    public void AdoptingForeignProxyRefusesWhenChainedDllAlreadyExists()
    {
        var foreignBytes = Sandbox.PluginDll("coop proxy");
        Sandbox.Write(_sandbox.Game, "dinput8.dll", foreignBytes);
        Sandbox.Write(_sandbox.Game, "dinput8Hooked.dll", Sandbox.PluginDll("existing chained"));

        Assert.Throws<ModManagerException>(() =>
            _sandbox.Manager.AdoptForeignProxy(_sandbox.Profile, _sandbox.Game, _sandbox.Loader));
        Assert.Equal(foreignBytes, File.ReadAllBytes(_sandbox.GameFile("dinput8.dll")));
    }
}
