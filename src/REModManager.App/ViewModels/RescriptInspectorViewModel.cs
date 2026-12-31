using System.Collections.ObjectModel;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using REModManager.App.Services;
using REModManager.Core.Common;
using REModManager.Core.Games;
using REModManager.Core.Mods;
using REModManager.Rescript;

namespace REModManager.App.ViewModels;

public sealed record GameProfileOption(string? Id, string Label, string? Executable);

public sealed partial class RescriptInspectorViewModel : ObservableObject, IDisposable
{
    private readonly RescriptWorkspace _workspace;
    private readonly IDialogs _dialogs;
    private bool _isLoading;

    public RescriptInspectorViewModel(string packagePath, IDialogs dialogs, IReadOnlyList<GameProfile>? knownGames = null)
    {
        _workspace = new RescriptWorkspace(packagePath);
        _dialogs = dialogs;
        var options = new List<GameProfileOption> { new(null, "(None)", null) };
        if (knownGames is not null)
            options.AddRange(knownGames.Select(game => new GameProfileOption(game.Id, $"{game.Name} ({game.Id})", game.Executable)));
        GameOptions = options;
        SelectedGameOption = options[0];
    }

    public string PackagePath => _workspace.PackagePath;

    public string? WorkingDirectory => _workspace.WorkingDirectory;

    public IReadOnlyList<ConfigTarget> ConfigTargets { get; } = [ConfigTarget.Plugin, ConfigTarget.Root];

    public IReadOnlyList<GameProfileOption> GameOptions { get; }

    public ObservableCollection<string> ArchiveEntries { get; } = [];

    [ObservableProperty]
    public partial string Name { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Version { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Description { get; set; } = string.Empty;

    [ObservableProperty]
    public partial GameProfileOption? SelectedGameOption { get; set; }

    [ObservableProperty]
    public partial string Game { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Executable { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string PreviewImage { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Config { get; set; } = string.Empty;

    [ObservableProperty]
    public partial ConfigTarget ConfigTarget { get; set; } = ConfigTarget.Plugin;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPreview))]
    public partial Bitmap? PreviewBitmap { get; private set; }

    public bool HasPreview => PreviewBitmap is not null;

    [ObservableProperty]
    public partial string Message { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool MessageIsError { get; private set; }

    [ObservableProperty]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    public partial bool HasUnsavedChanges { get; private set; }

    partial void OnNameChanged(string value) => MarkDirty();

    partial void OnVersionChanged(string value) => MarkDirty();

    partial void OnDescriptionChanged(string value) => MarkDirty();

    partial void OnGameChanged(string value) => MarkDirty();

    partial void OnExecutableChanged(string value) => MarkDirty();

    partial void OnPreviewImageChanged(string value)
    {
        MarkDirty();
        if (!_isLoading) RefreshPreviewBitmap();
    }

    partial void OnConfigChanged(string value) => MarkDirty();

    partial void OnConfigTargetChanged(ConfigTarget value) => MarkDirty();

    partial void OnSelectedGameOptionChanged(GameProfileOption? value)
    {
        if (_isLoading || value is null) return;
        Game = value.Id ?? string.Empty;
        if (value.Executable is not null) Executable = value.Executable;
        MarkDirty();
    }

    [RelayCommand]
    public void Load()
    {
        _isLoading = true;
        try
        {
            ApplyManifest(_workspace.Extract());
            ReplaceEntries(_workspace.ListFiles());
            RefreshPreviewBitmap();
            HasUnsavedChanges = false;
            Report($"Loaded {Path.GetFileName(PackagePath)}.", isError: false);
        }
        catch (Exception exception) when (exception is ModManagerException or IOException or UnauthorizedAccessException)
        {
            _workspace.Cleanup();
            PreviewBitmap = null;
            ArchiveEntries.Clear();
            Report(exception.Message, isError: true);
        }
        finally
        {
            _isLoading = false;
        }
    }

    [RelayCommand]
    private void OpenWorkingFolder()
    {
        if (!TryEnsureDirectory(out var workingDir)) return;
        try
        {
            _dialogs.OpenExternally(workingDir);
        }
        catch (ModManagerException exception)
        {
            Report(exception.Message, isError: true);
        }
    }

    [RelayCommand]
    private async Task BrowseExecutableAsync()
    {
        var startFolder = Directory.Exists(Path.GetDirectoryName(PackagePath))
            ? Path.GetDirectoryName(PackagePath)!
            : string.Empty;
        var picked = await _dialogs.PickFileAsync("Select target game executable", startFolder, "*.exe");
        if (picked is null) return;

        Executable = Path.GetFileName(picked);
        HasUnsavedChanges = true;
        Report($"Selected target executable: {Executable} (unsaved).", isError: false);
    }

    [RelayCommand]
    private Task BrowsePreviewImageAsync() => BrowseAssetAsync("Select preview image", "*.png", relative =>
    {
        PreviewImage = relative;
        RefreshPreviewBitmap();
        Report($"Selected preview image: {relative} (unsaved).", isError: false);
    });

    [RelayCommand]
    private Task BrowseConfigAsync() => BrowseAssetAsync("Select configuration file", "*.ini", relative =>
    {
        Config = relative;
        Report($"Selected configuration file: {relative} (unsaved).", isError: false);
    });

    private async Task BrowseAssetAsync(string title, string pattern, Action<string> apply)
    {
        if (!TryEnsureDirectory(out var workingDir)) return;
        var picked = await _dialogs.PickFileAsync(title, workingDir, pattern);
        if (picked is null) return;

        var relative = _workspace.ImportFile(picked);
        ReplaceEntries(_workspace.ListFiles());
        apply(relative);
        HasUnsavedChanges = true;
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            var manifest = new RescriptManifest(
                Name,
                Version,
                string.IsNullOrWhiteSpace(PreviewImage) ? null : PreviewImage,
                string.IsNullOrWhiteSpace(Config) ? null : Config,
                ConfigTarget,
                string.IsNullOrWhiteSpace(Description) ? null : Description,
                string.IsNullOrWhiteSpace(Game) ? null : Game,
                string.IsNullOrWhiteSpace(Executable) ? null : Executable);

            var layout = await Task.Run(() => _workspace.Save(manifest));
            _isLoading = true;
            try
            {
                ApplyManifest(layout.Manifest);
                ReplaceEntries(layout.AllFiles);
            }
            finally
            {
                _isLoading = false;
            }

            RefreshPreviewBitmap();
            HasUnsavedChanges = false;
            Report($"Saved changes to {Path.GetFileName(PackagePath)}.", isError: false);
        }
        catch (Exception exception) when (exception is ModManagerException or IOException or UnauthorizedAccessException)
        {
            Report(exception.Message, isError: true);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public void Dispose() => _workspace.Dispose();

    private void ApplyManifest(RescriptManifest manifest)
    {
        Name = manifest.Name;
        Version = manifest.Version;
        Description = manifest.Description ?? string.Empty;
        Game = manifest.Game ?? string.Empty;
        Executable = manifest.Executable ?? string.Empty;
        SelectedGameOption = GameOptions.FirstOrDefault(
            opt => opt.Id is not null && opt.Id.Equals(Game, StringComparison.OrdinalIgnoreCase)) ?? GameOptions[0];
        PreviewImage = manifest.PreviewImage ?? string.Empty;
        Config = manifest.Config ?? string.Empty;
        ConfigTarget = manifest.ConfigTarget;
    }

    private void ReplaceEntries(IReadOnlyList<string> entries)
    {
        ArchiveEntries.Clear();
        foreach (var entry in entries) ArchiveEntries.Add(entry);
    }

    private bool TryEnsureDirectory(out string workingDir)
    {
        try
        {
            workingDir = _workspace.EnsureDirectory();
            return true;
        }
        catch (Exception exception) when (exception is ModManagerException or IOException or UnauthorizedAccessException)
        {
            workingDir = string.Empty;
            Report(exception.Message, isError: true);
            return false;
        }
    }

    private void RefreshPreviewBitmap()
    {
        var key = PreviewImage.Trim();
        if (key.Length == 0) { PreviewBitmap = null; return; }

        try
        {
            var bytes = _workspace.ReadBytes(key);
            if (bytes is null) { PreviewBitmap = null; return; }
            using var stream = new MemoryStream(bytes);
            PreviewBitmap = new Bitmap(stream);
        }
        catch
        {
            PreviewBitmap = null;
        }
    }

    private void MarkDirty() { if (!_isLoading) HasUnsavedChanges = true; }

    private void Report(string message, bool isError) { Message = message; MessageIsError = isError; }
}
