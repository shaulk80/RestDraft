using NUnit.Framework;
using RestDraft.Domain.Collections;
using RestDraft.UI.ViewModels;

namespace RestDraft.UI.Tests.ViewModels;

// Collection "Shop": the folder "Users", which holds the folder "Admins" and a request. Collection "Blog" is empty.
// What changes when items are moved is covered by MoveDestinationViewModelTests.
[TestFixture]
public class FolderPickerNodesTests
{
    private static readonly string[] EveryPath = ["Shop", "Shop/Users", "Shop/Users/Admins", "Blog"];
    private static readonly string[] Collections = ["Shop", "Blog"];

    private Collection _shop = null!;
    private IReadOnlyList<FolderPickerNodeViewModel> _roots = null!;

    [SetUp]
    public void SetUp()
    {
        var admins = new Folder(Guid.NewGuid(), "Admins", [], []);
        var users = new Folder(Guid.NewGuid(), "Users", [admins], [new RequestDefinition { Id = Guid.NewGuid(), Name = "Login" }]);
        _shop = new Collection(Guid.NewGuid(), "Shop", new Folder(Guid.NewGuid(), string.Empty, [users], []));
        var blog = new Collection(Guid.NewGuid(), "Blog", new Folder(Guid.NewGuid(), string.Empty, [], []));
        _roots = FolderPickerNodes.From([_shop, blog]);
    }

    [Test]
    public void ListsTheCollectionsAndTheirFoldersWithoutRequests()
    {
        var paths = PickerPaths.Of(_roots).Select(found => found.Path);

        Assert.That(paths, Is.EqualTo(EveryPath));
    }

    [Test]
    public void OnlyTheCollectionsStartOpenAndNoFolderIsMarkedAsCurrent()
    {
        var nodes = PickerPaths.Of(_roots).ToList();

        Assert.That(nodes.Where(found => found.Node.IsExpanded).Select(found => found.Path), Is.EqualTo(Collections));
        Assert.That(nodes.Select(found => found.Node.IsCurrent), Is.All.False);
    }

    // The node of the Collections tree for a collection is the collection itself, not its root folder.
    [Test]
    public void ACollectionStandsForItsRootFolderAndExpandsItsOwnNode()
    {
        var shop = PickerPaths.Node(_roots, "Shop");

        Assert.That(shop.IsCollection, Is.True);
        Assert.That(shop.Folder, Is.SameAs(_shop.Root));
        Assert.That(shop.ExpandId, Is.EqualTo(_shop.Id));
    }

    [Test]
    public void AFolderExpandsItself()
    {
        var users = PickerPaths.Node(_roots, "Shop/Users");

        Assert.That(users.IsFolder, Is.True);
        Assert.That(users.Folder, Is.SameAs(_shop.Root.Folders[0]));
        Assert.That(users.ExpandId, Is.EqualTo(users.Folder.Id));
    }
}
