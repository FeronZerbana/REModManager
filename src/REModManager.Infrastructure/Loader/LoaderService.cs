using System.IO.Compression;
using REModManager.Core.Common;
using REModManager.Core.Games;
using REModManager.Core.Loader;
using REModManager.Infrastructure.Games;
using REModManager.Infrastructure.Storage;

namespace REModManager.Infrastructure.Loader;

public sealed class LoaderService(
    DataPaths paths, IPeInspector inspector, ILoaderReleaseSource releases, IGameProcessProbe processes)
{
    private const string IdentityExport = "IsUltimateASILoader";
    private const string ProductName = "Ultimate-ASI-Loader";
    private const long MaximumDllSize = 64 * 1024 * 1024;

    public static bool IsLoader(PeInfo info) =>
        info.Exports.Contains(IdentityExport)
        || string.Equals(info.ProductName, ProductName, StringComparison.OrdinalIgnoreCase);

    public bool HasBundled(BinaryArchitecture architecture) =>
        BundledResourceName(architecture) is { } name
        && typeof(LoaderService).Assembly.GetManifestResourceInfo(name) is not null;

    /// <returns>The backup of the replaced DLL, or null when there was none.</returns>
    public string? InstallBundled(GameProfile profile, string gamePath, bool backupExisting = true)
    {
        if (processes.IsRunning(profile))
            throw new ModManagerException($"Close {profile.Name} before changing the loader.");

        var resourceName = BundledResourceName(profile.Architecture);
        using var stream = resourceName is not null
            ? typeof(LoaderService).Assembly.GetManifestResourceStream(resourceName)
            : null;
        if (stream is null)
            throw new ModManagerException($"No bundled {profile.Architecture} loader is available. Use Download and install or Install from file.");

        Directory.CreateDirectory(paths.Staging);
        var stagedArchive = Path.Combine(paths.Staging, Guid.NewGuid().ToString("N") + ".zip");
        try
        {
            using (var file = File.Create(stagedArchive))
            {
                stream.CopyTo(file);
            }

            return InstallFromFile(profile, gamePath, stagedArchive, backupExisting);
        }
        finally
        {
            if (File.Exists(stagedArchive)) File.Delete(stagedArchive);
        }
    }

    public void EnsurePluginFolder(GameProfile profile, string gamePath)
    {
        if (processes.IsRunning(profile))
            throw new ModManagerException($"Close {profile.Name} before changing its files.");

        try
        {
            Directory.CreateDirectory(Path.Combine(gamePath, profile.PluginFolder));
        }
        catch (UnauthorizedAccessException exception)
        {
            throw new ModManagerException($"No permission to write to {gamePath}.", exception);
        }
    }

    public string BackupProxy(GameProfile profile, string gamePath)
    {
        var target = Path.Combine(gamePath, profile.ProxyDll);
        var name = $"{DateTime.Now:yyyyMMdd-HHmmss-fff}-{profile.ProxyDll}";
        var backup = Path.Combine(paths.Backups(profile.Id), name);
        FileSystem.Copy(target, backup);
        return backup;
    }

    public LoaderStatus GetStatus(GameProfile profile, string gamePath, Version? latestKnown)
    {
        var installed = Path.Combine(gamePath, profile.ProxyDll);
        if (!File.Exists(installed)) return new LoaderStatus(LoaderCondition.Missing, LatestVersion: latestKnown);

        PeInfo info;
        try
        {
            info = inspector.Inspect(installed);
        }
        catch (ModManagerException)
        {
            return new LoaderStatus(LoaderCondition.ForeignDll, LatestVersion: latestKnown);
        }

        var condition = !IsLoader(info) ? LoaderCondition.ForeignDll
            : info.Architecture != profile.Architecture ? LoaderCondition.WrongArchitecture
            : info.Version is not null && info.Version < latestKnown ? LoaderCondition.Outdated
            : LoaderCondition.Installed;
        return new LoaderStatus(condition, info.Architecture, info.Version, latestKnown);
    }

    public Task<LoaderRelease> CheckLatestAsync(GameProfile profile, CancellationToken cancellationToken) =>
        releases.GetLatestAsync(profile, cancellationToken);

    /// <returns>The backup of the replaced DLL, or null when there was none.</returns>
    public async Task<string?> InstallLatestAsync(GameProfile profile, string gamePath, CancellationToken cancellationToken)
    {
        var release = await releases.GetLatestAsync(profile, cancellationToken);
        Directory.CreateDirectory(paths.Downloads);
        var archive = Path.Combine(paths.Downloads, release.AssetName);
        await releases.DownloadAsync(release, archive, cancellationToken);
        if (!FileSystem.Hash(archive).Equals(release.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(archive);
            throw new ModManagerException("The download does not match the checksum published by GitHub. Nothing was installed.");
        }

        return InstallFromFile(profile, gamePath, archive);
    }

    /// <summary>Accepts the loader DLL itself or a release archive containing it.</summary>
    public string? InstallFromFile(GameProfile profile, string gamePath, string source, bool backupExisting = true)
    {
        if (processes.IsRunning(profile))
            throw new ModManagerException($"Close {profile.Name} before changing the loader.");

        Directory.CreateDirectory(paths.Staging);
        var staged = Path.Combine(paths.Staging, Guid.NewGuid().ToString("N") + ".dll");
        try
        {
            Stage(profile, source, staged);
            var info = inspector.Inspect(staged);
            if (!IsLoader(info))
                throw new ModManagerException($"{Path.GetFileName(source)} is not Ultimate ASI Loader.");
            if (info.Architecture != profile.Architecture)
                throw new ModManagerException($"This loader is {info.Architecture}, but {profile.Name} needs {profile.Architecture}.");
            var backup = Replace(profile, gamePath, staged, backupExisting);
            EnsurePluginFolder(profile, gamePath);
            return backup;
        }
        finally
        {
            File.Delete(staged);
        }
    }

    private static void Stage(GameProfile profile, string source, string staged)
    {
        if (!Path.GetExtension(source).Equals(".zip", StringComparison.OrdinalIgnoreCase))
        {
            File.Copy(source, staged);
            return;
        }

        try
        {
            using var archive = ZipFile.OpenRead(source);
            var dlls = archive.Entries.Where(entry => entry.Name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)).ToList();
            var entry = dlls.FirstOrDefault(item => item.Name.Equals(profile.ProxyDll, StringComparison.OrdinalIgnoreCase))
                ?? (dlls.Count == 1 ? dlls[0] : null)
                ?? throw new ModManagerException($"The archive does not contain {profile.ProxyDll}.");
            if (entry.Length > MaximumDllSize) throw new ModManagerException("The DLL in the archive is too large.");
            entry.ExtractToFile(staged);
        }
        catch (InvalidDataException exception)
        {
            throw new ModManagerException($"{Path.GetFileName(source)} is not a valid zip archive.", exception);
        }
    }

    private string? Replace(GameProfile profile, string gamePath, string staged, bool backupExisting)
    {
        var target = Path.Combine(gamePath, profile.ProxyDll);
        string? backup = null;
        try
        {
            if (backupExisting && File.Exists(target)) backup = BackupProxy(profile, gamePath);
            File.Copy(staged, target, overwrite: true);
            return backup;
        }
        catch (UnauthorizedAccessException exception)
        {
            throw new ModManagerException($"No permission to write to {gamePath}.", exception);
        }
    }

    private static string? BundledResourceName(BinaryArchitecture architecture) => architecture switch
    {
        BinaryArchitecture.X86 => "Loader.loader-win32.zip",
        BinaryArchitecture.X64 => "Loader.loader-x64.zip",
        _ => null,
    };
}
