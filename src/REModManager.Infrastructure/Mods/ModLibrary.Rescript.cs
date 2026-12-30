using REModManager.Core.Common;
using REModManager.Core.Games;
using REModManager.Core.Mods;
using REModManager.Infrastructure.Storage;
using REModManager.Rescript;

namespace REModManager.Infrastructure.Mods;

public sealed partial class ModLibrary
{
    public LibraryMod ImportRescript(GameProfile profile, string source)
    {
        var staging = Path.Combine(paths.Staging, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        try
        {
            var layout = RescriptPackage.Extract(source, staging, IsBundledLoader);
            var id = UniqueId(profile.Id, layout.Manifest.Name);
            return WriteRescriptMod(profile, id, layout, staging, existing: null, existingUserIni: null);
        }
        finally
        {
            FileSystem.DeleteDirectory(staging);
        }
    }

    public LibraryMod ReplaceRescript(
        GameProfile profile, string existingModId, string source, string? existingUserIniContent)
    {
        var modFolder = Path.Combine(paths.Library(profile.Id), RelativePath.Require(existingModId));
        var existing = Read(profile.Id, modFolder).Manifest;
        var staging = Path.Combine(paths.Staging, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        try
        {
            var layout = RescriptPackage.Extract(source, staging, IsBundledLoader);
            return WriteRescriptMod(profile, existingModId, layout, staging, existing, existingUserIniContent);
        }
        finally
        {
            FileSystem.DeleteDirectory(staging);
        }
    }

    private LibraryMod WriteRescriptMod(
        GameProfile profile,
        string id,
        RescriptLayout layout,
        string staging,
        ModManifest? existing,
        string? existingUserIni)
    {
        var manifest = layout.Manifest;
        var entrySource = FileSystem.Resolve(staging, layout.EntryRelativePath);
        var architecture = inspector.Inspect(entrySource).Architecture;
        if (architecture != profile.Architecture)
            throw new ModManagerException(
                $"{RelativePath.FileName(layout.EntryRelativePath)} is {architecture}, but {profile.Name} needs {profile.Architecture}.");

        var sources = layout.AllFiles.ToDictionary(
            path => path,
            path => FileSystem.Resolve(staging, path),
            StringComparer.OrdinalIgnoreCase);
        var hooks = ReadHooks(layout.EntryRelativePath, sources);
        var root = layout.EntryRelativePath[..(layout.EntryRelativePath.LastIndexOf('/') + 1)];
        var entryFile = $"{manifest.Name}.asi";
        var images = layout.AllFiles
            .Where(path => path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            .ToList();
        var payload = layout.AllFiles
            .Where(path => !path.Equals(RescriptYaml.FileName, StringComparison.OrdinalIgnoreCase))
            .Where(path => !path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            .Where(path => !path.Equals(root + HookManifest.FileName, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var modFolder = Path.Combine(paths.Library(profile.Id), id);
        var filesFolder = FilesFolder(profile.Id, id);
        var imagesFolder = Path.Combine(modFolder, ImagesFolderName);
        var backupFiles = Path.Combine(staging, "_prev_files");
        var backupImages = Path.Combine(staging, "_prev_images");
        var backupManifest = Path.Combine(staging, "_prev_mod.json");
        var hasPrevious = existing is not null && Directory.Exists(modFolder);
        if (hasPrevious)
        {
            if (Directory.Exists(filesFolder)) Directory.Move(filesFolder, backupFiles);
            if (Directory.Exists(imagesFolder)) Directory.Move(imagesFolder, backupImages);
            var prevManifestPath = Path.Combine(modFolder, ManifestName);
            if (File.Exists(prevManifestPath)) FileSystem.Move(prevManifestPath, backupManifest);
        }

        try
        {
            var storedConfig = CopyPayload(
                payload, sources, root, layout.EntryRelativePath, entryFile, filesFolder, manifest, existingUserIni);
            var (storedPreview, gallery) = CopyImages(images, sources, imagesFolder, manifest.PreviewImage);

            var companions = CompanionFileScanner.Scan(entrySource)
                .Concat(existing?.CompanionFiles ?? [])
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            var nextManifest = new ModManifest
            {
                Id = id,
                Name = manifest.Name,
                Version = manifest.Version,
                Description = manifest.Description,
                TargetGame = manifest.Game,
                TargetExecutable = manifest.Executable,
                Mode = existing?.Mode ?? DeploymentMode.Plugin,
                EntryFile = entryFile,
                Architecture = profile.Architecture,
                ImportedAt = existing?.ImportedAt ?? DateTimeOffset.UtcNow,
                CompanionFiles = companions,
                DeclaredHooks = hooks.Count > 0 ? hooks : existing?.DeclaredHooks ?? [],
                ConfigFile = storedConfig,
                ConfigTarget = manifest.ConfigTarget,
                PreviewImage = storedPreview,
                GalleryImages = gallery,
            };
            Save(profile.Id, nextManifest);
            return Read(profile.Id, modFolder);
        }
        catch
        {
            RestoreBackup(hasPrevious, profile.Id, id, modFolder, filesFolder, imagesFolder, backupFiles, backupImages, backupManifest);
            throw;
        }
    }

    private static (string? Preview, IReadOnlyList<string> Gallery) CopyImages(
        IReadOnlyList<string> images,
        IReadOnlyDictionary<string, string> sources,
        string imagesFolder,
        string? previewRelative)
    {
        if (images.Count == 0) return (null, []);

        var ordered = images
            .OrderByDescending(path => previewRelative is not null && path.Equals(previewRelative, StringComparison.OrdinalIgnoreCase))
            .ThenBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToList();

        string? storedPreview = null;
        var gallery = new List<string>(ordered.Count);
        foreach (var image in ordered)
        {
            var storedRelative = $"{ImagesFolderName}/{RelativePath.Require(image)}";
            FileSystem.Copy(sources[image], FileSystem.Resolve(Path.GetDirectoryName(imagesFolder)!, storedRelative));
            gallery.Add(storedRelative);
            if (previewRelative is not null && image.Equals(previewRelative, StringComparison.OrdinalIgnoreCase))
                storedPreview = storedRelative;
        }

        return (storedPreview, gallery);
    }

    private static string? CopyPayload(
        IReadOnlyList<string> payload,
        IReadOnlyDictionary<string, string> sources,
        string root,
        string entryRelativePath,
        string entryFile,
        string filesFolder,
        RescriptManifest manifest,
        string? existingUserIni)
    {
        string? storedConfig = null;
        foreach (var file in payload)
        {
            var relative = file.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? file[root.Length..] : file;
            var target = file.Equals(entryRelativePath, StringComparison.OrdinalIgnoreCase) ? entryFile : relative;
            var destination = FileSystem.Resolve(filesFolder, target);
            if (manifest.Config is not null && file.Equals(manifest.Config, StringComparison.OrdinalIgnoreCase))
            {
                storedConfig = target;
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                var content = File.ReadAllText(sources[file]);
                if (existingUserIni is not null) content = IniBooleanDocument.MergeIni(content, existingUserIni);
                File.WriteAllText(destination, content);
            }
            else
            {
                FileSystem.Copy(sources[file], destination);
            }
        }

        return storedConfig;
    }

    private void RestoreBackup(
        bool hasPrevious,
        string gameId,
        string id,
        string modFolder,
        string filesFolder,
        string imagesFolder,
        string backupFiles,
        string backupImages,
        string backupManifest)
    {
        if (!hasPrevious)
        {
            Remove(gameId, id);
            return;
        }

        FileSystem.DeleteDirectory(filesFolder);
        FileSystem.DeleteDirectory(imagesFolder);
        if (Directory.Exists(backupFiles)) Directory.Move(backupFiles, filesFolder);
        if (Directory.Exists(backupImages)) Directory.Move(backupImages, imagesFolder);
        if (File.Exists(backupManifest)) File.Move(backupManifest, Path.Combine(modFolder, ManifestName), overwrite: true);
    }
}
