using REModManager.Core.Common;
using REModManager.Core.Mods;

namespace REModManager.Core.Tests;

public sealed class DeploymentTests : IDisposable
{
    private readonly Sandbox _sandbox = new();

    public void Dispose() => _sandbox.Dispose();

    [Fact]
    public void EnablingDeploysIntoANumberedFolderAndDisablingRemovesIt()
    {
        var id = _sandbox.ImportPlugin("Gore");

        _sandbox.Enable(id);
        Assert.True(_sandbox.InGame("scripts/001-gore/Gore.asi"));

        _sandbox.Enable(id, false);
        Assert.False(Directory.Exists(_sandbox.GameFile("scripts/001-gore")));
    }

    [Fact]
    public void ReorderingRenamesFoldersAndKeepsFilesCreatedByTheMod()
    {
        var first = _sandbox.ImportPlugin("First");
        var second = _sandbox.ImportPlugin("Second");
        _sandbox.Enable(first);
        _sandbox.Enable(second);
        Sandbox.Write(_sandbox.Game, "scripts/002-second/Second.log", "log line");

        _sandbox.Manager.Move(_sandbox.Profile, _sandbox.Game, second, -1);

        Assert.True(_sandbox.InGame("scripts/001-second/Second.asi"));
        Assert.True(_sandbox.InGame("scripts/001-second/Second.log"));
        Assert.True(_sandbox.InGame("scripts/002-first/First.asi"));
        Assert.False(Directory.Exists(_sandbox.GameFile("scripts/002-second")));
    }

    [Fact]
    public void EditedSettingsSurviveDisablingAndEnablingAgain()
    {
        Sandbox.Write(_sandbox.Sources, "Gore.ini", "chance=10");
        var id = _sandbox.ImportPlugin("Gore");
        _sandbox.Enable(id);
        File.WriteAllText(_sandbox.GameFile("scripts/001-gore/Gore.ini"), "chance=90");

        _sandbox.Enable(id, false);
        _sandbox.Enable(id);

        Assert.Equal("chance=90", File.ReadAllText(_sandbox.GameFile("scripts/001-gore/Gore.ini")));
    }

    [Fact]
    public void FilesTheManagerDidNotDeployAreLeftAlone()
    {
        Sandbox.Write(_sandbox.Game, "scripts/Manual.asi", Sandbox.PluginDll("manual"));
        Sandbox.Write(_sandbox.Game, "re6_gore.ini", "root settings");
        var id = _sandbox.ImportPlugin("Gore");

        _sandbox.Enable(id);
        _sandbox.Enable(id, false);

        Assert.True(_sandbox.InGame("scripts/Manual.asi"));
        Assert.True(_sandbox.InGame("re6_gore.ini"));
        Assert.Equal("scripts/Manual.asi", Assert.Single(_sandbox.Overview().Unmanaged).GamePath);
    }

    [Fact]
    public void AReplacedBinaryIsBackedUpInsteadOfDeleted()
    {
        var id = _sandbox.ImportPlugin("Gore");
        _sandbox.Enable(id);
        File.WriteAllBytes(_sandbox.GameFile("scripts/001-gore/Gore.asi"), Sandbox.PluginDll("updated by hand"));

        _sandbox.Enable(id, false);

        var backup = Assert.Single(Directory.GetFiles(_sandbox.Paths.Backups(_sandbox.Profile.Id)));
        Assert.Equal(Sandbox.PluginDll("updated by hand"), File.ReadAllBytes(backup));
    }

    [Fact]
    public void NothingChangesWhileTheGameIsRunning()
    {
        var id = _sandbox.ImportPlugin("Gore");
        _sandbox.GameRunning = true;

        Assert.Throws<ModManagerException>(() => _sandbox.Enable(id));

        Assert.False(_sandbox.InGame("scripts/001-gore/Gore.asi"));
        Assert.False(_sandbox.Overview().Mods.Single().Enabled);
    }

    [Fact]
    public void AFailureHalfWayRestoresThePreviousFiles()
    {
        var first = _sandbox.ImportPlugin("First");
        var second = _sandbox.ImportPlugin("Second");
        _sandbox.Enable(first);
        _sandbox.Enable(second);
        // A file where the next folder has to be created makes the second rename fail.
        Sandbox.Write(_sandbox.Game, "scripts/002-first", "in the way");

        Assert.Throws<ModManagerException>(() => _sandbox.Manager.Move(_sandbox.Profile, _sandbox.Game, second, -1));

        Assert.True(_sandbox.InGame("scripts/001-first/First.asi"));
        Assert.True(_sandbox.InGame("scripts/002-second/Second.asi"));
        Assert.False(_sandbox.InGame("scripts/001-second/Second.asi"));
        Assert.Equal(first, _sandbox.Overview().Mods[0].Mod.Manifest.Id);
    }

    [Fact]
    public void ADllIsRenamedToAsiOrChainedDependingOnItsMode()
    {
        var id = _sandbox.Manager.Import(_sandbox.Profile, _sandbox.Game,
            _sandbox.Source("dinput8.dll", Sandbox.PluginDll("old proxy mod"))).Manifest.Id;

        _sandbox.Enable(id);
        Assert.True(_sandbox.InGame("scripts/001-dinput8/dinput8.asi"));

        _sandbox.Manager.SetMode(_sandbox.Profile, _sandbox.Game, id, DeploymentMode.ChainedProxy);
        Assert.True(_sandbox.InGame("dinput8Hooked.dll"));
        Assert.False(Directory.Exists(_sandbox.GameFile("scripts/001-dinput8")));
    }

    [Fact]
    public void OnlyOneChainedModCanBeEnabled()
    {
        var ids = new[] { "one", "two" }.Select(name =>
        {
            var id = _sandbox.ImportPlugin(name);
            _sandbox.Manager.SetMode(_sandbox.Profile, _sandbox.Game, id, DeploymentMode.ChainedProxy);
            return id;
        }).ToList();
        _sandbox.Enable(ids[0]);

        Assert.Throws<ModManagerException>(() => _sandbox.Enable(ids[1]));
    }

    [Fact]
    public void RemovingAModClearsTheGameFolderAndTheLibrary()
    {
        var id = _sandbox.ImportPlugin("Gore");
        _sandbox.Enable(id);

        _sandbox.Manager.Remove(_sandbox.Profile, _sandbox.Game, id);

        Assert.False(_sandbox.InGame("scripts/001-gore/Gore.asi"));
        Assert.Empty(_sandbox.Overview().Mods);
    }

    [Fact]
    public void AdoptingMovesAManualPluginUnderManagement()
    {
        Sandbox.Write(_sandbox.Game, "scripts/GoreMod.asi", Sandbox.PluginDll("gore"));
        Sandbox.Write(_sandbox.Game, "scripts/GoreMod.ini", "a=1");

        var mod = _sandbox.Manager.Adopt(_sandbox.Profile, _sandbox.Game, _sandbox.Overview().Unmanaged.Single());

        Assert.False(_sandbox.InGame("scripts/GoreMod.asi"));
        Assert.True(_sandbox.InGame("scripts/001-goremod/GoreMod.asi"));
        Assert.True(_sandbox.InGame("scripts/001-goremod/GoreMod.ini"));
        var overview = _sandbox.Overview();
        Assert.Empty(overview.Unmanaged);
        Assert.True(overview.Mods.Single(view => view.Mod.Manifest.Id == mod.Manifest.Id).Enabled);
    }
}
