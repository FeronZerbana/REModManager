using REModManager.Infrastructure.Storage;

namespace REModManager.App.Services;

/// <summary>A lock file held for the lifetime of the process.</summary>
internal static class SingleInstance
{
    public static IDisposable? TryAcquire(DataPaths paths)
    {
        Directory.CreateDirectory(paths.Root);
        try
        {
            return new FileStream(Path.Combine(paths.Root, "instance.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException)
        {
            return null;
        }
    }
}
