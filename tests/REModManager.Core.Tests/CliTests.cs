using REModManager.Cli;

namespace REModManager.Core.Tests;

public sealed class CliTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "remm-cli-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private static (int Code, string Out, string Err) Run(params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var code = RescriptCli.Run(args, output, error);
        return (code, output.ToString(), error.ToString());
    }

    [Fact]
    public void InitValidatePackAndInspectEndToEnd()
    {
        var modDir = Directory.CreateDirectory(Path.Combine(_root, "GoreMod")).FullName;
        File.WriteAllBytes(Path.Combine(modDir, "dinput8.dll"), Sandbox.PluginDll("gore"));
        File.WriteAllBytes(Path.Combine(modDir, "preview.png"), [0x89, 0x50, 0x4E, 0x47]);
        File.WriteAllText(Path.Combine(modDir, "re6_gore_deaths.ini"), "[General]\nenabled = true\n");

        var init = Run("init", modDir, "--name", "GoreMod", "--version", "1.2.0", "--description", "Restores gore effects.",
            "--preview-image", "preview.png", "--config", "re6_gore_deaths.ini", "--config-target", "root");
        Assert.Equal(0, init.Code);
        Assert.True(File.Exists(Path.Combine(modDir, "rescript.yaml")));

        var validate = Run("validate", modDir);
        Assert.Equal(0, validate.Code);
        Assert.Contains("Status: valid", validate.Out);

        var output = Path.Combine(_root, "out", "GoreMod");
        var pack = Run("pack", modDir, "-o", output);
        Assert.Equal(0, pack.Code);
        Assert.True(File.Exists(output + ".rescript"));

        var inspect = Run("inspect", output + ".rescript");
        Assert.Equal(0, inspect.Code);
        Assert.Contains("GoreMod", inspect.Out);
        Assert.Contains("1.2.0", inspect.Out);
        Assert.Contains("Restores gore effects.", inspect.Out);
        Assert.Contains("Target:      root", inspect.Out);
    }

    [Fact]
    public void PackRefusesToOverwriteWithoutForce()
    {
        var modDir = Directory.CreateDirectory(Path.Combine(_root, "Sample")).FullName;
        File.WriteAllBytes(Path.Combine(modDir, "Sample.asi"), Sandbox.PluginDll("sample"));
        Assert.Equal(0, Run("init", modDir).Code);
        var yaml = File.ReadAllText(Path.Combine(modDir, "rescript.yaml"));
        Assert.Contains("Name:", yaml);
        Assert.Contains("Version:", yaml);
        Assert.Contains("Description:", yaml);
        Assert.Contains("PreviewImage:", yaml);
        Assert.Contains("Config:", yaml);
        Assert.Contains("ConfigTarget:", yaml);

        var archive = Path.Combine(_root, "Sample-1.0.0.rescript");
        Assert.Equal(0, Run("pack", modDir).Code);
        Assert.True(File.Exists(archive));

        var refused = Run("pack", modDir);
        Assert.Equal(1, refused.Code);
        Assert.Contains("already exists", refused.Err);

        var forced = Run("pack", modDir, "--force");
        Assert.Equal(0, forced.Code);
    }

    [Fact]
    public void ReturnsUsageErrorForUnknownCommandOrBadFlags()
    {
        var unknown = Run("nope");
        Assert.Equal(2, unknown.Code);
        Assert.Contains("Unknown command", unknown.Err);

        var missing = Run("pack", "-o");
        Assert.Equal(2, missing.Code);
        Assert.Contains("requires a value", missing.Err);

        var help = Run("--help");
        Assert.Equal(0, help.Code);
        Assert.Contains("Usage:", help.Out);
    }

    [Fact]
    public void InitValidateAndPackWithoutDirectoryUseCurrentDirectory()
    {
        var modDir = Directory.CreateDirectory(Path.Combine(_root, "CurrentDirMod")).FullName;
        File.WriteAllBytes(Path.Combine(modDir, "CurrentDirMod.asi"), Sandbox.PluginDll("cwd"));
        var previous = Environment.CurrentDirectory;
        try
        {
            Environment.CurrentDirectory = modDir;
            Assert.Equal(0, Run("init").Code);
            Assert.True(File.Exists(Path.Combine(modDir, "rescript.yaml")));
            Assert.Equal(0, Run("validate").Code);
            Assert.Equal(0, Run("pack").Code);
            Assert.True(File.Exists(Path.Combine(_root, "CurrentDirMod-1.0.0.rescript")));
        }
        finally
        {
            Environment.CurrentDirectory = previous;
        }
    }
}
