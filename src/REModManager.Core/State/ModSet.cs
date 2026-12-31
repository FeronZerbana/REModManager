using REModManager.Core.Common;

namespace REModManager.Core.State;

/// <summary>A saved copy of the load order and of which mods are enabled.</summary>
public sealed record ModSet(string Name, IReadOnlyList<ModStateEntry> Mods);

/// <summary>Portable JSON representation of a named mod set.</summary>
public sealed record ModSetExport(int Schema, string GameId, string Name, IReadOnlyList<ModStateEntry> Mods);

public static class ModSets
{
    /// <summary>Built in: every managed mod disabled.</summary>
    public const string VanillaName = "Vanilla";

    public const int MaximumNameLength = 40;

    /// <summary>The built-in set followed by the saved ones.</summary>
    public static IReadOnlyList<ModSet> All(GameState state) => [Vanilla(state.Mods), .. state.Sets];

    public static ModSet Find(GameState state, string name) =>
        All(state).FirstOrDefault(set => SameName(set.Name, name))
        ?? throw new ModManagerException($"There is no set named \"{name}\".");

    public static ModSet FindSaved(GameState state, string name)
    {
        if (IsVanilla(name)) throw new ModManagerException($"{VanillaName} is built in and cannot be changed.");
        return Find(state, name);
    }

    public static string RequireNewName(GameState state, string name)
    {
        var trimmed = name.Trim();
        if (trimmed.Length == 0) throw new ModManagerException("Enter a name for the set.");
        if (trimmed.Length > MaximumNameLength)
            throw new ModManagerException($"Set names are limited to {MaximumNameLength} characters.");
        if (All(state).Any(set => SameName(set.Name, trimmed)))
            throw new ModManagerException($"A set named \"{trimmed}\" already exists.");
        return trimmed;
    }

    /// <summary>The set's mods in its order, then the ones it does not know, disabled.</summary>
    public static IReadOnlyList<ModStateEntry> Arrange(ModSet set, IReadOnlyList<ModStateEntry> current)
    {
        var existing = current.Select(entry => entry.ModId).ToHashSet();
        var known = set.Mods.Where(entry => existing.Contains(entry.ModId)).ToList();
        var listed = known.Select(entry => entry.ModId).ToHashSet();
        var others = current.Where(entry => !listed.Contains(entry.ModId)).Select(entry => entry with { Enabled = false });
        return [.. known, .. others];
    }

    /// <summary>True when the same mods are enabled in the same order. Disabled mods do not count.</summary>
    public static bool Matches(ModSet set, IReadOnlyList<ModStateEntry> current) =>
        EnabledIds(Arrange(set, current)).SequenceEqual(EnabledIds(current));

    public static bool IsVanilla(string name) => SameName(name, VanillaName);

    private static ModSet Vanilla(IReadOnlyList<ModStateEntry> current) =>
        new(VanillaName, [.. current.Select(entry => entry with { Enabled = false })]);

    private static IEnumerable<string> EnabledIds(IEnumerable<ModStateEntry> mods) =>
        mods.Where(entry => entry.Enabled).Select(entry => entry.ModId);

    private static bool SameName(string first, string second) =>
        first.Equals(second, StringComparison.OrdinalIgnoreCase);
}
