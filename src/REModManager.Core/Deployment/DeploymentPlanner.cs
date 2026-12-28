using REModManager.Core.Common;
using REModManager.Core.State;

namespace REModManager.Core.Deployment;

public sealed record DeploymentPlan(IReadOnlyList<FileOperation> Operations, IReadOnlyList<ModDeployment> Deployments);

/// <summary>Computes the file operations that take the game folder from its current to its desired state.</summary>
public static class DeploymentPlanner
{
    private static readonly StringComparer PathComparer = StringComparer.OrdinalIgnoreCase;

    /// <param name="filesOnDisk">
    /// Hashes by game path of every existing file that is deployed, desired, or inside a managed folder.
    /// </param>
    public static DeploymentPlan Plan(
        IReadOnlyList<DesiredMod> desired,
        IReadOnlyList<ModDeployment> deployed,
        IReadOnlyDictionary<string, string> filesOnDisk)
    {
        RequireUniqueTargets(desired);

        var operations = new List<FileOperation>();
        var kept = new Dictionary<string, ModDeployment>();
        foreach (var deployment in deployed)
        {
            var target = desired.FirstOrDefault(mod => mod.ModId == deployment.ModId);
            var sameKind = target is not null && target.Folder is null == deployment.Folder is null;
            if (sameKind) kept[deployment.ModId] = deployment;
            else operations.AddRange(Withdraw(deployment, filesOnDisk));
        }

        var moves = new List<FileOperation>();
        var copies = new List<FileOperation>();
        var result = new List<ModDeployment>();
        foreach (var mod in desired)
        {
            var current = kept.GetValueOrDefault(mod.ModId);
            moves.AddRange(MoveFolder(current, mod, filesOnDisk));
            result.Add(DeployFiles(mod, current, filesOnDisk, WithdrawnPaths(operations), copies));
        }

        return new DeploymentPlan([.. operations, .. moves, .. copies], result);
    }

    private static void RequireUniqueTargets(IEnumerable<DesiredMod> desired)
    {
        var owners = new Dictionary<string, string>(PathComparer);
        foreach (var mod in desired)
        {
            foreach (var file in mod.Files)
            {
                if (!owners.TryAdd(file.GamePath, mod.ModId))
                    throw new ModManagerException(
                        $"\"{mod.ModId}\" and \"{owners[file.GamePath]}\" both need {file.GamePath}. Disable one of them first.");
            }
        }
    }

    private static IEnumerable<FileOperation> Withdraw(
        ModDeployment deployment, IReadOnlyDictionary<string, string> filesOnDisk)
    {
        var tracked = deployment.Files.ToDictionary(file => file.GamePath, PathComparer);
        var paths = tracked.Keys.Concat(FilesInside(deployment.Folder, filesOnDisk)).Distinct(PathComparer);
        foreach (var path in paths.Order(StringComparer.Ordinal))
        {
            if (!filesOnDisk.TryGetValue(path, out var hash)) continue;

            var record = tracked.GetValueOrDefault(path);
            if (record?.Sha256 == hash) yield return new DeleteGameFile(path);
            else if (IsBinary(path)) yield return new BackupGameFile(path);
            else
            {
                var libraryPath = record?.LibraryPath ?? path[(deployment.Folder!.Length + 1)..];
                yield return new SaveToLibrary(deployment.ModId, path, libraryPath);
            }
        }
    }

    private static IEnumerable<FileOperation> MoveFolder(
        ModDeployment? current, DesiredMod mod, IReadOnlyDictionary<string, string> filesOnDisk)
    {
        if (current?.Folder is null || current.Folder == mod.Folder) return [];
        return FilesInside(current.Folder, filesOnDisk)
            .Order(StringComparer.Ordinal)
            .Select(path => new MoveGameFile(path, mod.Folder + path[current.Folder.Length..]));
    }

    private static ModDeployment DeployFiles(
        DesiredMod mod,
        ModDeployment? current,
        IReadOnlyDictionary<string, string> filesOnDisk,
        HashSet<string> withdrawn,
        List<FileOperation> copies)
    {
        var files = new List<DeployedFile>();
        foreach (var file in mod.Files)
        {
            var record = current?.Files.FirstOrDefault(item => PathComparer.Equals(item.LibraryPath, file.LibraryPath));
            var insideFolder = mod.Folder is not null && file.GamePath.StartsWith(mod.Folder + "/", StringComparison.OrdinalIgnoreCase);
            var currentPath = current?.Folder is not null && insideFolder
                ? current.Folder + file.GamePath[mod.Folder!.Length..]
                : file.GamePath;
            var exists = filesOnDisk.ContainsKey(currentPath) && !withdrawn.Contains(currentPath);

            // A file inside the mod's own folder belongs to it even if the game created it there.
            if (exists && record is null && (!insideFolder || current?.Folder is null))
                throw new ModManagerException(
                    $"{currentPath} already exists in the game folder and was not installed by REModManager.");

            if (!exists) copies.Add(new CopyToGame(mod.ModId, file.LibraryPath, file.GamePath));
            var hash = exists && record is not null ? record.Sha256 : file.Sha256;
            files.Add(new DeployedFile(file.GamePath, file.LibraryPath, hash));
        }

        return new ModDeployment(mod.ModId, mod.Folder, files);
    }

    private static HashSet<string> WithdrawnPaths(IEnumerable<FileOperation> operations) =>
        operations.Select(operation => operation switch
        {
            DeleteGameFile delete => delete.GamePath,
            BackupGameFile backup => backup.GamePath,
            SaveToLibrary save => save.GamePath,
            _ => string.Empty,
        }).ToHashSet(PathComparer);

    private static IEnumerable<string> FilesInside(string? folder, IReadOnlyDictionary<string, string> filesOnDisk) =>
        folder is null
            ? []
            : filesOnDisk.Keys.Where(path => path.StartsWith(folder + "/", StringComparison.OrdinalIgnoreCase));

    private static bool IsBinary(string path) =>
        Path.GetExtension(path).ToLowerInvariant() is ".asi" or ".dll" or ".exe";
}
