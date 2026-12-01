using FakeItEasy;
using NUnit.Framework;
using RestDraft.Application.Collections;
using RestDraft.Domain.Collections;
using RestDraft.Domain.Results;
using RestDraft.UI.ViewModels;

namespace RestDraft.UI.Tests.ViewModels;

// What changes the shown collection, and what is kept when it changes: switching between the two displays, the open
// folders, the filter, "Reveal" and moves. ThreeCollectionTree describes the collections.
[TestFixture]
public class CollectionsTreeShownCollectionTests
{
    [TestCase("R3", "B", "R3")]
    [TestCase("G", "B", "G")]
    [TestCase("B", "B", "")]
    [TestCase("R4", "C", "R4")]
    [TestCase("", "C", "")]
    public async Task SwitchingToOneCollectionShowsThatOfTheSelectedRowOrElseTheRememberedOne(string selected, string shown, string stillSelected)
    {
        var tree = await ThreeCollectionTree.CreateAsync(false, "C");
        if (selected.Length > 0)
        {
            tree.Sidebar.SelectedNode = tree.Node(selected);
        }

        tree.Sidebar.SetDisplay(true, null);

        Assert.That(tree.ShownName, Is.EqualTo(shown));
        Assert.That(tree.SelectedNames, Is.EqualTo(stillSelected));
    }

    [Test]
    public async Task SwitchingToOneCollectionWithNothingToGoByShowsTheFirst()
    {
        var tree = await ThreeCollectionTree.CreateAsync(false);

        tree.Sidebar.SetDisplay(true, null);

        Assert.That(tree.ShownName, Is.EqualTo("A"));
        Assert.That(tree.RootNames, Is.EqualTo("F1,R2"));
    }

    [Test]
    public async Task SeveralSelectedRowsStaySelectedWhenTheDisplayIsSwitched()
    {
        var tree = await ThreeCollectionTree.CreateAsync(false);
        tree.Node("A").IsExpanded = true;
        tree.Sidebar.Selection.Select([tree.Node("F1"), tree.Node("R2")]);

        tree.Sidebar.SetDisplay(true, null);
        var selectedInOne = tree.SelectedNames;
        tree.Sidebar.SetDisplay(false, null);

        Assert.That(selectedInOne, Is.EqualTo("F1,R2"));
        Assert.That(tree.SelectedNames, Is.EqualTo("F1,R2"));
    }

    [Test]
    public async Task SwitchingToTheWholeTreeOpensTheShownCollectionAndKeepsTheSelection()
    {
        var tree = await ThreeCollectionTree.CreateAsync(true, "B");
        tree.Sidebar.SelectedNode = tree.Node("R3");

        tree.Sidebar.SetDisplay(false, null);

        Assert.That(tree.RootNames, Is.EqualTo("A,B,C"));
        Assert.That(tree.Node("B").IsExpanded, Is.True);
        Assert.That(tree.Node("A").IsExpanded, Is.False);
        Assert.That(tree.SelectedNames, Is.EqualTo("R3"));
        Assert.That(tree.Sidebar.Picker.IsShown, Is.False);
        Assert.That(tree.Sidebar.Picker.Collection, Is.Null);
        Assert.That(tree.Sidebar.NewFolderCommand.CanExecute(null), Is.True);
    }

    // The Settings dialog applies the display again, with the collection that was stored at the last close.
    [Test]
    public async Task TheRememberedCollectionCountsOnlyTheFirstTime()
    {
        var tree = await ThreeCollectionTree.CreateAsync(true, "B");
        tree.Choose("C");

        tree.Sidebar.SetDisplay(true, tree.First.Id);
        var sameDisplay = tree.ShownName;
        tree.Sidebar.SetDisplay(false, tree.First.Id);
        tree.Sidebar.SetDisplay(true, tree.First.Id);

        Assert.That(sameDisplay, Is.EqualTo("C"));
        Assert.That(tree.ShownName, Is.EqualTo("C"));
    }

    [Test]
    public async Task OpenFoldersAreRememberedForEachCollection()
    {
        var tree = await ThreeCollectionTree.CreateAsync(true);
        tree.Node("F1").IsExpanded = true;
        tree.Choose("B");
        tree.Node("G").IsExpanded = true;

        tree.Choose("A");
        var firstAgain = tree.Node("F1").IsExpanded;
        tree.Choose("B");
        var secondAgain = tree.Node("G").IsExpanded;
        var neverOpened = tree.Node("H").IsExpanded;
        tree.Node("G").IsExpanded = false;
        tree.Choose("A");
        await tree.Sidebar.ReloadAsync();
        tree.Choose("B");

        Assert.That(firstAgain, Is.True);
        Assert.That(secondAgain, Is.True);
        Assert.That(neverOpened, Is.False);
        Assert.That(tree.Node("G").IsExpanded, Is.False);
    }

    [Test]
    public async Task OpenFoldersAreKeptAcrossTheTwoDisplays()
    {
        var tree = await ThreeCollectionTree.CreateAsync(false);
        tree.Node("A").IsExpanded = true;
        tree.Node("F1").IsExpanded = true;

        tree.Sidebar.SetDisplay(true, null);
        var inOne = tree.Node("F1").IsExpanded;
        tree.Choose("B");
        tree.Node("G").IsExpanded = true;
        tree.Sidebar.SetDisplay(false, null);

        Assert.That(inOne, Is.True);
        Assert.That(tree.Node("A").IsExpanded, Is.True);
        Assert.That(tree.Node("F1").IsExpanded, Is.True);
        Assert.That(tree.Node("G").IsExpanded, Is.True);
        Assert.That(tree.Node("C").IsExpanded, Is.False);
    }

    [Test]
    public async Task TheFilterSearchesTheShownCollectionOnlyAndTheListKeepsEveryCollection()
    {
        var tree = await ThreeCollectionTree.CreateAsync(true);
        tree.Sidebar.Search.Text = "R3";

        await tree.Sidebar.Search.ApplyAsync();
        var inFirst = tree.RootNames;
        var isEmpty = tree.Sidebar.IsFilteredEmpty;
        var shown = tree.ShownName;
        tree.Choose("B");

        Assert.That(inFirst, Is.Empty);
        Assert.That(isEmpty, Is.True);
        Assert.That(shown, Is.EqualTo("A"));
        Assert.That(tree.Sidebar.Picker.Collection, Is.Not.Null);
        Assert.That(tree.RootNames, Is.EqualTo("R3"));
        Assert.That(tree.Sidebar.IsFilteredEmpty, Is.False);
        Assert.That(tree.ChoiceNames, Is.EqualTo("A,B,C"));
    }

    [TestCase("", "R3", "B", true)]
    [TestCase("R5", "R5", "B", true)]
    [TestCase("R3", "R3", "B", true)]
    [TestCase("R2", "R3", "A", false)]
    [TestCase("R3", "R2", "A", false)]
    public async Task RevealingARequestOfAnotherCollectionChoosesItUnlessTheFilterHidesIt(
        string filter, string request, string shown, bool isRevealed)
    {
        var tree = await ThreeCollectionTree.CreateAsync(true);
        tree.Sidebar.Search.Text = filter;
        await tree.Sidebar.Search.ApplyAsync();
        var revealed = new List<TreeNodeViewModel>();
        tree.Sidebar.NodeRevealed += revealed.Add;

        var node = tree.Sidebar.Reveal(tree.Id(request));

        Assert.That(tree.ShownName, Is.EqualTo(shown));
        Assert.That(node?.Name, Is.EqualTo(isRevealed ? request : null));
        Assert.That(tree.SelectedNames, Is.EqualTo(isRevealed ? request : string.Empty));
        Assert.That(revealed, Has.Count.EqualTo(isRevealed ? 1 : 0));
        Assert.That(node?.Ancestors().All(parent => parent.IsExpanded) ?? true, Is.True);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task RevealingAnUnknownIdChangesNothing(bool showsOneCollection)
    {
        var tree = await ThreeCollectionTree.CreateAsync(showsOneCollection);
        var rows = tree.RootNames;

        var node = tree.Sidebar.Reveal(Guid.NewGuid());

        Assert.That(node, Is.Null);
        Assert.That(tree.RootNames, Is.EqualTo(rows));
    }

    // What a save, an import and a duplicate do: the tree is read anew, with the node to select.
    [TestCase("R3", "R3")]
    [TestCase("H", "H")]
    [TestCase("B", "")]
    public async Task ReadingAnewForANodeOfAnotherCollectionChoosesIt(string node, string selected)
    {
        var tree = await ThreeCollectionTree.CreateAsync(true);

        await tree.Sidebar.ReloadAsync(tree.Id(node));

        Assert.That(tree.ShownName, Is.EqualTo("B"));
        Assert.That(tree.SelectedNames, Is.EqualTo(selected));
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task MovingToAnotherCollectionKeepsTheRowSelectedAndShowsIt(bool showsOneCollection)
    {
        var tree = await ThreeCollectionTree.CreateAsync(showsOneCollection);
        tree.Sidebar.Reveal(tree.Id("R2"));
        var moved = tree.First.Root.Requests[0];
        var source = tree.First with { Root = tree.First.Root with { Requests = [] } };
        var target = tree.Second with { Root = tree.Second.Root with { Requests = [.. tree.Second.Root.Requests, moved] } };
        var targetId = tree.Second.Root.Id;
        A.CallTo(() => tree.Fixtures.MoveDestinations.PickAsync(A<IReadOnlyList<Guid>>._, A<CancellationToken>._))
            .Returns(Task.FromResult(Result<Guid?>.Success(targetId)));
        A.CallTo(() => tree.Fixtures.Tree.MoveAsync(A<NodeMove>._, A<CancellationToken>._))
            .Invokes(() => tree.Store(source, target, tree.Third))
            .Returns(Task.FromResult(Result.Success()));
        var focused = new List<string>();
        tree.Sidebar.RowFocusRequested += node => focused.Add(node.Name);

        tree.Sidebar.OpenMenu(tree.Node("R2")).MoveCommand.Execute(null);

        Assert.That(tree.RootNames, Is.EqualTo(showsOneCollection ? "G,R3,R2" : "A,B,C"));
        Assert.That(tree.SelectedNames, Is.EqualTo("R2"));
        Assert.That(tree.Sidebar.SelectedCollectionId, Is.EqualTo(tree.Second.Id));
        Assert.That(string.Join(",", focused), Is.EqualTo("R2"));
    }

    [Test]
    public async Task ARequestOfACollectionThatIsNotShownStillHasItsName()
    {
        var tree = await ThreeCollectionTree.CreateAsync(true);

        Assert.That(tree.Sidebar.FindRequest(tree.Id("R3")), Is.Null);
        Assert.That(tree.Sidebar.FindRequestName(tree.Id("R3")), Is.EqualTo("R3"));
        Assert.That(tree.Sidebar.HasCollections, Is.True);
    }
}
