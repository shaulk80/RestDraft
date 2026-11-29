using RestDraft.Domain.Collections;

namespace RestDraft.Application.Exchange;

// The place that an import goes to: a collection and the folder that takes the content, which may not be in it yet.
// NodeId is its node in the tree of collections, and Path is how it is named to the user.
internal sealed record ImportDestination(Collection Collection, Folder Folder, Guid NodeId, string Path)
{
    // The collection with the merged content in the place of the folder. A folder that the collection does not have is
    // added to its root, unless the import put nothing in it.
    public Collection WithContent(Folder content)
    {
        var root = Collection.Root;
        if (FolderTree.FindFolder(root, Folder.Id) is not null)
        {
            return Collection with { Root = FolderTree.ReplaceFolder(root, Folder.Id, _ => content) };
        }

        return TreeCounts.Of(content).IsEmpty
            ? Collection
            : Collection with { Root = root with { Folders = [.. root.Folders, content] } };
    }
}
