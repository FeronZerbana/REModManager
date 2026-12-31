using System.Collections.ObjectModel;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using REModManager.App.Services;
using REModManager.Core.Common;
using REModManager.Core.Games;
using REModManager.Infrastructure.Games;

namespace REModManager.App.ViewModels;

public sealed record AddGameResult(GameProfile Profile, string GamePath);

public sealed partial class AddGameViewModel : ObservableObject
{
    private readonly IDialogs _dialogs;
    private readonly IPeInspector _inspector;
    private readonly HashSet<string> _existingIds;
    private readonly string? _editingId;

    public AddGameViewModel(
        IDialogs dialogs,
        IPeInspector inspector,
        IReadOnlyCollection<string> existingIds,
        GameProfile? existingProfile = null,
        string? existingGamePath = null)
    {
        _dialogs = dialogs;
        _inspector = inspector;
        _existingIds = new HashSet<string>(existingIds, StringComparer.OrdinalIgnoreCase);
        _editingId = existingProfile?.Id;
        UpdateProxyList(existingProfile?.Architecture ?? BinaryArchitecture.X86);

        if (existingProfile is not null)
        {
            Name = existingProfile.Name;
            GameFolder = existingGamePath ?? string.Empty;
            Executable = existingProfile.Executable;
            ProxyDll = existingProfile.ProxyDll;
            PluginFolder = existingProfile.PluginFolder;
            SteamAppId = existingProfile.SteamAppId?.ToString() ?? string.Empty;
            DetectArchitecture();
        }
    }

    public bool IsEditing => _editingId is not null;

    public string WindowTitle => IsEditing ? "Edit game" : "Add game";

    public string ConfirmLabel => IsEditing ? "Save" : "Add game";

    public IReadOnlyList<string> PluginFolders { get; } = ["scripts", "plugins"];

    public ObservableCollection<string> AvailableProxyDlls { get; } = [];

    [ObservableProperty]
    public partial string Name { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string GameFolder { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Executable { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ProxyDll { get; set; } = "dinput8.dll";

    [ObservableProperty]
    public partial string PluginFolder { get; set; } = "scripts";

    [ObservableProperty]
    public partial string SteamAppId { get; set; } = string.Empty;

    [ObservableProperty]
    public partial BinaryArchitecture Architecture { get; private set; } = BinaryArchitecture.Unknown;

    public string ArchitectureText => Architecture == BinaryArchitecture.Unknown
        ? "Select a valid .exe to detect architecture"
        : Architecture.ToString();

    [ObservableProperty]
    public partial string ErrorMessage { get; private set; } = string.Empty;

    public bool HasError => ErrorMessage.Length > 0;

    partial void OnArchitectureChanged(BinaryArchitecture value) => OnPropertyChanged(nameof(ArchitectureText));

    partial void OnErrorMessageChanged(string value) => OnPropertyChanged(nameof(HasError));

    partial void OnExecutableChanged(string value) => DetectArchitecture();

    partial void OnGameFolderChanged(string value) => DetectArchitecture();

    [RelayCommand]
    private async Task BrowseGameFolderAsync()
    {
        var folder = await _dialogs.PickFolderAsync("Select the game root folder");
        if (folder is null) return;

        GameFolder = folder;
        if (string.IsNullOrWhiteSpace(Name))
            Name = Path.GetFileName(Path.TrimEndingDirectorySeparator(folder));

        if (string.IsNullOrWhiteSpace(Executable) && Directory.Exists(folder))
        {
            var firstExe = Directory.EnumerateFiles(folder, "*.exe")
                .Order(StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();
            if (firstExe is not null) Executable = Path.GetFileName(firstExe);
        }

        DetectArchitecture();
    }

    [RelayCommand]
    private async Task BrowseExecutableAsync()
    {
        var startFolder = Directory.Exists(GameFolder) ? GameFolder : string.Empty;
        var file = await _dialogs.PickFileAsync("Select the game executable", startFolder, "*.exe");
        if (file is null) return;

        if (string.IsNullOrWhiteSpace(GameFolder))
        {
            GameFolder = Path.GetDirectoryName(file) ?? string.Empty;
            if (string.IsNullOrWhiteSpace(Name) && GameFolder.Length > 0)
                Name = Path.GetFileName(Path.TrimEndingDirectorySeparator(GameFolder));
        }

        Executable = Path.GetFileName(file);
        DetectArchitecture();
    }

    public AddGameResult? TryBuildResult()
    {
        ErrorMessage = string.Empty;
        try
        {
            var name = Name.Trim();
            if (name.Length == 0) throw new ModManagerException("Enter a name for the game.");

            var folder = GameFolder.Trim();
            if (folder.Length == 0 || !Directory.Exists(folder))
                throw new ModManagerException("Select an existing game root folder.");

            var exeName = Path.GetFileName(Executable.Trim());
            var exePath = Path.Combine(folder, exeName);
            if (string.IsNullOrWhiteSpace(exeName) || !File.Exists(exePath))
                throw new ModManagerException($"Executable \"{exeName}\" was not found in {folder}.");

            DetectArchitecture();
            if (Architecture == BinaryArchitecture.Unknown)
                throw new ModManagerException($"Could not determine the architecture of {exeName}.");

            if (!SupportedProxyDlls.IsSupported(Architecture, ProxyDll))
                throw new ModManagerException($"{ProxyDll} is not supported by Ultimate ASI Loader for {Architecture}.");

            int? steamAppId = null;
            var rawAppId = SteamAppId.Trim();
            if (rawAppId.Length > 0)
            {
                if (!int.TryParse(rawAppId, out var parsed) || parsed <= 0)
                    throw new ModManagerException("Steam AppID must be a positive number.");
                steamAppId = parsed;
            }

            var profile = new GameProfile
            {
                Id = _editingId ?? UniqueId(name),
                Name = name,
                Executable = exeName,
                Architecture = Architecture,
                ProxyDll = ProxyDll,
                PluginFolder = PluginFolder,
                SteamAppId = steamAppId,
            };
            profile.Validate();
            return new AddGameResult(profile, Path.GetFullPath(folder));
        }
        catch (ModManagerException exception)
        {
            ErrorMessage = exception.Message;
            return null;
        }
    }

    private void DetectArchitecture()
    {
        var folder = GameFolder.Trim();
        var exeName = Path.GetFileName(Executable.Trim());
        if (folder.Length == 0 || exeName.Length == 0)
        {
            Architecture = BinaryArchitecture.Unknown;
            return;
        }

        var fullPath = Path.Combine(folder, exeName);
        if (!File.Exists(fullPath))
        {
            Architecture = BinaryArchitecture.Unknown;
            return;
        }

        try
        {
            var arch = _inspector.Inspect(fullPath).Architecture;
            Architecture = arch;
            if (arch is BinaryArchitecture.X86 or BinaryArchitecture.X64)
                UpdateProxyList(arch);
        }
        catch (ModManagerException)
        {
            Architecture = BinaryArchitecture.Unknown;
        }
    }

    private void UpdateProxyList(BinaryArchitecture architecture)
    {
        var allowed = SupportedProxyDlls.ForArchitecture(architecture);
        var current = ProxyDll;
        AvailableProxyDlls.Clear();
        foreach (var dll in allowed) AvailableProxyDlls.Add(dll);

        ProxyDll = allowed.FirstOrDefault(dll => dll.Equals(current, StringComparison.OrdinalIgnoreCase))
            ?? "dinput8.dll";
    }

    private string UniqueId(string name)
    {
        var slug = new StringBuilder();
        foreach (var ch in name.ToLowerInvariant())
        {
            if (char.IsAsciiLetterOrDigit(ch)) slug.Append(ch);
            else if (slug.Length > 0 && slug[^1] != '-') slug.Append('-');
        }

        var stem = slug.ToString().Trim('-');
        if (stem.Length == 0) stem = "game";
        var id = stem;
        for (var i = 2; _existingIds.Contains(id); i++) id = $"{stem}-{i}";
        return id;
    }
}
