using NUnit.Framework;
using RestDraft.Application.Exchange;
using RestDraft.Domain.Auth;
using RestDraft.Domain.Collections;

namespace RestDraft.Application.Tests.Exchange;

[TestFixture]
public class ExchangeDocumentTests
{
    [TestCase("https://api.example.com/v1")]
    [TestCase("  https://api.example.com/v1/  ")]
    public void TheBaseUrlGoesInFrontOfEveryRequestUrl(string baseUrl)
    {
        var nested = new RequestDefinition { Id = Guid.NewGuid(), Name = "Nested", Url = "/a/{{id}}" };
        var loose = new RequestDefinition { Id = Guid.NewGuid(), Name = "Loose", Url = "/" };
        var folder = new Folder(Guid.NewGuid(), "F", [], [nested]);
        var collection = new Collection(Guid.NewGuid(), "C", new Folder(Guid.NewGuid(), string.Empty, [folder], [loose]));
        var document = new ExchangeDocument(collection, [new ImportWarning("w")], "/v1");

        var addressed = document.WithBaseUrl(baseUrl);

        var root = addressed.Collection.Root;
        Assert.That(root.Folders.Single().Requests.Single(), Is.EqualTo(nested with { Url = "https://api.example.com/v1/a/{{id}}" }));
        Assert.That(root.Requests.Single().Url, Is.EqualTo("https://api.example.com/v1/"));
        Assert.That(addressed.Collection.Id, Is.EqualTo(collection.Id));
        Assert.That(addressed.BaseUrl, Is.Null);
        Assert.That(addressed.Warnings, Is.SameAs(document.Warnings));
    }

    [TestCase(false, false)]
    [TestCase(true, true)]
    public void ADocumentHasAuthenticationWhenAnyRequestHasIt(bool isNestedRequestSecured, bool expected)
    {
        AuthDefinition auth = isNestedRequestSecured ? new BearerAuth("{{token}}") : new NoAuth();
        var nested = new RequestDefinition { Id = Guid.NewGuid(), Name = "Nested", Auth = auth };
        var folder = new Folder(Guid.NewGuid(), "F", [], [nested]);
        var collection = new Collection(Guid.NewGuid(), "C", new Folder(Guid.NewGuid(), string.Empty, [folder], []));

        var document = new ExchangeDocument(collection, []);

        Assert.That(document.HasAuthentication, Is.EqualTo(expected));
    }

    [TestCase(true, 2)]
    [TestCase(false, 1)]
    public void TheWarningsAboutAuthenticationHoldOnlyWhenItIsAdded(bool includesAuthentication, int expected)
    {
        var collection = new Collection(Guid.NewGuid(), "C", new Folder(Guid.NewGuid(), string.Empty, [], []));
        var document = new ExchangeDocument(
            collection,
            [new ImportWarning("Left out."), new ImportWarning("Set as a token.", IsAboutAuthentication: true)]);

        var warnings = document.WarningsFor(includesAuthentication);

        Assert.That(warnings, Has.Count.EqualTo(expected));
        Assert.That(warnings.Select(warning => warning.Message), Does.Contain("Left out."));
    }
}
