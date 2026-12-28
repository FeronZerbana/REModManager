using Avalonia.Controls;

namespace REModManager.App.Views;

public partial class NamePromptWindow : Window
{
    public NamePromptWindow() => InitializeComponent();

    public NamePromptWindow(string title, string message, string confirmLabel, int maximumLength) : this()
    {
        Title = title;
        MessageBlock.Text = message;
        NameBox.MaxLength = maximumLength;
        ConfirmButton.Content = confirmLabel;
        ConfirmButton.Click += (_, _) => Close(NameBox.Text ?? string.Empty);
        CancelButton.Click += (_, _) => Close(null);
        Opened += (_, _) => NameBox.Focus();
    }
}
