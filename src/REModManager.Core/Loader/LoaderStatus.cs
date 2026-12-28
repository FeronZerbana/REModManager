using REModManager.Core.Games;

namespace REModManager.Core.Loader;

public enum LoaderCondition
{
    Missing,
    Installed,
    Outdated,
    WrongArchitecture,

    /// <summary>The proxy DLL exists but is not Ultimate ASI Loader, usually a mod.</summary>
    ForeignDll,
}

public sealed record LoaderStatus(
    LoaderCondition Condition,
    BinaryArchitecture Architecture = BinaryArchitecture.Unknown,
    Version? InstalledVersion = null,
    Version? LatestVersion = null);

/// <param name="Sha256">Lowercase hash of the archive published by GitHub.</param>
public sealed record LoaderRelease(Version Version, string AssetName, Uri DownloadUri, string Sha256);

public interface ILoaderReleaseSource
{
    Task<LoaderRelease> GetLatestAsync(GameProfile profile, CancellationToken cancellationToken);

    Task DownloadAsync(LoaderRelease release, string destination, CancellationToken cancellationToken);
}

/// <summary>Loader options that decide whether deployed mods are loaded.</summary>
public sealed record LoaderSettings(bool LoadPlugins = true, bool LoadRecursively = true);
