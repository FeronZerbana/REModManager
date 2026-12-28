using REModManager.Core.Games;
using REModManager.Core.State;

namespace REModManager.Infrastructure;

/// <summary>Named sets. Saving and deleting them never touches the game folder.</summary>
public sealed partial class ModManager
{
    /// <returns>The name as it was stored.</returns>
    public string SaveSet(GameProfile profile, string gamePath, string name)
    {
        var state = LoadState(profile, gamePath);
        var stored = ModSets.RequireNewName(state, name);
        Save(profile, gamePath, state with { Sets = [.. state.Sets, new ModSet(stored, state.Mods)] });
        return stored;
    }

    /// <summary>Replaces what a saved set holds with the current load order and enabled mods.</summary>
    public void UpdateSet(GameProfile profile, string gamePath, string name)
    {
        var state = LoadState(profile, gamePath);
        var target = ModSets.FindSaved(state, name);
        var sets = state.Sets.Select(set => set.Name == target.Name ? set with { Mods = state.Mods } : set);
        Save(profile, gamePath, state with { Sets = [.. sets] });
    }

    public void DeleteSet(GameProfile profile, string gamePath, string name)
    {
        var state = LoadState(profile, gamePath);
        var target = ModSets.FindSaved(state, name);
        Save(profile, gamePath, state with { Sets = [.. state.Sets.Where(set => set.Name != target.Name)] });
    }

    /// <summary>Switches to a set in one transaction: either all of it applies or nothing does.</summary>
    public void ApplySet(GameProfile profile, string gamePath, string name)
    {
        var state = LoadState(profile, gamePath);
        var set = ModSets.Find(state, name);
        Apply(profile, gamePath, state with { Mods = ModSets.Arrange(set, state.Mods) });
    }
}
