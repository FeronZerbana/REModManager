using System.Security.Cryptography;
using REModManager.Core.Common;
using REModManager.Core.Loader;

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
}
