using RestDraft.Domain.Collections;
using RestDraft.Domain.Results;

namespace RestDraft.Application.Collections;

// Folders and requests of one parent folder, in the order that folder holds them, and the collection it is in. These
// are what can be moved or deleted together.
public sealed record SiblingNodes(
    Collection Collection,
    Folder Parent,
    IReadOnlyList<Folder> Folders,
    IReadOnlyList<RequestDefinition> Requests)
{
    // The folders and requests with these ids. They must exist, be listed once each and share one parent.
    public static Result<SiblingNodes> Find(
        IReadOnlyList<Collection> collections,
        IReadOnlyList<Guid> nodeIds,
        string missingDescription)
    {
        if (nodeIds.Count == 0)
        {
            return Result<SiblingNodes>.Failure(ResultErrors.Validation("No items were selected."));
        }

        var wanted = nodeIds.ToHashSet();
        if (wanted.Count != nodeIds.Count)
        {
            return Result<SiblingNodes>.Failure(ResultErrors.Validation("An item was listed more than once."));
        }

        if (collections.Any(collection => wanted.Contains(collection.Root.Id)))
        {
            return Result<SiblingNodes>.Failure(ResultErrors.Validation("The collection root cannot be moved or deleted."));
        }

        var collection = collections.FirstOrDefault(candidate => FindParent(candidate, nodeIds[0]) is not null);
        if (collection is null)
        {
            return Result<SiblingNodes>.Failure(ResultErrors.NotFound(missingDescription));
        }

        var parent = FindParent(collection, nodeIds[0])!;
        var folders = parent.Folders.Where(folder => wanted.Contains(folder.Id)).ToList();
        var requests = parent.Requests.Where(request => wanted.Contains(request.Id)).ToList();
        if (folders.Count + requests.Count == wanted.Count)
        {
            return Result<SiblingNodes>.Success(new SiblingNodes(collection, parent, folders, requests));
        }

        var allExist = nodeIds.All(id => collections.Any(candidate => FindParent(candidate, id) is not null));
        return Result<SiblingNodes>.Failure(allExist
            ? ResultErrors.Validation("Only items in the same folder can be moved or deleted together.")
            : ResultErrors.NotFound(missingDescription));
    }

    // Whether the folder is one of these folders or lies inside one.
    public bool Holds(Guid folderId)
    {
        return Folders.Any(folder => FolderTree.FindFolder(folder, folderId) is not null);
    }

    // Whether another folder can take all of these without using one name twice. The error names those it cannot take.
    public Result ValidateNamesIn(Folder target)
    {
        var names = Folders.Select(folder => folder.Name).Concat(Requests.Select(request => request.Name)).ToList();
        return ChildNameRules.ValidateNewChildren(names, target);
    }

    // The folder that holds the folder or request with this id.
    private static Folder? FindParent(Collection collection, Guid nodeId)
    {
        return FolderTree.FindFolderParent(collection.Root, nodeId) ?? FolderTree.FindRequestParent(collection.Root, nodeId);
    }
}
