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
    private readonly TreeSelectionInput _selectionInput;
    private readonly TreeDragDrop _dragDrop;
    private CollectionsTreeViewModel? _listenedViewModel;

    public CollectionsTreeView()
    {
        InitializeComponent();
        _contextMenu = new TreeContextMenu(this, Tree, MenuPopup, MenuItems, PickerView, PickerView.MenuButton, () => ViewModel);
        _selectionInput = new TreeSelectionInput(Tree, () => ViewModel);
        _dragDrop = new TreeDragDrop(this, Tree, () => ViewModel, new DropIndicator(DropIndicatorBorder, ContentGrid));
        AddHandler(DoubleTappedEvent, OnDoubleTapped);
        Tree.AddHandler(KeyDownEvent, OnTreeKeyDown, RoutingStrategies.Tunnel);
    }

    private CollectionsTreeViewModel? ViewModel => DataContext as CollectionsTreeViewModel;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_listenedViewModel is not null)
        {
            _listenedViewModel.NodeRevealed -= OnNodeRevealed;
            _listenedViewModel.RowFocusRequested -= OnRowFocusRequested;
        }

        _listenedViewModel = ViewModel;
        if (_listenedViewModel is not null)
        {
            _listenedViewModel.NodeRevealed += OnNodeRevealed;
            _listenedViewModel.RowFocusRequested += OnRowFocusRequested;
        }
    }

    private void OnNodeRevealed(TreeNodeViewModel node)
    {
        OnceShown(node, row => row.BringIntoView());
    }

    private void OnRowFocusRequested(TreeNodeViewModel node)
    {
        OnceShown(node, row => row.Focus());
    }

    // Posted, because a folder that has just been expanded has no rows before the next layout pass.
    private void OnceShown(TreeNodeViewModel node, Action<Control> act)
    {
        Dispatcher.UIThread.Post(
            () =>
            {
                if (Tree.TreeContainerFromItem(node) is { } row)
                {
                    act(row);
                }
            },
            DispatcherPriority.Background);
    }

    // Delete deletes the selected rows, except in the rename box, where it is an editing key (a KeyBinding on the
    // tree would take it from the box). Outside the tree, as in the list of collections, the key deletes nothing.
    private void OnTreeKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Delete && e.Source is not TextBox && ViewModel?.DeleteSelectedCommand is { } delete)
        {
            e.Handled = true;
            delete.Execute(null);
        }
    }

    // With the single-click setting on, the first click has opened the request already. Quick Ctrl or Shift clicks only
    // change the selection.
    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        var changesSelection = (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Shift)) != 0;
        if (!changesSelection && ViewModel is { OpensOnSingleClick: false } viewModel && TreeRows.NodeOf(e.Source) is RequestNodeViewModel request)
        {
            viewModel.OpenRequest(request.Id);
        }
    }
}
