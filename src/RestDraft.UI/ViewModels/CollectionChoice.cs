namespace RestDraft.UI.ViewModels;

// A collection in a list of the export and import windows, or in the list above the tree.
public sealed record CollectionChoice(Guid Id, string Name)
{
    // The combo box reads its value for screen readers from the text of the item.
    public override string ToString()
    {
        return Name;
    }
}
