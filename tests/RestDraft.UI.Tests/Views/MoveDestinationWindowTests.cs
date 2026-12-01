using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NUnit.Framework;
using RestDraft.Application.Collections;
using RestDraft.Domain.Collections;
using RestDraft.UI.ViewModels;
using RestDraft.UI.Views;

namespace RestDraft.UI.Tests.Views;

// The dialog moves the request "Login" out of the folder "Users" of collection "Shop". "Users" holds the folder
// "Admins" with "Owners" in it. Beside "Users" are the folders "Orders", which holds a request "Login" too, and
// "Archive", and the request "Health". Collection "Blog" holds the folder "Drafts".
[TestFixture]
public class MoveDestinationWindowTests
{
    private const string Clash = "A folder or request named 'Login' already exists here.";

    // The rows of the tree when the dialog opens, indented by their level.
    private static readonly string[] RowsAtOpening =
        ["Shop", "  Users", "    Admins", "  Orders", "  Archive", "Blog", "  Drafts"];

    private static readonly string[] CurrentOnly = ["Users"];

    private Window _owner = null!;
    private MoveDestinationWindow _window = null!;
    private FolderDialogDriver _dialog = null!;

    [TearDown]
    public void TearDown()
    {
        _window.Close();
        _owner.Close();
    }

    // Requests are not shown. The collections are open, and so is the way to the folder the request is in.
    [AvaloniaTest]
    public void ShowsTheCollectionsAndFoldersAsATreeWithoutRequests()
    {
        Open();

        var rows = _dialog.Rows().Select(row => new string(' ', row.Level * 2) + FolderDialogDriver.NameOf(row));

        Assert.That(rows, Is.EqualTo(RowsAtOpening));
    }

    [AvaloniaTest]
    public void MarksTheFolderTheItemsAreIn()
    {
        Open();

        var marked = _dialog.Rows()
            .Where(row => FolderDialogDriver.HeaderTexts(row).Contains("(current folder)"))
            .Select(FolderDialogDriver.NameOf);

        Assert.That(marked, Is.EqualTo(CurrentOnly));
    }

    // A folder without folders starts where its siblings start, as in the tree of the main window.
    [AvaloniaTest]
    public void FoldersOfOneLevelStartAtTheSamePlace()
    {
        Open();

        Assert.That(_dialog.LeftOfName("Orders"), Is.EqualTo(_dialog.LeftOfName("Users")));
    }

    [TestCase(null, false, "")]
    [TestCase("Users", false, "")]
    [TestCase("Orders", false, Clash)]
    [TestCase("Archive", true, "")]
    [TestCase("Blog", true, "")]
    [AvaloniaTest]
    public void MoveIsEnabledOnlyForAFolderThatTakesTheItem(string? clicked, bool isEnabled, string warning)
    {
        Open();

        if (clicked is not null)
        {
            _dialog.Click(clicked);
        }

        var shown = _window.GetVisualDescendants().OfType<TextBlock>().Single(block => block.Classes.Contains("warning"));
        Assert.That(_dialog.Button("Move").IsEffectivelyEnabled, Is.EqualTo(isEnabled));
        Assert.That(shown.Text, Is.EqualTo(warning));
    }

    // The current folder is selected and has the focus. Arrow keys choose, open and close, Enter moves.
    [AvaloniaTest]
    public async Task TheDialogWorksWithTheKeyboardAlone()
    {
        var result = Open();
        Assert.That(_dialog.FocusedName(), Is.EqualTo("Users"));
        Assert.That(_dialog.Row("Users").IsSelected, Is.True);

        _dialog.Press(PhysicalKey.ArrowDown);
        _dialog.Press(PhysicalKey.ArrowRight);
        _dialog.Press(PhysicalKey.ArrowDown);
        var chosen = ViewModel.SelectedFolder;
        _dialog.Press(PhysicalKey.Enter);

        Assert.That(chosen?.Name, Is.EqualTo("Owners"));
        Assert.That(result.IsCompleted, Is.True);
        Assert.That(await result, Is.EqualTo(chosen!.Folder.Id));
    }

    [TestCase("Users")]
    [TestCase("Orders")]
    [AvaloniaTest]
    public void EnterDoesNotMoveIntoAFolderThatCannotTakeTheItem(string clicked)
    {
        var result = Open();
        _dialog.Click(clicked);

        _dialog.Press(PhysicalKey.Enter);

        Assert.That(result.IsCompleted, Is.False);
    }

    [AvaloniaTest]
    public async Task MoveClosesTheDialogWithTheChosenFolder()
    {
        var result = Open();
        _dialog.Click("Drafts");

        _dialog.Button("Move").RaiseEvent(new RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(await result, Is.EqualTo(ViewModel.SelectedFolder!.Folder.Id));
    }

    [TestCase(true)]
    [TestCase(false)]
    [AvaloniaTest]
    public async Task CancelAndEscapeGiveNoFolder(bool useButton)
    {
        var result = Open();
        _dialog.Click("Archive");

        if (useButton)
        {
            _dialog.Button("Cancel").RaiseEvent(new RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
        }
        else
        {
            _dialog.Press(PhysicalKey.Escape);
        }

        Dispatcher.UIThread.RunJobs();
        Assert.That(result.IsCompleted, Is.True);
        Assert.That(await result, Is.Null);
    }

    // The current folder is far down, and holds more folders than the dialog can show.
    [AvaloniaTest]
    public void ACurrentFolderFarDownIsSelectedInViewAndHasTheFocus()
    {
        var login = new RequestDefinition { Id = Guid.NewGuid(), Name = "Login" };
        var current = new Folder(Guid.NewGuid(), "Current", Numbered("Inner", 30), [login]);
        var root = new Folder(Guid.NewGuid(), string.Empty, [.. Numbered("Before", 30), current], []);

        Show([new Collection(Guid.NewGuid(), "Shop", root)], login.Id);

        var name = FolderDialogDriver.NameBlock(_dialog.Row("Current"));
        var tree = _window.GetVisualDescendants().OfType<TreeView>().Single();
        var top = name.TranslatePoint(default, tree)!.Value.Y;
        Assert.That(_dialog.FocusedName(), Is.EqualTo("Current"));
        Assert.That(_dialog.Row("Current").IsSelected, Is.True);
        Assert.That(top, Is.InRange(0, tree.Bounds.Height - name.Bounds.Height));
    }

    private MoveDestinationViewModel ViewModel => (MoveDestinationViewModel)_window.DataContext!;

    // The folder the dialog closes with.
    private Task<Guid?> Open()
    {
        var login = new RequestDefinition { Id = Guid.NewGuid(), Name = "Login" };
        var admins = Folder("Admins", Folder("Owners"));
        var users = new Folder(Guid.NewGuid(), "Users", [admins], [login]);
        var orders = new Folder(Guid.NewGuid(), "Orders", [], [new RequestDefinition { Id = Guid.NewGuid(), Name = "Login" }]);
        var root = new Folder(
            Guid.NewGuid(),
            string.Empty,
            [users, orders, Folder("Archive")],
            [new RequestDefinition { Id = Guid.NewGuid(), Name = "Health" }]);
        return Show(
            [
                new Collection(Guid.NewGuid(), "Shop", root),
                new Collection(Guid.NewGuid(), "Blog", Folder(string.Empty, Folder("Drafts"))),
            ],
            login.Id);
    }

    private Task<Guid?> Show(IReadOnlyList<Collection> collections, Guid movedId)
    {
        var moved = SiblingNodes.Find(collections, [movedId], "The item to move").Value!;
        _owner = new Window();
        _owner.Show();
        _window = new MoveDestinationWindow { DataContext = new MoveDestinationViewModel(moved, collections) };
        _dialog = new FolderDialogDriver(_window);
        var result = _window.ShowDialog<Guid?>(_owner);
        Dispatcher.UIThread.RunJobs();
        return result;
    }

    private static Folder Folder(string name, params Folder[] folders)
    {
        return new Folder(Guid.NewGuid(), name, folders, []);
    }

    private static List<Folder> Numbered(string name, int count)
    {
        return Enumerable.Range(1, count).Select(number => Folder($"{name} {number}")).ToList();
    }
}
