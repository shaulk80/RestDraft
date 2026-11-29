using NUnit.Framework;
using RestDraft.Application.Exchange;
using RestDraft.Domain.Collections;
using RestDraft.UI.ViewModels;

namespace RestDraft.UI.Tests.ViewModels;

[TestFixture]
public class ImportFolderViewModelTests
{
    private static readonly string[] ExpectedPaths = ["Users", "Users / Admins"];

    private Collection _shop = null!;
    private ImportFolderViewModel _viewModel = null!;
    private int _changes;

    [SetUp]
    public void SetUp()
    {
        var admins = new Folder(Guid.NewGuid(), "Admins", [], []);
        var users = new Folder(Guid.NewGuid(), "Users", [admins], []);
        _shop = new Collection(Guid.NewGuid(), "Shop", new Folder(Guid.NewGuid(), string.Empty, [users], []));
        _viewModel = new ImportFolderViewModel("users");
        _viewModel.Show(_shop);
        _changes = 0;
        _viewModel.Changed += (_, _) => _changes++;
    }

    [Test]
    public void ACollectionStartsAtItsRootAndListsItsFoldersWithTheirPaths()
    {
        Assert.That(_viewModel.IsRoot, Is.True);
        Assert.That(_viewModel.Choice(), Is.EqualTo(new RootImportFolder()));
        Assert.That(_viewModel.Folders.Select(found => found.Path), Is.EqualTo(ExpectedPaths));
        Assert.That(_viewModel.SelectedFolder, Is.SameAs(_viewModel.Folders[0]));
        Assert.That(_viewModel.NewName, Is.EqualTo("users 2"));
    }

    [Test]
    public void TheSelectedFolderIsTheChoiceWhenAnExistingOneIsWanted()
    {
        _viewModel.IsExisting = true;

        _viewModel.SelectedFolder = _viewModel.Folders[1];

        Assert.That(_viewModel.Choice(), Is.EqualTo(new ExistingImportFolder(_viewModel.Folders[1].Folder.Id)));
        Assert.That(_changes, Is.EqualTo(2));
    }

    [Test]
    public void TheTypedNameIsTheChoiceWhenANewFolderIsWanted()
    {
        _viewModel.IsNew = true;

        _viewModel.NewName = "Imported";

        Assert.That(_viewModel.Choice(), Is.EqualTo(new NewImportFolder("Imported")));
        Assert.That(_changes, Is.EqualTo(2));
    }

    // A radio button that is cleared, and a list that loses its selection while it is replaced, say nothing new.
    [Test]
    public void AClearedButtonAndAnEmptySelectionAreIgnored()
    {
        _viewModel.IsRoot = false;
        _viewModel.IsExisting = false;
        _viewModel.SelectedFolder = null;

        Assert.That(_viewModel.IsRoot, Is.True);
        Assert.That(_viewModel.SelectedFolder, Is.Not.Null);
        Assert.That(_changes, Is.Zero);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void ShowingAnotherCollectionStartsAgainWithoutReportingAChange(bool hasCollection)
    {
        _viewModel.IsNew = true;
        _viewModel.NewName = "Typed";
        _changes = 0;
        var empty = new Collection(Guid.NewGuid(), "Empty", new Folder(Guid.NewGuid(), string.Empty, [], []));

        _viewModel.Show(hasCollection ? empty : null);

        Assert.That(_viewModel.IsRoot, Is.True);
        Assert.That(_viewModel.HasFolders, Is.False);
        Assert.That(_viewModel.SelectedFolder, Is.Null);
        Assert.That(_viewModel.NewName, Is.EqualTo("users"));
        Assert.That(_changes, Is.Zero);
    }
}
