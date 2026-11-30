using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using RestDraft.UI.ViewModels;

namespace RestDraft.UI.Behaviors;

// Lets the user drag a node of the collections tree to a new place. A press on a row that moves a few pixels starts the
// drag. A press that is released before that is a click, which opens a request when single-click opening is on.
public sealed class TreeDragDrop
{
    public static readonly DataFormat<TreeNodeViewModel> NodeFormat = DataFormat.CreateInProcessFormat<TreeNodeViewModel>("RestDraft.TreeNode");

    private readonly Control _view;
    private readonly Func<CollectionsTreeViewModel?> _viewModel;
    private readonly DragStarter<TreeNodeViewModel> _drag = new(NodeFormat);
    private readonly DropIndicator _indicator;

    public TreeDragDrop(Control view, Func<CollectionsTreeViewModel?> viewModel, DropIndicator indicator)
    {
        _view = view;
        _viewModel = viewModel;
        _indicator = indicator;
        DragDrop.SetAllowDrop(view, true);
        view.AddHandler(InputElement.PointerPressedEvent, OnPointerPressed, RoutingStrategies.Tunnel);
        view.AddHandler(InputElement.PointerMovedEvent, OnPointerMoved, RoutingStrategies.Tunnel);
        view.AddHandler(InputElement.PointerReleasedEvent, OnPointerReleased, RoutingStrategies.Tunnel);
        view.AddHandler(DragDrop.DragOverEvent, OnDragOver);
        view.AddHandler(DragDrop.DragLeaveEvent, OnDragLeave);
        view.AddHandler(DragDrop.DropEvent, OnDrop);
    }

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var isLeftButton = e.GetCurrentPoint(_view).Properties.IsLeftButtonPressed;
        if (!isLeftButton || TreeContextMenu.IsMenuPress(e.Source) || TreeRows.PressedRow(e.Source) is not { } node)
        {
            _drag.Reset();
            return;
        }

        _drag.Press(node, e, e.GetPosition(_view));
    }

    private async void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (!e.GetCurrentPoint(_view).Properties.IsLeftButtonPressed)
        {
            return;
        }

        await _drag.MoveAsync(e.GetPosition(_view));
    }

    // A press that was released without a drag is a click. With the single-click setting on, it opens a request.
    private void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        var clicked = _drag.Release();
        if (clicked is RequestNodeViewModel request && _viewModel() is { OpensOnSingleClick: true } viewModel)
        {
            viewModel.OpenRequest(request.Id);
        }
    }

    // A drop is allowed on any row, except a row inside the dragged node itself. The part of the row under the
    // pointer says whether the node goes before it, inside it or after it, and the indicator shows which.
    private void OnDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = DragDropEffects.None;
        _indicator.Hide();
        var source = e.DataTransfer.TryGetValue(NodeFormat);
        if (source is null || DropRow(e, source) is not { } row)
        {
            return;
        }

        e.DragEffects = DragDropEffects.Move;
        ShowDropIndicator(row, PositionAt(e, row));
    }

    private void OnDragLeave(object? sender, DragEventArgs e)
    {
        _indicator.Hide();
    }

    private async void OnDrop(object? sender, DragEventArgs e)
    {
        _indicator.Hide();
        var source = e.DataTransfer.TryGetValue(NodeFormat);
        if (source is null || _viewModel() is not { } viewModel || DropRow(e, source) is not { DataContext: TreeNodeViewModel target } row)
        {
            return;
        }

        e.Handled = true;
        await viewModel.MoveAsync(source, target, PositionAt(e, row));
    }

    private static TreeViewItem? DropRow(DragEventArgs e, TreeNodeViewModel source)
    {
        var row = (e.Source as Visual)?.FindAncestorOfType<TreeViewItem>(includeSelf: true);
        if (row?.DataContext is not TreeNodeViewModel target || !DropPlanner.CanDrop(source, target))
        {
            return null;
        }

        return row;
    }

    private static DropPosition PositionAt(DragEventArgs e, TreeViewItem row)
    {
        if (row.DataContext is not TreeNodeViewModel target || TreeRows.HeaderOf(row) is not { } header)
        {
            return DropPosition.Inside;
        }

        var y = Math.Clamp(e.GetPosition(header).Y, 0, header.Bounds.Height);
        return DropZones.Resolve(target, y, header.Bounds.Height);
    }

    private void ShowDropIndicator(TreeViewItem row, DropPosition position)
    {
        if (TreeRows.HeaderOf(row) is not { } header)
        {
            return;
        }

        switch (position)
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
