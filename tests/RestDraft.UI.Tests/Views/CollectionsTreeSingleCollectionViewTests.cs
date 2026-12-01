using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Layout;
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

// The header of the tree that shows one collection at a time, and the mouse and keys there and on the empty part of the
// tree. ThreeCollectionTree describes the collections. "A" is shown: the closed folder F1 and the request R2.
[TestFixture]
public class CollectionsTreeSingleCollectionViewTests
{
    private const string CollectionMenuItems = "New collection,New folder,New request,Rename,Delete";
    private const double SidebarWidth = 260;

    private Window _window = null!;
    private CollectionsTreeView _view = null!;
    private ThreeCollectionTree _tree = null!;
    private List<NodeMove> _moves = null!;

    [SetUp]
    public void SetUp()
    {
        _moves = [];
    }

    [TearDown]
    public void TearDown()
    {
        _window.Close();
    }

    [TestCase(true)]
    [TestCase(false)]
    [AvaloniaTest]
    public async Task TheHeaderIsOnScreenOnlyWhenOneCollectionIsShown(bool showsOneCollection)
    {
        await OpenAsync(showsOneCollection);

        Assert.That(Header().IsEffectivelyVisible, Is.EqualTo(showsOneCollection));
    }

    [AvaloniaTest]
    public async Task ChoosingInTheListShowsThatCollection()
    {
        await OpenAsync();

        List().SelectedIndex = 1;
        Dispatcher.UIThread.RunJobs();

        Assert.That(RowTexts(), Is.EqualTo("G,R3"));
        AssertListShows("B");
    }

    // The list gets new items when a collection is added, renamed or deleted.
    [TestCase("A,B,C", "B")]
    [TestCase("A,Beta,C", "Beta")]
    [TestCase("Alpha,B,C", "B")]
    [TestCase("New,A,B,C", "B")]
    [TestCase("B,C", "B")]
    [TestCase("A,C", "C")]
    [AvaloniaTest]
    public async Task TheListKeepsItsChoiceWhenTheCollectionsAreReadAnew(string stored, string chosen)
    {
        await OpenAsync(remembered: "B");

        _tree.Store(Collections(stored));
        await _tree.Sidebar.ReloadAsync();
        Dispatcher.UIThread.RunJobs();

        AssertListShows(chosen);
        Assert.That(List().ItemCount, Is.EqualTo(stored.Split(',').Length));
    }

    [AvaloniaTest]
    public async Task TheListShowsTheCollectionThatRevealChooses()
    {
        await OpenAsync();

        _tree.Sidebar.Reveal(_tree.Id("R5"));
        Dispatcher.UIThread.RunJobs();

        AssertListShows("B");
        Assert.That(RowTexts(), Is.EqualTo("G,H,R5,R3"));
    }

    [AvaloniaTest]
    public async Task WithoutCollectionsTheListAndTheMenuButtonAreDisabled()
    {
        await OpenAsync();

        _tree.Store();
        await _tree.Sidebar.ReloadAsync();
        Dispatcher.UIThread.RunJobs();

        Assert.That(List().IsEffectivelyVisible, Is.True);
        Assert.That(List().IsEffectivelyEnabled, Is.False);
        Assert.That(MenuButton().IsEffectivelyEnabled, Is.False);
        Assert.That(NameBox().IsEffectivelyVisible, Is.False);
    }

    [AvaloniaTest]
    public async Task ALongNameLeavesTheMenuButtonInView()
    {
        await OpenAsync();
        var name = string.Join(" ", Enumerable.Repeat("a long collection name", 10));

        _tree.Store(_tree.First with { Name = name });
        await _tree.Sidebar.ReloadAsync();
        Dispatcher.UIThread.RunJobs();

        var right = MenuButton().TranslatePoint(new Point(MenuButton().Bounds.Width, 0), _window)!.Value.X;
        Assert.That(right, Is.LessThanOrEqualTo(SidebarWidth));
        Assert.That(MenuButton().Bounds.Width, Is.GreaterThan(0));
    }

    [AvaloniaTest]
    public async Task TheMenuButtonOpensTheMenuOfTheShownCollection()
    {
        await OpenAsync();

        Click(Center(MenuButton()));

        Assert.That(MenuRow(), Is.EqualTo("A"));
        Assert.That(VisibleMenuItems(), Is.EqualTo(CollectionMenuItems));
    }

    // The toolbar is right above the header. A tooltip that stays open under the pointer takes its clicks.
    [TestCase("New collection")]
    [TestCase("New folder")]
    [TestCase("New request")]
    [TestCase("Collection menu")]
    [TestCase("Collection")]
    [AvaloniaTest]
    public async Task ATooltipCoversNeitherItsOwnControlNorTheHeader(string name)
    {
        await OpenAsync();
        var owner = _view.GetVisualDescendants().OfType<Control>().First(control => AutomationProperties.GetName(control) == name);
        // Where the pointer is decides where a tooltip goes that has no side of its own.
        _window.MouseMove(Center(owner));

        ToolTip.SetIsOpen(owner, true);
        Dispatcher.UIThread.RunJobs();

        var tip = BoundsInWindow(_window.GetVisualDescendants().OfType<ToolTip>().Single());
        Assert.That(tip.Intersects(BoundsInWindow(owner)), Is.False, $"own control, tooltip at {tip}");
        Assert.That(tip.Intersects(BoundsInWindow(List())), Is.False, $"list, tooltip at {tip}");
        Assert.That(tip.Intersects(BoundsInWindow(MenuButton())), Is.False, $"menu button, tooltip at {tip}");
    }

    // The pointer rests on the button or the list it has just clicked, so the tooltip opens while the menu or the list
    // is open, and must not lie on it.
    [TestCase(nameof(Button))]
    [TestCase(nameof(ComboBox))]
    [AvaloniaTest]
    public async Task TheTooltipOfTheHeaderDoesNotCoverWhatTheControlOpens(string control)
    {
        await OpenAsync();
        var owner = control == nameof(Button) ? (Control)MenuButton() : List();
        Click(Center(owner));

        ToolTip.SetIsOpen(owner, true);
        Dispatcher.UIThread.RunJobs();

        var first = control == nameof(Button) ? (Control)MenuItemNamed("New collection") : List().ContainerFromIndex(0)!;
        Assert.That(ToolTip.GetIsOpen(owner), Is.True);
        AssertUncovered(first);
    }

    [TestCase(nameof(ComboBox))]
    [TestCase(nameof(Button))]
    [AvaloniaTest]
    public async Task ShiftF10InTheHeaderOpensTheMenuOfTheShownCollection(string control)
    {
        await OpenAsync();
        _tree.Sidebar.SelectedNode = _tree.Node("R2");
        FocusByKeyboard(control == nameof(ComboBox) ? List() : MenuButton());

        Press(PhysicalKey.F10, RawInputModifiers.Shift);

        Assert.That(MenuRow(), Is.EqualTo("A"));
        Assert.That(_window.FocusManager!.GetFocusedElement(), Is.TypeOf<MenuItem>());
    }

    [AvaloniaTest]
    public async Task EscapeClosesTheCollectionMenuAndReturnsToItsButton()
    {
        await OpenAsync();
        Click(Center(MenuButton()));

        Press(PhysicalKey.Escape, RawInputModifiers.None);

        Assert.That(MenuRow(), Is.Null);
        Assert.That(_window.FocusManager!.GetFocusedElement(), Is.SameAs(MenuButton()));
    }

    [TestCase(PhysicalKey.Enter, 1)]
    [TestCase(PhysicalKey.Escape, 0)]
    [AvaloniaTest]
    public async Task RenameSwapsTheListForTheNameBoxUntilAKeyEndsIt(PhysicalKey key, int renames)
    {
        await OpenAsync();
        await StartRenamingAsync();
        var isSwapped = NameBox().IsEffectivelyVisible && !List().IsEffectivelyVisible;
        var started = NameBox().Text;
        var isFocused = ReferenceEquals(_window.FocusManager!.GetFocusedElement(), NameBox());
        NameBox().Text = "Alpha";

        Press(key, RawInputModifiers.None);
        await SettleAsync();

        Assert.That(isSwapped, Is.True);
        Assert.That(started, Is.EqualTo("A"));
        Assert.That(isFocused, Is.True);
        A.CallTo(() => _tree.Fixtures.Collections.RenameAsync(_tree.First.Id, "Alpha", A<CancellationToken>._))
            .MustHaveHappened(renames, Times.Exactly);
        Assert.That(NameBox().IsEffectivelyVisible, Is.False);
        Assert.That(List().IsEffectivelyVisible, Is.True);
        Assert.That(_window.FocusManager!.GetFocusedElement(), Is.SameAs(List()));
        AssertListShows(renames == 1 ? "Alpha" : "A");
    }

    [AvaloniaTest]
    public async Task LeavingTheNameBoxSavesTheName()
    {
        await OpenAsync();
        await StartRenamingAsync();
        NameBox().Text = "Alpha";

        Click(PointOf("R2"));
        await SettleAsync();

        A.CallTo(() => _tree.Fixtures.Collections.RenameAsync(_tree.First.Id, "Alpha", A<CancellationToken>._)).MustHaveHappenedOnceExactly();
        AssertListShows("Alpha");
    }

    // Ctrl+Tab with tracking on can choose another collection while the name box has the focus. The save takes a moment,
    // as with the database.
    [AvaloniaTest]
    public async Task ARenameThatAnotherCollectionInterruptsIsSavedAndTheOtherOneStaysShown()
    {
        await OpenAsync();
        A.CallTo(() => _tree.Fixtures.Collections.RenameAsync(_tree.First.Id, "Alpha", A<CancellationToken>._))
            .ReturnsLazily(async () =>
            {
                await Task.Delay(10);
                _tree.Store(_tree.First with { Name = "Alpha" }, _tree.Second, _tree.Third);
                return Result.Success();
            });
        await StartRenamingAsync();
        NameBox().Text = "Alpha";

        _tree.Sidebar.Reveal(_tree.Id("R3"));
        await SettleAsync();

        A.CallTo(() => _tree.Fixtures.Collections.RenameAsync(A<Guid>._, A<string>._, A<CancellationToken>._)).MustHaveHappenedOnceExactly();
        AssertListShows("B");
        Assert.That(_tree.ChoiceNames, Is.EqualTo("Alpha,B,C"));
        Assert.That(_tree.SelectedNames, Is.EqualTo("R3"));
        Assert.That(NameBox().IsEffectivelyVisible, Is.False);
    }

    // From the toolbar and from the menu of the header. The save takes a moment, as with the database.
    [TestCase(false)]
    [TestCase(true)]
    [AvaloniaTest]
    public async Task ANewCollectionIsNamedInTheHeader(bool fromTheHeaderMenu)
    {
        await OpenAsync();
        var created = new Collection(Guid.NewGuid(), "New collection", TreeFixtures.CreateFolder(string.Empty));
        A.CallTo(() => _tree.Fixtures.Collections.CreateAsync(A<string>._, A<CancellationToken>._))
            .ReturnsLazily(async () =>
            {
                await Task.Delay(10);
                _tree.Store(_tree.First, created);
                return Result<Guid>.Success(created.Id);
            });

        if (fromTheHeaderMenu)
        {
            Click(Center(MenuButton()));
            Click(Center(MenuItemNamed("New collection")));
        }
        else
        {
            _tree.Sidebar.NewCollectionCommand.Execute(null);
        }

        await SettleAsync();

        Assert.That(_window.FocusManager!.GetFocusedElement(), Is.SameAs(NameBox()));
        Assert.That(NameBox().Text, Is.EqualTo("New collection"));
    }

    [TestCase(nameof(ComboBox))]
    [TestCase(nameof(Button))]
    [AvaloniaTest]
    public async Task ARightClickAndADragOnTheHeaderDoNothingToTheTree(string control)
    {
        await OpenAsync();
        _tree.Sidebar.SelectedNode = _tree.Node("R2");
        var start = Center(control == nameof(ComboBox) ? List() : MenuButton());
        var target = PointOf("F1");

        RightClick(start);
        var menuAfterRightClick = MenuRow();
        Drag(start, target);
        await SettleAsync();

        Assert.That(menuAfterRightClick, Is.Null);
        Assert.That(_tree.SelectedNames, Is.EqualTo("R2"));
        Assert.That(_moves, Is.Empty);
    }

    [AvaloniaTest]
    public async Task TheDeleteKeyOnTheListDeletesNothing()
    {
        await OpenAsync();
        _tree.Sidebar.SelectedNode = _tree.Node("R2");
        FocusByKeyboard(List());

        Press(PhysicalKey.Delete, RawInputModifiers.None);
        await SettleAsync();

        A.CallTo(() => _tree.Fixtures.Confirmations.ConfirmAsync(A<ConfirmationRequest>._, A<CancellationToken>._)).MustNotHaveHappened();
    }

    [AvaloniaTest]
    public async Task ADragOfARowToTheEmptyPartOfTheTreeMovesItToTheRoot()
    {
        await OpenAsync();
        ClickExpander("F1");

        Drag(PointOf("R1"), EmptyPoint());
        await SettleAsync();

        var move = _moves.Single();
        Assert.That(move.NodeIds, Is.EqualTo(new[] { _tree.Id("R1") }));
        Assert.That(move.TargetFolderId, Is.EqualTo(_tree.First.Root.Id));
        Assert.That(move.BeforeRequestId, Is.Null);
    }

    [TestCase(true)]
    [TestCase(false)]
    [AvaloniaTest]
    public async Task TheEmptyPartOfTheTreeTakesADropOnlyWithOneCollectionShown(bool showsOneCollection)
    {
        await OpenAsync(showsOneCollection);
        if (!showsOneCollection)
        {
            ClickExpander("A");
        }

        ClickExpander("F1");
        var transfer = TransferOf("R1");
        var point = EmptyPoint();
        var indicator = DropIndicatorBorder();

        DragOver(point, transfer);
        var isFramed = indicator.IsVisible && indicator.Classes.Contains("dropFrame");
        var frame = new Rect(indicator.Margin.Left, indicator.Margin.Top, indicator.Width, indicator.Height);
        var tree = BoundsInContent(Tree());
        _window.DragDrop(point, RawDragEventType.Drop, transfer, DragDropEffects.Move, RawInputModifiers.None);
        await SettleAsync();

        Assert.That(isFramed, Is.EqualTo(showsOneCollection));
        Assert.That(_moves, Has.Count.EqualTo(showsOneCollection ? 1 : 0));
        Assert.That(indicator.IsVisible, Is.False);
        if (showsOneCollection)
        {
            Assert.That(frame, Is.EqualTo(tree));
        }
    }

    [AvaloniaTest]
    public async Task TheHeaderTakesNoDrop()
    {
        await OpenAsync();
        ClickExpander("F1");

        DragOver(Center(List()), TransferOf("R1"));

        Assert.That(DropIndicatorBorder().IsVisible, Is.False);
    }

    [AvaloniaTest]
    public async Task ADropAboveATopLevelRowReachesTheRoot()
    {
        await OpenAsync();
        ClickExpander("F1");
        var transfer = TransferOf("R1");
        var point = PointOf("R2", 0.1);

        DragOver(point, transfer);
        _window.DragDrop(point, RawDragEventType.Drop, transfer, DragDropEffects.Move, RawInputModifiers.None);
        await SettleAsync();

        var move = _moves.Single();
        Assert.That(move.TargetFolderId, Is.EqualTo(_tree.First.Root.Id));
        Assert.That(move.BeforeRequestId, Is.EqualTo(_tree.Id("R2")));
    }

    [TestCase(false)]
    [TestCase(true)]
    [AvaloniaTest]
    public async Task TheControlsOfTheHeaderAreNamed(bool isRenaming)
    {
        await OpenAsync();
        if (isRenaming)
        {
            await StartRenamingAsync();
        }

        Assert.That(AccessibleNameChecker.FindUnnamed(_window), Is.Empty);
    }

    private async Task OpenAsync(bool showsOneCollection = true, string? remembered = null)
    {
        _tree = await ThreeCollectionTree.CreateAsync(showsOneCollection, remembered);
        A.CallTo(() => _tree.Fixtures.Tree.MoveAsync(A<NodeMove>._, A<CancellationToken>._))
            .Invokes((NodeMove move, CancellationToken _) => _moves.Add(move))
            .Returns(Task.FromResult(Result.Success()));
        A.CallTo(() => _tree.Fixtures.Collections.RenameAsync(A<Guid>._, A<string>._, A<CancellationToken>._))
            .Invokes((Guid _, string name, CancellationToken _) => _tree.Store(_tree.First with { Name = name }, _tree.Second, _tree.Third))
            .Returns(Task.FromResult(Result.Success()));
        // As narrow as the sidebar and below the top of a wider window, so menus and tooltips have the room they have
        // there.
        _view = new CollectionsTreeView
        {
            DataContext = _tree.Sidebar,
            Width = SidebarWidth,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 100, 0, 0),
        };
        _window = new Window
        {
            Width = 800,
            Height = 600,
            Content = _view,
        };
        _window.Show();
        Dispatcher.UIThread.RunJobs();
    }

    // The three collections under these names, in this order. "Alpha" and "Beta" are "A" and "B" renamed, and "New" is
    // one more.
    private Collection[] Collections(string names)
    {
        return names.Split(',').Select(CollectionNamed).ToArray();
    }

    private Collection CollectionNamed(string name)
    {
        return name switch
        {
            "A" => _tree.First,
            "B" => _tree.Second,
            "C" => _tree.Third,
            "Alpha" => _tree.First with { Name = name },
            "Beta" => _tree.Second with { Name = name },
            _ => new Collection(Guid.NewGuid(), name, TreeFixtures.CreateFolder(string.Empty)),
        };
    }

    private async Task StartRenamingAsync()
    {
        Click(Center(MenuButton()));
        Click(Center(MenuItemNamed("Rename")));
        await SettleAsync();
    }

    private Rect BoundsInWindow(Control control)
    {
        Dispatcher.UIThread.RunJobs();
        return new Rect(control.TranslatePoint(new Point(0, 0), _window)!.Value, control.Bounds.Size);
    }

    // A press in the middle of the control reaches it.
    private void AssertUncovered(Control control)
    {
        var hit = _window.InputHitTest(Center(control)) as Visual;
        Assert.That(hit?.GetSelfAndVisualAncestors(), Does.Contain(control));
    }

    private MenuItem MenuItemNamed(string header)
    {
        return _view.GetLogicalDescendants().OfType<MenuItem>().First(item => item.Header as string == header);
    }

    private void AssertListShows(string name)
    {
        var texts = List().GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text);
        Assert.That((List().SelectedItem as CollectionChoice)?.Name, Is.EqualTo(name), "selected item");
        Assert.That(texts, Does.Contain(name), "text in the box");
        Assert.That(_tree.ShownName, Is.EqualTo(name), "view model");
    }

    private CollectionPickerView Header()
    {
        return _view.GetVisualDescendants().OfType<CollectionPickerView>().Single();
    }

    private ComboBox List()
    {
        return Header().GetVisualDescendants().OfType<ComboBox>().Single();
    }

    private Button MenuButton()
    {
        return Header().GetVisualDescendants().OfType<Button>().Single(button => button.Name == "MenuButton");
    }

    private TextBox NameBox()
    {
        return Header().GetLogicalDescendants().OfType<TextBox>().Single();
    }

    private TreeView Tree()
    {
        return _view.GetVisualDescendants().OfType<TreeView>().Single();
    }

    private Border DropIndicatorBorder()
    {
        return _view.GetVisualDescendants().OfType<Border>().First(border => border.Name == "DropIndicatorBorder");
    }

    private Rect BoundsInContent(Control control)
    {
        var content = _view.GetVisualDescendants().OfType<Grid>().First(grid => grid.Name == "ContentGrid");
        return new Rect(control.TranslatePoint(new Point(0, 0), content)!.Value, control.Bounds.Size);
    }

    // Near the bottom of the tree, which the few rows do not reach.
    private Point EmptyPoint()
    {
        var tree = Tree();
        return tree.TranslatePoint(new Point(tree.Bounds.Width / 2, tree.Bounds.Height - 20), _window)!.Value;
    }

    // The names of all rows on screen, from the top.
    private string RowTexts()
    {
        var names = Tree().GetVisualDescendants().OfType<TreeViewItem>()
            .Where(item => item.IsEffectivelyVisible)
            .Select(item => ((TreeNodeViewModel)item.DataContext!).Name);
        return string.Join(",", names);
    }

    private TreeViewItem ItemOf(string name)
    {
        return Tree().GetVisualDescendants().OfType<TreeViewItem>()
            .First(item => item.DataContext is TreeNodeViewModel node && node.Name == name);
    }

    // A point on the row, to the right of its expander. The fraction goes from its top to its bottom.
    private Point PointOf(string name, double fraction = 0.5)
    {
        Dispatcher.UIThread.RunJobs();
        var header = ItemOf(name).GetVisualDescendants().OfType<Grid>().First(grid => grid.Name == "PART_Header");
        return header.TranslatePoint(new Point(100, header.Bounds.Height * fraction), _window)!.Value;
    }

    private DataTransfer TransferOf(string name)
    {
        var node = _tree.Node(name);
        return DragTransfer.Create(TreeDragDrop.NodesFormat, new DraggedNodes(node, [node]));
    }

    private void DragOver(Point point, IDataTransfer transfer)
    {
        _window.DragDrop(point, RawDragEventType.DragEnter, transfer, DragDropEffects.Move, RawInputModifiers.None);
        _window.DragDrop(point, RawDragEventType.DragOver, transfer, DragDropEffects.Move, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
    }

    // A move of more than a few pixels with the button down starts a drag, which the headless platform runs itself.
    private void Drag(Point from, Point to)
    {
        _window.MouseDown(from, MouseButton.Left);
        _window.MouseMove(from + new Point(0, 12), RawInputModifiers.LeftMouseButton);
        Dispatcher.UIThread.RunJobs();
        _window.MouseMove(to, RawInputModifiers.LeftMouseButton);
        Dispatcher.UIThread.RunJobs();
        _window.MouseUp(to, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private string? MenuRow()
    {
        var popup = _view.GetLogicalDescendants().OfType<Popup>().Single(candidate => candidate.Name == "MenuPopup");
        return popup.IsOpen && popup.DataContext is TreeMenu menu ? menu.Row.Name : null;
    }

    private string VisibleMenuItems()
    {
        var headers = _view.GetLogicalDescendants().OfType<MenuItem>().Where(item => item.IsVisible).Select(item => item.Header);
        return string.Join(",", headers);
    }

    private void ClickExpander(string name)
    {
        Click(Center(ItemOf(name).GetVisualDescendants().OfType<ToggleButton>().First()));
    }

    private static void FocusByKeyboard(Control control)
    {
        control.Focus(NavigationMethod.Tab);
        Dispatcher.UIThread.RunJobs();
    }

    private void Press(PhysicalKey key, RawInputModifiers modifiers)
    {
        _window.KeyPressQwerty(key, modifiers);
        _window.KeyReleaseQwerty(key, modifiers);
        Dispatcher.UIThread.RunJobs();
    }

    private void Click(Point point)
    {
        _window.MouseDown(point, MouseButton.Left);
        _window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private void RightClick(Point point)
    {
        _window.MouseDown(point, MouseButton.Right);
        _window.MouseUp(point, MouseButton.Right);
        Dispatcher.UIThread.RunJobs();
    }

    private Point Center(Visual target)
    {
        Dispatcher.UIThread.RunJobs();
        var size = target.Bounds.Size;
        return target.TranslatePoint(new Point(size.Width / 2, size.Height / 2), _window)!.Value;
    }

    private static async Task SettleAsync()
    {
        await Task.Delay(50);
        Dispatcher.UIThread.RunJobs();
    }
}
