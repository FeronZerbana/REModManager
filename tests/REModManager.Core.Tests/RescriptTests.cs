using REModManager.Core.Common;
using REModManager.Core.Mods;
using REModManager.Rescript;

namespace REModManager.Core.Tests;

public sealed class RescriptTests : IDisposable
{
    private readonly Sandbox _sandbox = new();

    public void Dispose() => _sandbox.Dispose();

    private string CreateRescript(
        string archiveName,
        string name,
        string version,
        byte[]? dll = null,
        string? imageRelative = null,
        string? configRelative = null,
        string? configContent = null,
        ConfigTarget configTarget = ConfigTarget.Plugin,
        string? description = null,
        params string[] extraPngs)
    {
        var folder = Directory.CreateDirectory(Path.Combine(_sandbox.Sources, Path.GetFileNameWithoutExtension(archiveName))).FullName;
        var yaml = RescriptYaml.Serialize(new RescriptManifest(name, version, imageRelative, configRelative, configTarget, description));
        File.WriteAllText(Path.Combine(folder, RescriptYaml.FileName), yaml);
        File.WriteAllBytes(Path.Combine(folder, "dinput8.dll"), dll ?? Sandbox.PluginDll($"{name}-{version}"));

        if (imageRelative is not null)
        {
            var imgPath = Path.Combine(folder, imageRelative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(imgPath)!);
            File.WriteAllBytes(imgPath, [0x89, 0x50, 0x4E, 0x47]);
        }

        foreach (var extra in extraPngs)
        {
            var extraPath = Path.Combine(folder, extra.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(extraPath)!);
            File.WriteAllBytes(extraPath, [0x89, 0x50, 0x4E, 0x47]);
        }

        if (configRelative is not null)
        {
            var cfgPath = Path.Combine(folder, configRelative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(cfgPath)!);
            File.WriteAllText(cfgPath, configContent ?? "[General]\nenabled = true\n");
        }

        var output = Path.Combine(_sandbox.Sources, archiveName);
        RescriptPackage.Pack(folder, output, overwrite: true);
        return output;
    }

    [Fact]
    public void PackAndImportRescriptDeploysRenamedAsiPreviewAndRootConfig()
    {
        var pkg = CreateRescript(
            "GoreMod-1.0.rescript",
            "GoreMod",
            "1.0.0",
            imageRelative: "assets/preview.png",
            configRelative: "re6_gore_deaths.ini",
            configContent: "[General]\nenabled = true\n",
            configTarget: ConfigTarget.Root,
            description: "Restores gore scenes.",
            extraPngs: ["assets/alpha.png", "assets/zeta.png"]);

        var preview = _sandbox.Manager.InspectRescript(_sandbox.Profile, _sandbox.Game, pkg);
        Assert.Equal(RescriptInstallKind.New, preview.Kind);
        Assert.Equal("Restores gore scenes.", preview.Manifest.Description);

        var mod = _sandbox.Manager.ImportRescript(_sandbox.Profile, _sandbox.Game, pkg, enableWhenNew: true);

        Assert.Equal("GoreMod", mod.Manifest.Name);
        Assert.Equal("1.0.0", mod.Manifest.Version);
        Assert.Equal("Restores gore scenes.", mod.Manifest.Description);
        Assert.Equal("GoreMod.asi", mod.Manifest.EntryFile);
        Assert.True(_sandbox.InGame("scripts/001-goremod/GoreMod.asi"));
        Assert.True(_sandbox.InGame("re6_gore_deaths.ini"));
        Assert.False(_sandbox.InGame("scripts/001-goremod/preview.png"));
        Assert.False(_sandbox.InGame("scripts/001-goremod/assets/alpha.png"));

        var view = Assert.Single(_sandbox.Overview().Mods);
        Assert.NotNull(view.PreviewImagePath);
        Assert.True(File.Exists(view.PreviewImagePath));
        Assert.NotNull(view.GalleryImagePaths);
        Assert.Equal(3, view.GalleryImagePaths.Count);
        Assert.Equal(view.PreviewImagePath, view.GalleryImagePaths[0]);
        Assert.Contains(_sandbox.GameFile("re6_gore_deaths.ini"), view.ConfigFiles);
    }

    [Fact]
    public void UpgradeAndDowngradePreserveLoadOrderEnabledStateAndUserConfig()
    {
        var first = CreateRescript("First.rescript", "FirstMod", "1.0.0");
        var goreV1 = CreateRescript(
            "Gore-1.0.rescript",
            "GoreMod",
            "1.0.0",
            configRelative: "gore.ini",
            configContent: "[General]\nenabled = true\nport = 7766\n");
        var last = CreateRescript("Last.rescript", "LastMod", "1.0.0");

        _sandbox.Manager.ImportRescript(_sandbox.Profile, _sandbox.Game, first, enableWhenNew: true);
        _sandbox.Manager.ImportRescript(_sandbox.Profile, _sandbox.Game, goreV1, enableWhenNew: true);
        _sandbox.Manager.ImportRescript(_sandbox.Profile, _sandbox.Game, last, enableWhenNew: true);

        var deployedIni = _sandbox.GameFile("scripts/002-goremod/gore.ini");
        File.WriteAllText(deployedIni, "[General]\nenabled = false\nport = 9999\n");

        var goreV2 = CreateRescript(
            "Gore-1.2.rescript",
            "GoreMod",
            "1.2.0",
            configRelative: "gore.ini",
            configContent: "[General]\nenabled = true\nport = 7766\nnew_flag = true\n");
        var upgradePreview = _sandbox.Manager.InspectRescript(_sandbox.Profile, _sandbox.Game, goreV2);
        Assert.Equal(RescriptInstallKind.Upgrade, upgradePreview.Kind);
        Assert.Equal("1.0.0", upgradePreview.ExistingVersion);

        _sandbox.Manager.ImportRescript(_sandbox.Profile, _sandbox.Game, goreV2);

        var mods = _sandbox.Overview().Mods;
        Assert.Equal(["FirstMod", "GoreMod", "LastMod"], mods.Select(item => item.Mod.Manifest.Name));
        Assert.True(mods[1].Enabled);
        Assert.Equal("1.2.0", mods[1].Mod.Manifest.Version);

        var merged = File.ReadAllText(deployedIni);
        Assert.Contains("enabled = false", merged);
        Assert.Contains("port = 9999", merged);
        Assert.Contains("new_flag = true", merged);

        var downgradePreview = _sandbox.Manager.InspectRescript(_sandbox.Profile, _sandbox.Game, goreV1);
        Assert.Equal(RescriptInstallKind.Downgrade, downgradePreview.Kind);
        Assert.Equal("1.2.0", downgradePreview.ExistingVersion);

        _sandbox.Manager.ImportRescript(_sandbox.Profile, _sandbox.Game, goreV1);
        Assert.Equal("1.0.0", _sandbox.Overview().Mods[1].Mod.Manifest.Version);
        Assert.Contains("enabled = false", File.ReadAllText(deployedIni));
    }

    [Fact]
    public void RejectsDirectoryWithoutRescriptYamlOrWithInvalidPaths()
    {
        var emptyDir = Directory.CreateDirectory(Path.Combine(_sandbox.Sources, "invalid")).FullName;
        Assert.Throws<ModManagerException>(() => RescriptPackage.ValidateDirectory(emptyDir));

        File.WriteAllText(Path.Combine(emptyDir, RescriptYaml.FileName), "Name: Bad\nVersion: 1.0\nPreviewImage: ../hack.png\n");
        File.WriteAllBytes(Path.Combine(emptyDir, "dinput8.dll"), Sandbox.PluginDll("bad"));
        Assert.Throws<ModManagerException>(() => RescriptPackage.ValidateDirectory(emptyDir));
    }

    [Fact]
    public void UpdateRewritesManifestReplacesFilesAndPreservesOriginalOnError()
    {
        var pkg = CreateRescript(
            "EditMe.rescript",
            "EditMe",
            "1.0.0",
            imageRelative: "preview.png",
            configRelative: "mod.ini",
            configContent: "[General]\nenabled = true\n",
            description: "Old desc");

        var newPng = Path.Combine(_sandbox.Sources, "alt.png");
        File.WriteAllBytes(newPng, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A]);
        var newIni = Path.Combine(_sandbox.Sources, "alt.ini");
        File.WriteAllText(newIni, "[General]\nenabled = false\n");

        var updated = new RescriptManifest("EditMeRenamed", "2.0.0", "alt.png", "alt.ini", ConfigTarget.Root, "New desc");
        RescriptPackage.Update(pkg, updated, new Dictionary<string, string>
        {
            ["alt.png"] = newPng,
            ["alt.ini"] = newIni,
        });

        var manifest = RescriptPackage.ReadManifest(pkg);
        Assert.Equal("EditMeRenamed", manifest.Name);
        Assert.Equal("2.0.0", manifest.Version);
        Assert.Equal("New desc", manifest.Description);
        Assert.Equal("alt.png", manifest.PreviewImage);
        Assert.Equal("alt.ini", manifest.Config);
        Assert.Equal(ConfigTarget.Root, manifest.ConfigTarget);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A }, RescriptPackage.ReadFileBytes(pkg, "alt.png"));
        Assert.Contains("dinput8.dll", RescriptPackage.ListEntries(pkg));

        var bad = new RescriptManifest("EditMeRenamed", "3.0.0", "missing.png");
        Assert.Throws<ModManagerException>(() => RescriptPackage.Update(pkg, bad));
        Assert.Equal("2.0.0", RescriptPackage.ReadManifest(pkg).Version);
    }

    [Fact]
    public void GameSignatureCheckEvaluatesCompatibleMissingAndMismatch()
    {
        Assert.Equal(GameSignatureStatus.MissingSignature, GameSignatureCheck.Evaluate(_sandbox.Profile, null, null));
        Assert.Equal(GameSignatureStatus.Compatible, GameSignatureCheck.Evaluate(_sandbox.Profile, "resident-evil-6", null));
        Assert.Equal(GameSignatureStatus.Compatible, GameSignatureCheck.Evaluate(_sandbox.Profile, null, "BH6.exe"));
        Assert.Equal(GameSignatureStatus.Compatible, GameSignatureCheck.Evaluate(_sandbox.Profile, "resident-evil-6", "bh6.exe"));
        Assert.Equal(GameSignatureStatus.Mismatch, GameSignatureCheck.Evaluate(_sandbox.Profile, "resident-evil-revelations-2", null));
        Assert.Equal(GameSignatureStatus.Mismatch, GameSignatureCheck.Evaluate(_sandbox.Profile, null, "rerev2.exe"));
    }
}
