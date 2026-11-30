using RestDraft.UI.ViewModels;

namespace RestDraft.UI.Behaviors;

// What a drag in the collections tree carries: the nodes to move, in tree order, and the node whose row was pressed.
public sealed record DraggedNodes(TreeNodeViewModel Pressed, IReadOnlyList<TreeNodeViewModel> Nodes);
