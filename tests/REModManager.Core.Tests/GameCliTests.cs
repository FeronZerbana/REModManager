using REModManager.Cli;
using REModManager.Core.Mods;
using REModManager.Rescript;

namespace REModManager.Core.Tests;

public sealed class GameCliTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "remm-gamecli-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private string GameDir(string name = "game", string exe = "BH6.exe", bool x64 = false)
    {
        var dir = Directory.CreateDirectory(Path.Combine(_root, name)).FullName;
        File.WriteAllBytes(Path.Combine(dir, exe), TestPe.Build(x64));
        return dir;
    }

    private string DataDir() => Path.Combine(_root, "data");

    private static (int Code, string Out, string Err) Run(params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var code = RescriptCli.Run(args, output, error);
        return (code, output.ToString(), error.ToString());
    }

    [Fact]
    public void PrepareDirectoryInstallsLoaderAndSupportsCustomBinEntryName()
    {
        var game = GameDir();
        var data = DataDir();

        var defaultPrep = Run("prepare-directory", game, "--data-dir", data);
        Assert.Equal(0, defaultPrep.Code);
        Assert.True(File.Exists(Path.Combine(game, "dinput8.dll")));
        Assert.True(Directory.Exists(Path.Combine(game, "scripts")));

        var customGame = GameDir("custom-game", "CustomGame.exe");
        var customPrep = Run("prepare-directory", customGame, "--binEntryName", "xinput1_3", "--data-dir", data);
        Assert.Equal(0, customPrep.Code);
        Assert.True(File.Exists(Path.Combine(customGame, "xinput1_3.dll")));
        Assert.True(Directory.Exists(Path.Combine(customGame, "scripts")));
        Assert.True(File.Exists(Path.Combine(data, "profiles", "custom-game.json")));
    }

    [Fact]
    public void PrepareDirectoryHandlesForeignDllExplicitly()
    {
        var game = GameDir();
        var data = DataDir();
        var foreignBytes = Sandbox.PluginDll("coop proxy");
        File.WriteAllBytes(Path.Combine(game, "dinput8.dll"), foreignBytes);

        var refused = Run("prepare-directory", game, "--data-dir", data);
        Assert.Equal(1, refused.Code);
        Assert.Contains("--foreign adopt", refused.Err);

        var adopted = Run("prepare-directory", game, "--foreign", "adopt", "--data-dir", data);
        Assert.Equal(0, adopted.Code);
        Assert.Equal(foreignBytes, File.ReadAllBytes(Path.Combine(game, "dinput8Hooked.dll")));
        Assert.True(Directory.Exists(Path.Combine(game, "scripts")));

        // Chained proxy cannot be removed by name; must be removed by path.
        var byName = Run("remove-element", "dinput8", "--game-dir", game, "--data-dir", data);
        Assert.Equal(1, byName.Code);
        Assert.Contains("chained proxy", byName.Err);

        var byPath = Run("remove-element", "dinput8Hooked.dll", "--game-dir", game, "--data-dir", data);
        Assert.Equal(0, byPath.Code);
        Assert.False(File.Exists(Path.Combine(game, "dinput8Hooked.dll")));
    }

    [Fact]
    public void AddAndRemoveElementHandleDllRescriptAndRemovalByNameOrPath()
    {
        var game = GameDir();
        var data = DataDir();
        Assert.Equal(0, Run("prepare-directory", game, "--data-dir", data).Code);

        var dll = Path.Combine(_root, "dinput8.dll");
        File.WriteAllBytes(dll, Sandbox.PluginDll("gore"));

        var addDll = Run("add-element", dll, "--name", "GoreMod", "--game-dir", game, "--data-dir", data);
        Assert.Equal(0, addDll.Code);
        Assert.True(File.Exists(Path.Combine(game, "scripts", "001-goremod", "GoreMod.asi")));

        // Remove by numbered path inside scripts/.
        var removeByPath = Run("remove-element", "scripts/001-goremod", "--game-dir", game, "--data-dir", data);
        Assert.Equal(0, removeByPath.Code);
        Assert.False(File.Exists(Path.Combine(game, "scripts", "001-goremod", "GoreMod.asi")));

        // Add .rescript v2 then verify downgrade requires --force.
        var v2 = PackRescript("v2", "MyMod", "2.0.0");
        var v1 = PackRescript("v1", "MyMod", "1.0.0");
        Assert.Equal(0, Run("add-element", v2, "--game-dir", game, "--data-dir", data).Code);
        Assert.True(File.Exists(Path.Combine(game, "scripts", "001-mymod", "MyMod.asi")));

        var refusedDowngrade = Run("add-element", v1, "--game-dir", game, "--data-dir", data);
        Assert.Equal(1, refusedDowngrade.Code);
        Assert.Contains("--force", refusedDowngrade.Err);

        var forcedDowngrade = Run("add-element", v1, "--force", "--game-dir", game, "--data-dir", data);
        Assert.Equal(0, forcedDowngrade.Code);

        // Remove by plugin name (allowed for scripts/ plugins).
        var removeByName = Run("remove-element", "MyMod", "--game-dir", game, "--data-dir", data);
        Assert.Equal(0, removeByName.Code);
        Assert.False(File.Exists(Path.Combine(game, "scripts", "001-mymod", "MyMod.asi")));
    }

    [Fact]
    public void ListOutputsModsAndGamesInTextAndJson()
    {
        var game = GameDir();
        var data = DataDir();
        Assert.Equal(0, Run("prepare-directory", game, "--data-dir", data).Code);
        var pkg = PackRescript("listpkg", "ListMod", "1.2.0");
        Assert.Equal(0, Run("add-element", pkg, "--game-dir", game, "--data-dir", data).Code);

        var textList = Run("list", "--game-dir", game, "--data-dir", data);
        Assert.Equal(0, textList.Code);
        Assert.Contains("ListMod", textList.Out);
        Assert.Contains("v1.2.0", textList.Out);
        Assert.Contains("[ON ]", textList.Out);

        var jsonList = Run("list", "--game-dir", game, "--data-dir", data, "--json");
        Assert.Equal(0, jsonList.Code);
        Assert.Contains("\"Name\": \"ListMod\"", jsonList.Out);
        Assert.Contains("\"Version\": \"1.2.0\"", jsonList.Out);
    }

    [Fact]
    public void InstanceLockBlocksStateChangesButAllowsPackagingAndList()
    {
        var game = GameDir();
        var data = DataDir();
        Directory.CreateDirectory(data);
        var modDir = Directory.CreateDirectory(Path.Combine(_root, "LockPkg")).FullName;
        File.WriteAllBytes(Path.Combine(modDir, "dinput8.dll"), Sandbox.PluginDll("lock"));

        using var held = new FileStream(
            Path.Combine(data, "instance.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);

        var prep = Run("prepare-directory", game, "--data-dir", data);
        Assert.Equal(1, prep.Code);
        Assert.Contains("currently running", prep.Err);

        var add = Run("add-element", Path.Combine(modDir, "dinput8.dll"), "--game-dir", game, "--data-dir", data);
        Assert.Equal(1, add.Code);
        Assert.Contains("currently running", add.Err);

        var remove = Run("remove-element", "LockPkg", "--game-dir", game, "--data-dir", data);
        Assert.Equal(1, remove.Code);
        Assert.Contains("currently running", remove.Err);

        Assert.Equal(0, Run("init", modDir, "--name", "LockPkg").Code);
        Assert.Equal(0, Run("validate", modDir).Code);
        Assert.Equal(0, Run("pack", modDir).Code);
        Assert.Equal(0, Run("list", "--game-dir", game, "--data-dir", data).Code);
    }

    [Fact]
    public void PrepareDirectoryReplaceNoBackupDoesNotCreateBackup()
    {
        var game = GameDir();
        var data = DataDir();
        var foreignBytes = Sandbox.PluginDll("old foreign");
        File.WriteAllBytes(Path.Combine(game, "dinput8.dll"), foreignBytes);

        var result = Run("prepare-directory", game, "--foreign", "replace-no-backup", "--data-dir", data);
        Assert.Equal(0, result.Code);
        Assert.NotEqual(foreignBytes, File.ReadAllBytes(Path.Combine(game, "dinput8.dll")));
        Assert.True(Directory.Exists(Path.Combine(game, "scripts")));
        var backupsDir = Path.Combine(data, "backups", "resident-evil-6");
        Assert.True(!Directory.Exists(backupsDir) || !Directory.EnumerateFiles(backupsDir).Any());
    }

    [Fact]
    public void BindGameAndSignatureValidationWorkInCli()
    {
        var game = GameDir();
        var data = DataDir();
        Assert.Equal(0, Run("prepare-directory", game, "--data-dir", data).Code);

        var modDir = Directory.CreateDirectory(Path.Combine(_root, "SignedMod")).FullName;
        File.WriteAllBytes(Path.Combine(modDir, "dinput8.dll"), Sandbox.PluginDll("signed"));
        Assert.Equal(0, Run("init", modDir, "--name", "SignedMod", "--version", "1.0.0", "--game", "resident-evil-revelations-2").Code);

        var wrongPkg = Path.Combine(_root, "WrongGame.rescript");
        Assert.Equal(0, Run("pack", modDir, "-o", wrongPkg).Code);

        var refused = Run("add-element", wrongPkg, "--game-dir", game, "--data-dir", data);
        Assert.Equal(1, refused.Code);
        Assert.Contains("probably not work with your game", refused.Err);

        var boundPkg = Path.Combine(_root, "BoundGame.rescript");
        Assert.Equal(0, Run("pack", modDir, "--bind-game", game, "-o", boundPkg, "--data-dir", data).Code);
        var manifest = RescriptPackage.ReadManifest(boundPkg);
        Assert.Equal("resident-evil-6", manifest.Game);
        Assert.Equal("BH6.exe", manifest.Executable);

        var accepted = Run("add-element", boundPkg, "--game-dir", game, "--data-dir", data);
        Assert.Equal(0, accepted.Code);
    }

    private string PackRescript(string folderName, string name, string version, string? game = "resident-evil-6", string? executable = "BH6.exe")
    {
        var dir = Directory.CreateDirectory(Path.Combine(_root, folderName)).FullName;
        File.WriteAllText(
            Path.Combine(dir, RescriptYaml.FileName),
            RescriptYaml.Serialize(new RescriptManifest(name, version, Game: game, Executable: executable)));
        File.WriteAllBytes(Path.Combine(dir, "dinput8.dll"), Sandbox.PluginDll($"{name}-{version}"));
        var output = Path.Combine(_root, $"{name}-{version}.rescript");
        RescriptPackage.Pack(dir, output, overwrite: true);
        return output;
    }
}
