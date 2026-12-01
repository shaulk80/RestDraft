using RestDraft.Application.Collections;
using RestDraft.Domain.Collections;

namespace RestDraft.UI.ViewModels;

// Builds the tree of collections and folders that a dialog offers to choose a folder from. Requests are not part of it.
public static class FolderPickerNodes
{
    // For items that are to be moved, their folders and what those hold are left out, and the folder the items are in
    // is marked as the current one.
    public static IReadOnlyList<FolderPickerNodeViewModel> From(IReadOnlyList<Collection> collections, SiblingNodes? moved = null)
    {
        return collections.Select(collection => Build(collection.Root, collection.Name, collection.Id, moved)).ToList();
    }

    private static FolderPickerNodeViewModel Build(Folder folder, string name, Guid? collectionId, SiblingNodes? moved)
    {
        var children = folder.Folders
            .Where(child => moved?.Holds(child.Id) != true)
            .Select(child => Build(child, child.Name, null, moved))
            .ToList();
        return new FolderPickerNodeViewModel(folder, name, collectionId, folder.Id == moved?.Parent.Id, children);
    }
}
