using System.ComponentModel;
using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using REModManager.App.ViewModels;
using REModManager.App.Views;
using REModManager.Core.Common;
using REModManager.Core.Games;
using REModManager.Core.State;
using REModManager.Infrastructure.Games;

namespace REModManager.App.Services;

public sealed class WindowDialogs(Window owner) : IDialogs
{
    public async Task<string?> PickFileAsync(string title, string startFolder, params string[] patterns)
    {
        var options = new FilePickerOpenOptions
        {
            Title = title,
            FileTypeFilter = [new FilePickerFileType("Supported files") { Patterns = patterns }],
        };
        if (Directory.Exists(startFolder))
            options.SuggestedStartLocation = await owner.StorageProvider.TryGetFolderFromPathAsync(startFolder);
        var files = await owner.StorageProvider.OpenFilePickerAsync(options);
        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    public async Task<string?> SaveFileAsync(string title, string suggestedFileName, string extension, string fileTypeName)
    {
        var options = new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = suggestedFileName,
            DefaultExtension = extension,
            FileTypeChoices = [new FilePickerFileType(fileTypeName) { Patterns = [$"*.{extension}"] }],
        };
        var file = await owner.StorageProvider.SaveFilePickerAsync(options);
        return file?.TryGetLocalPath();
    }

    public async Task<string?> PickFolderAsync(string title)
    {
        var folders = await owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = title });
        return folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
    }

    public Task<bool> ConfirmAsync(string title, string message, string confirmLabel, bool isDestructive = false) =>
        new ConfirmWindow(title, message, confirmLabel, isDestructive).ShowDialog<bool>(owner);

    public Task<DialogChoice> ChooseAsync(string title, string message, string primaryLabel, string secondaryLabel, string? destructiveLabel = null) =>
        new ChoiceWindow(title, message, primaryLabel, secondaryLabel, destructiveLabel).ShowDialog<DialogChoice>(owner);

    public Task<bool> EditConfigAsync(string title, string filePath) =>
        new ConfigWindow(title, filePath, OpenExternally).ShowDialog<bool>(owner);

    public Task<AddGameResult?> AddGameAsync(
        IPeInspector inspector,
        IReadOnlyCollection<string> existingIds,
        GameProfile? existingProfile = null,
        string? existingGamePath = null)
    {
        var dialog = new AddGameWindow();
        dialog.DataContext = new AddGameViewModel(new WindowDialogs(dialog), inspector, existingIds, existingProfile, existingGamePath);
        return dialog.ShowDialog<AddGameResult?>(owner);
    }

    public Task<string?> PromptAsync(string title, string message, string confirmLabel) =>
        new NamePromptWindow(title, message, confirmLabel, ModSets.MaximumNameLength).ShowDialog<string?>(owner);

    public void OpenExternally(string path)
    {
        try
        {
            var startInfo = new ProcessStartInfo(path) { UseShellExecute = true };
            if (File.Exists(path)) startInfo.WorkingDirectory = Path.GetDirectoryName(path);
            Process.Start(startInfo)?.Dispose();
        }
        catch (Win32Exception exception)
        {
            throw new ModManagerException($"Could not open {path}: {exception.Message}", exception);
        }
    }

    public void ShowLog(string path) => new LogWindow(path).Show(owner);
}
