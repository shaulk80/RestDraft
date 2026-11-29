namespace RestDraft.Application.Exchange;

// What the user chose for an import: where it goes, which items of the document are taken, and whether requests that
// exist already are replaced.
public sealed record ImportOptions(ImportTarget Target, IReadOnlySet<Guid> TickedIds, bool Overwrite = false);
