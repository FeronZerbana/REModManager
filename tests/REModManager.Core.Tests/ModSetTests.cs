using REModManager.Core.Common;
using REModManager.Core.Mods;
using REModManager.Core.State;

namespace REModManager.Core.Tests;

public sealed class ModSetTests : IDisposable
{
    private readonly Sandbox _sandbox = new();

    public void Dispose() => _sandbox.Dispose();

    private void Save(string name) => _sandbox.Manager.SaveSet(_sandbox.Profile, _sandbox.Game, name);

    private void Apply(string name) => _sandbox.Manager.ApplySet(_sandbox.Profile, _sandbox.Game, name);

    private IReadOnlyList<string> Order() => [.. _sandbox.Overview().Mods.Select(view => view.Mod.Manifest.Id)];

    private IReadOnlyList<string> Matching() =>
        [.. _sandbox.Overview().Sets.Where(set => set.Matches).Select(set => set.Name)];

    [Fact]
    public void ApplyingASetRestoresTheEnabledModsAndTheirOrder()
    {
        var first = _sandbox.ImportPlugin("First");
        var second = _sandbox.ImportPlugin("Second");
        _sandbox.Enable(first);
        _sandbox.Enable(second);
        _sandbox.Manager.Move(_sandbox.Profile, _sandbox.Game, second, -1);
        Save("Campaign");
        _sandbox.Manager.Move(_sandbox.Profile, _sandbox.Game, second, 1);
        _sandbox.Enable(second, false);

        Apply("campaign");

        Assert.Equal([second, first], Order());
        Assert.True(_sandbox.InGame("scripts/001-second/Second.asi"));
        Assert.True(_sandbox.InGame("scripts/002-first/First.asi"));
        Assert.Equal(["Campaign"], Matching());
    }

    [Fact]
    public void VanillaDisablesEveryModAndKeepsTheOrderAndTheSettings()
    {
        Sandbox.Write(_sandbox.Sources, "Gore.ini", "chance=10");
        var gore = _sandbox.ImportPlugin("Gore");
        var other = _sandbox.ImportPlugin("Other");
        _sandbox.Enable(gore);
        _sandbox.Enable(other);
        File.WriteAllText(_sandbox.GameFile("scripts/001-gore/Gore.ini"), "chance=90");
        Save("Campaign");

        Apply("Vanilla");

        Assert.False(Directory.Exists(_sandbox.GameFile("scripts/001-gore")));
        Assert.False(Directory.Exists(_sandbox.GameFile("scripts/002-other")));
        Assert.Equal([gore, other], Order());
        Assert.Equal(["Vanilla"], Matching());

        Apply("Campaign");
        Assert.Equal("chance=90", File.ReadAllText(_sandbox.GameFile("scripts/001-gore/Gore.ini")));
    }

    [Fact]
    public void ASetOnlyChangesWhenItIsUpdated()
    {
        var id = _sandbox.ImportPlugin("Gore");
        Save("Mercenaries");

        _sandbox.Enable(id);
        Assert.Empty(Matching());

        _sandbox.Manager.UpdateSet(_sandbox.Profile, _sandbox.Game, "Mercenaries");
        Assert.Equal(["Mercenaries"], Matching());

        Apply("Vanilla");
        Apply("Mercenaries");
        Assert.True(_sandbox.InGame("scripts/001-gore/Gore.asi"));
    }

    [Fact]
    public void ModsImportedLaterStayDisabledAndRemovedModsLeaveTheSet()
    {
        var old = _sandbox.ImportPlugin("Gore");
        _sandbox.Enable(old);
        Save("Campaign");
        _sandbox.Manager.Remove(_sandbox.Profile, _sandbox.Game, old);
        var reused = _sandbox.ImportPlugin("Gore");
        var later = _sandbox.ImportPlugin("Later");
        _sandbox.Enable(later);
        Assert.Equal(old, reused);

        Apply("Campaign");

        Assert.All(_sandbox.Overview().Mods, view => Assert.False(view.Enabled));
        Assert.Equal([reused, later], Order());
    }

    [Fact]
    public void SwitchingBetweenChainedModsHappensInOneStep()
    {
        var ids = new[] { "one", "two" }.Select(name =>
        {
            var id = _sandbox.ImportPlugin(name);
            _sandbox.Manager.SetMode(_sandbox.Profile, _sandbox.Game, id, DeploymentMode.ChainedProxy);
            return id;
        }).ToList();
        _sandbox.Enable(ids[0]);
        Save("One");
        _sandbox.Enable(ids[0], false);
        _sandbox.Enable(ids[1]);
        Save("Two");

        Apply("One");

        Assert.Equal(Sandbox.PluginDll("one"), File.ReadAllBytes(_sandbox.GameFile("dinput8Hooked.dll")));
        Assert.Equal(["One"], Matching());
    }

    [Fact]
    public void ARefusedSwitchChangesNothing()
    {
        var first = _sandbox.ImportPlugin("First");
        var second = _sandbox.ImportPlugin("Second");
        _sandbox.Enable(first);
        Save("Campaign");
        _sandbox.Enable(first, false);
        _sandbox.Enable(second);
        _sandbox.GameRunning = true;

        Assert.Throws<ModManagerException>(() => Apply("Campaign"));

        Assert.True(_sandbox.InGame("scripts/002-second/Second.asi"));
        Assert.False(_sandbox.InGame("scripts/001-first/First.asi"));
        Assert.False(_sandbox.Overview().Mods[0].Enabled);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("vanilla")]
    [InlineData("CAMPAIGN")]
    [InlineData("a name that is far too long to fit in the selector")]
    public void UnusableNamesAreRefused(string name)
    {
        Save("Campaign");

        Assert.Throws<ModManagerException>(() => Save(name));
        Assert.Equal(["Vanilla", "Campaign"], _sandbox.Overview().Sets.Select(set => set.Name));
    }

    [Fact]
    public void VanillaCannotBeUpdatedOrDeleted()
    {
        Assert.Throws<ModManagerException>(() => _sandbox.Manager.UpdateSet(_sandbox.Profile, _sandbox.Game, ModSets.VanillaName));
        Assert.Throws<ModManagerException>(() => _sandbox.Manager.DeleteSet(_sandbox.Profile, _sandbox.Game, ModSets.VanillaName));
    }

    [Fact]
    public void DeletingASetLeavesTheModsAsTheyAre()
    {
        var id = _sandbox.ImportPlugin("Gore");
        _sandbox.Enable(id);
        Save("Campaign");

        _sandbox.Manager.DeleteSet(_sandbox.Profile, _sandbox.Game, "Campaign");

        Assert.True(_sandbox.InGame("scripts/001-gore/Gore.asi"));
        Assert.Equal(["Vanilla"], _sandbox.Overview().Sets.Select(set => set.Name));
    }

    [Fact]
    public void AdoptingKeepsTheSavedSets()
    {
        Save("Campaign");
        Sandbox.Write(_sandbox.Game, "scripts/GoreMod.asi", Sandbox.PluginDll("gore"));

        _sandbox.Manager.Adopt(_sandbox.Profile, _sandbox.Game, _sandbox.Overview().Unmanaged.Single());

        Assert.Contains(_sandbox.Overview().Sets, set => set.Name == "Campaign");
    }
}
