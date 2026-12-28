namespace REModManager.Core.State;

public sealed record ModStateEntry(string ModId, bool Enabled);

/// <summary>A file written to the game folder. The hash is the content at deployment time.</summary>
public sealed record DeployedFile(string GamePath, string LibraryPath, string Sha256);

/// <param name="Folder">Numbered plugin folder, or null when files sit in the game root.</param>
public sealed record ModDeployment(string ModId, string? Folder, IReadOnlyList<DeployedFile> Files);

/// <summary>Load order and deployed files of one game installation.</summary>
public sealed record GameState
{
    /// <summary>In load order.</summary>
    public IReadOnlyList<ModStateEntry> Mods { get; init; } = [];

    public IReadOnlyList<ModDeployment> Deployments { get; init; } = [];

    public IReadOnlyList<ModSet> Sets { get; init; } = [];
}
