using REModManager.Core.Common;
using REModManager.Core.Deployment;
using REModManager.Core.Games;
using REModManager.Infrastructure.Mods;
using REModManager.Infrastructure.Storage;

namespace REModManager.Infrastructure.Deployment;

/// <summary>Applies a plan as one unit: any failure puts every file back.</summary>
public sealed class DeploymentExecutor(DataPaths paths, ModLibrary library)
{
    private sealed record Run(string GameId, string GamePath, string Staging, Stack<Action> Undo, List<(string Staged, string Name)> Backups);

    /// <param name="commit">Persists the new state. Runs inside the transaction.</param>
    public void Execute(GameProfile profile, string gamePath, DeploymentPlan plan, Action commit)
    {
        var run = new Run(profile.Id, gamePath, Path.Combine(paths.Staging, Guid.NewGuid().ToString("N")), new(), []);
        Directory.CreateDirectory(run.Staging);
        var rolledBack = true;
        try
        {
            foreach (var operation in plan.Operations) Apply(run, operation);
            commit();
            KeepBackups(run);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ModManagerException)
        {
            rolledBack = RollBack(run);
            var outcome = rolledBack ? "No files were changed." : $"Some files could not be restored; they are in {run.Staging}.";
            throw new ModManagerException($"{exception.Message} {outcome}", exception);
        }
        finally
        {
            // Staged originals are only discarded once they are no longer needed.
            if (rolledBack) FileSystem.DeleteDirectory(run.Staging);
        }

        RemoveEmptyFolders(profile, gamePath, plan);
    }

    private void Apply(Run run, FileOperation operation)
    {
        switch (operation)
        {
            case DeleteGameFile delete:
                Stage(run, Game(run, delete.GamePath));
                break;
            case BackupGameFile backup:
                var staged = Stage(run, Game(run, backup.GamePath));
                run.Backups.Add((staged, RelativePath.FileName(backup.GamePath)));
                break;
            case MoveGameFile move:
                Move(run, Game(run, move.From), Game(run, move.To));
                break;
            case CopyToGame copy:
                var target = Game(run, copy.GamePath);
                FileSystem.Copy(Library(run, copy.ModId, copy.LibraryPath), target);
                run.Undo.Push(() => File.Delete(target));
                break;
            case SaveToLibrary save:
                SaveFile(run, save);
                break;
            default:
                throw new InvalidOperationException($"Unknown operation {operation}.");
        }
    }

    private void SaveFile(Run run, SaveToLibrary save)
    {
        var destination = Library(run, save.ModId, save.LibraryPath);
        if (File.Exists(destination)) Stage(run, destination);

        var source = Game(run, save.GamePath);
        FileSystem.Copy(source, destination);
        run.Undo.Push(() => File.Delete(destination));
        Stage(run, source);
    }

    private static string Stage(Run run, string path)
    {
        var staged = Path.Combine(run.Staging, Guid.NewGuid().ToString("N"));
        Move(run, path, staged);
        return staged;
    }

    private static void Move(Run run, string from, string to)
    {
        FileSystem.Move(from, to);
        run.Undo.Push(() => FileSystem.Move(to, from));
    }

    private static bool RollBack(Run run)
    {
        var complete = true;
        while (run.Undo.TryPop(out var undo))
        {
            try
            {
                undo();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                complete = false;
            }
        }

        return complete;
    }

    private void KeepBackups(Run run)
    {
        foreach (var (staged, name) in run.Backups)
            FileSystem.Move(staged, Path.Combine(paths.Backups(run.GameId), $"{DateTime.Now:yyyyMMdd-HHmmss-fff}-{name}"));
    }

    private static void RemoveEmptyFolders(GameProfile profile, string gamePath, DeploymentPlan plan)
    {
        var emptied = plan.Operations
            .Select(operation => operation switch
            {
                DeleteGameFile delete => delete.GamePath,
                BackupGameFile backup => backup.GamePath,
                SaveToLibrary save => save.GamePath,
                MoveGameFile move => move.From,
                _ => null,
            })
            .OfType<string>();
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(FileSystem.Resolve(gamePath, profile.PluginFolder)));
        foreach (var path in emptied)
        {
            var resolved = Path.GetFullPath(FileSystem.Resolve(gamePath, path));
            var folder = Path.GetDirectoryName(resolved);
            while (folder is not null)
            {
                var trimmed = Path.TrimEndingDirectorySeparator(folder);
                if (trimmed.Length <= root.Length || !trimmed.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    break;
                FileSystem.DeleteIfEmpty(trimmed);
                folder = Path.GetDirectoryName(trimmed);
            }
        }
    }

    private static string Game(Run run, string relativePath)
    {
        // Game assets belong to Fluffy Mod Manager; this manager never writes there.
        if (RelativePath.Normalize(relativePath).StartsWith("nativePC", StringComparison.OrdinalIgnoreCase))
            throw new ModManagerException($"Refusing to change game assets: {relativePath}.");
        return FileSystem.Resolve(run.GamePath, relativePath);
    }

    private string Library(Run run, string modId, string relativePath) =>
        FileSystem.Resolve(library.FilesFolder(run.GameId, modId), relativePath);
}
