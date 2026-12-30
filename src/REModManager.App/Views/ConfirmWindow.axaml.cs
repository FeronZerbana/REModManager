using Avalonia.Controls;
using Avalonia.Media;

namespace REModManager.App.Views;

public partial class ConfirmWindow : Window
{
    public ConfirmWindow() => InitializeComponent();

    public ConfirmWindow(string title, string message, string confirmLabel, bool isDestructive = false) : this()
    {
        Title = title;
        MessageBlock.Text = message;
        ConfirmButton.Content = confirmLabel;
        if (isDestructive
            && this.TryFindResource("ErrorBrush", out var errorRes) && errorRes is IBrush errorBrush
            && this.TryFindResource("WindowBrush", out var windowRes) && windowRes is IBrush windowBrush)
        {
            ConfirmButton.Background = errorBrush;
            ConfirmButton.Foreground = windowBrush;
        }

        ConfirmButton.Click += (_, _) => Close(true);
        CancelButton.Click += (_, _) => Close(false);
    }
}
