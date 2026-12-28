namespace REModManager.Core.Deployment;

/// <summary>One step of a deployment. Game paths are relative to the game folder.</summary>
public abstract record FileOperation;

public sealed record DeleteGameFile(string GamePath) : FileOperation;

public sealed record MoveGameFile(string From, string To) : FileOperation;

public sealed record CopyToGame(string ModId, string LibraryPath, string GamePath) : FileOperation;

/// <summary>Moves a file the user or the game changed back into the library.</summary>
public sealed record SaveToLibrary(string ModId, string GamePath, string LibraryPath) : FileOperation;

/// <summary>Moves a file into the backup folder.</summary>
public sealed record BackupGameFile(string GamePath) : FileOperation;
