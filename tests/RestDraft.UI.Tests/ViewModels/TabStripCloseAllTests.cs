using FakeItEasy;
using NUnit.Framework;
using RestDraft.Application.Abstractions;
using RestDraft.Application.Collections;
using RestDraft.Application.Tabs;
using RestDraft.Domain.Collections;
using RestDraft.Domain.Responses;
using RestDraft.Domain.Results;
using RestDraft.UI.Services;
using RestDraft.UI.ViewModels;

namespace RestDraft.UI.Tests.ViewModels;

[TestFixture]
public class TabStripCloseAllTests
{
    private IRequestService _requests = null!;
    private IDestinationPicker _destinations = null!;
    private ITabService _tabService = null!;
    private AutosaveScheduler _autosave = null!;

    [SetUp]
    public void SetUp()
    {
        _requests = A.Fake<IRequestService>();
        _destinations = A.Fake<IDestinationPicker>();
        _tabService = TabStripFactory.CreateTabService();
        A.CallTo(() => _requests.UpdateAsync(A<Guid>._, A<Func<RequestDefinition, RequestDefinition>>._, A<CancellationToken>._))
            .Returns(Task.FromResult(Result.Success()));
        A.CallTo(() => _requests.AddCopyAsync(A<Guid>._, A<RequestDefinition>._, A<CancellationToken>._))
            .ReturnsLazily(() => Task.FromResult(Result<Guid>.Success(Guid.NewGuid())));
        _autosave = new AutosaveScheduler(TabStripFactory.NeverDelay);
    }

    [TearDown]
    public void TearDown()
    {
        _autosave.Dispose();
    }

    [Test]
    public async Task TheCommandCanRunOnlyWhileATabIsOpen()
    {
        var strip = CreateStrip(TabStripFactory.CreatePrompt(SaveChangesChoice.Cancel));
        Assert.That(strip.CloseAllCommand.CanExecute(null), Is.False);

        await OpenLinkedAsync(strip, "Login");
        Assert.That(strip.CloseAllCommand.CanExecute(null), Is.True);

        await strip.CloseAllAsync();
        Assert.That(strip.CloseAllCommand.CanExecute(null), Is.False);
    }

    [TestCase(1)]
    [TestCase(3)]
    public async Task CleanTabsCloseWithoutAsking(int count)
    {
        var prompt = TabStripFactory.CreatePrompt(SaveChangesChoice.Cancel);
        var strip = CreateStrip(prompt);
        for (var index = 0; index < count; index++)
        {
            await OpenLinkedAsync(strip, $"Request {index}");
        }

        var closed = await strip.CloseAllAsync();

        Assert.That(closed, Is.True);
        Assert.That(strip.Tabs, Is.Empty);
        A.CallTo(() => prompt.AskAsync(A<IReadOnlyList<string>>._, A<CancellationToken>._)).MustNotHaveHappened();
        A.CallTo(() => prompt.AskAsync(A<string>._, A<CancellationToken>._)).MustNotHaveHappened();
    }

    [TestCase(1)]
    [TestCase(3)]
    public async Task OneQuestionListsOnlyTheTabsWithChanges(int changedCount)
    {
        var prompt = TabStripFactory.CreatePrompt(SaveChangesChoice.Cancel);
        var strip = CreateStrip(prompt);
        await OpenLinkedAsync(strip, "Clean");
        var expected = new List<string>();
        for (var index = 0; index < changedCount; index++)
        {
            var tab = await OpenLinkedAsync(strip, $"Changed {index}");
            tab.Url = "https://example.com/changed";
            expected.Add(tab.Name);
        }

        await strip.CloseAllAsync();

        A.CallTo(() => prompt.AskAsync(A<IReadOnlyList<string>>.That.IsSameSequenceAs(expected), A<CancellationToken>._))
            .MustHaveHappenedOnceExactly();
        A.CallTo(() => prompt.AskAsync(A<string>._, A<CancellationToken>._)).MustNotHaveHappened();
    }

    [Test]
    public async Task CancelClosesAndSavesNothing()
    {
        var strip = CreateStrip(TabStripFactory.CreatePrompt(SaveChangesChoice.Cancel));
        var changed = await OpenLinkedAsync(strip, "Changed");
        changed.Url = "https://example.com/changed";
        await OpenLinkedAsync(strip, "Clean");

        var closed = await strip.CloseAllAsync();

        Assert.That(closed, Is.False);
        Assert.That(strip.Tabs, Has.Count.EqualTo(2));
        AssertNothingSaved();
    }

    [Test]
    public async Task DontSaveClosesEveryTabWithoutSaving()
    {
        var strip = CreateStrip(TabStripFactory.CreatePrompt(SaveChangesChoice.Discard));
        var changed = await OpenLinkedAsync(strip, "Changed");
        changed.Url = "https://example.com/changed";
        strip.NewTab();
        await OpenLinkedAsync(strip, "Clean");

        var closed = await strip.CloseAllAsync();

        Assert.That(closed, Is.True);
        Assert.That(strip.Tabs, Is.Empty);
        AssertNothingSaved();
    }

    [Test]
    public async Task SaveSavesEveryChangedTabThenClosesAll()
    {
        var strip = CreateStrip(TabStripFactory.CreatePrompt(SaveChangesChoice.Save));
        var changed = await OpenLinkedAsync(strip, "Changed");
        changed.Url = "https://example.com/changed";
        strip.NewTab();
        await OpenLinkedAsync(strip, "Clean");
        PickFolder();

        var closed = await strip.CloseAllAsync();

        Assert.That(closed, Is.True);
        Assert.That(strip.Tabs, Is.Empty);
        A.CallTo(() => _requests.UpdateAsync(changed.RequestId, A<Func<RequestDefinition, RequestDefinition>>._, A<CancellationToken>._))
            .MustHaveHappenedOnceExactly();
        A.CallTo(() => _destinations.PickAsync(A<string>._, A<CancellationToken>._)).MustHaveHappenedOnceExactly();
    }

    [Test]
    public async Task SaveKeepsTheTabWhoseDestinationDialogWasCancelled()
    {
        var strip = CreateStrip(TabStripFactory.CreatePrompt(SaveChangesChoice.Save));
        var changed = await OpenLinkedAsync(strip, "Changed");
        changed.Url = "https://example.com/changed";
        await OpenLinkedAsync(strip, "Clean");
        strip.NewTab();
        var unsaved = strip.Tabs[^1];
        A.CallTo(() => _destinations.PickAsync(A<string>._, A<CancellationToken>._))
            .Returns(Task.FromResult(Result<SaveDestination?>.Success(null)));

        var closed = await strip.CloseAllAsync();

        Assert.That(closed, Is.False);
        Assert.That(strip.Tabs, Is.EqualTo(new[] { unsaved }));
        Assert.That(strip.SelectedTab, Is.SameAs(unsaved));
        Assert.That(unsaved.IsDirty, Is.True);
    }

    [Test]
    public async Task SaveKeepsATabThatFailedToSaveAndSelectsIt()
    {
        var strip = CreateStrip(TabStripFactory.CreatePrompt(SaveChangesChoice.Save));
        var failing = await OpenLinkedAsync(strip, "Failing");
        failing.Url = "https://example.com/failing";
        var fine = await OpenLinkedAsync(strip, "Fine");
        fine.Url = "https://example.com/fine";
        A.CallTo(() => _requests.UpdateAsync(failing.RequestId, A<Func<RequestDefinition, RequestDefinition>>._, A<CancellationToken>._))
            .Returns(Task.FromResult(Result.Failure(new Error(ErrorCategory.Storage, "The request could not be saved."))));

        await strip.CloseAllAsync();

        Assert.That(strip.Tabs, Is.EqualTo(new[] { failing }));
        Assert.That(strip.SelectedTab, Is.SameAs(failing));
    }

    [Test]
    public async Task AfterClosingAllNothingIsSelectedAndTheActiveTabIsReportedOnce()
    {
        var strip = CreateStrip(TabStripFactory.CreatePrompt(SaveChangesChoice.Discard));
        await OpenLinkedAsync(strip, "One");
        await OpenLinkedAsync(strip, "Two");
        await OpenLinkedAsync(strip, "Three");
        var reports = 0;
        strip.ActiveTabChanged += (_, _) => reports++;

        await strip.CloseAllAsync();

        Assert.That(strip.SelectedTab, Is.Null);
        Assert.That(strip.HasTabs, Is.False);
        Assert.That(reports, Is.EqualTo(1));
    }

    [Test]
    public async Task ARequestStillBeingSentIsCancelled()
    {
        var cancelled = false;
        var sender = A.Fake<IRequestSender>();
        A.CallTo(() => sender.SendAsync(A<RequestDefinition>._, A<CancellationToken>._))
            .Invokes((RequestDefinition _, CancellationToken token) => token.Register(() => cancelled = true))
            .Returns(new TaskCompletionSource<Result<ResponseSnapshot>>().Task);
        var strip = CreateStrip(TabStripFactory.CreatePrompt(SaveChangesChoice.Discard), sender);
        var tab = await OpenLinkedAsync(strip, "Slow");
        var sending = tab.SendAsync();

        await strip.CloseAllAsync();

        Assert.That(cancelled, Is.True);
        Assert.That(sending.IsCompleted, Is.False);
    }

    [Test]
    public async Task TheEmptyTabListIsStoredSoARestartDoesNotBringTheTabsBack()
    {
        var strip = CreateStrip(TabStripFactory.CreatePrompt(SaveChangesChoice.Cancel));
        await strip.RestoreAsync();
        await OpenLinkedAsync(strip, "Login");

        await strip.CloseAllAsync();
        await strip.FlushAsync();

        A.CallTo(() => _tabService.SaveAsync(A<IReadOnlyList<TabSnapshot>>.That.IsEmpty(), A<CancellationToken>._))
            .MustHaveHappenedOnceExactly();
    }

    private void AssertNothingSaved()
    {
        A.CallTo(() => _requests.UpdateAsync(A<Guid>._, A<Func<RequestDefinition, RequestDefinition>>._, A<CancellationToken>._))
            .MustNotHaveHappened();
        A.CallTo(() => _destinations.PickAsync(A<string>._, A<CancellationToken>._)).MustNotHaveHappened();
    }

    private void PickFolder()
    {
        A.CallTo(() => _destinations.PickAsync(A<string>._, A<CancellationToken>._))
            .ReturnsLazily(() => Task.FromResult(Result<SaveDestination?>.Success(
                new SaveDestination(Guid.NewGuid(), Guid.NewGuid(), "Saved"))));
    }

    private TabStripViewModel CreateStrip(ISaveChangesPrompt prompt, IRequestSender? sender = null)
    {
        var services = RequestTabServicesFactory.Create(sender ?? A.Fake<IRequestSender>(), _requests, _destinations);
        return TabStripFactory.Create(services, _tabService, prompt, _autosave);
    }

    private async Task<RequestTabViewModel> OpenLinkedAsync(TabStripViewModel strip, string name)
    {
        var request = new RequestDefinition { Id = Guid.NewGuid(), Name = name, Url = "https://example.com" };
        A.CallTo(() => _requests.GetAsync(request.Id, A<CancellationToken>._))
            .Returns(Task.FromResult(Result<RequestDefinition>.Success(request)));
        await strip.OpenRequestAsync(request.Id);
        return strip.Tabs[^1];
    }
}
