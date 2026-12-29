using System.Text.Json;
using REModManager.Infrastructure.Deployment;

namespace REModManager.Cli;

internal static class ListCli
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private sealed record ModListItem(
        int Position,
        string Id,
        string Name,
        string? Version,
        string Mode,
        bool Enabled,
        string Location);

    private sealed record GameListPayload(
        string GameId,
        string GameName,
        string GamePath,
        string ProxyDll,
        string PluginFolder,
        IReadOnlyList<ModListItem> Mods,
        IReadOnlyList<string> Unmanaged);

    private sealed record ProfileListItem(string Id, string Name, string Executable, string Architecture, string ProxyDll, string? SavedPath);

    public static int List(string[] args, TextWriter output)
    {
        var (positional, options, flags) = RescriptCli.ParseArgs(
            args,
            ["--game-dir", "--game", "--data-dir"],
            ["--json"]);
        if (positional.Count > 1)
            throw new ArgumentException("list expects at most one game directory.");

        var gameDirArg = options.GetValueOrDefault("--game-dir") ?? (positional.Count == 1 ? positional[0] : null);
        var gameIdArg = options.GetValueOrDefault("--game");
        var asJson = flags.Contains("--json");
        var ctx = CliContext.Create(options.GetValueOrDefault("--data-dir"));

        if (gameDirArg is not null || gameIdArg is not null)
        {
            var (profile, gamePath) = ctx.ResolveGame(gameDirArg, gameIdArg);
            WriteGameMods(ctx, profile, gamePath, asJson, output);
            return 0;
        }

        if (ctx.TryResolveGame(null, null, out var detected, out var detectedPath) && detected is not null)
        {
            WriteGameMods(ctx, detected, detectedPath, asJson, output);
            return 0;
        }

        WriteProfiles(ctx, asJson, output);
        return 0;
    }

    private static void WriteGameMods(
        CliContext ctx, Core.Games.GameProfile profile, string gamePath, bool asJson, TextWriter output)
    {
        var state = ctx.Manager.LoadState(profile, gamePath);
        var library = ctx.Library.Load(profile.Id).ToDictionary(mod => mod.Manifest.Id);
        var unmanaged = GameFolder.FindUnmanaged(profile, gamePath, state.Deployments)
            .Select(item => item.GamePath)
            .ToList();

        var items = state.Mods
            .Select((entry, index) =>
            {
                var mod = library[entry.ModId];
                var deployment = state.Deployments.FirstOrDefault(dep => dep.ModId == entry.ModId);
                var location = deployment is null ? "Not deployed" : deployment.Folder ?? "Game folder";
                return new ModListItem(
                    index + 1,
                    mod.Manifest.Id,
                    mod.Manifest.Name,
                    mod.Manifest.Version,
                    mod.Manifest.Mode.ToString(),
                    entry.Enabled,
                    location);
            })
            .ToList();

        if (asJson)
        {
            var payload = new GameListPayload(profile.Id, profile.Name, gamePath, profile.ProxyDll, profile.PluginFolder, items, unmanaged);
            output.WriteLine(JsonSerializer.Serialize(payload, JsonOptions));
            return;
        }

        output.WriteLine($"Game:    {profile.Name} ({profile.Id})");
        output.WriteLine($"Path:    {gamePath}");
        output.WriteLine($"Proxy:   {profile.ProxyDll}");
        if (items.Count == 0)
        {
            output.WriteLine("Mods:    (none)");
        }
        else
        {
            output.WriteLine("Mods:");
            foreach (var item in items)
            {
                var stateText = item.Enabled ? "ON " : "OFF";
                var version = item.Version is null ? string.Empty : $" v{item.Version}";
                output.WriteLine($"  {item.Position:D3} [{stateText}] {item.Name}{version} ({item.Id}, {item.Mode}) -> {item.Location}");
            }
        }

        if (unmanaged.Count > 0)
        {
            output.WriteLine("Unmanaged:");
            foreach (var path in unmanaged) output.WriteLine($"  {path}");
        }
    }

    private static void WriteProfiles(CliContext ctx, bool asJson, TextWriter output)
    {
        var settings = ctx.Settings.Load();
        var items = ctx.Profiles.Load().Profiles
            .Select(profile => new ProfileListItem(
                profile.Id,
                profile.Name,
                profile.Executable,
                profile.Architecture.ToString(),
                profile.ProxyDll,
                settings.GamePaths.GetValueOrDefault(profile.Id)))
            .ToList();

        if (asJson)
        {
            output.WriteLine(JsonSerializer.Serialize(items, JsonOptions));
            return;
        }

        output.WriteLine("Games:");
        foreach (var item in items)
        {
            var path = item.SavedPath ?? "(not configured)";
            output.WriteLine($"  {item.Id} - {item.Name} [{item.Architecture}, {item.ProxyDll}] -> {path}");
        }
    }
}
