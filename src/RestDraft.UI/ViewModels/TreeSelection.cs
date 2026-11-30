using System.Collections.ObjectModel;
using System.Collections.Specialized;

namespace RestDraft.UI.ViewModels;

// The selected rows of the collections tree. With several rows selected, they all share one parent and none is a
// collection. The view binds Items to the selected items of the tree and Primary to its selected item, and the tree
// writes the plain clicks and the arrow keys into them itself.
// The tree collapses Items to Primary each time it is told about Primary, also after it has moved Primary itself, which
// it does when the primary row is taken out. So Primary is announced only when it changes, a row is added before others
// are taken out, and when the primary row leaves, the selection is built anew.
public sealed class TreeSelection : ViewModelBase
{
    private TreeNodeViewModel? _primary;

    // Where a range starts: the last row clicked without Shift. Null stands for the primary row.
    private TreeNodeViewModel? _anchor;
    private bool _isChanging;

    public TreeSelection()
    {
        Items.CollectionChanged += OnItemsChanged;
    }

    public ObservableCollection<TreeNodeViewModel> Items { get; } = [];

    // The row that keyboard actions start from. Null when nothing is selected. Setting a row that is not selected
    // selects only that row.
    public TreeNodeViewModel? Primary
    {
        get => _primary;
        set
        {
            if (ReferenceEquals(value, _primary))
            {
                return;
            }

            if (value is not null && Contains(value))
            {
                SetPrimary(value);
                return;
            }

            SelectOnly(value);
        }
    }

    public bool IsMultiple => Items.Count > 1;

    public bool Contains(TreeNodeViewModel node)
    {
        return Items.Contains(node);
    }

    // Selects the row and nothing else, or nothing at all.
    public void SelectOnly(TreeNodeViewModel? node)
    {
        Change(() =>
        {
            SetPrimary(node);
            if (node is not null && !Contains(node))
            {
                Items.Add(node);
            }

            RemoveAllBut(node);
        });
        _anchor = node;
    }

    // Selects these rows. The first one becomes the primary row. Rows with another parent than the first are left out.
    public void Select(IReadOnlyList<TreeNodeViewModel> nodes)
    {
        var first = nodes.Count > 0 ? nodes[0] : null;
        SelectOnly(first);
        if (first is null)
        {
            return;
        }

        Change(() =>
        {
            foreach (var node in nodes.Where(node => AreSiblings(node, first) && !Contains(node)))
            {
                Items.Add(node);
            }
        });
    }

    // Adds the row to the selection, or takes it out. False when the row cannot be selected together with the selected
    // rows, which then stay as they are.
    public bool Toggle(TreeNodeViewModel node)
    {
        if (Contains(node))
        {
            Remove(node);
        }
        else if (Items.Count == 0)
        {
            SelectOnly(node);
        }
        else if (AreSiblings(node, Items[0]))
        {
            Change(() => Items.Add(node));
        }
        else
        {
            return false;
        }

        _anchor = node;
        return true;
    }

    // Replaces the selection with the siblings from the anchor to the row. False when the row has another parent than
    // the selected rows, which then stay as they are.
    public bool SelectRange(TreeNodeViewModel node)
    {
        var anchor = _anchor ?? Primary;
        if (anchor?.Parent is { } parent && AreSiblings(anchor, node))
        {
            Select(Between(parent.Children.ToList(), anchor, node));
            return true;
        }

        if (Items.Count == 0 || ReferenceEquals(anchor, node))
        {
            SelectOnly(node);
            return true;
        }

        return false;
    }

    // Selects all siblings of the primary row. A collection has none that can be selected together.
    public void SelectSiblings()
    {
        if (Primary is { Parent: { } parent } primary)
        {
            Select([primary, .. parent.Children]);
        }
    }

    // The selected rows in the order in which the tree shows them, whatever order they were selected in.
    public IReadOnlyList<TreeNodeViewModel> InTreeOrder()
    {
        if (IsMultiple && Items[0].Parent is { } parent)
        {
            return parent.Children.Where(Contains).ToList();
        }

        return Items.ToList();
    }

    private static bool AreSiblings(TreeNodeViewModel first, TreeNodeViewModel second)
    {
        return first.Parent is not null && ReferenceEquals(first.Parent, second.Parent);
    }

    // The rows from one end to the other, starting with the row at the first end.
    private static List<TreeNodeViewModel> Between(List<TreeNodeViewModel> siblings, TreeNodeViewModel from, TreeNodeViewModel to)
    {
        var start = siblings.IndexOf(from);
        var end = siblings.IndexOf(to);
        var range = siblings.GetRange(Math.Min(start, end), Math.Abs(end - start) + 1);
        if (end < start)
        {
            range.Reverse();
        }

        return range;
    }

    private void Remove(TreeNodeViewModel node)
    {
        if (ReferenceEquals(node, Primary))
        {
            Select(Items.Where(other => !ReferenceEquals(other, node)).ToList());
            return;
        }

        Change(() => Items.Remove(node));
    }

    private void RemoveAllBut(TreeNodeViewModel? node)
    {
        foreach (var other in Items.Where(item => !ReferenceEquals(item, node)).ToList())
        {
            Items.Remove(other);
        }
    }

    private void SetPrimary(TreeNodeViewModel? node)
    {
        SetProperty(ref _primary, node, nameof(Primary));
    }

    // Marks a change made here, to tell it from a change the tree makes.
    private void Change(Action change)
    {
        var wasChanging = _isChanging;
        _isChanging = true;
        change();
        _isChanging = wasChanging;
    }

    // A change made by the tree is a click or an arrow key, so the next range starts at the row it selected.
    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (!_isChanging)
        {
            _anchor = null;
        }

        RaisePropertyChanged(nameof(IsMultiple));
    }
}
