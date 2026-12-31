using REModManager.App.ViewModels;
using REModManager.Core.Games;
using REModManager.Infrastructure.Games;

namespace REModManager.App.Services;

public enum DialogChoice
{
    Cancel,
    Primary,
    Secondary,
    Destructive,
}

/// <summary>Everything the view model asks the desktop for, so tests can answer instead.</summary>
public interface IDialogs
{
    Task<string?> PickFileAsync(string title, string startFolder, params string[] patterns);

    Task<string?> SaveFileAsync(string title, string suggestedFileName, string extension, string fileTypeName);

    Task<string?> PickFolderAsync(string title);

    Task<bool> ConfirmAsync(string title, string message, string confirmLabel, bool isDestructive = false);

    Task<DialogChoice> ChooseAsync(string title, string message, string primaryLabel, string secondaryLabel, string? destructiveLabel = null);

    Task<bool> EditConfigAsync(string title, string filePath);

    Task<AddGameResult?> AddGameAsync(
        IPeInspector inspector,
        IReadOnlyCollection<string> existingIds,
        GameProfile? existingProfile = null,
        string? existingGamePath = null);

    /// <returns>The typed text, or null when cancelled.</returns>
    Task<string?> PromptAsync(string title, string message, string confirmLabel);

    void OpenExternally(string path);

    void ShowLog(string path);
}
