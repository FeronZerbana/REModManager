using REModManager.Core.Common;
using REModManager.Core.Deployment;
using REModManager.Core.Games;
using REModManager.Core.Mods;
using REModManager.Core.State;
using REModManager.Infrastructure.Deployment;
using REModManager.Infrastructure.Loader;
using REModManager.Infrastructure.Mods;
using REModManager.Infrastructure.Storage;

namespace REModManager.Infrastructure;

public sealed record ForeignProxyAdoptionResult(LibraryMod Mod, string BackupPath);

/// <summary>Every change to a game's mods goes through this class.</summary>
public sealed partial class ModManager(
    ModLibrary library, GameStateStore states, DeploymentExecutor executor, IGameProcessProbe processes)
{
    public LibraryMod Import(GameProfile profile, string gamePath, string source)
    {
        var state = LoadState(profile, gamePath);
        var mod = library.Import(profile, source);
        Save(profile, gamePath, state with { Mods = [.. state.Mods, new ModStateEntry(mod.Manifest.Id, false)] });
        return mod;
    }

    /// <summary>Imports a DLL under a new base name with the .asi extension and optionally deploys it.</summary>
    public LibraryMod ImportDllAsAsi(GameProfile profile, string gamePath, string source, string pluginName, bool enable = true)
    {
        if (!source.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            throw new ModManagerException("Only .dll files can be renamed and imported as .asi.");
        if (enable) RequireGameClosed(profile);

        var state = LoadState(profile, gamePath);
        var mod = library.Import(profile, source, pluginName);
        var next = state with { Mods = [.. state.Mods, new ModStateEntry(mod.Manifest.Id, enable)] };
        if (!enable)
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

    public void SetEnabled(GameProfile profile, string gamePath, string modId, bool enabled)
    {
        var state = LoadState(profile, gamePath);
        var index = IndexOf(state, modId);
        var mods = state.Mods.ToList();
        mods[index] = mods[index] with { Enabled = enabled };
        Apply(profile, gamePath, state with { Mods = mods });
    }

    /// <param name="offset">-1 loads the mod earlier, 1 later.</param>
    public void Move(GameProfile profile, string gamePath, string modId, int offset)
    {
        var state = LoadState(profile, gamePath);
        var index = IndexOf(state, modId);
        var target = Math.Clamp(index + offset, 0, state.Mods.Count - 1);
        if (target == index) return;

        var mods = state.Mods.ToList();
        var entry = mods[index];
        mods.RemoveAt(index);
        mods.Insert(target, entry);
        Apply(profile, gamePath, state with { Mods = mods });
    }

    public void Remove(GameProfile profile, string gamePath, string modId)
    {
        var state = LoadState(profile, gamePath);
        Apply(profile, gamePath, state with { Mods = state.Mods.Where(entry => entry.ModId != modId).ToList() });
        library.Remove(profile.Id, modId);
    }

    public void SetMode(GameProfile profile, string gamePath, string modId, DeploymentMode mode)
    {
        var state = LoadState(profile, gamePath);
        var manifest = Find(profile, modId).Manifest;
        if (manifest.Mode == mode) return;

        library.Save(profile.Id, manifest with { Mode = mode });
        try
        {
            Apply(profile, gamePath, state);
        }
        catch
        {
            library.Save(profile.Id, manifest);
            throw;
        }
    }

    public void AddCompanionFile(GameProfile profile, string gamePath, string modId, string file)
    {
        var relative = RelativePath.Require(Path.GetRelativePath(gamePath, file));
        var manifest = Find(profile, modId).Manifest;
        if (manifest.CompanionFiles.Contains(relative, StringComparer.OrdinalIgnoreCase)) return;
        library.Save(profile.Id, manifest with { CompanionFiles = [.. manifest.CompanionFiles, relative] });
    }

    /// <summary>Replaces the mod's declared hooks with those of a remod.json. Only the library changes.</summary>
    public void LoadHookManifest(GameProfile profile, string modId, string file)
    {
        var manifest = Find(profile, modId).Manifest;
        library.Save(profile.Id, manifest with { DeclaredHooks = HookManifestFile.Read(file) });
    }

    /// <summary>Takes control of a plugin that is already in the game folder. It stays enabled.</summary>
    public LibraryMod Adopt(GameProfile profile, string gamePath, UnmanagedMod unmanaged)
    {
        RequireGameClosed(profile);
        var state = LoadState(profile, gamePath);
        var source = FileSystem.Resolve(gamePath, unmanaged.GamePath);
        var mod = library.Import(profile, source);
        try
        {
            library.Save(profile.Id, mod.Manifest with { Mode = unmanaged.Mode });
            var folder = unmanaged.GamePath[..(unmanaged.GamePath.LastIndexOf('/') + 1)];
            // Describing the files where they are lets the planner move them like any other deployment.
            var current = new ModDeployment(mod.Manifest.Id, null,
                mod.Files.Select(file => new DeployedFile(folder + file.Path, file.Path, file.Sha256)).ToList());
            Apply(profile, gamePath, state with
            {
                Mods = [.. state.Mods, new ModStateEntry(mod.Manifest.Id, true)],
                Deployments = [.. state.Deployments, current],
            });
        }
        catch
        {
            library.Remove(profile.Id, mod.Manifest.Id);
            throw;
        }

        return Find(profile, mod.Manifest.Id);
    }

    /// <summary>Backs up a foreign proxy DLL, moves it to the chained slot as a managed mod, and installs the bundled loader.</summary>
    public ForeignProxyAdoptionResult AdoptForeignProxy(GameProfile profile, string gamePath, LoaderService loader)
    {
        RequireGameClosed(profile);
        if (!loader.HasBundled(profile.Architecture))
            throw new ModManagerException($"No bundled {profile.Architecture} loader is available. Use Download and install or Install from file.");

        var proxyPath = Path.Combine(gamePath, profile.ProxyDll);
        if (!File.Exists(proxyPath))
            throw new ModManagerException($"{profile.ProxyDll} was not found in {gamePath}.");

        var chainedPath = Path.Combine(gamePath, profile.ChainedDll);
        if (File.Exists(chainedPath))
            throw new ModManagerException($"{profile.ChainedDll} already exists in the game folder.");

        var state = LoadState(profile, gamePath);
        var backup = loader.BackupProxy(profile, gamePath);
        var mod = library.Import(profile, proxyPath);
        var applied = false;
        try
        {
            library.Save(profile.Id, mod.Manifest with { Mode = DeploymentMode.ChainedProxy });
            var current = new ModDeployment(
                mod.Manifest.Id,
                null,
                mod.Files.Select(file => new DeployedFile(profile.ProxyDll, file.Path, file.Sha256)).ToList());
            Apply(profile, gamePath, state with
            {
                Mods = [.. state.Mods, new ModStateEntry(mod.Manifest.Id, true)],
                Deployments = [.. state.Deployments, current],
            });
            applied = true;
            loader.InstallBundled(profile, gamePath);
        }
        catch
        {
            if (applied)
            {
                try
                {
                    Apply(profile, gamePath, state);
                }
                catch
                {
                    // Best-effort rollback before restoring the original proxy backup.
                }
            }

            library.Remove(profile.Id, mod.Manifest.Id);
            if (!File.Exists(proxyPath) && File.Exists(backup))
                File.Copy(backup, proxyPath, overwrite: true);
            throw;
        }

        return new ForeignProxyAdoptionResult(Find(profile, mod.Manifest.Id), backup);
    }

    /// <summary>Stored state, completed with library mods it does not list yet.</summary>
    public GameState LoadState(GameProfile profile, string gamePath)
    {
        if (!File.Exists(Path.Combine(gamePath, profile.Executable)))
            throw new ModManagerException($"{profile.Executable} was not found in {gamePath}.");

        var stored = states.Load(profile.Id);
        var moved = stored.GamePath is not null && !SamePath(stored.GamePath, gamePath);
        if (moved && stored.State.Deployments.Count > 0 && File.Exists(Path.Combine(stored.GamePath!, profile.Executable)))
            throw new ModManagerException(
                $"Mods are still enabled in {stored.GamePath}. Select that folder again and disable them before switching.");

        var ids = library.Load(profile.Id).Select(mod => mod.Manifest.Id).ToList();
        var known = stored.State.Mods.Where(entry => ids.Contains(entry.ModId)).ToList();
        var added = ids.Where(id => known.All(entry => entry.ModId != id)).Select(id => new ModStateEntry(id, false));
        // Removed mods leave every set, so a later import that reuses the id does not inherit them.
        var sets = stored.State.Sets.Select(set => set with { Mods = [.. set.Mods.Where(entry => ids.Contains(entry.ModId))] });
        return stored.State with { Mods = [.. known, .. added], Sets = [.. sets] };
    }

    /// <summary>Brings the game folder in line with the state, then saves it.</summary>
    private void Apply(GameProfile profile, string gamePath, GameState state)
    {
        var mods = library.Load(profile.Id).ToDictionary(mod => mod.Manifest.Id);
        var desired = state.Mods
            .Select((entry, index) => (entry, position: index + 1))
            .Where(item => item.entry.Enabled)
            .Select(item => DeploymentLayout.Describe(profile, mods[item.entry.ModId], item.position))
            .ToList();
        var snapshot = GameFolder.Snapshot(gamePath, desired, state.Deployments);
        var plan = DeploymentPlanner.Plan(desired, state.Deployments, snapshot);

        if (plan.Operations.Count > 0) RequireGameClosed(profile);
        executor.Execute(profile, gamePath, plan,
            () => Save(profile, gamePath, state with { Deployments = plan.Deployments }));
    }

    private void Save(GameProfile profile, string gamePath, GameState state) =>
        states.Save(profile.Id, new StoredGameState { GamePath = Path.GetFullPath(gamePath), State = state });

    private void RequireGameClosed(GameProfile profile)
    {
        if (processes.IsRunning(profile))
            throw new ModManagerException($"Close {profile.Name} before changing its files.");
    }

    private LibraryMod Find(GameProfile profile, string modId) =>
        library.Load(profile.Id).FirstOrDefault(mod => mod.Manifest.Id == modId)
        ?? throw new ModManagerException($"Mod \"{modId}\" is not in the library.");

    private static int IndexOf(GameState state, string modId)
    {
        for (var i = 0; i < state.Mods.Count; i++)
        {
            if (state.Mods[i].ModId == modId) return i;
        }

        throw new ModManagerException($"Mod \"{modId}\" is not in the library.");
    }

    private static bool SamePath(string first, string second) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(first)).Equals(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(second)),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
}
