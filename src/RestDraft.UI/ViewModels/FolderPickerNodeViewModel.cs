using RestDraft.Domain.Collections;

namespace RestDraft.UI.ViewModels;

// A collection or a folder in the tree that a dialog offers to choose a folder from.
public sealed class FolderPickerNodeViewModel : ViewModelBase
{
    private bool _isExpanded;

    // A collection id is given for the root folder of a collection, which stands for the collection.
    public FolderPickerNodeViewModel(
        Folder folder,
        string name,
        Guid? collectionId,
        bool isCurrent,
        IReadOnlyList<FolderPickerNodeViewModel> children)
    {
        Folder = folder;
        Name = name;
        IsCollection = collectionId is not null;
        ExpandId = collectionId ?? folder.Id;
        IsCurrent = isCurrent;
        Children = children;
        LeadsToCurrent = isCurrent || children.Any(child => child.LeadsToCurrent);
        // A dialog opens with the collections open, and with the way to the current folder and that folder.
        _isExpanded = IsCollection || LeadsToCurrent;
    }

    // The folder that is chosen with this row. For a collection that is its root folder.
    public Folder Folder { get; }

    public string Name { get; }

    public bool IsCollection { get; }

    public bool IsFolder => !IsCollection;

    // The node of the Collections tree that shows the folder, to be expanded so that what goes into it can be seen.
    public Guid ExpandId { get; }

    // The items to be moved are in this folder now.
    public bool IsCurrent { get; }

    public IReadOnlyList<FolderPickerNodeViewModel> Children { get; }

    public string AccessibleName => IsCurrent ? $"{Name}, current folder" : Name;

    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetProperty(ref _isExpanded, value);
    }

    // Whether this is the current folder, or holds it at some depth.
    private bool LeadsToCurrent { get; }

    public IEnumerable<FolderPickerNodeViewModel> SelfAndDescendants()
    {
        return Children.SelectMany(child => child.SelfAndDescendants()).Prepend(this);
    }
}
