namespace REModManager.App.Services;

/// <summary>Everything the view model asks the desktop for, so tests can answer instead.</summary>
public interface IDialogs
{
    Task<string?> PickFileAsync(string title, string startFolder, params string[] patterns);

    Task<string?> PickFolderAsync(string title);

    Task<bool> ConfirmAsync(string title, string message, string confirmLabel);

    /// <returns>The typed text, or null when cancelled.</returns>
    Task<string?> PromptAsync(string title, string message, string confirmLabel);

    void OpenExternally(string path);

    void ShowLog(string path);
}
