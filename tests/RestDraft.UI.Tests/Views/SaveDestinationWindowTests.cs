using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using NUnit.Framework;
using RestDraft.Domain.Collections;
using RestDraft.UI.Services;
using RestDraft.UI.ViewModels;
using RestDraft.UI.Views;

namespace RestDraft.UI.Tests.Views;

// The save dialog for a request named "Health". Collection "Shop" holds the folder "Users" with "Admins" in it, and
// a request. Collection "Blog" is empty.
[TestFixture]
public class SaveDestinationWindowTests
{
    private static readonly string[] RowsAtOpening = ["Shop", "  Users", "Blog"];

    private Window _owner = null!;
    private SaveDestinationWindow _window = null!;
    private FolderDialogDriver _dialog = null!;
    private Folder _users = null!;

    [TearDown]
    public void TearDown()
    {
        _window.Close();
        _owner.Close();
    }

    [AvaloniaTest]
    public void ShowsTheFoldersAsATreeWithTheFirstCollectionSelected()
    {
        Open();

        var rows = _dialog.Rows().Select(row => new string(' ', row.Level * 2) + FolderDialogDriver.NameOf(row));

        Assert.That(rows, Is.EqualTo(RowsAtOpening));
        Assert.That(_dialog.Row("Shop").IsSelected, Is.True);
    }

    [AvaloniaTest]
    public void OpensWithTheNameFocused()
    {
        Open();

        Assert.That(_window.FocusManager?.GetFocusedElement(), Is.TypeOf<TextBox>());
    }

    // Tab leaves the name for the selected row of the tree. Arrow keys choose and open, Enter saves.
    [AvaloniaTest]
    public async Task AFolderCanBeChosenAndSavedIntoWithTheKeyboardAlone()
    {
        var result = Open();

        _dialog.Press(PhysicalKey.Tab);
        Assert.That(_dialog.FocusedName(), Is.EqualTo("Shop"));
        _dialog.Press(PhysicalKey.ArrowDown);
        _dialog.Press(PhysicalKey.ArrowRight);
        _dialog.Press(PhysicalKey.ArrowDown);
        _dialog.Press(PhysicalKey.Enter);

        Assert.That(result.IsCompleted, Is.True);
        var saved = await result;
        var admins = _users.Folders[0].Id;
        Assert.That(saved, Is.EqualTo(new SaveDestination(admins, admins, "Health")));
    }

    [AvaloniaTest]
    public void EnterInTheTreeDoesNotSaveWithoutAName()
    {
        var result = Open();
        ViewModel.Name = " ";
        _dialog.Click("Users");

        _dialog.Press(PhysicalKey.Enter);

        Assert.That(result.IsCompleted, Is.False);
    }

    [AvaloniaTest]
    public async Task SaveClosesTheDialogWithTheClickedFolder()
    {
        var result = Open();
        _dialog.Click("Users");

        _dialog.Button("Save").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.That(result.IsCompleted, Is.True);
        Assert.That(await result, Is.EqualTo(new SaveDestination(_users.Id, _users.Id, "Health")));
    }

    private SaveDestinationViewModel ViewModel => (SaveDestinationViewModel)_window.DataContext!;

    // What the dialog closes with.
    private Task<SaveDestination?> Open()
    {
        var admins = new Folder(Guid.NewGuid(), "Admins", [], []);
        _users = new Folder(Guid.NewGuid(), "Users", [admins], []);
        var root = new Folder(Guid.NewGuid(), string.Empty, [_users], [new RequestDefinition { Id = Guid.NewGuid(), Name = "Login" }]);
        IReadOnlyList<Collection> collections =
        [
            new Collection(Guid.NewGuid(), "Shop", root),
            new Collection(Guid.NewGuid(), "Blog", new Folder(Guid.NewGuid(), string.Empty, [], [])),
        ];
        _owner = new Window();
        _owner.Show();
        _window = new SaveDestinationWindow { DataContext = new SaveDestinationViewModel("Health", collections) };
        _dialog = new FolderDialogDriver(_window);
        var result = _window.ShowDialog<SaveDestination?>(_owner);
        Dispatcher.UIThread.RunJobs();
        return result;
    }
}
