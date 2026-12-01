using RestDraft.Domain.Results;

namespace RestDraft.UI.Services;

public interface IMoveDestinationPicker
{
    // The folder the user chose for these folders and requests of one parent. Success with a null value means the user
    // cancelled.
    Task<Result<Guid?>> PickAsync(IReadOnlyList<Guid> nodeIds, CancellationToken cancellationToken);
}
