using REModManager.Core.Games;

namespace REModManager.App.ViewModels;

/// <summary>An entry in the game selector dropdown, or a divider between built-in and custom games.</summary>
public sealed record GameSelectorItem(GameProfile? Profile, bool IsSeparator)
{
    public string DisplayName => Profile?.Name ?? string.Empty;

    public static GameSelectorItem Separator { get; } = new(null, true);

    public static (IReadOnlyList<GameProfile> Ordered, IReadOnlyList<GameSelectorItem> Items) BuildList(
        IReadOnlyList<GameProfile> profiles,
        Func<string, bool> isBuiltIn)
    {
        var builtIn = profiles.Where(profile => isBuiltIn(profile.Id)).OrderBy(profile => profile.Name).ToList();
        var custom = profiles.Where(profile => !isBuiltIn(profile.Id)).OrderBy(profile => profile.Name).ToList();

        List<GameProfile> ordered = [.. builtIn, .. custom];
        List<GameSelectorItem> items = [.. builtIn.Select(profile => new GameSelectorItem(profile, false))];
        if (builtIn.Count > 0 && custom.Count > 0) items.Add(Separator);
        items.AddRange(custom.Select(profile => new GameSelectorItem(profile, false)));
        return (ordered, items);
    }
}
