using RestDraft.Application.Collections;
using RestDraft.Domain.Collections;
using RestDraft.Domain.Results;

namespace RestDraft.Application.Exchange;

// Finds the place that an import target names, or describes it when the import is to create it. Nothing is changed. What is
// new takes an id of the source, so planning twice gives the same ids.
internal static class ImportDestinationResolver
{
    public static Result<ImportDestination> Resolve(IReadOnlyList<Collection> existing, Collection source, ImportTarget target)
    {
        if (target.ExistingCollectionId is not { } id)
        {
            return NewCollection(source, target.NewCollectionName);
        }

        var collection = CollectionSet.Find(existing, id);
        if (collection is null)
        {
            return Result<ImportDestination>.Failure(ResultErrors.NotFound("The target collection"));
        }

        return target.Folder switch
        {
            ExistingImportFolder chosen => ExistingFolder(collection, chosen.FolderId),
            NewImportFolder chosen => NewFolder(collection, source, chosen.Name),
            _ => Result<ImportDestination>.Success(Root(collection)),
        };
    }

    private static Result<ImportDestination> NewCollection(Collection source, string name)
    {
        var validated = ChildNameRules.ValidateName(name);
        if (!validated.IsSuccess)
        {
            return Result<ImportDestination>.Failure(validated.Error!);
        }

        var created = new Collection(source.Id, name.Trim(), source.Root with { Folders = [], Requests = [] });
        return Result<ImportDestination>.Success(Root(created));
    }

    private static ImportDestination Root(Collection collection)
    {
        return new ImportDestination(collection, collection.Root, collection.Id, collection.Name);
    }

    private static Result<ImportDestination> ExistingFolder(Collection collection, Guid folderId)
    {
        var found = FolderTree.PathsBelow(collection.Root, collection.Name)
            .FirstOrDefault(candidate => candidate.Folder.Id == folderId);
        return found is null
            ? Result<ImportDestination>.Failure(ResultErrors.NotFound("The target folder"))
            : Result<ImportDestination>.Success(new ImportDestination(collection, found.Folder, folderId, found.Path));
    }

    private static Result<ImportDestination> NewFolder(Collection collection, Collection source, string name)
    {
        var validated = ChildNameRules.ValidateChildName(name, collection.Root, null);
        if (!validated.IsSuccess)
        {
            return Result<ImportDestination>.Failure(validated.Error!);
        }

        var folder = new Folder(source.Root.Id, name.Trim(), [], []);
        var path = FolderTree.JoinPath(collection.Name, folder.Name);
        return Result<ImportDestination>.Success(new ImportDestination(collection, folder, folder.Id, path));
    }
}
