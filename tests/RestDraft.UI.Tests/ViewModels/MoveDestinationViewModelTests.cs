using NUnit.Framework;
using RestDraft.Application.Collections;
using RestDraft.Domain.Collections;
using RestDraft.UI.ViewModels;

namespace RestDraft.UI.Tests.ViewModels;

// Collection "Shop": the folder "Users" holds the folder "Admins" (with "Owners" in it) and the request "Login"; beside
// it are the folders "Orders" and "Archive" and the request "Health". The folder "Orders" holds a request "Login" too,
// and "Archive" holds a folder "Users" and a request "Health". Collection "Blog" is empty. Tests name the moved items
// in a list such as "Users,Health", and folders of the dialog's tree as paths.
[TestFixture]
public class MoveDestinationViewModelTests
{
    private const string Clash = "A folder or request named 'Login' already exists here.";

    private readonly Dictionary<string, Guid> _ids = [];
    private IReadOnlyList<Collection> _collections = null!;

    [SetUp]
    public void SetUp()
    {
        _ids.Clear();
        var admins = Folder("Admins", [Folder("Owners")]);
        var users = Folder("Users", [admins], [Request("Login")]);
        var orders = Folder("Orders", requests: [Request("Login", "OrderLogin")]);
        var archive = Folder("Archive", [Folder("Users", key: "OldUsers")], [Request("Health", "OldHealth")]);
        var shop = Folder("ShopRoot", [users, orders, archive], [Request("Health")]);
        _collections = [Collection("Shop", shop), Collection("Blog", Folder("BlogRoot"))];
    }

    // One request, one folder and a mixed selection. The moved folders and what they hold are left out. The current
    // folder, marked with a star, is shown, because other folders can lie in it.
    [TestCase("Login", "Shop|Shop/Users*|Shop/Users/Admins|Shop/Users/Admins/Owners|Shop/Orders|Shop/Archive|Shop/Archive/Users|Blog")]
    [TestCase("Admins", "Shop|Shop/Users*|Shop/Orders|Shop/Archive|Shop/Archive/Users|Blog")]
    [TestCase("Users", "Shop*|Shop/Orders|Shop/Archive|Shop/Archive/Users|Blog")]
    [TestCase("Users,Health", "Shop*|Shop/Orders|Shop/Archive|Shop/Archive/Users|Blog")]
    [TestCase("Orders,Archive", "Shop*|Shop/Users|Shop/Users/Admins|Shop/Users/Admins/Owners|Blog")]
    public void ShowsEveryFolderOutsideTheMovedOnes(string moved, string shown)
    {
        var viewModel = Create(moved);

        var paths = Paths(viewModel).Select(found => found.Node.IsCurrent ? found.Path + "*" : found.Path);

        Assert.That(paths, Is.EqualTo(shown.Split('|')));
    }

    [TestCase("Health", "Shop|Blog")]
    [TestCase("Login", "Shop|Shop/Users|Blog")]
    [TestCase("Owners", "Shop|Shop/Users|Shop/Users/Admins|Blog")]
    [TestCase("OldHealth", "Shop|Shop/Archive|Blog")]
    public void OpensTheCollectionsAndTheWayToTheCurrentFolder(string moved, string open)
    {
        var viewModel = Create(moved);

        var expanded = Paths(viewModel).Where(found => found.Node.IsExpanded).Select(found => found.Path);

        Assert.That(expanded, Is.EqualTo(open.Split('|')));
    }

    [TestCase("Health", "Shop")]
    [TestCase("Login", "Shop/Users")]
    [TestCase("Owners", "Shop/Users/Admins")]
    public void StartsWithTheCurrentFolderChosenWhichCannotBeMovedInto(string moved, string current)
    {
        var viewModel = Create(moved);

        Assert.That(viewModel.SelectedFolder, Is.SameAs(Node(viewModel, current)));
        Assert.That(viewModel.CanMove, Is.False);
        Assert.That(viewModel.TargetFolderId, Is.Null);
        Assert.That(viewModel.Warning, Is.Empty);
    }

    [TestCase("Login", "Shop/Archive", "")]
    [TestCase("Login", "Shop/Orders", Clash)]
    [TestCase("Users", "Shop/Archive", "A folder or request named 'Users' already exists here.")]
    [TestCase("Users,Health", "Shop/Archive", "Folders or requests named 'Users' and 'Health' already exist here.")]
    [TestCase("Users,Health", "Blog", "")]
    public void AFolderThatUsesOneOfTheNamesCannotBeMovedIntoAndTheDialogSaysWhich(string moved, string chosen, string warning)
    {
        var viewModel = Create(moved);

        viewModel.SelectedFolder = Node(viewModel, chosen);

        var canMove = warning.Length == 0;
        Assert.That(viewModel.Warning, Is.EqualTo(warning));
        Assert.That(viewModel.CanMove, Is.EqualTo(canMove));
        Assert.That(viewModel.TargetFolderId, Is.EqualTo(canMove ? viewModel.SelectedFolder!.Folder.Id : (Guid?)null));
    }

    // The root folder of a collection, not the collection, is what the items move into.
    [Test]
    public void ChoosingACollectionTargetsItsRootFolder()
    {
        var viewModel = Create("Login");

        viewModel.SelectedFolder = Node(viewModel, "Blog");

        Assert.That(viewModel.TargetFolderId, Is.EqualTo(_ids["BlogRoot"]));
    }

    [Test]
    public void TheButtonAndTheWarningFollowTheChoice()
    {
        var viewModel = Create("Login");
        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        viewModel.SelectedFolder = Node(viewModel, "Shop/Orders");
        viewModel.SelectedFolder = Node(viewModel, "Shop/Archive");

        Assert.That(changed.Count(name => name == nameof(MoveDestinationViewModel.CanMove)), Is.EqualTo(2));
        Assert.That(changed.Count(name => name == nameof(MoveDestinationViewModel.Warning)), Is.EqualTo(2));
    }

    [Test]
    public void WithNoOtherFolderTheDialogSaysSo()
    {
        var only = Folder("OnlyRoot", requests: [Request("Ping")]);
        _collections = [Collection("Only", only)];

        var viewModel = Create("Ping");

        Assert.That(viewModel.CanMove, Is.False);
        Assert.That(viewModel.Warning, Is.EqualTo("There is no other folder to move into."));
    }

    private static IEnumerable<PickerPath> Paths(MoveDestinationViewModel viewModel)
    {
        return PickerPaths.Of(viewModel.Roots);
    }

    private static FolderPickerNodeViewModel Node(MoveDestinationViewModel viewModel, string path)
    {
        return PickerPaths.Node(viewModel.Roots, path);
    }

    private static Collection Collection(string name, Folder root)
    {
        return new Collection(Guid.NewGuid(), name, root);
    }

    private MoveDestinationViewModel Create(string moved)
    {
        var ids = moved.Split(',').Select(name => _ids[name]).ToList();
        var found = SiblingNodes.Find(_collections, ids, "The item to move");
        Assert.That(found.IsSuccess, Is.True, found.Error?.Message);
        return new MoveDestinationViewModel(found.Value!, _collections);
    }

    // The key is what tests call the node, when two nodes have one name.
    private Folder Folder(
        string name,
        IReadOnlyList<Folder>? folders = null,
        IReadOnlyList<RequestDefinition>? requests = null,
        string? key = null)
    {
        var folder = new Folder(Guid.NewGuid(), name, folders ?? [], requests ?? []);
        _ids[key ?? name] = folder.Id;
        return folder;
    }

    private RequestDefinition Request(string name, string? key = null)
    {
        var request = new RequestDefinition { Id = Guid.NewGuid(), Name = name };
        _ids[key ?? name] = request.Id;
        return request;
    }
}
