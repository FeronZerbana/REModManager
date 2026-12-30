using REModManager.Core.Games;

namespace REModManager.Core.Mods;

public enum GameSignatureStatus
{
    Compatible,
    MissingSignature,
    Mismatch,
}

public static class GameSignatureCheck
{
    public const string MissingSignatureWarning =
        "This mod does not have an executable signature (this means it may have been designed for another game if you do not know how it was developed, and it may not work properly).";

    public const string MismatchWarning =
        "This mod will probably not work with your game.";

    public static GameSignatureStatus Evaluate(GameProfile profile, string? targetGame, string? targetExecutable)
    {
        var game = string.IsNullOrWhiteSpace(targetGame) ? null : targetGame.Trim();
        var exe = string.IsNullOrWhiteSpace(targetExecutable) ? null : targetExecutable.Trim();

        if (game is null && exe is null) return GameSignatureStatus.MissingSignature;
        if (game is not null && !game.Equals(profile.Id, StringComparison.OrdinalIgnoreCase))
            return GameSignatureStatus.Mismatch;
        if (exe is not null && !exe.Equals(profile.Executable, StringComparison.OrdinalIgnoreCase))
            return GameSignatureStatus.Mismatch;

        return GameSignatureStatus.Compatible;
    }

    public static string DescribeDeclared(string? targetGame, string? targetExecutable)
    {
        var game = string.IsNullOrWhiteSpace(targetGame) ? null : targetGame.Trim();
        var exe = string.IsNullOrWhiteSpace(targetExecutable) ? null : targetExecutable.Trim();
        return (game, exe) switch
        {
            (not null, not null) => $"{game} ({exe})",
            (not null, null) => game,
            (null, not null) => exe,
            _ => "none",
        };
    }
}
