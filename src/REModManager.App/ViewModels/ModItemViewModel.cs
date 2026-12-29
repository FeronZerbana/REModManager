using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using REModManager.Core.Conflicts;
using REModManager.Core.Mods;
using REModManager.Infrastructure;

namespace REModManager.App.ViewModels;

public sealed record FileItem(string FullPath)
{
    public string Name => Path.GetFileName(FullPath);
}

public sealed partial class GalleryThumbnailViewModel(int index, Bitmap image, bool isSelected) : ObservableObject
{
    public int Index { get; } = index;

    public Bitmap Image { get; } = image;

    [ObservableProperty]
    public partial bool IsSelected { get; set; } = isSelected;
}

public sealed partial class ModItemViewModel(ModView view, int position) : ObservableObject
{
    [ObservableProperty]
    public partial bool Enabled { get; set; } = view.Enabled;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedGalleryImage))]
    [NotifyPropertyChangedFor(nameof(GalleryPositionText))]
    public partial int SelectedGalleryIndex { get; set; }

    public ModView View { get; } = view;

    public int Position { get; } = position;

    public string Id => View.Mod.Manifest.Id;

    public string Name => View.Mod.Manifest.Name;

    public string Version => View.Mod.Manifest.Version ?? "Unknown";

    public string? Description => View.Mod.Manifest.Description;

    public bool HasDescription => !string.IsNullOrWhiteSpace(Description);

    public Bitmap? PreviewImage { get; } = LoadPreview(view.PreviewImagePath);

    public bool HasPreview => PreviewImage is not null;

    public IReadOnlyList<GalleryThumbnailViewModel> GalleryImages { get; } = LoadGallery(view.GalleryImagePaths);

    public bool HasGallery => GalleryImages.Count > 0;

    public bool HasMultipleGalleryImages => GalleryImages.Count > 1;

    public Bitmap? SelectedGalleryImage =>
        GalleryImages.Count > 0 ? GalleryImages[Math.Clamp(SelectedGalleryIndex, 0, GalleryImages.Count - 1)].Image : null;

    public string GalleryPositionText =>
        GalleryImages.Count > 0 ? $"{SelectedGalleryIndex + 1} / {GalleryImages.Count}" : string.Empty;

    public bool IsChained => View.Mod.Manifest.Mode == DeploymentMode.ChainedProxy;

    public string Type => IsChained ? "Chained DLL" : Path.GetExtension(View.Mod.Manifest.EntryFile).TrimStart('.').ToUpperInvariant();

    /// <summary>A DLL loaded as .asi only works when the mod starts from DllMain.</summary>
    public bool IsConvertedDll =>
        !IsChained && View.Mod.Manifest.EntryFile.EndsWith(".dll", StringComparison.OrdinalIgnoreCase);

    public bool HasError => View.Conflicts.Any(conflict => conflict.Severity == ConflictSeverity.Error);

    public bool HasWarning => !HasError && View.Conflicts.Count > 0;

    public string Status => HasError ? "Conflict" : HasWarning ? "Warning" : View.Enabled ? "Active" : "Disabled";

    public IReadOnlyList<Conflict> Conflicts => View.Conflicts;

    public IReadOnlyList<FileItem> ConfigFiles => [.. View.ConfigFiles.Select(path => new FileItem(path))];

    public IReadOnlyList<FileItem> LogFiles => [.. View.LogFiles.Select(path => new FileItem(path))];

    public IReadOnlyList<string> Files => [.. View.Mod.Files.Select(file => file.Path)];

    public bool HasHooks => View.Mod.Manifest.DeclaredHooks.Count > 0;

    public IReadOnlyList<string> Hooks => [.. View.Mod.Manifest.DeclaredHooks.Select(Describe)];

    public string Location => View.Deployment switch
    {
        null => "Not deployed",
        { Folder: { } folder } => folder,
        _ => "Game folder",
    };

    partial void OnSelectedGalleryIndexChanged(int value)
    {
        for (var i = 0; i < GalleryImages.Count; i++)
            GalleryImages[i].IsSelected = i == value;
    }

    [RelayCommand]
    private void PreviousImage()
    {
        if (GalleryImages.Count <= 1) return;
        SelectedGalleryIndex = (SelectedGalleryIndex - 1 + GalleryImages.Count) % GalleryImages.Count;
    }

    [RelayCommand]
    private void NextImage()
    {
        if (GalleryImages.Count <= 1) return;
        SelectedGalleryIndex = (SelectedGalleryIndex + 1) % GalleryImages.Count;
    }

    [RelayCommand]
    private void SelectGalleryImage(GalleryThumbnailViewModel item)
    {
        if (item.Index >= 0 && item.Index < GalleryImages.Count)
            SelectedGalleryIndex = item.Index;
    }

    private static string Describe(DeclaredHook hook)
    {
        var text = $"{hook.Address}, {hook.Length} bytes";
        return string.IsNullOrWhiteSpace(hook.Description) ? text : $"{text}: {hook.Description}";
    }

    private static Bitmap? LoadPreview(string? path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
        try
        {
            using var stream = new MemoryStream(File.ReadAllBytes(path));
            return new Bitmap(stream);
        }
        catch
        {
            return null;
        }
    }

    private static IReadOnlyList<GalleryThumbnailViewModel> LoadGallery(IReadOnlyList<string>? paths)
    {
        if (paths is null || paths.Count == 0) return [];
        var result = new List<GalleryThumbnailViewModel>(paths.Count);
        foreach (var path in paths)
        {
            var bitmap = LoadPreview(path);
            if (bitmap is null) continue;
            result.Add(new GalleryThumbnailViewModel(result.Count, bitmap, result.Count == 0));
        }

        return result;
    }
}
