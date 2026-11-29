using RestDraft.Application.Collections;
using RestDraft.Domain.Auth;
using RestDraft.Domain.Collections;
using RestDraft.Domain.Results;

namespace RestDraft.Application.Exchange;

// Works out what an import does, without changing anything. It is pure, so the preview can ask again at every tick.
public static class ImportPlanner
{
    public static Result<ImportPlan> Plan(IReadOnlyList<Collection> existing, Collection source, ImportOptions options)
    {
        var resolved = ImportDestinationResolver.Resolve(existing, source, options.Target);
        if (!resolved.IsSuccess)
        {
            return Result<ImportPlan>.Failure(resolved.Error!);
        }

        var destination = resolved.Value!;
        var tally = new MergeTally();
        var merged = new FolderMerger(options, tally).Merge(destination.Folder, Content(source, options));
        var isNewCollection = options.Target.IsNewCollection;
        var tree = PlanTree.Build(source, isNewCollection ? null : destination.Folder);
        return Result<ImportPlan>.Success(new ImportPlan(
            Replace(existing, destination.WithContent(merged), isNewCollection),
            destination.NodeId,
            destination.Path,
            tree,
            tally.ToCounts(),
            tally.OverwrittenRequestIds));
    }

    // What the import brings along: the ticked part of the document, without authentication if that was chosen.
    private static Folder Content(Collection source, ImportOptions options)
    {
        var ticked = SelectionPruner.Prune(source, options.TickedIds).Root;
        return options.IncludeAuthentication
            ? ticked
            : FolderTree.MapRequests(ticked, request => request with { Auth = new NoAuth() });
    }

    private static List<Collection> Replace(IReadOnlyList<Collection> existing, Collection changed, bool isNew)
    {
        if (isNew)
        {
            return [.. existing, changed];
        }

        return CollectionSet.Replace(existing, changed.Id, _ => changed);
    }
}
