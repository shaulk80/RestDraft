using FakeItEasy;
using NUnit.Framework;
using RestDraft.Domain.Collections;
using RestDraft.Domain.Results;
using RestDraft.UI.ViewModels;

namespace RestDraft.UI.Tests.ViewModels;

// The tree that shows one collection at a time: its rows, the list that chooses the collection, and what creating,
// renaming and deleting do there. ThreeCollectionTree describes the collections.
[TestFixture]
public class CollectionsTreeSingleCollectionTests
{
    [TestCase(false, "A,B,C", null)]
    [TestCase(true, "F1,R2", "A")]
    public async Task TheRowsAreTheCollectionsOrWhatTheShownOneHolds(bool showsOneCollection, string rows, string? shown)
    {
        var tree = await ThreeCollectionTree.CreateAsync(showsOneCollection);

        Assert.That(tree.RootNames, Is.EqualTo(rows));
        Assert.That(tree.Sidebar.Picker.IsShown, Is.EqualTo(showsOneCollection));
        Assert.That(tree.Sidebar.Picker.Collection?.Name, Is.EqualTo(shown));
        Assert.That(tree.ChoiceNames, Is.EqualTo("A,B,C"));
    }

    [TestCase("B", "B", "G,R3")]
    [TestCase("C", "C", "R4")]
    [TestCase(null, "A", "F1,R2")]
    public async Task TheRememberedCollectionIsShownAtTheStartElseTheFirst(string? remembered, string shown, string rows)
    {
        var tree = await ThreeCollectionTree.CreateAsync(true, remembered);

        Assert.That(tree.ShownName, Is.EqualTo(shown));
        Assert.That(tree.RootNames, Is.EqualTo(rows));
    }

    [Test]
    public async Task ARememberedCollectionThatIsGoneGivesWayToTheFirst()
    {
        var tree = ThreeCollectionTree.Create();
        tree.Sidebar.SetDisplay(true, Guid.NewGuid());

        await tree.Sidebar.ReloadAsync();

        Assert.That(tree.ShownName, Is.EqualTo("A"));
        Assert.That(tree.Sidebar.ShownCollectionId, Is.EqualTo(tree.First.Id));
    }

    [Test]
    public async Task ChoosingACollectionShowsItWithoutReadingAnew()
    {
        var tree = await ThreeCollectionTree.CreateAsync(true);
        tree.Sidebar.SelectedNode = tree.Node("R2");
        tree.Sidebar.StatusMessage = "An older message.";

        tree.Choose("B");

        Assert.That(tree.RootNames, Is.EqualTo("G,R3"));
        Assert.That(tree.ShownName, Is.EqualTo("B"));
        Assert.That(tree.SelectedNames, Is.Empty);
        Assert.That(tree.Sidebar.ShownCollectionId, Is.EqualTo(tree.Second.Id));
        Assert.That(tree.Sidebar.SelectedCollectionId, Is.EqualTo(tree.Second.Id));
        Assert.That(tree.Sidebar.StatusMessage, Is.Empty);
        A.CallTo(() => tree.Fixtures.Collections.ListAsync(A<CancellationToken>._)).MustHaveHappenedOnceExactly();
    }

    // The combo box writes null while its items are replaced.
    [Test]
    public async Task TheChoiceStaysWhenTheListWritesNothing()
    {
        var tree = await ThreeCollectionTree.CreateAsync(true, "B");

        tree.Sidebar.Picker.SelectedChoice = null;

        Assert.That(tree.ShownName, Is.EqualTo("B"));
        Assert.That(tree.RootNames, Is.EqualTo("G,R3"));
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task TheToolbarCreatesWithNothingSelectedOnlyWhenOneCollectionIsShown(bool showsOneCollection)
    {
        var tree = await ThreeCollectionTree.CreateAsync(showsOneCollection);

        Assert.That(tree.Sidebar.NewFolderCommand.CanExecute(null), Is.EqualTo(showsOneCollection));
        Assert.That(tree.Sidebar.NewRequestCommand.CanExecute(null), Is.EqualTo(showsOneCollection));
    }

    [Test]
    public async Task WithNothingSelectedTheToolbarCreatesInTheRootOfTheShownCollection()
    {
        var tree = await ThreeCollectionTree.CreateAsync(true, "B");
        RefuseNewItems(tree);

        tree.Sidebar.NewFolderCommand.Execute(null);
        tree.Sidebar.NewRequestCommand.Execute(null);

        A.CallTo(() => tree.Fixtures.Folders.CreateAsync(tree.Second.Root.Id, A<CancellationToken>._)).MustHaveHappenedOnceExactly();
        A.CallTo(() => tree.Fixtures.Requests.CreateAsync(tree.Second.Root.Id, A<CancellationToken>._)).MustHaveHappenedOnceExactly();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task TheToolbarCreatesInTheSelectedFolder(bool showsOneCollection)
    {
        var tree = await ThreeCollectionTree.CreateAsync(showsOneCollection);
        tree.Sidebar.Reveal(tree.Id("F1"));
        RefuseNewItems(tree);

        tree.Sidebar.NewFolderCommand.Execute(null);

        A.CallTo(() => tree.Fixtures.Folders.CreateAsync(tree.Id("F1"), A<CancellationToken>._)).MustHaveHappenedOnceExactly();
    }

    [Test]
    public async Task SeveralTopLevelRowsCanBeSelectedAndLeaveTheToolbarDisabled()
    {
        var tree = await ThreeCollectionTree.CreateAsync(true);
        tree.Sidebar.SelectedNode = tree.Node("F1");

        tree.Sidebar.ToggleSelection(tree.Node("R2"));

        Assert.That(tree.SelectedNames, Is.EqualTo("F1,R2"));
        Assert.That(tree.Sidebar.NewFolderCommand.CanExecute(null), Is.False);
        Assert.That(tree.Sidebar.NewRequestCommand.CanExecute(null), Is.False);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task ANewCollectionIsShownAndItsNameIsEdited(bool showsOneCollection)
    {
        var tree = await ThreeCollectionTree.CreateAsync(showsOneCollection);
        var created = new Collection(Guid.NewGuid(), "New collection", TreeFixtures.CreateFolder(string.Empty));
        A.CallTo(() => tree.Fixtures.Collections.CreateAsync(A<string>._, A<CancellationToken>._))
            .Invokes(() => tree.Store(tree.First, tree.Second, tree.Third, created))
            .Returns(Task.FromResult(Result<Guid>.Success(created.Id)));

        tree.Sidebar.NewCollectionCommand.Execute(null);

        var named = showsOneCollection ? tree.Sidebar.Picker.Collection : tree.Sidebar.SelectedNode;
        Assert.That(named?.Id, Is.EqualTo(created.Id));
        Assert.That(named?.IsEditing, Is.True);
        Assert.That(tree.RootNames, Is.EqualTo(showsOneCollection ? string.Empty : "A,B,C,New collection"));
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task ANewCollectionThatCannotBeReadStartsNoRename(bool showsOneCollection)
    {
        var tree = await ThreeCollectionTree.CreateAsync(showsOneCollection);
        A.CallTo(() => tree.Fixtures.Collections.CreateAsync(A<string>._, A<CancellationToken>._))
            .Returns(Task.FromResult(Result<Guid>.Success(Guid.NewGuid())));
        A.CallTo(() => tree.Fixtures.Collections.ListAsync(A<CancellationToken>._))
            .Returns(Task.FromResult(Result<IReadOnlyList<Collection>>.Failure(new Error(ErrorCategory.Storage, "Not read."))));
        if (!showsOneCollection)
        {
            tree.Sidebar.SelectedNode = tree.Node("A");
        }

        tree.Sidebar.NewCollectionCommand.Execute(null);

        var previous = showsOneCollection ? tree.Sidebar.Picker.Collection : tree.Sidebar.SelectedNode;
        Assert.That(previous?.IsEditing, Is.False);
        Assert.That(tree.Sidebar.StatusMessage, Is.EqualTo("Not read."));
    }

    [Test]
    public async Task TheMenuOfTheShownCollectionOffersWhatACollectionRowOffers()
    {
        var tree = await ThreeCollectionTree.CreateAsync(true, "B");

        var menu = tree.Sidebar.OpenCollectionMenu()!;

        Assert.That(menu.Row.Name, Is.EqualTo("B"));
        Assert.That(menu.OffersNewCollection, Is.True);
        Assert.That(menu.OffersNewChildren, Is.True);
        Assert.That(menu.OffersRename, Is.True);
        Assert.That(menu.OffersMove, Is.False);
        Assert.That(menu.OffersOpen, Is.False);
        Assert.That(menu.OffersDuplicate, Is.False);
    }

    [Test]
    public async Task ThereIsNoMenuForACollectionWhileTheWholeTreeIsShown()
    {
        var tree = await ThreeCollectionTree.CreateAsync(false);

        Assert.That(tree.Sidebar.OpenCollectionMenu(), Is.Null);
    }

    [Test]
    public async Task RenamingTheShownCollectionKeepsTheSelectionAndRenamesItsChoice()
    {
        var tree = await ThreeCollectionTree.CreateAsync(true);
        tree.Sidebar.SelectedNode = tree.Node("R2");
        A.CallTo(() => tree.Fixtures.Collections.RenameAsync(tree.First.Id, "Alpha", A<CancellationToken>._))
            .Invokes(() => tree.Store(tree.First with { Name = "Alpha" }, tree.Second, tree.Third))
            .Returns(Task.FromResult(Result.Success()));
        var collection = tree.Sidebar.Picker.Collection!;
        collection.BeginRename();
        collection.EditName = "Alpha";

        await tree.Sidebar.AcceptRenameAsync(collection);

        Assert.That(tree.ShownName, Is.EqualTo("Alpha"));
        Assert.That(tree.ChoiceNames, Is.EqualTo("Alpha,B,C"));
        Assert.That(tree.SelectedNames, Is.EqualTo("R2"));
    }

    [Test]
    public async Task ARenameInTheHeaderIsSavedWhenAnotherCollectionIsRevealed()
    {
        var tree = await ThreeCollectionTree.CreateAsync(true);
        A.CallTo(() => tree.Fixtures.Collections.RenameAsync(tree.First.Id, "Alpha", A<CancellationToken>._))
            .Invokes(() => tree.Store(tree.First with { Name = "Alpha" }, tree.Second, tree.Third))
            .Returns(Task.FromResult(Result.Success()));
        var collection = tree.Sidebar.Picker.Collection!;
        collection.BeginRename();
        collection.EditName = "Alpha";

        tree.Sidebar.Reveal(tree.Id("R3"));

        Assert.That(tree.ShownName, Is.EqualTo("B"));
        Assert.That(tree.ChoiceNames, Is.EqualTo("Alpha,B,C"));
        Assert.That(tree.SelectedNames, Is.EqualTo("R3"));
        A.CallTo(() => tree.Fixtures.Collections.RenameAsync(A<Guid>._, A<string>._, A<CancellationToken>._)).MustHaveHappenedOnceExactly();
    }

    [TestCase("A", "B")]
    [TestCase("B", "C")]
    [TestCase("C", "B")]
    public async Task DeletingTheShownCollectionShowsTheOneInItsPlaceOrElseTheOneBefore(string deleted, string shown)
    {
        var tree = await ThreeCollectionTree.CreateAsync(true, deleted);
        var left = new[] { tree.First, tree.Second, tree.Third }.Where(collection => collection.Name != deleted).ToArray();
        tree.AcceptDeleteOf(tree.Id(deleted), left);

        tree.Sidebar.OpenCollectionMenu()!.DeleteCommand.Execute(null);

        Assert.That(tree.ShownName, Is.EqualTo(shown));
        Assert.That(tree.Sidebar.Picker.Collection?.Name, Is.EqualTo(shown));
    }

    [Test]
    public async Task WithoutCollectionsNothingIsChosenAndNothingCanBeCreatedInOne()
    {
        var tree = await ThreeCollectionTree.CreateAsync(true);
        tree.Store(tree.First);
        await tree.Sidebar.ReloadAsync();
        tree.AcceptDeleteOf(tree.First.Id);

        tree.Sidebar.OpenCollectionMenu()!.DeleteCommand.Execute(null);

        Assert.That(tree.Sidebar.Picker.HasChoices, Is.False);
        Assert.That(tree.Sidebar.Picker.Collection, Is.Null);
        Assert.That(tree.Sidebar.OpenCollectionMenu(), Is.Null);
        Assert.That(tree.Sidebar.SelectedCollectionId, Is.Null);
        Assert.That(tree.Sidebar.Roots, Is.Empty);
        Assert.That(tree.Sidebar.NewFolderCommand.CanExecute(null), Is.False);
        Assert.That(tree.Sidebar.NewRequestCommand.CanExecute(null), Is.False);
        Assert.That(tree.Sidebar.NewCollectionCommand.CanExecute(null), Is.True);
    }

    [Test]
    public async Task DeletingARowKeepsTheShownCollection()
    {
        var tree = await ThreeCollectionTree.CreateAsync(true, "B");
        tree.Sidebar.SelectedNode = tree.Node("R3");
        A.CallTo(() => tree.Fixtures.Requests.DeleteAsync(tree.Id("R3"), A<CancellationToken>._))
            .Returns(Task.FromResult(Result.Success()));

        tree.Sidebar.DeleteSelectedCommand.Execute(null);

        Assert.That(tree.ShownName, Is.EqualTo("B"));
    }

    [Test]
    public async Task MovingOntoTheShownCollectionPutsTheRowsAtTheEndOfItsRoot()
    {
        var tree = await ThreeCollectionTree.CreateAsync(true);
        tree.Sidebar.Reveal(tree.Id("R1"));
        A.CallTo(() => tree.Fixtures.Tree.MoveAsync(A<RestDraft.Application.Collections.NodeMove>._, A<CancellationToken>._))
            .Returns(Task.FromResult(Result.Success()));

        await tree.Sidebar.MoveAsync([tree.Node("R1")], tree.Sidebar.Picker.Collection!, DropPosition.Inside);

        A.CallTo(() => tree.Fixtures.Tree.MoveAsync(
                A<RestDraft.Application.Collections.NodeMove>.That.Matches(move => move.TargetFolderId == tree.First.Root.Id && move.BeforeRequestId == null),
                A<CancellationToken>._))
            .MustHaveHappenedOnceExactly();
    }

    // Only where a new folder or request goes matters, so none is made.
    private static void RefuseNewItems(ThreeCollectionTree tree)
    {
        var refused = Task.FromResult(Result<Guid>.Failure(new Error(ErrorCategory.Storage, "Not made.")));
        A.CallTo(() => tree.Fixtures.Folders.CreateAsync(A<Guid>._, A<CancellationToken>._)).Returns(refused);
        A.CallTo(() => tree.Fixtures.Requests.CreateAsync(A<Guid>._, A<CancellationToken>._)).Returns(refused);
    }
}
