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
        var payload = layout.AllFiles
            .Where(path => !path.Equals(RescriptYaml.FileName, StringComparison.OrdinalIgnoreCase))
            .Where(path => manifest.Image is null || !path.Equals(manifest.Image, StringComparison.OrdinalIgnoreCase))
            .Where(path => !path.Equals(root + HookManifest.FileName, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var modFolder = Path.Combine(paths.Library(profile.Id), id);
        var filesFolder = FilesFolder(profile.Id, id);
        var backupFiles = Path.Combine(staging, "_prev_files");
        var backupManifest = Path.Combine(staging, "_prev_mod.json");
        var backupPreview = Path.Combine(staging, "_prev_preview.png");
        var hasPrevious = existing is not null && Directory.Exists(modFolder);
        if (hasPrevious)
        {
            if (Directory.Exists(filesFolder)) Directory.Move(filesFolder, backupFiles);
            var prevManifestPath = Path.Combine(modFolder, ManifestName);
            if (File.Exists(prevManifestPath)) FileSystem.Move(prevManifestPath, backupManifest);
            var prevPreviewPath = Path.Combine(modFolder, PreviewFileName);
            if (File.Exists(prevPreviewPath)) FileSystem.Move(prevPreviewPath, backupPreview);
        }

        try
        {
            var storedConfig = CopyPayload(
                payload, sources, root, layout.EntryRelativePath, entryFile, filesFolder, manifest, existingUserIni);
            string? storedPreview = null;
            if (manifest.Image is not null)
            {
                storedPreview = PreviewFileName;
                FileSystem.Copy(sources[manifest.Image], Path.Combine(modFolder, PreviewFileName));
            }

            var companions = CompanionFileScanner.Scan(entrySource)
                .Concat(existing?.CompanionFiles ?? [])
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            var nextManifest = new ModManifest
            {
                Id = id,
                Name = manifest.Name,
                Version = manifest.Version,
                Mode = existing?.Mode ?? DeploymentMode.Plugin,
                EntryFile = entryFile,
                Architecture = profile.Architecture,
                ImportedAt = existing?.ImportedAt ?? DateTimeOffset.UtcNow,
                CompanionFiles = companions,
                DeclaredHooks = hooks.Count > 0 ? hooks : existing?.DeclaredHooks ?? [],
                ConfigFile = storedConfig,
                ConfigTarget = manifest.ConfigTarget,
                PreviewImage = storedPreview,
            };
            Save(profile.Id, nextManifest);
            return Read(profile.Id, modFolder);
        }
        catch
        {
            RestoreBackup(hasPrevious, profile.Id, id, modFolder, filesFolder, backupFiles, backupManifest, backupPreview);
            throw;
        }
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
        string backupFiles,
        string backupManifest,
        string backupPreview)
    {
        if (!hasPrevious)
        {
            Remove(gameId, id);
            return;
        }

        FileSystem.DeleteDirectory(filesFolder);
        if (Directory.Exists(backupFiles)) Directory.Move(backupFiles, filesFolder);
        if (File.Exists(backupManifest)) File.Move(backupManifest, Path.Combine(modFolder, ManifestName), overwrite: true);
        if (File.Exists(backupPreview)) File.Move(backupPreview, Path.Combine(modFolder, PreviewFileName), overwrite: true);
    }
}
