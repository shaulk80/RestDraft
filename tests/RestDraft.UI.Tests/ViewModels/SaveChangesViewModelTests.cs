using NUnit.Framework;
using RestDraft.UI.ViewModels;

namespace RestDraft.UI.Tests.ViewModels;

[TestFixture]
public class SaveChangesViewModelTests
{
    [Test]
    public void OneRequestNamesIt()
    {
        var viewModel = new SaveChangesViewModel("Login");

        Assert.That(viewModel.Message, Is.EqualTo("\"Login\" has unsaved changes. Save them before closing?"));
    }

    [TestCase(new[] { "Login" }, "\"Login\" has unsaved changes. Save it before closing all tabs?")]
    [TestCase(new[] { "Login", "Search" }, "2 requests have unsaved changes: \"Login\" and \"Search\". Save them before closing all tabs?")]
    [TestCase(new[] { "Login", "Search", "Untitled" }, "3 requests have unsaved changes: \"Login\", \"Search\" and \"Untitled\". Save them before closing all tabs?")]
    [TestCase(new[] { "A", "B", "C", "D", "E" }, "5 requests have unsaved changes: \"A\", \"B\", \"C\", \"D\" and \"E\". Save them before closing all tabs?")]
    [TestCase(new[] { "A", "B", "C", "D", "E", "F", "G", "H" }, "8 requests have unsaved changes: \"A\", \"B\", \"C\", \"D\", \"E\" and 3 more. Save them before closing all tabs?")]
    public void ClosingAllTabsListsTheNames(string[] names, string expected)
    {
        var viewModel = new SaveChangesViewModel(names);

        Assert.That(viewModel.Message, Is.EqualTo(expected));
    }
}
