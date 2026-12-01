using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NUnit.Framework;
using RestDraft.Application.Collections;
using RestDraft.Domain.Collections;
using RestDraft.UI.ViewModels;
using RestDraft.UI.Views;

namespace RestDraft.UI.Tests.Views;

// The dialog moves the request "Login" of collection "Shop". It offers the folders "Orders", which holds a request of
// that name too, and "Archive".
[TestFixture]
public class MoveDestinationWindowTests
{
    private const string Clash = "A folder or request named 'Login' already exists here.";

    private Window _owner = null!;
    private MoveDestinationWindow _window = null!;
    private MoveDestinationViewModel _viewModel = null!;

    [TearDown]
    public void TearDown()
    {
        _window.Close();
        _owner.Close();
    }

    [TestCase(null, false, "")]
    [TestCase("Shop / Orders", false, Clash)]
    [TestCase("Shop / Archive", true, "")]
    [AvaloniaTest]
    public void MoveIsEnabledOnlyForAFolderThatTakesTheItem(string? chosen, bool isEnabled, string warning)
    {
        Open();

        _viewModel.SelectedFolder = chosen is null ? null : Choice(chosen);
        Dispatcher.UIThread.RunJobs();

        var shown = _window.GetVisualDescendants().OfType<TextBlock>().Single(block => block.Classes.Contains("warning"));
        Assert.That(Button("Move").IsEffectivelyEnabled, Is.EqualTo(isEnabled));
        Assert.That(shown.Text, Is.EqualTo(warning));
    }

    // The first folder has the focus and is not chosen. Arrow keys choose, Enter moves.
    [AvaloniaTest]
    public async Task TheDialogWorksWithTheKeyboardAlone()
    {
        var result = Open();
        Assert.That(_viewModel.SelectedFolder, Is.Null);

        Press(PhysicalKey.ArrowDown);
        Press(PhysicalKey.ArrowDown);
        var chosen = _viewModel.SelectedFolder;
        Press(PhysicalKey.Enter);

        Assert.That(chosen?.Path, Is.EqualTo("Shop / Archive"));
        Assert.That(result.IsCompleted, Is.True);
        Assert.That(await result, Is.EqualTo(chosen!.FolderId));
    }

    [AvaloniaTest]
    public void EnterDoesNotMoveIntoAFolderThatCannotTakeTheItem()
    {
        var result = Open();
        _viewModel.SelectedFolder = Choice("Shop / Orders");
        Dispatcher.UIThread.RunJobs();

        Press(PhysicalKey.Enter);

        Assert.That(result.IsCompleted, Is.False);
    }

    [TestCase(true)]
    [TestCase(false)]
    [AvaloniaTest]
    public async Task CancelAndEscapeGiveNoFolder(bool useButton)
    {
        var result = Open();
        _viewModel.SelectedFolder = Choice("Shop / Archive");

        if (useButton)
        {
            Button("Cancel").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
        }
        else
        {
            Press(PhysicalKey.Escape);
        }

        Dispatcher.UIThread.RunJobs();
        Assert.That(result.IsCompleted, Is.True);
        Assert.That(await result, Is.Null);
    }

    // The folder the dialog closes with.
    private Task<Guid?> Open()
    {
        var login = new RequestDefinition { Id = Guid.NewGuid(), Name = "Login" };
        var orders = new Folder(Guid.NewGuid(), "Orders", [], [new RequestDefinition { Id = Guid.NewGuid(), Name = "Login" }]);
        var archive = new Folder(Guid.NewGuid(), "Archive", [], []);
        var root = new Folder(Guid.NewGuid(), string.Empty, [orders, archive], [login]);
        IReadOnlyList<Collection> collections = [new Collection(Guid.NewGuid(), "Shop", root)];
        var moved = SiblingNodes.Find(collections, [login.Id], "The item to move").Value!;
        _viewModel = new MoveDestinationViewModel(moved, collections);
        _owner = new Window();
        _owner.Show();
        _window = new MoveDestinationWindow { DataContext = _viewModel };
        var result = _window.ShowDialog<Guid?>(_owner);
        Dispatcher.UIThread.RunJobs();
        return result;
    }

    private FolderChoice Choice(string path)
    {
        return _viewModel.Folders.Single(choice => choice.Path == path);
    }

    private Button Button(string content)
    {
        return _window.GetVisualDescendants().OfType<Button>().Single(button => button.Content as string == content);
    }

    private void Press(PhysicalKey key)
    {
        _window.KeyPressQwerty(key, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
    }
}
