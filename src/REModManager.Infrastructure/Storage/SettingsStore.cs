namespace REModManager.Infrastructure.Storage;

public sealed record AppSettings
{
    public string? SelectedGameId { get; init; }

    public Dictionary<string, string> GamePaths { get; init; } = [];

    /// <summary>Newest loader version seen online, per game.</summary>
    public Dictionary<string, string> LatestLoaderVersions { get; init; } = [];
}

public sealed class SettingsStore(DataPaths paths)
{
    public AppSettings Load() =>
        File.Exists(paths.SettingsFile) ? JsonFile.Read<AppSettings>(paths.SettingsFile) : new AppSettings();

    public void Save(AppSettings settings) => JsonFile.Write(paths.SettingsFile, settings);
}
