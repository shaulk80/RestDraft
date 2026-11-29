using RestDraft.Domain.Collections;

namespace RestDraft.UI.ViewModels;

public static class FolderChoices
{
    public static IReadOnlyList<FolderChoice> From(IReadOnlyList<Collection> collections)
    {
        return collections.SelectMany(FromCollection).ToList();
    }

    // The tree node of a collection root is the collection itself, so a root folder expands its collection.
    private static IEnumerable<FolderChoice> FromCollection(Collection collection)
    {
        var root = new FolderChoice(collection.Root.Id, collection.Id, collection.Name, collection.Root);
        var below = FolderTree.PathsBelow(collection.Root, collection.Name)
            .Select(found => new FolderChoice(found.Folder.Id, found.Folder.Id, found.Path, found.Folder));
        return [root, .. below];
    }
}
