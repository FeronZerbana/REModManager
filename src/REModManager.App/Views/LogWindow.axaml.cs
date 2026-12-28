using System.Text;
using Avalonia.Controls;
using Avalonia.Threading;

namespace REModManager.App.Views;

/// <summary>Read-only tail of a log file, refreshed while the game writes to it.</summary>
public partial class LogWindow : Window
{
    private const int TailBytes = 256 * 1024;
    private const int SharingViolation = 32;

    private readonly string _path = string.Empty;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private (long Length, DateTime Written) _shown = (-1, default);

    public LogWindow() => InitializeComponent();

    public LogWindow(string path) : this()
    {
        _path = path;
        Title = path;
        _timer.Tick += (_, _) => Reload();
        Opened += (_, _) =>
        {
            Reload();
            _timer.Start();
        };
        Closed += (_, _) => _timer.Stop();
    }

    private void Reload()
    {
        try
        {
            var file = new FileInfo(_path);
            var current = (file.Length, file.LastWriteTimeUtc);
            if (current == _shown) return;

            LogText.Text = ReadTail(_path);
            LogText.CaretIndex = LogText.Text.Length;
            _shown = current;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LogText.Text = Describe(exception);
            _shown = (-1, default);
        }
    }

    // Mods that open their log with fopen_s deny readers until the game closes it.
    private static string Describe(Exception exception) =>
        (exception.HResult & 0xFFFF) == SharingViolation
            ? "Another program, usually the game, is holding this log without sharing it. It appears here once released."
            : exception.Message;

    private static string ReadTail(string path)
    {
        // The game keeps its logs open for writing.
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        stream.Seek(-Math.Min(stream.Length, TailBytes), SeekOrigin.End);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
