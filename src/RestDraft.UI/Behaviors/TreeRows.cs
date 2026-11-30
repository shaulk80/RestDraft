using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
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

    // The node whose row a press falls on. Null for a press that is not a click on a row: outside the rows, in the
    // rename box, or on the expander. A press on the expander must stay a click: a drag started from it would capture
    // the pointer, and the expand would be lost.
    public static TreeNodeViewModel? PressedRow(object? source)
    {
        var node = NodeOf(source);
        if (node is null || node.IsEditing || IsExpander(source))
        {
            return null;
        }

        return node;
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
