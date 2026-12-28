using System.IO.Compression;
using REModManager.Core.Common;
using REModManager.Infrastructure.Storage;

namespace REModManager.Infrastructure.Mods;

/// <summary>Files gathered from whatever the user picked: relative name to full source path.</summary>
internal sealed record ImportSet(string SuggestedName, IReadOnlyDictionary<string, string> Files);

internal static class ImportSource
{
    private const int MaximumEntries = 2000;
    private const long MaximumExtracted = 1024L * 1024 * 1024;

    /// <param name="staging">Empty folder used to extract archives.</param>
    public static ImportSet Open(string source, string staging)
    {
        var name = Path.GetFileNameWithoutExtension(source);
        if (Directory.Exists(source)) return FromFolder(Path.GetFileName(Path.TrimEndingDirectorySeparator(source)), source);
        if (!File.Exists(source)) throw new ModManagerException($"{source} does not exist.");

        switch (Path.GetExtension(source).ToLowerInvariant())
        {
            case ".zip":
                Extract(source, staging);
                return FromFolder(name, staging);
            case ".asi" or ".dll":
                return FromBinary(name, source);
            default:
                throw new ModManagerException("Only .asi, .dll, .zip files and folders can be imported.");
        }
    }

    private static ImportSet FromFolder(string name, string folder) => new(
        name,
        FileSystem.ListFiles(folder).ToDictionary(
            path => path,
            path => FileSystem.Resolve(folder, path),
            StringComparer.OrdinalIgnoreCase));

    private static ImportSet FromBinary(string name, string source)
    {
        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [Path.GetFileName(source)] = source };
        var settings = Path.ChangeExtension(source, ".ini");
        if (File.Exists(settings)) files[Path.GetFileName(settings)] = settings;
        return new ImportSet(name, files);
    }

    private static void Extract(string source, string staging)
    {
        try
        {
            using var archive = ZipFile.OpenRead(source);
            if (archive.Entries.Count > MaximumEntries) throw new ModManagerException("The archive has too many files.");

            long total = 0;
            foreach (var entry in archive.Entries)
            {
                var path = RelativePath.Normalize(entry.FullName);
                if (path.EndsWith('/')) continue;

                total += entry.Length;
                if (total > MaximumExtracted) throw new ModManagerException("The archive is too large.");

                var target = FileSystem.Resolve(staging, path);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                entry.ExtractToFile(target);
            }
        }
        catch (InvalidDataException exception)
        {
            throw new ModManagerException($"{Path.GetFileName(source)} is not a valid zip archive.", exception);
        }
    }
}
