using FakeItEasy;
using NUnit.Framework;
using RestDraft.Domain.Collections;
using RestDraft.Domain.Results;
using RestDraft.UI.ViewModels;

namespace RestDraft.UI.Tests.ViewModels;

// The rename that follows "Duplicate": the copy is selected and named in the tree, with the plain rename of F2.
[TestFixture]
public class DuplicateRenameTests
{
    private const string TypedName = "Sign in again";

    private TreeFixtures _fixtures = null!;
    private CollectionsTreeViewModel _sidebar = null!;
    private RequestDefinition _copy = null!;
    private List<Guid> _duplicated = null!;
    private int _urlFocusRequests;

    public enum RenameEnd
    {
        Enter,
        Escape,
    }

    [SetUp]
    public async Task SetUp()
    {
        _fixtures = new TreeFixtures();
        _copy = new RequestDefinition { Id = Guid.NewGuid(), Name = "Sign-in copy", Url = "https://example.com/signin" };
        A.CallTo(() => _fixtures.Requests.DuplicateAsync(_fixtures.Login.Id, A<CancellationToken>._))
            .Invokes(StoreCopy)
            .Returns(Task.FromResult(Result<Guid>.Success(_copy.Id)));
        A.CallTo(() => _fixtures.Requests.RenameAsync(A<Guid>._, A<string>._, A<CancellationToken>._))
            .Returns(Task.FromResult(Result.Success()));
        _sidebar = _fixtures.CreateSidebar();
        await _sidebar.ReloadAsync();
        _duplicated = [];
        _sidebar.RequestDuplicated += _duplicated.Add;
        _urlFocusRequests = 0;
        _sidebar.UrlFocusRequested += (_, _) => _urlFocusRequests++;
    }

    [Test]
    public async Task DuplicatingRaisesAnEventForTheCopyAndLeavesItSelected()
    {
        await DuplicateLoginAsync();

        Assert.That(_duplicated, Is.EqualTo(new[] { _copy.Id }));
        Assert.That(_sidebar.SelectedNode?.Id, Is.EqualTo(_copy.Id));
    }

    [Test]
    public async Task DuplicatingDoesNotStartARenameByItself()
    {
        await DuplicateLoginAsync();

        Assert.That(_sidebar.FindRequest(_copy.Id)!.IsEditing, Is.False);
    }

    [Test]
    public async Task ThenBeginningARenameEditsTheNameOfTheCopyAsAPlainRename()
    {
        await DuplicateLoginAsync();

        _sidebar.BeginRename(_copy.Id);

        var node = _sidebar.FindRequest(_copy.Id)!;
        Assert.That(_sidebar.SelectedNode, Is.SameAs(node));
        Assert.That(node.IsEditing, Is.True);
        Assert.That(node.IsNamingNewRequest, Is.False);
        Assert.That(node.EditName, Is.EqualTo(_copy.Name));
        Assert.That(node.Parent!.IsExpanded, Is.True);
    }

    [TestCase(RenameEnd.Enter, 1)]
    [TestCase(RenameEnd.Escape, 0)]
    public async Task EnterSavesTheNameAndEscapeKeepsTheOneOfTheCopyWithoutAskingForTheUrl(RenameEnd end, int expectedRenames)
    {
        await DuplicateLoginAsync();
        _sidebar.BeginRename(_copy.Id);
        var node = _sidebar.FindRequest(_copy.Id)!;
        node.EditName = TypedName;

        var command = end == RenameEnd.Enter ? node.AcceptRenameCommand : node.CancelRenameCommand;
        command.Execute(null);

        Assert.That(node.IsEditing, Is.False);
        A.CallTo(() => _fixtures.Requests.RenameAsync(_copy.Id, TypedName, A<CancellationToken>._))
            .MustHaveHappened(expectedRenames, Times.Exactly);
        Assert.That(_urlFocusRequests, Is.Zero);
    }

    [Test]
    public async Task AFailedDuplicateReportsItAndRaisesNothing()
    {
        A.CallTo(() => _fixtures.Requests.DuplicateAsync(_fixtures.Login.Id, A<CancellationToken>._))
            .Returns(Task.FromResult(Result<Guid>.Failure(new Error(ErrorCategory.Validation, "Cannot copy."))));

        await DuplicateLoginAsync();

        Assert.That(_sidebar.StatusMessage, Is.EqualTo("Cannot copy."));
        Assert.That(_duplicated, Is.Empty);
        Assert.That(_sidebar.Roots.SelectMany(root => root.SelfAndDescendants()).Any(node => node.IsEditing), Is.False);
    }

    [Test]
    public void ARequestThatHasNoRowStartsNoRename()
    {
        _sidebar.BeginRename(Guid.NewGuid());

        Assert.That(_sidebar.Roots.SelectMany(root => root.SelfAndDescendants()).Any(node => node.IsEditing), Is.False);
    }

    // The tree is read again with the filter on. The copy is selected, so the tree keeps it, as it keeps a new request.
    [Test]
    public async Task ACopyThatTheFilterWouldHideStaysVisibleAndCanBeRenamed()
    {
        _sidebar.Search.Text = "login";
        await _sidebar.Search.ApplyAsync();

        await DuplicateLoginAsync();
        _sidebar.BeginRename(_copy.Id);

        Assert.That(_sidebar.FindRequest(_copy.Id)?.IsEditing, Is.True);
    }

    // The copy of a request in another collection than the shown one is revealed, so its collection gets shown.
    [Test]
    public async Task InTheOneCollectionDisplayTheCollectionOfTheCopyIsShown()
    {
        var tree = await ThreeCollectionTree.CreateAsync(showsOneCollection: true);
        var copyId = tree.Id("R4");
        A.CallTo(() => tree.Fixtures.Requests.DuplicateAsync(tree.Id("R2"), A<CancellationToken>._))
            .Returns(Task.FromResult(Result<Guid>.Success(copyId)));

        await tree.Sidebar.DuplicateAsync(tree.Node("R2"));
        tree.Sidebar.BeginRename(copyId);

        Assert.That(tree.ShownName, Is.EqualTo("C"));
        Assert.That(tree.Sidebar.FindRequest(copyId)!.IsEditing, Is.True);
    }

    private async Task DuplicateLoginAsync()
    {
        await _sidebar.DuplicateAsync(_sidebar.FindRequest(_fixtures.Login.Id)!);
    }

    // Duplicating adds the copy to what the next reading of the collections gives: the folder of the request now holds the copy too.
    private void StoreCopy()
    {
        var users = new Folder(_fixtures.Users.Id, _fixtures.Users.Name, [], [_fixtures.Login, _copy]);
        var root = new Folder(_fixtures.Root.Id, string.Empty, [users], []);
        _fixtures.SetCollections([new Collection(_fixtures.Shop.Id, _fixtures.Shop.Name, root)]);
    }
}
