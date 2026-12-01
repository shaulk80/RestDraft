using Avalonia.Controls;
using Avalonia.Interactivity;
using RestDraft.UI.ViewModels;

namespace RestDraft.UI.Views;

public partial class MoveDestinationWindow : Window
{
    public MoveDestinationWindow()
    {
        InitializeComponent();
    }

    private MoveDestinationViewModel? ViewModel => DataContext as MoveDestinationViewModel;

    private void OnCancelClick(object? sender, RoutedEventArgs e)
    {
        Close(null);
    }

    private void OnMoveClick(object? sender, RoutedEventArgs e)
    {
        Close(ViewModel?.TargetFolderId);
    }
}
