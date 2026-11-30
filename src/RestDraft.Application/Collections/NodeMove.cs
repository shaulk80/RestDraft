namespace RestDraft.Application.Collections;

// Moves folders and requests of one parent into a folder. The moved folders go in front of one of its folders and the
// moved requests in front of one of its requests; without that sibling they go to the end of their kind.
public sealed record NodeMove(
    IReadOnlyList<Guid> NodeIds,
    Guid TargetFolderId,
    Guid? BeforeFolderId = null,
    Guid? BeforeRequestId = null);
