using System.Text;
using REModManager.Core.Common;
using REModManager.Core.Mods;

namespace REModManager.Core.Tests;

public sealed class HookManifestTests : IDisposable
{
    private const string Manifest =
        """{ "schema": 1, "hooks": [ { "address": "0x01162560", "length": 6, "description": "sScene::updateFade" } ] }""";

    private readonly Sandbox _sandbox = new();

    public void Dispose() => _sandbox.Dispose();

    private LibraryMod Import(string source) => _sandbox.Manager.Import(_sandbox.Profile, _sandbox.Game, source);

    private string Archive(string name, string manifest) => _sandbox.Zip($"{name}.zip",
        ($"{name}/{name}.asi", Sandbox.PluginDll(name)),
        ($"{name}/remod.json", Encoding.UTF8.GetBytes(manifest)));

    private IReadOnlyList<DeclaredHook> Hooks(string modId) =>
        _sandbox.Overview().Mods.Single(view => view.Mod.Manifest.Id == modId).Mod.Manifest.DeclaredHooks;

    [Fact]
    public void TheManifestNextToThePluginIsReadAndNotDeployed()
    {
        var mod = Import(Archive("Gore", Manifest));

        _sandbox.Enable(mod.Manifest.Id);

        var hook = Assert.Single(mod.Manifest.DeclaredHooks);
        Assert.Equal(("0x01162560", 6, "sScene::updateFade"), (hook.Address, hook.Length, hook.Description));
        Assert.DoesNotContain(mod.Files, file => file.Path == "remod.json");
        Assert.False(_sandbox.InGame("scripts/001-gore/remod.json"));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{ "hooks": [] }""")]
    [InlineData("""{ "schema": 2, "hooks": [] }""")]
    [InlineData("""{ "schema": 1, "hooks": null }""")]
    [InlineData("""{ "schema": 1, "hooks": [ null ] }""")]
    [InlineData("""{ "schema": 1, "hooks": [ { "address": null } ] }""")]
    public void ABrokenManifestRefusesTheImport(string manifest)
    {
        Assert.Throws<ModManagerException>(() => Import(Archive("Gore", manifest)));

        Assert.Empty(_sandbox.Overview().Mods);
    }

    [Fact]
    public void AManifestCanBeLoadedForAModAlreadyImportedWhileTheGameRuns()
    {
        var id = _sandbox.ImportPlugin("Gore");
        var file = Sandbox.Write(_sandbox.Sources, "gore-hooks.json", Manifest);
        _sandbox.GameRunning = true;

        _sandbox.Manager.LoadHookManifest(_sandbox.Profile, id, file);

        Assert.Equal("0x01162560", Assert.Single(Hooks(id)).Address);
    }

    [Fact]
    public void ABrokenManifestKeepsTheHooksTheModHad()
    {
        var id = Import(Archive("Gore", Manifest)).Manifest.Id;
        var file = Sandbox.Write(_sandbox.Sources, "broken.json", "{");

        Assert.Throws<ModManagerException>(() => _sandbox.Manager.LoadHookManifest(_sandbox.Profile, id, file));

        Assert.Single(Hooks(id));
    }

    [Fact]
    public void OverlappingHooksWarnWithTheirDescriptions()
    {
        var first = Import(Archive("First", Manifest)).Manifest.Id;
        var second = Import(Archive("Second", """{ "schema": 1, "hooks": [ { "address": "0x01162564" } ] }""")).Manifest.Id;
        _sandbox.Enable(first);
        _sandbox.Enable(second);

        var messages = _sandbox.Overview().Conflicts.Select(conflict => conflict.Message);

        Assert.Contains(
            "First and Second declare overlapping hooks at 0x01162560 (sScene::updateFade) and 0x01162564.", messages);
    }
}
