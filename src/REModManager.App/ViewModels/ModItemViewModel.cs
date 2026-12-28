using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using REModManager.Core.Conflicts;
using REModManager.Core.Mods;
using REModManager.Infrastructure;

namespace REModManager.App.ViewModels;

public sealed record FileItem(string FullPath)
{
    public string Name => Path.GetFileName(FullPath);
}

public sealed partial class ModItemViewModel(ModView view, int position) : ObservableObject
{
    [ObservableProperty]
    public partial bool Enabled { get; set; } = view.Enabled;

    public ModView View { get; } = view;

    public int Position { get; } = position;

    public string Id => View.Mod.Manifest.Id;

    public string Name => View.Mod.Manifest.Name;

    public string Version => View.Mod.Manifest.Version ?? "Unknown";

    public Bitmap? PreviewImage { get; } = LoadPreview(view.PreviewImagePath);

    public bool HasPreview => PreviewImage is not null;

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

    private static string Describe(DeclaredHook hook)
    {
        var text = $"{hook.Address}, {hook.Length} bytes";
        return string.IsNullOrWhiteSpace(hook.Description) ? text : $"{text}: {hook.Description}";
    }

    public string Location => View.Deployment switch
    {
        null => "Not deployed",
        { Folder: { } folder } => folder,
        _ => "Game folder",
    };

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
}
