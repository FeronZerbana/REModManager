using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using REModManager.App.ViewModels;

namespace REModManager.App.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DropEvent, OnDrop);
    }

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        var canDrop = DataContext is MainViewModel { HasGame: true, IsBusy: false }
            && e.DataTransfer.Contains(DataFormat.File);
        e.DragEffects = canDrop ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async void OnDrop(object? sender, DragEventArgs e)
    {
        if (DataContext is not MainViewModel viewModel) return;
        e.Handled = true;

        var files = e.DataTransfer.TryGetFiles()
            ?.Select(item => item.TryGetLocalPath())
            .OfType<string>()
            .ToList();
        if (files is null || files.Count == 0) return;

        foreach (var file in files)
            await viewModel.ImportDroppedFileAsync(file);
    }
}
