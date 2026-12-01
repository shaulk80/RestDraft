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

        var found = SiblingNodes.Find(collections, move.NodeIds, "The item to move");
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
        if (nodes.Holds(move.TargetFolderId))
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
        var validation = nodes.ValidateNamesIn(targetFolder);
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
        var found = SiblingNodes.Find(collections, nodeIds, "The item to delete");
        return found.IsSuccess
            ? Success(Remove(collections, found.Value!, nodeIds))
            : Failure(found.Error!);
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
