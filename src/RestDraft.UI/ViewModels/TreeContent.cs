using System.Collections.ObjectModel;
using RestDraft.Application.Collections;
using RestDraft.Application.Search;
using RestDraft.Domain.Collections;

namespace RestDraft.UI.ViewModels;

// The collections as they were last read, and the rows the tree shows of them: all that the filter finds, or, with one
// collection shown at a time, the folders and requests of the chosen one. Which folders are open is kept from one build
// of the rows to the next.
public sealed class TreeContent
{
    private readonly CollectionsTreeViewModel _owner;
    private readonly CollectionPickerViewModel _picker;
    private readonly TreeExpansionState _expansion = new();

    public TreeContent(CollectionsTreeViewModel owner, CollectionPickerViewModel picker)
    {
        _owner = owner;
        _picker = picker;
    }

    // All collections, also those that are not shown.
    public IReadOnlyList<Collection> Collections { get; private set; } = [];

    // The top-level rows.
    public ObservableCollection<TreeNodeViewModel> Rows { get; } = [];

    // Every node that has a row, whether or not the folders above it are open.
    public IEnumerable<TreeNodeViewModel> AllRows()
    {
        return Rows.SelectMany(row => row.SelfAndDescendants());
    }

    public TreeNodeViewModel? FindRow(Guid nodeId)
    {
        return AllRows().FirstOrDefault(node => node.Id == nodeId);
    }

    public bool IsExpanded(Guid id, bool isFiltered)
    {
        return _expansion.IsExpanded(id, isFiltered);
    }

    public void KeepOpen(Guid id)
    {
        _expansion.Expand(id);
    }

    // Takes a new reading of the collections. A chosen collection follows the node, which is to be selected.
    public void Take(IReadOnlyList<Collection> collections, Guid? selectedId)
    {
        _picker.Follow(Collections, collections, selectedId);
        Collections = collections;
    }

    // The id of the collection that is not shown but would show the node, if it were chosen. Null otherwise, also when
    // the filter hides the node there, or when the whole tree is shown.
    public Guid? OtherCollectionThatShows(Guid nodeId, RequestFilter filter)
    {
        if (!_picker.IsShown || CollectionSet.FindByNode(Collections, nodeId) is not { } holder || holder.Id == _picker.CollectionId)
        {
            return null;
        }

        var found = CollectionSearch.Apply([holder], filter, new HashSet<Guid>());
        return CollectionSet.FindByNode(found, nodeId) is null ? null : holder.Id;
    }

    // Replaces the rows. The ids to keep visible are shown even if the filter does not match them. The node to expand
    // starts open.
    public void Build(RequestFilter filter, IReadOnlySet<Guid> keepVisibleIds, Guid? expandId)
    {
        _expansion.Capture(AllRows());
        if (expandId is { } id)
        {
            _expansion.Expand(id);
        }

        var nodes = Find(filter, keepVisibleIds)
            .Select(collection => new CollectionNodeViewModel(_owner, collection))
            .ToList();
        _picker.Show(Collections, _picker.IsShown ? nodes.FirstOrDefault() : null);
        Rows.Clear();
        foreach (var row in _picker.IsShown ? nodes.SelectMany(node => node.Children) : nodes)
        {
            Rows.Add(row);
        }

        _expansion.Shown(filter.IsActive);
    }

    private IReadOnlyList<Collection> Find(RequestFilter filter, IReadOnlySet<Guid> keepVisibleIds)
    {
        if (!_picker.IsShown)
        {
            return CollectionSearch.Apply(Collections, filter, keepVisibleIds);
        }

        var chosen = Collections.Where(collection => collection.Id == _picker.CollectionId).ToList();
        // The chosen collection stays even if the filter finds nothing in it, because the header acts on it.
        var keepIds = keepVisibleIds.Concat(chosen.Select(collection => collection.Id)).ToHashSet();
        return CollectionSearch.Apply(chosen, filter, keepIds);
    }
}
