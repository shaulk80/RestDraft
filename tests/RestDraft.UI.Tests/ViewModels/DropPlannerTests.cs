using NUnit.Framework;
using RestDraft.UI.ViewModels;

namespace RestDraft.UI.Tests.ViewModels;

// The nodes of ReorderTree: collection C holds the folders F1 (with N1 and N2), F2 and F3, then R1, R2 and R3.
// Dragged nodes are written in tree order, such as "F1,R2".
[TestFixture]
public class DropPlannerTests
{
    private const string Root = "root";
    private const string Nothing = "nothing";

    private ReorderTree _tree = null!;

    [SetUp]
    public async Task SetUp()
    {
        _tree = await ReorderTree.CreateAsync();
    }

    // Folders reorder among the folders. The folders come first, so "before" a request means the end of the folders.
    [TestCase("F1", "F2", DropPosition.After, Root, "F3")]
    [TestCase("F3", "F1", DropPosition.Before, Root, "F1")]
    [TestCase("F1", "F3", DropPosition.After, Root, null)]
    [TestCase("F1", "R1", DropPosition.Before, Root, null)]
    [TestCase("F1", "R3", DropPosition.After, Root, null)]
    [TestCase("F1", "F2", DropPosition.Before, Nothing, null)]
    [TestCase("F2", "F1", DropPosition.After, Nothing, null)]
    [TestCase("F3", "R2", DropPosition.After, Nothing, null)]
    [TestCase("F2", "F2", DropPosition.Before, Nothing, null)]
    [TestCase("F3", "F3", DropPosition.After, Nothing, null)]
    [TestCase("F1,F2", "F3", DropPosition.After, Root, null)]
    [TestCase("F2,F3", "F1", DropPosition.Before, Root, "F1")]
    [TestCase("F1,F3", "F2", DropPosition.Before, Root, "F2")]
    [TestCase("F1,F3", "F2", DropPosition.After, Root, null)]
    [TestCase("F1,F2", "F3", DropPosition.Before, Nothing, null)]
    [TestCase("F2,F3", "F1", DropPosition.After, Nothing, null)]
    [TestCase("F1,F2", "R2", DropPosition.Before, Root, null)]
    public void FoldersDroppedBesideASibling(string sources, string target, DropPosition position, string folder, string? beforeFolder)
    {
        AssertPlan(sources, target, position, folder, beforeFolder, null);
    }

    // Requests reorder among the requests. "Before" a folder means the start of the requests.
    [TestCase("R3", "R1", DropPosition.Before, Root, "R1")]
    [TestCase("R1", "R2", DropPosition.After, Root, "R3")]
    [TestCase("R1", "R3", DropPosition.After, Root, null)]
    [TestCase("R3", "F1", DropPosition.Before, Root, "R1")]
    [TestCase("R3", "F3", DropPosition.After, Root, "R1")]
    [TestCase("R1", "F1", DropPosition.Before, Nothing, null)]
    [TestCase("R1", "R2", DropPosition.Before, Nothing, null)]
    [TestCase("R2", "R1", DropPosition.After, Nothing, null)]
    [TestCase("R3", "R3", DropPosition.After, Nothing, null)]
    [TestCase("R1,R2", "R3", DropPosition.After, Root, null)]
    [TestCase("R1,R3", "R2", DropPosition.Before, Root, "R2")]
    [TestCase("R2,R3", "F1", DropPosition.Before, Root, "R1")]
    [TestCase("R2,R3", "R1", DropPosition.After, Nothing, null)]
    [TestCase("R1,R2", "R3", DropPosition.Before, Nothing, null)]
    [TestCase("R1,R2", "F3", DropPosition.After, Nothing, null)]
    public void RequestsDroppedBesideASibling(string sources, string target, DropPosition position, string folder, string? beforeRequest)
    {
        AssertPlan(sources, target, position, folder, null, beforeRequest);
    }

    // Each kind goes to its own place: beside the target, or at the edge of its kind.
    [TestCase("F1,R1", "F3", DropPosition.After, Root, null, "R2")]
    [TestCase("F3,R3", "R1", DropPosition.Before, Root, null, "R1")]
    [TestCase("F1,R3", "F2", DropPosition.After, Root, "F3", "R1")]
    [TestCase("F3,R1", "F2", DropPosition.After, Nothing, null, null)]
    [TestCase("F3,R1", "R1", DropPosition.After, Nothing, null, null)]
    public void FoldersAndRequestsDroppedBesideASibling(
        string sources,
        string target,
        DropPosition position,
        string folder,
        string? beforeFolder,
        string? beforeRequest)
    {
        AssertPlan(sources, target, position, folder, beforeFolder, beforeRequest);
    }

    // Beside a node in another folder, the nodes go into that folder.
    [TestCase("R2", "N2", DropPosition.Before, "F1", null, "N2")]
    [TestCase("R2", "N2", DropPosition.After, "F1", null, null)]
    [TestCase("R2", "N1", DropPosition.After, "F1", null, "N2")]
    [TestCase("N1", "N2", DropPosition.After, "F1", null, null)]
    [TestCase("N1", "R2", DropPosition.After, Root, null, "R3")]
    [TestCase("N2", "F2", DropPosition.Before, Root, null, "R1")]
    [TestCase("F2,R1", "N2", DropPosition.Before, "F1", null, "N2")]
    [TestCase("F2,R1,R3", "N1", DropPosition.After, "F1", null, "N2")]
    [TestCase("N1,N2", "R2", DropPosition.After, Root, null, "R3")]
    [TestCase("N1,N2", "F2", DropPosition.Before, Root, null, "R1")]
    public void NodesDroppedBesideANodeOfAnotherFolder(
        string sources,
        string target,
        DropPosition position,
        string folder,
        string? beforeFolder,
        string? beforeRequest)
    {
        AssertPlan(sources, target, position, folder, beforeFolder, beforeRequest);
    }

    [TestCase("R1", "F2")]
    [TestCase("F1", "F3")]
    [TestCase("N1", "F1")]
    [TestCase("F2,R1", "F1")]
    [TestCase("N1,N2", "F2")]
    public void DroppingInsideAFolderAppendsToIt(string sources, string target)
    {
        var plan = DropPlanner.Plan(_tree.Nodes(sources), _tree.Node(target), DropPosition.Inside);

        var id = _tree.Node(target).Id;
        Assert.That(plan, Is.EqualTo(new DropPlan(id, null, null, id)));
    }

    [TestCase("N2", "F1")]
    [TestCase("N1,N2", "F1")]
    [TestCase("R3", "C")]
    [TestCase("F3,R3", "C")]
    [TestCase("F2,F3,R2,R3", "C")]
    public void DroppingWhereTheNodesAreLastAlreadyDoesNothing(string sources, string target)
    {
        var plan = DropPlanner.Plan(_tree.Nodes(sources), _tree.Node(target), DropPosition.Inside);

        Assert.That(plan, Is.Null);
    }

    [TestCase("F2", DropPosition.Before)]
    [TestCase("F2", DropPosition.Inside)]
    [TestCase("F2", DropPosition.After)]
    [TestCase("F1,R1", DropPosition.Inside)]
    [TestCase("N1,N2", DropPosition.Inside)]
    public void DroppingOnACollectionAppendsToItsRootFolder(string sources, DropPosition position)
    {
        var collection = _tree.Node("C");

        var plan = DropPlanner.Plan(_tree.Nodes(sources), collection, position);

        Assert.That(plan, Is.EqualTo(new DropPlan(_tree.RootFolderId, null, null, collection.Id)));
    }

    [TestCase("F1", "F1", false)]
    [TestCase("F1", "N1", false)]
    [TestCase("F1", "F2", true)]
    [TestCase("F2", "F1", true)]
    [TestCase("R1", "F1", true)]
    [TestCase("N1", "N1", false)]
    [TestCase("F1,F2", "F2", false)]
    [TestCase("F1,F2", "N1", false)]
    [TestCase("F1,F2", "F3", true)]
    [TestCase("F2,R1", "R1", false)]
    [TestCase("F2,R1", "R2", true)]
    public void NothingCanBeDroppedOnADraggedNodeOrIntoOne(string sources, string target, bool expected)
    {
        var dragged = _tree.Nodes(sources);

        var canDrop = DropPlanner.CanDrop(dragged, _tree.Node(target));
        var plan = DropPlanner.Plan(dragged, _tree.Node(target), DropPosition.Inside);

        Assert.That(canDrop, Is.EqualTo(expected));
        if (!expected)
        {
            Assert.That(plan, Is.Null);
        }
    }

    private void AssertPlan(
        string sources,
        string target,
        DropPosition position,
        string folder,
        string? beforeFolder,
        string? beforeRequest)
    {
        var plan = DropPlanner.Plan(_tree.Nodes(sources), _tree.Node(target), position);

        if (folder == Nothing)
        {
            Assert.That(plan, Is.Null);
            return;
        }

        var folderId = folder == Root ? _tree.RootFolderId : _tree.Node(folder).Id;
        var parent = _tree.Node(target).Parent!;
        var expected = new DropPlan(folderId, _tree.IdOrNull(beforeFolder), _tree.IdOrNull(beforeRequest), parent.Id);
        Assert.That(plan, Is.EqualTo(expected));
    }
}
