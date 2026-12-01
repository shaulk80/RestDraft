using NUnit.Framework;
using RestDraft.Domain.Collections;
using RestDraft.UI.Services;
using RestDraft.UI.ViewModels;

namespace RestDraft.UI.Tests.ViewModels;

[TestFixture]
public class SaveDestinationViewModelTests
{
    private static readonly Folder ShopFolder = new(
        Guid.NewGuid(),
        string.Empty,
        [new Folder(Guid.NewGuid(), "Users", [], [])],
        [new RequestDefinition { Id = Guid.NewGuid(), Name = "Login", Url = "https://example.com" }]);

    private static readonly Collection Shop = new(Guid.NewGuid(), "Shop", ShopFolder);

    [Test]
    public void TheFirstCollectionIsSelectedByDefault()
    {
        var viewModel = new SaveDestinationViewModel("Login", [Shop]);

        Assert.That(viewModel.SelectedFolder, Is.SameAs(viewModel.Roots[0]));
        Assert.That(viewModel.CanSave, Is.True);
    }

    // For the collection the new request goes into its root folder, and the collection's node is expanded.
    [Test]
    public void DestinationInACollectionUsesItsRootFolderAndTheTrimmedName()
    {
        var viewModel = new SaveDestinationViewModel("  Login  ", [Shop]);

        Assert.That(viewModel.Destination, Is.EqualTo(new SaveDestination(ShopFolder.Id, Shop.Id, "Login")));
    }

    [Test]
    public void DestinationInAFolderUsesThatFolder()
    {
        var viewModel = new SaveDestinationViewModel("Login", [Shop]);
        var users = ShopFolder.Folders[0].Id;

        viewModel.SelectedFolder = PickerPaths.Node(viewModel.Roots, "Shop/Users");

        Assert.That(viewModel.Destination, Is.EqualTo(new SaveDestination(users, users, "Login")));
    }

    [TestCase("Login", "'Login' is already used in this folder. The request will be saved as 'Login 2'.")]
    [TestCase("  login  ", "'login' is already used in this folder. The request will be saved as 'login 2'.")]
    [TestCase("Users", "'Users' is already used in this folder. The request will be saved as 'Users 2'.")]
    [TestCase("Logout", "")]
    [TestCase("   ", "")]
    public void WarnsWhenTheNameIsTakenInTheSelectedFolder(string name, string expectedWarning)
    {
        var viewModel = new SaveDestinationViewModel(name, [Shop]);

        Assert.That(viewModel.NameWarning, Is.EqualTo(expectedWarning));
    }

    [Test]
    public void WarningFollowsTheNameAndTheFolder()
    {
        var blog = new Collection(Guid.NewGuid(), "Blog", new Folder(Guid.NewGuid(), string.Empty, [], []));
        var viewModel = new SaveDestinationViewModel("Login", [Shop, blog]);
        var shop = viewModel.Roots[0];
        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        viewModel.SelectedFolder = viewModel.Roots[1];
        viewModel.SelectedFolder = shop;
        viewModel.Name = "Other";

        Assert.That(changed.Count(name => name == nameof(SaveDestinationViewModel.NameWarning)), Is.EqualTo(3));
        Assert.That(viewModel.NameWarning, Is.Empty);
    }

    [TestCase("")]
    [TestCase("   ")]
    public void NameMustNotBeBlank(string name)
    {
        var viewModel = new SaveDestinationViewModel(name, [Shop]);

        Assert.That(viewModel.CanSave, Is.False);
        Assert.That(viewModel.Destination, Is.Null);
    }

    [Test]
    public void SaveIsNotPossibleWithoutFolder()
    {
        var viewModel = new SaveDestinationViewModel("Login", []);

        Assert.That(viewModel.CanSave, Is.False);
        Assert.That(viewModel.Destination, Is.Null);
    }

    [Test]
    public void ChangingNameUpdatesCanSave()
    {
        var viewModel = new SaveDestinationViewModel("Login", [Shop]);

        viewModel.Name = string.Empty;

        Assert.That(viewModel.CanSave, Is.False);
    }
}
