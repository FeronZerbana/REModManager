using REModManager.Core.Common;
using REModManager.Core.Mods;

namespace REModManager.Rescript;

/// <summary>Manages an extracted temporary folder for editing a .rescript archive and repacking it safely.</summary>
public sealed class RescriptWorkspace(string packagePath) : IDisposable
{
    public string PackagePath { get; } = Path.GetFullPath(packagePath);

    public string? WorkingDirectory { get; private set; }

    public RescriptManifest Extract()
    {
        Cleanup();
        var dir = Path.Combine(Path.GetTempPath(), "REModManager", "rescript-edit-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var layout = RescriptPackage.Extract(PackagePath, dir);
            WorkingDirectory = dir;
            return layout.Manifest;
        }
        catch
        {
            DeleteDirectory(dir);
            throw;
        }
    }

    public string EnsureDirectory()
    {
        if (WorkingDirectory is not null && Directory.Exists(WorkingDirectory))
            return WorkingDirectory;
        Extract();
        return WorkingDirectory!;
    }

    public IReadOnlyList<string> ListFiles()
    {
        if (WorkingDirectory is null || !Directory.Exists(WorkingDirectory)) return [];
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            AttributesToSkip = FileAttributes.ReparsePoint,
        };
        return Directory.EnumerateFiles(WorkingDirectory, "*", options)
            .Select(path => RelativePath.Normalize(Path.GetRelativePath(WorkingDirectory, path)))
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public string ImportFile(string sourceFile)
    {
        var dir = EnsureDirectory();
        var relative = RelativePath.Normalize(Path.GetRelativePath(dir, sourceFile));
        if (!relative.StartsWith("../", StringComparison.Ordinal) && RelativePath.IsSafe(relative))
            return relative;

        var fileName = RelativePath.Require(Path.GetFileName(sourceFile));
        File.Copy(sourceFile, Path.Combine(dir, fileName), overwrite: true);
        return fileName;
    }

    public byte[]? ReadBytes(string relativePath)
    {
        if (!RelativePath.IsSafe(relativePath)) return null;
        if (WorkingDirectory is not null && Directory.Exists(WorkingDirectory))
        {
            var full = Path.Combine(WorkingDirectory, RelativePath.Require(relativePath).Replace('/', Path.DirectorySeparatorChar));
            return File.Exists(full) ? File.ReadAllBytes(full) : null;
        }

        return RescriptPackage.ReadFileBytes(PackagePath, relativePath);
    }

    public RescriptLayout Save(RescriptManifest manifest)
    {
        var dir = EnsureDirectory();
        var validated = manifest.Validate();
        var tempArchive = $"{PackagePath}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(Path.Combine(dir, RescriptYaml.FileName), RescriptYaml.Serialize(validated));
            var layout = RescriptPackage.ValidateDirectory(dir);
            RescriptPackage.Pack(dir, tempArchive, overwrite: true);
            File.Move(tempArchive, PackagePath, overwrite: true);
            Cleanup();
            return layout;
        }
        finally
        {
            if (File.Exists(tempArchive)) File.Delete(tempArchive);
        }
    }

    public void Cleanup()
    {
        var dir = WorkingDirectory;
        WorkingDirectory = null;
        if (dir is not null) DeleteDirectory(dir);
    }

    public void Dispose() => Cleanup();

    private static void DeleteDirectory(string dir)
    {
        if (!Directory.Exists(dir)) return;
        try
        {
            Directory.Delete(dir, recursive: true);
        }
        catch (IOException)
        {
            // Ignore locked temp files during cleanup.
        }
    }
}
