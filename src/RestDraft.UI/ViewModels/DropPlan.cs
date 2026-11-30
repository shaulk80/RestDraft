namespace RestDraft.UI.ViewModels;

// What a drop asks of the tree: the folder that receives the nodes, the sibling the folders go in front of and the one
// the requests go in front of (null appends), and the node whose row is opened so the moved nodes are in view.
public sealed record DropPlan(Guid TargetFolderId, Guid? BeforeFolderId, Guid? BeforeRequestId, Guid ExpandId);
