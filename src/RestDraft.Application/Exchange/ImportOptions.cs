namespace RestDraft.Application.Exchange;

// What the user chose for an import: where it goes, which items of the document are taken, whether requests that exist
// already are replaced, and whether the requests get the authentication that the document gives them. Without it, new
// requests have none and replaced requests keep their own.
public sealed record ImportOptions(
    ImportTarget Target,
    IReadOnlySet<Guid> TickedIds,
    bool Overwrite = false,
    bool IncludeAuthentication = true);
