using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FakeItEasy;
using NUnit.Framework;
using RestDraft.Application.Collections;
using RestDraft.Domain.Collections;
using RestDraft.Domain.Results;
using RestDraft.UI.Behaviors;
using RestDraft.UI.Services;
using RestDraft.UI.Tests.ViewModels;
using RestDraft.UI.ViewModels;
using RestDraft.UI.Views;

namespace RestDraft.UI.Tests.Views;

// Selecting, dragging and deleting several rows with the mouse and the keyboard. Collection C is open and shows the
// folders F1 (closed, with N1), F2 and F3 and the requests R1, R2 and R3. Collection D is empty.
[TestFixture]
public class CollectionsTreeMultiSelectViewTests
{
    private static readonly string[] SeveralRowItems = ["Move to...", "Delete"];
    private static readonly string[] RequestItems = ["Open", "Duplicate", "Rename", "Move to...", "Delete"];
    private static readonly string[] MovedNames = ["F3", "R2"];
    private const string DifferentParent = "Only items in the same folder can be selected together.";

    private Window _window = null!;
    private CollectionsTreeView _view = null!;
    private CollectionsTreeViewModel _sidebar = null!;
    private TreeFixtures _fixtures = null!;
    private List<Guid> _opened = null!;

    [SetUp]
    public void SetUp()
    {
        _opened = [];
    }

    [TearDown]
    public void TearDown()
    {
        _window.Close();
    }

    [AvaloniaTest]
    public async Task ControlClickAddsAndRemovesRows()
    {
        await OpenAsync();
        Click("R1");

        Click("R3", RawInputModifiers.Control);
        Click("F2", RawInputModifiers.Control);
        AssertSelected("F2,R1,R3");

        Click("R1", RawInputModifiers.Control);
        AssertSelected("F2,R3");

        Click("F2", RawInputModifiers.Control);
        Click("R3", RawInputModifiers.Control);
        AssertSelected(string.Empty);
    }

    [AvaloniaTest]
    public async Task ShiftClickSelectsARangeThatStartsAtTheLastRowClickedWithoutShift()
    {
        await OpenAsync();
        Click("F2");

        Click("R2", RawInputModifiers.Shift);
        AssertSelected("F2,F3,R1,R2");

        Click("F1", RawInputModifiers.Shift);
        AssertSelected("F1,F2");

        Click("R3");
        Click("R1", RawInputModifiers.Shift);
        AssertSelected("R1,R2,R3");
    }

    // The rows of an open folder lie between its row and the next one, and are not part of a range.
    [AvaloniaTest]
    public async Task ARangeRunsOverSiblingsAndNotOverTheRowsInsideThem()
    {
        await OpenAsync();
        ClickExpander("F1");
        Click("F1");

        Click("F2", RawInputModifiers.Shift);

        AssertSelected("F1,F2");
    }

    [TestCase(RawInputModifiers.Control)]
    [TestCase(RawInputModifiers.Shift)]
    [AvaloniaTest]
    public async Task AModifiedClickOnARowWithAnotherParentChangesNothingAndSaysWhy(RawInputModifiers modifiers)
    {
        await OpenAsync();
        Click("R1");

        Click("D", modifiers);

        AssertSelected("R1");
        Assert.That(_sidebar.StatusMessage, Is.EqualTo(DifferentParent));
    }

    [TestCase(RawInputModifiers.Control)]
    [TestCase(RawInputModifiers.Shift)]
    [AvaloniaTest]
    public async Task ModifiedClicksOpenNoRequest(RawInputModifiers modifiers)
    {
        await OpenAsync();
        _sidebar.OpensOnSingleClick = true;

        Click("R1", modifiers);
        Click("R3", modifiers);
        Click("R3", modifiers);

        Assert.That(_opened, Is.Empty);
    }

    [AvaloniaTest]
    public async Task QuickControlClicksOpenNoRequestWhenADoubleClickOpens()
    {
        await OpenAsync();

        Click("R1", RawInputModifiers.Control);
        Click("R1", RawInputModifiers.Control);

        Assert.That(_opened, Is.Empty);
    }

    [TestCase(false)]
    [TestCase(true)]
    [AvaloniaTest]
    public async Task APlainPressOnASelectedRowKeepsTheSelectionUntilItIsReleased(bool singleClickOpens)
    {
        await OpenAsync();
        _sidebar.OpensOnSingleClick = singleClickOpens;
        Select("R1,R2,R3");

        _window.MouseDown(PointOf("R2"), MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        AssertSelected("R1,R2,R3");
        Assert.That(_opened, Is.Empty);

        _window.MouseUp(PointOf("R2"), MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        AssertSelected("R2");
        Assert.That(_opened, Has.Count.EqualTo(singleClickOpens ? 1 : 0));
        Assert.That(FocusedNode(), Is.EqualTo("R2"));
    }

    [AvaloniaTest]
    public async Task DoubleClickingARowOfSeveralOpensItWhenADoubleClickOpens()
    {
        await OpenAsync();
        Select("R1,R2");

        Click("R2");
        Click("R2");

        AssertSelected("R2");
        Assert.That(_opened, Has.Count.EqualTo(1));
    }

    [AvaloniaTest]
    public async Task APlainClickOnARowThatIsNotSelectedSelectsOnlyIt()
    {
        await OpenAsync();
        Select("R1,R2");

        Click("F3");

        AssertSelected("F3");
        Assert.That(_sidebar.SelectedNode?.Name, Is.EqualTo("F3"));
    }

    [AvaloniaTest]
    public async Task ArrowKeysCollapseTheSelectionAndARangeThenStartsAtTheRowTheyReached()
    {
        await OpenAsync();
        Click("F2");
        Click("R1", RawInputModifiers.Control);

        Press(PhysicalKey.ArrowDown, RawInputModifiers.None);
        AssertSelected("R2");

        Click("R3", RawInputModifiers.Shift);
        AssertSelected("R2,R3");
    }

    [AvaloniaTest]
    public async Task ControlASelectsTheSiblingsOfTheSelectedRowOnly()
    {
        await OpenAsync();
        ClickExpander("F1");
        Click("R2");

        Press(PhysicalKey.A, RawInputModifiers.Control);

        AssertSelected("F1,F2,F3,R1,R2,R3");
    }

    [AvaloniaTest]
    public async Task ControlSpaceFollowsTheSameRuleAsControlClick()
    {
        await OpenAsync();
        Click("R1");
        Click("D", RawInputModifiers.Control);

        Press(PhysicalKey.Space, RawInputModifiers.Control);

        AssertSelected("R1");
        Assert.That(FocusedNode(), Is.EqualTo("D"));

        Click("R2", RawInputModifiers.Control);
        Press(PhysicalKey.Space, RawInputModifiers.Control);

        AssertSelected("R1");
    }

    [TestCase(RawInputModifiers.None)]
    [TestCase(RawInputModifiers.Control)]
    [TestCase(RawInputModifiers.Shift)]
    [AvaloniaTest]
    public async Task RightClickOnASelectedRowKeepsTheSelectionAndOffersOnlyMoveAndDelete(RawInputModifiers modifiers)
    {
        await OpenAsync();
        Select("R1,R2");

        RightClick("R2", modifiers);

        AssertSelected("R1,R2");
        Assert.That(VisibleMenuItems(), Is.EqualTo(SeveralRowItems));
    }

    [TestCase(RawInputModifiers.None)]
    [TestCase(RawInputModifiers.Control)]
    [AvaloniaTest]
    public async Task RightClickOnARowThatIsNotSelectedSelectsOnlyItAndOffersItsOwnItems(RawInputModifiers modifiers)
    {
        await OpenAsync();
        Select("R1,R2");

        RightClick("R3", modifiers);

        AssertSelected("R3");
        Assert.That(VisibleMenuItems(), Is.EqualTo(RequestItems));
    }

    [AvaloniaTest]
    public async Task ShiftF10OnARowOfSeveralKeepsTheSelection()
    {
        await OpenAsync();
        Click("R1");
        Click("R3", RawInputModifiers.Control);

        Press(PhysicalKey.F10, RawInputModifiers.Shift);

        AssertSelected("R1,R3");
        Assert.That(VisibleMenuItems(), Is.EqualTo(SeveralRowItems));
    }

    [AvaloniaTest]
    public async Task DeleteInTheMenuDeletesAllSelectedRows()
    {
        await OpenAsync();
        var deletes = RecordDeletes();
        var expected = Ids("R1,R2");
        Select("R1,R2");
        RightClick("R1", RawInputModifiers.None);
        var delete = _view.GetLogicalDescendants().OfType<MenuItem>().First(item => item.Header as string == "Delete");

        ClickAt(Center(delete), RawInputModifiers.None);

        Assert.That(deletes.Single(), Is.EqualTo(expected));
    }

    [AvaloniaTest]
    public async Task DeleteKeyWithSeveralRowsAsksOnceAndDeletesThem()
    {
        await OpenAsync();
        var deletes = RecordDeletes();
        var expected = Ids("F2,R3");
        Click("R3");
        Click("F2", RawInputModifiers.Control);

        Press(PhysicalKey.Delete, RawInputModifiers.None);

        A.CallTo(() => _fixtures.Confirmations.ConfirmAsync(A<ConfirmationRequest>._, A<CancellationToken>._)).MustHaveHappenedOnceExactly();
        Assert.That(deletes.Single(), Is.EqualTo(expected));
    }

    [TestCase(PhysicalKey.F2)]
    [TestCase(PhysicalKey.Enter)]
    [AvaloniaTest]
    public async Task F2AndEnterDoNothingWithSeveralRows(PhysicalKey key)
    {
        await OpenAsync();
        Click("R1");
        Click("R2", RawInputModifiers.Control);

        Press(key, RawInputModifiers.None);

        AssertSelected("R1,R2");
        Assert.That(_opened, Is.Empty);
        Assert.That(_sidebar.Selection.Items, Has.All.Property(nameof(TreeNodeViewModel.IsEditing)).False);
    }

    // A move of more than a few pixels with the button down starts a drag, which the headless platform runs itself.
    [AvaloniaTest]
    public async Task DraggingARowOfSeveralKeepsTheSelectionAndDropsAllOfThem()
    {
        await OpenAsync();
        var moves = RecordMoves();
        Select("R1,R3");
        var expected = Ids("R1,R3");
        var target = PointOf("D");

        _window.MouseDown(PointOf("R3"), MouseButton.Left);
        _window.MouseMove(PointOf("R3") + new Point(0, 12), RawInputModifiers.LeftMouseButton);
        Dispatcher.UIThread.RunJobs();
        _window.MouseMove(target, RawInputModifiers.LeftMouseButton);
        Dispatcher.UIThread.RunJobs();
        _window.MouseUp(target, MouseButton.Left);
        await SettleAsync();

        Assert.That(moves.Single().NodeIds, Is.EqualTo(expected));
        Assert.That(_opened, Is.Empty);
    }

    [AvaloniaTest]
    public async Task DroppingTwoRowsMovesThemInOneCall()
    {
        await OpenAsync();
        var moves = RecordMoves();
        var dragged = Nodes("F3,R2");
        var targetId = Node("F2").Id;

        await DropAsync(dragged, "F2");

        var move = moves.Single();
        Assert.That(move.NodeIds, Is.EqualTo(dragged.Select(node => node.Id)));
        Assert.That(move.TargetFolderId, Is.EqualTo(targetId));
    }

    [TestCase("R2")]
    [TestCase("N1")]
    [AvaloniaTest]
    public async Task NoDropIsOfferedOnADraggedRowOrInsideADraggedFolder(string target)
    {
        await OpenAsync();
        var moves = RecordMoves();
        ClickExpander("F1");

        await DropAsync(Nodes("F1,R2"), target);

        Assert.That(moves, Is.Empty);
        Assert.That(DropIndicatorBorder().IsVisible, Is.False);
    }

    // The tree is built anew after a move, and the moved rows must show as selected.
    [AvaloniaTest]
    public async Task MovedRowsAreShownAsSelectedAfterTheMove()
    {
        await OpenAsync();
        RecordMoves();

        await DropAsync(Nodes("F3,R2"), "F2");

        var marked = _view.GetVisualDescendants().OfType<TreeViewItem>()
            .Where(item => item.IsSelected)
            .Select(item => ((TreeNodeViewModel)item.DataContext!).Name);
        Assert.That(marked, Is.EqualTo(MovedNames));
        AssertSelected("F3,R2");
    }

    private async Task OpenAsync()
    {
        var folders = new[]
        {
            new Folder(Guid.NewGuid(), "F1", [], [Request("N1")]),
            TreeFixtures.CreateFolder("F2"),
            TreeFixtures.CreateFolder("F3"),
        };
        var root = new Folder(Guid.NewGuid(), string.Empty, folders, [Request("R1"), Request("R2"), Request("R3")]);
        _fixtures = new TreeFixtures();
        _fixtures.SetCollections([
            new Collection(Guid.NewGuid(), "C", root),
            new Collection(Guid.NewGuid(), "D", TreeFixtures.CreateFolder(string.Empty)),
        ]);
        _sidebar = _fixtures.CreateSidebar();
        _sidebar.RequestOpenRequested += _opened.Add;
        await _sidebar.ReloadAsync();
        _view = new CollectionsTreeView { DataContext = _sidebar };
        _window = new Window
        {
            Width = 400,
            Height = 600,
            Content = _view,
        };
        _window.Show();
        Dispatcher.UIThread.RunJobs();
        ClickExpander("C");
    }

    private static RequestDefinition Request(string name)
    {
        return new RequestDefinition { Id = Guid.NewGuid(), Name = name };
    }

    private List<NodeMove> RecordMoves()
    {
        var moves = new List<NodeMove>();
        A.CallTo(() => _fixtures.Tree.MoveAsync(A<NodeMove>._, A<CancellationToken>._))
            .Invokes((NodeMove move, CancellationToken _) => moves.Add(move))
            .Returns(Task.FromResult(Result.Success()));
        return moves;
    }

    private List<IReadOnlyList<Guid>> RecordDeletes()
    {
        var deletes = new List<IReadOnlyList<Guid>>();
        A.CallTo(() => _fixtures.Tree.DeleteAsync(A<IReadOnlyList<Guid>>._, A<CancellationToken>._))
            .Invokes((IReadOnlyList<Guid> ids, CancellationToken _) => deletes.Add(ids))
            .Returns(Task.FromResult(Result.Success()));
        return deletes;
    }

    private TreeNodeViewModel Node(string name)
    {
        return _sidebar.Roots.SelectMany(Flatten).First(node => node.Name == name);
    }

    private static IEnumerable<TreeNodeViewModel> Flatten(TreeNodeViewModel node)
    {
        return node.Children.SelectMany(Flatten).Prepend(node);
    }

    private List<TreeNodeViewModel> Nodes(string names)
    {
        return names.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Node).ToList();
    }

    private List<Guid> Ids(string names)
    {
        return Nodes(names).Select(node => node.Id).ToList();
    }

    private void Select(string names)
    {
        _sidebar.Selection.Select(Nodes(names));
        Dispatcher.UIThread.RunJobs();
    }

    // What the view model holds and what the tree marks must agree.
    private void AssertSelected(string names)
    {
        var expected = names.Split(',', StringSplitOptions.RemoveEmptyEntries);
        var marked = _view.GetVisualDescendants().OfType<TreeViewItem>()
            .Where(item => item.IsSelected)
            .Select(item => ((TreeNodeViewModel)item.DataContext!).Name);
        Assert.That(_sidebar.Selection.InTreeOrder().Select(node => node.Name), Is.EqualTo(expected), "view model");
        Assert.That(marked, Is.EquivalentTo(expected), "tree");
    }

    private TreeViewItem Item(string name)
    {
        var node = Node(name);
        return _view.GetVisualDescendants().OfType<TreeViewItem>().First(item => ReferenceEquals(item.DataContext, node));
    }

    // A point on the text of the row.
    private Point PointOf(string name)
    {
        Dispatcher.UIThread.RunJobs();
        var text = Item(name).GetVisualDescendants().OfType<TextBlock>().First(block => block.Text == name);
        return Center(text);
    }

    private Point Center(Visual target)
    {
        Dispatcher.UIThread.RunJobs();
        var size = target.Bounds.Size;
        return target.TranslatePoint(new Point(size.Width / 2, size.Height / 2), _window)!.Value;
    }

    private string? FocusedNode()
    {
        return ((_window.FocusManager?.GetFocusedElement() as StyledElement)?.DataContext as TreeNodeViewModel)?.Name;
    }

    private void Click(string name, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        ClickAt(PointOf(name), modifiers);
    }

    private void ClickAt(Point point, RawInputModifiers modifiers)
    {
        _window.MouseDown(point, MouseButton.Left, modifiers);
        _window.MouseUp(point, MouseButton.Left, modifiers);
        Dispatcher.UIThread.RunJobs();
    }

    private void ClickExpander(string name)
    {
        ClickAt(Center(Item(name).GetVisualDescendants().OfType<ToggleButton>().First()), RawInputModifiers.None);
    }

    private void RightClick(string name, RawInputModifiers modifiers)
    {
        var point = PointOf(name);
        _window.MouseDown(point, MouseButton.Right, modifiers);
        _window.MouseUp(point, MouseButton.Right, modifiers);
        Dispatcher.UIThread.RunJobs();
    }

    private void Press(PhysicalKey key, RawInputModifiers modifiers)
    {
        _window.KeyPressQwerty(key, modifiers);
        Dispatcher.UIThread.RunJobs();
    }

    private List<string?> VisibleMenuItems()
    {
        Dispatcher.UIThread.RunJobs();
        return _view.GetLogicalDescendants().OfType<MenuItem>()
            .Where(item => item.IsVisible)
            .Select(item => item.Header as string)
            .ToList();
    }

    private async Task DropAsync(List<TreeNodeViewModel> dragged, string target)
    {
        var transfer = DragTransfer.Create(TreeDragDrop.NodesFormat, new DraggedNodes(dragged[0], dragged));
        var point = PointOf(target);
        _window.DragDrop(point, RawDragEventType.DragEnter, transfer, DragDropEffects.Move, RawInputModifiers.None);
        _window.DragDrop(point, RawDragEventType.DragOver, transfer, DragDropEffects.Move, RawInputModifiers.None);
        _window.DragDrop(point, RawDragEventType.Drop, transfer, DragDropEffects.Move, RawInputModifiers.None);
        await SettleAsync();
    }

    private static async Task SettleAsync()
    {
        await Task.Delay(50);
        Dispatcher.UIThread.RunJobs();
    }

    private Border DropIndicatorBorder()
    {
        return _view.GetVisualDescendants().OfType<Border>().First(border => border.Name == "DropIndicatorBorder");
    }
}
