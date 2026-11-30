using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;
using RestDraft.UI.ViewModels;

namespace RestDraft.UI.Behaviors;

// Finds what lies under the pointer in the collections tree, for the gestures that work on its rows.
public static class TreeRows
{
    // The node of the row that a control of the tree, or of its context menu, is bound to.
    public static TreeNodeViewModel? NodeOf(object? source)
    {
        return (source as StyledElement)?.DataContext as TreeNodeViewModel;
    }

    // The node whose row a press selects or drags. Null for any other press: outside the rows, in the context menu, in
    // the rename box, or on the expander. A press on the expander must stay a click: a drag started from it would
    // capture the pointer, and the expand would be lost.
    public static TreeNodeViewModel? RowAt(object? source)
    {
        var node = NodeOf(source);
        if (node is null || node.IsEditing || TreeContextMenu.IsMenuPress(source) || IsExpander(source))
        {
            return null;
        }

        return node;
    }

    public static TreeViewItem? ItemOf(object? source)
    {
        return (source as Visual)?.FindAncestorOfType<TreeViewItem>(includeSelf: true);
    }

    // For a press that is kept from the tree, which would otherwise leave the focus where it was.
    public static void Focus(object? source)
    {
        ItemOf(source)?.Focus(NavigationMethod.Pointer);
    }

    // The part of a row that shows its own content, without the rows of its children below it.
    public static Grid? HeaderOf(TreeViewItem row)
    {
        return row.GetVisualDescendants().OfType<Grid>().FirstOrDefault(grid => grid.Name == "PART_Header");
    }

    private static bool IsExpander(object? source)
    {
        return source is Visual visual && visual.FindAncestorOfType<ToggleButton>(includeSelf: true) is not null;
    }
}
