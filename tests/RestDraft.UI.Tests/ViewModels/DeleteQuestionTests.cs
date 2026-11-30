using NUnit.Framework;
using RestDraft.UI.ViewModels;

namespace RestDraft.UI.Tests.ViewModels;

[TestFixture]
public class DeleteQuestionTests
{
    [TestCase(
        "A",
        "Delete 'A'? Its contents and any unsaved edits in open tabs are lost. This cannot be undone.")]
    [TestCase(
        "A,B",
        "Delete 2 items: 'A' and 'B'? Their contents and any unsaved edits in open tabs are lost. This cannot be undone.")]
    [TestCase(
        "A,B,C,D,E",
        "Delete 5 items: 'A', 'B', 'C', 'D' and 'E'? Their contents and any unsaved edits in open tabs are lost. This cannot be undone.")]
    [TestCase(
        "A,B,C,D,E,F",
        "Delete 6 items: 'A', 'B', 'C', 'D', 'E' and 1 more? Their contents and any unsaved edits in open tabs are lost. This cannot be undone.")]
    public void TheQuestionNamesTheItemsUpToALimit(string names, string expected)
    {
        var question = DeleteQuestion.For(names.Split(','));

        Assert.That(question, Is.EqualTo(expected));
    }

    // The window grows or scrolls, so a name is never cut.
    [TestCase(1)]
    [TestCase(3)]
    public void LongNamesAreKeptInFull(int count)
    {
        var names = Enumerable.Range(1, count).Select(number => new string('x', 300) + number).ToList();

        var question = DeleteQuestion.For(names);

        Assert.That(names, Has.All.Matches<string>(name => question.Contains(name)));
    }
}
