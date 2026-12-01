using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using RestDraft.UI.ViewModels;

namespace RestDraft.UI.Views;

public partial class MoveDestinationWindow : Window
{
    public MoveDestinationWindow()
    {
        InitializeComponent();
        FolderList.AddHandler(KeyDownEvent, OnFolderListKeyDown, RoutingStrategies.Tunnel);
    }

    private MoveDestinationViewModel? ViewModel => DataContext as MoveDestinationViewModel;

    // The list takes Enter for itself, so it would not reach the Move button. While there is no folder to move into,
    // the list keeps it, and Enter chooses the focused folder.
    private void OnFolderListKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && ViewModel?.TargetFolderId is { } folderId)
        {
            e.Handled = true;
            Close(folderId);
        }
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e)
    {
        Close(null);
    }

    private void OnMoveClick(object? sender, RoutedEventArgs e)
    {
        Close(ViewModel?.TargetFolderId);
    }
}
