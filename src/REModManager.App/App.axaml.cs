using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using REModManager.App.Services;
using REModManager.App.ViewModels;
using REModManager.App.Views;
using REModManager.Infrastructure.Games;
using REModManager.Infrastructure.Storage;

namespace REModManager.App;

public partial class App : Application
{
    public static DataPaths DataPaths { get; set; } = DataPaths.Default();

    public static string? InitialRescriptPath { get; set; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            if (InitialRescriptPath is { } rescriptPath)
            {
                var profiles = new GameProfileStore(DataPaths).Load().Profiles;
                var inspector = new RescriptInspectorWindow();
                var inspectorViewModel = new RescriptInspectorViewModel(rescriptPath, new WindowDialogs(inspector), profiles);
                inspector.DataContext = inspectorViewModel;
                inspector.Opened += (_, _) => inspectorViewModel.Load();
                inspector.Closed += (_, _) => inspectorViewModel.Dispose();
                desktop.MainWindow = inspector;
            }
            else
            {
                var window = new MainWindow();
                var viewModel = new MainViewModel(AppServices.Create(DataPaths), new WindowDialogs(window));
                window.DataContext = viewModel;
                window.Opened += async (_, _) => await viewModel.InitializeAsync();
                desktop.MainWindow = window;
            }
        }

        base.OnFrameworkInitializationCompleted();
    }
}
