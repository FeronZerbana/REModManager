using Avalonia;
using REModManager.App.Services;

namespace REModManager.App;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        var options = StartupOptions.Parse(args);
        App.DataPaths = options.DataPaths;
        App.InitialRescriptPath = options.RescriptFile;

        // Only the manager window mutates shared state files; standalone .rescript inspection can run alongside it.
        if (options.RescriptFile is null)
        {
            using var instance = SingleInstance.TryAcquire(App.DataPaths);
            if (instance is null) return;
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
            return;
        }

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
}
