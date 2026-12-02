using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FakeItEasy;
using NUnit.Framework;
using RestDraft.Domain.Collections;
using RestDraft.Domain.Results;
using RestDraft.UI.ViewModels;
using RestDraft.UI.Views;

namespace RestDraft.UI.Tests.Views;

// "Duplicate" in the tree: the copy is opened in a tab and its name is edited at once, as after "Rename".
public partial class MainWindowSmokeTests
{
    private const string CopyName = "Login (copy)";

    [AvaloniaTest]
    public async Task DuplicateOpensTheCopyAndPutsTheFocusInItsNameBoxWithTheNameSelected()
    {
        OpenWindow();

        var copy = await DuplicateLoginFromTheContextMenuAsync();

        var box = FocusedTextBox();
        Assert.That((box.DataContext as RequestNodeViewModel)?.Id, Is.EqualTo(copy));
        Assert.That(box.SelectedText, Is.EqualTo(CopyName));
        Assert.That(_viewModel.TabStrip.SelectedTab?.RequestId, Is.EqualTo(copy));
    }

    // Enter and Escape end the rename and leave the focus in the tree: the URL box is only for a new request.
    [TestCase(PhysicalKey.Enter, 1, "Sign in again")]
    [TestCase(PhysicalKey.Escape, 0, CopyName)]
    [AvaloniaTest]
    public async Task EnterNamesTheCopyAndEscapeKeepsItsNameWithoutMovingToTheUrl(PhysicalKey key, int expectedRenames, string tabName)
    {
        OpenWindow();
        var copy = await DuplicateLoginFromTheContextMenuAsync();
        FocusedTextBox().Text = "Sign in again";

        _window.KeyPressQwerty(key, RawInputModifiers.None);
        await SettleAsync();

        A.CallTo(() => _fixtures.Requests.RenameAsync(copy, "Sign in again", A<CancellationToken>._))
            .MustHaveHappened(expectedRenames, Times.Exactly);
        Assert.That(_viewModel.TabStrip.SelectedTab?.Name, Is.EqualTo(tabName));
        var focused = _window.FocusManager?.GetFocusedElement() as Control;
        Assert.That(focused is null ? null : AutomationProperties.GetName(focused), Is.Not.EqualTo("Request URL"));
    }

    private async Task<Guid> DuplicateLoginFromTheContextMenuAsync()
    {
        var login = _fixtures.Login;
        var copy = login with { Id = Guid.NewGuid(), Name = CopyName };
        A.CallTo(() => _fixtures.Requests.GetAsync(A<Guid>._, A<CancellationToken>._)).ReturnsLazily(async (Guid id, CancellationToken token) =>
        {
            await Task.Delay(1, token);
            return Result<RequestDefinition>.Success(id == copy.Id ? copy : login);
        });
        A.CallTo(() => _fixtures.Requests.DuplicateAsync(login.Id, A<CancellationToken>._))
            .Invokes(() => SetUsersRequests(login, copy))
            .Returns(Task.FromResult(Result<Guid>.Success(copy.Id)));
        A.CallTo(() => _fixtures.Requests.RenameAsync(copy.Id, A<string>._, A<CancellationToken>._))
            .Invokes((Guid _, string name, CancellationToken _) => SetUsersRequests(login, copy with { Name = name }))
            .Returns(Task.FromResult(Result.Success()));
        _viewModel.Sidebar.Reveal(login.Id);
        Dispatcher.UIThread.RunJobs();

        ClickMenuOfTheRequest(login.Id, "Duplicate");
        await SettleAsync();

        return copy.Id;
    }

    private void ClickMenuOfTheRequest(Guid requestId, string header)
    {
        var request = _viewModel.Sidebar.FindRequest(requestId)!;
        var label = _window.GetVisualDescendants().OfType<TextBlock>()
            .First(block => block.Text == request.Name && ReferenceEquals(block.DataContext, request));
        var center = label.TranslatePoint(new Point(label.Bounds.Width / 2, label.Bounds.Height / 2), _window)!.Value;
        _window.MouseDown(center, MouseButton.Right);
        _window.MouseUp(center, MouseButton.Right);
        Dispatcher.UIThread.RunJobs();
        var tree = _window.GetVisualDescendants().OfType<CollectionsTreeView>().Single();
        Click(tree.GetLogicalDescendants().OfType<MenuItem>().First(item => item.Header as string == header));
    }

    private void SetUsersRequests(params RequestDefinition[] requests)
    {
        var users = new Folder(_fixtures.Users.Id, _fixtures.Users.Name, [], requests);
        var root = _fixtures.Root with { Folders = [users] };
        _fixtures.SetCollections([_fixtures.Shop with { Root = root }]);
    }
}
