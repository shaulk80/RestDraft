using Avalonia.Controls;
using RestDraft.Application.Collections;
using RestDraft.Domain.Results;
using RestDraft.UI.ViewModels;
using RestDraft.UI.Views;

namespace RestDraft.UI.Services;

public sealed class SaveDestinationPicker : IDestinationPicker
{
    private readonly ICollectionService _collections;

    public SaveDestinationPicker(ICollectionService collections)
    {
        _collections = collections;
    }

    public async Task<Result<SaveDestination?>> PickAsync(string suggestedName, CancellationToken cancellationToken)
    {
        var listed = await _collections.ListAsync(cancellationToken);
        if (!listed.IsSuccess)
        {
            return Result<SaveDestination?>.Failure(listed.Error!);
        }

        if (listed.Value!.Count == 0)
        {
            return Result<SaveDestination?>.Failure(ResultErrors.Validation("Create a collection first, then save into it."));
        }

        if (MainWindowLocator.Find() is not { } owner)
        {
            return Result<SaveDestination?>.Failure(new Error(ErrorCategory.Unexpected, "The save dialog has no window to attach to."));
        }

        var window = new SaveDestinationWindow
        {
            DataContext = new SaveDestinationViewModel(suggestedName, listed.Value!),
        };
        var destination = await window.ShowDialog<SaveDestination?>(owner);
        return Result<SaveDestination?>.Success(destination);
    }
}
