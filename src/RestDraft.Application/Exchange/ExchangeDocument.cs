using RestDraft.Domain.Auth;
using RestDraft.Domain.Collections;

namespace RestDraft.Application.Exchange;

// What a file holds: one collection, and what was left out or changed while reading it. BaseUrl is null when the request
// URLs are complete. A format whose request URLs are only paths sets it to the server address that the file declares,
// which is empty when the file declares none.
public sealed record ExchangeDocument(Collection Collection, IReadOnlyList<ImportWarning> Warnings, string? BaseUrl = null)
{
    // Whether any request has authentication.
    public bool HasAuthentication => FolderTree.AllRequests(Collection.Root).Any(request => request.Auth is not NoAuth);

    // The same document with the address in front of every request URL. The ids stay, so ticked items stay ticked.
    public ExchangeDocument WithBaseUrl(string baseUrl)
    {
        var prefix = baseUrl.Trim().TrimEnd('/');
        var root = FolderTree.MapRequests(Collection.Root, request => request with { Url = prefix + request.Url });
        return this with { Collection = Collection with { Root = root }, BaseUrl = null };
    }

    // The warnings that hold for an import. Those about authentication say nothing when the import leaves it out.
    public IReadOnlyList<ImportWarning> WarningsFor(bool includesAuthentication)
    {
        return includesAuthentication
            ? Warnings
            : Warnings.Where(warning => !warning.IsAboutAuthentication).ToList();
    }
}
