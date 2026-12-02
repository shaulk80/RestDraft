using RestDraft.UI.ViewModels;
using RestDraft.UI.Views;

namespace RestDraft.UI.Services;

public sealed class SaveChangesPrompt : ISaveChangesPrompt
{
    public Task<SaveChangesChoice> AskAsync(string requestName, CancellationToken cancellationToken)
    {
        return ShowAsync(new SaveChangesViewModel(requestName));
    }

    public Task<SaveChangesChoice> AskAsync(IReadOnlyList<string> requestNames, CancellationToken cancellationToken)
    {
        return ShowAsync(new SaveChangesViewModel(requestNames));
    }

    private static async Task<SaveChangesChoice> ShowAsync(SaveChangesViewModel viewModel)
    {
        if (MainWindowLocator.Find() is not { } owner)
        {
            return SaveChangesChoice.Cancel;
        }

        var window = new SaveChangesWindow { DataContext = viewModel };
        return await window.ShowDialog<SaveChangesChoice>(owner);
    }
}
