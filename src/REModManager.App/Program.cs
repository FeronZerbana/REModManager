using Avalonia;
using REModManager.App.Services;
using REModManager.Infrastructure.Storage;

namespace REModManager.App;

internal static class Program
{
    private const string DataDirectoryOption = "--data-dir";

    [STAThread]
    public static void Main(string[] args)
    {
        var option = Array.IndexOf(args, DataDirectoryOption);
        App.DataPaths = option >= 0 && option + 1 < args.Length ? new DataPaths(args[option + 1]) : DataPaths.Default();

        // Two windows would rewrite the same state files.
        using var instance = SingleInstance.TryAcquire(App.DataPaths);
        if (instance is null) return;

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
}
