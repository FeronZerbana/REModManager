using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using REModManager.Core.State;
using REModManager.Infrastructure;

namespace REModManager.App.ViewModels;

/// <summary>Named set commands.</summary>
public sealed partial class MainViewModel
{
    public ObservableCollection<SetView> Sets { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEditSet))]
    public partial SetView? SelectedSet { get; set; }

    public bool CanEditSet => SelectedSet is { } set && !ModSets.IsVanilla(set.Name);

    public string SetStatus
    {
        get
        {
            if (!HasGame) return string.Empty;
            var names = Sets.Where(set => set.Matches).Select(set => set.Name).ToList();
            return names.Count > 0
                ? $"Current mods match {string.Join(", ", names)}."
                : "Current mods do not match any set.";
        }
    }

    [RelayCommand]
    private async Task ApplySetAsync()
    {
        if (SelectedSet is not { } set) return;
        if (!ModSets.IsVanilla(set.Name) && NeedsPreparation && SelectedGame is { } game)
        {
            var confirmed = await dialogs.ConfirmAsync(
                "Game is not prepared",
                $"{game.Name} is not prepared yet. Enabled mods will not load until you prepare the game. Apply \"{set.Name}\" anyway?",
                "Apply");
            if (!confirmed) return;
        }

        await ChangeAsync((game, path) => services.Manager.ApplySet(game, path, set.Name), $"Set \"{set.Name}\" applied.");
    }

    [RelayCommand]
    private async Task SaveSetAsync()
    {
        var name = await dialogs.PromptAsync("Save set", "Name for the current load order and enabled mods:", "Save");
        if (name is null) return;

        string? saved = null;
        await ChangeAsync((game, path) => saved = services.Manager.SaveSet(game, path, name), $"Set \"{name.Trim()}\" saved.");
        if (saved is not null) SelectedSet = Sets.FirstOrDefault(set => set.Name == saved);
    }

    [RelayCommand]
    private async Task UpdateSetAsync()
    {
        if (SelectedSet is not { } set || !CanEditSet) return;
        var confirmed = await dialogs.ConfirmAsync(
            "Update set",
            $"Replace what \"{set.Name}\" holds with the current load order and enabled mods?",
            "Update");
        if (confirmed)
            await ChangeAsync((game, path) => services.Manager.UpdateSet(game, path, set.Name), $"Set \"{set.Name}\" updated.");
    }

    [RelayCommand]
    private async Task DeleteSetAsync()
    {
        if (SelectedSet is not { } set || !CanEditSet) return;
        var confirmed = await dialogs.ConfirmAsync(
            "Delete set", $"Delete the set \"{set.Name}\"? No mod is removed or disabled.", "Delete");
        if (confirmed)
            await ChangeAsync((game, path) => services.Manager.DeleteSet(game, path, set.Name), $"Set \"{set.Name}\" deleted.");
    }

    [RelayCommand]
    private async Task ExportSetAsync()
    {
        if (SelectedSet is not { } set || !CanEditSet || SelectedGame is not { } game) return;
        var suggested = string.Concat(set.Name.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch));
        var destination = await dialogs.SaveFileAsync("Export set", $"{suggested}.json", "json", "JSON files");
        if (destination is null) return;

        await RunAsync(async () =>
        {
            var path = GamePath;
            await Task.Run(() => services.Manager.ExportSet(game, path, set.Name, destination));
            Report($"Set \"{set.Name}\" exported to {destination}.", isError: false);
        });
    }

    [RelayCommand]
    private async Task ImportSetAsync()
    {
        if (SelectedGame is not { } game || !HasGame) return;
        var source = await dialogs.PickFileAsync("Import set", string.Empty, "*.json");
        if (source is null) return;

        await RunAsync(async () =>
        {
            var export = services.Manager.ReadSetExport(source);
            if (!string.IsNullOrWhiteSpace(export.GameId)
                && !export.GameId.Equals(game.Id, StringComparison.OrdinalIgnoreCase))
            {
                var confirmed = await dialogs.ConfirmAsync(
                    "Different game",
                    $"This set was exported for \"{export.GameId}\", not \"{game.Name}\". Import \"{export.Name}\" anyway?",
                    "Import",
                    isDestructive: true);
                if (!confirmed) return;
            }

            var replaceExisting = Sets.Any(set => set.Name.Equals(export.Name, StringComparison.OrdinalIgnoreCase));
            if (replaceExisting)
            {
                var confirmed = await dialogs.ConfirmAsync(
                    "Replace set",
                    $"A set named \"{export.Name}\" already exists. Replace it?",
                    "Replace");
                if (!confirmed) return;
            }

            var path = GamePath;
            var (importedName, missingCount) = await Task.Run(() =>
                services.Manager.ImportSet(game, path, export, replaceExisting));
            await RefreshAsync();
            SelectedSet = Sets.FirstOrDefault(set => set.Name == importedName);
            var suffix = missingCount > 0 ? $" ({missingCount} mod(s) not installed)." : ".";
            Report($"Set \"{importedName}\" imported{suffix}", isError: false);
        });
    }

    /// <summary>Keeps the chosen set across refreshes, so it can be updated after changing mods.</summary>
    private void ShowSets(IReadOnlyList<SetView> sets, string? selected)
    {
        foreach (var set in sets) Sets.Add(set);
        SelectedSet = Sets.FirstOrDefault(set => set.Name == selected)
            ?? Sets.FirstOrDefault(set => set.Matches)
            ?? Sets.FirstOrDefault();
    }
}
