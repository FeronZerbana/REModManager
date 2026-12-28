using REModManager.Core.Games;
using REModManager.Core.Mods;
using REModManager.Core.State;
using REModManager.Infrastructure.Storage;
using REModManager.Rescript;

namespace REModManager.Infrastructure;

public sealed record RescriptImportPreview(
    RescriptManifest Manifest,
    RescriptInstallKind Kind,
    string? ExistingModId,
    string? ExistingVersion);

public sealed partial class ModManager
{
    public RescriptImportPreview InspectRescript(GameProfile profile, string gamePath, string source)
    {
        var manifest = RescriptPackage.ReadManifest(source);
        LoadState(profile, gamePath);
        var existing = library.Load(profile.Id)
            .FirstOrDefault(mod => mod.Manifest.Name.Equals(manifest.Name, StringComparison.OrdinalIgnoreCase));
        if (existing is null)
            return new RescriptImportPreview(manifest, RescriptInstallKind.New, null, null);

        var cmp = RescriptVersion.Compare(manifest.Version, existing.Manifest.Version);
        var kind = cmp > 0 ? RescriptInstallKind.Upgrade
            : cmp < 0 ? RescriptInstallKind.Downgrade
            : RescriptInstallKind.Reinstall;
        return new RescriptImportPreview(manifest, kind, existing.Manifest.Id, existing.Manifest.Version);
    }

    public LibraryMod ImportRescript(GameProfile profile, string gamePath, string source, bool enableWhenNew = true)
    {
        var preview = InspectRescript(profile, gamePath, source);
        var state = LoadState(profile, gamePath);

        if (preview.Kind == RescriptInstallKind.New)
        {
            if (enableWhenNew) RequireGameClosed(profile);
            var mod = library.ImportRescript(profile, source);
            var next = state with { Mods = [.. state.Mods, new ModStateEntry(mod.Manifest.Id, enableWhenNew)] };
            if (!enableWhenNew)
            {
                Save(profile, gamePath, next);
                return mod;
            }

            try
            {
                Apply(profile, gamePath, next);
                return mod;
            }
            catch
            {
                library.Remove(profile.Id, mod.Manifest.Id);
                throw;
            }
        }

        var existingId = preview.ExistingModId!;
        var existing = Find(profile, existingId);
        var index = IndexOf(state, existingId);
        var wasEnabled = state.Mods[index].Enabled;
        if (wasEnabled) RequireGameClosed(profile);

        var existingUserIni = ReadExistingUserIni(profile, gamePath, existing, state.Deployments, wasEnabled);
        if (wasEnabled)
        {
            var disabledMods = state.Mods.ToList();
            disabledMods[index] = disabledMods[index] with { Enabled = false };
            Apply(profile, gamePath, state with { Mods = disabledMods });
        }

        var updated = library.ReplaceRescript(profile, existingId, source, existingUserIni);
        if (wasEnabled) Apply(profile, gamePath, state);
        return updated;
    }

    private string? ReadExistingUserIni(
        GameProfile profile,
        string gamePath,
        LibraryMod existing,
        IReadOnlyList<ModDeployment> deployments,
        bool wasEnabled)
    {
        var configFile = existing.Manifest.ConfigFile;
        if (configFile is null) return null;

        if (wasEnabled)
        {
            var deployment = deployments.FirstOrDefault(item => item.ModId == existing.Manifest.Id);
            var deployed = deployment?.Files.FirstOrDefault(
                file => file.LibraryPath.Equals(configFile, StringComparison.OrdinalIgnoreCase));
            if (deployed is not null)
            {
                var full = FileSystem.Resolve(gamePath, deployed.GamePath);
                if (File.Exists(full)) return File.ReadAllText(full);
            }
        }

        var libraryPath = FileSystem.Resolve(library.FilesFolder(profile.Id, existing.Manifest.Id), configFile);
        return File.Exists(libraryPath) ? File.ReadAllText(libraryPath) : null;
    }
}
