namespace RestDraft.UI.ViewModels;

public sealed class SaveChangesViewModel : ViewModelBase
{
    private const int MaxListedNames = 5;

    public SaveChangesViewModel(string requestName)
    {
        Message = $"\"{requestName}\" has unsaved changes. Save them before closing?";
    }

    // For closing all tabs: one question that lists the requests with unsaved changes.
    public SaveChangesViewModel(IReadOnlyList<string> requestNames)
    {
        Message = requestNames.Count == 1
            ? $"\"{requestNames[0]}\" has unsaved changes. Save it before closing all tabs?"
            : $"{requestNames.Count} requests have unsaved changes: {FormatNames(requestNames)}. Save them before closing all tabs?";
    }

    public string Message { get; }

    private static string FormatNames(IReadOnlyList<string> names)
    {
        var quoted = names.Take(MaxListedNames).Select(name => $"\"{name}\"").ToList();
        var hidden = names.Count - quoted.Count;
        var last = hidden > 0 ? $"{hidden} more" : quoted[^1];
        var listed = hidden > 0 ? quoted : quoted.Take(quoted.Count - 1).ToList();
        return $"{string.Join(", ", listed)} and {last}";
    }
}
