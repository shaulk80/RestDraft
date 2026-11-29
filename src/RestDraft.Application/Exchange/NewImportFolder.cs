namespace RestDraft.Application.Exchange;

// A folder that the import creates in the root of the collection.
public sealed record NewImportFolder(string Name) : ImportFolder;
