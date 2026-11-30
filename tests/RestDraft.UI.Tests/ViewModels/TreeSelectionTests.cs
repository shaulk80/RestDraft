using NUnit.Framework;
using RestDraft.UI.ViewModels;

namespace RestDraft.UI.Tests.ViewModels;

// The nodes of ReorderTree: collection C holds the folders F1 (with N1 and N2), F2 and F3, then R1, R2 and R3.
// Clicks are written as "F1,+R2,^R3": a plain click on F1, a Ctrl+click on R2 and a Shift+click on R3.
[TestFixture]
public class TreeSelectionTests
{
    private const char ControlClick = '+';
    private const char ShiftClick = '^';

    private ReorderTree _tree = null!;
    private TreeSelection _selection = null!;

    [SetUp]
    public async Task SetUp()
    {
        _tree = await ReorderTree.CreateAsync();
        _selection = _tree.Sidebar.Selection;
    }

    [TestCase("R1,+R3", "R1,R3")]
    [TestCase("R3,+R1", "R1,R3")]
    [TestCase("R1,+R2,+R3,+R2", "R1,R3")]
    [TestCase("R1,+F2", "F2,R1")]
    [TestCase("+R2", "R2")]
    [TestCase("R1,+R1", "")]
    [TestCase("C,+C", "")]
    public void ControlClickAddsOrRemovesARow(string clicks, string selected)
    {
        var accepted = Click(clicks);

        Assert.That(accepted, Is.True);
        AssertSelected(selected);
    }

    [TestCase("R1,^R3", "R1,R2,R3")]
    [TestCase("R3,^R1", "R1,R2,R3")]
    [TestCase("F2,^R2", "F2,F3,R1,R2")]
    [TestCase("R2,^F2", "F2,F3,R1,R2")]
    [TestCase("R2,^R2", "R2")]
    [TestCase("R2,^R3,^R1", "R1,R2")]
    [TestCase("R1,^R3,^R2", "R1,R2")]
    [TestCase("R1,+R3,^R2", "R2,R3")]
    [TestCase("R1,+R2,+R2,^R3", "R2,R3")]
    [TestCase("^R2", "R2")]
    [TestCase("N1,^N2", "N1,N2")]
    [TestCase("C,^C", "C")]
    public void ShiftClickSelectsTheSiblingsFromTheLastRowClickedWithoutShift(string clicks, string selected)
    {
        var accepted = Click(clicks);

        Assert.That(accepted, Is.True);
        AssertSelected(selected);
    }

    [TestCase("R1,+N1", "R1")]
    [TestCase("R1,^N1", "R1")]
    [TestCase("N1,+N2,+R1", "N1,N2")]
    [TestCase("R1,+C", "R1")]
    [TestCase("R1,^C", "R1")]
    [TestCase("C,+R1", "C")]
    [TestCase("C,^R1", "C")]
    public void AClickOnARowWithAnotherParentChangesNothing(string clicks, string selected)
    {
        var accepted = Click(clicks);

        Assert.That(accepted, Is.False);
        AssertSelected(selected);
    }

    [TestCase("R2", "F1,F2,F3,R1,R2,R3")]
    [TestCase("N2", "N1,N2")]
    [TestCase("N1,+N2", "N1,N2")]
    [TestCase("C", "C")]
    [TestCase("", "")]
    public void SelectSiblingsSelectsAllRowsBesideTheSelectedOne(string clicks, string selected)
    {
        Click(clicks);

        _selection.SelectSiblings();

        AssertSelected(selected);
    }

    [TestCase("R1,+R2", "R3")]
    [TestCase("R1,^R3", "F1")]
    [TestCase("R1,+N1", "N2")]
    public void SelectingOnlyOneRowCollapsesTheSelection(string clicks, string node)
    {
        Click(clicks);

        _selection.SelectOnly(_tree.Node(node));

        AssertSelected(node);
        Assert.That(_selection.Primary, Is.SameAs(_tree.Node(node)));
        Assert.That(_selection.IsMultiple, Is.False);
    }

    // The primary row is what SelectedNode of the tree shows, so it must always be one of the selected rows.
    [TestCase("R1,+R2", "R1")]
    [TestCase("R1,+R2,+R1", "R2")]
    [TestCase("R3,^R1", "R3")]
    [TestCase("R1,+R1", null)]
    public void ThePrimaryRowIsOneOfTheSelectedRows(string clicks, string? primary)
    {
        Click(clicks);

        Assert.That(_tree.Sidebar.SelectedNode?.Name, Is.EqualTo(primary));
    }

    [Test]
    public void SettingASelectedRowAsPrimaryKeepsTheSelection()
    {
        Click("R1,+R2");

        _tree.Sidebar.SelectedNode = _tree.Node("R2");

        AssertSelected("R1,R2");
    }

    [Test]
    public void SettingARowThatIsNotSelectedAsPrimarySelectsOnlyThatRow()
    {
        Click("R1,+R2");

        _tree.Sidebar.SelectedNode = _tree.Node("F1");

        AssertSelected("F1");
    }

    // The tree changes the selected rows itself on arrow keys. A range then starts at the row it selected.
    [Test]
    public void AfterAChangeMadeByTheTreeARangeStartsAtThePrimaryRow()
    {
        Click("R1");
        _selection.Items.Clear();
        _selection.Items.Add(_tree.Node("R2"));
        _tree.Sidebar.SelectedNode = _tree.Node("R2");

        _selection.SelectRange(_tree.Node("R3"));

        AssertSelected("R2,R3");
    }

    // True when the last click was accepted.
    private bool Click(string clicks)
    {
        var accepted = true;
        foreach (var click in clicks.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var node = _tree.Node(click.TrimStart(ControlClick, ShiftClick));
            if (click[0] == ControlClick)
            {
                accepted = _selection.Toggle(node);
            }
            else if (click[0] == ShiftClick)
            {
                accepted = _selection.SelectRange(node);
            }
            else
            {
                _selection.SelectOnly(node);
                accepted = true;
            }
        }

        return accepted;
    }

    private void AssertSelected(string names)
    {
        var expected = names.Split(',', StringSplitOptions.RemoveEmptyEntries);
        Assert.That(_selection.InTreeOrder().Select(node => node.Name), Is.EqualTo(expected));
    }
}
