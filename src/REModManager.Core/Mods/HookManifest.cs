using REModManager.Core.Common;

namespace REModManager.Core.Mods;

/// <summary>Contents of remod.json, written by a mod author and shipped next to the plugin.</summary>
public sealed record HookManifest
{
    public const string FileName = "remod.json";

    public const int CurrentSchema = 1;

    public required int Schema { get; init; }

    public required IReadOnlyList<DeclaredHook> Hooks { get; init; }

    public void Validate()
    {
        if (Schema != CurrentSchema)
            throw new ModManagerException($"{FileName} uses schema {Schema}; this version reads schema {CurrentSchema}.");
        DeclaredHook.RequireComplete(Hooks, FileName);
    }
}
