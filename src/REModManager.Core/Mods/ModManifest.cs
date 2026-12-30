using REModManager.Core.Common;
using REModManager.Core.Games;

namespace REModManager.Core.Mods;

public enum DeploymentMode
{
    /// <summary>Loaded as an .asi plugin from a numbered folder.</summary>
    Plugin,

    /// <summary>Loaded as the DLL the loader forwards to. Only one per game.</summary>
    ChainedProxy,
}

/// <summary>A code patch or hook written down by the user or the mod author.</summary>
public sealed record DeclaredHook
{
    /// <summary>Hexadecimal virtual address, for example "0x01162560".</summary>
    public required string Address { get; init; }

    public int Length { get; init; } = 5;

    public string? Description { get; init; }

    /// <summary>JSON can hold nulls the types do not allow. Bad addresses only warn, missing ones are refused.</summary>
    public static void RequireComplete(IReadOnlyList<DeclaredHook>? hooks, string source)
    {
        if (hooks is null || hooks.Any(hook => hook?.Address is null))
            throw new ModManagerException($"{source}: every hook needs an address.");
    }
}

/// <summary>Contents of mod.json in the library.</summary>
public sealed record ModManifest
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public string? Version { get; init; }

    public DeploymentMode Mode { get; init; }

    /// <summary>The main binary, relative to the mod's files folder, with its original name.</summary>
    public required string EntryFile { get; init; }

    public BinaryArchitecture Architecture { get; init; }

    public DateTimeOffset ImportedAt { get; init; }

    /// <summary>Settings and log names the mod may use in the game folder. Never deployed or removed.</summary>
    public IReadOnlyList<string> CompanionFiles { get; init; } = [];

    public IReadOnlyList<DeclaredHook> DeclaredHooks { get; init; } = [];

    /// <summary>Optional description declared by a .rescript package.</summary>
    public string? Description { get; init; }

    /// <summary>Optional target game profile id declared by a .rescript package.</summary>
    public string? TargetGame { get; init; }

    /// <summary>Optional target executable file name declared by a .rescript package.</summary>
    public string? TargetExecutable { get; init; }

    /// <summary>Optional relative path inside files/ to the primary .ini file declared by .rescript.</summary>
    public string? ConfigFile { get; init; }

    public ConfigTarget ConfigTarget { get; init; } = ConfigTarget.Plugin;

    /// <summary>Optional preview PNG path stored inside the mod's library folder.</summary>
    public string? PreviewImage { get; init; }

    /// <summary>Optional PNG gallery image paths stored inside the mod's library folder.</summary>
    public IReadOnlyList<string> GalleryImages { get; init; } = [];

    public void Validate()
    {
        RelativePath.Require(EntryFile);
        if (ConfigFile is not null) RelativePath.Require(ConfigFile);
        if (PreviewImage is not null) RelativePath.Require(PreviewImage);
        foreach (var image in GalleryImages) RelativePath.Require(image);
        foreach (var file in CompanionFiles) RelativePath.Require(file);
        DeclaredHook.RequireComplete(DeclaredHooks, $"mod.json of {Id}");
    }
}

/// <summary>A file in the library, relative to the mod's files folder.</summary>
public sealed record ModFile(string Path, string Sha256);

public sealed record LibraryMod(ModManifest Manifest, IReadOnlyList<ModFile> Files)
{
    public string EntrySha256 =>
        Files.FirstOrDefault(file => file.Path.Equals(Manifest.EntryFile, StringComparison.OrdinalIgnoreCase))?.Sha256
        ?? string.Empty;
}
