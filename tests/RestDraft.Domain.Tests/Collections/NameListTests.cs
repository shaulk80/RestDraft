using NUnit.Framework;
using RestDraft.Domain.Collections;

namespace RestDraft.Domain.Tests.Collections;

[TestFixture]
public class NameListTests
{
    [TestCase("", "")]
    [TestCase("A", "'A'")]
    [TestCase("A,B", "'A' and 'B'")]
    [TestCase("A,B,C", "'A', 'B' and 'C'")]
    [TestCase("A,B,C,D,E", "'A', 'B', 'C', 'D' and 'E'")]
    [TestCase("A,B,C,D,E,F", "'A', 'B', 'C', 'D', 'E' and 1 more")]
    [TestCase("A,B,C,D,E,F,G", "'A', 'B', 'C', 'D', 'E' and 2 more")]
    public void DescribeQuotesUpToFiveNamesAndCountsTheRest(string names, string expected)
    {
        var description = NameList.Describe(names.Split(',', StringSplitOptions.RemoveEmptyEntries));

        Assert.That(description, Is.EqualTo(expected));
    }
}
