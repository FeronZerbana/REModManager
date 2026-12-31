using Avalonia.Controls;
using REModManager.App.ViewModels;

namespace REModManager.App.Views;

public partial class AddGameWindow : Window
{
    public AddGameWindow()
    {
        InitializeComponent();
        CancelButton.Click += (_, _) => Close(null);
        AddButton.Click += (_, _) =>
        {
            if (DataContext is not AddGameViewModel viewModel) return;
            var result = viewModel.TryBuildResult();
            if (result is not null) Close(result);
        };
    }
}
