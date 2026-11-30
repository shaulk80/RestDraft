using FakeItEasy;
using NUnit.Framework;
using RestDraft.Application.Abstractions;
using RestDraft.Application.Collections;
using RestDraft.Application.Workspaces;
using RestDraft.Domain.Collections;
using RestDraft.Domain.Results;

namespace RestDraft.Application.Tests.Collections;

// Collection "Shop": the folder "Source" holds the folders A, B and C and the requests r1, r2 and r3. Folder A holds the
// folder Inner. The folder "Target" holds the folder T and the request t. Collection "Ops" is empty.
// Tests name nodes in a list such as "r1,B".
[TestFixture]
public class CollectionTreeServiceTests
{
    private const string Unknown = "unknown";

    private readonly Dictionary<string, Guid> _ids = [];

    private CollectionStore _store = null!;
    private ICollectionRepository _repository = null!;
    private Workspace<Collection> _workspace = null!;
    private CollectionTreeService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _ids.Clear();
        var inner = Folder("Inner");
        var a = Folder("A", [inner]);
        var source = Folder("Source", [a, Folder("B"), Folder("C")], [Request("r1"), Request("r2"), Request("r3")]);
        var target = Folder("Target", [Folder("T")], [Request("t")]);
        var shop = Folder("ShopRoot", [source, target]);
        var ops = Folder("OpsRoot");
        _ids[Unknown] = Guid.NewGuid();
        _store = new CollectionStore([Fixtures.Collection("Shop", shop), Fixtures.Collection("Ops", ops)]);
        _repository = CollectionRepositoryFake.Create(_store);
        _workspace = new Workspace<Collection>(_repository.LoadAsync, _repository.SaveAsync);
        _service = new CollectionTreeService(_workspace);
    }

    [TearDown]
    public void TearDown()
    {
        _workspace.Dispose();
    }

    // The moved items keep the order their folder holds them in, whatever order they are listed in.
    [TestCase("r1", "Target", null, null, "T", "t,r1")]
    [TestCase("r3,r1", "Target", null, null, "T", "t,r1,r3")]
    [TestCase("C,A", "Target", null, null, "T,A,C", "t")]
    [TestCase("r3,B,r1", "Target", null, null, "T,B", "t,r1,r3")]
    [TestCase("r1,A", "Target", "T", "t", "A,T", "r1,t")]
    [TestCase("B,C,r2", "Target", "T", null, "B,C,T", "t,r2")]
    [TestCase("r1,r2", "OpsRoot", null, null, "", "r1,r2")]
    [TestCase("B,r3", "OpsRoot", null, null, "B", "r3")]
    [TestCase("r3,r1", "Source", null, "r2", "A,B,C", "r1,r3,r2")]
    [TestCase("A,C", "Source", null, null, "B,A,C", "r1,r2,r3")]
    [TestCase("C,r3", "Source", "A", "r1", "C,A,B", "r3,r1,r2")]
    public async Task MovePutsEachKindInFrontOfItsAnchor(
        string nodes,
        string target,
        string? beforeFolder,
        string? beforeRequest,
        string folders,
        string requests)
    {
        var move = new NodeMove(Ids(nodes), _ids[target], IdOrNull(beforeFolder), IdOrNull(beforeRequest));

        var result = await _service.MoveAsync(move, CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True, result.Error?.Message);
        Assert.That(FolderNames(target), Is.EqualTo(Names(folders)));
        Assert.That(RequestNames(target), Is.EqualTo(Names(requests)));
        AssertSaved();
    }

    [Test]
    public async Task MoveTakesTheItemsOutOfTheirFolder()
    {
        var result = await _service.MoveAsync(new NodeMove(Ids("A,r2"), _ids["OpsRoot"]), CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(FolderNames("Source"), Is.EqualTo(Names("B,C")));
        Assert.That(RequestNames("Source"), Is.EqualTo(Names("r1,r3")));
        Assert.That(FolderNames("A"), Is.EqualTo(Names("Inner")), "a moved folder keeps what it holds");
    }

    [TestCase("Delete A and r2", "A,r2", "B,C", "r1,r3")]
    [TestCase("Delete one request", "r1", "A,B,C", "r2,r3")]
    [TestCase("Delete everything", "A,B,C,r1,r2,r3", "", "")]
    public async Task DeleteRemovesFoldersAndRequests(string name, string nodes, string folders, string requests)
    {
        var result = await _service.DeleteAsync(Ids(nodes), CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True, name);
        Assert.That(FolderNames("Source"), Is.EqualTo(Names(folders)));
        Assert.That(RequestNames("Source"), Is.EqualTo(Names(requests)));
        Assert.That(FolderNames("Target"), Is.EqualTo(Names("T")));
        AssertSaved();
    }

    [TestCase("", ErrorCategory.Validation)]
    [TestCase("r1,r1", ErrorCategory.Validation)]
    [TestCase(Unknown, ErrorCategory.NotFound)]
    [TestCase("r1,unknown", ErrorCategory.NotFound)]
    [TestCase("unknown,r1", ErrorCategory.NotFound)]
    [TestCase("ShopRoot", ErrorCategory.Validation)]
    [TestCase("A,ShopRoot", ErrorCategory.Validation)]
    [TestCase("r1,t", ErrorCategory.Validation)]
    [TestCase("A,Target", ErrorCategory.Validation)]
    [TestCase("A,Inner", ErrorCategory.Validation)]
    public async Task ItemsThatCannotBeHandledTogetherAreRefusedByMoveAndDelete(string nodes, ErrorCategory category)
    {
        var moved = await _service.MoveAsync(new NodeMove(Ids(nodes), _ids["OpsRoot"]), CancellationToken.None);
        var deleted = await _service.DeleteAsync(Ids(nodes), CancellationToken.None);

        Assert.That(moved.Error?.Category, Is.EqualTo(category));
        Assert.That(deleted.Error?.Category, Is.EqualTo(category));
        AssertNothingSaved();
    }

    [TestCase("A", "A", null, null)]
    [TestCase("A", "Inner", null, null)]
    [TestCase("r1,A", "Inner", null, null)]
    [TestCase("r1,r2", "Source", null, "r2")]
    [TestCase("A,B", "Source", "A", null)]
    public async Task MoveIntoOrInFrontOfAMovedItemIsRefused(string nodes, string target, string? beforeFolder, string? beforeRequest)
    {
        var move = new NodeMove(Ids(nodes), _ids[target], IdOrNull(beforeFolder), IdOrNull(beforeRequest));

        var result = await _service.MoveAsync(move, CancellationToken.None);

        Assert.That(result.Error?.Category, Is.EqualTo(ErrorCategory.Validation));
        AssertNothingSaved();
    }

    [TestCase("B", "'B'")]
    [TestCase("r1,B,r2", "'B' and 'r1'")]
    public async Task MoveWithNamesTheTargetUsesIsRefusedAsAWholeAndNamesThem(string nodes, string named)
    {
        var target = Folder("Taken", [], [Request("R1"), Request("b")]);
        var shop = _store.Collections[0];
        _store.Collections = [shop with { Root = FolderTree.InsertFolder(shop.Root, shop.Root.Id, target, null) }];

        var result = await _service.MoveAsync(new NodeMove(Ids(nodes), target.Id), CancellationToken.None);

        Assert.That(result.Error?.Category, Is.EqualTo(ErrorCategory.Validation));
        Assert.That(result.Error?.Message, Does.Contain(named));
        Assert.That(result.Error?.Message, Does.Not.Contain("'r2'"));
        AssertNothingSaved();
    }

    [Test]
    public async Task MoveToMissingTargetReturnsNotFound()
    {
        var result = await _service.MoveAsync(new NodeMove(Ids("r1"), _ids[Unknown]), CancellationToken.None);

        Assert.That(result.Error?.Category, Is.EqualTo(ErrorCategory.NotFound));
        AssertNothingSaved();
    }

    private static string[] Names(string list)
    {
        return list.Split(',', StringSplitOptions.RemoveEmptyEntries);
    }

    private List<Guid> Ids(string nodes)
    {
        return Names(nodes).Select(name => _ids[name]).ToList();
    }

    private Guid? IdOrNull(string? name)
    {
        return name is null ? null : _ids[name];
    }

    private Folder StoredFolder(string name)
    {
        return _store.Collections
            .Select(collection => FolderTree.FindFolder(collection.Root, _ids[name]))
            .First(folder => folder is not null)!;
    }

    private IEnumerable<string> FolderNames(string folder)
    {
        return StoredFolder(folder).Folders.Select(child => child.Name);
    }

    private IEnumerable<string> RequestNames(string folder)
    {
        return StoredFolder(folder).Requests.Select(request => request.Name);
    }

    private void AssertSaved()
    {
        A.CallTo(() => _repository.SaveAsync(A<IReadOnlyList<Collection>>._, A<CancellationToken>._)).MustHaveHappenedOnceExactly();
    }

    private void AssertNothingSaved()
    {
        A.CallTo(() => _repository.SaveAsync(A<IReadOnlyList<Collection>>._, A<CancellationToken>._)).MustNotHaveHappened();
    }

    private Folder Folder(string name, IReadOnlyList<Folder>? folders = null, IReadOnlyList<RequestDefinition>? requests = null)
    {
        var folder = Fixtures.Folder(name, folders, requests);
        _ids[name] = folder.Id;
        return folder;
    }

    private RequestDefinition Request(string name)
    {
        var request = Fixtures.Request(name);
        _ids[name] = request.Id;
        return request;
    }
}
