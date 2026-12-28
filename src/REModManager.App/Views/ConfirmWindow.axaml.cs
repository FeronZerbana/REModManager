using Avalonia.Controls;

namespace REModManager.App.Views;

public partial class ConfirmWindow : Window
{
    public ConfirmWindow() => InitializeComponent();

    public ConfirmWindow(string title, string message, string confirmLabel) : this()
    {
        Title = title;
        MessageBlock.Text = message;
        ConfirmButton.Content = confirmLabel;
        ConfirmButton.Click += (_, _) => Close(true);
        CancelButton.Click += (_, _) => Close(false);
    }
}
