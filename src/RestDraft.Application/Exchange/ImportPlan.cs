using RestDraft.Domain.Collections;

namespace RestDraft.Application.Exchange;

// What an import does. The preview shows it and the import applies it, so both are the same. TargetNodeId and TargetName
// name the collection or folder that the content goes into.
public sealed record ImportPlan(
    IReadOnlyList<Collection> Collections,
    Guid TargetNodeId,
    string TargetName,
    PlanNode Tree,
    ImportCounts Counts,
    IReadOnlyList<Guid> OverwrittenRequestIds);
