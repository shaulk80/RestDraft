namespace RestDraft.Application.Exchange;

// A folder that the collection has, at any depth.
public sealed record ExistingImportFolder(Guid FolderId) : ImportFolder;
