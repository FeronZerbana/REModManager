using Avalonia.Controls;
using REModManager.App.Services;

namespace REModManager.App.Views;

public partial class ChoiceWindow : Window
{
    public ChoiceWindow() => InitializeComponent();

    public ChoiceWindow(string title, string message, string primaryLabel, string secondaryLabel, string? destructiveLabel = null) : this()
    {
        Title = title;
        MessageBlock.Text = message;
        PrimaryButton.Content = primaryLabel;
        SecondaryButton.Content = secondaryLabel;
        PrimaryButton.Click += (_, _) => Close(DialogChoice.Primary);
        SecondaryButton.Click += (_, _) => Close(DialogChoice.Secondary);
        CancelButton.Click += (_, _) => Close(DialogChoice.Cancel);

        if (!string.IsNullOrWhiteSpace(destructiveLabel))
        {
            DestructiveButton.Content = destructiveLabel;
            DestructiveButton.IsVisible = true;
            DestructiveButton.Click += (_, _) => Close(DialogChoice.Destructive);
        }
    }
}
