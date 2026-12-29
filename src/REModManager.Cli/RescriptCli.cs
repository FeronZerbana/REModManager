using REModManager.Core.Common;
using REModManager.Core.Mods;
using REModManager.Rescript;

namespace REModManager.Cli;

public static class RescriptCli
{
    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        if (args.Length == 0 || args[0] is "help" or "-h" or "--help")
        {
            WriteUsage(output);
            return 0;
        }

        try
        {
            var rest = args[1..];
            return args[0].ToLowerInvariant() switch
            {
                "pack" => Pack(rest, output),
                "validate" => Validate(rest, output),
                "inspect" => Inspect(rest, output),
                "init" => Init(rest, output),
                "prepare-directory" => GameCli.PrepareDirectory(rest, output),
                "add-element" => GameCli.AddElement(rest, output),
                "remove-element" => GameCli.RemoveElement(rest, output),
                "list" => ListCli.List(rest, output),
                _ => UsageError($"Unknown command \"{args[0]}\".", error),
            };
        }
        catch (ArgumentException exception)
        {
            return UsageError(exception.Message, error);
        }
        catch (Exception exception) when (exception is ModManagerException or IOException or UnauthorizedAccessException)
        {
            error.WriteLine($"Error: {exception.Message}");
            return 1;
        }
    }

    private static int Pack(string[] args, TextWriter output)
    {
        var (positional, options, flags) = ParseArgs(args, ["-o", "--output"], ["-f", "--force"]);
        if (positional.Count > 1) throw new ArgumentException("pack expects at most one source directory.");

        var sourceDir = positional.Count == 1 ? Path.GetFullPath(positional[0]) : Environment.CurrentDirectory;
        var layout = RescriptPackage.ValidateDirectory(sourceDir);
        var defaultName = $"{layout.Manifest.Name}-{layout.Manifest.Version}{RescriptPackage.Extension}";
        var parentDir = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(sourceDir)) ?? Environment.CurrentDirectory;
        var destination = options.GetValueOrDefault("-o")
            ?? options.GetValueOrDefault("--output")
            ?? Path.Combine(parentDir, defaultName);
        if (!destination.EndsWith(RescriptPackage.Extension, StringComparison.OrdinalIgnoreCase))
            destination += RescriptPackage.Extension;

        var force = flags.Contains("-f") || flags.Contains("--force");
        RescriptPackage.Pack(sourceDir, destination, overwrite: force);

        WriteLayout(output, layout);
        output.WriteLine($"Output: {Path.GetFullPath(destination)}");
        return 0;
    }

    private static int Validate(string[] args, TextWriter output)
    {
        var (positional, _, _) = ParseArgs(args, [], []);
        if (positional.Count > 1) throw new ArgumentException("validate expects at most one directory.");

        var directory = positional.Count == 1 ? Path.GetFullPath(positional[0]) : Environment.CurrentDirectory;
        var layout = RescriptPackage.ValidateDirectory(directory);
        WriteLayout(output, layout);
        output.WriteLine("Status: valid");
        return 0;
    }

    private static int Inspect(string[] args, TextWriter output)
    {
        var (positional, _, _) = ParseArgs(args, [], []);
        if (positional.Count != 1) throw new ArgumentException("inspect expects a single .rescript file.");

        var manifest = RescriptPackage.ReadManifest(Path.GetFullPath(positional[0]));
        WriteManifest(output, manifest);
        return 0;
    }

    private static int Init(string[] args, TextWriter output)
    {
        var (positional, options, flags) = ParseArgs(
            args,
            ["--name", "--version", "--description", "--preview-image", "--config", "--config-target"],
            ["-f", "--force"]);
        if (positional.Count > 1) throw new ArgumentException("init expects at most one target directory.");

        var directory = positional.Count == 1 ? Path.GetFullPath(positional[0]) : Environment.CurrentDirectory;
        Directory.CreateDirectory(directory);
        var yamlPath = Path.Combine(directory, RescriptYaml.FileName);
        var force = flags.Contains("-f") || flags.Contains("--force");
        if (File.Exists(yamlPath) && !force)
            throw new ModManagerException($"{yamlPath} already exists. Use --force to overwrite it.");

        var folderName = Path.GetFileName(Path.TrimEndingDirectorySeparator(directory));
        var name = options.GetValueOrDefault("--name") ?? folderName;
        var version = options.GetValueOrDefault("--version") ?? "1.0.0";
        var description = options.GetValueOrDefault("--description");
        var previewImage = options.GetValueOrDefault("--preview-image");
        var config = options.GetValueOrDefault("--config");
        var target = ParseConfigTarget(options.GetValueOrDefault("--config-target"));

        var manifest = new RescriptManifest(name, version, previewImage, config, target, description).Validate();
        File.WriteAllText(yamlPath, RescriptYaml.Serialize(manifest));
        output.WriteLine($"Created {yamlPath}");
        return 0;
    }

    private static ConfigTarget ParseConfigTarget(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return ConfigTarget.Plugin;
        return raw.Trim().ToLowerInvariant() switch
        {
            "plugin" => ConfigTarget.Plugin,
            "root" => ConfigTarget.Root,
            _ => throw new ArgumentException($"Invalid --config-target \"{raw}\". Expected \"plugin\" or \"root\"."),
        };
    }

    internal static (List<string> Positional, Dictionary<string, string> Options, HashSet<string> Flags) ParseArgs(
        string[] args,
        string[] valueOptions,
        string[] knownFlags)
    {
        var positional = new List<string>();
        var options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var flags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < args.Length; i++)
        {
            var token = args[i];
            if (valueOptions.Contains(token, StringComparer.OrdinalIgnoreCase))
            {
                if (i + 1 >= args.Length) throw new ArgumentException($"Option \"{token}\" requires a value.");
                options[token] = args[++i];
            }
            else if (knownFlags.Contains(token, StringComparer.OrdinalIgnoreCase))
            {
                flags.Add(token);
            }
            else if (token.StartsWith('-'))
            {
                throw new ArgumentException($"Unknown option \"{token}\".");
            }
            else
            {
                positional.Add(token);
            }
        }

        return (positional, options, flags);
    }

    private static void WriteLayout(TextWriter output, RescriptLayout layout)
    {
        WriteManifest(output, layout.Manifest);
        output.WriteLine($"Entry:  {layout.EntryRelativePath}");
        output.WriteLine($"Files:  {layout.AllFiles.Count}");
    }

    private static void WriteManifest(TextWriter output, RescriptManifest manifest)
    {
        output.WriteLine($"Name:        {manifest.Name}");
        output.WriteLine($"Version:     {manifest.Version}");
        if (manifest.Description is not null) output.WriteLine($"Description: {manifest.Description}");
        if (manifest.PreviewImage is not null) output.WriteLine($"Preview:     {manifest.PreviewImage}");
        if (manifest.Config is not null)
        {
            output.WriteLine($"Config:      {manifest.Config}");
            output.WriteLine($"Target:      {manifest.ConfigTarget.ToString().ToLowerInvariant()}");
        }
    }

    private static int UsageError(string message, TextWriter error)
    {
        error.WriteLine($"Error: {message}");
        WriteUsage(error);
        return 2;
    }

    private static void WriteUsage(TextWriter writer)
    {
        writer.WriteLine("Usage:");
        writer.WriteLine("  rescript init [<dir>] [--name <name>] [--version <ver>] [--description <text>] [--preview-image <png>] [--config <ini>] [--config-target plugin|root] [-f|--force]");
        writer.WriteLine("  rescript validate [<dir>]");
        writer.WriteLine("  rescript pack [<dir>] [-o|--output <file>] [-f|--force]");
        writer.WriteLine("  rescript inspect <file.rescript>");
        writer.WriteLine("  rescript prepare-directory [<dir>] [--binEntryName <dll>] [--game <id>] [--exe <exe>] [--foreign adopt|replace|replace-no-backup] [--data-dir <dir>]");
        writer.WriteLine("  rescript add-element <path> [--game-dir <dir>] [--game <id>] [--name <name>] [--disabled] [-f|--force] [--data-dir <dir>]");
        writer.WriteLine("  rescript remove-element <path-or-name> [--game-dir <dir>] [--game <id>] [--data-dir <dir>]");
        writer.WriteLine("  rescript list [<dir>] [--game-dir <dir>] [--game <id>] [--json] [--data-dir <dir>]");
        writer.WriteLine("  rescript help");
    }
}
