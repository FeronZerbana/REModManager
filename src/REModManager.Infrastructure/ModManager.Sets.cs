using REModManager.Core.Common;
using REModManager.Core.Games;
using REModManager.Core.State;
using REModManager.Infrastructure.Storage;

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

    /// <summary>Exports a saved set to a portable JSON file.</summary>
    public void ExportSet(GameProfile profile, string gamePath, string name, string destinationPath)
    {
        var state = LoadState(profile, gamePath);
        var target = ModSets.FindSaved(state, name);
        JsonFile.Write(destinationPath, new ModSetExport(1, profile.Id, target.Name, target.Mods));
    }

    /// <summary>Reads and validates a mod set export file.</summary>
    public ModSetExport ReadSetExport(string sourcePath)
    {
        if (!File.Exists(sourcePath))
            throw new ModManagerException($"\"{sourcePath}\" does not exist.");

        var export = JsonFile.Read<ModSetExport>(sourcePath);
        if (export.Schema != 1)
            throw new ModManagerException($"Unsupported mod set schema version: {export.Schema}.");
        var name = (export.Name ?? string.Empty).Trim();
        if (name.Length == 0)
            throw new ModManagerException("The exported set has no name.");
        if (name.Length > ModSets.MaximumNameLength)
            throw new ModManagerException($"Set names are limited to {ModSets.MaximumNameLength} characters.");
        if (ModSets.IsVanilla(name))
            throw new ModManagerException($"{ModSets.VanillaName} is built in and cannot be imported.");
        if (export.Mods is null)
            throw new ModManagerException("The exported set contains no mod list.");

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var mods = new List<ModStateEntry>();
        foreach (var entry in export.Mods)
        {
            if (entry is null || string.IsNullOrWhiteSpace(entry.ModId)) continue;
            if (seen.Add(entry.ModId)) mods.Add(entry);
        }

        return export with { Name = name, Mods = mods };
    }

    /// <summary>Imports a validated mod set export, optionally replacing an existing set with the same name.</summary>
    /// <returns>The stored set name and the count of mods referenced by the set that are not installed.</returns>
    public (string Name, int MissingCount) ImportSet(GameProfile profile, string gamePath, ModSetExport export, bool replaceExisting)
    {
        var state = LoadState(profile, gamePath);
        var existing = state.Sets.FirstOrDefault(set => set.Name.Equals(export.Name, StringComparison.OrdinalIgnoreCase));
        if (existing is not null && !replaceExisting)
            throw new ModManagerException($"A set named \"{existing.Name}\" already exists.");

        var installed = state.Mods.Select(entry => entry.ModId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missingCount = export.Mods.Count(entry => !installed.Contains(entry.ModId));
        var imported = new ModSet(export.Name, export.Mods);
        var updatedSets = existing is null
            ? [.. state.Sets, imported]
            : state.Sets.Select(set => set.Name == existing.Name ? imported : set).ToList();

        Save(profile, gamePath, state with { Sets = updatedSets });
        return (export.Name, missingCount);
    }

    /// <summary>Switches to a set in one transaction: either all of it applies or nothing does.</summary>
    public void ApplySet(GameProfile profile, string gamePath, string name)
    {
        var state = LoadState(profile, gamePath);
        var set = ModSets.Find(state, name);
        Apply(profile, gamePath, state with { Mods = ModSets.Arrange(set, state.Mods) });
    }
}
