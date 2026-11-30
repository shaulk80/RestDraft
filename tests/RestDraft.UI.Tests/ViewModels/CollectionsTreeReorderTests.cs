using FakeItEasy;
using NUnit.Framework;
using RestDraft.Application.Collections;
using RestDraft.Domain.Collections;
using RestDraft.Domain.Results;
using RestDraft.UI.ViewModels;

namespace RestDraft.UI.Tests.ViewModels;

[TestFixture]
public class CollectionsTreeReorderTests
{
    private static readonly string[] BothNested = ["N1", "N2"];

    private ReorderTree _tree = null!;
    private ICollectionTreeService _service = null!;
    private List<NodeMove> _moves = null!;

    [SetUp]
    public async Task SetUp()
    {
        _tree = await ReorderTree.CreateAsync();
        _service = _tree.Fixtures.Tree;
        _moves = [];
        A.CallTo(() => _service.MoveAsync(A<NodeMove>._, A<CancellationToken>._))
            .Invokes((NodeMove move, CancellationToken _) => _moves.Add(move))
            .Returns(Task.FromResult(Result.Success()));
    }

    [TestCase("F1", "F2", DropPosition.After, "F3", null)]
    [TestCase("F3", "F1", DropPosition.Before, "F1", null)]
    [TestCase("R1", "R3", DropPosition.After, null, null)]
    [TestCase("R3", "F2", DropPosition.Before, null, "R1")]
    [TestCase("F1,R3", "R1", DropPosition.Before, null, "R1")]
    public async Task DroppingBesideASiblingAsksForTheMatchingPlace(
        string sources,
        string target,
        DropPosition position,
        string? beforeFolder,
        string? beforeRequest)
    {
        var moved = _tree.Nodes(sources);

        await _tree.Sidebar.MoveAsync(moved, _tree.Node(target), position);

        var move = _moves.Single();
        Assert.That(move.NodeIds, Is.EqualTo(moved.Select(node => node.Id)));
        Assert.That(move.TargetFolderId, Is.EqualTo(_tree.RootFolderId));
        Assert.That(move.BeforeFolderId, Is.EqualTo(_tree.IdOrNull(beforeFolder)));
        Assert.That(move.BeforeRequestId, Is.EqualTo(_tree.IdOrNull(beforeRequest)));
    }

    [TestCase("F1", "F2", DropPosition.Before)]
    [TestCase("R2", "R1", DropPosition.After)]
    [TestCase("F3", "R3", DropPosition.After)]
    [TestCase("F1,F2", "F3", DropPosition.Before)]
    public async Task DroppingWhereTheNodeAlreadyIsDoesNothing(string sources, string target, DropPosition position)
    {
        await _tree.Sidebar.MoveAsync(_tree.Nodes(sources), _tree.Node(target), position);

        Assert.That(_moves, Is.Empty);
    }

    [TestCase("F3")]
    [TestCase("F2,F3")]
    public async Task MovedNodesAreSelectedAndTheirNewParentIsOpened(string sources)
    {
        var moved = _tree.Nodes(sources);

        await _tree.Sidebar.MoveAsync(moved, _tree.Node("N1"), DropPosition.Before);

        // The fake service leaves the stored tree as it was, so the selection shows what the reload was asked for.
        Assert.That(_tree.Sidebar.Selection.Items.Select(node => node.Id), Is.EqualTo(moved.Select(node => node.Id)));
        Assert.That(_tree.Node("F1").IsExpanded, Is.True);
    }

    // The two requests are found because their folder matches. At the top of the collection they match nothing.
    [Test]
    public async Task MovedNodesStayVisibleAndSelectedWhenAFilterIsApplied()
    {
        var first = new RequestDefinition { Id = Guid.NewGuid(), Name = "N1" };
        var second = new RequestDefinition { Id = Guid.NewGuid(), Name = "N2" };
        var holder = new Folder(Guid.NewGuid(), "From", [], [first, second]);
        var root = new Folder(Guid.NewGuid(), string.Empty, [holder], []);
        var collection = new Collection(Guid.NewGuid(), "C", root);
        var fixtures = new TreeFixtures();
        fixtures.SetCollections([collection]);
        var moved = collection with { Root = root with { Folders = [holder with { Requests = [] }], Requests = [first, second] } };
        A.CallTo(() => fixtures.Tree.MoveAsync(A<NodeMove>._, A<CancellationToken>._))
            .Invokes(() => fixtures.SetCollections([moved]))
            .Returns(Task.FromResult(Result.Success()));
        var sidebar = fixtures.CreateSidebar();
        await sidebar.ReloadAsync();
        sidebar.Search.Text = "From";
        await sidebar.Search.ApplyAsync();
        var requests = sidebar.Roots[0].Children[0].Children;

        await sidebar.MoveAsync(requests, sidebar.Roots[0], DropPosition.Inside);

        Assert.That(sidebar.Selection.Items.Select(node => node.Name), Is.EqualTo(BothNested));
        Assert.That(sidebar.Roots[0].Children.Select(node => node.Name), Is.SupersetOf(BothNested));
    }

    [Test]
    public async Task AFailedMoveShowsTheErrorAndKeepsTheTreeAndTheSelection()
    {
        A.CallTo(() => _service.MoveAsync(A<NodeMove>._, A<CancellationToken>._))
            .Returns(Task.FromResult(Result.Failure(ResultErrors.Validation("A folder with that name exists."))));
        var rootsBefore = _tree.Sidebar.Roots.ToList();
        var sources = _tree.Nodes("F1,F2");
        _tree.Sidebar.Selection.Select(sources);

        await _tree.Sidebar.MoveAsync(sources, _tree.Node("F3"), DropPosition.After);

        Assert.That(_tree.Sidebar.StatusMessage, Does.Contain("A folder with that name exists."));
        Assert.That(_tree.Sidebar.Roots, Is.EqualTo(rootsBefore));
        Assert.That(_tree.Sidebar.Selection.Items, Is.EqualTo(sources));
    }
}
