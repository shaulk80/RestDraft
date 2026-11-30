using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using RestDraft.UI.Behaviors;
using RestDraft.UI.ViewModels;

namespace RestDraft.UI.Views;

public partial class CollectionsTreeView : UserControl
{
    private readonly TreeContextMenu _contextMenu;
    private readonly TreeDragDrop _dragDrop;
    private CollectionsTreeViewModel? _revealingViewModel;

    public CollectionsTreeView()
    {
        InitializeComponent();
        _contextMenu = new TreeContextMenu(this, Tree, MenuPopup, MenuItems, () => ViewModel);
        _dragDrop = new TreeDragDrop(this, () => ViewModel, new DropIndicator(DropIndicatorBorder, ContentGrid));
        AddHandler(DoubleTappedEvent, OnDoubleTapped);
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
    }

    private CollectionsTreeViewModel? ViewModel => DataContext as CollectionsTreeViewModel;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_revealingViewModel is not null)
        {
            _revealingViewModel.NodeRevealed -= OnNodeRevealed;
        }

        _revealingViewModel = ViewModel;
        if (_revealingViewModel is not null)
        {
            _revealingViewModel.NodeRevealed += OnNodeRevealed;
        }
    }

    // Posted, because a folder that has just been expanded has no rows before the next layout pass.
    private void OnNodeRevealed(TreeNodeViewModel node)
    {
        Dispatcher.UIThread.Post(() => Tree.TreeContainerFromItem(node)?.BringIntoView(), DispatcherPriority.Background);
    }

    // Delete deletes the selected node, except in the rename box, where it is an editing key (a KeyBinding on the
    // tree would take it from the box).
    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Delete && e.Source is not TextBox && ViewModel?.DeleteSelectedCommand is { } delete)
        {
            e.Handled = true;
            delete.Execute(null);
        }
    }

    // With the single-click setting on, the first click has opened the request already.
    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (ViewModel is { OpensOnSingleClick: false } viewModel && TreeRows.NodeOf(e.Source) is RequestNodeViewModel request)
        {
            viewModel.OpenRequest(request.Id);
        }
    }
}
