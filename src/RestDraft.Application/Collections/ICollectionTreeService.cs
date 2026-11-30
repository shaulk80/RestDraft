using RestDraft.Domain.Results;

namespace RestDraft.Application.Collections;

// Changes that work on several folders and requests of one parent at once. Each is saved once, or not at all.
public interface ICollectionTreeService
{
    Task<Result> MoveAsync(NodeMove move, CancellationToken cancellationToken);

    Task<Result> DeleteAsync(IReadOnlyList<Guid> nodeIds, CancellationToken cancellationToken);
}
