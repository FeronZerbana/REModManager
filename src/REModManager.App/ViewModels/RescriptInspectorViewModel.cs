using System.Collections.ObjectModel;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using REModManager.App.Services;
using REModManager.Core.Common;
using REModManager.Core.Mods;
using REModManager.Rescript;

namespace REModManager.App.ViewModels;

public sealed partial class RescriptInspectorViewModel(string packagePath, IDialogs dialogs) : ObservableObject
{
    private readonly Dictionary<string, string> _pendingReplacements = new(StringComparer.OrdinalIgnoreCase);
    private bool _isLoading;

    public string PackagePath { get; } = Path.GetFullPath(packagePath);

    public string PackageDirectory { get; } = Path.GetDirectoryName(Path.GetFullPath(packagePath)) ?? string.Empty;

    public IReadOnlyList<ConfigTarget> ConfigTargets { get; } = [ConfigTarget.Plugin, ConfigTarget.Root];

    public ObservableCollection<string> ArchiveEntries { get; } = [];

    [ObservableProperty]
    public partial string Name { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Version { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Description { get; set; } = string.Empty;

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

    partial void OnPreviewImageChanged(string value)
    {
        MarkDirty();
        if (!_isLoading) RefreshPreviewBitmap();
    }

    partial void OnConfigChanged(string value) => MarkDirty();

    partial void OnConfigTargetChanged(ConfigTarget value) => MarkDirty();

    [RelayCommand]
    public void Load()
    {
        _isLoading = true;
        try
        {
            _pendingReplacements.Clear();
            var manifest = RescriptPackage.ReadManifest(PackagePath);
            var entries = RescriptPackage.ListEntries(PackagePath);

            Name = manifest.Name;
            Version = manifest.Version;
            Description = manifest.Description ?? string.Empty;
            PreviewImage = manifest.PreviewImage ?? string.Empty;
            Config = manifest.Config ?? string.Empty;
            ConfigTarget = manifest.ConfigTarget;

            ArchiveEntries.Clear();
            foreach (var entry in entries) ArchiveEntries.Add(entry);

            RefreshPreviewBitmap();
            HasUnsavedChanges = false;
            Report($"Loaded {Path.GetFileName(PackagePath)}.", isError: false);
        }
        catch (Exception exception) when (exception is ModManagerException or IOException or UnauthorizedAccessException)
        {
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
    private async Task BrowsePreviewImageAsync()
    {
        var picked = await dialogs.PickFileAsync("Select preview image", PackageDirectory, "*.png");
        if (picked is null) return;

        var relative = ComputePackageRelativePath(picked, PackageDirectory);
        _pendingReplacements[relative] = picked;
        PreviewImage = relative;
        PreviewBitmap = LoadBitmapFromFile(picked);
        HasUnsavedChanges = true;
        Report($"Selected preview image: {relative} (unsaved).", isError: false);
    }

    [RelayCommand]
    private async Task BrowseConfigAsync()
    {
        var picked = await dialogs.PickFileAsync("Select configuration file", PackageDirectory, "*.ini");
        if (picked is null) return;

        var relative = ComputePackageRelativePath(picked, PackageDirectory);
        _pendingReplacements[relative] = picked;
        Config = relative;
        HasUnsavedChanges = true;
        Report($"Selected configuration file: {relative} (unsaved).", isError: false);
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
                string.IsNullOrWhiteSpace(Description) ? null : Description);
            var replacements = new Dictionary<string, string>(_pendingReplacements, StringComparer.OrdinalIgnoreCase);

            var layout = await Task.Run(() => RescriptPackage.Update(PackagePath, manifest, replacements));
            _pendingReplacements.Clear();

            _isLoading = true;
            try
            {
                Name = layout.Manifest.Name;
                Version = layout.Manifest.Version;
                Description = layout.Manifest.Description ?? string.Empty;
                PreviewImage = layout.Manifest.PreviewImage ?? string.Empty;
                Config = layout.Manifest.Config ?? string.Empty;
                ConfigTarget = layout.Manifest.ConfigTarget;

                ArchiveEntries.Clear();
                foreach (var entry in layout.AllFiles) ArchiveEntries.Add(entry);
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

    private void RefreshPreviewBitmap()
    {
        var key = PreviewImage.Trim();
        if (key.Length == 0)
        {
            PreviewBitmap = null;
            return;
        }

        if (_pendingReplacements.TryGetValue(key, out var localPath))
        {
            PreviewBitmap = LoadBitmapFromFile(localPath);
            return;
        }

        try
        {
            var bytes = RescriptPackage.ReadFileBytes(PackagePath, key);
            PreviewBitmap = bytes is null ? null : LoadBitmapFromBytes(bytes);
        }
        catch
        {
            PreviewBitmap = null;
        }
    }

    private static Bitmap? LoadBitmapFromFile(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            return LoadBitmapFromBytes(File.ReadAllBytes(path));
        }
        catch
        {
            return null;
        }
    }

    private static Bitmap LoadBitmapFromBytes(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        return new Bitmap(stream);
    }

    private static string ComputePackageRelativePath(string filePath, string packageDirectory)
    {
        if (!string.IsNullOrEmpty(packageDirectory))
        {
            var relative = Path.GetRelativePath(packageDirectory, filePath);
            var normalized = RelativePath.Normalize(relative);
            if (!normalized.StartsWith("../", StringComparison.Ordinal) && RelativePath.IsSafe(normalized))
                return normalized;
        }

        return RelativePath.Require(Path.GetFileName(filePath));
    }

    private void MarkDirty()
    {
        if (!_isLoading) HasUnsavedChanges = true;
    }

    private void Report(string message, bool isError)
    {
        Message = message;
        MessageIsError = isError;
    }
}
