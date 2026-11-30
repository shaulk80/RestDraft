using RestDraft.Domain.Collections;

namespace RestDraft.Application.Collections;

// Folders and requests of one parent folder, in the order that folder holds them, and the collection it is in.
internal sealed record SiblingNodes(
    Collection Collection,
    Folder Parent,
    IReadOnlyList<Folder> Folders,
    IReadOnlyList<RequestDefinition> Requests)
{
    public IEnumerable<string> Names => Folders.Select(folder => folder.Name).Concat(Requests.Select(request => request.Name));
}
