using REModManager.Infrastructure.Storage;

namespace REModManager.App.Services;

public sealed record StartupOptions(DataPaths DataPaths, string? RescriptFile)
{
    private const string DataDirectoryOption = "--data-dir";

    public static StartupOptions Parse(string[] args)
    {
        var dataPaths = DataPaths.Default();
        string? rescriptFile = null;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (arg.Equals(DataDirectoryOption, StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 < args.Length) dataPaths = new DataPaths(args[++i]);
                continue;
            }

            if (arg.StartsWith('-')) continue;
            rescriptFile ??= Path.GetFullPath(arg);
        }

        return new StartupOptions(dataPaths, rescriptFile);
    }
}
