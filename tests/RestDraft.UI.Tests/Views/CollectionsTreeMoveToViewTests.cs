using Avalonia;
using Avalonia.Controls;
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
using RestDraft.Domain.Results;
using RestDraft.UI.Behaviors;
using RestDraft.UI.Tests.ViewModels;
using RestDraft.UI.ViewModels;
using RestDraft.UI.Views;

namespace RestDraft.UI.Tests.Views;

// "Move to..." from the menu of the tree. The nodes are those of MoveToTree, with collection C open.
[TestFixture]
public class CollectionsTreeMoveToViewTests
{
    private static readonly string[] Moved = ["R1", "R2"];

    private Window _window = null!;
    private CollectionsTreeView _view = null!;
    private MoveToTree _tree = null!;

    [TearDown]
    public void TearDown()
    {
        _window.Close();
    }

    [TestCase("C", false)]
    [TestCase("F1", true)]
    [TestCase("R1", true)]
    [TestCase("R1,R2", true)]
    [AvaloniaTest]
    public async Task TheMenuOffersMoveToForEverythingButACollection(string selected, bool isOffered)
    {
        await OpenAsync();
        var rows = selected.Split(',');
        Click(rows[0]);
        foreach (var row in rows.Skip(1))
        {
            Click(row, RawInputModifiers.Control);
        }

        Press(PhysicalKey.F10, RawInputModifiers.Shift);

        Assert.That(MoveItem().IsEffectivelyVisible, Is.EqualTo(isOffered));
    }

    [AvaloniaTest]
    public async Task TheMovedRowsAreSelectedAndScrolledIntoView()
    {
        // Low enough that the rows of the target are below the end of the tree.
        await OpenAsync(height: 200);
        Click("R1");
        Click("R2", RawInputModifiers.Control);
        Assert.That(_tree.Sidebar.Selection.Items, Has.Count.EqualTo(Moved.Length));

        RightClick("R2");
        ClickAt(Center(MoveItem()), RawInputModifiers.None);
        await SettleAsync();

        var marked = _view.GetVisualDescendants().OfType<TreeViewItem>().Where(item => item.IsSelected).ToList();
        Assert.That(marked.Select(item => ((TreeNodeViewModel)item.DataContext!).Name), Is.EqualTo(Moved));
        var scroller = _view.GetVisualDescendants().OfType<TreeView>().First().GetVisualDescendants().OfType<ScrollViewer>().First();
        Assert.That(scroller.Offset.Y, Is.GreaterThan(0), "the row did not fit without scrolling");
        Assert.That(IsInView(marked[0]), Is.True);
        Assert.That(_tree.Sidebar.Selection.Items.Select(node => node.Name), Is.EqualTo(Moved));
    }

    [AvaloniaTest]
    public async Task ItemsCanBeMovedWithTheKeyboardAlone()
    {
        await OpenAsync();
        Click("R1");
        Click("R2", RawInputModifiers.Control);

        Press(PhysicalKey.F10, RawInputModifiers.Shift);
        PressUntilFocused(PhysicalKey.ArrowDown, MoveItem());
        Press(PhysicalKey.Enter, RawInputModifiers.None);
        await SettleAsync();

        A.CallTo(() => _tree.Fixtures.Tree.MoveAsync(A<NodeMove>._, A<CancellationToken>._)).MustHaveHappenedOnceExactly();
        Assert.That(FocusedNode(), Is.EqualTo("R1"));

        Assert.That(_tree.Sidebar.Selection.Items.Select(node => node.Name), Is.EqualTo(Moved));

        // The keyboard goes on from that row.
        Press(PhysicalKey.ArrowDown, RawInputModifiers.None);
        Assert.That(_tree.Sidebar.Selection.Items.Select(node => node.Name), Is.EqualTo(Moved.Skip(1)));
    }

    private async Task OpenAsync(double height = 600)
    {
        _tree = await MoveToTree.CreateAsync();
        A.CallTo(() => _tree.Fixtures.MoveDestinations.PickAsync(A<IReadOnlyList<Guid>>._, A<CancellationToken>._))
            .Returns(Task.FromResult(Result<Guid?>.Success(_tree.TargetId)));
        A.CallTo(() => _tree.Fixtures.Tree.MoveAsync(A<NodeMove>._, A<CancellationToken>._))
            .Invokes(_tree.ShowAsMoved)
            .Returns(Task.FromResult(Result.Success()));
        _view = new CollectionsTreeView { DataContext = _tree.Sidebar };
        _window = new Window
        {
            Width = 400,
            Height = height,
            Content = _view,
        };
        _window.Show();
        Dispatcher.UIThread.RunJobs();
        _tree.Node("C").IsExpanded = true;
        Dispatcher.UIThread.RunJobs();
    }

    private MenuItem MoveItem()
    {
        Dispatcher.UIThread.RunJobs();
        return _view.GetLogicalDescendants().OfType<MenuItem>().First(item => item.Header as string == "Move to...");
    }

    private bool IsInView(TreeViewItem row)
    {
        var header = TreeRows.HeaderOf(row)!;
        var tree = _view.GetVisualDescendants().OfType<TreeView>().First();
        var top = header.TranslatePoint(default, tree);
        return top is { } point && point.Y >= 0 && point.Y + header.Bounds.Height <= tree.Bounds.Height;
    }

    private Point PointOf(string name)
    {
        Dispatcher.UIThread.RunJobs();
        var node = _tree.Node(name);
        var item = _view.GetVisualDescendants().OfType<TreeViewItem>().First(row => ReferenceEquals(row.DataContext, node));
        return Center(item.GetVisualDescendants().OfType<TextBlock>().First(block => block.Text == name));
    }

    private Point Center(Visual target)
    {
        Dispatcher.UIThread.RunJobs();
        var size = target.Bounds.Size;
        return target.TranslatePoint(new Point(size.Width / 2, size.Height / 2), _window)!.Value;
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

    private void RightClick(string name)
    {
        var point = PointOf(name);
        _window.MouseDown(point, MouseButton.Right);
        _window.MouseUp(point, MouseButton.Right);
        Dispatcher.UIThread.RunJobs();
    }

    private void Press(PhysicalKey key, RawInputModifiers modifiers)
    {
        _window.KeyPressQwerty(key, modifiers);
        Dispatcher.UIThread.RunJobs();
    }

    private void PressUntilFocused(PhysicalKey key, Control target)
    {
        for (var presses = 0; presses < 10 && !target.IsFocused; presses++)
        {
            Press(key, RawInputModifiers.None);
        }

        Assert.That(target.IsFocused, Is.True, "the menu item was not reached with the keyboard");
    }

    private string? FocusedNode()
    {
        return ((_window.FocusManager?.GetFocusedElement() as StyledElement)?.DataContext as TreeNodeViewModel)?.Name;
    }

    private static async Task SettleAsync()
    {
        await Task.Delay(50);
        Dispatcher.UIThread.RunJobs();
    }
}
