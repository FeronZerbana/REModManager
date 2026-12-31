using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using REModManager.App.Services;
using REModManager.Core.Common;
using REModManager.Core.Conflicts;
using REModManager.Core.Games;
using REModManager.Core.Loader;
using REModManager.Core.Mods;
using REModManager.Infrastructure;
using REModManager.Infrastructure.Storage;

namespace REModManager.App.ViewModels;

public sealed partial class MainViewModel(AppServices services, IDialogs dialogs) : ObservableObject
{
    private AppSettings _settings = new();
    private LoaderCondition _loaderCondition = LoaderCondition.Missing;

    public ObservableCollection<GameProfile> Games { get; } = [];

    public ObservableCollection<ModItemViewModel> Mods { get; } = [];

    public ObservableCollection<UnmanagedMod> Unmanaged { get; } = [];

    public ObservableCollection<Conflict> GameConflicts { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanManageSelectedGame))]
    public partial GameProfile? SelectedGame { get; set; }

    public bool CanManageSelectedGame => SelectedGame is { } game && !services.Profiles.IsBuiltIn(game.Id);

    [ObservableProperty]
    public partial ModItemViewModel? SelectedMod { get; set; }

    [ObservableProperty]
    public partial string GamePath { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string LoaderText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool NeedsPreparation { get; private set; }

    [ObservableProperty]
    public partial string PreparationMessage { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string Message { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool MessageIsError { get; private set; }

    [ObservableProperty]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    public partial bool HasGame { get; private set; }

    public bool HasUnmanaged => Unmanaged.Count > 0;

    public bool HasNoMods => HasGame && Mods.Count == 0;

    public async Task InitializeAsync()
    {
        await RunAsync(() =>
        {
            _settings = services.Settings.Load();
            return Task.CompletedTask;
        });
        var loaded = services.Profiles.Load();
        foreach (var profile in loaded.Profiles) Games.Add(profile);
        if (loaded.Errors.Count > 0) Report(string.Join(" ", loaded.Errors), isError: true);
        SelectedGame = Games.FirstOrDefault(game => game.Id == _settings.SelectedGameId) ?? Games.FirstOrDefault();
    }

    async partial void OnSelectedGameChanged(GameProfile? value)
    {
        if (value is null) return;
        await RunAsync(async () =>
        {
            SaveSettings(_settings with { SelectedGameId = value.Id });
            GamePath = _settings.GamePaths.GetValueOrDefault(value.Id) ?? services.Steam.Find(value) ?? string.Empty;
            if (GamePath.Length > 0) RememberPath(value, GamePath);
            else Report($"{value.Name} was not found through Steam. Select its folder.", isError: false);
            await RefreshAsync();
        });
    }

    /// <summary>Runs one operation at a time and turns expected failures into a message.</summary>
    private async Task RunAsync(Func<Task> operation)
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            await operation();
        }
        catch (Exception exception) when (exception is ModManagerException or IOException or UnauthorizedAccessException)
        {
            Report(exception.Message, isError: true);
            await TryRefreshAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>A change to the game, run off the UI thread, followed by a refresh.</summary>
    private Task ChangeAsync(Action<GameProfile, string> change, string done) => RunAsync(async () =>
    {
        if (SelectedGame is not { } game || !HasGame) return;
        var path = GamePath;
        await Task.Run(() => change(game, path));
        Report(done, isError: false);
        await RefreshAsync();
    });

    private async Task TryRefreshAsync()
    {
        try
        {
            await RefreshAsync();
        }
        catch (Exception exception) when (exception is ModManagerException or IOException or UnauthorizedAccessException)
        {
            Clear();
        }
    }

    private async Task RefreshAsync()
    {
        if (SelectedGame is not { } game || GamePath.Length == 0)
        {
            Clear();
            return;
        }

        var path = GamePath;
        var latest = Version.TryParse(_settings.LatestLoaderVersions.GetValueOrDefault(game.Id), out var version) ? version : null;
        Show(await Task.Run(() => services.Overviews.Build(game, path, latest)));
    }

    private void Show(GameOverview overview)
    {
        var selected = SelectedMod?.Id;
        var selectedSet = SelectedSet?.Name;
        Clear();
        HasGame = true;
        _loaderCondition = overview.Loader.Condition;
        LoaderText = Describe(overview.Loader);
        NeedsPreparation = !overview.IsReady;
        PreparationMessage = DescribePreparation(overview);
        for (var i = 0; i < overview.Mods.Count; i++) Mods.Add(new ModItemViewModel(overview.Mods[i], i + 1));
        foreach (var mod in overview.Unmanaged) Unmanaged.Add(mod);
        foreach (var conflict in overview.Conflicts.Where(conflict => conflict.ModIds.Count == 0)) GameConflicts.Add(conflict);
        SelectedMod = Mods.FirstOrDefault(mod => mod.Id == selected) ?? Mods.FirstOrDefault();
        ShowSets(overview.Sets, selectedSet);
        NotifyLists();
    }

    private void Clear()
    {
        HasGame = false;
        _loaderCondition = LoaderCondition.Missing;
        NeedsPreparation = false;
        PreparationMessage = string.Empty;
        SelectedMod = null;
        Mods.Clear();
        Unmanaged.Clear();
        GameConflicts.Clear();
        SelectedSet = null;
        Sets.Clear();
        LoaderText = string.Empty;
        NotifyLists();
    }

    private void NotifyLists()
    {
        OnPropertyChanged(nameof(HasUnmanaged));
        OnPropertyChanged(nameof(HasNoMods));
        OnPropertyChanged(nameof(SetStatus));
    }

    private void Report(string message, bool isError)
    {
        Message = message;
        MessageIsError = isError;
        services.Log.Write(isError ? $"ERROR {message}" : message);
    }

    private void SaveSettings(AppSettings settings)
    {
        _settings = settings;
        services.Settings.Save(settings);
    }

    private void RememberPath(GameProfile game, string path)
    {
        var paths = new Dictionary<string, string>(_settings.GamePaths) { [game.Id] = path };
        SaveSettings(_settings with { GamePaths = paths });
    }
}
