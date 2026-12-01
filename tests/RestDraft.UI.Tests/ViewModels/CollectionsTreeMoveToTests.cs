using FakeItEasy;
using NUnit.Framework;
using RestDraft.Application.Collections;
using RestDraft.Domain.Collections;
using RestDraft.Domain.Results;
using RestDraft.UI.ViewModels;

namespace RestDraft.UI.Tests.ViewModels;

// "Move to..." in the tree view model. The nodes are those of MoveToTree: the requests R1 and R2 of collection C move
// into the folder H, which lies in G of collection D. Everything starts closed.
[TestFixture]
public class CollectionsTreeMoveToTests
{
    private static readonly string[] Moved = ["R1", "R2"];
    private static readonly string[] AboveTheTarget = ["D", "G", "H"];

    private MoveToTree _tree = null!;
    private List<NodeMove> _moves = null!;
    private List<string> _revealed = null!;
    private List<string> _focused = null!;

    [SetUp]
    public async Task SetUp()
    {
        _tree = await MoveToTree.CreateAsync();
        _moves = [];
        _revealed = [];
        _tree.Sidebar.NodeRevealed += node => _revealed.Add(node.Name);
        _focused = [];
        _tree.Sidebar.RowFocusRequested += node => _focused.Add(node.Name);
        MoveReturns(Result.Success());
    }

    [Test]
    public void TheSelectedRowsGoToTheEndOfTheChosenFolderInTreeOrder()
    {
        PickerReturns(Result<Guid?>.Success(_tree.TargetId));
        _tree.Sidebar.Selection.Select(_tree.Nodes("R2,R1"));
        var expected = _tree.Nodes("R1,R2").Select(node => node.Id).ToList();

        MoveTo("R2");

        var move = _moves.Single();
        Assert.That(move.NodeIds, Is.EqualTo(expected));
        Assert.That(move.TargetFolderId, Is.EqualTo(_tree.TargetId));
        Assert.That(new[] { move.BeforeFolderId, move.BeforeRequestId }, Is.All.Null);
        A.CallTo(() => _tree.Fixtures.MoveDestinations.PickAsync(
                A<IReadOnlyList<Guid>>.That.IsSameSequenceAs(expected),
                A<CancellationToken>._))
            .MustHaveHappenedOnceExactly();
    }

    [Test]
    public void AfterTheMoveTheFoldersAboveTheTargetAreOpenAndTheMovedRowsSelectedAndShown()
    {
        PickerReturns(Result<Guid?>.Success(_tree.TargetId));
        _tree.Sidebar.Selection.Select(_tree.Nodes("R1,R2"));

        MoveTo("R1");

        Assert.That(_tree.Sidebar.Selection.Items.Select(node => node.Name), Is.EqualTo(Moved));
        Assert.That(_tree.Nodes("D,G,H"), Has.All.Property(nameof(TreeNodeViewModel.IsExpanded)).True);
        Assert.That(_tree.Node("C").IsExpanded, Is.False);
        Assert.That(_revealed, Is.EqualTo(Moved.Take(1)));
        Assert.That(_focused, Is.EqualTo(Moved.Take(1)));
        Assert.That(_tree.Sidebar.StatusMessage, Is.Empty);
    }

    // A filtered tree is all open, which says nothing about what to open once the filter is cleared.
    [Test]
    public async Task TheFoldersAboveTheTargetStayOpenWhenAFilterIsCleared()
    {
        PickerReturns(Result<Guid?>.Success(_tree.TargetId));
        _tree.Sidebar.Search.Text = "R1";
        await _tree.Sidebar.Search.ApplyAsync();
        _tree.Sidebar.Selection.Select(_tree.Nodes("R1"));

        MoveTo("R1");
        _tree.Sidebar.Search.Text = string.Empty;
        await _tree.Sidebar.Search.ApplyAsync();

        var open = AboveTheTarget.Where(name => _tree.Node(name).IsExpanded);
        Assert.That(open, Is.EqualTo(AboveTheTarget));
    }

    // The filter shows the row for the name of its collection only. In the other collection it stays shown because it
    // was moved.
    [Test]
    public async Task AMovedRowStaysShownThoughTheFilterNoLongerMatchesIt()
    {
        PickerReturns(Result<Guid?>.Success(_tree.TargetId));
        _tree.Sidebar.Search.Text = "C";
        await _tree.Sidebar.Search.ApplyAsync();
        _tree.Sidebar.Selection.Select(_tree.Nodes("R1"));

        MoveTo("R1");

        Assert.That(_tree.Sidebar.Selection.Items.Select(node => node.Name), Is.EqualTo(Moved.Take(1)));
        Assert.That(_revealed, Is.EqualTo(Moved.Take(1)));
    }

    [TestCase(false, "")]
    [TestCase(true, "The collections could not be read.")]
    public void CancellingOrAFailedPickerMovesNothing(bool pickerFails, string message)
    {
        PickerReturns(pickerFails
            ? Result<Guid?>.Failure(ResultErrors.Validation(message))
            : Result<Guid?>.Success(null));
        var selected = _tree.Nodes("R1,R2");
        _tree.Sidebar.Selection.Select(selected);

        MoveTo("R1");

        Assert.That(_moves, Is.Empty);
        Assert.That(_tree.Sidebar.StatusMessage, Is.EqualTo(message));
        Assert.That(_tree.Sidebar.Selection.Items, Is.EqualTo(selected));
        Assert.That(_revealed, Is.Empty);
    }

    [Test]
    public void AFailedMoveShowsTheErrorAndOpensNothing()
    {
        PickerReturns(Result<Guid?>.Success(_tree.TargetId));
        MoveReturns(Result.Failure(ResultErrors.Validation("The disk is full.")));
        var selected = _tree.Nodes("R1,R2");
        _tree.Sidebar.Selection.Select(selected);

        MoveTo("R1");

        Assert.That(_tree.Sidebar.StatusMessage, Is.EqualTo("The disk is full."));
        Assert.That(_tree.Sidebar.Selection.Items, Is.EqualTo(selected));
        Assert.That(_tree.Nodes("C,D,G,H"), Has.All.Property(nameof(TreeNodeViewModel.IsExpanded)).False);
        Assert.That(_revealed, Is.Empty);
    }

    [Test]
    public void ATreeThatCannotBeReadAfterTheMoveShowsTheErrorAndScrollsNowhere()
    {
        PickerReturns(Result<Guid?>.Success(_tree.TargetId));
        _tree.Sidebar.Selection.Select(_tree.Nodes("R1"));
        // The move works, but the collections cannot be read afterwards.
        A.CallTo(() => _tree.Fixtures.Tree.MoveAsync(A<NodeMove>._, A<CancellationToken>._))
            .Returns(Task.FromResult(Result.Success()));
        A.CallTo(() => _tree.Fixtures.Collections.ListAsync(A<CancellationToken>._))
            .Returns(Task.FromResult(Result<IReadOnlyList<Collection>>.Failure(ResultErrors.Validation("No database."))));

        MoveTo("R1");

        Assert.That(_tree.Sidebar.StatusMessage, Is.EqualTo("No database."));
        Assert.That(_revealed, Is.Empty);
    }

    [Test]
    public void ACollectionIsNotMoved()
    {
        MoveTo("C");

        A.CallTo(() => _tree.Fixtures.MoveDestinations.PickAsync(A<IReadOnlyList<Guid>>._, A<CancellationToken>._))
            .MustNotHaveHappened();
        Assert.That(_moves, Is.Empty);
    }

    // As the user does it: from the menu of a row.
    private void MoveTo(string row)
    {
        _tree.Sidebar.OpenMenu(_tree.Node(row)).MoveCommand.Execute(null);
    }

    private void PickerReturns(Result<Guid?> result)
    {
        A.CallTo(() => _tree.Fixtures.MoveDestinations.PickAsync(A<IReadOnlyList<Guid>>._, A<CancellationToken>._))
            .Returns(Task.FromResult(result));
    }

    private void MoveReturns(Result result)
    {
        A.CallTo(() => _tree.Fixtures.Tree.MoveAsync(A<NodeMove>._, A<CancellationToken>._))
            .Invokes((NodeMove move, CancellationToken _) =>
            {
                _moves.Add(move);
                if (result.IsSuccess)
                {
                    _tree.ShowAsMoved();
                }
            })
            .Returns(Task.FromResult(result));
    }
}
