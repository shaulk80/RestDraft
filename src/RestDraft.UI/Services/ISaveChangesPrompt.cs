namespace RestDraft.UI.Services;

public interface ISaveChangesPrompt
{
    // Closing the dialog, or having no window to attach to, gives Cancel.
    Task<SaveChangesChoice> AskAsync(string requestName, CancellationToken cancellationToken);

    // The same question for closing all tabs at once, with the names of the tabs that have unsaved changes.
    Task<SaveChangesChoice> AskAsync(IReadOnlyList<string> requestNames, CancellationToken cancellationToken);
}
