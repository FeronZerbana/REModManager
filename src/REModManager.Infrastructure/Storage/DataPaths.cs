namespace REModManager.Infrastructure.Storage;

/// <summary>Where the manager keeps its own data, always outside the game folder.</summary>
public sealed class DataPaths(string root)
{
    public string Root { get; } = Path.GetFullPath(root);

    public string SettingsFile => Path.Combine(Root, "settings.json");

    public string Profiles => Path.Combine(Root, "profiles");

    public string Logs => Path.Combine(Root, "logs");

    public string Downloads => Path.Combine(Root, "downloads");

    public string Staging => Path.Combine(Root, "staging");

    public string Library(string gameId) => Path.Combine(Root, "library", gameId);

    public string Backups(string gameId) => Path.Combine(Root, "backups", gameId);

    public string StateFile(string gameId) => Path.Combine(Root, "state", gameId + ".json");

    public static DataPaths Default() => new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create),
        "REModManager"));
}
