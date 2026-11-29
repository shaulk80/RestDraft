namespace RestDraft.Application.Exchange;

// What an import did. TargetNodeId and TargetName name the collection or folder that the content went into.
public sealed record ImportOutcome(
    Guid TargetNodeId,
    string TargetName,
    ImportCounts Counts,
    IReadOnlyList<Guid> OverwrittenRequestIds,
    int WarningCount);
