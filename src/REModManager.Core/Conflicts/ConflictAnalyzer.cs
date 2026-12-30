using System.Globalization;
using REModManager.Core.Common;
using REModManager.Core.Games;
using REModManager.Core.Loader;
using REModManager.Core.Mods;

namespace REModManager.Core.Conflicts;

public enum ConflictSeverity
{
    Warning,
    Error,
}

/// <param name="ModIds">Affected mods. Empty when the whole game is affected.</param>
public sealed record Conflict(ConflictSeverity Severity, string Message, IReadOnlyList<string> ModIds);

public sealed record ConflictInput(
    GameProfile Profile,
    IReadOnlyList<LibraryMod> EnabledMods,
    IReadOnlyList<UnmanagedMod> UnmanagedMods,
    LoaderSettings LoaderSettings);

public static class ConflictAnalyzer
{
    private static readonly Func<ConflictInput, IEnumerable<Conflict>>[] Rules =
    [
        MultipleChainedMods,
        SharedRootFiles,
        DuplicatePlugins,
        WrongArchitecture,
        WrongGameSignature,
        DisabledLoading,
        InvalidHookAddresses,
        OverlappingHooks,
    ];

    public static IReadOnlyList<Conflict> Analyze(ConflictInput input) =>
        Rules.SelectMany(rule => rule(input)).ToList();

    private static IEnumerable<Conflict> MultipleChainedMods(ConflictInput input)
    {
        var chained = ChainedMods(input).ToList();
        if (chained.Count > 1)
            yield return Between(ConflictSeverity.Error, chained, $"all need {input.Profile.ChainedDll}. Only one can be active.");

        if (chained.Count > 0 && input.UnmanagedMods.Any(mod => mod.Mode == DeploymentMode.ChainedProxy))
            yield return Between(ConflictSeverity.Error, chained, $"needs {input.Profile.ChainedDll}, which is already in use by an unmanaged file.");
    }

    private static IEnumerable<Conflict> SharedRootFiles(ConflictInput input) =>
        ChainedMods(input)
            .SelectMany(mod => mod.Files
                .Where(file => file.Path != mod.Manifest.EntryFile)
                .Select(file => (mod, file.Path)))
            .GroupBy(item => item.Path, item => item.mod, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => Between(ConflictSeverity.Error, [.. group], $"install the same file, {group.Key}."));

    private static IEnumerable<Conflict> DuplicatePlugins(ConflictInput input)
    {
        foreach (var group in input.EnabledMods.GroupBy(mod => mod.EntrySha256).Where(group => group.Count() > 1))
            yield return Between(ConflictSeverity.Error, [.. group], "contain the same plugin, which would load twice.");

        foreach (var mod in input.EnabledMods)
        {
            foreach (var unmanaged in input.UnmanagedMods)
            {
                if (unmanaged.Sha256 == mod.EntrySha256)
                    yield return Between(ConflictSeverity.Error, [mod], $"is also installed outside the manager as {unmanaged.GamePath}, so it would load twice.");
                else if (SameName(unmanaged.GamePath, mod.Manifest.EntryFile))
                    yield return Between(ConflictSeverity.Warning, [mod], $"may be another version of the unmanaged file {unmanaged.GamePath}.");
            }
        }
    }

    private static IEnumerable<Conflict> WrongArchitecture(ConflictInput input) =>
        input.EnabledMods
            .Where(mod => mod.Manifest.Architecture != input.Profile.Architecture)
            .Select(mod => Between(ConflictSeverity.Error, [mod], $"is {mod.Manifest.Architecture}, but the game is {input.Profile.Architecture}."));

    private static IEnumerable<Conflict> WrongGameSignature(ConflictInput input) =>
        input.EnabledMods
            .Where(mod => GameSignatureCheck.Evaluate(input.Profile, mod.Manifest.TargetGame, mod.Manifest.TargetExecutable) == GameSignatureStatus.Mismatch)
            .Select(mod => Between(
                ConflictSeverity.Warning,
                [mod],
                $"targets {GameSignatureCheck.DescribeDeclared(mod.Manifest.TargetGame, mod.Manifest.TargetExecutable)}, not {input.Profile.Name} ({input.Profile.Executable})."));

    private static IEnumerable<Conflict> DisabledLoading(ConflictInput input)
    {
        if (!input.LoaderSettings.LoadPlugins)
            yield return new Conflict(ConflictSeverity.Error, "LoadPlugins=0 in the loader settings stops every plugin from loading.", []);
        else if (!input.LoaderSettings.LoadRecursively)
            yield return new Conflict(ConflictSeverity.Error, "LoadRecursively=0 in the loader settings hides mods deployed by this manager.", []);
    }

    private static IEnumerable<Conflict> InvalidHookAddresses(ConflictInput input) =>
        from mod in input.EnabledMods
        from hook in mod.Manifest.DeclaredHooks
        where ParseRange(hook) is null
        select Between(ConflictSeverity.Warning, [mod], $"declares an invalid hook address \"{hook.Address}\" in mod.json.");

    private static IEnumerable<Conflict> OverlappingHooks(ConflictInput input)
    {
        var hooks = (from mod in input.EnabledMods
                     from hook in mod.Manifest.DeclaredHooks
                     let range = ParseRange(hook)
                     where range is not null
                     select (mod, hook, range.Value.Start, range.Value.End)).ToList();
        for (var i = 0; i < hooks.Count; i++)
        {
            for (var j = i + 1; j < hooks.Count; j++)
            {
                var (first, second) = (hooks[i], hooks[j]);
                if (first.mod == second.mod || first.Start >= second.End || second.Start >= first.End) continue;
                yield return Between(ConflictSeverity.Warning, [first.mod, second.mod], $"declare overlapping hooks at {Describe(first.hook)} and {Describe(second.hook)}.");
            }
        }
    }

    private static string Describe(DeclaredHook hook) =>
        string.IsNullOrWhiteSpace(hook.Description) ? hook.Address : $"{hook.Address} ({hook.Description})";

    private static IEnumerable<LibraryMod> ChainedMods(ConflictInput input) =>
        input.EnabledMods.Where(mod => mod.Manifest.Mode == DeploymentMode.ChainedProxy);

    private static bool SameName(string gamePath, string entryFile) =>
        Path.GetFileNameWithoutExtension(RelativePath.FileName(gamePath))
            .Equals(Path.GetFileNameWithoutExtension(RelativePath.FileName(entryFile)), StringComparison.OrdinalIgnoreCase);

    private static (ulong Start, ulong End)? ParseRange(DeclaredHook hook)
    {
        var text = hook.Address.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? hook.Address[2..] : hook.Address;
        if (!ulong.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var start)) return null;
        if (hook.Length <= 0 || start > ulong.MaxValue - (ulong)hook.Length) return null;
        return (start, start + (ulong)hook.Length);
    }

    private static Conflict Between(ConflictSeverity severity, IReadOnlyList<LibraryMod> mods, string problem) =>
        new(severity, $"{string.Join(" and ", mods.Select(mod => mod.Manifest.Name))} {problem}", [.. mods.Select(mod => mod.Manifest.Id)]);
}
