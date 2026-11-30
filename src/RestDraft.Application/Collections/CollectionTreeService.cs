using RestDraft.Application.Workspaces;
using RestDraft.Domain.Collections;
using RestDraft.Domain.Results;

namespace RestDraft.Application.Collections;

public sealed class CollectionTreeService : ICollectionTreeService
{
    private readonly Workspace<Collection> _workspace;

    public CollectionTreeService(Workspace<Collection> workspace)
    {
        _workspace = workspace;
    }

    public Task<Result> MoveAsync(NodeMove move, CancellationToken cancellationToken)
    {
        return _workspace.UpdateAsync(collections => Move(collections, move), cancellationToken);
    }

    public Task<Result> DeleteAsync(IReadOnlyList<Guid> nodeIds, CancellationToken cancellationToken)
    {
        return _workspace.UpdateAsync(collections => Delete(collections, nodeIds), cancellationToken);
    }

    private static Result<IReadOnlyList<Collection>> Move(IReadOnlyList<Collection> collections, NodeMove move)
    {
        if (CollectionSet.FindByFolder(collections, move.TargetFolderId) is null)
        {
            return Failure(ResultErrors.NotFound("The target folder"));
        }

        var found = FindSiblings(collections, move.NodeIds, "The item to move");
        if (!found.IsSuccess)
        {
            return Failure(found.Error!);
        }

        var nodes = found.Value!;
        var validation = ValidateMove(nodes, move);
        if (!validation.IsSuccess)
        {
            return Failure(validation.Error!);
        }

        return MoveValidated(collections, nodes, move);
    }

    private static Result ValidateMove(SiblingNodes nodes, NodeMove move)
    {
        if (nodes.Folders.Any(folder => FolderTree.FindFolder(folder, move.TargetFolderId) is not null))
        {
            return Result.Failure(ResultErrors.Validation("A folder cannot be moved into itself."));
        }

        if (move.NodeIds.Any(id => id == move.BeforeFolderId || id == move.BeforeRequestId))
        {
            return Result.Failure(ResultErrors.Validation("An item cannot be placed in front of itself."));
        }

        return Result.Success();
    }

    // The nodes are taken out first, so that a move within one folder does not clash with the moved nodes themselves.
    private static Result<IReadOnlyList<Collection>> MoveValidated(
        IReadOnlyList<Collection> collections,
        SiblingNodes nodes,
        NodeMove move)
    {
        var detached = Remove(collections, nodes, move.NodeIds);
        var target = CollectionSet.FindByFolder(detached, move.TargetFolderId)!;
        var targetFolder = FolderTree.FindFolder(target.Root, move.TargetFolderId)!;
        var validation = ChildNameRules.ValidateNewChildren(nodes.Names.ToList(), targetFolder);
        if (!validation.IsSuccess)
        {
            return Failure(validation.Error!);
        }

        return Success(CollectionSet.Replace(detached, target.Id, current => current with
        {
            Root = Insert(current.Root, nodes, move),
        }));
    }

    private static Folder Insert(Folder root, SiblingNodes nodes, NodeMove move)
    {
        var withFolders = FolderTree.InsertFolders(root, move.TargetFolderId, nodes.Folders, move.BeforeFolderId);
        return FolderTree.InsertRequests(withFolders, move.TargetFolderId, nodes.Requests, move.BeforeRequestId);
    }

    private static Result<IReadOnlyList<Collection>> Delete(IReadOnlyList<Collection> collections, IReadOnlyList<Guid> nodeIds)
    {
        var found = FindSiblings(collections, nodeIds, "The item to delete");
        return found.IsSuccess
            ? Success(Remove(collections, found.Value!, nodeIds))
            : Failure(found.Error!);
    }

    // The folders and requests with these ids. They must exist, be listed once each and share one parent.
    private static Result<SiblingNodes> FindSiblings(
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

    // The folder that holds the folder or request with this id.
    private static Folder? FindParent(Collection collection, Guid nodeId)
    {
        return FolderTree.FindFolderParent(collection.Root, nodeId) ?? FolderTree.FindRequestParent(collection.Root, nodeId);
    }

    private static List<Collection> Remove(IReadOnlyList<Collection> collections, SiblingNodes nodes, IReadOnlyList<Guid> nodeIds)
    {
        return CollectionSet.Replace(collections, nodes.Collection.Id, current => current with
        {
            Root = FolderTree.RemoveChildren(current.Root, nodes.Parent.Id, nodeIds.ToHashSet()),
        });
    }

    private static Result<IReadOnlyList<Collection>> Success(IReadOnlyList<Collection> collections)
    {
        return Result<IReadOnlyList<Collection>>.Success(collections);
    }

    private static Result<IReadOnlyList<Collection>> Failure(Error error)
    {
        return Result<IReadOnlyList<Collection>>.Failure(error);
    }
}
