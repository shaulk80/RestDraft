namespace RestDraft.UI.ViewModels;

// The folders and collections the user has open, kept while the tree is built anew. While a filter is applied every node
// is open, so the matches can be seen. The open nodes the user chose are kept aside and come back when the filter is
// cleared.
public sealed class TreeExpansionState
{
    private HashSet<Guid> _expandedIds = [];
    private bool _isShownFiltered;

    // Takes the state of the nodes on screen before they are replaced. A filtered tree is all open, so it says nothing
    // about what the user chose.
    public void Capture(IEnumerable<TreeNodeViewModel> shownNodes)
    {
        if (!_isShownFiltered)
        {
            _expandedIds = shownNodes.Where(node => node.IsExpanded).Select(node => node.Id).ToHashSet();
        }
    }

    public void Expand(Guid id)
    {
        _expandedIds.Add(id);
    }

    // Whether a node that is built now starts open.
    public bool IsExpanded(Guid id, bool isFiltered)
    {
        return isFiltered || _expandedIds.Contains(id);
    }

    // Says whether the nodes that are now on screen were built for a filter.
    public void Shown(bool isFiltered)
    {
        _isShownFiltered = isFiltered;
    }
}
