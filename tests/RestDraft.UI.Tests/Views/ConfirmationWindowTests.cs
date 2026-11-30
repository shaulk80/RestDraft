using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NUnit.Framework;
using RestDraft.UI.Services;
using RestDraft.UI.ViewModels;
using RestDraft.UI.Views;

namespace RestDraft.UI.Tests.Views;

[TestFixture]
public class ConfirmationWindowTests
{
    private ConfirmationWindow? _window;

    [TearDown]
    public void TearDown()
    {
        _window?.Close();
    }

    [TestCaseSource(nameof(Questions))]
    [AvaloniaTest]
    public void TheWindowShowsTheWordsOfItsQuestion(ConfirmationRequest question, string title, string confirm)
    {
        _window = new ConfirmationWindow { DataContext = new ConfirmationViewModel(question) };

        _window.Show();
        Dispatcher.UIThread.RunJobs();

        var texts = _window.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text).ToList();
        var buttons = _window.GetVisualDescendants().OfType<Button>().Select(button => button.Content as string).ToList();
        Assert.That(_window.Title, Is.EqualTo(title));
        Assert.That(texts, Does.Contain(question.Message));
        Assert.That(buttons, Is.EqualTo(new[] { confirm, "Cancel" }));
    }

    // A question that names several items with long names must stay readable: the window grows, and then scrolls.
    [TestCase(1, false, false)]
    [TestCase(10, true, false)]
    [TestCase(60, true, true)]
    [AvaloniaTest]
    public void TheWindowGrowsWithALongQuestionAndThenScrolls(int sentences, bool grows, bool scrolls)
    {
        var message = string.Join(" ", Enumerable.Repeat("Delete the request with a rather long name?", sentences));
        _window = new ConfirmationWindow { DataContext = new ConfirmationViewModel(ConfirmationRequest.Delete(message)) };

        _window.Show();
        Dispatcher.UIThread.RunJobs();

        var scroller = _window.GetVisualDescendants().OfType<ScrollViewer>().First();
        var confirm = _window.GetVisualDescendants().OfType<Button>().First();
        var confirmBottom = confirm.TranslatePoint(new Point(0, confirm.Bounds.Height), _window)!.Value.Y;
        Assert.That(_window.Bounds.Height, grows ? Is.GreaterThan(180) : Is.EqualTo(180));
        Assert.That(_window.Bounds.Height, Is.LessThanOrEqualTo(480));
        Assert.That(scroller.Extent.Height > scroller.Viewport.Height + 0.5, Is.EqualTo(scrolls));
        Assert.That(confirmBottom, Is.LessThanOrEqualTo(_window.Bounds.Height), "the buttons stay in the window");
    }

    private static IEnumerable<TestCaseData> Questions()
    {
        yield return new TestCaseData(ConfirmationRequest.Delete("Delete 'Login'?"), "Confirm delete", "Delete")
            .SetArgDisplayNames("Delete");
        yield return new TestCaseData(ConfirmationRequest.Import("Import anyway?"), "Confirm import", "Import")
            .SetArgDisplayNames("Import");
    }
}
