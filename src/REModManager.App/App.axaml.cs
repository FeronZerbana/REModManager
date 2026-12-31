using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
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
                var dialogs = new WindowDialogs(inspector);
                var inspectorViewModel = new RescriptInspectorViewModel(rescriptPath, dialogs, profiles);
                var allowClose = false;
                inspector.DataContext = inspectorViewModel;
                inspector.Opened += (_, _) => inspectorViewModel.Load();
                inspector.Closing += async (_, e) =>
                {
                    if (allowClose || !inspectorViewModel.HasUnsavedChanges) return;
                    e.Cancel = true;
                    if (!await dialogs.ConfirmAsync(
                        "Unsaved changes",
                        "You have unsaved changes. Close without saving?",
                        "Discard",
                        isDestructive: true))
                        return;
                    allowClose = true;
                    inspector.Close();
                };
                inspector.Closed += (_, _) => inspectorViewModel.Dispose();
                desktop.MainWindow = inspector;
            }
            else
            {
                var window = new MainWindow();
                var viewModel = new MainViewModel(AppServices.Create(DataPaths), new WindowDialogs(window));
                var runningTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
                runningTimer.Tick += (_, _) => viewModel.UpdateRunningState();
                window.DataContext = viewModel;
                window.Opened += async (_, _) =>
                {
                    await viewModel.InitializeAsync();
                    runningTimer.Start();
                };
                window.Closed += (_, _) => runningTimer.Stop();
                desktop.MainWindow = window;
            }
        }

        base.OnFrameworkInitializationCompleted();
    }
}
