using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NUnit.Framework;
using RestDraft.Application.Collections;
using RestDraft.Domain.Collections;
using RestDraft.UI.ViewModels;
using RestDraft.UI.Views;

namespace RestDraft.UI.Tests.Views;

// The dialogs with a folder tree can be resized.
[TestFixture]
public class FolderDialogSizeTests
{
    private Window? _window;

    [TearDown]
    public void TearDown()
    {
        _window?.Close();
    }

    [TestCaseSource(nameof(Dialogs))]
    [AvaloniaTest]
    public void TheTreeTakesTheAddedRoom(Func<Window> createDialog)
    {
        var tree = Show(createDialog());
        var before = tree.Bounds.Size;

        Resize(_window!.Width + 200, _window.Height + 150);

        Assert.That(_window.CanResize, Is.True);
        Assert.That(tree.Bounds.Width, Is.EqualTo(before.Width + 200).Within(1));
        // A wider window may also wrap a warning into fewer lines, which leaves the tree more than the added height.
        Assert.That(tree.Bounds.Height, Is.GreaterThanOrEqualTo(before.Height + 149));
    }

    // At its smallest the dialog still shows rows of the tree and both buttons, below a long warning too.
    [TestCaseSource(nameof(Dialogs))]
    [AvaloniaTest]
    public void TheSmallestSizeStillShowsTheTreeAndTheButtons(Func<Window> createDialog)
    {
        var tree = Show(createDialog());

        Resize(_window!.MinWidth, _window.MinHeight);

        var buttons = _window.GetVisualDescendants().OfType<Button>().Where(button => button.Content is "Move" or "Save" or "Cancel");
        var corners = buttons.Select(button => button.TranslatePoint(new Point(button.Bounds.Width, button.Bounds.Height), _window)!.Value);
        Assert.That(_window.MinWidth, Is.GreaterThan(0));
        Assert.That(corners.Select(corner => corner.X), Has.Exactly(2).LessThanOrEqualTo(_window.Bounds.Width));
        Assert.That(corners.Select(corner => corner.Y), Has.Exactly(2).LessThanOrEqualTo(_window.Bounds.Height));
        Assert.That(tree.Bounds.Height, Is.GreaterThanOrEqualTo(60));
    }

    private static IEnumerable<TestCaseData> Dialogs()
    {
        yield return new TestCaseData((Func<Window>)CreateMoveDialog).SetArgDisplayNames(nameof(MoveDestinationWindow));
        yield return new TestCaseData((Func<Window>)CreateSaveDialog).SetArgDisplayNames(nameof(SaveDestinationWindow));
    }

    // With a warning of several long names, the most the dialog has to show below the tree.
    private static MoveDestinationWindow CreateMoveDialog()
    {
        var requests = Enumerable.Range(1, 8).Select(number => Request(new string('n', 60) + number)).ToList();
        var taken = new Folder(Guid.NewGuid(), "Taken", [], requests.Select(request => Request(request.Name)).ToList());
        var root = new Folder(Guid.NewGuid(), string.Empty, [taken], requests);
        IReadOnlyList<Collection> collections = [new Collection(Guid.NewGuid(), "Shop", root)];
        var moved = SiblingNodes.Find(collections, requests.Select(request => request.Id).ToList(), "The item to move").Value!;
        var viewModel = new MoveDestinationViewModel(moved, collections);
        viewModel.SelectedFolder = viewModel.Roots[0].Children[0];
        return new MoveDestinationWindow { DataContext = viewModel };
    }

    private static SaveDestinationWindow CreateSaveDialog()
    {
        var name = new string('n', 80);
        var root = new Folder(Guid.NewGuid(), string.Empty, [], [Request(name)]);
        IReadOnlyList<Collection> collections = [new Collection(Guid.NewGuid(), "Shop", root)];
        return new SaveDestinationWindow { DataContext = new SaveDestinationViewModel(name, collections) };
    }

    private static RequestDefinition Request(string name)
    {
        return new RequestDefinition { Id = Guid.NewGuid(), Name = name };
    }

    private FolderPickerTree Show(Window window)
    {
        _window = window;
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window.GetVisualDescendants().OfType<FolderPickerTree>().Single();
    }

    private void Resize(double width, double height)
    {
        _window!.Width = width;
        _window.Height = height;
        Dispatcher.UIThread.RunJobs();
    }
}
