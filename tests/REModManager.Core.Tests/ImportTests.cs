using REModManager.Core.Common;

namespace REModManager.Core.Tests;

public sealed class ImportTests : IDisposable
{
    private readonly Sandbox _sandbox = new();

    public void Dispose() => _sandbox.Dispose();

    private Core.Mods.LibraryMod Import(string source) =>
        _sandbox.Manager.Import(_sandbox.Profile, _sandbox.Game, source);

    [Fact]
    public void ArchivesKeepThePluginFolderAndSkipABundledLoader()
    {
        var zip = _sandbox.Zip("Pack.zip",
            ("dinput8.dll", Sandbox.LoaderDll()),
            ("scripts/Mod.asi", Sandbox.PluginDll("mod")),
            ("scripts/Mod.ini", "a=1"u8.ToArray()),
            ("scripts/data/table.bin", [1, 2]),
            ("readme.txt", [3]));

        var mod = Import(zip);

        Assert.Equal("Mod.asi", mod.Manifest.EntryFile);
        Assert.Equal(["data/table.bin", "Mod.asi", "Mod.ini"], mod.Files.Select(file => file.Path));
    }

    [Fact]
    public void FileNamesMentionedByThePluginAreRememberedAsCompanions()
    {
        var mod = Import(_sandbox.Source("Gore.asi", Sandbox.PluginDll("open re6_gore_deaths.ini and re6_goremod.log")));

        Assert.Equal(["re6_goremod.log", "re6_gore_deaths.ini"], mod.Manifest.CompanionFiles);
    }

    [Theory]
    [InlineData("../escape.asi")]
    [InlineData("C:/escape.asi")]
    [InlineData("folder/../../escape.asi")]
    public void ArchivePathsThatLeaveTheFolderAreRejected(string entry)
    {
        var zip = _sandbox.Zip("bad.zip", (entry, Sandbox.PluginDll("x")));

        Assert.Throws<ModManagerException>(() => Import(zip));
        Assert.Empty(_sandbox.Overview().Mods);
    }

    [Fact]
    public void A64BitPluginIsRejectedForA32BitGame() =>
        Assert.Throws<ModManagerException>(() => Import(_sandbox.Source("Big.asi", Sandbox.PluginDll("x", x64: true))));

    [Fact]
    public void AssetModsAreRejected()
    {
        var zip = _sandbox.Zip("asset.zip", ("x.asi", Sandbox.PluginDll("x")), ("nativePC/arc/a.arc", [1]));

        Assert.Throws<ModManagerException>(() => Import(zip));
    }

    [Fact]
    public void ArchivesWithSeveralPluginsAreRejected()
    {
        var zip = _sandbox.Zip("two.zip", ("a.asi", Sandbox.PluginDll("a")), ("b.asi", Sandbox.PluginDll("b")));

        Assert.Throws<ModManagerException>(() => Import(zip));
    }
}
