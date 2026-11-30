using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RestDraft.UI.ViewModels;

namespace RestDraft.UI.Behaviors;

// The context menu of the collections tree. A right press on a row, or Shift+F10 or the Menu key on a selected row,
// opens it. Escape, a menu item or a press anywhere else closes it.
public sealed class TreeContextMenu
{
    private readonly Control _view;
    private readonly TreeView _tree;
    private readonly Popup _popup;
    private readonly ItemsControl _items;
    private readonly Func<CollectionsTreeViewModel?> _viewModel;
    private TopLevel? _topLevel;

    public TreeContextMenu(Control view, TreeView tree, Popup popup, ItemsControl items, Func<CollectionsTreeViewModel?> viewModel)
    {
        _view = view;
        _tree = tree;
        _popup = popup;
        _items = items;
        _viewModel = viewModel;
        view.AddHandler(InputElement.PointerPressedEvent, OnPointerPressed, RoutingStrategies.Tunnel);
        view.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        view.AttachedToVisualTree += OnAttached;
        view.DetachedFromVisualTree += OnDetached;
        items.AddHandler(MenuItem.ClickEvent, OnItemClick);
        items.AddHandler(InputElement.PointerPressedEvent, OnItemsPointerPressed, RoutingStrategies.Tunnel);
    }

    // Presses that start inside the menu belong to the menu: a click must reach the menu item, and must
    // not close the menu or start a drag from the tree node the menu happens to be bound to.
    public static bool IsMenuPress(object? source)
    {
        return source is Visual visual && visual.FindAncestorOfType<MenuFlyoutPresenter>(includeSelf: true) is not null;
    }

    private void OnAttached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        _topLevel = TopLevel.GetTopLevel(_view);
        _topLevel?.AddHandler(InputElement.PointerPressedEvent, OnTopLevelPointerPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    private void OnDetached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        _topLevel?.RemoveHandler(InputElement.PointerPressedEvent, OnTopLevelPointerPressed);
        _topLevel = null;
    }

    // Any press in the window closes the menu first. The tree's own handler then runs, and a
    // right-press on a row opens the menu for that row again.
    private void OnTopLevelPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (IsMenuPress(e.Source))
        {
            return;
        }

        Close();
    }

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (IsMenuPress(e.Source) || !e.GetCurrentPoint(_view).Properties.IsRightButtonPressed)
        {
            return;
        }

        // Kept from the tree, which would add the row to the selection on a Ctrl+press.
        if (TreeRows.NodeOf(e.Source) is { IsEditing: false } node)
        {
            e.Handled = true;
            TreeRows.Focus(e.Source);
            Open(node, e.Source as Control);
        }
    }

    private void OnItemClick(object? sender, RoutedEventArgs e)
    {
        Close();
        _tree.Focus();
    }

    // Escape closes the menu and returns to the tree. Shift+F10 and the Menu key open it for the focused row when that
    // is selected, else for the primary row, as on any Windows list.
    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _popup.IsOpen)
        {
            e.Handled = true;
            Close();
            _tree.Focus();
            return;
        }

        var opensMenu = e.Key == Key.Apps || (e.Key == Key.F10 && e.KeyModifiers == KeyModifiers.Shift);
        if (opensMenu && SelectedRowFor(e.Source) is { IsEditing: false } node)
        {
            e.Handled = true;
            Open(node, _tree.TreeContainerFromItem(node), focusMenu: true);
        }
    }

    private TreeNodeViewModel? SelectedRowFor(object? focused)
    {
        if (_viewModel() is not { } viewModel)
        {
            return null;
        }

        if (TreeRows.NodeOf(focused) is { } node && viewModel.Selection.Contains(node))
        {
            return node;
        }

        return viewModel.SelectedNode;
    }

    // The menu covers the rows below the pointer. A right-press on one of those rows must still select
    // it and move the menu there, so the press is resolved against the tree instead of the menu.
    private void OnItemsPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(_items).Properties.IsRightButtonPressed)
        {
            return;
        }

        var viewPoint = e.GetPosition(_view);
        if (_view.InputHitTest(viewPoint) is not { } hit || TreeRows.NodeOf(hit) is not { } node)
        {
            return;
        }

        e.Handled = true;
        Open(node, hit as Control);
    }

    private void Open(TreeNodeViewModel node, Control? target, bool focusMenu = false)
    {
        if (_viewModel() is not { } viewModel)
        {
            return;
        }

        _popup.IsOpen = false;
        _popup.DataContext = viewModel.OpenMenu(node);
        _popup.PlacementTarget = target ?? _view;
        _popup.IsOpen = true;
        if (focusMenu)
        {
            Dispatcher.UIThread.Post(FocusFirstItem);
        }
    }

    private void FocusFirstItem()
    {
        _items.Items.OfType<MenuItem>().FirstOrDefault(item => item.IsVisible)?.Focus();
    }

    private void Close()
    {
        _popup.IsOpen = false;
    }
}
