using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using RestDraft.UI.ViewModels;

namespace RestDraft.UI.Behaviors;

// Lets the user drag rows of the collections tree to a new place. A press on a row that moves a few pixels starts the
// drag, of the whole selection when the row is part of one. A press that is released before that is a click. A press
// with Ctrl or Shift changes the selection, so it is neither.
public sealed class TreeDragDrop
{
    public static readonly DataFormat<DraggedNodes> NodesFormat = DataFormat.CreateInProcessFormat<DraggedNodes>("RestDraft.TreeNodes");

    private readonly Control _view;
    private readonly Control _tree;
    private readonly Func<CollectionsTreeViewModel?> _viewModel;
    private readonly DragStarter<DraggedNodes> _drag = new(NodesFormat);
    private readonly DropIndicator _indicator;

    public TreeDragDrop(Control view, Control tree, Func<CollectionsTreeViewModel?> viewModel, DropIndicator indicator)
    {
        _view = view;
        _tree = tree;
        _viewModel = viewModel;
        _indicator = indicator;
        DragDrop.SetAllowDrop(view, true);
        // Handled presses too: a press on a row of a multi-selection is kept from the tree, and still starts a drag.
        view.AddHandler(InputElement.PointerPressedEvent, OnPointerPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
        view.AddHandler(InputElement.PointerMovedEvent, OnPointerMoved, RoutingStrategies.Tunnel);
        view.AddHandler(InputElement.PointerReleasedEvent, OnPointerReleased, RoutingStrategies.Tunnel);
        view.AddHandler(DragDrop.DragOverEvent, OnDragOver);
        view.AddHandler(DragDrop.DragLeaveEvent, OnDragLeave);
        view.AddHandler(DragDrop.DropEvent, OnDrop);
    }

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var isLeftButton = e.GetCurrentPoint(_view).Properties.IsLeftButtonPressed;
        var changesSelection = (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Shift)) != 0;
        if (!isLeftButton || changesSelection || _viewModel() is not { } viewModel || TreeRows.RowAt(e.Source) is not { } node)
        {
            _drag.Reset();
            return;
        }

        _drag.Press(new DraggedNodes(node, DraggedWith(viewModel.Selection, node)), e, e.GetPosition(_view));
    }

    private static IReadOnlyList<TreeNodeViewModel> DraggedWith(TreeSelection selection, TreeNodeViewModel pressed)
    {
        if (selection.IsMultiple && selection.Contains(pressed))
        {
            return selection.InTreeOrder();
        }

        return [pressed];
    }

    private async void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (!e.GetCurrentPoint(_view).Properties.IsLeftButtonPressed)
        {
            return;
        }

        await _drag.MoveAsync(e.GetPosition(_view));
    }

    // A press that was released without a drag is a click.
    private void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_drag.Release() is { } clicked)
        {
            _viewModel()?.ClickRow(clicked.Pressed);
        }
    }

    // A drop is allowed on any row, except a dragged row and the rows inside one. The part of the row under the
    // pointer says whether the nodes go before it, inside it or after it. With one collection shown at a time, a drop on
    // the empty part of the tree puts them into that collection. The indicator shows which it is.
    private void OnDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = DragDropEffects.None;
        _indicator.Hide();
        var dragged = e.DataTransfer.TryGetValue(NodesFormat);
        if (dragged is null || SpotAt(e, dragged.Nodes) is not { } spot)
        {
            return;
        }

        e.DragEffects = DragDropEffects.Move;
        ShowDropIndicator(spot);
    }

    private void OnDragLeave(object? sender, DragEventArgs e)
    {
        _indicator.Hide();
    }

    private async void OnDrop(object? sender, DragEventArgs e)
    {
        _indicator.Hide();
        var dragged = e.DataTransfer.TryGetValue(NodesFormat);
        if (dragged is null || _viewModel() is not { } viewModel || SpotAt(e, dragged.Nodes) is not { } spot)
        {
            return;
        }

        e.Handled = true;
        await viewModel.MoveAsync(dragged.Nodes, spot.Target, spot.Position);
    }

    // Null where nothing can be dropped.
    private DropSpot? SpotAt(DragEventArgs e, IReadOnlyList<TreeNodeViewModel> sources)
    {
        var spot = TreeRows.ItemOf(e.Source) is { } row ? RowSpot(e, row) : EmptyAreaSpot(e.Source);
        return spot is not null && DropPlanner.CanDrop(sources, spot.Target) ? spot : null;
    }

    private static DropSpot? RowSpot(DragEventArgs e, TreeViewItem row)
    {
        if (row.DataContext is not TreeNodeViewModel target)
        {
            return null;
        }

        if (TreeRows.HeaderOf(row) is not { } header)
        {
            return new DropSpot(target, DropPosition.Inside, row);
        }

        var y = Math.Clamp(e.GetPosition(header).Y, 0, header.Bounds.Height);
        return new DropSpot(target, DropZones.Resolve(target, y, header.Bounds.Height), row);
    }

    // The part of the tree below the rows. Only the shown collection, which has no row, can be meant there.
    private DropSpot? EmptyAreaSpot(object? source)
    {
        var isInTree = source is Visual visual
            && (ReferenceEquals(visual, _tree) || _tree.IsVisualAncestorOf(visual))
            && visual.FindAncestorOfType<ScrollBar>(includeSelf: true) is null;
        if (!isInTree || _viewModel()?.Picker.Collection is not { } collection)
        {
            return null;
        }

        return new DropSpot(collection, DropPosition.Inside, null);
    }

    private void ShowDropIndicator(DropSpot spot)
    {
        if (spot.Row is not { } row)
        {
            _indicator.ShowFrame(_tree);
            return;
        }

        if (TreeRows.HeaderOf(row) is not { } header)
        {
            return;
        }

        switch (spot.Position)
        {
            case DropPosition.Before:
                _indicator.ShowHorizontalLine(header, atBottom: false);
                break;
            case DropPosition.After:
                _indicator.ShowHorizontalLine(header, atBottom: true);
                break;
            default:
                _indicator.ShowFrame(header);
                break;
        }
    }
}
