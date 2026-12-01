using Avalonia.Controls;
using RestDraft.UI.ViewModels;

namespace RestDraft.UI.Behaviors;

// Where a drop would put the dragged nodes, as the pointer says: before, inside or after the target. The row is the one
// under the pointer, or null on the empty part of the tree.
public sealed record DropSpot(TreeNodeViewModel Target, DropPosition Position, TreeViewItem? Row);
