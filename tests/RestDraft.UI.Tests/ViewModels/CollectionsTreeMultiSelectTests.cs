using FakeItEasy;
using NUnit.Framework;
using RestDraft.Domain.Results;
using RestDraft.UI.Services;
using RestDraft.UI.ViewModels;

namespace RestDraft.UI.Tests.ViewModels;

// What the tree view model does with a selection of several rows. The nodes are those of ReorderTree.
[TestFixture]
public class CollectionsTreeMultiSelectTests
{
    private static readonly string[] FirstOnly = ["R1"];
    private static readonly string[] SecondOnly = ["R2"];
    private const string DifferentParent = "Only items in the same folder can be selected together.";

    private ReorderTree _tree = null!;
    private CollectionsTreeViewModel _sidebar = null!;
    private List<Guid> _opened = null!;
    private List<IReadOnlyList<Guid>> _deletes = null!;

    [SetUp]
    public async Task SetUp()
    {
        _tree = await ReorderTree.CreateAsync();
        _sidebar = _tree.Sidebar;
        _opened = [];
        _deletes = [];
        _sidebar.RequestOpenRequested += _opened.Add;
        A.CallTo(() => _tree.Fixtures.Tree.DeleteAsync(A<IReadOnlyList<Guid>>._, A<CancellationToken>._))
            .Invokes((IReadOnlyList<Guid> ids, CancellationToken _) => _deletes.Add(ids))
            .Returns(Task.FromResult(Result.Success()));
    }

    [Test]
    public void DeletingSeveralRowsAsksOnceAndDeletesThemTogetherInTreeOrder()
    {
        _sidebar.Selection.Select(_tree.Nodes("R2,F2"));
        var expected = _tree.Nodes("F2,R2").Select(node => node.Id).ToList();

        _sidebar.DeleteSelectedCommand.Execute(null);

        A.CallTo(() => _tree.Fixtures.Confirmations.ConfirmAsync(
                A<ConfirmationRequest>.That.Matches(question => question.Message.StartsWith("Delete 2 items: 'F2' and 'R2'?")),
                A<CancellationToken>._))
            .MustHaveHappenedOnceExactly();
        Assert.That(_deletes.Single(), Is.EqualTo(expected));
        Assert.That(_sidebar.Selection.Items, Is.Empty);
    }

    [Test]
    public void CancellingTheDeleteKeepsTheSelection()
    {
        A.CallTo(() => _tree.Fixtures.Confirmations.ConfirmAsync(A<ConfirmationRequest>._, A<CancellationToken>._))
            .Returns(Task.FromResult(false));
        var selected = _tree.Nodes("F2,R2");
        _sidebar.Selection.Select(selected);

        _sidebar.DeleteSelectedCommand.Execute(null);

        Assert.That(_deletes, Is.Empty);
        Assert.That(_sidebar.Selection.Items, Is.EqualTo(selected));
    }

    [Test]
    public void AFailedDeleteShowsTheErrorAndKeepsTheSelection()
    {
        A.CallTo(() => _tree.Fixtures.Tree.DeleteAsync(A<IReadOnlyList<Guid>>._, A<CancellationToken>._))
            .Returns(Task.FromResult(Result.Failure(ResultErrors.Validation("The disk is full."))));
        var selected = _tree.Nodes("F2,R2");
        _sidebar.Selection.Select(selected);

        _sidebar.DeleteSelectedCommand.Execute(null);

        Assert.That(_sidebar.StatusMessage, Does.Contain("The disk is full."));
        Assert.That(_sidebar.Selection.Items, Is.EqualTo(selected));
    }

    // One selected row is deleted as before, by the service of its kind.
    [Test]
    public void DeletingOneRowDoesNotUseTheDeleteOfSeveral()
    {
        A.CallTo(() => _tree.Fixtures.Requests.DeleteAsync(A<Guid>._, A<CancellationToken>._))
            .Returns(Task.FromResult(Result.Success()));
        var request = _tree.Node("R1");
        _sidebar.SelectedNode = request;

        _sidebar.DeleteSelectedCommand.Execute(null);

        A.CallTo(() => _tree.Fixtures.Requests.DeleteAsync(request.Id, A<CancellationToken>._)).MustHaveHappenedOnceExactly();
        Assert.That(_deletes, Is.Empty);
    }

    [TestCase("R1", true, true)]
    [TestCase("F1", true, false)]
    [TestCase("R1,R2", false, false)]
    public void RenameOpenAndTheToolbarNeedOneSelectedRow(string selected, bool canCreateAndRename, bool opens)
    {
        _sidebar.Selection.Select(_tree.Nodes(selected));

        _sidebar.RenameSelectedCommand.Execute(null);
        var renaming = _sidebar.SelectedNode!.IsEditing;
        _sidebar.SelectedNode.EndRename();
        _sidebar.OpenSelectedCommand.Execute(null);

        Assert.That(renaming, Is.EqualTo(canCreateAndRename));
        Assert.That(_opened, Has.Count.EqualTo(opens ? 1 : 0));
        Assert.That(_sidebar.NewFolderCommand.CanExecute(null), Is.EqualTo(canCreateAndRename));
        Assert.That(_sidebar.NewRequestCommand.CanExecute(null), Is.EqualTo(canCreateAndRename));
    }

    [Test]
    public void TheToolbarIsToldWhenTheNumberOfSelectedRowsChanges()
    {
        var told = new List<bool>();
        _sidebar.NewFolderCommand.CanExecuteChanged += (_, _) => told.Add(_sidebar.NewFolderCommand.CanExecute(null));
        _sidebar.SelectedNode = _tree.Node("R1");

        _sidebar.ToggleSelection(_tree.Node("R2"));
        var afterAdding = told[^1];
        _sidebar.ToggleSelection(_tree.Node("R2"));

        Assert.That(afterAdding, Is.False);
        Assert.That(told[^1], Is.True);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void ARowWithAnotherParentIsIgnoredAndTheUserIsTold(bool isRange)
    {
        _sidebar.SelectedNode = _tree.Node("R1");
        var other = _tree.Node("N1");

        if (isRange)
        {
            _sidebar.SelectRange(other);
        }
        else
        {
            _sidebar.ToggleSelection(other);
        }

        Assert.That(_sidebar.StatusMessage, Is.EqualTo(DifferentParent));
        Assert.That(_sidebar.Selection.Items.Select(node => node.Name), Is.EqualTo(FirstOnly));
    }

    [TestCase(false, 0)]
    [TestCase(true, 1)]
    public void ClickingASelectedRowOfSeveralSelectsOnlyItAndOpensItWithSingleClickOpening(bool singleClick, int openings)
    {
        _sidebar.OpensOnSingleClick = singleClick;
        _sidebar.Selection.Select(_tree.Nodes("R1,R2"));
        var clicked = _tree.Node("R2");

        _sidebar.ClickRow(clicked);

        Assert.That(_sidebar.Selection.Items, Is.EqualTo(new[] { clicked }));
        Assert.That(_opened, Has.Count.EqualTo(openings));
    }

    [Test]
    public async Task ApplyingAFilterKeepsTheSelectedRowsThatItShows()
    {
        _sidebar.Selection.Select(_tree.Nodes("R1,R2,R3"));
        _sidebar.Search.Text = "R2";

        await _sidebar.Search.ApplyAsync();

        Assert.That(_sidebar.Selection.Items.Select(node => node.Name), Is.EqualTo(SecondOnly));
    }

    [Test]
    public void RevealingARowCollapsesTheSelectionToIt()
    {
        _sidebar.Selection.Select(_tree.Nodes("R1,R2"));
        var revealed = _tree.Node("R2");

        _sidebar.Reveal(revealed.Id);

        Assert.That(_sidebar.Selection.Items, Is.EqualTo(new[] { revealed }));
    }
}
