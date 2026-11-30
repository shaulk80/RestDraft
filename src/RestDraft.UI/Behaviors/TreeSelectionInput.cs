using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using RestDraft.UI.ViewModels;

namespace RestDraft.UI.Behaviors;

// The presses and keys that work on a selection of several rows. The tree knows no rule about which rows go together,
// and collapses a selection on any plain press, so these are handled here and do not reach it.
public sealed class TreeSelectionInput
{
    private readonly Control _tree;
    private readonly Func<CollectionsTreeViewModel?> _viewModel;

    public TreeSelectionInput(Control tree, Func<CollectionsTreeViewModel?> viewModel)
    {
        _tree = tree;
        _viewModel = viewModel;
        tree.AddHandler(InputElement.PointerPressedEvent, OnPointerPressed, RoutingStrategies.Tunnel);
        tree.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
    }

    // Shift+press selects a range and Ctrl+press adds or removes a row. A plain press on a row of a multi-selection
    // leaves the selection as it is, so it can be dragged. The selection collapses when the press is released.
    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var isLeftButton = e.GetCurrentPoint(_tree).Properties.IsLeftButtonPressed;
        if (!isLeftButton || _viewModel() is not { } viewModel || TreeRows.RowAt(e.Source) is not { } node)
        {
            return;
        }

        var isShift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        var isControl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        var isOnMultiSelection = viewModel.Selection.IsMultiple && viewModel.Selection.Contains(node);
        if (!isShift && !isControl && !isOnMultiSelection)
        {
            return;
        }

        e.Handled = true;
        TreeRows.Focus(e.Source);
        if (isShift)
        {
            viewModel.SelectRange(node);
        }
        else if (isControl)
        {
            viewModel.ToggleSelection(node);
        }
    }

    // Ctrl+A selects the siblings of the selected row, and Ctrl+Space adds or removes the focused row.
    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.Control || e.Source is TextBox || _viewModel() is not { } viewModel)
        {
            return;
        }

        if (e.Key == Key.A)
        {
            e.Handled = true;
            viewModel.Selection.SelectSiblings();
        }
        else if (e.Key == Key.Space && TreeRows.NodeOf(e.Source) is { } node)
        {
            e.Handled = true;
            viewModel.ToggleSelection(node);
        }
    }
}
