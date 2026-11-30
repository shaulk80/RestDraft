using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using FakeItEasy;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NUnit.Framework;
using RestDraft.Application.Collections;
using RestDraft.Domain.Collections;
using RestDraft.Domain.Results;
using RestDraft.UI.Behaviors;
using RestDraft.UI.Tests.ViewModels;
using RestDraft.UI.ViewModels;
using RestDraft.UI.Views;

namespace RestDraft.UI.Tests.Views;

[TestFixture]
public class CollectionsTreeViewInteractionTests
{
    private static readonly string[] FolderNames = ["A", "B", "C"];

    // The chevron is 12 px wide. Press near its left edge and move 5 px, which passes the drag
    // threshold but keeps the release inside the chevron.
    private const double PressOffsetFromCenter = -2;
    private const double MovementWhilePressed = 5;

    private Window _window = null!;
    private CollectionsTreeView _view = null!;
    private TreeFixtures _fixtures = null!;

    [TearDown]
    public void TearDown()
    {
        _window.Close();
    }

    [AvaloniaTest]
    public async Task ClickingExpanderOfEachCollectionExpandsIt()
    {
        var sidebar = await OpenSidebarAsync();

        ClickExpander(sidebar.Roots[0]);
        ClickExpander(sidebar.Roots[1]);

        Assert.That(sidebar.Roots[0].IsExpanded, Is.True, "first collection expanded in view model");
        Assert.That(sidebar.Roots[1].IsExpanded, Is.True, "second collection expanded in view model");
        Assert.That(FindItem(sidebar.Roots[0]).IsExpanded, Is.True, "first collection expanded in view");
        Assert.That(FindItem(sidebar.Roots[1]).IsExpanded, Is.True, "second collection expanded in view");
    }

    // The click area of the expander is the whole cell between the left edge of the row and the row text, not only
    // the small chevron: from the first pixels of the row to just before the text, over the full height of the row.
    [TestCase(4, 0.1)]
    [TestCase(4, 0.9)]
    [TestCase(20, 0.5)]
    [TestCase(-4, 0.1)]
    [TestCase(-4, 0.9)]
    [AvaloniaTest]
    public async Task ClickingAnywhereInTheCellLeftOfTheRowTextExpands(double offset, double fractionY)
    {
        var sidebar = await OpenSidebarAsync();
        var item = FindItem(sidebar.Roots[0]);
        var text = item.GetVisualDescendants().OfType<TextBlock>().First(block => block.Text == sidebar.Roots[0].Name);
        var rowTop = item.TranslatePoint(new Point(0, 0), _window)!.Value;
        var textLeft = FindContent(sidebar.Roots[0]).TranslatePoint(new Point(0, 0), _window)!.Value.X;
        var x = offset > 0 ? rowTop.X + offset : textLeft + offset;

        Click(new Point(x, rowTop.Y + text.Bounds.Height * 2 * fractionY));

        Assert.That(sidebar.Roots[0].IsExpanded, Is.True);
    }

    [AvaloniaTest]
    public async Task ExpanderButtonSpansFromTheRowEdgeToTheTextAndTheHeightOfTheRow()
    {
        var sidebar = await OpenSidebarAsync();
        var item = FindItem(sidebar.Roots[0]);
        var expander = FindExpander(sidebar.Roots[0]);
        var text = item.GetVisualDescendants().OfType<TextBlock>().First(block => block.Text == sidebar.Roots[0].Name);
        var left = expander.TranslatePoint(new Point(0, 0), item)!.Value.X;
        var right = left + expander.Bounds.Width;
        var contentLeft = FindContent(sidebar.Roots[0]).TranslatePoint(new Point(0, 0), item)!.Value.X;

        Assert.That(left, Is.LessThanOrEqualTo(2), "starts at the left edge of the row");
        Assert.That(right, Is.GreaterThanOrEqualTo(contentLeft - 2), "reaches the icon and the text");
        Assert.That(expander.Bounds.Height, Is.GreaterThanOrEqualTo(text.Bounds.Height + 8), "as high as the row");
    }

    [AvaloniaTest]
    public async Task ExpanderClickWithSlightMouseMovementStillExpands()
    {
        var sidebar = await OpenSidebarAsync();
        var expander = FindExpander(sidebar.Roots[0]);
        var center = Center(expander);
        var press = new Point(center.X + PressOffsetFromCenter, center.Y);
        var release = new Point(press.X + MovementWhilePressed, press.Y);

        _window.MouseDown(press, MouseButton.Left);
        _window.MouseMove(release);
        _window.MouseUp(release, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.That(sidebar.Roots[0].IsExpanded, Is.True, "expander expands although the mouse moved past the drag threshold during the press");
    }

    [AvaloniaTest]
    public async Task RightClickOnFolderTextOpensMenuForThatFolder()
    {
        var sidebar = await OpenSidebarAsync();
        ExpandBoth(sidebar);
        var folder = sidebar.Roots[1].Children[0];
        var label = FindItem(folder).GetVisualDescendants().OfType<TextBlock>().First(text => text.Text == folder.Name);

        RightClick(Center(label));

        Assert.That(MenuOpenFor(folder), Is.True, "menu opens for the folder that was right-clicked");
    }

    [AvaloniaTest]
    public async Task RightClickOnBlankRowSpaceOpensMenu()
    {
        var sidebar = await OpenSidebarAsync();
        ExpandBoth(sidebar);
        var folder = sidebar.Roots[1].Children[0];
        var item = FindItem(folder);

        RightClick(item.TranslatePoint(new Point(item.Bounds.Width - 8, item.Bounds.Height / 2), _window)!.Value);

        Assert.That(MenuOpenFor(folder), Is.True, "menu opens when right-clicking blank space in the folder row");
    }

    [AvaloniaTest]
    public async Task RightClickOnAnotherRowWhileMenuIsOpenSelectsItAndMovesMenu()
    {
        var sidebar = await OpenSidebarAsync();
        ExpandBoth(sidebar);
        var first = sidebar.Roots[0].Children[0];
        var second = sidebar.Roots[1].Children[0];
        RightClick(Center(FindItem(first)));

        RightClick(Center(FindItem(second)));

        Assert.That(sidebar.SelectedNode, Is.SameAs(second), "second folder selected");
        Assert.That(MenuOpenFor(second), Is.True, "menu opens for the second folder");
        Assert.That(MenuOpenFor(first), Is.False, "menu for the first folder is closed");
    }

    [AvaloniaTest]
    public async Task LeftClickOutsideMenuClosesIt()
    {
        var sidebar = await OpenSidebarAsync();
        ExpandBoth(sidebar);
        var folder = sidebar.Roots[1].Children[0];
        RightClick(Center(FindItem(folder)));

        Click(Center(FindItem(sidebar.Roots[0])));

        Assert.That(MenuOpenFor(folder), Is.False, "menu closes after a press elsewhere");
    }

    [AvaloniaTest]
    public async Task ClickingMenuItemRunsItsCommand()
    {
        var sidebar = await OpenSidebarAsync();
        ExpandBoth(sidebar);
        var folder = sidebar.Roots[1].Children[0];
        A.CallTo(() => _fixtures.Folders.CreateAsync(folder.Id, A<CancellationToken>._))
            .Returns(Task.FromResult(Result<Guid>.Success(Guid.NewGuid())));
        RightClick(Center(FindItem(folder)));
        var newFolder = _view.GetLogicalDescendants().OfType<MenuItem>().First(item => item.Header as string == "New folder");

        Click(Center(newFolder));

        A.CallTo(() => _fixtures.Folders.CreateAsync(folder.Id, A<CancellationToken>._)).MustHaveHappenedOnceExactly();
    }

    [AvaloniaTest]
    public async Task NewCollectionMovesFocusToItsRenameBox()
    {
        var sidebar = await OpenSidebarAsync();
        var created = new Collection(Guid.NewGuid(), "New collection", TreeFixtures.CreateFolder(string.Empty));
        A.CallTo(() => _fixtures.Collections.CreateAsync(A<string>._, A<CancellationToken>._))
            .Invokes(() => _fixtures.SetCollections([.. sidebar.Roots.Select(root => new Collection(root.Id, root.Name, TreeFixtures.CreateFolder(string.Empty))), created]))
            .Returns(Task.FromResult(Result<Guid>.Success(created.Id)));

        sidebar.NewCollectionCommand.Execute(null);
        await Task.Delay(50);
        Dispatcher.UIThread.RunJobs();

        var focused = _window.FocusManager?.GetFocusedElement();
        Assert.That(focused, Is.TypeOf<TextBox>());
        Assert.That(((TextBox)focused!).Text, Is.EqualTo("New collection"));
        Assert.That(sidebar.SelectedNode?.IsEditing, Is.True);
    }

    [AvaloniaTest]
    public async Task EscapeClosesTheMenu()
    {
        var sidebar = await OpenSidebarAsync();
        ExpandBoth(sidebar);
        var folder = sidebar.Roots[1].Children[0];
        RightClick(Center(FindItem(folder)));

        _window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        Assert.That(MenuOpenFor(folder), Is.False, "menu closes on Escape");
    }

    [AvaloniaTest]
    public async Task ShiftF10OpensTheMenuForTheSelectedNode()
    {
        var sidebar = await OpenSidebarAsync();
        ExpandBoth(sidebar);
        var folder = sidebar.Roots[1].Children[0];
        sidebar.SelectedNode = folder;
        FindItem(folder).Focus();

        _window.KeyPressQwerty(PhysicalKey.F10, RawInputModifiers.Shift);
        Dispatcher.UIThread.RunJobs();

        Assert.That(MenuOpenFor(folder), Is.True, "menu opens for the selected folder");
        Assert.That(_window.FocusManager?.GetFocusedElement(), Is.TypeOf<MenuItem>());
    }

    [AvaloniaTest]
    public async Task F2StartsRenamingTheSelectedNode()
    {
        var sidebar = await OpenSidebarAsync();
        ExpandBoth(sidebar);
        var folder = sidebar.Roots[1].Children[0];
        sidebar.SelectedNode = folder;
        FindItem(folder).Focus();

        _window.KeyPressQwerty(PhysicalKey.F2, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        Assert.That(folder.IsEditing, Is.True);
    }

    [AvaloniaTest]
    public async Task ClickingAnotherRowWhileRenamingCommitsTheEdit()
    {
        var sidebar = await OpenSidebarAsync();
        ExpandBoth(sidebar);
        var folder = sidebar.Roots[1].Children[0];
        A.CallTo(() => _fixtures.Folders.RenameAsync(folder.Id, "Renamed", A<CancellationToken>._))
            .Returns(Task.FromResult(Result.Success()));
        sidebar.SelectedNode = folder;
        FindItem(folder).Focus();
        _window.KeyPressQwerty(PhysicalKey.F2, RawInputModifiers.None);
        await Task.Delay(50);
        Dispatcher.UIThread.RunJobs();
        var box = (TextBox)_window.FocusManager!.GetFocusedElement()!;
        box.Text = "Renamed";

        Click(Center(FindItem(sidebar.Roots[0])));
        await Task.Delay(50);
        Dispatcher.UIThread.RunJobs();

        A.CallTo(() => _fixtures.Folders.RenameAsync(folder.Id, "Renamed", A<CancellationToken>._)).MustHaveHappenedOnceExactly();
    }

    [AvaloniaTest]
    public async Task EscapeWhileRenamingDoesNotCommitTheEdit()
    {
        var sidebar = await OpenSidebarAsync();
        ExpandBoth(sidebar);
        var folder = sidebar.Roots[1].Children[0];
        sidebar.SelectedNode = folder;
        FindItem(folder).Focus();
        _window.KeyPressQwerty(PhysicalKey.F2, RawInputModifiers.None);
        await Task.Delay(50);
        Dispatcher.UIThread.RunJobs();
        var box = (TextBox)_window.FocusManager!.GetFocusedElement()!;
        box.Text = "Renamed";

        _window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        await Task.Delay(50);
        Dispatcher.UIThread.RunJobs();

        A.CallTo(() => _fixtures.Folders.RenameAsync(A<Guid>._, A<string>._, A<CancellationToken>._)).MustNotHaveHappened();
        Assert.That(folder.IsEditing, Is.False);
    }

    // The rename box is inside the tree, so the tree's Delete shortcut must not take the key from it.
    [AvaloniaTest]
    public async Task DeleteKeyWhileRenamingErasesTheSelectedTextInsteadOfDeletingTheNode()
    {
        var sidebar = await OpenSidebarAsync();
        ExpandBoth(sidebar);
        var folder = sidebar.Roots[1].Children[0];
        sidebar.SelectedNode = folder;
        FindItem(folder).Focus();
        _window.KeyPressQwerty(PhysicalKey.F2, RawInputModifiers.None);
        await Task.Delay(50);
        Dispatcher.UIThread.RunJobs();
        var box = (TextBox)_window.FocusManager!.GetFocusedElement()!;

        _window.KeyPressQwerty(PhysicalKey.Delete, RawInputModifiers.None);
        await Task.Delay(50);
        Dispatcher.UIThread.RunJobs();

        Assert.That(box.Text, Is.Empty);
        A.CallTo(() => _fixtures.Folders.DeleteAsync(A<Guid>._, A<CancellationToken>._)).MustNotHaveHappened();
    }

    [AvaloniaTest]
    public async Task DeleteKeyDeletesTheSelectedNodeAfterConfirmation()
    {
        var sidebar = await OpenSidebarAsync();
        ExpandBoth(sidebar);
        var folder = sidebar.Roots[1].Children[0];
        A.CallTo(() => _fixtures.Folders.DeleteAsync(folder.Id, A<CancellationToken>._))
            .Returns(Task.FromResult(Result.Success()));
        sidebar.SelectedNode = folder;
        FindItem(folder).Focus();

        _window.KeyPressQwerty(PhysicalKey.Delete, RawInputModifiers.None);
        await Task.Delay(50);
        Dispatcher.UIThread.RunJobs();

        A.CallTo(() => _fixtures.Folders.DeleteAsync(folder.Id, A<CancellationToken>._)).MustHaveHappenedOnceExactly();
    }

    [AvaloniaTest]
    public async Task SingleClickOnARequestOpensItWhenTheSettingIsOn()
    {
        var sidebar = await OpenSidebarWithRequestAsync(opensOnSingleClick: true);
        var opened = new List<Guid>();
        sidebar.RequestOpenRequested += opened.Add;

        Click(Center(FindItem(sidebar.Roots[0].Children[0])));

        Assert.That(opened, Is.EqualTo(new[] { sidebar.Roots[0].Children[0].Id }));
    }

    [AvaloniaTest]
    public async Task SingleClickOnARequestOnlySelectsItWhenTheSettingIsOff()
    {
        var sidebar = await OpenSidebarWithRequestAsync(opensOnSingleClick: false);
        var opened = new List<Guid>();
        sidebar.RequestOpenRequested += opened.Add;
        var request = sidebar.Roots[0].Children[0];

        Click(Center(FindItem(request)));

        Assert.That(opened, Is.Empty);
        Assert.That(sidebar.SelectedNode, Is.SameAs(request));
    }

    [AvaloniaTest]
    public async Task SingleClickOnACollectionDoesNotOpenAnythingWhenTheSettingIsOn()
    {
        var sidebar = await OpenSidebarWithRequestAsync(opensOnSingleClick: true);
        var opened = new List<Guid>();
        sidebar.RequestOpenRequested += opened.Add;

        var label = FindItem(sidebar.Roots[0]).GetVisualDescendants().OfType<TextBlock>().First(text => text.Text == "Shop");
        Click(Center(label));

        Assert.That(opened, Is.Empty);
    }

    [TestCase(nameof(TreeNodeViewModel.IsCollection), 0, 15d)]
    [TestCase(nameof(TreeNodeViewModel.IsFolder), 1, 15d)]
    [TestCase(nameof(TreeNodeViewModel.IsRequest), 2, 14d)]
    [AvaloniaTest]
    public async Task CollectionsAndFoldersHaveAnIconAndALargerFontThanRequests(string kind, int index, double fontSize)
    {
        var sidebar = await OpenSidebarWithAllNodeKindsAsync();
        var nodes = new[] { sidebar.Roots[0], sidebar.Roots[0].Children[0], sidebar.Roots[0].Children[0].Children[0] };
        var row = FindItem(nodes[index]);

        var icons = row.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>()
            .Where(path => path.Classes.Contains("nodeIcon") && path.IsEffectivelyVisible && ReferenceEquals(path.DataContext, nodes[index]))
            .ToList();
        var text = row.GetVisualDescendants().OfType<TextBlock>().First(block => block.Text == nodes[index].Name);

        Assert.That(icons, Has.Count.EqualTo(kind == nameof(TreeNodeViewModel.IsRequest) ? 0 : 1));
        Assert.That(text.FontSize, Is.EqualTo(fontSize));
    }

    // The rename box is inside the tree, so the keys the tree uses to expand, collapse and move must stay the box's.
    [TestCase(Key.Subtract, PhysicalKey.NumPadSubtract, "-")]
    [TestCase(Key.Divide, PhysicalKey.NumPadDivide, "/")]
    [TestCase(Key.Multiply, PhysicalKey.NumPadMultiply, "*")]
    [TestCase(Key.Add, PhysicalKey.NumPadAdd, "+")]
    [AvaloniaTest]
    public async Task NumpadSymbolsWhileRenamingAreTypedIntoTheBox(Key key, PhysicalKey physicalKey, string symbol)
    {
        var box = await StartRenamingAlphaAsync();

        Type(key, physicalKey, symbol);

        Assert.That(box.Text, Is.EqualTo(symbol));
    }

    [TestCase(Key.Home, PhysicalKey.Home, "xAlpha")]
    [TestCase(Key.End, PhysicalKey.End, "Alphax")]
    [TestCase(Key.Left, PhysicalKey.ArrowLeft, "xAlpha")]
    [TestCase(Key.Right, PhysicalKey.ArrowRight, "Alphax")]
    [AvaloniaTest]
    public async Task CaretKeysWhileRenamingMoveTheCaretInTheBoxAndNotTheSelectionInTheTree(Key key, PhysicalKey physicalKey, string expected)
    {
        var box = await StartRenamingAlphaAsync();

        Type(key, physicalKey, null);
        Type(Key.X, PhysicalKey.X, "x");

        Assert.That(box.Text, Is.EqualTo(expected));
    }

    // The scrollbar must take its own column. A thin overlay scrollbar lets the row highlight run under it.
    [AvaloniaTest]
    public async Task RowsEndWhereTheVerticalScrollbarBegins()
    {
        var folders = Enumerable.Range(1, 40).Select(number => TreeFixtures.CreateFolder($"Folder {number}")).ToList();
        var sidebar = await OpenSidebarAsync([new Collection(Guid.NewGuid(), "Many", TreeFixtures.CreateFolder(string.Empty, folders))]);
        ClickExpander(sidebar.Roots[0]);

        var scrollBar = _view.GetVisualDescendants().OfType<ScrollBar>()
            .First(bar => bar.Orientation == Avalonia.Layout.Orientation.Vertical && bar.IsEffectivelyVisible);
        var row = FindItem(sidebar.Roots[0]);
        var rowRight = row.TranslatePoint(new Point(row.Bounds.Width, 0), _window)!.Value.X;
        var scrollBarLeft = scrollBar.TranslatePoint(new Point(0, 0), _window)!.Value.X;

        Assert.That(rowRight, Is.LessThanOrEqualTo(scrollBarLeft + 0.5));
    }

    // Collections, folders and requests of the same level start at the same place, whether or not they have children.
    [TestCase("Empty")]
    [TestCase("Request")]
    [AvaloniaTest]
    public async Task NodesWithoutChildrenAreIndentedLikeTheirSiblingsWithChildren(string name)
    {
        var sidebar = await OpenSidebarWithMixedSiblingsAsync();
        var siblings = sidebar.Roots[0].Children;

        var withChildren = LeftOfContent(siblings.First(node => node.Name == "Full"));
        var withoutChildren = LeftOfContent(siblings.First(node => node.Name == name));

        Assert.That(withoutChildren, Is.EqualTo(withChildren).Within(0.5));
    }

    [AvaloniaTest]
    public async Task ChildrenOfAnEmptyFolderAreOneLevelDeeperThanItsOwnLevel()
    {
        var sidebar = await OpenSidebarWithMixedSiblingsAsync();
        var collection = sidebar.Roots[0];
        var full = collection.Children.First(node => node.Name == "Full");
        var sub = full.Children[0];

        var step = LeftOfContent(full) - LeftOfContent(collection);

        Assert.That(LeftOfContent(sub) - LeftOfContent(full), Is.EqualTo(step).Within(0.5));
        Assert.That(step, Is.GreaterThan(0));
    }

    // The headless platform does not turn a key symbol into text. A real one raises the text only when nothing handled
    // the key press, so this does the same: the key goes down first, and the text follows if the key is still unhandled.
    private void Type(Key key, PhysicalKey physicalKey, string? text)
    {
        var handled = false;
        void Record(object? sender, KeyEventArgs e)
        {
            handled = e.Handled;
        }

        _window.AddHandler(InputElement.KeyDownEvent, Record, Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
        _window.KeyPress(key, RawInputModifiers.None, physicalKey, null);
        _window.RemoveHandler(InputElement.KeyDownEvent, Record);
        if (text is not null && !handled)
        {
            _window.KeyTextInput(text);
        }

        Dispatcher.UIThread.RunJobs();
    }

    // Alpha has a child, so the keys that expand and collapse a row have something to do.
    // Dragging "C" over "A": the top edge of the folder puts it in front of A, the middle inside A, the bottom edge behind A.
    [TestCase(0.1, "dropLine", false)]
    [TestCase(0.5, "dropFrame", true)]
    [TestCase(0.9, "dropLine", false)]
    [AvaloniaTest]
    public async Task DropOnAFolderUsesThePartOfTheRowUnderThePointer(double fraction, string indicatorClass, bool inside)
    {
        var rootId = Guid.NewGuid();
        var folders = FolderNames.Select(name => TreeFixtures.CreateFolder(name)).ToList();
        var root = new Folder(rootId, string.Empty, folders, []);
        var sidebar = await OpenSidebarAsync([new Collection(Guid.NewGuid(), "Shop", root)]);
        var moves = RecordMoves();
        ClickExpander(sidebar.Roots[0]);
        var dragged = sidebar.Roots[0].Children[2];
        var target = sidebar.Roots[0].Children[0];
        var next = sidebar.Roots[0].Children[1];
        var header = FindItem(target).GetVisualDescendants().OfType<Grid>().First(grid => grid.Name == "PART_Header");
        var point = header.TranslatePoint(new Point(60, header.Bounds.Height * fraction), _window)!.Value;
        var transfer = DragTransfer.Create(TreeDragDrop.NodesFormat, new DraggedNodes(dragged, [dragged]));
        var indicator = _view.GetVisualDescendants().OfType<Border>().First(border => border.Name == "DropIndicatorBorder");

        _window.DragDrop(point, RawDragEventType.DragEnter, transfer, DragDropEffects.Move, RawInputModifiers.None);
        _window.DragDrop(point, RawDragEventType.DragOver, transfer, DragDropEffects.Move, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
        var shown = indicator.IsVisible && indicator.Classes.Contains(indicatorClass);
        var shownMargin = indicator.Margin;
        var origin = header.TranslatePoint(new Point(0, 0), _view.GetVisualDescendants().OfType<Grid>().First(grid => grid.Name == "ContentGrid"))!.Value;
        _window.DragDrop(point, RawDragEventType.Drop, transfer, DragDropEffects.Move, RawInputModifiers.None);
        await Task.Delay(50);
        Dispatcher.UIThread.RunJobs();

        Assert.That(shown, Is.True);
        var expectedTop = inside ? origin.Y : fraction < 0.5 ? origin.Y - 1 : origin.Y + header.Bounds.Height - 1;
        Assert.That(shownMargin.Left, Is.EqualTo(origin.X).Within(0.5));
        Assert.That(shownMargin.Top, Is.EqualTo(expectedTop).Within(0.5));
        Assert.That(indicator.IsVisible, Is.False);
        var expectedFolder = inside ? target.Id : rootId;
        Guid? expectedBefore = null;
        if (!inside)
        {
            expectedBefore = fraction < 0.5 ? target.Id : next.Id;
        }

        var move = moves.Single();
        Assert.That(move.NodeIds, Is.EqualTo(new[] { dragged.Id }));
        Assert.That(move.TargetFolderId, Is.EqualTo(expectedFolder));
        Assert.That(move.BeforeFolderId, Is.EqualTo(expectedBefore));
    }

    private List<NodeMove> RecordMoves()
    {
        var moves = new List<NodeMove>();
        A.CallTo(() => _fixtures.Tree.MoveAsync(A<NodeMove>._, A<CancellationToken>._))
            .Invokes((NodeMove move, CancellationToken _) => moves.Add(move))
            .Returns(Task.FromResult(Result.Success()));
        return moves;
    }

    private async Task<TextBox> StartRenamingAlphaAsync()
    {
        var alpha = TreeFixtures.CreateFolder("Alpha", [TreeFixtures.CreateFolder("Child")]);
        var sidebar = await OpenSidebarAsync([new Collection(Guid.NewGuid(), "First", TreeFixtures.CreateFolder(string.Empty, [alpha]))]);
        ClickExpander(sidebar.Roots[0]);
        var folder = sidebar.Roots[0].Children[0];
        A.CallTo(() => _fixtures.Folders.RenameAsync(folder.Id, A<string>._, A<CancellationToken>._))
            .Returns(Task.FromResult(Result.Success()));
        sidebar.SelectedNode = folder;
        FindItem(folder).Focus();
        _window.KeyPressQwerty(PhysicalKey.F2, RawInputModifiers.None);
        await Task.Delay(50);
        Dispatcher.UIThread.RunJobs();
        return (TextBox)_window.FocusManager!.GetFocusedElement()!;
    }

    private async Task<CollectionsTreeViewModel> OpenSidebarWithMixedSiblingsAsync()
    {
        var request = new RequestDefinition { Id = Guid.NewGuid(), Name = "Request" };
        var full = TreeFixtures.CreateFolder("Full", [TreeFixtures.CreateFolder("Sub")]);
        var root = new Folder(Guid.NewGuid(), string.Empty, [TreeFixtures.CreateFolder("Empty"), full], [request]);
        var sidebar = await OpenSidebarAsync([new Collection(Guid.NewGuid(), "Shop", root)]);
        ClickExpander(sidebar.Roots[0]);
        ClickExpander(sidebar.Roots[0].Children.First(node => node.Name == "Full"));
        return sidebar;
    }

    private double LeftOfContent(TreeNodeViewModel node)
    {
        return FindContent(node).TranslatePoint(new Point(0, 0), _window)!.Value.X;
    }

    private async Task<CollectionsTreeViewModel> OpenSidebarWithAllNodeKindsAsync()
    {
        var request = new RequestDefinition { Id = Guid.NewGuid(), Name = "Login" };
        var users = new Folder(Guid.NewGuid(), "Users", [], [request]);
        var root = new Folder(Guid.NewGuid(), string.Empty, [users], []);
        var sidebar = await OpenSidebarAsync([new Collection(Guid.NewGuid(), "Shop", root)]);
        ClickExpander(sidebar.Roots[0]);
        ClickExpander(sidebar.Roots[0].Children[0]);
        return sidebar;
    }

    private async Task<CollectionsTreeViewModel> OpenSidebarWithRequestAsync(bool opensOnSingleClick)
    {
        var request = new RequestDefinition { Id = Guid.NewGuid(), Name = "Login" };
        var root = new Folder(Guid.NewGuid(), string.Empty, [], [request]);
        var sidebar = await OpenSidebarAsync([new Collection(Guid.NewGuid(), "Shop", root)]);
        sidebar.OpensOnSingleClick = opensOnSingleClick;
        ClickExpander(sidebar.Roots[0]);
        return sidebar;
    }

    private Task<CollectionsTreeViewModel> OpenSidebarAsync()
    {
        return OpenSidebarAsync([
            new Collection(Guid.NewGuid(), "First", TreeFixtures.CreateFolder(string.Empty, [TreeFixtures.CreateFolder("Alpha")])),
            new Collection(Guid.NewGuid(), "Second", TreeFixtures.CreateFolder(string.Empty, [TreeFixtures.CreateFolder("Beta")])),
        ]);
    }

    private async Task<CollectionsTreeViewModel> OpenSidebarAsync(IReadOnlyList<Collection> collections)
    {
        var fixtures = new TreeFixtures();
        _fixtures = fixtures;
        fixtures.SetCollections(collections);
        var sidebar = fixtures.CreateSidebar();
        await sidebar.ReloadAsync();
        _view = new CollectionsTreeView { DataContext = sidebar };
        _window = new Window
        {
            Width = 400,
            Height = 600,
            Content = _view,
        };
        _window.Show();
        Dispatcher.UIThread.RunJobs();
        return sidebar;
    }

    private void ExpandBoth(CollectionsTreeViewModel sidebar)
    {
        ClickExpander(sidebar.Roots[0]);
        ClickExpander(sidebar.Roots[1]);
    }

    private bool MenuOpenFor(TreeNodeViewModel node)
    {
        var popup = _view.GetLogicalDescendants().OfType<Popup>().Single();
        return popup.IsOpen && popup.DataContext is TreeMenu menu && ReferenceEquals(menu.Row, node);
    }

    private TreeViewItem FindItem(TreeNodeViewModel node)
    {
        return _window.GetVisualDescendants().OfType<TreeViewItem>().First(item => ReferenceEquals(item.DataContext, node));
    }

    // The row content that follows the expander: the icon (collections and folders) and the text.
    private Grid FindContent(TreeNodeViewModel node)
    {
        return FindItem(node).GetVisualDescendants().OfType<Grid>()
            .First(grid => ReferenceEquals(grid.DataContext, node) && AutomationProperties.GetName(grid) == node.Name);
    }

    private ToggleButton FindExpander(TreeNodeViewModel node)
    {
        return FindItem(node).GetVisualDescendants().OfType<ToggleButton>().First();
    }

    private void ClickExpander(TreeNodeViewModel node)
    {
        Click(Center(FindExpander(node)));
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
}
