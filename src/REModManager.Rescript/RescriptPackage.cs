using System.IO.Compression;
using REModManager.Core.Common;
using REModManager.Core.Mods;

namespace REModManager.Rescript;

public sealed record RescriptLayout(
    RescriptManifest Manifest,
    string EntryRelativePath,
    IReadOnlyList<string> AllFiles);

/// <summary>Validates, packs, inspects, and extracts .rescript packages.</summary>
public static class RescriptPackage
{
    public const string Extension = ".rescript";
    private const int MaximumEntries = 2000;
    private const long MaximumExtracted = 1024L * 1024 * 1024;

    public static RescriptLayout ValidateDirectory(
        string directory, Func<string, bool>? isLoaderBinary = null)
    {
        if (!Directory.Exists(directory))
            throw new ModManagerException($"Directory \"{directory}\" does not exist.");

        var yamlPath = Path.Combine(directory, RescriptYaml.FileName);
        if (!File.Exists(yamlPath))
            throw new ModManagerException($"{RescriptYaml.FileName} was not found in {directory}.");

        var manifest = RescriptYaml.Parse(File.ReadAllText(yamlPath), yamlPath);
        var files = ListFiles(directory);
        var fileMap = files.ToDictionary(path => path, path => Resolve(directory, path), StringComparer.OrdinalIgnoreCase);

        if (files.Any(path => path.StartsWith("nativePC", StringComparison.OrdinalIgnoreCase)))
            throw new ModManagerException("Asset mods (nativePC) cannot be packaged as .rescript.");

        if (manifest.PreviewImage is not null && !fileMap.ContainsKey(manifest.PreviewImage))
            throw new ModManagerException($"PreviewImage \"{manifest.PreviewImage}\" declared in {RescriptYaml.FileName} was not found.");

        if (manifest.Config is not null && !fileMap.ContainsKey(manifest.Config))
            throw new ModManagerException($"Config \"{manifest.Config}\" declared in {RescriptYaml.FileName} was not found.");

        var entry = SelectPlugin(files, fileMap, isLoaderBinary);
        return new RescriptLayout(manifest, entry, files);
    }

    public static void Pack(
        string sourceDirectory, string outputRescriptFile, bool overwrite = false,
        Func<string, bool>? isLoaderBinary = null)
    {
        var layout = ValidateDirectory(sourceDirectory, isLoaderBinary);
        var destinationDir = Path.GetDirectoryName(Path.GetFullPath(outputRescriptFile));
        if (!string.IsNullOrEmpty(destinationDir)) Directory.CreateDirectory(destinationDir);
        if (File.Exists(outputRescriptFile))
        {
            if (!overwrite)
                throw new ModManagerException($"{outputRescriptFile} already exists.");
            File.Delete(outputRescriptFile);
        }

        using var archive = ZipFile.Open(outputRescriptFile, ZipArchiveMode.Create);
        foreach (var relativePath in layout.AllFiles)
            archive.CreateEntryFromFile(Resolve(sourceDirectory, relativePath), relativePath, CompressionLevel.Optimal);
    }

    public static RescriptManifest ReadManifest(string rescriptFile)
    {
        RequireArchive(rescriptFile);
        try
        {
            using var archive = ZipFile.OpenRead(rescriptFile);
            var entry = archive.Entries.FirstOrDefault(item =>
                RelativePath.Normalize(item.FullName).Equals(RescriptYaml.FileName, StringComparison.OrdinalIgnoreCase))
                ?? throw new ModManagerException($"{Path.GetFileName(rescriptFile)} does not contain {RescriptYaml.FileName}.");
            using var reader = new StreamReader(entry.Open());
            return RescriptYaml.Parse(reader.ReadToEnd(), $"{Path.GetFileName(rescriptFile)}:{RescriptYaml.FileName}");
        }
        catch (InvalidDataException exception)
        {
            throw new ModManagerException($"{Path.GetFileName(rescriptFile)} is not a valid .rescript archive.", exception);
        }
    }

    public static RescriptLayout Extract(
        string rescriptFile, string destinationDirectory, Func<string, bool>? isLoaderBinary = null)
    {
        RequireArchive(rescriptFile);
        try
        {
            using var archive = ZipFile.OpenRead(rescriptFile);
            if (archive.Entries.Count > MaximumEntries)
                throw new ModManagerException("The .rescript archive has too many files.");

            long total = 0;
            foreach (var entry in archive.Entries)
            {
                var path = RelativePath.Normalize(entry.FullName);
                if (path.EndsWith('/')) continue;

                total += entry.Length;
                if (total > MaximumExtracted)
                    throw new ModManagerException("The .rescript archive is too large.");

                var target = Resolve(destinationDirectory, path);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                entry.ExtractToFile(target, overwrite: true);
            }
        }
        catch (InvalidDataException exception)
        {
            throw new ModManagerException($"{Path.GetFileName(rescriptFile)} is not a valid .rescript archive.", exception);
        }

        return ValidateDirectory(destinationDirectory, isLoaderBinary);
    }

    public static IReadOnlyList<string> ListEntries(string rescriptFile)
    {
        RequireArchive(rescriptFile);
        try
        {
            using var archive = ZipFile.OpenRead(rescriptFile);
            return archive.Entries
                .Select(entry => RelativePath.Normalize(entry.FullName))
                .Where(path => !path.EndsWith('/'))
                .Order(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (InvalidDataException exception)
        {
            throw new ModManagerException($"{Path.GetFileName(rescriptFile)} is not a valid .rescript archive.", exception);
        }
    }

    public static byte[]? ReadFileBytes(string rescriptFile, string relativePath)
    {
        RequireArchive(rescriptFile);
        var normalized = RelativePath.Require(relativePath);
        try
        {
            using var archive = ZipFile.OpenRead(rescriptFile);
            var entry = archive.Entries.FirstOrDefault(item =>
                RelativePath.Normalize(item.FullName).Equals(normalized, StringComparison.OrdinalIgnoreCase));
            if (entry is null) return null;
            using var stream = entry.Open();
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            return memory.ToArray();
        }
        catch (InvalidDataException exception)
        {
            throw new ModManagerException($"{Path.GetFileName(rescriptFile)} is not a valid .rescript archive.", exception);
        }
    }

    /// <summary>Atomically updates rescript.yaml and optional replacement files inside an existing .rescript archive.</summary>
    public static RescriptLayout Update(
        string rescriptFile,
        RescriptManifest updatedManifest,
        IReadOnlyDictionary<string, string>? replacementFiles = null)
    {
        RequireArchive(rescriptFile);
        var validated = updatedManifest.Validate();
        var fullPath = Path.GetFullPath(rescriptFile);
        var tempDir = Path.Combine(Path.GetTempPath(), "remm-rescript-" + Guid.NewGuid().ToString("N"));
        var tempArchive = $"{fullPath}.{Guid.NewGuid():N}.tmp";

        try
        {
            Directory.CreateDirectory(tempDir);
            Extract(fullPath, tempDir);

            if (replacementFiles is not null)
            {
                foreach (var (relativePath, sourcePath) in replacementFiles)
                {
                    if (!File.Exists(sourcePath))
                        throw new ModManagerException($"File \"{sourcePath}\" does not exist.");
                    var destination = Resolve(tempDir, relativePath);
                    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                    File.Copy(sourcePath, destination, overwrite: true);
                }
            }

            File.WriteAllText(Path.Combine(tempDir, RescriptYaml.FileName), RescriptYaml.Serialize(validated));
            var layout = ValidateDirectory(tempDir);
            Pack(tempDir, tempArchive, overwrite: true);
            File.Move(tempArchive, fullPath, overwrite: true);
            return layout;
        }
        finally
        {
            if (File.Exists(tempArchive)) File.Delete(tempArchive);
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    private static string SelectPlugin(
        IReadOnlyList<string> files, IReadOnlyDictionary<string, string> fileMap, Func<string, bool>? isLoaderBinary)
    {
        var nonLoader = files
            .Where(name => !name.Equals(RescriptYaml.FileName, StringComparison.OrdinalIgnoreCase))
            .Where(name => !(IsBinary(name) && isLoaderBinary is not null && isLoaderBinary(fileMap[name])))
            .ToList();

        var candidates = nonLoader.Where(name => name.EndsWith(".asi", StringComparison.OrdinalIgnoreCase)).ToList();
        if (candidates.Count == 0)
            candidates = nonLoader.Where(name => name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)).ToList();

        if (candidates.Count == 0)
            throw new ModManagerException("No plugin (.asi or .dll) was found in the .rescript package.");
        if (candidates.Count > 1)
            throw new ModManagerException($"Several plugins were found in the .rescript package ({string.Join(", ", candidates)}).");

        return candidates[0];
    }

    private static void RequireArchive(string rescriptFile)
    {
        if (!File.Exists(rescriptFile))
            throw new ModManagerException($"{rescriptFile} does not exist.");
    }

    private static bool IsBinary(string name) =>
        name.EndsWith(".asi", StringComparison.OrdinalIgnoreCase)
        || name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase);

    private static IReadOnlyList<string> ListFiles(string root)
    {
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            AttributesToSkip = FileAttributes.ReparsePoint,
            IgnoreInaccessible = false,
        };
        return Directory.EnumerateFiles(root, "*", options)
            .Select(path => RelativePath.Normalize(Path.GetRelativePath(root, path)))
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string Resolve(string root, string relativePath) =>
        Path.Combine(root, RelativePath.Require(relativePath).Replace('/', Path.DirectorySeparatorChar));
}
