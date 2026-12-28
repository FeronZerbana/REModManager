using REModManager.Core.Common;
using REModManager.Core.Conflicts;
using REModManager.Core.Mods;
using REModManager.Infrastructure.Games;

namespace REModManager.Core.Tests;

public sealed class RulesTests : IDisposable
{
    private readonly Sandbox _sandbox = new();

    public void Dispose() => _sandbox.Dispose();

    [Fact]
    public void OverlappingDeclaredHooksAreReported()
    {
        var first = _sandbox.ImportPlugin("First");
        var second = _sandbox.ImportPlugin("Second");
        foreach (var (id, address) in new[] { (first, "0x01000000"), (second, "0x01000003") })
        {
            var manifest = _sandbox.Library.Load(_sandbox.Profile.Id).Single(mod => mod.Manifest.Id == id).Manifest;
            _sandbox.Library.Save(_sandbox.Profile.Id, manifest with { DeclaredHooks = [new DeclaredHook { Address = address }] });
            _sandbox.Enable(id);
        }

        var conflict = Assert.Single(_sandbox.Overview().Conflicts, item => item.Message.Contains("overlapping"));

        Assert.Equal(ConflictSeverity.Warning, conflict.Severity);
        Assert.Equal([first, second], conflict.ModIds);
    }

    [Fact]
    public void LoaderSettingsThatHideModsAreReported()
    {
        _sandbox.Enable(_sandbox.ImportPlugin("First"));
        Sandbox.Write(_sandbox.Game, "scripts/global.ini", "[GlobalSets]\r\nLoadRecursively=0 ; off\r\n");

        Assert.Contains(_sandbox.Overview().Conflicts, item => item.Message.Contains("LoadRecursively"));
    }

    [Fact]
    public void AnUnmanagedCopyOfAnEnabledModIsReported()
    {
        var id = _sandbox.ImportPlugin("Gore");
        _sandbox.Enable(id);
        Sandbox.Write(_sandbox.Game, "Gore.asi", Sandbox.PluginDll("Gore"));

        Assert.Contains(_sandbox.Overview().Conflicts, item => item.Message.Contains("load twice"));
    }

    [Theory]
    [InlineData("a/b.ini", true)]
    [InlineData("..", false)]
    [InlineData("a//b", false)]
    [InlineData("/a", false)]
    [InlineData("con.txt", false)]
    [InlineData("a./b", false)]
    public void RelativePathsCannotEscape(string path, bool safe) => Assert.Equal(safe, RelativePath.IsSafe(path));

    [Fact]
    public void SteamLibrariesAreSearchedForTheGame()
    {
        var steam = Path.Combine(_sandbox.Sources, "steam");
        var library = Path.Combine(_sandbox.Sources, "second library");
        Sandbox.Write(steam, "steamapps/libraryfolders.vdf", $"\"libraryfolders\"\n{{\n \"path\"\t\t\"{library.Replace(@"\", @"\\")}\"\n}}");
        Sandbox.Write(library, "steamapps/appmanifest_221040.acf", "\"AppState\"\n{\n\t\"installdir\"\t\t\"Resident Evil 6\"\n}");
        Sandbox.Write(library, "steamapps/common/Resident Evil 6/BH6.exe", TestPe.Build());

        var found = new SteamLocator(() => [steam]).Find(_sandbox.Profile);

        Assert.Equal(Path.GetFullPath(Path.Combine(library, "steamapps", "common", "Resident Evil 6")), found);
    }
}
