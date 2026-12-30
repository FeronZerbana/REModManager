using REModManager.Core.Common;
using REModManager.Core.Games;
using REModManager.Core.Loader;
using REModManager.Core.Mods;
using REModManager.Infrastructure.Deployment;
using REModManager.Infrastructure.Storage;

namespace REModManager.Cli;

internal static class GameCli
{
    public static int PrepareDirectory(string[] args, TextWriter output)
    {
        var (positional, options, _) = RescriptCli.ParseArgs(
            args,
            ["--binEntryName", "--game", "--exe", "--data-dir", "--foreign"],
            []);
        if (positional.Count > 1)
            throw new ArgumentException("prepare-directory expects at most one target directory.");

        var gamePath = Path.GetFullPath(positional.Count == 1 ? positional[0] : Environment.CurrentDirectory);
        if (!Directory.Exists(gamePath))
            throw new ModManagerException($"Directory \"{gamePath}\" does not exist.");

        var ctx = CliContext.Create(options.GetValueOrDefault("--data-dir"));
        using var instanceLock = ctx.AcquireLock();
        var rawBinName = options.GetValueOrDefault("--binEntryName");
        var normalizedBin = rawBinName is null ? null : NormalizeDllName(rawBinName);
        var profile = ctx.ResolveOrCreateProfile(
            gamePath,
            options.GetValueOrDefault("--game"),
            options.GetValueOrDefault("--exe"),
            normalizedBin);

        if (normalizedBin is not null && !profile.ProxyDll.Equals(normalizedBin, StringComparison.OrdinalIgnoreCase))
        {
            profile = profile with { ProxyDll = normalizedBin };
            profile.Validate();
            ctx.SaveProfileOverride(profile);
        }

        ctx.RememberGamePath(profile, gamePath);
        InstallLoader(ctx, profile, gamePath, options.GetValueOrDefault("--foreign"), output);

        output.WriteLine($"Game:    {profile.Name} ({profile.Id})");
        output.WriteLine($"Path:    {gamePath}");
        output.WriteLine($"Proxy:   {profile.ProxyDll}");
        output.WriteLine($"Plugins: {profile.PluginFolder}");
        return 0;
    }

    public static int AddElement(string[] args, TextWriter output)
    {
        var (positional, options, flags) = RescriptCli.ParseArgs(
            args,
            ["--game-dir", "--game", "--name", "--data-dir"],
            ["--disabled", "--force", "-f"]);
        if (positional.Count != 1)
            throw new ArgumentException("add-element expects a single path to a .dll, .asi, .rescript, .zip, or folder.");

        var source = Path.GetFullPath(positional[0]);
        if (!File.Exists(source) && !Directory.Exists(source))
            throw new ModManagerException($"Source \"{source}\" does not exist.");

        var ctx = CliContext.Create(options.GetValueOrDefault("--data-dir"));
        using var instanceLock = ctx.AcquireLock();
        var (profile, gamePath) = ctx.ResolveGame(options.GetValueOrDefault("--game-dir"), options.GetValueOrDefault("--game"));
        var enable = !flags.Contains("--disabled");
        var force = flags.Contains("--force") || flags.Contains("-f");
        var ext = Path.GetExtension(source).ToLowerInvariant();

        LibraryMod mod;
        string kindLabel;
        if (ext == ".rescript")
        {
            var preview = ctx.Manager.InspectRescript(profile, gamePath, source);
            var sig = GameSignatureCheck.Evaluate(profile, preview.Manifest.Game, preview.Manifest.Executable);
            if (sig == GameSignatureStatus.MissingSignature)
                output.WriteLine($"Warning: {GameSignatureCheck.MissingSignatureWarning}");
            else if (sig == GameSignatureStatus.Mismatch && !force)
                throw new ModManagerException(
                    $"{GameSignatureCheck.MismatchWarning} Declared: {GameSignatureCheck.DescribeDeclared(preview.Manifest.Game, preview.Manifest.Executable)}; current game: {profile.Name} ({profile.Executable}). Pass --force to import anyway.");

            if (preview.Kind == RescriptInstallKind.Downgrade && !force)
                throw new ModManagerException(
                    $"\"{preview.Manifest.Name}\" {preview.Manifest.Version} is older than installed version {preview.ExistingVersion}. Pass --force to downgrade.");
            mod = ctx.Manager.ImportRescript(profile, gamePath, source, enableWhenNew: enable);
            kindLabel = preview.Kind.ToString();
        }
        else if (ext == ".dll")
        {
            var name = options.GetValueOrDefault("--name") ?? Path.GetFileNameWithoutExtension(source);
            mod = ctx.Manager.ImportDllAsAsi(profile, gamePath, source, name, enable);
            kindLabel = "New";
        }
        else
        {
            mod = ctx.Manager.Import(profile, gamePath, source);
            if (enable) ctx.Manager.SetEnabled(profile, gamePath, mod.Manifest.Id, true);
            kindLabel = "New";
        }

        ctx.RememberGamePath(profile, gamePath);
        output.WriteLine($"Action:  {kindLabel}");
        output.WriteLine($"Mod:     {mod.Manifest.Name} ({mod.Manifest.Id})");
        if (mod.Manifest.Version is not null) output.WriteLine($"Version: {mod.Manifest.Version}");
        output.WriteLine($"Entry:   {mod.Manifest.EntryFile}");
        output.WriteLine($"Enabled: {enable}");
        return 0;
    }

    public static int RemoveElement(string[] args, TextWriter output)
    {
        var (positional, options, _) = RescriptCli.ParseArgs(args, ["--game-dir", "--game", "--data-dir"], []);
        if (positional.Count != 1)
            throw new ArgumentException("remove-element expects a path or plugin name.");

        var target = positional[0].Trim();
        if (target.Length == 0) throw new ArgumentException("remove-element target cannot be empty.");

        var ctx = CliContext.Create(options.GetValueOrDefault("--data-dir"));
        using var instanceLock = ctx.AcquireLock();
        var (profile, gamePath) = ctx.ResolveGame(options.GetValueOrDefault("--game-dir"), options.GetValueOrDefault("--game"));
        var state = ctx.Manager.LoadState(profile, gamePath);
        var libraryMods = ctx.Library.Load(profile.Id).ToDictionary(mod => mod.Manifest.Id);

        if (LooksLikePath(target))
            return RemoveByPath(ctx, profile, gamePath, state, libraryMods, target, output);

        var matchedByName = state.Mods
            .Select(entry => libraryMods.GetValueOrDefault(entry.ModId))
            .OfType<LibraryMod>()
            .FirstOrDefault(mod => MatchesName(mod, target));
        if (matchedByName is not null)
        {
            if (matchedByName.Manifest.Mode == DeploymentMode.ChainedProxy)
                throw new ModManagerException(
                    $"\"{matchedByName.Manifest.Name}\" is a chained proxy ({profile.ChainedDll}). Remove it by passing its path instead of its name.");
            ctx.Manager.Remove(profile, gamePath, matchedByName.Manifest.Id);
            output.WriteLine($"Removed mod \"{matchedByName.Manifest.Name}\" ({matchedByName.Manifest.Id}).");
            return 0;
        }

        var unmanaged = GameFolder.FindUnmanaged(profile, gamePath, state.Deployments)
            .FirstOrDefault(item =>
                item.Mode == DeploymentMode.Plugin
                && Path.GetFileNameWithoutExtension(RelativePath.FileName(item.GamePath))
                    .Equals(target, StringComparison.OrdinalIgnoreCase));
        if (unmanaged is not null)
        {
            RemoveUnmanagedInPluginFolder(ctx, profile, gamePath, unmanaged.GamePath, output);
            return 0;
        }

        throw new ModManagerException($"No plugin named \"{target}\" was found in {profile.PluginFolder}/.");
    }

    private static void InstallLoader(
        CliContext ctx, GameProfile profile, string gamePath, string? foreignAction, TextWriter output)
    {
        var status = ctx.Loader.GetStatus(profile, gamePath, latestKnown: null);
        switch (status.Condition)
        {
            case LoaderCondition.Installed or LoaderCondition.Outdated:
                ctx.Loader.EnsurePluginFolder(profile, gamePath);
                output.WriteLine($"Prepared {profile.Name} ({profile.ProxyDll}, {profile.PluginFolder}/ ready).");
                break;

            case LoaderCondition.ForeignDll:
                var action = foreignAction?.Trim().ToLowerInvariant();
                if (action == "adopt")
                {
                    var adopted = ctx.Manager.AdoptForeignProxy(profile, gamePath, ctx.Loader);
                    output.WriteLine($"Adopted {profile.ProxyDll} as {profile.ChainedDll} (backup: {adopted.BackupPath}).");
                    output.WriteLine($"Installed loader as {profile.ProxyDll} and created {profile.PluginFolder}/.");
                }
                else if (action == "replace")
                {
                    var backup = ctx.Loader.InstallBundled(profile, gamePath);
                    output.WriteLine($"Replaced {profile.ProxyDll} with Ultimate ASI Loader (backup: {backup}).");
                    output.WriteLine($"Created {profile.PluginFolder}/.");
                }
                else if (action == "replace-no-backup")
                {
                    ctx.Loader.InstallBundled(profile, gamePath, backupExisting: false);
                    output.WriteLine($"Replaced {profile.ProxyDll} with Ultimate ASI Loader without creating a backup.");
                    output.WriteLine($"Created {profile.PluginFolder}/.");
                }
                else
                {
                    throw new ModManagerException(
                        $"Another {profile.ProxyDll} already exists in {gamePath}. " +
                        "Re-run with --foreign adopt (preserve as chained proxy), --foreign replace (back up and replace), or --foreign replace-no-backup.");
                }

                break;

            default:
                var replacedBackup = ctx.Loader.InstallBundled(profile, gamePath);
                output.WriteLine($"Installed {profile.Architecture} Ultimate ASI Loader as {profile.ProxyDll} and created {profile.PluginFolder}/.");
                if (replacedBackup is not null) output.WriteLine($"Previous DLL backed up to: {replacedBackup}");
                break;
        }
    }

    private static int RemoveByPath(
        CliContext ctx,
        GameProfile profile,
        string gamePath,
        Core.State.GameState state,
        IReadOnlyDictionary<string, LibraryMod> libraryMods,
        string target,
        TextWriter output)
    {
        var relative = ToRelativeInsideGame(gamePath, target);
        var matchedDeployment = state.Deployments.FirstOrDefault(dep => MatchesDeploymentPath(dep, relative));
        if (matchedDeployment is not null)
        {
            var name = libraryMods.GetValueOrDefault(matchedDeployment.ModId)?.Manifest.Name ?? matchedDeployment.ModId;
            ctx.Manager.Remove(profile, gamePath, matchedDeployment.ModId);
            output.WriteLine($"Removed managed mod \"{name}\" ({matchedDeployment.ModId}).");
            return 0;
        }

        if (relative.Equals(profile.ChainedDll, StringComparison.OrdinalIgnoreCase))
        {
            RemoveUnmanagedChained(ctx, profile, gamePath, output);
            return 0;
        }

        if (relative.StartsWith(profile.PluginFolder + "/", StringComparison.OrdinalIgnoreCase))
        {
            RemoveUnmanagedInPluginFolder(ctx, profile, gamePath, relative, output);
            return 0;
        }

        throw new ModManagerException($"\"{target}\" was not found inside {profile.PluginFolder}/ and is not {profile.ChainedDll}.");
    }

    private static void RemoveUnmanagedChained(CliContext ctx, GameProfile profile, string gamePath, TextWriter output)
    {
        if (ctx.Processes.IsRunning(profile))
            throw new ModManagerException($"Close {profile.Name} before changing its files.");
        var full = Path.Combine(gamePath, profile.ChainedDll);
        if (!File.Exists(full))
            throw new ModManagerException($"{profile.ChainedDll} was not found in {gamePath}.");
        var backup = Path.Combine(ctx.Paths.Backups(profile.Id), $"{DateTime.Now:yyyyMMdd-HHmmss-fff}-{profile.ChainedDll}");
        FileSystem.Copy(full, backup);
        File.Delete(full);
        output.WriteLine($"Removed unmanaged {profile.ChainedDll} (backup: {backup}).");
    }

    private static void RemoveUnmanagedInPluginFolder(CliContext ctx, GameProfile profile, string gamePath, string relative, TextWriter output)
    {
        if (ctx.Processes.IsRunning(profile))
            throw new ModManagerException($"Close {profile.Name} before changing its files.");
        var full = FileSystem.Resolve(gamePath, relative);
        if (Directory.Exists(full)) { Directory.Delete(full, recursive: true); output.WriteLine($"Removed unmanaged folder {relative}."); return; }
        if (File.Exists(full)) { File.Delete(full); output.WriteLine($"Removed unmanaged plugin {relative}."); return; }
        throw new ModManagerException($"\"{relative}\" does not exist in {gamePath}.");
    }

    private static bool MatchesDeploymentPath(Core.State.ModDeployment dep, string relative) =>
        (dep.Folder is not null && (relative.Equals(dep.Folder, StringComparison.OrdinalIgnoreCase)
            || relative.StartsWith(dep.Folder + "/", StringComparison.OrdinalIgnoreCase)))
        || dep.Files.Any(file => file.GamePath.Equals(relative, StringComparison.OrdinalIgnoreCase));

    private static bool MatchesName(LibraryMod mod, string target) =>
        mod.Manifest.Id.Equals(target, StringComparison.OrdinalIgnoreCase)
        || mod.Manifest.Name.Equals(target, StringComparison.OrdinalIgnoreCase)
        || Path.GetFileNameWithoutExtension(mod.Manifest.EntryFile).Equals(target, StringComparison.OrdinalIgnoreCase);

    private static bool LooksLikePath(string target) =>
        target.Contains('/') || target.Contains('\\') || Path.IsPathRooted(target)
        || target.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)
        || target.EndsWith(".asi", StringComparison.OrdinalIgnoreCase);

    private static string ToRelativeInsideGame(string gamePath, string target) =>
        Path.IsPathRooted(target)
            ? RelativePath.Require(Path.GetRelativePath(gamePath, target)).TrimEnd('/')
            : RelativePath.Require(target).TrimEnd('/');

    private static string NormalizeDllName(string raw)
    {
        var name = raw.Trim();
        if (!name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) name += ".dll";
        if (!RelativePath.IsSafe(name) || RelativePath.FileName(name) != name)
            throw new ArgumentException($"Invalid --binEntryName \"{raw}\".");
        return name;
    }
}
