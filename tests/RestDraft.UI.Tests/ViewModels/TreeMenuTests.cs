using NUnit.Framework;
using RestDraft.UI.ViewModels;

namespace RestDraft.UI.Tests.ViewModels;

[TestFixture]
public class TreeMenuTests
{
    private ReorderTree _tree = null!;

    [SetUp]
    public async Task SetUp()
    {
        _tree = await ReorderTree.CreateAsync();
    }

    [TestCase("C", false, true, true, false, false)]
    [TestCase("F1", false, false, true, false, true)]
    [TestCase("R1", true, false, false, true, true)]
    public void OneRowOffersWhatItsKindAllows(string row, bool open, bool newCollection, bool newChildren, bool duplicate, bool move)
    {
        var node = _tree.Node(row);

        var menu = _tree.Sidebar.OpenMenu(node);

        Assert.That(menu.OffersOpen, Is.EqualTo(open));
        Assert.That(menu.OffersNewCollection, Is.EqualTo(newCollection));
        Assert.That(menu.OffersNewChildren, Is.EqualTo(newChildren));
        Assert.That(menu.OffersDuplicate, Is.EqualTo(duplicate));
        Assert.That(menu.OffersRename, Is.True);
        Assert.That(menu.OffersMove, Is.EqualTo(move));
        Assert.That(menu.DeleteCommand, Is.SameAs(node.DeleteCommand));
    }

    [TestCase("F1")]
    [TestCase("R2")]
    public void ASelectedRowOfSeveralOffersOnlyMoveAndDeleteAndKeepsTheSelection(string row)
    {
        _tree.Sidebar.Selection.Select(_tree.Nodes("F1,R2"));

        var menu = _tree.Sidebar.OpenMenu(_tree.Node(row));

        Assert.That(
            new[] { menu.OffersOpen, menu.OffersNewCollection, menu.OffersNewChildren, menu.OffersDuplicate, menu.OffersRename },
            Is.All.False);
        Assert.That(menu.OffersMove, Is.True);
        Assert.That(menu.DeleteCommand, Is.SameAs(_tree.Sidebar.DeleteSelectedCommand));
        Assert.That(_tree.Sidebar.Selection.Items, Has.Count.EqualTo(2));
    }

    [TestCase("R3", true)]
    [TestCase("N1", true)]
    [TestCase("F2", false)]
    public void ARowThatIsNotSelectedBecomesTheOnlyOneAndGetsItsOwnMenu(string row, bool isRequest)
    {
        _tree.Sidebar.Selection.Select(_tree.Nodes("F1,R2"));
        var node = _tree.Node(row);

        var menu = _tree.Sidebar.OpenMenu(node);

        Assert.That(_tree.Sidebar.Selection.Items, Is.EqualTo(new[] { node }));
        Assert.That(menu.OffersRename, Is.True);
        Assert.That(menu.OffersOpen, Is.EqualTo(isRequest));
        Assert.That(menu.DeleteCommand, Is.SameAs(node.DeleteCommand));
    }
}
