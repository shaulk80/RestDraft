using RestDraft.Application.Collections;
using RestDraft.Domain.Results;
using RestDraft.UI.ViewModels;
using RestDraft.UI.Views;

namespace RestDraft.UI.Services;

public sealed class MoveDestinationPicker : IMoveDestinationPicker
{
    private readonly ICollectionService _collections;

    public MoveDestinationPicker(ICollectionService collections)
    {
        _collections = collections;
    }

    // The folders come from the stored collections, so a filter on the tree does not shorten the list.
    public async Task<Result<Guid?>> PickAsync(IReadOnlyList<Guid> nodeIds, CancellationToken cancellationToken)
    {
        var listed = await _collections.ListAsync(cancellationToken);
        if (!listed.IsSuccess)
        {
            return Result<Guid?>.Failure(listed.Error!);
        }

        var moved = SiblingNodes.Find(listed.Value!, nodeIds, "The item to move");
        if (!moved.IsSuccess)
        {
            return Result<Guid?>.Failure(moved.Error!);
        }

        if (MainWindowLocator.Find() is not { } owner)
        {
            return Result<Guid?>.Failure(new Error(ErrorCategory.Unexpected, "The move dialog has no window to attach to."));
        }

        var window = new MoveDestinationWindow
        {
            DataContext = new MoveDestinationViewModel(moved.Value!, listed.Value!),
        };
        var folderId = await window.ShowDialog<Guid?>(owner);
        return Result<Guid?>.Success(folderId);
    }
}
