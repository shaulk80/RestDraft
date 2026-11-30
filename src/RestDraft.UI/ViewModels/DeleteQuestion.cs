using RestDraft.Domain.Collections;

namespace RestDraft.UI.ViewModels;

// What the user is asked before items of the tree are deleted.
public static class DeleteQuestion
{
    private const string Warning = "Their contents and any unsaved edits in open tabs are lost. This cannot be undone.";
    private const string SingleWarning = "Its contents and any unsaved edits in open tabs are lost. This cannot be undone.";

    public static string For(IReadOnlyList<string> names)
    {
        if (names.Count == 1)
        {
            return $"Delete {NameList.Describe(names)}? {SingleWarning}";
        }

        return $"Delete {names.Count} items: {NameList.Describe(names)}? {Warning}";
    }
}
