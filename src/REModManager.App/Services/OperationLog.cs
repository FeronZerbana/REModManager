using REModManager.Infrastructure.Storage;

namespace REModManager.App.Services;

/// <summary>Plain text record of what the manager did: logs/manager.log.</summary>
public sealed class OperationLog(DataPaths paths)
{
    public string FilePath => Path.Combine(paths.Logs, "manager.log");

    public void Write(string message)
    {
        try
        {
            Directory.CreateDirectory(paths.Logs);
            File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}{Environment.NewLine}");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Losing a log line must not fail the operation it describes.
        }
    }
}
