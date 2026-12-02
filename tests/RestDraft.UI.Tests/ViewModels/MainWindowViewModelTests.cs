using FakeItEasy;
using NUnit.Framework;
using RestDraft.Application.Abstractions;
using RestDraft.Application.Collections;
using RestDraft.Application.Environments;
using RestDraft.Application.History;
using RestDraft.Application.Secrets;
using RestDraft.Application.Settings;
using RestDraft.Domain.Collections;
using RestDraft.Domain.History;
using RestDraft.Domain.Responses;
using RestDraft.Domain.Results;
using RestDraft.UI.Services;
using RestDraft.UI.ViewModels;

namespace RestDraft.UI.Tests.ViewModels;

[TestFixture]
public class MainWindowViewModelTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 20, 12, 0, 0, TimeSpan.Zero);

    private TreeFixtures _fixtures = null!;
    private MainWindowViewModel _window = null!;
    private IHistoryService _historyService = null!;
    private IDestinationPicker _destinations = null!;

    [SetUp]
    public void SetUp()
    {
        _fixtures = new TreeFixtures();
        _historyService = A.Fake<IHistoryService>();
        _destinations = A.Fake<IDestinationPicker>();
        _window = CreateWindow(A.Fake<IRequestSender>());
        A.CallTo(() => _fixtures.Requests.GetAsync(_fixtures.Login.Id, A<CancellationToken>._))
            .Returns(Task.FromResult(Result<RequestDefinition>.Success(_fixtures.Login)));
    }

    [Test]
    public async Task OpenRequestAddsTabAndSelectsIt()
    {
        await _window.OpenRequestAsync(_fixtures.Login.Id);

        Assert.That(_window.TabStrip.Tabs.Count, Is.EqualTo(1));
        Assert.That(_window.TabStrip.SelectedTab?.RequestId, Is.EqualTo(_fixtures.Login.Id));
        Assert.That(_window.TabStrip.SelectedTab?.IsLinked, Is.True);
        Assert.That(_window.TabStrip.HasTabs, Is.True);
    }

    [Test]
    public async Task OpeningSameRequestTwiceSelectsExistingTab()
    {
        await _window.OpenRequestAsync(_fixtures.Login.Id);
        await _window.OpenRequestAsync(_fixtures.Login.Id);

        Assert.That(_window.TabStrip.Tabs.Count, Is.EqualTo(1));
    }

    [Test]
    public async Task OpenShowsErrorWhenRequestCannotBeLoaded()
    {
        A.CallTo(() => _fixtures.Requests.GetAsync(A<Guid>._, A<CancellationToken>._))
            .Returns(Task.FromResult(Result<RequestDefinition>.Failure(new Error(ErrorCategory.NotFound, "The request was not found."))));

        await _window.OpenRequestAsync(Guid.NewGuid());

        Assert.That(_window.TabStrip.Tabs, Is.Empty);
        Assert.That(_window.Sidebar.StatusMessage, Is.EqualTo("The request was not found."));
    }

    [Test]
    public async Task TreeReloadClosesTabWhenRequestWasDeleted()
    {
        await _window.OpenRequestAsync(_fixtures.Login.Id);
        _fixtures.SetCollections([new Collection(_fixtures.Shop.Id, _fixtures.Shop.Name, _fixtures.Root with { Folders = [] })]);

        await _window.Sidebar.ReloadAsync();

        Assert.That(_window.TabStrip.Tabs, Is.Empty);
        Assert.That(_window.TabStrip.SelectedTab, Is.Null);
    }

    [Test]
    public async Task DeletingSeveralRequestsClosesTheirTabs()
    {
        var logout = new RequestDefinition { Id = Guid.NewGuid(), Name = "Logout" };
        var users = _fixtures.Users with { Requests = [_fixtures.Login, logout] };
        var emptied = users with { Requests = [] };
        _fixtures.SetCollections([_fixtures.Shop with { Root = _fixtures.Root with { Folders = [users] } }]);
        A.CallTo(() => _fixtures.Tree.DeleteAsync(A<IReadOnlyList<Guid>>._, A<CancellationToken>._))
            .Invokes(() => _fixtures.SetCollections([_fixtures.Shop with { Root = _fixtures.Root with { Folders = [emptied] } }]))
            .Returns(Task.FromResult(Result.Success()));
        await _window.Sidebar.ReloadAsync();
        await _window.OpenRequestAsync(_fixtures.Login.Id);
        _window.Sidebar.Selection.Select([_window.Sidebar.FindRequest(_fixtures.Login.Id)!, _window.Sidebar.FindRequest(logout.Id)!]);

        _window.Sidebar.DeleteSelectedCommand.Execute(null);

        Assert.That(_window.TabStrip.Tabs, Is.Empty);
    }

    // A search hides requests from the tree. It must not close the tabs of the hidden ones, unsaved edits included.
    [Test]
    public async Task SearchThatHidesARequestKeepsItsTabOpen()
    {
        await _window.OpenRequestAsync(_fixtures.Login.Id);
        _window.Sidebar.Search.Text = "nothing like it";

        await _window.Sidebar.Search.ApplyAsync();

        Assert.That(_window.Sidebar.Roots, Is.Empty);
        Assert.That(_window.TabStrip.Tabs, Has.Count.EqualTo(1));
        Assert.That(_window.TabStrip.SelectedTab?.RequestId, Is.EqualTo(_fixtures.Login.Id));
    }

    [Test]
    public async Task TabNameFollowsARenameEvenWhileTheSearchHidesTheRequest()
    {
        await _window.OpenRequestAsync(_fixtures.Login.Id);
        _window.Sidebar.Search.Text = "nothing like it";
        await _window.Sidebar.Search.ApplyAsync();
        var renamed = _fixtures.Login with { Name = "Sign in" };
        _fixtures.SetCollections([_fixtures.Shop with { Root = _fixtures.Root with { Folders = [_fixtures.Users with { Requests = [renamed] }] } }]);

        await _window.Sidebar.ReloadAsync();

        Assert.That(_window.TabStrip.Tabs[0].Name, Is.EqualTo("Sign in"));
    }

    [TestCase(0, true)]
    [TestCase(1, false)]
    public void SearchPopupEditsTheSearchOfTheShownTab(int tabIndex, bool isTree)
    {
        var raised = new List<string?>();
        _window.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        _window.SidebarTabIndex = tabIndex;

        Assert.That(_window.ActiveSearch, Is.SameAs(isTree ? _window.Sidebar.Search : _window.History.Search));
        Assert.That(raised.Contains(nameof(MainWindowViewModel.ActiveSearch)), Is.EqualTo(tabIndex != 0));
    }

    [Test]
    public async Task EachTabKeepsItsOwnSearch()
    {
        _window.Sidebar.Search.Text = "login";
        await _window.Sidebar.Search.ApplyAsync();

        Assert.That(_window.History.Search.IsActive, Is.False);
        Assert.That(_window.Sidebar.Search.IsActive, Is.True);
    }

    [Test]
    public async Task SearchAppliedIsRaisedForBothTabs()
    {
        A.CallTo(() => _historyService.SearchAsync(A<HistoryFilter>._, A<CancellationToken>._))
            .Returns(Task.FromResult(Result<IReadOnlyList<HistoryEntry>>.Success([])));
        var raised = 0;
        _window.SearchApplied += (_, _) => raised++;

        await _window.Sidebar.Search.ApplyAsync();
        await _window.History.Search.ApplyAsync();

        Assert.That(raised, Is.EqualTo(2));
    }

    [Test]
    public async Task TreeReloadKeepsUnsavedTab()
    {
        _window.OpenUnsaved(CreateUnsavedDefinition());
        _fixtures.SetCollections([new Collection(_fixtures.Shop.Id, _fixtures.Shop.Name, _fixtures.Root with { Folders = [] })]);

        await _window.Sidebar.ReloadAsync();

        Assert.That(_window.TabStrip.Tabs.Count, Is.EqualTo(1));
    }

    [Test]
    public void OpenUnsavedAddsNewTabEvenWhenSameRequestIsAlreadyOpen()
    {
        _window.OpenUnsaved(_fixtures.Login);
        _window.OpenUnsaved(_fixtures.Login);

        Assert.That(_window.TabStrip.Tabs.Count, Is.EqualTo(2));
        Assert.That(_window.TabStrip.Tabs.All(tab => !tab.IsLinked), Is.True);
    }

    [Test]
    public async Task RestoreFromHistoryOpensUnsavedTabWithoutTouchingTheTree()
    {
        var entry = new HistoryEntry(Guid.NewGuid(), Now, RequestMethod.Get, _fixtures.Login.Url, _fixtures.Login, 200, 1, null, null);
        var restored = CreateUnsavedDefinition();
        A.CallTo(() => _historyService.SearchAsync(A<HistoryFilter>._, A<CancellationToken>._))
            .Returns(Task.FromResult(Result<IReadOnlyList<HistoryEntry>>.Success([entry])));
        A.CallTo(() => _historyService.RestoreAsync(entry.Id, A<CancellationToken>._))
            .Returns(Task.FromResult(Result<RequestDefinition>.Success(restored)));
        await _window.History.ReloadAsync();
        _window.History.SelectedItem = _window.History.Items[0];

        await _window.History.RestoreAsync();

        Assert.That(_window.TabStrip.Tabs.Count, Is.EqualTo(1));
        Assert.That(_window.TabStrip.Tabs[0].IsLinked, Is.False);
        A.CallTo(() => _fixtures.Collections.ListAsync(A<CancellationToken>._)).MustNotHaveHappened();
    }

    [Test]
    public async Task SavingUnsavedTabReloadsTreeSoTheNewRequestIsShown()
    {
        var savedId = Guid.NewGuid();
        var saved = new RequestDefinition { Id = savedId, Name = "Restored" };
        _fixtures.SetCollections([new Collection(_fixtures.Shop.Id, _fixtures.Shop.Name, _fixtures.Root with { Requests = [saved] })]);
        var folderId = _fixtures.Root.Id;
        A.CallTo(() => _destinations.PickAsync(A<string>._, A<CancellationToken>._))
            .Returns(Task.FromResult(Result<SaveDestination?>.Success(new SaveDestination(folderId, _fixtures.Shop.Id, "Restored"))));
        A.CallTo(() => _fixtures.Requests.AddCopyAsync(folderId, A<RequestDefinition>._, A<CancellationToken>._))
            .Returns(Task.FromResult(Result<Guid>.Success(savedId)));
        var window = CreateWindow(A.Fake<IRequestSender>());
        window.OpenUnsaved(CreateUnsavedDefinition());

        await window.TabStrip.Tabs[0].SaveAsync();

        Assert.That(window.TabStrip.Tabs.Count, Is.EqualTo(1));
        Assert.That(window.TabStrip.Tabs[0].IsLinked, Is.True);
        Assert.That(window.TabStrip.Tabs[0].RequestId, Is.EqualTo(savedId));
        A.CallTo(() => _fixtures.Collections.ListAsync(A<CancellationToken>._)).MustHaveHappenedOnceExactly();
    }

    [Test]
    public async Task SendFromTabRefreshesHistory()
    {
        var sender = A.Fake<IRequestSender>();
        A.CallTo(() => sender.SendAsync(A<RequestDefinition>._, A<CancellationToken>._))
            .Returns(Task.FromResult(Result<ResponseSnapshot>.Failure(new Error(ErrorCategory.Network, "Not sent."))));
        var window = CreateWindow(sender);
        await window.OpenRequestAsync(_fixtures.Login.Id);

        await window.TabStrip.Tabs[0].SendAsync();

        A.CallTo(() => _historyService.SearchAsync(A<HistoryFilter>._, A<CancellationToken>._)).MustHaveHappenedOnceExactly();
    }

    [Test]
    public async Task TreeReloadRenamesOpenTab()
    {
        await _window.OpenRequestAsync(_fixtures.Login.Id);
        var renamed = _fixtures.Login with { Name = "Sign in" };
        var users = _fixtures.Users with { Requests = [renamed] };
        _fixtures.SetCollections([new Collection(_fixtures.Shop.Id, _fixtures.Shop.Name, _fixtures.Root with { Folders = [users] })]);

        await _window.Sidebar.ReloadAsync();

        Assert.That(_window.TabStrip.Tabs[0].Name, Is.EqualTo("Sign in"));
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task ApplySettingsGivesTheTreeTheClickChoiceAndTheLayoutTheWidths(bool opensOnSingleClick)
    {
        var settings = SettingsServiceFactory.Create(
            AppSettings.Default with { OpenOnSingleClick = opensOnSingleClick, SidebarWidth = 301, ResponseWidth = 502 });
        var window = CreateWindow(A.Fake<IRequestSender>(), settings);

        await window.ApplySettingsAsync();

        Assert.That(window.Sidebar.OpensOnSingleClick, Is.EqualTo(opensOnSingleClick));
        Assert.That(window.Layout.SidebarWidth, Is.EqualTo(301));
        Assert.That(window.Layout.ResponseWidth, Is.EqualTo(502));
    }

    [TestCase(ThemePreference.System)]
    [TestCase(ThemePreference.Light)]
    [TestCase(ThemePreference.Dark)]
    public async Task ApplySettingsTakesTheTheme(ThemePreference theme)
    {
        var settings = SettingsServiceFactory.Create(AppSettings.Default with { Theme = theme });
        var window = CreateWindow(A.Fake<IRequestSender>(), settings);

        await window.ApplySettingsAsync();

        Assert.That(window.Theme, Is.EqualTo(theme));
    }

    [Test]
    public async Task ApplySettingsReportsASettingsFailureInTheMessageLine()
    {
        var settings = A.Fake<ISettingsService>();
        A.CallTo(() => settings.GetAsync(A<CancellationToken>._))
            .Returns(Task.FromResult(Result<AppSettings>.Failure(new Error(ErrorCategory.Storage, "A setting could not be read."))));
        var window = CreateWindow(A.Fake<IRequestSender>(), settings);

        await window.ApplySettingsAsync();

        Assert.That(window.Sidebar.StatusMessage, Is.EqualTo("A setting could not be read."));
        Assert.That(window.Sidebar.OpensOnSingleClick, Is.False);
    }

    [Test]
    public async Task SettingsDialogChangesApplyAfterItCloses()
    {
        var settings = SettingsServiceFactory.Create();
        var dialogs = A.Fake<ISettingsDialogs>();
        A.CallTo(() => dialogs.ShowAsync(A<CancellationToken>._))
            .Invokes(() => settings.SaveAsync(AppSettings.Default with { OpenOnSingleClick = true }, CancellationToken.None))
            .Returns(Task.CompletedTask);
        var window = CreateWindow(A.Fake<IRequestSender>(), settings, dialogs);

        window.SettingsCommand.Execute(null);
        await Task.Delay(50);

        Assert.That(window.Sidebar.OpensOnSingleClick, Is.True);
    }

    [TestCase(true, "Operations")]
    [TestCase(false, "Shop,Operations")]
    public async Task ApplySettingsGivesTheTreeItsDisplayAndTheRememberedCollection(bool showsOneCollection, string rows)
    {
        var operations = AddOperations();
        var settings = SettingsServiceFactory.Create(
            AppSettings.Default with { ShowSingleCollection = showsOneCollection, ShownCollectionId = operations.Id });
        var window = CreateWindow(A.Fake<IRequestSender>(), settings);

        await window.ApplySettingsAsync();
        await window.Sidebar.ReloadAsync();

        var shown = showsOneCollection
            ? window.Sidebar.Picker.Collection!.Name
            : string.Join(",", window.Sidebar.Roots.Select(root => root.Name));
        Assert.That(shown, Is.EqualTo(rows));
        Assert.That(window.Sidebar.ShownCollectionId, Is.EqualTo(operations.Id));
    }

    [Test]
    public async Task TheSettingsDialogSwitchesTheDisplayWhenItCloses()
    {
        var settings = SettingsServiceFactory.Create();
        var dialogs = A.Fake<ISettingsDialogs>();
        A.CallTo(() => dialogs.ShowAsync(A<CancellationToken>._))
            .Invokes(() => settings.SaveAsync(AppSettings.Default with { ShowSingleCollection = true }, CancellationToken.None))
            .Returns(Task.CompletedTask);
        var window = CreateWindow(A.Fake<IRequestSender>(), settings, dialogs);
        await window.ApplySettingsAsync();
        await window.Sidebar.ReloadAsync();

        window.SettingsCommand.Execute(null);

        Assert.That(window.Sidebar.Picker.IsShown, Is.True);
        Assert.That(window.Sidebar.Roots.Select(root => root.Name), Is.EqualTo(new[] { _fixtures.Users.Name }));
    }

    [Test]
    public async Task TheShownCollectionIsStoredWithTheChoicesOfTheViewMenu()
    {
        var operations = AddOperations();
        var settings = SettingsServiceFactory.Create(AppSettings.Default with { ShowSingleCollection = true });
        var window = CreateWindow(A.Fake<IRequestSender>(), settings);
        await window.ApplySettingsAsync();
        await window.Sidebar.ReloadAsync();
        window.Sidebar.Picker.SelectedChoice = window.Sidebar.Picker.Choices.Single(choice => choice.Id == operations.Id);

        await window.RememberVisibilityAsync();

        var stored = (await settings.GetAsync(CancellationToken.None)).Value!;
        Assert.That(stored.ShownCollectionId, Is.EqualTo(operations.Id));
        Assert.That(stored.ShowSingleCollection, Is.True);
    }

    [Test]
    public async Task ShowingAnotherCollectionKeepsTheTabsOfTheOthersOpen()
    {
        var operations = AddOperations();
        var window = CreateWindow(A.Fake<IRequestSender>(), SettingsServiceFactory.Create(AppSettings.Default with { ShowSingleCollection = true }));
        await window.ApplySettingsAsync();
        await window.Sidebar.ReloadAsync();
        await window.OpenRequestAsync(_fixtures.Login.Id);

        window.Sidebar.Picker.SelectedChoice = window.Sidebar.Picker.Choices.Single(choice => choice.Id == operations.Id);
        await window.Sidebar.ReloadAsync();

        Assert.That(window.TabStrip.Tabs, Has.Count.EqualTo(1));
        Assert.That(window.TabStrip.Tabs[0].RequestId, Is.EqualTo(_fixtures.Login.Id));
    }

    [Test]
    public async Task FailureToStoreAWidthIsShownInTheMessageLine()
    {
        var settings = SettingsServiceFactory.Create();
        A.CallTo(() => settings.SaveAsync(A<AppSettings>._, A<CancellationToken>._))
            .Returns(Task.FromResult(Result.Failure(new Error(ErrorCategory.Storage, "The settings could not be saved."))));
        var window = CreateWindow(A.Fake<IRequestSender>(), settings);

        await window.RememberResponseWidthAsync(400);

        Assert.That(window.Sidebar.StatusMessage, Is.EqualTo("The settings could not be saved."));
    }

    // The copy is opened without taking the focus, and only then does its name become editable in the tree.
    [Test]
    public async Task DuplicatingOpensTheCopyInATabBeforeItsRenameStarts()
    {
        var copy = new RequestDefinition { Id = Guid.NewGuid(), Name = "Sign-in copy", Url = "https://example.com/signin" };
        bool? wasEditingWhenOpened = null;
        A.CallTo(() => _fixtures.Requests.GetAsync(copy.Id, A<CancellationToken>._))
            .Invokes(() => wasEditingWhenOpened = _window.Sidebar.FindRequest(copy.Id)?.IsEditing)
            .Returns(Task.FromResult(Result<RequestDefinition>.Success(copy)));
        A.CallTo(() => _fixtures.Requests.DuplicateAsync(_fixtures.Login.Id, A<CancellationToken>._))
            .Returns(Task.FromResult(Result<Guid>.Success(copy.Id)));
        var users = new Folder(_fixtures.Users.Id, _fixtures.Users.Name, [], [_fixtures.Login, copy]);
        var root = new Folder(_fixtures.Root.Id, string.Empty, [users], []);
        await _window.Sidebar.ReloadAsync();
        _fixtures.SetCollections([new Collection(_fixtures.Shop.Id, _fixtures.Shop.Name, root)]);

        await _window.Sidebar.DuplicateAsync(_window.Sidebar.FindRequest(_fixtures.Login.Id)!);

        Assert.That(_window.TabStrip.SelectedTab?.RequestId, Is.EqualTo(copy.Id));
        Assert.That(wasEditingWhenOpened, Is.False);
        var node = _window.Sidebar.FindRequest(copy.Id)!;
        Assert.That(node.IsEditing, Is.True);
        Assert.That(node.IsNamingNewRequest, Is.False);
    }

    private MainWindowViewModel CreateWindow(IRequestSender sender, ISettingsService? settings = null, ISettingsDialogs? dialogs = null, IExchangeDialogs? exchange = null)
    {
        var sidebar = _fixtures.CreateSidebar();
        var history = new HistoryListViewModel(_historyService);
        var environments = new EnvironmentSelectorViewModel(A.Fake<IEnvironmentService>(), A.Fake<IEnvironmentDialogs>());
        var secrets = new SecretStatusViewModel(A.Fake<ISecretService>(), A.Fake<ISecretPrompt>());
        var tabs = TabStripFactory.Create(RequestTabServicesFactory.Create(sender, _fixtures.Requests, _destinations));
        var settingsService = settings ?? SettingsServiceFactory.Create();
        return new MainWindowViewModel(
            sidebar,
            history,
            tabs,
            environments,
            secrets,
            new WorkspaceLayoutViewModel(settingsService),
            settingsService,
            dialogs ?? A.Fake<ISettingsDialogs>(),
            exchange ?? A.Fake<IExchangeDialogs>());
    }

    // A second collection, after "Shop".
    private Collection AddOperations()
    {
        var operations = new Collection(Guid.NewGuid(), "Operations", TreeFixtures.CreateFolder(string.Empty));
        _fixtures.SetCollections([_fixtures.Shop, operations]);
        return operations;
    }

    private static RequestDefinition CreateUnsavedDefinition()
    {
        return new RequestDefinition { Id = Guid.NewGuid(), Name = "Restored", Url = "https://example.com/restored" };
    }
}
