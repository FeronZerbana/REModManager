using System.Text;
using REModManager.Core.Common;
using REModManager.Core.Games;
using REModManager.Core.Mods;
using REModManager.Infrastructure.Games;
using REModManager.Infrastructure.Loader;
using REModManager.Infrastructure.Storage;

namespace REModManager.Infrastructure.Mods;

/// <summary>The manager's own copy of every mod: library/{game}/{mod}/mod.json and files/.</summary>
public sealed class ModLibrary(DataPaths paths, IPeInspector inspector)
{
    private const string ManifestName = "mod.json";

    public string FilesFolder(string gameId, string modId) => Path.Combine(paths.Library(gameId), modId, "files");

    public IReadOnlyList<LibraryMod> Load(string gameId)
    {
        var library = paths.Library(gameId);
        if (!Directory.Exists(library)) return [];
        return Directory.EnumerateDirectories(library)
            .Where(folder => File.Exists(Path.Combine(folder, ManifestName)))
            .Select(folder => Read(gameId, folder))
            .OrderBy(mod => mod.Manifest.ImportedAt)
            .ToList();
    }

    public LibraryMod Import(GameProfile profile, string source, string? pluginName = null)
    {
        var staging = Path.Combine(paths.Staging, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        try
        {
            var set = ImportSource.Open(source, staging);
            var (entry, files) = Select(profile, set);
            var architecture = inspector.Inspect(set.Files[entry]).Architecture;
            if (architecture != profile.Architecture)
                throw new ModManagerException($"{RelativePath.FileName(entry)} is {architecture}, but {profile.Name} needs {profile.Architecture}.");
            var name = pluginName is null ? set.SuggestedName : NormalizePluginName(pluginName);
            var renamedEntry = pluginName is null ? null : $"{name}.asi";
            return Store(profile, name, entry, renamedEntry, files, set.Files, ReadHooks(entry, set.Files));
        }
        finally
        {
            FileSystem.DeleteDirectory(staging);
        }
    }

    public void Save(string gameId, ModManifest manifest)
    {
        manifest.Validate();
        JsonFile.Write(Path.Combine(paths.Library(gameId), manifest.Id, ManifestName), manifest);
    }

    public void Remove(string gameId, string modId) =>
        FileSystem.DeleteDirectory(Path.Combine(paths.Library(gameId), RelativePath.Require(modId)));

    private LibraryMod Read(string gameId, string folder)
    {
        var manifest = JsonFile.Read<ModManifest>(Path.Combine(folder, ManifestName));
        manifest.Validate();
        if (manifest.Id != Path.GetFileName(folder))
            throw new ModManagerException($"{folder}: the id in mod.json must match the folder name.");

        var files = FilesFolder(gameId, manifest.Id);
        return new LibraryMod(manifest, FileSystem.ListFiles(files)
            .Select(path => new ModFile(path, FileSystem.Hash(FileSystem.Resolve(files, path))))
            .ToList());
    }

    /// <summary>Picks the one plugin of a mod and the files that travel with it.</summary>
    private (string Entry, IReadOnlyList<string> Files) Select(GameProfile profile, ImportSet set)
    {
        // Mod packages often bundle the loader itself; it is managed separately.
        var loaders = set.Files.Keys.Where(name => IsDll(name) && IsBundledLoader(set.Files[name])).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var names = set.Files.Keys.Where(name => !loaders.Contains(name)).ToList();

        var candidates = names.Where(name => name.EndsWith(".asi", StringComparison.OrdinalIgnoreCase)).ToList();
        if (candidates.Count == 0) candidates = names.Where(IsDll).ToList();
        if (candidates.Count > 1)
        {
            var proxies = candidates.Where(name => RelativePath.FileName(name).Equals(profile.ProxyDll, StringComparison.OrdinalIgnoreCase)).ToList();
            if (proxies.Count == 1) candidates = proxies;
        }

        if (candidates.Count == 0)
            throw new ModManagerException("No plugin (.asi or .dll) was found. Asset mods (.arc) are not supported yet.");
        if (candidates.Count > 1)
            throw new ModManagerException($"Several plugins were found ({string.Join(", ", candidates)}). Import them one at a time.");

        var entry = candidates[0];
        var root = entry[..(entry.LastIndexOf('/') + 1)];
        // The hook manifest describes the mod to the manager, so it is read but never deployed.
        var files = names
            .Where(name => name.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            .Where(name => !name.Equals(root + HookManifest.FileName, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (files.Any(name => name[root.Length..].StartsWith("nativePC", StringComparison.OrdinalIgnoreCase)))
            throw new ModManagerException("This mod replaces game assets (nativePC). Asset mods are not supported yet.");
        return (entry, files);
    }

    /// <summary>Hooks declared by the manifest that sits next to the plugin, if there is one.</summary>
    private static IReadOnlyList<DeclaredHook> ReadHooks(string entry, IReadOnlyDictionary<string, string> sources)
    {
        var manifest = entry[..(entry.LastIndexOf('/') + 1)] + HookManifest.FileName;
        return sources.TryGetValue(manifest, out var path) ? HookManifestFile.Read(path) : [];
    }

    private LibraryMod Store(
        GameProfile profile, string name, string entry, string? renamedEntry,
        IReadOnlyList<string> files, IReadOnlyDictionary<string, string> sources,
        IReadOnlyList<DeclaredHook> hooks)
    {
        var id = UniqueId(profile.Id, name);
        var root = entry.LastIndexOf('/') + 1;
        var entryFile = renamedEntry ?? entry[root..];
        var folder = FilesFolder(profile.Id, id);
        try
        {
            foreach (var file in files)
            {
                var target = file.Equals(entry, StringComparison.OrdinalIgnoreCase) ? entryFile : file[root..];
                FileSystem.Copy(sources[file], FileSystem.Resolve(folder, target));
            }

            var manifest = new ModManifest
            {
                Id = id,
                Name = name,
                Mode = DeploymentMode.Plugin,
                EntryFile = entryFile,
                Architecture = profile.Architecture,
                Version = inspector.Inspect(sources[entry]).Version?.ToString(),
                ImportedAt = DateTimeOffset.UtcNow,
                CompanionFiles = CompanionFileScanner.Scan(sources[entry]),
                DeclaredHooks = hooks,
            };
            Save(profile.Id, manifest);
            return Read(profile.Id, Path.Combine(paths.Library(profile.Id), id));
        }
        catch
        {
            Remove(profile.Id, id);
            throw;
        }
    }

    public static string NormalizePluginName(string rawName)
    {
        var trimmed = rawName.Trim();
        if (trimmed.EndsWith(".asi", StringComparison.OrdinalIgnoreCase) ||
            trimmed.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed[..^4].Trim();
        }

        if (trimmed.Length == 0)
            throw new ModManagerException("Enter a name for the plugin file.");
        if (trimmed is "." or ".." || trimmed.EndsWith('.') || trimmed.Contains('/') || trimmed.Contains('\\'))
            throw new ModManagerException($"\"{rawName}\" is not a valid plugin file name.");
        if (trimmed.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new ModManagerException($"\"{rawName}\" contains invalid file name characters.");

        return trimmed;
    }

    private bool IsBundledLoader(string path)
    {
        try
        {
            return LoaderService.IsLoader(inspector.Inspect(path));
        }
        catch (ModManagerException)
        {
            return false;
        }
    }

    private string UniqueId(string gameId, string name)
    {
        var slug = new StringBuilder();
        foreach (var character in name.ToLowerInvariant())
        {
            if (char.IsAsciiLetterOrDigit(character)) slug.Append(character);
            else if (slug.Length > 0 && slug[^1] != '-') slug.Append('-');
        }

        var stem = slug.ToString().Trim('-');
        stem = stem.Length == 0 ? "mod" : stem[..Math.Min(stem.Length, 40)].Trim('-');
        var id = stem;
        for (var i = 2; Directory.Exists(Path.Combine(paths.Library(gameId), id)); i++) id = $"{stem}-{i}";
        return id;
    }

    private static bool IsDll(string name) => name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase);
}
