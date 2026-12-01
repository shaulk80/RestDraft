using RestDraft.UI.ViewModels;

namespace RestDraft.UI.Tests.ViewModels;

// Names the folders of a dialog's folder tree by their paths.
internal static class PickerPaths
{
    // Every folder of the tree, each before those it holds.
    public static IEnumerable<PickerPath> Of(IEnumerable<FolderPickerNodeViewModel> roots)
    {
        return roots.SelectMany(root => From(root, root.Name));
    }

    public static FolderPickerNodeViewModel Node(IEnumerable<FolderPickerNodeViewModel> roots, string path)
    {
        return Of(roots).Single(found => found.Path == path).Node;
    }

    private static IEnumerable<PickerPath> From(FolderPickerNodeViewModel node, string path)
    {
        return node.Children
            .SelectMany(child => From(child, $"{path}/{child.Name}"))
            .Prepend(new PickerPath(node, path));
    }
}
