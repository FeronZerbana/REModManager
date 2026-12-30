using CommunityToolkit.Mvvm.Input;
using REModManager.Core.Common;
using REModManager.Core.Mods;
using REModManager.Infrastructure.Mods;
using REModManager.Rescript;

namespace REModManager.App.ViewModels;

/// <summary>Mod library and deployment commands.</summary>
public sealed partial class MainViewModel
{
    [RelayCommand]
    private async Task ImportFileAsync()
    {
        var file = await dialogs.PickFileAsync("Import a mod", string.Empty, "*.rescript", "*.asi", "*.dll", "*.zip");
        if (file is not null) await ImportAsync(file);
    }

    [RelayCommand]
    private async Task ImportFolderAsync()
    {
        var folder = await dialogs.PickFolderAsync("Import a mod folder");
        if (folder is not null) await ImportAsync(folder);
    }

    public Task ImportAsync(string source) =>
        source.EndsWith(RescriptPackage.Extension, StringComparison.OrdinalIgnoreCase)
            ? ImportRescriptAsync(source)
            : ChangeAsync(
                (game, path) => services.Manager.Import(game, path, source),
                $"Imported {Path.GetFileName(source)}. It is disabled until you turn it on.");

    public Task ImportDroppedFileAsync(string file) =>
        file.EndsWith(RescriptPackage.Extension, StringComparison.OrdinalIgnoreCase)
            ? ImportRescriptAsync(file)
            : ImportDroppedDllAsync(file);

    public async Task ImportRescriptAsync(string file)
    {
        if (SelectedGame is not { } game || !HasGame)
        {
            Report("Select a game before importing a .rescript package.", isError: true);
            return;
        }

        await RunAsync(async () =>
        {
            var path = GamePath;
            var preview = await Task.Run(() => services.Manager.InspectRescript(game, path, file));
            var manifest = preview.Manifest;
            var signatureStatus = GameSignatureCheck.Evaluate(game, manifest.Game, manifest.Executable);
            if (signatureStatus == GameSignatureStatus.MissingSignature)
            {
                if (!await dialogs.ConfirmAsync("Unsigned mod", GameSignatureCheck.MissingSignatureWarning, "Import"))
                    return;
            }
            else if (signatureStatus == GameSignatureStatus.Mismatch)
            {
                var declared = GameSignatureCheck.DescribeDeclared(manifest.Game, manifest.Executable);
                if (!await dialogs.ConfirmAsync(
                    "Game mismatch",
                    $"{GameSignatureCheck.MismatchWarning}\n\nPackage targets: {declared}\nCurrent game: {game.Name} ({game.Executable})",
                    "Import anyway",
                    isDestructive: true))
                    return;
            }

            var enableWhenNew = true;

            switch (preview.Kind)
            {
                case RescriptInstallKind.Upgrade:
                    if (!await dialogs.ConfirmAsync(
                        "Update mod",
                        $"Update \"{manifest.Name}\" from {preview.ExistingVersion} to {manifest.Version}? Your configuration values and load order are preserved.",
                        "Update"))
                        return;
                    break;
                case RescriptInstallKind.Downgrade:
                    if (!await dialogs.ConfirmAsync(
                        "Downgrade mod",
                        $"Warning: \"{manifest.Name}\" {manifest.Version} is older than installed version {preview.ExistingVersion}. Downgrade anyway? Your configuration values and load order are preserved.",
                        "Downgrade"))
                        return;
                    break;
                case RescriptInstallKind.Reinstall:
                    if (!await dialogs.ConfirmAsync(
                        "Reinstall mod",
                        $"\"{manifest.Name}\" {manifest.Version} is already installed. Reinstall it? Your configuration values and load order are preserved.",
                        "Reinstall"))
                        return;
                    break;
                case RescriptInstallKind.New when NeedsPreparation:
                    enableWhenNew = await dialogs.ConfirmAsync(
                        "Game is not prepared",
                        $"{game.Name} is not prepared yet. Enable \"{manifest.Name}\" ({manifest.Version}) anyway so it deploys to {game.PluginFolder}?",
                        "Enable");
                    break;
            }

            await Task.Run(() => services.Manager.ImportRescript(game, path, file, enableWhenNew));
            var status = preview.Kind switch
            {
                RescriptInstallKind.Upgrade => $"Updated {manifest.Name} to {manifest.Version}.",
                RescriptInstallKind.Downgrade => $"Downgraded {manifest.Name} to {manifest.Version}.",
                RescriptInstallKind.Reinstall => $"Reinstalled {manifest.Name} ({manifest.Version}).",
                _ when enableWhenNew => $"Imported {manifest.Name} ({manifest.Version}) into {game.PluginFolder} and enabled it.",
                _ => $"Imported {manifest.Name} ({manifest.Version}) into the library.",
            };
            Report(status, isError: false);
            await RefreshAsync();
        });
    }

    public async Task ImportDroppedDllAsync(string file)
    {
        if (SelectedGame is not { } game || !HasGame)
        {
            Report("Select a game before dropping a DLL file.", isError: true);
            return;
        }

        if (!file.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
        {
            Report($"Only .dll or .rescript files can be dropped here. Got {Path.GetFileName(file)}.", isError: true);
            return;
        }

        var rawName = await dialogs.PromptAsync(
            "Import DLL as .asi",
            $"Enter the file name for {Path.GetFileName(file)} (the .asi extension is added automatically):",
            "Import");
        if (rawName is null) return;

        string cleanName;
        try
        {
            cleanName = ModLibrary.NormalizePluginName(rawName);
        }
        catch (ModManagerException exception)
        {
            Report(exception.Message, isError: true);
            return;
        }

        var enable = true;
        if (NeedsPreparation)
        {
            enable = await dialogs.ConfirmAsync(
                "Game is not prepared",
                $"{game.Name} is not prepared yet. Enable \"{cleanName}.asi\" anyway so it deploys to {game.PluginFolder}?",
                "Enable");
        }

        await ChangeAsync(
            (targetGame, path) => services.Manager.ImportDllAsAsi(targetGame, path, file, cleanName, enable),
            enable
                ? $"Imported {cleanName}.asi into {game.PluginFolder} and enabled it."
                : $"Imported {cleanName}.asi into the library. It is disabled until you turn it on.");
    }

    [RelayCommand]
    private async Task ToggleAsync(ModItemViewModel mod)
    {
        if (mod.Enabled && NeedsPreparation && SelectedGame is { } game)
        {
            var confirmed = await dialogs.ConfirmAsync(
                "Game is not prepared",
                $"{game.Name} is not prepared yet. Enabled mods will not load until you prepare the game. Enable \"{mod.Name}\" anyway?",
                "Enable");
            if (!confirmed)
            {
                await RefreshAsync();
                return;
            }
        }

        await ChangeAsync(
            (game, path) => services.Manager.SetEnabled(game, path, mod.Id, mod.Enabled),
            $"{mod.Name} {(mod.Enabled ? "enabled" : "disabled")}.");
    }

    [RelayCommand]
    private Task MoveUpAsync() => MoveAsync(-1);

    [RelayCommand]
    private Task MoveDownAsync() => MoveAsync(1);

    private Task MoveAsync(int offset)
    {
        if (SelectedMod is not { } mod) return Task.CompletedTask;
        return ChangeAsync((game, path) => services.Manager.Move(game, path, mod.Id, offset), "Load order updated.");
    }

    [RelayCommand]
    private async Task RemoveAsync()
    {
        if (SelectedMod is not { } mod) return;
        var confirmed = await dialogs.ConfirmAsync(
            "Remove mod",
            $"Remove \"{mod.Name}\" from the game and from the library? Its library copy, including saved settings, is deleted.",
            "Remove");
        if (confirmed)
            await ChangeAsync((game, path) => services.Manager.Remove(game, path, mod.Id), $"{mod.Name} removed.");
    }

    [RelayCommand]
    private async Task AdoptAsync(UnmanagedMod unmanaged)
    {
        var message = $"Copy {unmanaged.GamePath} into the library and move it to a managed folder? It stays enabled.";
        // A plugin in its own sub folder may have data files that are not moved with it.
        if (unmanaged.GamePath.Count(character => character == '/') > 1)
            message += " Only the plugin and its .ini are moved. Other files in its folder stay where they are.";

        var confirmed = await dialogs.ConfirmAsync("Adopt mod", message, "Adopt");
        if (confirmed)
            await ChangeAsync((game, path) => services.Manager.Adopt(game, path, unmanaged), $"{unmanaged.GamePath} is now managed.");
    }

    [RelayCommand]
    private Task ToggleChainedAsync()
    {
        if (SelectedMod is not { } mod) return Task.CompletedTask;
        var mode = mod.IsChained ? DeploymentMode.Plugin : DeploymentMode.ChainedProxy;
        return ChangeAsync((game, path) => services.Manager.SetMode(game, path, mod.Id, mode), $"{mod.Name} load type updated.");
    }

    [RelayCommand]
    private async Task AddCompanionFileAsync()
    {
        if (SelectedMod is not { } mod) return;
        var file = await dialogs.PickFileAsync("Add a configuration or log file", GamePath, "*.ini", "*.log", "*.txt", "*.json");
        if (file is not null)
            await ChangeAsync((game, path) => services.Manager.AddCompanionFile(game, path, mod.Id, file), "File linked to the mod.");
    }

    [RelayCommand]
    private async Task LoadHookManifestAsync()
    {
        if (SelectedGame is not { } game || SelectedMod is not { } mod) return;
        var file = await dialogs.PickFileAsync("Load a hook manifest", string.Empty, "*.json");
        if (file is null) return;
        if (mod.HasHooks)
        {
            var confirmed = await dialogs.ConfirmAsync(
                "Replace hooks", $"Replace the hooks declared for \"{mod.Name}\" with those in {Path.GetFileName(file)}?", "Replace");
            if (!confirmed) return;
        }

        await ChangeAsync((_, _) => services.Manager.LoadHookManifest(game, mod.Id, file), $"Hook manifest loaded for {mod.Name}.");
    }

    [RelayCommand]
    private Task EditConfigAsync(FileItem file) => RunAsync(async () =>
    {
        if (!File.Exists(file.FullPath))
        {
            Report($"{file.Name} was not found.", isError: true);
            return;
        }

        if (await dialogs.EditConfigAsync($"Edit {file.Name}", file.FullPath))
            Report($"Saved boolean settings in {file.Name}.", isError: false);
    });

    [RelayCommand]
    private Task OpenConfigAsync(FileItem file) => RunAsync(() =>
    {
        dialogs.OpenExternally(file.FullPath);
        return Task.CompletedTask;
    });

    [RelayCommand]
    private void ViewLog(FileItem file) => dialogs.ShowLog(file.FullPath);
}
