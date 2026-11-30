namespace RestDraft.Domain.Collections;

// Names written into a message: "'A'", "'A' and 'B'", or "'A', 'B', 'C', 'D', 'E' and 2 more".
public static class NameList
{
    private const int MostNames = 5;

    public static string Describe(IReadOnlyList<string> names)
    {
        var quoted = names.Take(MostNames).Select(name => $"'{name}'").ToList();
        var unnamed = names.Count - quoted.Count;
        if (unnamed > 0)
        {
            return $"{string.Join(", ", quoted)} and {unnamed} more";
        }

        if (quoted.Count < 2)
        {
            return string.Concat(quoted);
        }

        return $"{string.Join(", ", quoted.SkipLast(1))} and {quoted[^1]}";
    }
}
