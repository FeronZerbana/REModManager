using REModManager.Core.State;

namespace REModManager.Infrastructure.Storage;

/// <summary>State of one game, tied to the folder it was deployed into.</summary>
public sealed record StoredGameState
{
    public string? GamePath { get; init; }

    public GameState State { get; init; } = new();
}

public sealed class GameStateStore(DataPaths paths)
{
    public StoredGameState Load(string gameId)
    {
        var file = paths.StateFile(gameId);
        return File.Exists(file) ? JsonFile.Read<StoredGameState>(file) : new StoredGameState();
    }

    public void Save(string gameId, StoredGameState state) => JsonFile.Write(paths.StateFile(gameId), state);
}
