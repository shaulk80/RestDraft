namespace RestDraft.UI.ViewModels;

// Turns "these nodes were dropped before, inside or after that row" into the arguments of a move.
// A folder keeps its subfolders in front of its requests, so a folder never goes between requests and a request
// never goes above a folder: a drop next to a node of the other kind lands at the edge of its own kind.
public static class DropPlanner
{
    // False when the target is one of the dragged nodes or lies inside one: nothing can be dropped onto the selection
    // or into its subtrees.
    public static bool CanDrop(IReadOnlyList<TreeNodeViewModel> sources, TreeNodeViewModel target)
    {
        for (var node = target; node is not null; node = node.Parent)
        {
            if (sources.Contains(node))
            {
                return false;
            }
        }

        return true;
    }

    // Null when the drop is not allowed, or would leave every node where it is.
    public static DropPlan? Plan(IReadOnlyList<TreeNodeViewModel> sources, TreeNodeViewModel target, DropPosition position)
    {
        if (!CanDrop(sources, target))
        {
            return null;
        }

        var parent = target.Parent;
        if (parent is null || (position == DropPosition.Inside && target.CanContainChildren))
        {
            return PlanInto(sources, target, null, null);
        }

        var folderAnchor = FindAnchor(sources, parent, target, position, isRequest: false);
        var requestAnchor = FindAnchor(sources, parent, target, position, isRequest: true);
        return PlanInto(sources, parent, folderAnchor, requestAnchor);
    }

    private static DropPlan? PlanInto(
        IReadOnlyList<TreeNodeViewModel> sources,
        TreeNodeViewModel container,
        TreeNodeViewModel? folderAnchor,
        TreeNodeViewModel? requestAnchor)
    {
        var keepsOrder = sources.All(source => ReferenceEquals(source.Parent, container))
            && KeepsOrder(sources, container, folderAnchor, isRequest: false)
            && KeepsOrder(sources, container, requestAnchor, isRequest: true);
        if (keepsOrder)
        {
            return null;
        }

        return new DropPlan(container.DropFolderId, folderAnchor?.Id, requestAnchor?.Id, container.Id);
    }

    // The sibling that the dragged nodes of one kind go in front of; null puts them last. It is never a dragged node.
    // Beside a node of the other kind, requests go in front of the requests and folders behind the folders.
    private static TreeNodeViewModel? FindAnchor(
        IReadOnlyList<TreeNodeViewModel> sources,
        TreeNodeViewModel parent,
        TreeNodeViewModel target,
        DropPosition position,
        bool isRequest)
    {
        if (!sources.Any(source => source.IsRequest == isRequest))
        {
            return null;
        }

        var siblings = SiblingsOfKind(parent, isRequest);
        var start = 0;
        if (target.IsRequest == isRequest)
        {
            start = siblings.IndexOf(target) + (position == DropPosition.Before ? 0 : 1);
        }
        else if (!isRequest)
        {
            return null;
        }

        return siblings.Skip(start).FirstOrDefault(sibling => !sources.Contains(sibling));
    }

    // Whether moving the dragged nodes of one kind in front of the anchor gives the order the container has now.
    private static bool KeepsOrder(
        IReadOnlyList<TreeNodeViewModel> sources,
        TreeNodeViewModel container,
        TreeNodeViewModel? anchor,
        bool isRequest)
    {
        var siblings = SiblingsOfKind(container, isRequest);
        var moved = siblings.Where(sibling => sources.Contains(sibling)).ToList();
        var result = siblings.Except(moved).ToList();
        var insertAt = anchor is null ? result.Count : result.IndexOf(anchor);
        result.InsertRange(insertAt, moved);
        return result.SequenceEqual(siblings);
    }

    private static List<TreeNodeViewModel> SiblingsOfKind(TreeNodeViewModel parent, bool isRequest)
    {
        return parent.Children.Where(child => child.IsRequest == isRequest).ToList();
    }
}
